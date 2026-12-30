"""Assemble the frozen hull, Flight-mounted castings, finish library and local breakup in one GLB."""
import argparse
from functools import lru_cache
import hashlib
import json
import math
from pathlib import Path
import struct
import sys

import numpy as np

from surfaces import finish, PBR

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tools'))
from Heraldry.compile import bake, glb, paint

ART = ROOT / 'Art'
OUT = ART / 'FittedFleet'
DESIGNS = ('02', '05', '10', '24')
PARTS = ('Bow', 'Hull', 'Stern', 'Keel', 'Drive', 'ForeSail', 'AftSail')
TIERS = {'Near': 'Shipyard', 'Far': 'ShipLOD'}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def unit(vector):
    length = np.linalg.norm(vector, axis=-1, keepdims=True)
    if np.any(length < 1e-12):
        raise ValueError('Degenerate surface')
    return vector / length


def chase_frame(xyz, normals):
    # Project onto the dominant face plane, one half metre per repeat. Split only UV/hard seams.
    q = xyz.reshape(-1, 3, 3).astype('f8')
    f = unit(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]))
    axis = abs(f).argmax(axis=1)
    sign = np.sign(f[np.arange(len(f)), axis])[:, None]
    u = np.array([[0,0,-1], [1,0,0], [1,0,0]])[axis] * sign
    v = np.array([[0,-1,0], [0,0,1], [0,-1,0]])[axis]
    normals = unit(normals)
    # Keep coordinates small. Only an integer texture period is removed.
    local = q - np.rint(q.mean(axis=(0,1)))
    uv = (local @ np.stack([u, v], axis=2) * 2).reshape(-1, 2)
    t = np.cross(f, v).repeat(3, axis=0)
    t = unit(t - normals * (t * normals).sum(axis=1, keepdims=True))
    handedness = np.sign((np.cross(normals, t) * v.repeat(3, axis=0)).sum(axis=1))
    if not (handedness == -1).all():
        raise ValueError('Unexpected orientation in casting')
    packed = np.column_stack((xyz, normals, uv, t, handedness)).astype('<f4')
    vert, ix = np.unique(packed, axis=0, return_inverse=True)
    return vert, ix.reshape(-1)


@lru_cache(None)
def casting(key):
    src = (ART / 'Heraldry' / key / (key + '.glb')).read_bytes()
    stage = (ROOT / 'Unity/Assets/Resources/Heraldry' / (key + '.bytes')).read_bytes()
    if stage != bake(src, int(key)):
        raise ValueError(f'{key}: casting differs from the installed geometry')
    doc = glb(src)[0]
    palette = {paint(doc, {'material': i}): m['name'].replace(' ', '_') for i, m in enumerate(doc['materials'])}
    off = 8
    groups = []
    for side in ('Bow', 'Stern'):
        size, count = struct.unpack_from('<II', stage, off)
        off += 8
        if not size:
            continue
        table = [struct.unpack_from('<20sI', stage, off + i*24) for i in range(count)]
        off += count * 24
        p = np.frombuffer(stage, '<f4', size * 3, off).reshape(-1, 3)
        off += size * 12
        n = np.frombuffer(stage, '<i2', size * 3, off).reshape(-1, 3).astype('f8')
        off = (off + size * 6 + 3) & ~3
        for color, length in table:
            ix = np.frombuffer(stage, '<u2' if size < 65536 else '<u4', length, off)
            off += ix.nbytes
            verts, faces = chase_frame(p[ix], n[ix])
            groups.append((side, palette[color], struct.unpack('<5f', color), verts, faces))
        off = (off+3) & ~3
    if len(stage) != off or not groups:
        raise ValueError('Invalid casting')
    return sha(stage), groups


