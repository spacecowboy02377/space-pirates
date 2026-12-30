"""Read-only geometry checks. Run with python -B test_fit.py (NumPy only)."""
import hashlib
import json
from pathlib import Path
import struct
import unittest

import numpy as np

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1]
HULL = ART / 'Shipyard/Web/24.glb'
ASSET = HERE / '24.glb'


def load(path):
    raw = path.read_bytes()
    magic, version, size, n, tag = struct.unpack_from('<4sIII4s', raw)
    assert (magic, version, size, tag) == (b'glTF', 2, len(raw), b'JSON')
    doc = json.loads(raw[20:20+n])
    assert struct.unpack_from('<I4s', raw, 20+n) == (len(raw)-28-n, b'BIN\0')
    assert doc['buffers'] == [{'byteLength': len(raw)-28-n}]

    def array(index):
        acc = doc['accessors'][index]
        view = doc['bufferViews'][acc['bufferView']]
        ofs = view.get('byteOffset', 0) + acc.get('byteOffset', 0)
        dtype = {5123: '<u2', 5125: '<u4', 5126: '<f4'}[acc['componentType']]
        width = {'VEC3': 3, 'SCALAR': 1}[acc['type']]
        out = np.frombuffer(raw, dtype, acc['count'] * width, 28+n+ofs)
        assert ofs % 4 == 0 and out.nbytes == view['byteLength']
        return out.reshape(-1, 3).astype(float if width == 3 else int)

    batches = {}
    for node in doc['nodes']:
        assert not {'matrix', 'translation', 'rotation', 'scale'} & node.keys()
        if 'mesh' not in node:
            continue
        mesh = doc['meshes'][node['mesh']]
        pr, = mesh['primitives']
        assert pr.get('mode', 4) == 4 and node['name'] not in batches
        at = pr['attributes']
        p, normal, f = array(at['POSITION']), array(at['NORMAL']), array(pr['indices'])
        acc = doc['accessors'][at['POSITION']]
        assert np.allclose(acc['min'], p.min(0)) and np.allclose(acc['max'], p.max(0))
        batches[node['name']] = (p, normal, f)
    return doc, batches


def stern_surface(batch, xy):
    """Most aft Z at each XY probe, barycentrically on exported triangles."""
    p, _, f = batch
    a, b, c = p[f].transpose(1, 0, 2)
    l, r = b-a, c-a
    det = l[:, 0]*r[:, 1] - l[:, 1]*r[:, 0]
    ok = abs(det) > 1e-10
    a, l, r, det = a[ok], l[ok], r[ok], det[ok]
    z = []
    for x, y in xy:
        dx, dy = x-a[:, 0], y-a[:, 1]
        u = (dx*r[:, 1] - dy*r[:, 0])/det
        v = (dy*l[:, 0] - dx*l[:, 1])/det
        hit = (u >= -1e-7) & (v >= -1e-7) & (u+v <= 1.0000001)
        z.append(np.min((a[:, 2] + u*l[:, 2] + v*r[:, 2])[hit], initial=np.inf))
    return np.array(z)


