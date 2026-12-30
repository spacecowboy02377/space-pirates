"""Read the actual delivery, not intermediate simplifier objects."""
import io
import hashlib
import os
from pathlib import Path
import sys
import unittest

sys.dont_write_bytecode = True
for k in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[k] = '1'
ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Art/Shipyard'))
import numpy as np
from PIL import Image
from exchange import parse_fleet, parse_glb
from forge import PARTS, NAMES, DEST

LOD = ROOT / 'Art/ShipLOD'


class FleetTest(unittest.TestCase):
    def test_coverage_report(self):
        import json
        report = LOD / 'metrics.json'
        self.assertTrue(report.is_file(), 'missing registered CPU projection checks')
        measures = json.loads(report.read_text('utf-8'))['hulls']
        self.assertEqual(set(measures), {f'{n:02}' for n in NAMES})
        for key, stats in measures.items():
            for level, fleet, web in [('near',DEST,ROOT/'Art/Shipyard/Web'),('far',LOD/'Fleet',LOD/'Web')]:
                for fmt, path in [('scf2',fleet/(key+'.bytes')),('glb',web/(key+'.glb'))]:
                    self.assertEqual(stats[level][fmt+'_bytes'],path.stat().st_size)
                    self.assertEqual(stats[level].get(fmt+'_sha256'),hashlib.sha256(path.read_bytes()).hexdigest(),
                                     f'Stale proof for {key} {level} {fmt}')
            rows = stats['projections']
            self.assertEqual({r['pixels'] for r in rows}, {80,128,170})
            self.assertGreaterEqual(len({r['view'] for r in rows}), 7)
            self.assertGreater(min(r['coverage_iou'] for r in rows), .95, key)
            self.assertLess(max(r['sail_rgb_mae'] for r in rows), 8, key)

    def test_damage_roots_and_canvas(self):
        def cloth_map(rows):
            return {r[1]:r for r in rows if r[1].startswith(('Curtain_', 'Colours_'))}

        def uv_area(uv, f):
            a,b,c = uv.astype(float)[f].transpose(1,0,2)
            x,y = (b-a).T
            u,v = (c-a).T
            return abs(x*v-y*u).sum()/2

        for number in NAMES:
            with self.subTest(hull=number):
                key = f'{number:02}.bytes'
                near_m, full = parse_fleet((DEST / key).read_bytes())
                lod_m, far = parse_fleet((LOD / 'Fleet' / key).read_bytes())
                for group in PARTS:
                    src = np.vstack([r[3] for r in full if r[0]==group])
                    dst = np.vstack([r[3] for r in far if r[0]==group])
                    self.assertTrue(set(map(bytes,dst)) <= set(map(bytes,src)), group)
                    self.assertLess((src.max(0)-dst.max(0)).max(),.40, group)
                    self.assertLess((dst.min(0)-src.min(0)).max(),.40, group)
                source, lod = cloth_map(full),cloth_map(far)
                self.assertEqual(set(source),set(lod))
                for name, (g,_,m,p,n,uv,t,f) in lod.items():
                    orig = source[name]
                    self.assertEqual(orig[0],g)
                    self.assertEqual(lod_m[m][0],'cloth')
                    self.assertEqual(near_m[orig[2]][:-1],lod_m[m][:-1])
                    self.assertTrue(set(map(bytes,np.column_stack((p,uv)))) <= set(map(bytes,np.column_stack((orig[3],orig[5])))), name)
                    self.assertAlmostEqual(uv_area(uv,f),uv_area(orig[5],orig[-1]),places=6,msg=name)
                    xyz = p[f]
                    triangles = {v.tobytes() for v in xyz}
                    self.assertTrue(all(v.tobytes() in triangles for v in xyz[:,[0,2,1]]),name)
                    self.assertEqual((uv.min(),uv.max()),(0,1))
                    with Image.open(io.BytesIO(lod_m[m][-1])) as image:
                        self.assertLessEqual(image.width,192)
                        image.verify()

    def test_fleet_budget(self):
        for number in NAMES:
            with self.subTest(hull=number):
                payload = (LOD / 'Fleet' / f'{number:02}.bytes').read_bytes()
                _, parts = parse_fleet(payload)
                self.assertLess(sum(len(r[-1]) for r in parts), 12000)
                self.assertLess(len(payload), 800000)

    def test_runtime_pair(self):
        for number, label in NAMES.items():
            key = f'{number:02}'
            with self.subTest(hull=key):
                fleet = LOD / 'Fleet' / (key + '.bytes')
                web = LOD / 'Web' / (key + '.glb')
                self.assertTrue(fleet.is_file() and web.is_file(), 'missing distant pair: ' + key)
                source = (DEST / fleet.name).read_bytes()
                _, full = parse_fleet(source)
                raw = fleet.read_bytes()
                self.assertEqual(raw[:8], source[:8])
                materials, parts = parse_fleet(raw)
                doc, glb = parse_glb(web.read_bytes())
                self.assertEqual(len(parts), len(glb))
                self.assertEqual({r[0] for r in parts}, set(PARTS))
                self.assertEqual(len({r[1] for r in parts}), len(parts))
                self.assertEqual(doc['scenes'][0]['name'], label)
                self.assertEqual([doc['nodes'][j]['name'] for j in doc['scenes'][0]['nodes']], list(PARTS))
                for j, ((group, name, slot, p, n, uv, t, f), (wp, wn, wu, wt, wf)) in enumerate(zip(parts, glb)):
                    self.assertEqual(doc['nodes'][j+7], {'name': name, 'mesh': j})
                    self.assertIn(j+7, doc['nodes'][PARTS.index(group)]['children'])
                    self.assertEqual(doc['meshes'][j]['primitives'][0]['material'], slot)
                    self.assertEqual(doc['materials'][slot]['extras']['finish'], materials[slot][0])
                    self.assertTrue(np.array_equal(wp, p * [-1, 1, 1]))
                    self.assertTrue(np.array_equal(wn, n * [-1, 1, 1]))
                    self.assertTrue(np.array_equal(wt, t * [-1, 1, 1, 1]))
                    self.assertTrue(np.array_equal(wu[:, 1], 1 - uv[:, 1]) and np.array_equal(wu[:, 0], uv[:, 0]))
                    self.assertTrue(np.array_equal(wf, f[:, [0, 2, 1]]))
                    self.assertTrue(np.isfinite(np.column_stack((p, n, t, uv))).all(), name)
                    self.assertLess(f.max(), len(p))
                    self.assertLess(len(p), 65536)
                    self.assertEqual(len(np.unique(f)), len(p))
                    for v in (n, t[:, :3]):
                        self.assertTrue(np.allclose(np.linalg.norm(v, axis=1), 1, atol=.001), name)
                    self.assertLess(np.abs((n*t[:, :3]).sum(1)).max(), .001)
                    a, b, c = f.T
                    cross = np.cross(p[b]-p[a], p[c]-p[a])
                    self.assertGreater((cross*(n[a]+n[b]+n[c])).sum(1).min(), 0, name)
                self.assertLess(len(parts), len(full) * .46)
                self.assertLess(sum(len(r[-1]) for r in parts), sum(len(r[-1]) for r in full) * .115)
                self.assertLess(max(len(raw), web.stat().st_size), len(source) * .16)


if __name__ == '__main__':
    unittest.main()
