"""Run offline with python -B Tests/CrestSafety/audit.py. Exit 1 on safety findings."""
import argparse
from collections import Counter
import json
from pathlib import Path
import subprocess
import numpy as np

from clearance import distance, packet_contact, unit
from damage import bind_cuts, damage, nearest
from fit import check_axes, check_deck, check_sights, xyz
from models import HERE, ROOT, EVIDENCE, GROUPS, ship, require
from traces import cut_probes, traces

FAIL = ('geometry_errors', 'deck_contacts', 'station_crossings', 'lance_crossings', 'packet_contacts',
        'incoming_crossings', 'sight_errors', 'repair_errors', 'cloth_errors', 'tear_misses',
        'scanner_contacts', 'scar_contacts', 'gun_crossings', 'flight_walk_contacts')
DETAIL = ('sights_behind_base', 'scope_overlays', 'repair_envelopes', 'panels', 'raking',
          'behind_base', 'width_only', 'raking_scars', 'scar_envelopes', 'incoming_cores', 'outgoing_cores')

# Recorded solid packet reservations (radius and half-length, metres). The
# new translucent Salvos cards have no bearing on either of these contracts.
CORES = ((.165, 1.), (.165, 2.), (.09, 1.), (.165, 7.5), (.275, 7.5))
SLIM = ((.16, 1.), (.16, 2.), (.08, 1.), (.16, 8.), (.265, 8.))


def first(surface, path, skip=0.):
    """First contact along the actual tick polyline, not the straight line to the lock."""
    delta = np.diff(path, axis=0)
    lengths = np.linalg.norm(delta, axis=1)
    lo = np.minimum(path[:-1], path[1:]); hi = np.maximum(path[:-1], path[1:])
    overlap = ((hi >= surface.lower) & (lo <= surface.upper)).all(1)
    for i in np.flatnonzero(overlap & (lengths > 0)):
        axis = delta[i]/lengths[i]
        pad = skip if i == 0 else 0.
        d, name = surface.first(path[i]+axis*pad, axis, lengths[i]-pad)
        if name:
            return dict(tick=int(i), metre=round(float(lengths[:i].sum()+d+pad), 6),
                        part=name, point=xyz(path[i]+axis*(d+pad)))


def contact(kit, hull, path, own):
    hit = first(kit, path)
    if hit is not None:
        hit['segment'] = path[hit['tick']:hit['tick']+2].tolist()
        # Don't count the initial projected muzzle itself as a blocker.
        original = first(hull, path, .0001 if own else 0.)
        hit['original'] = original
        hit['crest_first'] = not original or hit['metre'] < original['metre']
    return hit


def sweep(kit, path, radius):
    """First finite tick whose swept sphere contacts the relief, in either ship frame."""
    low = np.minimum(path[:-1], path[1:])-radius
    high = np.maximum(path[:-1], path[1:])+radius
    for i in np.flatnonzero(((high >= kit.lower) & (low <= kit.upper)).all(1)):
        mask = ((kit.hi.T >= low[i]) & (kit.lo.T <= high[i])).all(1)
        if mask.any() and distance(kit.triangles[mask], path[i], path[i+1]) <= radius:
            return int(i)


def sweep_entry(surface, path, radius, tick):
    """Locate the first contact within a known overlapping tick, including edge grazes."""
    a, b = path[tick:tick+2]
    low, high = np.minimum(a, b)-radius, np.maximum(a, b)+radius
    indices = np.flatnonzero(((surface.hi.T >= low) & (surface.lo.T <= high)).all(1))
    tri = surface.triangles[indices]
    # Prefix-segment overlap is monotone. Testing a sphere only at the midpoint
    # would miss a narrow crossing that both the midpoint and the endpoint clear.
    left, right = 0., 1.
    for _ in range(30):
        fraction = (left+right)/2
        if distance(tri, a, a+(b-a)*fraction) <= radius:
            right = fraction
        else:
            left = fraction
    centre = a+(b-a)*right
    pt, i = nearest(tri, centre)
    require(np.linalg.norm(pt-centre) <= radius+1e-7, 'missed swept contact')
    part = surface.names[np.searchsorted(surface.ends, indices[i], side='right')]
    lengths = np.linalg.norm(np.diff(path, axis=0), axis=1)
    metre = lengths[:tick].sum()+lengths[tick]*right
    return dict(tick=tick, metre=round(float(metre), 6), remaining_m=round(float(lengths.sum()-metre), 6),
                part=part, centre=xyz(centre), point=xyz(pt))


def sweep_order(kit, hull, path, radius, tick):
    entry = sweep_entry(kit, path, radius, tick)
    base_tick = sweep(hull, path, radius)
    base = None if base_tick is None else sweep_entry(hull, path, radius, base_tick)
    entry.update(radius=radius, original=base, crest_first=not base or entry['metre'] < base['metre'])
    return entry