class Ghost(unittest.TestCase):
    def test_locked_hull(self):
        self.assertEqual(hashlib.sha256(HULL.read_bytes()).hexdigest(),
                         'bbb131e277092874e04b275b3487d6ad3a97967c59e4322a2a39e40e94652cf2')
        self.assertEqual(json.loads((ART/'Locked/approved.json').read_text())['24']['source'], 'Ghost-v3')

    def test_accessory(self):
        self.assertTrue(ASSET.is_file(), 'missing Secondhand Ghost accessory')
        doc, parts = load(ASSET)
        self.assertEqual(doc['scenes'][doc['scene']]['nodes'], [0])
        self.assertEqual(sorted(doc['nodes'][0]['children']), list(range(1, len(parts)+1)))
        self.assertEqual(len(parts), len(doc['meshes']))
        self.assertTrue(all(name.startswith('Stern_') for name in parts))
        self.assertFalse({'images', 'textures', 'skins', 'animations', 'extensionsUsed'} & doc.keys())
        self.assertTrue(0 < len(parts) == len(doc['materials']) <= 5)
        for i, (mat, mesh) in enumerate(zip(doc['materials'], doc['meshes'])):
            pr = mesh['primitives'][0]
            self.assertEqual(pr['material'], i)
            self.assertEqual(set(pr['attributes']), {'POSITION', 'NORMAL'})
            self.assertEqual(mat.get('alphaMode', 'OPAQUE'), 'OPAQUE')
            pbr = mat['pbrMetallicRoughness']
            self.assertEqual(set(pbr), {'baseColorFactor', 'metallicFactor', 'roughnessFactor'})
            r, g, b, alpha = pbr['baseColorFactor']
            self.assertTrue(alpha == 1 and all(0 <= x <= 1 for x in (r, g, b)))
        count = 0
        for p, n, f in parts.values():
            self.assertEqual(len(p), len(n))
            self.assertTrue(np.isfinite(p).all() and np.allclose(np.linalg.norm(n, axis=1), 1))
            self.assertTrue(f.min() == 0 and f.max() == len(p)-1 and np.unique(f).size == len(p))
            a, b, c = p[f].transpose(1, 0, 2)
            geom = np.cross(b-a, c-a)
            self.assertTrue(np.all(np.einsum('ij,ikj->ik', geom, n[f]) > 1e-10), 'normal/winding')
            count += len(f)
        self.assertTrue(0 < count < 5500)
        print(count, 'triangles;', len(parts), 'opaque material batches;', ASSET.stat().st_size, 'bytes')

    def test_closed_castings(self):
        # Rejoin the hard normal splits and material seams. Every directed edge
        # needs exactly one opposing edge, including the waist of the two bulbs.
        _, parts = load(ASSET)
        tri = np.vstack([p[f] for p, _, f in parts.values()])
        vertices, idx = np.unique(tri.reshape(-1, 3), axis=0, return_inverse=True)
        faces = idx.reshape(-1, 3)
        edges = np.vstack([faces[:, [i, (i+1) % 3]] for i in range(3)])
        packed = edges[:, 0] * len(vertices) + edges[:, 1]
        other = edges[:, 1] * len(vertices) + edges[:, 0]
        self.assertEqual(len(np.unique(packed)), len(packed), 'overlapping edges')
        self.assertTrue(np.array_equal(np.sort(packed), np.sort(other)), 'open edge')

    def test_gallery_fit(self):
        self.assertTrue(ASSET.is_file(), 'missing relief to fit')
        _, ship = load(HULL)
        _, parts = load(ASSET)
        pos = np.vstack([p for p, _, _ in parts.values()])
        lo, hi = pos.min(0), pos.max(0)
        data = json.loads((ART/'Anchors/fleet.json').read_text())['24']
        self.assertEqual(data['source'], 'Ghost-v3')
        # Above all six louvres AND the full drive assembly, behind the deck edge.
        top = max(p[:, 1].max() for k, (p, _, _) in ship.items() if k.startswith('Drive_'))
        self.assertGreater(lo[1] - top, 4.7)
        self.assertLess(hi[2], min(s['z'] for s in data['deck']['profile']) - .65)
        self.assertTrue(all(lo[1] > sl['center'][1]+sl['size'][1]/2 for drive in data['drives']
                            for sl in drive['slats']))
        gun_gap = min(g['center'][2]-hi[2] for g in data['guns']+data['trim'])
        self.assertGreater(gun_gap, 7)
        # Stay in a single gallery bay; clear the rail, eave and both outer posts.
        self.assertTrue(abs(pos[:, 0]).max() < .73 and lo[1] > 5.17 and hi[1] < 6.84)
        sides = [(x, y) for x in (-.8592, .8592) for y in np.linspace(lo[1], hi[1], 48)]
        edge = stern_surface(ship['Stern_inset'], sides)
        self.assertLess(edge.max(), lo[2], 'must not project beyond the existing profile')
        # The overlay must actually lock into the two horizontal window bars, not float.
        probes = [(x, y) for x in (-.23, .23) for y in (5.56625, 6.12208)]
        frame = stern_surface(ship['Stern_brass'], probes)
        self.assertTrue(np.allclose(frame, -20.73594, atol=.0002))
        self.assertTrue(np.allclose(stern_surface(ship['Stern_window'], probes), -20.638))
        self.assertTrue(np.all(lo[2] < frame) and np.all(hi[2] > frame))
        reverse = {k: (p * [1, 1, -1], n, f) for k, (p, n, f) in parts.items()}
        back = -np.min([stern_surface(part, probes) for part in reverse.values()], axis=0)
        front = np.min([stern_surface(part, probes) for part in parts.values()], axis=0)
        self.assertTrue(np.all(back > frame) and np.all(front < frame))
        self.assertGreater(np.min(back-frame), .002)
        self.assertLess(np.max(back-frame), .03)
        print('GLB bounds', lo.round(5), hi.round(5), '; drive clearance %.3f m;' % (lo[1]-top),
              'bar engagement %.1f mm; profile reserve %.1f mm' % ((back-frame).min()*1000, (lo[2]-edge.max())*1000))


if __name__ == '__main__':
    unittest.main(verbosity=2)
