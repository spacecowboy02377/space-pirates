"""Derive the weather-deck cut from the modelling operations, without rebaking a ship.

Each row is design, material suffix, original index count, hull prefix length,
first steering gear index, exclusive end of transom fittings. The two ranges
are disjoint and the authors group all indices by material. Verify against
both complete assets and a second build which never constructs the gallery.
"""
import argparse
import re
import numpy as np
from carving import GALLERIES, Ornament
from exchange import parse_fleet, parse_glb
from forge import DEST, HERE, NAMES, Yard
from hull import Hull
from quarter import relief


def stern(yard):
    return {m.name: m.finish() for m in yard.batches.values() if m.group == 'Stern' and m.f}


def model(design, gallery):
    yard = Yard(design)
    hull = Hull(yard)
    hull.build()
    gear = Ornament(hull)
    base = stern(yard)
    if gallery:
        for level, deck in enumerate(GALLERIES[design]):
            gear.tier(deck, level)
        gear.crown()
    roof = stern(yard)
    gear.helm()
    relief(gear, upper=False)
    return base, roof, stern(yard)


def exported(design):
    _, parts = parse_fleet((DEST / f'{design:02}.bytes').read_bytes())
    doc, blocks = parse_glb((HERE / 'Web' / f'{design:02}.glb').read_bytes())
    web = {node['name']: block for node, block in zip(doc['meshes'], blocks)}
    native = {}
    for zone, name, _, *block in parts:
        if zone != 'Stern':
            continue
        p, n, uv, t, f = web[name]
        # X reflection and reversed winding. UV has a different origin in glTF.
        for a, b in zip(block, (p * [-1, 1, 1], n * [-1, 1, 1], uv,
                                t * [-1, 1, 1, 1], f[:, [0, 2, 1]])):
            if b is uv:
                np.testing.assert_array_equal(b[:, 1], 1 - a[:, 1])
                np.testing.assert_array_equal(b[:, 0], a[:, 0])
            else:
                np.testing.assert_array_equal(a, b)
        native[name] = block
    return native


def layout(design):
    base, roof, dressed = model(design, True)
    _, _, clean = model(design, False)
    full = exported(design)
    if set(full) != set(dressed) or not set(clean) <= set(full):
        raise ValueError(f'{design}: unexpected stern batch')
    for name, block in full.items():
        def length(collection):
            return collection[name][-1].size if name in collection else 0
        size, keep, start, end = map(length, (full, base, roof, dressed))
        if not 0 <= keep <= start <= end <= size:
            raise ValueError((design, name, keep, start, end, size))
        indices = block[-1].reshape(-1)
        chosen = np.concatenate([indices[:keep], indices[start:end]])
        if chosen.size != length(clean):
            raise ValueError(f'{design}: {name} incomplete deck')
        if chosen.size:
            used, mapped = np.unique(chosen, return_inverse=True)
            np.testing.assert_array_equal(mapped, clean[name][-1].reshape(-1))
            for source, expected in zip(block[:-1], clean[name][:-1]):
                np.testing.assert_array_equal(source[used], expected)
        if chosen.size != size:
            yield design, name, size, keep, start, end


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='require both runtime tables to match')
    args = parser.parse_args()
    rows = [row for design in NAMES for row in layout(design)]
    if not args.check:
        for row in rows:
            print(*row)
        return
    root = HERE.parents[1]
    for path in (root / 'Playtest/src/gallery.js', root / 'Unity/Assets/Scripts/Client/Gallery.cs'):
        text = path.read_text(encoding='utf-8')
        pattern = r'(\d+),\s*"(Stern_\w+)",\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+)'
        table = [(int(d), name, *map(int, values)) for d, name, *values in re.findall(pattern, text)]
        if table != rows:
            raise ValueError(f'Incorrect cutaway ranges in {path}; run cutaway.py for the current rows')
        print('PASS', path.name, len(rows), 'ranges; full and open SCF/GLB geometry matches on', len(NAMES), 'designs')


if __name__ == '__main__':
    main()
