"""Check paired meshes and sampled deformations independently of either runtime."""
import itertools
import json
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tools/Anchors'))
from geometry import load

OUT = ROOT / 'Evidence/CanvasWind'
OBJ = ROOT / 'Tests/CanvasWind/obj'
frames = [json.loads(line) for line in (OBJ / 'frames.jsonl').read_text().splitlines()]
data = np.fromfile(OBJ / 'frames.bin', dtype='<f4').reshape(-1, 3)
# Support planes for axial, diagonal and corner views. The centre must not
# push out the outline of the triangular jibs or lower wings at a gust peak.
directions = np.array([p for p in itertools.product((-1, 0, 1), repeat=3) if any(p)], float)
fleet = json.loads((ROOT / 'Art/Anchors/fleet.json').read_bytes())


def sewn(m):
    # The authored batten can straddle two knots: both must be stationary.
    u, v = m.uv.T
    if m.name.startswith('Curtain_Wing'):
        return (abs(u - .53) <= 1/15) | (abs(v - .46) <= 1/12)
    if m.name in ('Curtain_Moonwake', 'Curtain_Topsail', 'Curtain_Royals'):
        return abs(np.minimum(u, 1 - u) - .19) <= 1/24
    if m.name in ('Curtain_PixelSkull', 'Curtain_StaticCrown', 'Curtain_Violet', 'Curtain_Flash', 'Curtain_Afterimage'):
        return abs(np.minimum(u, 1 - u) - .075) <= 1/40 + 1e-7
    torn = m.name in ('Curtain_AmberKnife', 'Curtain_SunShred')
    band = np.minimum(abs(u - .455), abs(u - .72)) <= 1/(33 if torn else 24)
    return band | (np.minimum(abs(v - .32), abs(v - .672)) <= 1/28) if torn else band


report = []
for ship in json.loads((OUT / 'managed.json').read_bytes()):
    d = ship['design']
    objects = load(f'{d:02d}')  # compares SCF2 to reflected GLB geometry, UVs and faces
    layout = fleet[f'{d:02d}']
    marks = {a['mesh']: a for a in layout['sails']}
    assert {m['name'] for m in ship['panels']} == set(marks) == {m for m in objects if m.startswith('Curtain_')}
    assert sorted(a['group'] for a in layout['sailHits']) == ['AftSail', 'ForeSail']
    for hit in layout['sailHits']:
        mark = marks[hit['mesh']]
        assert mark['layer'] == 'upper' and mark['group'] == hit['group']
        assert hit['triangle'] == mark['triangle'] and hit['aim'] == hit['center'] == mark['center']
    offsets = np.array([row['offset'] // 12 for row in frames if row['ship']['design'] == d])
    for row in ship['panels']:
        m = objects[row['name']]
        x = data[offsets[:, None] + np.arange(len(m.p))]
        normals = data[offsets[:, None] + np.arange(len(m.p)) + len(m.p)]
        offsets += 2 * len(m.p)
        assert np.isfinite(x).all() and np.isfinite(normals).all()
        assert np.max(abs(np.linalg.norm(normals, axis=2) - 1)) < 1e-5, m.name
        edges = m.f[:, [[0, 1], [1, 2], [2, 0]]].reshape(-1, 2)
        pairs, incidence = np.unique(np.sort(edges, axis=1), return_counts=True, axis=0)
        rim = np.unique(pairs[incidence == 1])
        assert np.all(x[:, rim] == m.p[rim]), (m.name, 'moved cut boundary')
        seam = sewn(m)
        assert seam.any() and np.array_equal(x[:, seam], np.broadcast_to(m.p[seam], x[:, seam].shape)), (m.name, 'moved batten')
        mark = marks[m.name]
        lock = m.f[mark['triangle']]
        assert np.all(x[:, lock] == m.p[lock]), (m.name, 'aim drift')
        assert np.linalg.norm(m.p[lock].mean(axis=0) - mark['center']) < 1e-5, (m.name, 'off-face mark')
        # Test all mirrored face pairs, including streamers with non-global offsets.
        a, b, c = m.uv[m.f].transpose(1, 0, 2)
        front = np.linalg.det(np.stack((b-a, c-a), axis=-1)) > 0
        first = m.f[front].ravel()
        second = m.f[~front][:, [0, 2, 1]].ravel()
        assert np.array_equal(x[:, first], x[:, second]), (m.name, 'skin separation')
        assert np.array_equal(normals[:, first], -normals[:, second]), (m.name, 'skin normal mismatch')
        base = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]])
        moved = np.cross(x[:, m.f[:, 1]] - x[:, m.f[:, 0]], x[:, m.f[:, 2]] - x[:, m.f[:, 0]])
        ratios = np.sum(moved * base, axis=-1) / np.sum(base * base, axis=-1)
        assert ratios.min() >= .50, (m.name, 'projected area below half of rest', ratios.min())
        drift = np.abs(np.max(x @ directions.T, axis=1) - np.max(m.p @ directions.T, axis=0))
        support = float(np.max(drift / np.linalg.norm(directions, axis=1)))
        assert support < 1e-5, (m.name, 'outline drift (metres)', support)
        delta = np.linalg.norm(x - m.p, axis=2)
        assert .003 < delta.max() < .18001
        report.append(dict(design=d, name=m.name, samples=len(offsets), vertices=len(m.p), edges=len(rim),
                           battenVertices=int(seam.sum()), lockedFace=mark['triangle'],
                           triangles=len(m.f), supportDriftM=support, minProjectedArea=float(ratios.min()),
                           moving=int((delta.max(axis=0) > .001).sum())))
assert len(report) == 20
(OUT / 'mesh.json').write_text(json.dumps(report, indent=2))
print('20 curtains, 26 silhouette directions, paired skins, unit normals, all open edges locked')
print('total vertices, boundary vertices, moving >1mm, triangles:',
      [sum(r[k] for r in report) for k in ('vertices', 'edges', 'moving', 'triangles')])
print('minimum retained projected triangle area:', min(r['minProjectedArea'] for r in report))
