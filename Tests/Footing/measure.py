"""Read both shipped mesh encodings. Use the real rig groups to exclude weapons."""
import ast
import json
from math import hypot
from pathlib import Path
import re
import struct

ROOT = Path(__file__).resolve().parents[2]


def measure(triangles=None):
    table = (ROOT / 'Playtest/src/PoseRig.js').read_text('utf8').split('const runs = ', 1)[1].split(';', 1)[0]
    rig = ast.literal_eval(re.sub(r'//[^\n]*', '', table))
    result = {}
    for name, groups in zip(('Crew', 'Officer', 'Captain'), rig, strict=True):
        glb = (ROOT / 'Art/Harbor/Web' / (name + '.glb')).read_bytes()
        size, = struct.unpack_from('<I', glb, 12)
        scene = json.loads(glb[20:20+size])
        assert scene['nodes'] == [{'name':name, 'mesh':0}]
        views = scene['bufferViews']
        binary = glb[28+size:]
        hbr = (ROOT / 'Unity/Assets/Resources/Harbor' / (name + '.bytes')).read_bytes()
        assert struct.unpack_from('<4sI', hbr) == (b'HBR1', len(groups))
        offset, radii = 8, [0.0] * 16
        for i, row in enumerate(groups):
            n, indices = struct.unpack_from('<II', hbr, offset+36)
            assert row[0] == n and sum(row[3::2])*3 == indices
            offset += 44
            start = offset
            for buf in views[i*2:i*2+2]:
                at, length = buf['byteOffset'], buf['byteLength']
                assert binary[at:at+length] == hbr[offset:offset+length]
                offset += length
            verts = list(struct.iter_unpack('<fff20x', hbr[start:start+32*n]))
            faces = iter(struct.iter_unpack('<H', hbr[start+32*n:offset]))
            for tag, count in zip(row[2::2], row[3::2]):
                for _ in range(count):
                    tri = tuple(verts[next(faces)[0]] for _ in range(3))
                    if triangles is not None and tag not in (8, 9, 11, 12):
                        triangles.setdefault(name,[]).append(tri)
                    for x, _, z in tri:
                        radii[tag] = max(radii[tag], hypot(x, z))
        assert offset == len(hbr)
        result[name] = {'bindCoreRadius': max(r for k, r in enumerate(radii) if k not in (8, 9, 11, 12)),
                        'withCuffsRadius': max(r for k, r in enumerate(radii) if k not in (9, 12)),
                        'bootsRadius': max(radii[3], radii[6]), 'includingEquipmentRadius': max(radii),
                        'radiiByJoint': radii}
    return result


if __name__ == '__main__':
    print(json.dumps(measure(), indent=2))
