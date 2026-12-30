"""Measure the four locked, modular ships. All geometry is in Unity local metres."""
import argparse
import json
import re
import sys

import numpy as np

sys.dont_write_bytecode = True
from geometry import ROOT, NAMES, STATIONS, Surface, load, require

OUTPUT = ROOT / 'Art/Anchors/fleet.json'
LOCK = {'02': 'Broadside-v2', '05': 'Broadside-v2', '10': 'Broadside-v2', '24': 'Ghost-v3'}
SIDES = (-1, 1)


def anchor(m, c, n, **extra):
    return dict(group=m.group, mesh=m.name, center=c, direction=n / np.linalg.norm(n), **extra)


def disk(m, cap, kind):
    return anchor(m, cap.center, cap.direction, kind=kind, size=[cap.radius * 2] * 2)


def battery(m, key, side):
    if key == '05':
        # No gun barrels here. Pair the two pentagonal end caps of each short lit rail.
        caps = [c for c in m.caps if len(c.rim) == 5 and c.center[0] * side > 0
                and abs(c.radius - .036) < 1e-4]
        for a, b in zip(caps[::2], caps[1::2], strict=True):
            axis = b.center - a.center
            length = np.linalg.norm(axis)
            axis /= length
            require(axis @ b.direction > .999 and axis @ a.direction < -.999, 'Unpaired lamp caps')
            normal = side * (np.array([1, 0, 0]) - axis * axis[0])
            yield anchor(m, (a.center + b.center) / 2, normal, kind='gallery',
                         size=[length, np.ptp(a.rim[:, 1])])
        return
    # Only muzzle plugs (10, 24), not backing plates, gallery windows or figureheads.
    # Keelwing's lit discs are visual ports, not modeled gun barrels.
    radii = {'02': (.31 * .42, .281 * .81), '10': (.30 * .56, .33 * .56), '24': (.195 * .56,)}[key]
    for cap in m.caps:
        if (len(cap.rim) == 10 and cap.direction[0] * side > .8 and cap.center[0] * side > 0
                and any(abs(cap.radius - r) < 1e-4 for r in radii)):
            yield disk(m, cap, 'litPort' if key == '02' else 'muzzle')


