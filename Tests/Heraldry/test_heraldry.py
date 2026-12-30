"""Run: python -B -m unittest discover -s Tests/Heraldry -v"""
import base64
import io
import json
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib

import numpy as np
from fixture import kit
import managed

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT))


def payload(data):
    stream = io.BytesIO(data)

    def read(fmt):
        return struct.unpack('<' + fmt, stream.read(struct.calcsize('<' + fmt)))

    magic, design = read('4sI')
    assert magic == b'HCR1'
    sides = {}
    for side in ('Bow', 'Stern'):
        vertices, groups = read('II')
        finishes = [read('5fI') for _ in range(groups)]
        xyz = np.frombuffer(stream.read(vertices * 12), '<f4').reshape(-1, 3)
        normals = np.frombuffer(stream.read(vertices * 6), '<i2').reshape(-1, 3) / 32767
        stream.read(-stream.tell() % 4)
        width = 2 if vertices < 65536 else 4
        count = sum(f[-1] for f in finishes)
        faces = np.frombuffer(stream.read(count * width), f'<u{width}').reshape(-1, 3)
        stream.read(-stream.tell() % 4)
        sides[side] = (finishes, xyz, normals, faces)
    assert not stream.read()
    return design, sides


IDS = ('02', '05', '10', '24')


def compile_fixture(root):
    for key in IDS:
        folder = root / 'Art/Heraldry' / key
        folder.mkdir(parents=True)
        def variant(doc, raw):
            doc['nodes'][0]['translation'][2] = 20 + int(key) / 8
            if key == '05':
                doc['materials'][1]['pbrMetallicRoughness'].update(metallicFactor=.0625, baseColorFactor=[.001, .5, .3, 1])
            if key in ('10', '24'):
                # GLB u8 and u32 source indices must both pack to u16 for small meshes.
                component, fmt = (5121, 'B') if key == '10' else (5125, 'I')
                raw[76:] = struct.pack('<3' + fmt, 0, 1, 2)
                doc['bufferViews'][1].update(byteLength=len(raw) - 76)
                doc['accessors'][2].update(byteOffset=0, componentType=component)
        (folder / (key + '.glb')).write_bytes(kit(variant))
    command = [sys.executable, '-B', str(ROOT / 'Tools/Heraldry/compile.py'), '--root', str(root)]
    subprocess.run(command, check=True, capture_output=True)
    return command


