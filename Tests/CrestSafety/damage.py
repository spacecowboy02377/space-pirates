"""Physical vs presented hits. A renderer relocation is not a changed simulation hit."""
import json
import math
import numpy as np

from clearance import distance, intersects_prism, point_dist2, unit
from fit import xyz
from models import ART, require


def nearest(tri, p):
    # Orthogonal projection inside the nearest face, otherwise its closest edge.
    index = np.argmin(point_dist2(tri, p))
    a, b, c = tri[index]
    n = unit(np.cross(b-a, c-a))
    q = p - n*np.dot(p-a, n)
    e = np.roll(tri[index], -1, axis=0) - tri[index]
    if (np.cross(e, p-tri[index]) @ n >= 0).all():
        return q, int(index)
    t = [np.clip(np.dot(p-v, d)/np.dot(d, d), 0, 1) for v, d in zip(tri[index], e)]
    return min(tri[index]+np.asarray(t)[:, None]*e, key=lambda v: np.linalg.norm(v-p)), int(index)


def panel_hit(row, model, parts, result):
    name, hit = row['label'], row['hit']
    aim = next(s for s in model['sails'] if s['mesh'] == name)
    if not hit or hit['area'] != aim['group']:
        result['cloth_errors'].append(dict(panel=name, hit=hit))
        return
    p = np.array(hit['at'])
    m = parts[name]
    faces = m.p[m.f]
    q, i = nearest(faces, p)
    aim_error = np.linalg.norm(p-aim['center'])
    if aim_error >= .9:  # Same contract as Tests/Geometry/Cloth.cs, not a fitted crest tolerance.
        result['cloth_errors'].append(dict(panel=name, distance=float(aim_error)))
    # Both clients project the unmodified hit onto the closest clean triangle
    # across this bank. Compare against the intended panel independently.
    def pick(piece):
        pt = q if piece is m else nearest(piece.p[piece.f], p)[0]
        return np.sum((pt-p)**2), piece.name, pt
    _, selected, centre = min((pick(piece) for piece in parts.values()
                               if piece.group == hit['area'] and piece.name.startswith('Curtain_')),
                              key=lambda row: row[0])
    # Prediction only: a point on a clean sheet says nothing about which faces
    # the managed client actually removed or which shader samples are discarded.
    mid = faces.mean(1)
    pair = np.flatnonzero(np.linalg.norm(mid-mid[i], axis=1) < 1e-6)
    require(len(pair) == 2, name + ' front/back')
    result['panels'].append(dict(panel=name, area=hit['area'], loss=hit['loss'], actual=hit['at'],
        selected=selected, tear=xyz(centre), pair=pair.tolist(), aim_error_m=round(float(aim_error), 5),
        panel_error_m=round(float(np.linalg.norm(q-p)), 5), tear_offset_m=round(float(np.linalg.norm(p-centre)), 5)))
    if selected != name:
        result['tear_misses'].append(name)


def bind_cuts(result, cuts):
    """Join the independent client runs to the actual lance hits, not merely panel names."""
    result['cut_probes'] = cuts
    for cut in cuts:
        if not cut['ok']:
            result['tear_misses'].append({k: cut[k] for k in ('name', 'trial', 'level')})
    lances = {(cut['name'], cut['level']): cut for cut in cuts if cut['trial'] == 'lance'}
    for panel in result['panels']:
        name = panel['panel']
        for level in ('near', 'far'):
            cut = lances[name, level]
            require((cut['hit'], cut['loss'], cut['area']) == (panel['actual'], panel['loss'], panel['area']),
                    f'{name}: not the same physical lance hit')
        near = lances[name, 'near']
        require(near['pair'] == panel['pair'], name + ': inconsistent near faces')
        panel.update(flight_cut=near['flight']['worst'] < 0, unity_cut_sides=near['unity_sides'])
        if np.linalg.norm(np.subtract(near['anchor'], panel['tear'])) >= 2e-5:
            result['tear_misses'].append(name + ': managed anchor off independently projected panel')


def robot_bounds():
    # A full revolution of the applicator (installed with local Y along the normal).
    robot = json.loads((ART / 'Fitout/robot.json').read_bytes())
    require(all(p['bank'] == 0 for p in robot), 'recompute inclined robot bounds')
    radius = max(math.hypot(p['x'], p['z']) + math.hypot(p['w'], p['d'])/2 for p in robot)
    top = max(p['y'] + p['h']/2 for p in robot) + .16 + .058
    return radius, math.hypot(2.38/2, .84+.032/2), top


def scanner(tri, outlet, jobs, result):
    # The circle reserved by the scanner is only a broad phase. Test the actual
    # moving rectangular bar in each client's basis during a real patch interval.
    q = tri - outlet
    reach = distance(q, [0, -10, 0], [0, 10, 0])
    for r in jobs:
        h = r['hit']
        if tuple(h['outlet']) != outlet:
            continue
        job = h['patch']
        for client, sign in (('Unity', 1), ('Flight', -1)):
            frame = np.arange(job['active'], job['end'])
            if sign < 0:
                frame = frame[frame % 3 == 0]  # 10 Hz snapshot cadence
                theta, lift, y = frame*.044, frame*.17, frame*.21
            else:
                time = frame.astype('f') * np.float32(1/30)
                theta, lift, y = np.deg2rad(time*86), time*5, time*6.3
            offset, bob = .84*np.sin(y), .29+.058*np.sin(lift)
            for i in np.flatnonzero(np.hypot(1.19, abs(offset)+.016) >= reach):
                c, s = np.cos(theta[i]), np.sin(theta[i])
                basis = np.array([[-c, s, 0], [0, 0, 1], [sign*s, sign*c, 0]])
                box = q @ basis - [0, offset[i], bob[i]]
                if intersects_prism(box, [-1.19,-.016,-.02], [1.19,.016,.02]):
                    result['scanner_contacts'].append(dict(client=client, outlet=outlet, frame=int(frame[i]),
                        impact=h['at'], area=h['area'], delay=r['delay'], target=r['target'],
                        interval=[job['active'], job['end']]))


