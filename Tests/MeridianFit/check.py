"""CPU-only Keelwing source-kit regression. No bake, GLB writes, Unity or client build."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import sys
import subprocess

os.environ['OPENBLAS_NUM_THREADS'] = '1'
os.environ['OMP_NUM_THREADS'] = '1'
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/MeridianFit'
ART = ROOT / 'Art/Heraldry/02'
sys.path[:0] = [str(ART), str(ROOT / 'Tests/CrestSafety')]
import proof  # Load the local kit reader before the shipyard adds its own proof module.
import audit
import clearance
import damage
import models
import traces


def surface(meshes):
    obj = models.Surface(meshes)
    obj.lower = obj.lo.min(1)
    obj.upper = obj.hi.max(1)
    return obj


def crest(path):
    return surface(models.Mesh('Bow', name+'/'+mat, p, None, None, f)
                   for name, mat, p, f in models.glb(path))


def segment_test(kit, data):
    results = {}
    for name in ('incoming_crossings', 'station_crossings', 'raking'):
        entries = [r['entry'] for r in data[name]]
        hits, gaps = [], []
        for i, e in enumerate(entries):
            p, q = np.array(e['segment'])
            gap = clearance.distance(kit.triangles, p, q)
            gaps.append(gap)
            if gap == 0:
                hits.append(i)
        results[name] = {'total':len(entries), 'hit_indices':hits, 'min_gap_m':round(float(min(gaps)),6)}
    return results


def scorch_test(kit, data):
    results = {}
    for key, samples in [('confirmed_Flight', data['scar_contacts']),
                         ('other_envelopes', data['scar_envelopes']), ('grid', data['raking_scars'])]:
        residuals = []
        for i, s in enumerate(samples):
            trial = dict(label=s['case'], hit=dict(area=s['area'], at=s['impact']),
                         **{k:s[k] for k in ('room','slot','kind','target','dial')})
            out = {'scar_envelopes':[], 'raking_scars':[]}
            damage.scorch(trial, kit, out)
            if any(r['client']==s['client'] for r in out['scar_envelopes']+out['raking_scars']):
                residuals.append(i)
        results[key] = {'total':len(samples), 'envelope_indices':residuals}
    return results


def inbound_cores(kit, shots):
    """Conservative spherical front-end cores swept over finite rival-frame ticks."""
    touched = []
    margin = .5  # Guaranteed lower bound for skipped segments/triangles.
    ordinary = [r for r in shots if r['label']!='grid']
    for row in ordinary:
        path = np.array(row['rival'])
        radius = (.165, .165, .09, .165, .275)[row['kind']]
        reach = radius + max(margin, 0.)
        lo = np.minimum(path[:-1], path[1:])-reach
        hi = np.maximum(path[:-1], path[1:])+reach
        collided = False
        for i in np.flatnonzero(((lo<=kit.upper) & (hi>=kit.lower)).all(1)):
            near = ((kit.lo.T<=hi[i]) & (kit.hi.T>=lo[i])).all(1)
            if not near.any():
                continue
            gap = clearance.distance(kit.triangles[near], path[i], path[i+1]) - radius
            margin = min(margin, gap)
            if gap <= 0 and not collided:
                touched.append(dict(**audit.describe(row), tick=int(i), segment=path[i:i+2].tolist()))
                collided = True
    return dict(ordinary=len(ordinary), gap_m_capped_at_half=round(float(margin),6), contacts=touched)


def replay(kit, rows, hull, parts):
    fleet = models.FLEET['02']
    out = {key:[] for key in audit.FAIL+audit.DETAIL}
    out['edge_refusals'] = sum(r['label']=='refused' for r in rows)
    out['production'] = {'seat_mesh':{'Bow':models.seat(surface(m for m in parts.values() if m.group=='Bow'),kit.triangles)}}
    assert out['production']['seat_mesh']['Bow']
    shots = [r for r in rows if r['label'] not in ('refused','scan','deck')]
    audit.ballistics(shots, fleet, hull, kit, out)
    out['inbound_cores'] = inbound_cores(kit, shots)
    audit.check_axes('02', fleet, parts, kit, out)
    audit.check_deck(fleet, hull, kit, [r['point'] for r in rows if r['label']=='deck'], out)
    audit.check_sights('02', kit, hull, shots, out)
    damage.damage(shots, fleet, parts, kit, out, [r for r in rows if r['label']=='scan'])
    return out


def flight_test(path, rows, raw):
    impacts = [dict(area=r['hit']['area'], impact=r['hit']['at'], grid=r['label']=='grid',
                    room=r['room'], dial=r['dial'], case=r['label'], slot=r['slot'], kind=r['kind'], target=r['target'])
               for r in rows if r['label'] not in ('refused','deck','scan') and r['hit']
               and not r['hit']['area'].endswith('Sail')]
    payload = dict(files={'original':str(OUT/'original.glb'), 'current':str(path)},
                   impacts=impacts, segments=[r['entry']['segment'] for r in raw['incoming_crossings']])
    result = json.loads(subprocess.check_output(['node','--no-warnings',Path(__file__).with_name('flight.mjs')],
                        input=json.dumps(payload).encode(), cwd=ROOT))
    result['counts'] = dict(Counter('grid' if r['grid'] else 'ordinary' for r in impacts))
    for name in ('original','current'):
        rec = result[name]
        print('Flight', name, {k:len(v) for k,v in rec.items() if k!='faces'})
        for k in ('burn','ring','gridBurn','gridRing'):
            rec[k] = [impacts[i] for i in rec[k]]
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--full', action='store_true', help='replay authoritative simulation in a private temp directory')
    parser.add_argument('--baseline', action='store_true', help='exercise archived original (collision assertions must fail)')
    args = parser.parse_args()
    path = OUT/'original.glb' if args.baseline else proof.KIT
    raw = json.loads((OUT/'witnesses.json').read_bytes())
    assert hashlib.sha256((OUT/'original.glb').read_bytes()).hexdigest() == raw['production']['glb_sha256']
    kit = crest(path)
    seg = segment_test(kit, raw)
    burn = scorch_test(kit, raw)
    print('Original segments hit', {k:len(v['hit_indices']) for k,v in seg.items()})
    print('Scorch candidates', {k:len(v['envelope_indices']) for k,v in burn.items()})
    if not args.full:
        assert not seg['incoming_crossings']['hit_indices'], 'original end-on segments strike crest'
        assert not burn['confirmed_Flight']['envelope_indices'], 'original Flight scorch envelopes touch crest'
        assert not burn['other_envelopes']['envelope_indices'], 'other original scorch candidates touch crest'
        return
    traces.EVIDENCE = OUT
    rows = [r for r in traces.traces() if r['design']==2]
    parts = models.load('02')
    hull = surface(parts.values())
    out = replay(kit, rows, hull, parts)
    counts = {k:len(out[k]) for k in audit.FAIL+audit.DETAIL if out[k]}
    print(out['shots'], 'shots;', counts)
    print('Incoming first', Counter((r['case'],r['room'],r['dial']) for r in out['incoming_crossings']))
    print('Scorches', Counter((r['client'],r['area']) for r in out['scar_envelopes']))
    result = {'full':args.full,'crest_sha256':hashlib.sha256(path.read_bytes()).hexdigest(),
              'hull_sha256':hashlib.sha256(proof.SHIP.read_bytes()).hexdigest(),
              'original_segments':seg, 'original_scorches':burn,'replay':out}
    result['flight'] = flight_test(path, rows, raw)
    (OUT / ('baseline.json' if args.baseline else 'results.json')).write_text(json.dumps(result,indent=2,allow_nan=False))
    assert out['shots']==1712 and len(raw['incoming_crossings'])==31 and len(raw['scar_contacts'])==141
    before, after = result['flight']['original'], result['flight']['current']
    def cases(records):
        return Counter((r['case'], r['room'], r['slot'], r['kind'], tuple(r['target']), r['dial'],
                        r['area'], tuple(r['impact'])) for r in records)
    assert len(before['segments'])==31 and cases(before['burn'])==cases(raw['scar_contacts'])
    assert not after['segments'] and not after['burn'] and not after['ring'], 'Flight model still overlaps'
    assert not out['inbound_cores']['contacts'], 'incoming projectile width brushes crest'
    assert not seg['incoming_crossings']['hit_indices'], 'original end-on segments strike crest'
    assert not burn['confirmed_Flight']['envelope_indices'], 'original Flight scorch envelopes touch crest'
    for field in ('incoming_crossings','scar_envelopes','lance_crossings','gun_crossings','geometry_errors',
                  'sight_errors','deck_contacts','scanner_contacts'):
        assert not out[field], field
    assert not any(r['entry']['crest_first'] for r in out['station_crossings']), 'new outgoing obstruction'
    assert not any(r['launch'] for r in out['packet_contacts']), 'launch packet overlaps kit'
    assert not any(r['entry']['crest_first'] and not r['result'] for r in out['raking']), 'new grid false hit'


if __name__ == '__main__':
    main()
