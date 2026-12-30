"""Replay 05's finite probes against its standalone GLB, not a fleet bake.

Run from the game root with python -B Tests/KrisFit/replay.py. --full also
runs the original CPU-only trace in a private temporary directory and checks
all Silk Knife trajectories, including shots that missed the old relief.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

os.environ['OPENBLAS_NUM_THREADS'] = '1'
sys.dont_write_bytecode = True
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/KrisFit'
sys.path[:0] = [str(ROOT / 'Art/Heraldry/05'), str(ROOT / 'Tests/CrestSafety')]
import check
import audit
import traces
from clearance import distance, packet_contact, unit
from models import Surface, Mesh, FLEET, glb, load, seat

REC = json.loads((HERE / 'recorded.json').read_text(encoding='utf8'))
ANCHOR = FLEET['05']['lance']['center']
FIELDS = ('lance_crossings', 'station_crossings', 'incoming_crossings', 'raking')


def surface(meshes):
    s = Surface(meshes)
    s.lower, s.upper = s.lo.min(1), s.hi.max(1)
    return s


def kit_from(path):
    return surface(Mesh('Bow', name + '/' + mat, p, None, None, f) for name, mat, p, f in glb(path))


def replay(kit, hull):
    out = {}
    for field in FIELDS:
        hits = 0
        for item in REC[field]:
            seg = np.array(item['entry']['segment'])
            hit = audit.first(kit, seg)
            hits += hit is not None
            if field == 'lance_crossings':
                assert item['entry']['tick'] == 0 and np.allclose(seg[0], ANCHOR, rtol=0, atol=2e-6)
                iron = audit.first(hull, seg, .0001)
                assert iron == item['entry']['original'], (iron, item['entry']['original'])
                gap = distance(kit.triangles, *seg)
                out.setdefault('lance', []).append(dict(target_x=item['target'][0], dial=item['dial'],
                    origin=seg[0].tolist(), old_crest_m=item['entry']['metre'], iron_m=iron['metre'],
                    old_first=item['entry']['crest_first'], new_crest=hit,
                    min_distance_m=round(float(gap), 6), core_gap_m=round(float(gap)-.275, 6)))
        out[field] = hits
    out['lance_first'] = sum(bool(a['new_crest'] and a['new_crest']['metre'] < a['iron_m']) for a in out['lance'])
    assert sum(a['old_first'] for a in out['lance']) == 6 and len(out['lance']) == 10
    launches = [a for a in REC['packet_contacts'] if a['launch']]
    assert len(launches) == 42 and all(a['kind'] == 4 for a in launches)
    for radius, half in ((.275, 7.5), (.265, 8)):
        out[f'launch_envelope_{half}m'] = sum(packet_contact(kit.triangles, a['origin'], unit(a['velocity']),
                                                            radius, half) for a in launches)
    return out


def matrix(kit, hull, parts):
    # Keep the disposable Roslyn executable away from the shared evidence tree.
    traces.EVIDENCE = OUT
    rows = [a for a in traces.traces() if a['design'] == 5]
    shots = [a for a in rows if a['label'] not in ('refused', 'deck', 'scan')]
    out = {k: [] for k in audit.FAIL + audit.DETAIL}
    mount = seat(surface([parts['Bow_iron']]), kit.triangles)
    assert mount == 'Bow_iron', 'Relief has no physical edge contact with the bow'
    out['production'] = {'seat_mesh': {'Bow': mount}}
    out['edge_refusals'] = sum(a['label'] == 'refused' for a in rows)
    model = FLEET['05']
    audit.ballistics(shots, model, hull, kit, out)
    audit.check_axes('05', model, parts, kit, out)
    audit.check_deck(model, hull, kit, [a['point'] for a in rows if a['label'] == 'deck'], out)
    audit.check_sights('05', kit, hull, shots, out)
    audit.damage(shots, model, parts, kit, out, [a for a in rows if a['label'] == 'scan'])
    assert out['shots'] == 1708 and out['locks']['Helm'] == 56
    launches = [dict(origin=a['own'][0], velocity=np.subtract(a['launch'], a['own'][0]).tolist(), kind=a['kind'])
                for a in shots if a['room'] == 'Helm' and a['label'] == 'lock']
    # A capsule with the larger radius AND longer half-length overbounds
    # both packet ellipsoids and gives a conservative metre-scale margin.
    gaps = []
    for shot in launches:
        p, axis = np.asarray(shot['origin']), unit(shot['velocity'])
        assert np.allclose(p, ANCHOR, rtol=0, atol=2e-6)
        gaps.append(distance(kit.triangles, p-8*axis, p+8*axis)-.275)
    out['launch_capsule_gap_m'] = round(float(min(gaps)), 6)
    return out, launches


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--full', action='store_true')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    check.validate()
    parts = load('05')
    hull, kit = surface(parts.values()), kit_from(check.PIECE)
    result = dict(glb_sha256=hashlib.sha256(check.PIECE.read_bytes()).hexdigest(),
                  hull_sha256=hashlib.sha256(check.HULL.read_bytes()).hexdigest(),
                  triangles=len(kit.triangles), recorded=replay(kit, hull))
    old = result['glb_sha256'] == REC['glb_sha256']
    rec = result['recorded']
    print('Recorded segments:', {k:v for k,v in rec.items() if k != 'lance'})
    launches = [a for a in REC['packet_contacts'] if a['launch']]
    scars = REC['scar_contacts']
    if args.full:
        data, launches = matrix(kit, hull, parts)
        if old:
            for k in (*FIELDS, 'packet_contacts'):
                assert data[k] == REC[k], f'baseline trace differs: {k}'
        scars = scars + [s for s in data['scar_envelopes'] if s['client']=='Flight' and s not in scars]
        keys = ('shots', 'hits', 'locks', 'edge_refusals', 'axis_gaps_m', 'sight_lines', 'helmet',
                'grid_shots', 'launch_capsule_gap_m')
        result['full'] = {k: data[k] for k in keys}
        result['full']['contacts'] = {k:len(data[k]) for k in audit.FAIL + audit.DETAIL
                                       if k not in ('panels', 'scar_contacts', 'flight_walk_contacts')}
        result['full']['remaining'] = {k:data[k] for k in (*FIELDS, 'packet_contacts', 'scar_envelopes') if data[k]}
        print('Full matrix:', data['shots'], 'shots;', {k:v for k,v in result['full']['contacts'].items() if v})
    payload = dict(launches=launches, scars=scars, triangles=len(kit.triangles), glb=str(check.PIECE))
    result['flight'] = json.loads(subprocess.check_output(['node', HERE/'contacts.mjs'], cwd=ROOT,
                                  input=json.dumps(payload).encode('utf8')))
    print('Flight:', result['flight'])
    name = ('before' if old else 'after') + ('.json' if args.full else '-probes.json')
    (OUT/name).write_text(json.dumps(result, indent=2, allow_nan=False)+'\n', encoding='utf8')
    assert not rec['lance_first'], f"{rec['lance_first']} own lances strike the relief before Bow_iron"
    assert not rec['lance_crossings'] and min(a['core_gap_m'] for a in rec['lance']) > 0
    assert not rec['launch_envelope_7.5m'] and not rec['launch_envelope_8m']
    assert not result['flight']['launch_contacts'] and not result['flight']['scorch_contacts']
    if args.full:
        assert data['launch_capsule_gap_m'] > 0
        assert not any(data[k] for k in audit.FAIL) and not data['scar_envelopes'], 'remaining safety contacts'


if __name__ == '__main__':
    main()
