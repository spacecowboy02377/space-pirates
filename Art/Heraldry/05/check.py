"""Read-back checks on the actual runtime meshes. Run with python -B check.py."""
from pathlib import Path
import json
import struct

import numpy as np

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1]
HULL = ART / 'Shipyard/Web/05.glb'
PIECE = HERE / '05.glb'


def read_glb(path):
    buf = path.read_bytes()
    tag, version, length, jslen, kind = struct.unpack_from('<4sIII4s', buf)
    assert (tag, version, length, kind) == (b'glTF', 2, len(buf), b'JSON')
    data = json.loads(buf[20:20+jslen])
    binlen, kind = struct.unpack_from('<I4s', buf, 20+jslen)
    assert kind == b'BIN\0' and binlen + jslen + 28 == length
    assert 0 <= binlen - data['buffers'][0]['byteLength'] <= 3

    def array(index):
        attr = data['accessors'][index]
        view = data['bufferViews'][attr['bufferView']]
        dtype = np.dtype({5126: '<f4', 5123: '<u2', 5125: '<u4'}[attr['componentType']])
        columns = {'SCALAR': 1, 'VEC3': 3}[attr['type']]
        offset = 28 + jslen + view.get('byteOffset', 0) + attr.get('byteOffset', 0)
        assert offset % dtype.itemsize == 0 and 'byteStride' not in view
        assert attr['count'] * columns * dtype.itemsize <= view['byteLength']
        return np.frombuffer(buf, dtype, attr['count'] * columns, offset).reshape(-1, columns)

    groups = {}
    for node in data['nodes']:
        assert not set(node).intersection(('translation', 'scale', 'rotation', 'matrix'))
        if 'mesh' not in node:
            continue
        mesh = data['meshes'][node['mesh']]
        assert len(mesh['primitives']) == 1
        prim = mesh['primitives'][0]
        attrs = prim['attributes']
        pos = array(attrs['POSITION'])
        norm = array(attrs['NORMAL'])
        ix = array(prim['indices']).reshape(-1, 3)
        assert node['name'] not in groups
        groups[node['name']] = (pos, norm, ix)
    return data, groups


def validate():
    assert PIECE.is_file(), 'Missing actual Silk Knife accessory GLB'
    asset, meshes = read_glb(PIECE)
    assert asset['asset']['version'] == '2.0'
    assert len(asset['scenes']) == 1 and len(asset['scenes'][0]['nodes']) == 1
    root = asset['nodes'][asset['scenes'][0]['nodes'][0]]
    assert {asset['nodes'][i]['name'] for i in root['children']} == set(meshes)
    assert len(asset['nodes']) == 1 + len(meshes)
    assert all(k.startswith('Bow_') for k in meshes)
    assert not set(asset).intersection(('textures', 'images', 'animations', 'extensionsRequired'))
    assert 1 <= len(meshes) == len(asset['materials']) <= 5
    assert {m['primitives'][0]['material'] for m in asset['meshes']} == set(range(len(meshes)))
    for mat in asset['materials']:
        assert mat.get('alphaMode', 'OPAQUE') == 'OPAQUE'
        pbr = mat['pbrMetallicRoughness']
        assert set(pbr) == {'baseColorFactor', 'metallicFactor', 'roughnessFactor'}
        assert len(pbr['baseColorFactor']) == 4 and pbr['baseColorFactor'][3] == 1
        assert all(0 <= x <= 1 for x in (*pbr['baseColorFactor'],pbr['metallicFactor'],pbr['roughnessFactor']))
    surfaces = []
    for node in asset['nodes']:
        if 'mesh' not in node:
            continue
        p, n, ix = meshes[node['name']]
        prim = asset['meshes'][node['mesh']]['primitives'][0]
        assert prim.get('mode', 4) == 4 and set(prim['attributes']) == {'POSITION', 'NORMAL'}
        acc = asset['accessors'][prim['attributes']['POSITION']]
        assert np.allclose(acc['min'], p.min(0)) and np.allclose(acc['max'], p.max(0))
        assert ix.max() < len(p) and len(np.unique(ix)) == len(p) == len(n)
        assert np.isfinite(p).all() and np.allclose(np.linalg.norm(n, axis=1), 1, atol=2e-5)
        tri = p[ix].astype(float)
        cross = np.cross(tri[:,1]-tri[:,0], tri[:,2]-tri[:,0])
        assert (np.linalg.norm(cross, axis=1) > 1e-9).all(), node['name']
        assert (np.sum(n[ix] * cross[:,None,:], axis=2) > 0).all(), node['name']
        surfaces.append(tri)
    triangles = np.concatenate(surfaces)
    assert 0 < len(triangles) < 5500
    vertices, welded = np.unique(triangles.reshape(-1, 3), axis=0, return_inverse=True)
    welded = welded.reshape(-1,3)
    starts = welded.ravel()
    ends = np.roll(welded,-1,axis=1).ravel()
    edges = starts*len(vertices)+ends
    assert len(np.unique(edges)) == len(edges)
    assert np.array_equal(np.sort(edges), np.sort(ends*len(vertices)+starts)), 'Open or reversed edge'
    low, high = vertices.min(0), vertices.max(0)
    print(f'{len(triangles)} tris, {len(meshes)} material batches, closed solids, bounds {low.round(4)} .. {high.round(4)}')
    assert low[2] > 20 and high[2] < 24.6451 and high[1] < 6.695 and low[1] > -1.76
    assert np.max(abs(vertices[:,0])) < 1
    anchors = json.loads((ART / 'Anchors/fleet.json').read_text())['05']
    assert anchors['name'] == 'Silk Knife' and anchors['source'] == 'Broadside-v2'
    assert low[2] > max(v['z'] for v in anchors['deck']['profile'])
    for name in ['guns','trim','drives','driveExtras']:
        distance = min(np.linalg.norm(np.maximum(0, np.maximum(low-p, p-high)))
                       for a in anchors[name] for p in [np.array(a['center'])*[-1,1,1]])
        assert distance > 3, name
    for sail in anchors['sails']:
        assert sail['min'][2] > high[2] or sail['max'][2] < low[2] or sail['min'][0] > high[0] or sail['max'][0] < low[0]
    origin = np.array(anchors['lance']['center']) * [-1,1,1]
    xy = triangles[:,:,:2] - origin[:2]
    clearance = np.linalg.norm(np.maximum(xy.min(1), -xy.max(1)).clip(min=0), axis=1).min()
    assert clearance > .275, 'Obstructed projected lance'
    # The lance can traverse abeam. Reserve a horizontal opening here, then
    # use Tests/KrisFit/replay.py to verify pitched paths at the live muzzle.
    band = np.maximum(xy[:,:,1].min(1), -xy[:,:,1].max(1)).min()
    assert band > .275, 'Relief enters the transverse lance band'
    print(f'Bow lance axis >= {clearance:.3f} m, horizontal band >= {band:.3f} m from trim. Deck, batteries, trim, drives and curtains clear.')


if __name__ == '__main__':
    validate()