def scorch(r, kit, result):
    # Exterior wounds: the flattened sphere points along +/-X, except on the
    # keel (-Y) and drive (-Z). A sail hit has no scorch renderer.
    h = r['hit']
    if h['area'].endswith('Sail'):
        return
    p = np.array(h['at'])
    if np.any(p < kit.lower-.82) or np.any(p > kit.upper+.82):
        return
    normal = {'Keel':1, 'Drive':2}.get(h['area'], 0)
    axes = ((2, 1, 0), (0, 2, 1), (0, 1, 2))[normal]
    for client, size in (('Flight', [.82,.635,.14]), ('Unity', [.815,.635,.115])):
        extent = np.array(size)[np.argsort(axes)]
        mask = ((kit.hi.T >= p-extent) & (kit.lo.T <= p+extent)).all(1)
        if not mask.any():
            continue
        scaled = (kit.triangles[mask]-p)[:, :, axes]/size
        if point_dist2(scaled, np.zeros(3)).min() <= 1:
            bucket = 'raking_scars' if r['label']=='grid' else 'scar_envelopes'
            result[bucket].append(dict(client=client, case=r['label'], room=r['room'], slot=r['slot'],
                                       kind=r['kind'], target=r['target'], dial=r['dial'], impact=h['at'], area=h['area']))


def damage(rows, model, parts, kit, result, jobs):
    body, radius, top = robot_bounds()
    result['scanner_m'] = dict(body_radius=body, scan_radius=radius, height=top)
    result['scan_jobs'] = len(jobs)
    require(len(jobs) == 54 and all(r['hit'] and r['hit']['patch'] for r in jobs), 'missing scan trials')
    result['repairs'] = {}
    mouths = [a['center'] for a in model['drives']]
    slits = [s['center'] for a in model['drives'] for s in a.get('slats', [])]
    markers = set()
    require(sorted(r['label'] for r in rows if r['label'].startswith('Curtain_')) ==
            sorted(s['mesh'] for s in model['sails']), 'incomplete curtain coverage')
    for r in rows + jobs:
        h, label = r['hit'], r['label']
        if label.startswith('Curtain_'):
            panel_hit(r, model, parts, result)
        elif label in ('mouth', 'slit'):
            target = (mouths if label == 'mouth' else slits).pop(0)
            if not h or h['area'] != 'Drive' or np.linalg.norm(np.subtract(h['at'], target)) >= (.35 if label == 'mouth' else .15):
                result['geometry_errors'].append(dict(drive=target, impact=h))
        if not h:
            continue
        if label != 'scan':
            scorch(r, kit, result)
        patch = h['patch']
        if patch:
            if label != 'scan':
                result['repairs'][h['area']] = h
            if not patch['restored'] or patch['elapsed']-patch['walk'] != 90+450:
                result['repair_errors'].append(dict(room=h['area'], patch=patch))
        if h['area'] != 'Keel':
            z = np.clip(h['at'][2], -8.4, 14.8)
            beam = 3.35-max(0, z-7)*.161-.27
            expected = [np.clip(h['at'][0], -beam, beam), 2.12, z]
            if not np.allclose(h['outlet'], expected, rtol=0, atol=2e-6):
                result['repair_errors'].append(dict(outlet=h['outlet'], expected=expected))
            markers.add(tuple(h['outlet']))
    require(not mouths and not slits and len(result['repairs']) == 7, 'incomplete drive/repair coverage')
    result['deck_outlets'] = len(markers)
    # Above the weather deck: decompose the rotating tool into scanner and body
    # envelopes. Below-deck cabin indicators are in a separate cutaway scene.
    t = kit.triangles
    lo, hi = t.min(1), t.max(1)
    for p in sorted(markers):
        # For the deck-facing scan the plane is XZ. Skip by interval and radius,
        # then reject triangles wholly outside the full radial sweep.
        x, y, z = p
        if y+top < lo[:, 1].min() or y-.01 > hi[:, 1].max() or z+radius < lo[:, 2].min():
            continue
        for start, end, size in ((-.01, .2, 1.01), (.16-.058, top, body), (.16-.058+.11, .16+.058+.15, radius)):
            mask = ((hi >= [x-size, y+start, z-size]) & (lo <= [x+size, y+end, z+size])).all(1)
            if not mask.any():
                continue
            # The distance to the infinite axis is a conservative rejection test
            # for triangles whose axial extents include the scan slab.
            if distance(t[mask], [x, y-10, z], [x, y+10, z]) <= size:
                result['repair_envelopes'].append(dict(outlet=p, height=[start, end], radius=size))
                if size == radius:
                    scanner(t[mask], p, jobs, result)
                else:
                    result['repair_errors'].append(dict(unresolved_envelope=p, height=[start, end], radius=size))