class Assembly:
    def __init__(self, raw):
        self.doc, chunk = glb(raw)
        self.buf = bytearray(chunk)
        self.d = self.doc['nodes']
        roots = self.doc['scenes'][self.doc.get('scene', 0)]['nodes']
        self.roots = {self.d[i]['name']: i for i in roots}
        if tuple(self.roots) != PARTS or any(set(self.d[i]) != {'name', 'children'} for i in roots):
            raise ValueError('Expected seven untransformed damage roots')

    def append(self, name, item):
        items = self.doc.setdefault(name, [])
        items.append(item)
        return len(items)-1

    def add_view(self, data, target=None):
        self.buf.extend(bytes(-len(self.buf) % 4))
        view = {'byteOffset': len(self.buf), 'byteLength': len(data), 'buffer': 0}
        if target:
            view['target'] = target
        self.buf.extend(data)
        return self.append('bufferViews', view)

    def field(self, shape, values, target=None, bounds=False):
        code, dtype = 5126, '<f4'
        if target == 34963:
            code, dtype = (5123, '<u2') if values.max() < 65535 else (5125, '<u4')
        a = np.asarray(values, dtype=dtype)
        idx = self.add_view(a.tobytes(), target)
        field = {'type': shape, 'count': len(a), 'componentType': code, 'bufferView': idx}
        if bounds:
            flat = a.reshape(len(a), -1)
            field.update(min=flat.min(axis=0).tolist(), max=flat.max(axis=0).tolist())
        return self.append('accessors', field)

    def fit(self, key):
        digest, kits = casting(key)
        materials = {}
        for side, title, values, vertices, ix in kits:
            if title not in materials:
                r, g, b, metal, rough = values
                mat = {'name': 'Chased_' + title, 'extras': {'finish': 'chase'}, PBR: {
                    'baseColorFactor': [r, g, b, 1], 'metallicFactor': metal, 'roughnessFactor': rough}}
                materials[title] = self.append('materials', mat)
            name = 'Crest_' + side + '_' + title
            attrs = {'POSITION': self.field('VEC3', vertices[:, :3], 34962, bounds=True),
                     'NORMAL': self.field('VEC3', vertices[:, 3:6], 34962),
                     'TEXCOORD_0': self.field('VEC2', vertices[:, 6:8], 34962),
                     'TANGENT': self.field('VEC4', vertices[:, 8:], 34962)}
            primitive = {'attributes': attrs, 'indices': self.field('SCALAR', ix, 34963), 'material': materials[title]}
            mesh = self.append('meshes', {'name': name, 'primitives': [primitive]})
            child = self.append('nodes', {'name': name, 'mesh': mesh})
            self.d[self.roots[side]]['children'].append(child)
        finish(self.doc, self.add_view)
        return digest

    def split(self):
        # Local pose in Flight, not salvage displacement, crew, particle FX or a world-space velocity.
        times = np.arange(111, dtype='f8') * .1
        seconds = self.field('SCALAR', times, bounds=True)
        tracks, samplers = [], []
        for k, node in enumerate(self.roots.values()):
            velocity = [math.sin(7*k)*1.7, 2.3 if k > 4 else -1., (3, 0, -2, 0, -3, 3, -2)[k]]
            pos = times[:, None] * velocity
            a, b = times * .006 * (k+1), times * .095 * math.cos(k)
            # Three's rotateX then rotateZ compose in local orientation: qx * qz.
            quat = np.column_stack([np.sin(a)*np.cos(b), -np.sin(a)*np.sin(b),
                                    np.cos(a)*np.sin(b), np.cos(a)*np.cos(b)])
            for path, shape, values in [('translation', 'VEC3', pos), ('rotation', 'VEC4', quat)]:
                tracks.append({'sampler': len(samplers), 'target': {'node': node, 'path': path}})
                samplers.append({'input': seconds, 'output': self.field(shape, values), 'interpolation': 'LINEAR'})
        self.doc['animations'] = [{'name': 'Breakup', 'channels': tracks, 'samplers': samplers}]

    def serialize(self):
        self.doc['buffers'][0]['byteLength'] = len(self.buf)
        self.buf.extend(bytes(-len(self.buf) % 4))
        text = json.dumps(self.doc, separators=(',', ':'), allow_nan=False).encode()
        text += b' ' * (-len(text) % 4)
        head = struct.pack('<4sIII4s', b'glTF', 2, 28 + len(text) + len(self.buf), len(text), b'JSON')
        return head + text + struct.pack('<I4s', len(self.buf), b'BIN\0') + self.buf


def assemble(key, tier, metrics, locked):
    raw = (ART / TIERS[tier] / 'Web' / (key + '.glb')).read_bytes()
    lock = 'Ghost-v3' if key == '24' else 'Broadside-v2'
    if sha(raw) != metrics[key][tier.lower()]['glb_sha256'] or locked[key]['source'] != lock:
        raise ValueError('Unapproved base: ' + key)
    ship = Assembly(raw)
    crest = ship.fit(key)
    ship.split()
    ship.doc['asset'].update(generator='Solar / Fitted Fleet', extras={
        'name': locked[key]['name'], 'design': key, 'tier': tier, 'lock': lock, 'hullSHA256': sha(raw),
        'castingSHA256': crest, 'units': 'm', 'clip': 'Flight local breakup study, 0-11 s, 10 samples per second'})
    return ship.serialize()


def generate(check):
    metrics = json.loads((ART / 'ShipLOD/metrics.json').read_bytes())['hulls']
    locked = json.loads((ART / 'Locked/approved.json').read_bytes())
    for key in DESIGNS:
        for tier in TIERS:
            path = OUT / tier / (key + '.glb')
            payload = assemble(key, tier, metrics, locked)
            if check:
                if path.read_bytes() != payload:
                    raise ValueError(f'Rebuild mismatch: {path}')
            else:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(payload)
            print(tier, key, len(payload), sha(payload), flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='Build in memory only; exact byte comparison')
    generate(parser.parse_args().check)
