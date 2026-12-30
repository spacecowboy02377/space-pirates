"""Small self-contained, untextured GLB; no dependencies on the artists' work."""
import json
from math import sqrt
import struct


def kit(edit=None):
    # Non-zero offsets in both views and accessors, interleaved vertex attributes.
    raw = bytearray(4)
    for p in ((0, 0, 0), (0, 0, 1), (1, -1, 0)):
        raw += struct.pack('<6f', *p, sqrt(.5), sqrt(.5), 0)
    raw += struct.pack('<4H', 0, 0, 1, 2)
    paint = {'baseColorFactor': [.25, .125, .75, 1], 'metallicFactor': .7, 'roughnessFactor': .27}
    doc = {
        'asset': {'version': '2.0'}, 'scene': 1,
        'scenes': [{'nodes': [4]}, {'nodes': [0, 3]}],
        'nodes': [
            {'name': 'Bow_mount', 'children': [1, 2], 'translation': [2, 3, 20],
             'rotation': [0, 0, sqrt(.5), sqrt(.5)], 'scale': [2, 1, 3]},
            {'name': 'Bow_tip', 'mesh': 0, 'translation': [1, 2, 0]},
            {'name': 'Bow_trim', 'mesh': 1, 'translation': [1, 2, 1]},
            {'name': 'Stern_tip', 'mesh': 0, 'matrix': [-1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -2, 1, -20, 1]},
            {'name': 'Bow_unused', 'mesh': 1, 'translation': [900, 900, 900]},
        ],
        'meshes': [{'primitives': [{'attributes': {'POSITION': 0, 'NORMAL': 1}, 'indices': 2, 'material': i}]}
                   for i in (0, 1)],
        'materials': [{'name': key, 'pbrMetallicRoughness': dict(paint)} for key in ('Enamel', 'Same enamel')],
        'accessors': [
            {'bufferView': 0, 'componentType': 5126, 'count': 3, 'type': 'VEC3', 'min': [0, -1, 0], 'max': [1, 0, 1]},
            {'bufferView': 0, 'componentType': 5126, 'count': 3, 'type': 'VEC3', 'byteOffset': 12},
            {'bufferView': 1, 'componentType': 5123, 'count': 3, 'type': 'SCALAR', 'byteOffset': 2},
        ],
        'bufferViews': [{'buffer': 0, 'byteOffset': 4, 'byteLength': 72, 'byteStride': 24},
                        {'buffer': 0, 'byteOffset': 76, 'byteLength': 8}],
    }
    if edit:
        edit(doc, raw)
    doc['buffers'] = [{'byteLength': len(raw)}]
    meta = json.dumps(doc, separators=(',', ':')).encode()
    meta += b' ' * (-len(meta) % 4)
    raw += bytes(-len(raw) % 4)
    return (struct.pack('<4sIII4s', b'glTF', 2, 28 + len(meta) + len(raw), len(meta), b'JSON')
            + meta + struct.pack('<I4s', len(raw), b'BIN\0') + raw)