def guns(key, meshes, surface):
    result = []
    for slot in range(8):
        side = SIDES[slot % 2]
        seat = np.array([2.55 * side, 0, 10 - 6 * (slot // 2)])  # Navigation.cs World.Seat
        group = 'Bow' if seat[2] > 7 else 'Stern' if seat[2] < -7 else 'Hull'
        m = meshes[group + ('_lamp' if key in ('02', '05') else '_iron')]
        # Match in the broadside plane so tapering beam does not pull the choice forward.
        candidates = sorted(battery(m, key, side), key=lambda a: np.linalg.norm((a['center'] - seat)[1:]))
        for candidate in candidates:
            c, n = candidate['center'], candidate['direction']
            t, name = surface.first(c + n * 2, -n, 2.1)
            if name != m.name or abs(t - 2) > (.037 if key == '05' else .00001):
                continue
            if key == '05':
                candidate['center'] = c + n * (2 - t)  # hit the visible skin, not the rod axis
            require(abs(c[2] - seat[2]) < 3, f'{key} slot {slot} outside station')
            result.append(dict(slot=slot, side=side, seat=seat, **candidate))
            break
        else:
            raise ValueError(f'{key} slot {slot}: no exposed firing surface')
    return result


def drive(meshes, ion, side, ghost):
    faces = [c for c in ion.caps if c.center[0] * side > 0 and c.direction[2] < -.99]
    if ghost:
        # The three luminous faces, NOT the backing plate or keel, form a bank.
        faces.sort(key=lambda c: c.center[1])
        require(len(faces) == 3 and all(len(c.rim) == 8 for c in faces), 'Ghost louvres')
        slats = [dict(center=c.center, size=np.ptp(c.rim[:, :2], axis=0)) for c in faces]
        size = np.ptp(np.vstack([c.rim for c in faces])[:, :2], axis=0)
        return anchor(ion, faces[1].center, faces[1].direction, kind='louvres', side=side,
                      size=size, slats=slats)
    core, = [c for c in faces if len(c.rim) == 20]
    iron = meshes['Drive_iron']
    p = iron.p[iron.p[:, 0] * side > 0]
    # Open bell: the aftmost 20-gon has a repeated UV seam vertex.
    rim = p[p[:, 2] == p[:, 2].min()]
    require(len(rim) == 21 and np.allclose(rim[0], rim[-1]), 'Missing primary drive rim')
    center = rim[:-1].mean(axis=0)
    radius = np.linalg.norm(rim - center, axis=1)
    require(np.ptp(radius) < 1e-5 and np.allclose(center[:2], core.center[:2]), 'Drive not coaxial')
    return anchor(iron, center, core.direction, kind='bell', side=side, size=[2 * radius.mean()] * 2,
                  core=core.center, coreRadius=core.radius)


def nozzle(meshes, group, side, ghost):
    m = meshes[group + '_ion']
    cap, = [f for f in m.caps if f.center[0] * side > 0 and f.direction[0] * side > 0]
    c, n = cap.center, cap.direction
    jet = disk(m, cap, 'iris' if ghost else 'gimbal')
    if ghost:
        # Find both ends of the three transverse guards; don't start a pulse behind them.
        guards = [h.rim for h in meshes[group + '_iron'].caps
                  if len(h.rim) == 6 and h.radius < .04 and np.linalg.norm(h.center - c) < .5]
        require(len(guards) == 6, group + ': expected three iris guards')
        length = np.max((np.vstack(guards) - c) @ n)
    else:
        # The short cone is already modeled. Its terminal ring is the VFX continuation.
        delta = m.p[m.p[:, 0] * side > 0] - c
        along = delta @ n
        tip = delta[along > along.max() - 1e-5]
        require(len(tip) == 11 and along.max() > 0, group + ': missing ion tip')
        length = along.max()
        jet['tipRadius'] = np.linalg.norm(tip - length * n, axis=1).mean()
    # Opposing force gives positive yaw for starboard; positive pitch here means bow up.
    torque = np.cross(c, -n)
    jet.update(side=side, exit=c + length * n, yaw=int(np.sign(torque[1])), pitch=int(-np.sign(torque[0])))
    return jet


def lance(meshes, surface):
    # Guns.cs uses one position for the special, regardless of the location of the mast.
    # This is the last exit of its neutral forward ray, not a modeled barrel.
    seat = np.array([0, 3, 9])
    forward = np.array([0., 0., 1.])
    length = max(m.p[:, 2].max() for m in meshes.values()) - seat[2] + 1
    t, name = surface.first(seat + length * forward, -forward, length)
    require(name and meshes[name].group == 'Bow', 'No bow projection for the storm lance')
    return anchor(meshes[name], seat + (length - t) * forward, forward, kind='projected', seat=seat)


def helm_wheel(meshes):
    # Locate the through-axle, then measure the concentric brass hoop between its ends.
    axle = sorted([h for h in meshes['Stern_iron'].caps if len(h.rim) == 9 and
                   abs(h.center[0]) < .01 and abs(h.direction[2]) > .99], key=lambda h: h.center[2])
    rear, front = axle
    brass = meshes['Stern_brass']
    p = brass.p
    r = np.linalg.norm(p[:, :2] - rear.center[:2], axis=1)
    mask = (p[:, 2] > rear.center[2]) & (p[:, 2] < front.center[2]) & (r > .69) & (r < .82)
    require(mask.sum() == 75, 'Changed wheel topology')
    c = np.array([*rear.center[:2], np.median(p[mask, 2])])
    return anchor(brass, c, rear.direction, radius=(r[mask].max() + r[mask].min()) / 2)


UP = np.array([0., 1., 0.])


def standing(surface, group, seat, y, facing, inward):
    # Sample the center and four offsets for headroom, not just the rail footprint.
    # This is a placement probe, not a capsule collider or navigation mesh.
    offsets = ([0, .1, 0], [.23, .1, 0], [-.23, .1, 0], [0, .1, .23], [0, .1, -.23])
    for step in range(41):
        c = np.array([seat[0], y, seat[2]], dtype=float) + np.array(inward) * (step * .025)
        if not all(surface.first(c + off, UP, 1.9)[1] is None for off in offsets):
            continue
        t, name = surface.first(c + .1 * UP, -UP, .2)
        if not name or t > .145:
            continue
        # Stand on raised grating or span the narrow caulk gap at x=0, not below the planks.
        c[1] += max(0, .1 - t)
        return dict(group=group, seat=seat, center=c, direction=facing)
    raise ValueError(f'No clear station by {seat}')


def deck(meshes, surface):
    planks = np.concatenate([m.p for m in meshes.values() if m.name.endswith('_deck')])
    y, = np.unique(planks[:, 1])
    profile = [dict(z=z, halfWidth=np.abs(planks[np.isclose(planks[:, 2], z), 0]).max()) for z in STATIONS]
    roof = max(c.center[1] for c in meshes['Stern_inset'].caps if len(c.rim) == 8 and c.direction[1] > .99)
    hatches = []
    for group in ('Hull', 'Bow'):
        plate, = [c for c in meshes[group + '_iron'].caps
                  if len(c.rim) == 8 and c.direction[1] > .99 and abs(c.center[0]) < .001]
        t, name = surface.first(plate.center + .2 * UP, -UP, .21)
        require(name == group + '_inset', group + ': no grate above hatch')
        hatches.append(anchor(meshes[name], plate.center + (.2 - t) * UP, UP,
                              size=np.ptp(plate.rim[:, [0, 2]], axis=0)))
    platforms = [disk(m, c, 'mastPlatform') for m in meshes.values()
                 if m.group.endswith('Sail') and m.name.endswith('_iron') for c in m.caps
                 if len(c.rim) == 12 and c.direction[1] > .99 and c.radius > 1]
    forward, aft, right = [0, 0, 1], [0, 0, -1], [1, 0, 0]
    lookouts = [standing(surface, 'Bow', [0, 2, 15], y, forward, aft),
                standing(surface, 'Stern', [0, 2, -14], roof, aft, right),
                standing(surface, 'Hull', [4, 2, 0], y, right, [-1, 0, 0]),
                standing(surface, 'Hull', [0, 2, -7], y, aft, forward)]
    return dict(plankY=y, profile=profile, wheel=helm_wheel(meshes), hatches=hatches,
                helm=standing(surface, 'Stern', [0, 2, -10], y, forward, forward),
                spawn=standing(surface, 'Hull', [0, 2, 0], y, forward, right),
                boarding=standing(surface, 'Hull', [0, 2, 4], y, aft, right),
                lookouts=lookouts, platforms=platforms)


def cloth(meshes):
    # Pick real triangle centroids so the UV, position and local normal address
    # one intact face (not an AABB center floating in space, nor a torn-out cell).
    sails = []
    hits = []
    for group in ('ForeSail', 'AftSail'):
        for m in meshes.values():
            if m.group != group or not m.name.startswith('Curtain_'):
                continue
            tris = m.p[m.f]
            mid = tris.mean(axis=1)
            cross = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
            _, front, count = np.unique(mid, axis=0, return_index=True, return_counts=True)
            require(np.all(count == 2), m.name + ': expected paired cloth triangles')
            areas = np.linalg.norm(cross[front], axis=1) * .5
            centroid = np.average(mid[front], axis=0, weights=areas)

            def sample(target):
                i = int(front[np.argmin(np.linalg.norm(mid[front] - target, axis=1))])
                return anchor(m, mid[i], cross[i], triangle=i, uv=m.uv[m.f[i]].mean(0))

            sails.append(dict(**sample(centroid), layer='lower' if centroid[1] < 0 else 'upper',
                              min=m.p.min(0), max=m.p.max(0), area=areas.sum()))
        # Match fire control at exported precision. Do not aim between panels or at a wing.
        upper = [s for s in sails if s['group'] == group and s['layer'] == 'upper']
        require(upper, group + ': missing upper curtain')
        primary = max(upper, key=lambda s: round(float(s['area']), 6))
        hit = {k: primary[k] for k in ('group', 'mesh', 'center', 'direction', 'triangle', 'uv')}
        hits.append(dict(**hit, aim=primary['center']))
    return sails, hits


def propulsion(key, meshes):
    ghost = key == '24'
    ion = meshes['Drive_ion']
    drives = [drive(meshes, ion, side, ghost) for side in SIDES]
    trim = [nozzle(meshes, group, side, ghost) for group in ('Bow', 'Stern') for side in SIDES]
    extras = []
    if key == '05':
        # The main bell partly masks each small emitter. Keep the physical hub for
        # identification, but pulse from the midpoint of the exposed upper chord.
        hardware = Surface(m for m in meshes.values() if m.group == 'Drive')
        for cap in ion.caps:
            if len(cap.rim) != 12 or cap.direction[2] >= 0:
                continue
            a = disk(ion, cap, 'auxiliary')
            low, top = cap.center[1], cap.rim[:, 1].max()
            high = top
            for _ in range(20):
                y = (low + high) / 2
                p = cap.center + (y - cap.center[1]) * UP
                _, name = hardware.first(p + cap.direction, -cap.direction, 1.01)
                if name == ion.name:
                    high = y
                else:
                    low = y
            require(cap.center[1] < high < top, 'Expected partially exposed auxiliary')
            a.update(exit=cap.center + ((high + top) / 2 - cap.center[1]) * UP, exitHeight=top - high)
            extras.append(a)
    elif key == '10':
        flux = meshes['Drive_flux']
        lens, = [c for c in flux.caps if len(c.rim) == 14 and c.direction[2] < 0]
        extras = [disk(flux, lens, 'steeringLens')]
    return drives, trim, extras


def build():
    approved = json.loads((ROOT / 'Art/Locked/approved.json').read_text(encoding='utf-8'))
    fleet = {}
    for key, source in LOCK.items():
        name = NAMES[int(key)]
        require(approved[key]['name'] == name and approved[key]['source'] == source, key + ': lock')
        m = load(key)
        surface = Surface(m.values())
        drives, trim, extras = propulsion(key, m)
        sails, hits = cloth(m)
        bounds = dict(min=surface.lo.min(1), max=surface.hi.max(1))
        fleet[key] = dict(name=name, source=source, bounds=bounds,
                          guns=guns(key, m, surface), lance=lance(m, surface),
                          drives=drives, driveExtras=extras, trim=trim,
                          sails=sails, sailHits=hits, deck=deck(m, surface))
    return fleet


def numbers(x):
    if isinstance(x, dict):
        return {k: numbers(v) for k, v in x.items()}
    if isinstance(x, (list, np.ndarray)):
        return [numbers(v) for v in x]
    if isinstance(x, (float, np.floating)):
        rounded = round(float(x), 6)
        return int(rounded) if rounded.is_integer() else rounded
    return int(x) if isinstance(x, np.integer) else x


def encode(fleet):
    text = json.dumps(numbers(fleet), allow_nan=False, indent=2)
    # Keep vectors on one line and object fields diffable.
    text = re.sub(r'\[\s*[-\d.,eE+\s]+\]', lambda m: '[' + ', '.join(
        part.strip() for part in m[0][1:-1].split(',')) + ']', text)
    return (text + '\n').encode('utf-8')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='verify without writing')
    args = parser.parse_args()
    fleet = build()
    expected = encode(fleet)
    if args.check:
        if not OUTPUT.exists() or OUTPUT.read_bytes() != expected:
            parser.error(f'Stale or absent {OUTPUT}; regenerate without --check')
    else:
        OUTPUT.parent.mkdir(parents=True, exist_ok=True)
        temp = OUTPUT.with_suffix('.json.new')
        temp.write_bytes(expected)
        temp.replace(OUTPUT)
    print(('Verified' if args.check else 'Wrote'), OUTPUT, len(expected), 'bytes')
    for key, ship in fleet.items():
        print(key, ship['name'], ' / '.join(f'{len(ship[k])} {k}' for k in ('guns','drives','trim','sails')))


if __name__ == '__main__':
    main()
