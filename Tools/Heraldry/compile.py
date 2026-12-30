"""Bake detachable GLB ornaments to identical HCR1 payloads for FleetMesh and Three."""
import argparse
import base64
import json
from pathlib import Path
import struct
import zlib

import numpy as np


SIDES = ('Bow', 'Stern')
DESIGNS = (2, 5, 10, 24)
ROOT = Path(__file__).resolve().parents[2]


def glb(data):
    magic, version, length, size, tag = struct.unpack_from('<4sIII4s', data)
    if (magic, version, length, tag) != (b'glTF', 2, len(data), b'JSON'):
        raise ValueError('Expected a GLB 2.0 file')
    doc = json.loads(data[20:20 + size])
    length, tag = struct.unpack_from('<I4s', data, 20 + size)
    binary = memoryview(data)[28 + size:]
    if tag != b'BIN\0' or len(binary) != length:
        raise ValueError('Expected an embedded BIN chunk')
    buffers = doc['buffers']
    if len(buffers) != 1 or 'uri' in buffers[0] or not 0 <= length - buffers[0]['byteLength'] <= 3:
        raise ValueError('Expected one self-contained buffer')
    return doc, binary[:buffers[0]['byteLength']]


def accessor(doc, binary, index, attribute):
    a = doc['accessors'][index]
    if 'sparse' in a or a.get('normalized'):
        raise ValueError(f'Unsupported sparse or normalized {attribute} accessor')
    view = doc['bufferViews'][a['bufferView']]
    if attribute == 'indices':
        kind, columns, types = 'SCALAR', 1, {5121: 'u1', 5123: '<u2', 5125: '<u4'}
    else:
        kind, columns, types = 'VEC3', 3, {5126: '<f4'}
    if a['type'] != kind or a['componentType'] not in types:
        raise ValueError(f'Invalid {attribute} component type')
    dtype = np.dtype(types[a['componentType']])
    width = dtype.itemsize * columns
    start, size = view.get('byteOffset', 0), view['byteLength']
    count, offset, stride = a['count'], a.get('byteOffset', 0), view.get('byteStride', width)
    if (view['buffer'] != 0 or start < 0 or start + size > len(binary) or count < 1 or offset < 0
            or stride < width or offset + (count - 1) * stride + width > size):
        raise ValueError(f'{attribute} exceeds its buffer view')
    return np.ndarray((count, columns), dtype, binary, start + offset, (stride, dtype.itemsize))


def transform(node):
    if 'matrix' in node:
        return np.array(node['matrix'], dtype=float).reshape(4, 4).T
    # glTF composes T * R * S on column vectors; quaternion is x,y,z,w.
    matrix = np.eye(4)
    matrix[:3, 3] = node.get('translation', (0, 0, 0))
    q = np.asarray(node.get('rotation', (0, 0, 0, 1)), dtype=float)
    length = np.linalg.norm(q)
    if not np.isfinite(length) or length == 0:
        raise ValueError('Invalid node rotation')
    x, y, z, w = q / length
    matrix[:3, :3] = [
        [1 - 2*(y*y + z*z), 2*(x*y - w*z), 2*(x*z + w*y)],
        [2*(x*y + w*z), 1 - 2*(x*x + z*z), 2*(y*z - w*x)],
        [2*(x*z - w*y), 2*(y*z + w*x), 1 - 2*(x*x + y*y)],
    ]
    matrix[:3, :3] *= node.get('scale', (1, 1, 1))
    return matrix


def paint(doc, primitive):
    material = doc['materials'][primitive['material']] if 'material' in primitive else {}
    pbr = material.get('pbrMetallicRoughness', {})
    if material.get('alphaMode', 'OPAQUE') != 'OPAQUE':
        raise ValueError('Crests need opaque materials')
    if any(name.endswith('Texture') for section in (material, pbr) for name in section):
        raise ValueError('Crests do not support textures')
    rgba = pbr.get('baseColorFactor', (1, 1, 1, 1))
    factors = (*rgba[:3], pbr.get('metallicFactor', 1), pbr.get('roughnessFactor', 1))
    if not all(0 <= value <= 1 for value in factors):
        raise ValueError('Invalid PBR factor')
    return struct.pack('<5f', *factors)