class Heraldry(unittest.TestCase):
    def test_outputs_match_and_publish_only_after_all_four_validate(self):
        with tempfile.TemporaryDirectory(dir=HERE, prefix='fixture-') as tmp:
            root = Path(tmp)
            command = compile_fixture(root)
            js = root / 'Playtest/src/crests.js'
            self.assertTrue(js.is_file(), 'Missing bundled crest data')
            data = json.loads(js.read_text().split('export default ')[1].rstrip(';\n'))
            self.assertEqual(set(data), {str(int(key)) for key in IDS})
            files = list((root / 'Unity/Assets/Resources/Heraldry').glob('*.bytes'))
            self.assertEqual(len(files), len(IDS))
            self.assertLess(js.stat().st_size, sum(p.stat().st_size for p in files))
            for path in files:
                design = int(path.stem)
                blob = path.read_bytes()
                self.assertEqual(zlib.decompress(base64.b64decode(data[str(design)]), -15), blob)
                self.assertEqual(payload(blob)[0], design)
                self.assertLess(len(blob), len(kit()) / 5)
            subprocess.run(command + ['--check'], check=True, capture_output=True)
            before = {path: path.read_bytes() for path in [js, *files]}
            (root / 'Art/Heraldry/02/02.glb').write_bytes(kit(lambda d, _: d['nodes'][0].update(translation=[8, 0, 1])))
            self.assertNotEqual(subprocess.run(command + ['--check'], capture_output=True).returncode, 0)
            (root / 'Art/Heraldry/24/24.glb').write_bytes(b'truncated')
            invalid = subprocess.run(command, capture_output=True)
            self.assertNotEqual(invalid.returncode, 0)
            self.assertIn(b'24.glb', invalid.stderr)
            self.assertEqual(before, {path: path.read_bytes() for path in before})

    def test_web_and_managed_parity_on_real_damage_roots(self):
        self.assertTrue((ROOT / 'Playtest/src/heraldry.js').is_file(), 'Missing web importer')
        with tempfile.TemporaryDirectory(dir=HERE, prefix='fixture-') as tmp:
            compile_fixture(Path(tmp))
            subprocess.run(['node', str(HERE / 'web.mjs'), tmp], check=True, cwd=ROOT)
            self.assertTrue((ROOT / 'Unity/Assets/Scripts/Art/Heraldry.cs').is_file(), 'Missing managed importer')
            managed.check(ROOT, Path(tmp))

    def test_wide_primitive_and_empty_stern_keep_their_index_space(self):
        from Tools.Heraldry.compile import bake
        count = 65538

        def expand(doc, raw):
            doc['scenes'][1]['nodes'] = [1]
            doc['nodes'][1].pop('translation')
            rows = np.zeros((count, 6), dtype='<f4')
            rows[:, 0] = np.arange(count)
            rows[1::3, 1] = 1
            rows[:, 5] = -1
            raw[:] = rows.tobytes() + np.arange(count, dtype='<u4').tobytes()
            doc['bufferViews'][0].update(byteOffset=0, byteLength=rows.nbytes)
            doc['bufferViews'][1].update(byteOffset=rows.nbytes, byteLength=count * 4)
            for a in doc['accessors']:
                a['count'] = count
            doc['accessors'][0].update(min=[0, 0, 0], max=[count - 1, 1, 0])
            doc['accessors'][2].update(componentType=5125, byteOffset=0)

        _, sides = payload(bake(kit(expand), 24))
        _, xyz, _, faces = sides['Bow']
        self.assertEqual(faces.dtype.itemsize, 4)
        np.testing.assert_array_equal(xyz[faces.ravel(), 0], np.arange(count))
        self.assertEqual(len(sides['Stern'][1]), 0)

    def test_multiple_primitives_preserve_all_faces_and_finish_groups(self):
        from Tools.Heraldry.compile import bake

        def split(doc, raw):
            doc['materials'][1]['pbrMetallicRoughness']['metallicFactor'] = .2
            doc['meshes'][0]['primitives'].extend(doc['meshes'][1]['primitives'])

        _, sides = payload(bake(kit(split), 5))
        for side, counts in [('Bow', [3, 6]), ('Stern', [3, 3])]:
            finishes, _, _, faces = sides[side]
            self.assertEqual([group[-1] for group in finishes], counts)
            np.testing.assert_allclose([group[3] for group in finishes], [.7, .2])
            self.assertEqual(faces.size, sum(counts))

    def test_bad_kit_is_never_silently_reinterpreted(self):
        from Tools.Heraldry.compile import bake
        cases = {
            'triangles': lambda d, _: d['meshes'][0]['primitives'][0].update(mode=5),
            'indices': lambda d, _: d['meshes'][0]['primitives'][0].pop('indices'),
            'NORMAL': lambda d, _: d['meshes'][0]['primitives'][0]['attributes'].pop('NORMAL'),
            'view': lambda d, _: d['bufferViews'][0].update(byteLength=32),
            'texture': lambda d, _: d['materials'][0]['pbrMetallicRoughness'].update(baseColorTexture={'index': 0}),
            'opaque': lambda d, _: d['materials'][0].update(alphaMode='BLEND'),
            'factor': lambda d, _: d['materials'][0]['pbrMetallicRoughness'].update(metallicFactor=-1),
            'prefix': lambda d, _: d['nodes'][3].update(name='Hull_Smuggle'),
            'singular': lambda d, _: d['nodes'][0].update(scale=[1, 0, 1]),
            'normal': lambda d, raw: struct.pack_into('<3f', raw, 16, 0, 0, 0),
            'index': lambda d, raw: struct.pack_into('<H', raw, 78, 3),
            'empty': lambda d, _: d['scenes'][1].update(nodes=[]),
            'cycle': lambda d, _: d['nodes'][1].update(children=[0]),
        }
        for reason, edit in cases.items():
            with self.subTest(reason=reason), self.assertRaisesRegex(ValueError, '(?i)' + reason):
                bake(kit(edit), 10)

    def test_nested_transforms_batched_by_finish(self):
        self.assertTrue((ROOT / 'Tools/Heraldry/compile.py').is_file(), 'Missing heraldry compiler')
        from Tools.Heraldry.compile import bake
        design, sides = payload(bake(kit(), 2))
        self.assertEqual(design, 2)
        paints, xyz, normals, faces = sides['Bow']
        np.testing.assert_allclose(paints, [[.25, .125, .75, .7, .27, 6]])
        self.assertEqual(len(xyz), 5, 'welded common vertex')
        tip = [[0, 5, 20], [0, 5, 23], [1, 7, 20]]
        np.testing.assert_allclose(xyz[faces], [tip, np.add(tip, [0, 0, 3])], atol=1e-6)
        np.testing.assert_allclose(normals, np.tile([-2, 1, 0], (5, 1)) / np.sqrt(5), atol=2e-5)
        _, xyz, normals, faces = sides['Stern']
        np.testing.assert_allclose(xyz[faces], [[[-2, 1, -20], [-3, 0, -20], [-2, 1, -19]]])
        np.testing.assert_allclose(normals, np.tile([-1, 1, 0], (3, 1)) / np.sqrt(2), atol=2e-5)
