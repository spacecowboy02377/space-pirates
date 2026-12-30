"""Independent checks against the real Flight hull, HDRP surfaces and compact castings."""
import argparse
from functools import lru_cache
import hashlib
import io
import json
from pathlib import Path
import struct

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RES = ROOT / 'Unity/Assets/Resources'
ART = ROOT / 'Art'
HULLS = {'02': {'Bow': 5498}, '05': {'Bow': 5306}, '10': {'Bow': 3952, 'Stern': 1340}, '24': {'Stern': 4852}}
ROOTS = ['Bow', 'Hull', 'Stern', 'Keel', 'Drive', 'ForeSail', 'AftSail']
WIDTHS = {'VEC4': 4, 'VEC3': 3, 'VEC2': 2, 'SCALAR': 1}
TYPES = {5123: '<u2', 5125: '<u4', 5126: '<f4'}
PBR = 'pbrMetallicRoughness'


def decode(f):
    raw = f.read_bytes()
    assert struct.unpack_from('<4sII', raw) == (b'glTF', 2, len(raw))
    size, kind = struct.unpack_from('<I4s', raw, 12)
    assert not size % 4 and kind == b'JSON'
    doc = json.loads(raw[20:20 + size])
    payload = memoryview(raw)[28 + size:]
    assert struct.unpack_from('<I4s', raw, 20 + size) == (len(payload), b'BIN\0')
    assert len(doc['buffers']) == 1 and 'uri' not in doc['buffers'][0]
    length = doc['buffers'][0]['byteLength']
    assert 0 <= len(payload) - length <= 3 and len(payload) % 4 == 0
    for view in doc['bufferViews']:
        offset = view.get('byteOffset', 0)
        assert view['buffer'] == 0 and not offset % 4 and view['byteLength'] > 0
        assert 0 <= offset < offset + view['byteLength'] <= length
    return doc, payload[:length]


def data(file, view):
    d, buf = file
    obj = d['bufferViews'][view]
    offset = obj.get('byteOffset', 0)
    return buf[offset:offset + obj['byteLength']]


def array(file, index):
    d, _ = file
    item = d['accessors'][index]
    width, count = WIDTHS[item['type']], item['count']
    assert count > 0 and 'sparse' not in item
    assert 'byteStride' not in d['bufferViews'][item['bufferView']]
    a = np.frombuffer(data(file, item['bufferView']), TYPES[item['componentType']], count * width,
                      item.get('byteOffset', 0)).reshape(count, width)
    assert np.isfinite(a).all(), index
    for key, fn in [('min', np.min), ('max', np.max)]:
        if key in item:
            np.testing.assert_allclose(fn(a, axis=0), item[key], atol=1e-6, rtol=1e-6)
    return a


def base(file, original):
    d, buf = file
    prev, payload = original
    assert buf[:len(payload)] == payload, 'base geometry and paint bytes changed'
    for name in ['accessors', 'bufferViews', 'images', 'samplers', 'textures', 'meshes']:
        assert d[name][:len(prev[name])] == prev[name], 'base ' + name
    assert d['scenes'] == prev['scenes']
    roots = d['scenes'][d.get('scene', 0)]['nodes']
    assert [d['nodes'][i]['name'] for i in roots] == ROOTS
    children = []
    for i, n in enumerate(prev['nodes']):
        if i not in roots:
            assert n == d['nodes'][i]
        else:
            node = d['nodes'][i].copy()
            links = node.pop('children')
            assert {**node, 'children': links[:len(n['children'])]} == n
            assert n['children'] and all('mesh' in d['nodes'][c] for c in links)
            children.extend(links)
    assert sorted(children + roots) == list(range(len(d['nodes'])))
    assert sorted(d['nodes'][i]['mesh'] for i in children) == list(range(len(d['meshes'])))
    count = 0
    for mesh in d['meshes']:
        prim, = mesh['primitives']
        assert prim.get('mode', 4) == 4
        p, n, uv, t = [array(file, prim['attributes'][key]) for key in ('POSITION', 'NORMAL', 'TEXCOORD_0', 'TANGENT')]
        assert len(p) == len(n) == len(uv) == len(t)
        assert np.max(abs(np.linalg.norm(n, axis=-1) - 1)) < .0005
        assert np.max(abs(np.linalg.norm(t[:, :3], axis=-1) - 1)) < .0005
        assert (abs(t[:, 3]) == 1).all()
        ix = array(file, prim['indices'])
        assert ix.dtype.kind == 'u' and int(ix.max()) < len(p) and not len(ix) % 3
        count += len(ix) // 3
    return count


@lru_cache(None)
def source(name):
    with Image.open(RES / 'Surface' / (name + '.png')) as image:
        return np.array(image)