def width(kit, path, r):
    """Reserve both complete launch ellipsoids, then sweep the wider core."""
    kind = r['kind']
    radius, _ = CORES[kind]
    axis = unit(np.array(r['launch'])-path[0])
    ext = abs(axis)*SLIM[kind][1] + radius
    launch = False
    if ((path[0]+ext >= kit.lower) & (path[0]-ext <= kit.upper)).all():
        mask = ((kit.hi.T >= path[0]-ext) & (kit.lo.T <= path[0]+ext)).all(1)
        if mask.any():
            tri = kit.triangles[mask]
            launch = any(packet_contact(tri, path[0], axis, *shape[kind]) for shape in (CORES, SLIM))
    return launch, sweep(kit, path, radius)


def describe(r):
    return dict(case=r['label'], room=r['room'], slot=r['slot'], kind=r['kind'], target=r['target'], dial=r['dial'],
                trim=[r['x'], r['y']], result=r['hit']['area'] if r['hit'] else None)


def ballistics(rows, model, hull, kit, out):
    locks = [r for r in rows if r['label'] == 'lock']
    counts = Counter(r['room'] for r in locks)
    require(counts == {'Gun': 8*3*4*7, 'Helm': 8*7, 'Lookout': 4*8*7}, 'incomplete lock matrix')
    out['locks'] = dict(counts)
    out['crossfire'] = dict(Counter(r['label'][6:] for r in rows if r['label'].startswith('cross_')))
    require(out['crossfire']=={side: 8*2*4*7 for side in out['production']['seat_mesh']}, 'incomplete raking battery matrix')
    out['grid_shots'] = sum(r['label']=='grid' for r in rows)
    require(out['grid_shots'] == 17*14*len(out['crossfire']), 'missing deliberate grid trials')
    out['edge_shots'] = sum(r['label']=='edge' for r in rows)
    require(out['edge_shots']+out['edge_refusals']==8*2*9, 'missing edge trials')
    out['drive_shots'] = sum(r['label'] in ('slit','mouth') for r in rows)
    out['shots'] = len(rows)
    out['hits'] = sum(r['hit'] is not None for r in rows)
    for r in rows:
        grid = r['label'] == 'grid'
        slot = r['slot']
        origin = model['lance']['center'] if r['room']=='Helm' else (model['guns'][slot]['center']
                 if r['room']=='Gun' else model['deck']['lookouts'][slot]['seat'])
        require(np.allclose(r['mount'], origin, rtol=0, atol=2e-6), f'wrong station {slot}')
        if r['dial'] in ('ForeSail','AftSail'):
            target = next(a['aim'] for a in model['sailHits'] if a['group']==r['dial'])
            require(np.linalg.norm(np.subtract(target, r['lockAt'])) < .001, 'off-cloth reticle')
        rival = np.array(r['rival'])
        if r['label'].startswith('cross_'):
            require(rival[0, 2]*(1 if r['label']=='cross_Bow' else -1)>0, 'wrong facing in crossing trial')
        hit = contact(kit, hull, rival, False)
        if hit:
            rec = dict(**describe(r), entry=hit, impact=r['hit']['at'] if r['hit'] else None)
            if grid:
                rec['aim_m'] = r['goal']
                out['raking'].append(rec)
            else:
                out['incoming_crossings' if hit['crest_first'] else 'behind_base'].append(rec)
        if grid:
            continue  # Incoming probes, not another weighting of near-identical launch bearings.
        inbound = sweep(kit, rival, CORES[r['kind']][0])
        require(not hit or inbound is not None, 'inbound sweep missed centre crossing')
        if inbound is not None:
            out['incoming_cores'].append(dict(**describe(r), tick=inbound, centre_crossed=bool(hit),
                entry=sweep_order(kit, hull, rival, CORES[r['kind']][0], inbound),
                segment=rival[inbound:inbound+2].tolist(), impact=r['hit']['at'] if r['hit'] else None))
        own = np.array(r['own'])
        hit = contact(kit, hull, own, True)
        if hit:
            kind = {'Helm':'lance_crossings', 'Gun':'gun_crossings', 'Lookout':'station_crossings'}[r['room']]
            out[kind].append(dict(**describe(r), entry=hit))
        launch, tick = width(kit, own, r)
        require(not hit or tick is not None, 'outbound sweep missed centre crossing')
        if launch or tick is not None:
            if tick is not None:
                out['outgoing_cores'].append(dict(packet_index=len(out['packet_contacts']),
                    entry=sweep_order(kit, hull, own, CORES[r['kind']][0], tick), segment=own[tick:tick+2].tolist()))
            item = dict(**describe(r), launch=launch, sweep_tick=tick, centre_crossed=bool(hit),
                        origin=own[0].tolist(), velocity=(np.array(r['launch'])-own[0]).tolist())
            out['packet_contacts'].append(item)
            if not hit:
                out['width_only'].append(item)


