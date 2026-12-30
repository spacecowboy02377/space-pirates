"""Verify the exported alpha against a second projection of the two client payloads."""
import json
import struct
import sys
import unittest

from check import ROOT, IDS, VIEWS, SLOTS, pic, slot, np, Image
sys.path.insert(0, str(ROOT / 'Art/HullPortraits'))
import engrave
from fleet import pair
from raster import raster
from Tools.Heraldry.compile import outputs


def crests(key):
    # HCR1 stores glTF coordinates. The runtime reflects X on Unity import, so
    # convert *only* the SCF2 portion back into GLB space for this comparison.
    data = (ROOT / f'Unity/Assets/Resources/Heraldry/{key}.bytes').read_bytes()
    assert data[:8] == struct.pack('<4sI', b'HCR1', int(key))
    at = 8
    for side in ('Bow', 'Stern'):
        n, groups = struct.unpack_from('<II', data, at)
        at += 8
        if not n:
            continue
        size = sum(struct.unpack_from('<I', data, at+24*i+20)[0] for i in range(groups))
        at += 24*groups
        points = np.frombuffer(data, '<f4', 3*n, at).reshape(-1, 3)
        at = (at+18*n+3) & ~3
        indices = np.frombuffer(data, '<u2' if n < 65536 else '<u4', size, at)
        at = (at+indices.nbytes+3) & ~3
        yield 'Heraldry_'+side, points, indices.reshape(-1, 3)
    assert at == len(data)


def reference(key):
    # pair() checks the original glTF arrays, winding, UVs, materials and paint
    # against the runtime SCF2 data. No mesh comes from the portrait generator.
    _, parts, _, _ = pair(key)
    batches = [(name, p*[-1, 1, 1], f[:, [0, 2, 1]]) for _, name, _, p, _, _, _, f in parts]
    batches.extend(crests(key))
    positions, faces, owners = [], [], []
    start = 0
    for i, (_, p, f) in enumerate(batches):
        positions.append(p)
        faces.append(f.astype('i')+start)
        owners.append(np.full(len(f), i, 'i'))
        start += len(p)
    return np.vstack(positions), np.vstack(faces), np.concatenate(owners), [n for n, _, _ in batches]


def project(key, view, geometry):
    points, triangles, owners, names = geometry
    p, q, roll, _ = engrave.PLATES[key]
    profile = view == 'broadside'
    eye = np.array(p if profile else q)
    eye /= np.linalg.norm(eye)
    side = np.array([eye[2], 0, -eye[0]])
    side /= np.linalg.norm(side)
    a = np.deg2rad(0 if profile else roll)
    right = np.cos(a)*side + np.sin(a)*np.cross(eye, side)
    xyz = points @ np.column_stack((right, np.cross(right, eye), eye))
    # Independently sample at 2x rather than reusing the 3x beauty raster.
    size = np.array([784, 568])
    xy = xyz[:, :2]
    extent = np.ptp(xy, axis=0)
    xy[:] = (xy-xy.min(0)-extent/2)*(.939*min(size/extent)) + size/2
    pix, index, _ = raster(xyz, triangles, *size, winding=-1)
    ids = owners[index]

    def shape(match):
        image = np.zeros(size.prod(), np.uint8)
        keep = np.array([match(n) for n in names])[ids]
        image[pix[keep]] = 255
        return Image.fromarray(image.reshape(size[::-1]))

    return shape


class Parity(unittest.TestCase):
    def test_crest_payloads(self):
        for path, data in outputs(ROOT).items():
            with self.subTest(path=path.name):
                self.assertTrue(path.read_bytes() == data, f'Stale source kit: {path}')

    def test_plates(self):
        report = {}
        catalog = json.loads((ROOT/'Art/Shipyard/catalog.json').read_text())
        for key in IDS:
            reference_ship = reference(key)
            names = reference_ship[3]
            record = next(r for r in catalog if int(key) == r['design'])
            self.assertEqual({n for n in names if n.startswith('Curtain_')}, set(record['curtains']))
            coverage = 0
            for view in VIEWS:
                with self.subTest(key=key, view=view):
                    mask = project(key, view, reference_ship)
                    ideal = mask(lambda _: True)
                    sails = mask(lambda name: name.startswith('Curtain_'))
                    ornament = mask(lambda name: name.startswith('Heraldry_'))
                    trim = int(np.count_nonzero(ornament))
                    coverage += trim
                    entry = dict(triangles=len(reference_ship[1]), crest_samples_2x=trim, slots={})
                    report[key+'-'+view] = entry
                    im = pic(key, view)
                    for size in SLOTS:
                        a = np.asarray(slot(im, size).getchannel('A')) > 112
                        expected = np.asarray(slot(ideal, size)) > 112
                        iou = (a & expected).sum() / (a | expected).sum()
                        self.assertGreater(iou, .94, (key, view, size))
                        sail = np.asarray(slot(sails, size)) > 160
                        rgb = np.asarray(slot(im, size), 'i')[:, :, :3][sail]
                        r, g, b = rgb.T
                        dye = {'02': (g-r > 32) & (b-r > 40),
                               '05': (r-g > 24) & (b-g > 11),
                               '10': (r-b > 45) & (r-g > 23),
                               '24': (b-g > 32) & (r-g > 12)}[key]
                        self.assertGreater(dye.mean(), .39, (key, view, size))
                        self.assertGreater((rgb.max(axis=1) > 191).mean(), .24, (key, view, size))
                        if key == '24':
                            self.assertGreater((rgb.min(axis=1) > 184).sum(), 8, 'lost the ivory skull')
                        entry['slots']['%dx%d'%size] = dict(iou=round(float(iou), 4),
                            sail_colour_fraction=round(float(dye.mean()), 4))
            self.assertGreater(coverage, 0, key+' crest is entirely hidden')
        self.assertEqual(len(report), len(IDS)*len(VIEWS))
        cases = [case for item in report.values() for case in item['slots'].values()]
        self.assertEqual(len(cases), len(IDS)*len(VIEWS)*len(SLOTS))
        evidence = ROOT / 'Evidence/HullPortraits'
        evidence.mkdir(exist_ok=True, parents=True)
        (evidence/'projection.json').write_text(json.dumps(report, indent=2)+'\n')
        print(len(cases), 'card projections; min silhouette IoU', min(t['iou'] for t in cases))


if __name__ == '__main__':
    unittest.main(verbosity=2)
