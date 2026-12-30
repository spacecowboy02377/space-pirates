"""Read the production GLBs and the shipyard's paired SCF2 geometry, never bake."""
import base64
import hashlib
import json
from pathlib import Path
import struct
import sys
import zlib

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ART = ROOT / 'Art'
EVIDENCE = ROOT / 'Evidence/CrestCurrent'  # Never write to either historical control.
FLEET = json.loads((ART / 'Anchors/fleet.json').read_bytes())
LOCKED = json.loads((ART / 'Locked/approved.json').read_bytes())
GROUPS = {'02': {'Bow'}, '05': {'Bow'}, '10': {'Bow', 'Stern'}, '24': {'Stern'}}
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT / 'Tools/Anchors'))
from geometry import Surface, Mesh, load, require
import export as anchors
sys.path.insert(0, str(ROOT / 'Tests/Heraldry'))
from test_heraldry import payload


def glb(path):
    """Production kits and crew are identity nodes. Reject transform drift, don't ignore it."""
    buf = path.read_bytes()
    tag, version, size, length, kind = struct.unpack_from('<4sIII4s', buf)
    require((tag, version, size, kind) == (b'glTF', 2, len(buf), b'JSON'), str(path))
    doc = json.loads(buf[20:20+length])
    start = 28 + length
    require(struct.unpack_from('<I4s', buf, start-8) == (len(buf)-start, b'BIN\0'), 'BIN')
    seen = set()

    def read(index):
        a = doc['accessors'][index]
        view = doc['bufferViews'][a['bufferView']]
        dtype = np.dtype({5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[a['componentType']])
        columns = {'VEC3': 3, 'SCALAR': 1}[a['type']]
        require('sparse' not in a and view['buffer'] == 0, 'unsupported accessor')
        offset = start + view.get('byteOffset', 0) + a.get('byteOffset', 0)
        stride = view.get('byteStride', dtype.itemsize * columns)
        return np.ndarray((a['count'], columns), dtype, buf, offset, (stride, dtype.itemsize))

    def visit(i):
        n = doc['nodes'][i]
        require(i not in seen and not {'scale', 'rotation', 'matrix', 'translation'} & n.keys(),
                f'{path.name}: non-identity or repeated node {i}')
        seen.add(i)
        if 'mesh' in n:
            for pr in doc['meshes'][n['mesh']]['primitives']:
                require(pr.get('mode', 4) == 4, 'triangle list required')
                p = read(pr['attributes']['POSITION']) * [-1., 1., 1.]
                f = read(pr['indices']).reshape(-1, 3)[:, [0, 2, 1]]
                mat = doc['materials'][pr['material']]
                require(np.isfinite(p).all() and f.max() < len(p), 'invalid vertices')
                yield n['name'], mat.get('name', str(pr['material'])), p, f
        for child in n.get('children', []):
            yield from visit(child)

    for i in doc['scenes'][doc.get('scene', 0)]['nodes']:
        yield from visit(i)


def captain_model():
    blocks = list(glb(ART / 'Harbor/Web/Captain.glb'))
    data = (ROOT / 'Unity/Assets/Resources/Harbor/Captain.bytes').read_bytes()
    require(struct.unpack_from('<4sI', data) == (b'HBR1', len(blocks)), 'captain header')
    offset = 8
    for name, _, positions, faces in blocks:
        n, t = struct.unpack_from('<II', data, offset+36)
        offset += 44
        v = np.frombuffer(data, '<f4', n*8, offset).reshape(n, 8)[:, :3]
        idx = np.frombuffer(data, '<u2', t, offset+n*32).reshape(-1, 3)
        offset += n*32+t*2
        require(np.array_equal(v, positions*[-1,1,1]) and np.array_equal(idx, faces[:, [0,2,1]]),
                'Harbor basis mismatch: '+name)
    require(offset == len(data), 'trailing HBR1 data')
    return blocks


def seat(member, faces):
    for tri in faces:
        for p, q in zip(tri, np.roll(tri, -1, axis=0)):
            length = np.linalg.norm(q-p)
            _, mesh = member.first(p, (q-p)/length, length)
            if mesh:
                return mesh


def verify_bake(key, path, parts, kit):
    # Read both production payloads, never invoke the heraldry compiler or its fixture builder.
    text = (ROOT / 'Playtest/src/crests.js').read_text(encoding='ascii').strip()
    web = json.loads(text.removeprefix('export default ').removesuffix(';'))
    raw = (ROOT / f'Unity/Assets/Resources/Heraldry/{key}.bytes').read_bytes()
    require(zlib.decompress(base64.b64decode(web[str(int(key))]), -15) == raw, key+' clients differ')
    design, sides = payload(raw)
    require(design == int(key), 'wrong production design')
    seats = {}
    for group, (_, p, _, f) in sides.items():
        if group not in GROUPS[key]:
            require(not len(p) and not len(f), key+' extra crest')
            continue
        expected = np.vstack([m.p[m.f] for m in kit if m.group == group])
        require(np.array_equal(p[f[:, [0,2,1]]]*[-1,1,1], expected), f'{key}: stale {group} geometry')
        root = Surface(m for m in parts.values() if m.group == group)
        seats[group] = seat(root, expected)
        require(seats[group], f'{key}: no physical seat on {group}')
    return dict(glb_sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                hcr1_sha256=hashlib.sha256(raw).hexdigest(), seat_mesh=seats)


def ship(key):
    record, lock = FLEET[key], LOCKED[key]
    require(record['source'] == lock['source'] == anchors.LOCK[key] and record['name'] == lock['name'], key)
    for name, digest in lock['files'].items():
        require(hashlib.sha256((ART / 'Locked' / name).read_bytes()).hexdigest() == digest, name)
    parts = load(key)  # Reject any GLB / Unity batch, index, reflection, normal, or UV mismatch.
    hull = Surface(parts.values())
    drives, trim, extras = anchors.propulsion(key, parts)
    sails, hits = anchors.cloth(parts)
    measured = dict(guns=anchors.guns(key, parts, hull), lance=anchors.lance(parts, hull),
                    bounds=dict(min=hull.lo.min(1), max=hull.hi.max(1)), sails=sails, sailHits=hits,
                    drives=drives, driveExtras=extras, trim=trim, deck=anchors.deck(parts, hull))
    for k, actual in anchors.numbers(measured).items():
        require(record[k] == actual, f'{key}: stale anchors: {k}')
    path = ART / 'Heraldry' / key / (key + '.glb')
    kit = [Mesh(name.split('_')[0], name + '/' + mat, p, None, None, f)
           for name, mat, p, f in glb(path)]
    require({m.group for m in kit} == GROUPS[key], f'{key} wrong attachment roots')
    surface = Surface(kit)
    t = surface.triangles
    require(0 < len(t) < 5500 and np.all(np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]),
                                                        axis=1) > 0), 'missing, degenerate or over budget')
    require(np.all(surface.lo.min(1) >= hull.lo.min(1)) and np.all(surface.hi.max(1) <= hull.hi.max(1)),
            f'{key}: crest exceeds actual hull envelope')
    return record, parts, hull, surface, verify_bake(key, path, parts, kit)