def inspect_fleet(artifacts=EVIDENCE):
    rows = traces(artifacts)
    cuts = cut_probes(artifacts)
    results = {}
    for key in GROUPS:
        model, parts, hull, kit, verified = ship(key)
        for surface in (hull, kit):
            surface.lower = surface.lo.min(1); surface.upper = surface.hi.max(1)
        cases = [r for r in rows if r['design'] == int(key)]
        walked = [r['point'] for r in cases if r['label'] == 'deck']
        shots = [r for r in cases if r['label'] not in ('deck','refused','scan')]
        out = {field: [] for field in FAIL+DETAIL}
        out['edge_refusals'] = sum(r['label']=='refused' for r in cases)
        out.update(name=model['name'], source=model['source'], production=verified, hull_triangles=len(hull.triangles),
                   kit_triangles=len(kit.triangles), kit_bounds=[xyz(kit.lower), xyz(kit.upper)])
        check_axes(key, model, parts, kit, out)
        check_deck(model, hull, kit, walked, out)
        check_sights(key, kit, hull, shots, out)
        ballistics(shots, model, hull, kit, out)
        damage(shots, model, parts, kit, out, [r for r in cases if r['label']=='scan'])
        bind_cuts(out, [c for c in cuts if c['design'] == int(key)])
        out['receipts'] = dict(Counter(r['receipt'] for r in shots))
        require(all(r['terminalFrame'] == len(r['own']) - 1 for r in shots), 'receipt outside shot timeline')
        out['launch_probes'] = [dict(**describe(r), origin=r['own'][0], life=r['launchLife'],
                                    boltId=r['boltId'], signal=r['flash'],
                                    velocity=np.subtract(r['launch'], r['own'][0]).tolist())
                                for r in shots if r['label'] != 'grid']
        out['core_shapes_m'] = dict(wide=CORES, slim=SLIM)
        results[key] = out
    flight = json.loads(subprocess.check_output(['node', HERE/'flight.mjs'], cwd=ROOT,
                        input=json.dumps(results, allow_nan=False).encode('utf8')))
    for key, r in results.items():
        probes = r.pop('launch_probes')
        require(flight[key]['salvos']['launches'] == len(probes), 'missing active launch probes')
        require(flight[key]['launch_candidates'] == sum(p['launch'] for p in r['packet_contacts']),
                'missing measured launch candidates')
        r['flight_probe'] = flight[key]
        r['flight_walk_contacts'] = flight[key]['walk_contacts']
        # Unity's primitive is an analytic envelope only. Do not fail an actual-mesh
        # assertion because an envelope touched empty space around a faceted mesh.
        confirmed = set(flight[key].pop('scar_indices'))
        r['scar_contacts'] = [s for i,s in enumerate(r['scar_envelopes']) if i in confirmed]
        r['scar_envelopes'] = [s for i,s in enumerate(r['scar_envelopes']) if i not in confirmed]
        require(len(r['scar_contacts']) == flight[key]['scars'], 'missing confirmed scorch')
    return results


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--artifacts-path', type=Path, default=EVIDENCE,
                        help='Private Roslyn workspace and new results, inside Evidence/CrestCurrent')
    artifacts = parser.parse_args().artifacts_path.resolve()
    require(artifacts.is_relative_to(EVIDENCE.resolve()), 'artifacts must stay inside Evidence/CrestCurrent')
    destination = artifacts / 'results.json'
    if destination.exists():
        parser.error('results already exist; choose a fresh --artifacts-path inside Evidence/CrestCurrent')
    data = inspect_fleet(artifacts)
    for key, result in data.items():
        errors = {field:len(result[field]) for field in FAIL if result[field]}
        print(key, result['shots'], 'shots;', result['hits'], 'impacts;', errors or 'strict checks PASS')
        print('   ',len(result['raking']), 'deliberate grid crossings;',len(result['behind_base']),
              'incidental crossings behind base;', len(result['repair_envelopes']), 'repair envelope candidates')
        incoming = result['incoming_cores']
        print('   ',len(incoming), 'incoming core contacts;', sum(v['entry']['crest_first'] for v in incoming),
              'core before base;', len(result['flight_probe']['salvos']['card_contacts']), 'optical card overlaps')
        print('   ', result['receipts'], 'gunner receipts;', len(result['cut_probes']), 'near/far placements')
    text = json.dumps(data, indent=2, allow_nan=False)
    with destination.open('x', encoding='utf8') as log:
        log.write(text + '\n')
    raise SystemExit(int(any(r[k] for r in data.values() for k in FAIL)))
