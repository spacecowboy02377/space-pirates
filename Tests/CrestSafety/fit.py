"""Rest-space envelopes from production models and presentation dimensions."""
import math
import numpy as np

from clearance import distance, intersects_prism, unit
from models import anchors, captain_model, require


def xyz(v):
    return np.asarray(v, float).round(6).tolist()


def along(kit, origin, direction, length, radius):
    start = np.asarray(origin)
    return float(distance(kit.triangles, start, start + length * unit(direction)) - radius)


def check_axes(key, model, meshes, kit, result):
    # Preserve the measured solid-core reserves, not a pencil ray or the
    # much larger translucent Salvos cards.
    gaps = {}
    def record(group, gap):
        gaps.setdefault(group, []).append(gap)
    for a in model['guns']:
        record('battery', along(kit, a['center'], a['direction'], 510, max(.165, max(a['size'])/2)))
    a = model['lance']
    record('lance', along(kit, a['center'], a['direction'], 510, .275))
    # Include the non-playable visual ports and gallery lamps. The full lit cross
    # section is reserved even where the simulation has no corresponding weapon.
    for name in sorted({a['mesh'] for a in model['guns']}):
        for side in (-1, 1):
            for a in anchors.battery(meshes[name], key, side):
                r = max(a['size']) / 2 if a['kind'] != 'gallery' else math.hypot(*a['size']) / 2
                record('visual_ports', along(kit, a['center'], a['direction'], 510, r))
    # Wake vertex envelopes include all corners of the glow quads, not only
    # their opaque pixels. Capsules overbound both ends; the jet starts at exit.
    for a in model['trim']:
        span = np.linalg.norm(np.subtract(a['exit'], a['center']))
        record('trim_hardware', along(kit, a['center'], a['direction'], span, a['size'][0]/2))
        record('trim_wake', along(kit, a['exit'], a['direction'], 1.35, math.sqrt(2)*2.2*.29*a['size'][0]))
    for a in model['drives']:
        if 'slats' in a:
            for slit in a['slats']:
                w, h = slit['size']
                radius = math.hypot(1.35*w/2, 2.9*h/2)
                record('drive_slit', along(kit, slit['center'], a['direction'], 4.2*1.099, radius))
        else:
            radius = max(a['size'][0]/2, math.sqrt(2)*2.2*a['coreRadius'])
            record('drive_bell', along(kit, a['center'], a['direction'], 7.2*1.099, radius))
    for a in model['driveExtras']:
        record('auxiliary', along(kit, a.get('exit', a['center']), a['direction'], 7.2*1.099, max(a['size'])/2))
    result['axis_gaps_m'] = {k: dict(count=len(g), minimum=round(min(g), 6)) for k, g in gaps.items()}
    result['geometry_errors'].extend(k + ': envelope contact' for k, g in gaps.items() if min(g) <= 0)


def check_deck(model, hull, kit, walked, result):
    deck, t = model['deck'], kit.triangles
    captain = captain_model()
    lens = np.concatenate([p for _, mat, p, _ in captain if mat == 'lens'])
    lens = lens[lens[:, 1] > 1.5]  # helmet glass, not weapon sights
    lo, hi = lens.min(0), lens.max(0)
    y = deck['plankY']
    # Clip against the whole piecewise-linear deck, including the narrower bow.
    for a, b in zip(deck['profile'], deck['profile'][1:]):
        slope = (b['halfWidth'] - a['halfWidth'])/(b['z'] - a['z'])
        sides = [(np.array([sign, 0, -slope]), a['halfWidth'] - slope*a['z']) for sign in (-1, 1)]
        width = max(a['halfWidth'], b['halfWidth'])
        if intersects_prism(t, [-width, y, a['z']], [width, y+2.1, b['z']], sides):
            result['geometry_errors'].append(f'plank {a["z"]}..{b["z"]}')
    for station in [deck['helm'], deck['spawn'], deck['boarding'], *deck['lookouts']]:
        for p in (station['seat'], station['center']):
            if intersects_prism(t, np.add(p, [-.51, 0, -.51]), np.add(p, [.51, 2.1, .51])):
                result['geometry_errors'].append(f'station {p}')
    # Standing head projection is a design check, not the (third-person) game camera.
    foot = np.array(deck['helm']['seat'], float); foot[1] = 2.1
    eye = foot + (lo+hi)/2
    reserve = along(kit, eye, [0, 0, 1], 100, np.linalg.norm(hi-lo)/2)
    block, mesh = hull.first(eye, np.array([0., 0., 1.]), 100)
    result['helmet'] = dict(eye=xyz(eye), gap_m=round(reserve, 6), base_mesh=mesh,
                            base_hit_m=round(float(block), 6) if mesh else None)
    if reserve <= 0:
        result['sight_errors'].append('captain visor forward envelope')
    # Reproduce both walk stops with actual Harbor mesh edges, NOT a body box.
    require(len(walked) == 2, 'missing deck walks')
    result['walk_stops'] = walked
    # Harbor (unlike Fleet) stores identical positions in HBR1 and GLB. Convert
    # the Flight actor to ship-local once, but leave Unity's unreflected.
    for foot in walked:
        for _, mat, raw, faces in captain:
            for client, flip in (('Flight', 1), ('Unity', -1)):
                check_pose(raw * [flip, 1, 1], faces, foot, client, mat, kit, result)


