"""Verify the Firewake source mesh directly, without touching either client bake."""
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

os.environ['OPENBLAS_NUM_THREADS'] = os.environ['OMP_NUM_THREADS'] = '1'
sys.dont_write_bytecode = True
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/FirewakeFit'
TARGET = OUT/'before.glb' if '--before' in sys.argv else ROOT/'Art/Heraldry/10/10.glb'
CASES = json.loads((HERE / 'cases.json').read_bytes())
sys.path.insert(0, str(HERE.parent / 'CrestSafety'))
import audit
import clearance
import damage
import fit
import models
import registration


def surface(meshes):
    obj = models.Surface(meshes)
    obj.lower = obj.lo.min(1)
    obj.upper = obj.hi.max(1)
    return obj


def planar_offset(tri, back, front, inset):
    """Distance of every XZ-projected triangle to the entire convex reachable region.

    Navigation.WalkBeam: straight sides then a 0.161 taper. Damage.Hit uses
    the same taper inset by 27 cm. Treat vertical extent as unbounded here;
    this is stricter than testing only at the blade or scanner's height.
    """
    beam = 3.35-inset
    nose = beam - (front-7)*.161
    planes = [(np.array([sign, 0, .161]), beam+7*.161) for sign in (-1, 1)]
    if clearance.intersects_prism(tri, [-beam,-30,back], [beam,30,front], planes):
        return 0.
    poly = np.array([[-beam,back],[beam,back],[beam,7],[nose,front],[-nose,front],[-beam,7]])
    # For disjoint projections a minimum is attained at a vertex of at least
    # one polygon. Test all region corners against faces, then vice versa.
    vertices = tri.reshape(-1,3)[:, ::2]
    gap = np.inf
    for (x,z), end in zip(poly, np.roll(poly,-1,axis=0)):
        corner = clearance.distance(tri, [x,-30,z], [x,30,z])
        e, r = end-[x,z], vertices-[x,z]
        t = np.clip((r@e)/(e@e),0,1)
        gap = min(gap, corner, np.linalg.norm(r-t[:,None]*e,axis=1).min())
    return float(gap)


def envelopes(tri):
    vertices = np.vstack([p for _,_,p,_ in models.captain_model()])
    r = np.hypot(vertices[:,0],vertices[:,2])
    blade = float(r.max())
    # Both Fencing.Body poses: maximum walking pitch .123+.018, roll .043,
    # height 1+.016-.006. The idle contribution is smaller, blended with walk.
    # Yaw preserves horizontal distance. Tilt can add at most the horizontal
    # projection of each vertex's scaled Y. No attack or flinch assumed.
    tilt = np.hypot(np.sin(.141), np.sin(.043))
    stride = float((r + 1.010*abs(vertices[:,1])*tilt).max())
    body, scan, _ = damage.robot_bounds()
    walk = planar_offset(tri, -9.2, 15.4, 0)
    outlet = planar_offset(tri, -8.4, 14.8, .27)
    return dict(foot_to_crest=walk, captain_bind_radius=blade, captain_yaw_gap=walk-blade,
                captain_walk_radius_bound=stride, captain_walk_gap=walk-stride,
                outlet_to_crest=outlet, scanner_radius=scan, scanner_gap=outlet-scan,
                body_radius=body, body_gap=outlet-body)


def scan_replay(tri):
    results = []
    for r in CASES['scanner_contacts']:
        # Exercise the actual finite scanner cuboid at the recorded frame.
        # Narrow the interval, not the mesh or the dimensions of the scanner.
        i = r['frame']
        assert r['interval'][0] <= i < r['interval'][1]
        assert r['client'] == 'Unity' or i%3 == 0
        p = tuple(r['outlet'])
        hit = dict(outlet=p, at=r['impact'], area=r['area'], patch=dict(active=i,end=i+1))
        job = dict(hit=hit, delay=r['delay'], target=r['target'])
        checks = {'scanner_contacts': []}
        damage.scanner(tri, p, [job], checks)
        results.append(dict(client=r['client'],frame=i,hit=any(x['client']==r['client'] for x in checks['scanner_contacts'])))
    return results


def recast(kit):
    # Use the saved *finite* segments and the original cumulative vessel-first
    # distances; the saved grid includes paths through both ends of the ship.
    summary = {}
    for field in ('lance_crossings','station_crossings','raking'):
        counts = Counter(recorded=len(CASES[field]), crossed=0, first=0, first_without_sim_hit=0, shifted=0)
        for row in CASES[field]:
            entry = row['entry']
            a,b = np.array(entry['segment'])
            d, mesh = kit.first(a,clearance.unit(b-a),np.linalg.norm(b-a))
            if mesh is None:
                continue
            counts['crossed'] += 1
            start = entry['metre'] - np.linalg.norm(a-entry['point'])
            if abs(start+d-entry['metre']) > 1e-5 or mesh != entry['part']:
                counts['shifted'] += 1
            if not entry['original'] or start+d < entry['original']['metre']:
                counts['first'] += 1
                counts['first_without_sim_hit'] += row['result'] is None
        summary[field] = dict(counts)
    return summary