def textures(file, original):
    d = file[0]
    baseline = original[0]['materials']
    maps = []
    used = set()
    for obj in d['images']:
        assert 'uri' not in obj and obj['mimeType'] == 'image/png'
        with Image.open(io.BytesIO(data(file, obj['bufferView']))) as image:
            assert image.format == 'PNG'
            maps.append(np.array(image.convert('RGB')))
    def im(info):
        tex = d['textures'][info['index']]
        used.add(tex['source'])
        assert info.get('texCoord', 0) == 0
        if tex['source'] >= len(original[0]['images']):
            sampler = d['samplers'][tex['sampler']]
            assert sampler['wrapS'] == sampler['wrapT'] == 10497 and sampler['minFilter'] == 9987
        return maps[tex['source']]
    for i, mat in enumerate(d['materials']):
        pbr = mat[PBR]
        family = mat['extras']['finish']
        color, normal = im(pbr['baseColorTexture']), im(mat['normalTexture'])
        assert mat['occlusionTexture']['index'] == pbr['metallicRoughnessTexture']['index']
        orm = im(mat['occlusionTexture'])
        assert mat['occlusionTexture']['strength'] == .45
        if i < len(baseline):
            prev = baseline[i][PBR]
            assert mat['name'] == baseline[i]['name'] and mat['extras'] == baseline[i]['extras']
            assert mat.get('emissiveFactor') == baseline[i].get('emissiveFactor')
            assert mat.get('emissiveTexture') == baseline[i].get('emissiveTexture')
            for k in ('baseColorFactor', 'metallicFactor'):
                assert pbr[k] == prev[k]
            assert pbr['roughnessFactor'] == min(1, max(.4, prev['roughnessFactor'] * 1.4))
            if 'baseColorTexture' in prev:
                assert pbr['baseColorTexture'] == prev['baseColorTexture']
            else:
                assert np.array_equal(color, source(family))
            n, m = source(family + '_N'), source(family + '_M')
            assert np.array_equal(normal[:, :, (0, 2)], n[:, :, (0, 2)])
            assert (normal[:, :, 1] == 255 - n[:, :, 1]).all()
            assert mat['normalTexture']['scale'] == (.35 if family == 'cloth' else .62)
            assert (orm[:, :, 0] == m[:, :, 1]).all() and (orm[:, :, 1] == 255 - m[:, :, 3]).all()
            assert (orm[:, :, 2] == (m[:, :, 0] if prev['metallicFactor'] > .2 else 255)).all()
        else:
            assert family == 'chase' and color.shape == normal.shape == orm.shape == (512, 512, 3)
            assert 0 < mat['normalTexture']['scale'] <= 1
            assert (orm[:, :, 2] == 255).all() and (normal[:, :, 2] > 128).all()
            assert color.mean() > 225 and np.ptp(color) > 12
            for channel in (0, 1):
                assert 2 < normal[:, :, channel].std() < 60 and np.ptp(orm[:, :, channel]) > 12
    assert sorted(used) == list(range(len(maps)))
    return len(maps)


def castings(code):
    stream = io.BytesIO((RES / 'Heraldry' / (code + '.bytes')).read_bytes())
    def read(fmt):
        return struct.unpack(fmt, stream.read(struct.calcsize(fmt)))
    def take(count, dtype):
        a = np.frombuffer(stream.read(count * np.dtype(dtype).itemsize), dtype=dtype)
        stream.read(-stream.tell() % 4)
        return a
    assert read('<4sI') == (b'HCR1', int(code))
    for side in ('Bow', 'Stern'):
        vertices, count = read('<II')
        if not count:
            assert not vertices and side not in HULLS[code]
            continue
        info = [read('<5fI') for _ in range(count)]
        points = take(vertices * 3, '<f4').reshape(-1, 3)
        normal = take(vertices * 3, '<i2').reshape(-1, 3) / 32767.
        normal /= np.linalg.norm(normal, axis=1, keepdims=True)
        total = sum(row[5] for row in info)
        assert count == 5 and total == HULLS[code][side] * 3
        indices = take(total, '<u2' if vertices < 65536 else '<u4')
        start = 0
        for row in info:
            ix = indices[start:start + row[5]]
            start += len(ix)
            yield side, row[:5], points[ix], normal[ix]
    assert not stream.read()