def geometry(doc, binary, primitive, matrix):
    attrs = primitive['attributes']
    if primitive.get('mode', 4) != 4 or 'indices' not in primitive:
        raise ValueError('Expected triangles with indices')
    if 'POSITION' not in attrs or 'NORMAL' not in attrs:
        raise ValueError('Missing POSITION or NORMAL')
    positions = accessor(doc, binary, attrs['POSITION'], 'POSITION')
    normals = accessor(doc, binary, attrs['NORMAL'], 'NORMAL')
    indices = accessor(doc, binary, primitive['indices'], 'indices')
    if len(indices) % 3 or indices.max() >= len(positions) or len(normals) != len(positions):
        raise ValueError('Invalid triangle index or vertex count')
    triangles = indices.reshape(-1, 3)
    linear = matrix[:3, :3]
    positions = positions @ linear.T + matrix[:3, 3]
    normals = normals @ np.linalg.inv(linear)  # row vectors: inverse transpose
    lengths = np.linalg.norm(normals, axis=1, keepdims=True)
    if not np.isfinite(positions).all() or not np.isfinite(lengths).all() or (lengths == 0).any():
        raise ValueError('Invalid vertex or normal')
    normals /= lengths
    if np.linalg.det(linear) < 0:
        triangles = triangles[:, [0, 2, 1]]
    vertices = np.column_stack((positions, np.rint(normals * 32767))).astype('<f4')
    return vertices[triangles.ravel()]


def write_side(out, batches):
    if not batches:
        out.extend(bytes(8))
        return
    # Weld only matching position AND normal, preserving the artist's hard edges.
    corners = np.concatenate([part for group in batches.values() for part in group])
    vertices, indices = np.unique(corners, axis=0, return_inverse=True)
    out.extend(struct.pack('<II', len(vertices), len(batches)))
    for finish, group in batches.items():
        out.extend(finish + struct.pack('<I', sum(map(len, group))))
    out.extend(vertices[:, :3].astype('<f4').tobytes())
    out.extend(vertices[:, 3:].astype('<i2').tobytes())
    out.extend(bytes(-len(out) % 4))
    out.extend(indices.astype('<u2' if len(vertices) < 65536 else '<u4').tobytes())
    out.extend(bytes(-len(out) % 4))


def bake(data, design):
    doc, binary = glb(data)
    batches = {side: {} for side in SIDES}
    visited = set()

    def visit(index, parent, side=None):
        if index in visited:
            raise ValueError('Cycle or multiple parents in glTF scene')
        visited.add(index)
        node = doc['nodes'][index]
        world = parent @ transform(node)
        name = node.get('name', '')
        for key in SIDES:
            if name.startswith(key + '_'):
                side = key
        if 'mesh' in node:
            if not side:
                raise ValueError(f'Mesh needs a Bow_ or Stern_ prefix: {name}')
            for primitive in doc['meshes'][node['mesh']]['primitives']:
                finish = paint(doc, primitive)
                batches[side].setdefault(finish, []).append(geometry(doc, binary, primitive, world))
        for child in node.get('children', []):
            visit(child, world, side)

    for root in doc['scenes'][doc.get('scene', 0)]['nodes']:
        visit(root, np.eye(4))
    if not any(batches.values()):
        raise ValueError('Empty crest scene')
    out = bytearray(struct.pack('<4sI', b'HCR1', design))
    for side in SIDES:
        write_side(out, batches[side])
    return bytes(out)


def outputs(root):
    files, web = {}, {}
    for design in DESIGNS:
        key = f'{design:02}'
        source = root / 'Art/Heraldry' / key / (key + '.glb')
        try:
            data = bake(source.read_bytes(), design)
        except (OSError, ValueError, KeyError, IndexError, TypeError, struct.error) as error:
            raise SystemExit(f'{source}: {error}') from error
        files[root / 'Unity/Assets/Resources/Heraldry' / (key + '.bytes')] = data
        web[design] = base64.b64encode(zlib.compress(data, 9, wbits=-15)).decode('ascii')
    js = 'export default ' + json.dumps(web, separators=(',', ':')) + ';\n'
    files[root / 'Playtest/src/crests.js'] = js.encode('ascii')
    # Link last. No conditional runtime import, HTTP request or asynchronous startup.
    files[root / 'Tools/Heraldry/catalog.mjs'] = b"export {default} from '../../Playtest/src/crests.js';\n"
    return files


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=ROOT, help='project or isolated fixture directory')
    parser.add_argument('--check', action='store_true', help='check for missing or stale output without writing')
    args = parser.parse_args()
    # Finish every parse before replacing any prior kit. Do not trigger a reimport for an unchanged file.
    for path, data in outputs(args.root).items():
        if not path.is_file() or path.read_bytes() != data:
            if args.check:
                raise SystemExit(f'Stale asset: {path}')
            path.parent.mkdir(parents=True, exist_ok=True)
            work = path.with_suffix(path.suffix + '.tmp')
            work.write_bytes(data)
            work.replace(path)
        print(f'{path.relative_to(args.root)}: {len(data):,} bytes')


if __name__ == '__main__':
    main()