def inspect(target=TARGET):
    src = hashlib.sha256(target.read_bytes()).hexdigest()
    original = src == CASES['production']['glb_sha256']
    parts = models.load('10')
    hull = surface(parts.values())
    pieces = [models.Mesh(n.split('_')[0],n+'/'+m,p,None,None,f) for n,m,p,f in models.glb(target)]
    kit = surface(pieces)
    model = models.FLEET['10']
    out = {k:[] for k in audit.FAIL+audit.DETAIL}
    fit.check_axes('10',model,parts,kit,out)
    fit.check_deck(model,hull,kit,CASES['walk_stops'],out)
    flight = json.loads(subprocess.check_output(['node', HERE/'flight.mjs', target], cwd=ROOT))
    assert flight['triangles'] == len(kit.triangles)
    assert [p['foot'] for p in flight['walk']] == CASES['walk_stops']
    scans = scan_replay(kit.triangles)
    assert [p['frame'] for p in flight['scanner']] == [r['frame'] for r in scans if r['client']=='Flight']
    assert len(scans)==23 and len(flight['scanner'])==5 and len(flight['legacyLaunch'])==len(flight['salvos'])==24
    shots = recast(kit)
    # Compare the entire broadside die (including material boundaries), not
    # just a bounding box. GLB X is the relief axis, independent of Y and Z.
    yz = hashlib.sha256()
    for piece in pieces:
        yz.update(piece.name.encode())
        yz.update(piece.p[piece.f][:,:,1:].astype('<f4').tobytes())
    result = dict(glb_sha256=src, broadside_sha256=yz.hexdigest(), triangles=len(kit.triangles),
                  bounds=[kit.lower.tolist(),kit.upper.tolist()],
                  saved_blade_point_gaps_m=[float(clearance.distance(kit.triangles,p['point'],p['point']))
                                            for p in CASES['deck_contacts']],
                  axes=out['axis_gaps_m'], helmet=out['helmet'], station_errors=out['geometry_errors'],
                  sight_errors=out['sight_errors'], bind_hits=out['deck_contacts'],
                  envelopes_m=envelopes(kit.triangles), scans=scans, flight=flight, segments=shots)
    walk = [x['foot'] for x in flight['walk'] if x['hit']]
    hits = Counter(x['client'] for x in scans if x['hit'])
    if original:
        # The pre-change control must reproduce the failure, not merely run.
        assert result['bind_hits']==CASES['deck_contacts'] and walk==CASES['flight_walk_contacts']
        assert all(x['hit'] for x in scans+flight['scanner']+flight['legacyLaunch'])
        assert all(r['recorded']==r['crossed'] and not r['shifted'] for r in shots.values())
    errors = []
    for key in ('station_errors','sight_errors','bind_hits'):
        if result[key]: errors.append(key)
    if walk: errors.append('Flight posed blade')
    if hits or any(p['hit'] for p in flight['scanner']): errors.append('scanner')
    for key in ('captain_yaw_gap','captain_walk_gap','scanner_gap','body_gap'):
        if result['envelopes_m'][key] <= 0: errors.append(key)
    for key in ('lance_crossings','station_crossings'):
        if shots[key]['first']: errors.append(key+' before hull')
    if not original:
        control = json.loads((OUT/'before.json').read_bytes())
        assert control['glb_sha256']==CASES['production']['glb_sha256']
        classic = '--classic' in sys.argv
        expected = control if classic else registration.REFIT
        for key in ('bounds','broadside_sha256','triangles'):
            if result[key]!=expected[key]: errors.append('profile drift: '+key)
        controls = [control]
        if not classic:
            registration.check(target)
            if src!=expected['glb_sha256']: errors.append('export drift')
            prior = json.loads((OUT/'after.json').read_bytes())
            assert prior['glb_sha256']==registration.ORIGINAL
            controls.append(prior)
            for key in ('captain_yaw_gap','captain_walk_gap','scanner_gap','body_gap'):
                if result['envelopes_m'][key]<prior['envelopes_m'][key]: errors.append('lost margin: '+key)
            for a,b in zip(result['saved_blade_point_gaps_m'],prior['saved_blade_point_gaps_m'],strict=True):
                if a<b: errors.append('lost blade margin')
            if any(p['hit'] for p in flight['legacyLaunch']): errors.append('solid launch overlap')
            for key,count in (('lance_crossings',13),('station_crossings',15)):
                if shots[key]['recorded']!=count or shots[key]['crossed']: errors.append('uncleared '+key)
        for baseline in controls:
            for key,prior in baseline['axes'].items():
                now = result['axes'][key]
                if now['count']!=prior['count'] or now['minimum']<prior['minimum']:
                    errors.append('lost clearance: '+key)
            if result['helmet']['gap_m']<baseline['helmet']['gap_m']: errors.append('lost visor clearance')
        if min(result['saved_blade_point_gaps_m'])<=0: errors.append('recorded blade point still touches')
    print('Bind hits:',len(result['bind_hits']),'posed Flight:',walk,'scanner:',dict(hits),
          'posed Flight scans:',sum(p['hit'] for p in flight['scanner']))
    print('Whole-region margins (m):',result['envelopes_m'])
    print('Recorded finite segments:',shots)
    for k in ('legacyLaunch','salvos'):
        print('Flight',k,'overlaps:',sum(p['hit'] for p in flight[k]),'of',len(flight[k]))
    result['deck_fit_failures'] = errors
    if errors: raise SystemExit('FAIL: '+', '.join(errors))
    if '--save' in sys.argv:
        path = registration.EVIDENCE/'fit.json'
        path.write_text(json.dumps(result,indent=2,allow_nan=False)+'\n',encoding='utf-8',newline='\n')
    print('PASS: deck fit, scanner sweep, station and axis reserves')


if __name__=='__main__':
    with registration.target() as path:
        inspect(path)