def check_pose(vertices, faces, foot, client, mat, kit, result):
    tri = vertices[faces] + foot
    keep = np.zeros(len(tri), bool)
    for sign in (-1, 1):
        region = kit.triangles[kit.triangles[:, 0, 2] * sign > 0]
        if len(region):
            keep |= ((tri.max(1) >= region.min((0, 1))) & (tri.min(1) <= region.max((0, 1)))).all(1)
    for face in tri[keep]:
        for a, b in zip(face, np.roll(face, -1, axis=0)):
            n = unit(b-a)
            hit, name = kit.first(a, n, np.linalg.norm(b-a))
            if name:
                result['deck_contacts'].append(dict(client=client, foot=foot, material=mat, crest=name, point=xyz(a+n*hit)))
                return


def check_sights(key, kit, hull, shots, result):
    # Stage.observe / OrbitalStage.FrameCamera: orbit defaults, min/default/max
    # tracked zoom, distinct lateral offsets, plus the gunner's actual sight line.
    pivot = np.array([0., 3.9 if key == '02' else 6.1, 0.])
    az, el = np.deg2rad([-88., 30.])
    orbit = np.array([np.sin(az)*np.cos(el), np.sin(el), -np.cos(az)*np.cos(el)])
    rays = {'helm default': (pivot + orbit*72, pivot)}
    for r in shots:
        if r['label'] != 'lock' and not r['label'].startswith('cross_'):
            continue
        if r['room'] == 'Helm':
            # Reflection reverses the cross product on the Flight side.
            for lateral in (-16, 17):
                focus = np.array(r['target'] if lateral == -16 else r['sight'])
                axis = unit(focus - pivot)
                for zoom in ((32, 72, 152) if lateral == -16 else (35, 72, 132)):
                    eye = pivot - axis*zoom + [0, 22, 0] + unit(np.cross([0, 1, 0], axis))*lateral
                    # Both cameras actually look at the pivot while tracking.
                    rays[f'helm {lateral} {zoom} {focus.tolist()}'] = (eye, pivot)
                    rays[f'reticle {lateral} {zoom} {focus.tolist()}'] = (eye, focus)
        elif r['kind'] in (0, 2) and (r['room'] != 'Gun' or r['kind'] == 0):
            # The scope hides one's own ship. Only the rival's crest can mask this aim point.
            muzzle, at = np.array(r['rival'][0]), np.array(r['lockAt'])
            eye = muzzle + unit(at-muzzle)*2.4
            if r['room'] == 'Lookout':
                eye += np.array(r['up'])*1.8
            rays[f"scope {r['label']} {r['room']} {r['slot']} {r['target']} {r['dial']}"] = (eye, at)
    result['sight_lines'] = len(rays)
    for label, (eye, at) in rays.items():
        n, length = unit(at-eye), np.linalg.norm(at-eye)
        hit, name = kit.first(eye, n, length)
        if name:
            old, original = hull.first(eye, n, length)
            item = dict(label=label, point=xyz(eye+n*hit), crest=name, original=original,
                        original_m=round(float(old), 5) if original else None, crest_m=round(float(hit), 5))
            # A rival whose existing hull covered the reticle is not a new blindness
            # issue. Report the new frontmost surface but do not fail the helm view.
            bucket = 'sight_errors' if hit < old else 'sights_behind_base'
            if label.startswith('scope') and original and hit < old:
                bucket = 'scope_overlays'
            result[bucket].append(item)