def relief(code, file, original):
    d = file[0]
    nbase = len(original[0]['nodes'])
    added = d['nodes'][nbase:]
    assert len(added) == len(HULLS[code]) * 5, 'not the complete fitted casting'
    names = set()
    for index, (side, finish, xyz, normal) in enumerate(castings(code)):
        n = added[index]
        assert index + nbase in next(r for r in d['nodes'] if r['name'] == side)['children']
        assert set(n) == {'name', 'mesh'} and n['name'].startswith('Crest_' + side + '_')
        assert n['name'] not in names
        names.add(n['name'])
        prim, = d['meshes'][n['mesh']]['primitives']
        mat = d['materials'][prim['material']][PBR]
        got = [*mat['baseColorFactor'][:3], mat['metallicFactor'], mat['roughnessFactor']]
        assert struct.pack('<5f', *got) == struct.pack('<5f', *finish)
        ix = array(file, prim['indices']).ravel()
        p, norm, uv, t = [array(file, prim['attributes'][k])[ix] for k in ('POSITION','NORMAL','TEXCOORD_0','TANGENT')]
        assert np.array_equal(xyz, p)
        np.testing.assert_allclose(norm, normal, atol=2e-6, rtol=0)
        assert np.max(abs((t[:, :3] * norm).sum(axis=1))) < 1e-5
        q = p.astype('f8').reshape(-1, 3, 3)
        m = uv.astype('f8').reshape(-1, 3, 2)
        delta = m[:, 1:] - m[:, :1]
        assert np.min(np.abs(np.linalg.det(delta))) > 1e-11, n['name']
        gradient = np.linalg.solve(delta, q[:, 1:] - q[:, :1]).repeat(3, axis=0)
        bitangent = np.cross(norm, t[:, :3]) * t[:, 3:]
        assert ((gradient[:, 0] * t[:, :3]).sum(axis=1) > 0).all()
        assert ((gradient[:, 1] * bitangent).sum(axis=1) > 0).all()
    return sum(HULLS[code].values())


def breakup(file):
    d = file[0]
    clip, = d['animations']
    assert len(clip['channels']) == len(clip['samplers']) == 14
    seen = set()
    for channel in clip['channels']:
        track = clip['samplers'][channel['sampler']]
        root = d['nodes'][channel['target']['node']]['name']
        k = ROOTS.index(root)
        kind = channel['target']['path']
        assert (k, kind) not in seen and track['interpolation'] == 'LINEAR'
        seen.add((k, kind))
        seconds = array(file, track['input']).ravel()
        np.testing.assert_allclose(seconds, np.arange(111) / 10., atol=5e-7, rtol=0)
        assert d['accessors'][track['input']]['max'] == [11] and d['accessors'][track['input']]['min'] == [0]
        curve = array(file, track['output']).astype('f8')
        if kind == 'translation':
            np.testing.assert_allclose(curve, seconds[:, None] * [1.7*np.sin(7*k), 2.3 if k >= 5 else -1,
                                                                 [3,0,-2,0,-3,3,-2][k]], atol=4e-6, rtol=0)
        else:
            assert kind == 'rotation'
            np.testing.assert_allclose(np.linalg.norm(curve, axis=1), 1., atol=1e-7, rtol=0)
            # Compare the actual rotated basis, independent of quaternion sign and construction.
            x, y, z, w = curve.T
            axis_x = np.array([1-2*(y*y+z*z), 2*(x*y+z*w), 2*(x*z-y*w)])
            axis_z = np.array([2*(x*z+y*w), 2*(y*z-x*w), 1-2*(x*x+y*y)])
            a, b = seconds * (.012*(k+1)), seconds * (.19*np.cos(k))
            np.testing.assert_allclose(axis_x, [np.cos(b),np.cos(a)*np.sin(b),np.sin(a)*np.sin(b)], atol=4e-7, rtol=0)
            np.testing.assert_allclose(axis_z, [np.zeros_like(a), -np.sin(a), np.cos(a)], atol=4e-7, rtol=0)
    return len(seen)


def run(root, old):
    metrics = json.loads((ART / 'ShipLOD/metrics.json').read_bytes())['hulls']
    errors = 0
    totals = {}
    for key in HULLS:
        for tier, folder in [('Near', 'Shipyard'), ('Far', 'ShipLOD')]:
            name = key + '/' + tier
            src = ART / folder / 'Web' / (key + '.glb')
            assert hashlib.sha256(src.read_bytes()).hexdigest() == metrics[key][tier.lower()]['glb_sha256']
            original = decode(src)
            file = original if old else decode(root / tier / (key + '.glb'))
            record = {}
            for label, check, args in [('triangles', base, (file, original)), ('images', textures, (file, original)),
                                       ('relief', relief, (key, file, original)), ('tracks', breakup, (file,))]:
                try:
                    record[label] = check(*args)
                except (AssertionError, ValueError, KeyError) as err:
                    errors += 1
                    loc = err.__traceback__
                    while loc.tb_next:
                        loc = loc.tb_next
                    print('FAIL', name, label, 'line', loc.tb_lineno, str(err)[:360])
            print(name, record)
            for k, v in record.items():
                totals[k] = totals.get(k, 0) + v
    print(f'{len(HULLS)*2} assets | {errors} failed categories | {totals}')
    return bool(errors)


if __name__ == '__main__':
    if not __debug__:
        raise RuntimeError('Do not disable assertions')
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--base', action='store_true', help='Unfitted control; expected to fail')
    parser.add_argument('--root', type=Path, default=ART / 'FittedFleet')
    a = parser.parse_args()
    raise SystemExit(run(a.root, a.base))
