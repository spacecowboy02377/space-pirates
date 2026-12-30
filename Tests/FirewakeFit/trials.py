"""Optional single-hull supplement to check.py. No Unity, client build or kit compiler."""
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import tempfile
import sys

from check import CASES, HERE, OUT, registration, audit, damage, fit, models, surface
import traces


def single_hull():
    # Keep the original command sequence, changing only the enumeration in
    # our disposable copy. Roslyn and trace data never use the shared runs.
    src = (HERE.parent / 'CrestSafety/Trace.cs').read_text(encoding='utf-8')
    ships = 'new[]{2,5,10,24}'
    assert src.count(ships) == 1
    os.environ['DOTNET_PROCESSOR_COUNT'] = '1'
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as folder:
        work = Path(folder)
        (work/'Trace.cs').write_text(src.replace(ships,'new[]{10}'),encoding='utf-8')
        old = traces.HERE, traces.EVIDENCE
        try:
            traces.HERE = traces.EVIDENCE = work
            return traces.traces()
        finally:
            traces.HERE, traces.EVIDENCE = old


def digest(r):
    return dict(shots=r['shots'], impacts=r['hits'], grid=r['grid_shots'], sight_lines=r['sight_lines'],
                repairs=len(r['repairs']), outlets=r['deck_outlets'], timed_jobs=r['scan_jobs'],
                repair_envelopes=len(r['repair_envelopes']), scanner_contacts=len(r['scanner_contacts']),
                contacts={k:len(r[k]) for k in audit.FAIL if r[k]},
                launch_candidates=sum(v['launch'] for v in r['packet_contacts']),
                width_only=len(r['width_only']),
                first={k:sum(s['entry']['crest_first'] for s in r[k]) for k in
                       ('station_crossings','lance_crossings','incoming_crossings','raking')},
                deliberate_grid_crossings=len(r['raking']),
                deliberate_grid_first_no_sim_hit=sum(s['entry']['crest_first'] and not s['result'] for s in r['raking']))


def inspect(path, rows, parts, hull):
    pieces = [models.Mesh(n.split('_')[0],n+'/'+m,p,None,None,f) for n,m,p,f in models.glb(path)]
    kit = surface(pieces)
    shots = [r for r in rows if r['label'] not in ('deck','refused','scan')]
    model = models.FLEET['10']
    r = {k:[] for k in audit.FAIL+audit.DETAIL}
    r['edge_refusals'] = sum(v['label']=='refused' for v in rows)
    r['production'] = {'seat_mesh':{}}
    for group in ('Bow','Stern'):
        root = surface(m for m in parts.values() if m.group==group)
        seat = models.seat(root,surface(m for m in pieces if m.group==group).triangles)
        assert seat
        r['production']['seat_mesh'][group] = seat
    fit.check_sights('10',kit,hull,shots,r)
    audit.ballistics(shots,model,hull,kit,r)
    damage.damage(shots,model,parts,kit,r,[v for v in rows if v['label']=='scan'])
    return r


def main(target):
    rows = single_hull()
    assert {r['design'] for r in rows} == {10}
    assert [r['point'] for r in rows if r['label']=='deck'] == CASES['walk_stops']
    base = OUT / 'before.glb'
    assert hashlib.sha256(base.read_bytes()).hexdigest()==CASES['production']['glb_sha256']
    parts = models.load('10')
    hull = surface(parts.values())
    old = inspect(base,rows,parts,hull)
    new = inspect(target,rows,parts,hull)
    result = dict(before=digest(old),after=digest(new),sha256=hashlib.sha256(target.read_bytes()).hexdigest())
    def signatures(r,field):
        return Counter(tuple(json.dumps(v[k]) for k in ('case','room','slot','kind','target','dial','trim'))
                       for v in r[field])
    # Track membership, not just totals. Treat the intentional relief-aim grid
    # separately from ordinary play; never discard a new normal shot path.
    fields = ('gun_crossings','station_crossings','lance_crossings','packet_contacts','incoming_crossings',
              'behind_base','raking','width_only')
    result['new_cases'] = {k:sum((signatures(new,k)-signatures(old,k)).values()) for k in fields}
    result['cleared_cases'] = {k:sum((signatures(old,k)-signatures(new,k)).values()) for k in fields}
    print(json.dumps(result,indent=2))
    if '--classic' in sys.argv:
        assert result['sha256']==registration.ORIGINAL
        assert not any(result['new_cases'].values())
    else:
        assert result['sha256']==registration.REFIT['glb_sha256']
        assert not any(result['new_cases'][k] for k in fields if k!='raking')
        assert not any(new[k] for k in audit.FAIL)
        assert not new['raking_scars']
        grid = [[p['aim_m'],p['result'],p['entry']['crest_first'],p['entry']['part']] for p in new['raking']]
        assert grid==registration.REFIT['raking'], 'deliberate-graze grid changed'
        assert len(grid)<len(old['raking'])
        assert result['after']['deliberate_grid_first_no_sim_hit']<=result['before']['deliberate_grid_first_no_sim_hit']
    for key in ('gun_crossings','station_crossings','lance_crossings','incoming_crossings'):
        assert not any(v['entry']['crest_first'] for v in new[key]),key
    for key in ('gun_crossings','sight_errors','geometry_errors','repair_errors','scanner_contacts',
                'scar_envelopes','tear_misses','cloth_errors','repair_envelopes'):
        assert not new[key], key
    assert not any(p['room']=='Gun' for p in new['packet_contacts'])
    assert not any(p['launch'] and (p['room']!='Helm' or p['kind']!=4) for p in new['packet_contacts'])
    if '--save' in sys.argv:
        (registration.EVIDENCE/'trials.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8',newline='\n')
    print('PASS: no new ordinary crossing paths; sight, repair and deliberate grid checks passed.')


if __name__=='__main__':
    with registration.target() as path:
        main(path)
