"""Recover whole hardware parts, not spatial cuts, from the Harbor workshop.

Read-only: run from project root with python -B Tools/PoseRig/bind.py.
--js or --cs prints the corresponding literal for a future art revision.
"""
import inspect
import json
from pathlib import Path
import struct
import sys

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT/'Art/Harbor'
sys.path.insert(0, str(ART))
import raiders
import forge

NAMES = ('Crew', 'Officer', 'Captain')
SOURCE = inspect.getsource(raiders).splitlines()


def marker(fn, text):
    lines, start = inspect.getsourcelines(fn)
    (line,) = [i+start for i, value in enumerate(lines) if text in value]
    return line


SOLE = marker(raiders.boot, 'with b.at(toe,')
CALF = marker(raiders.boot, "(.153,.079,.089)")
ELBOW = marker(raiders.arm, "b.ball('ink',elbow")
CAP = marker(raiders.arm, 'with b.at(shoulder,')
GLOVE = marker(raiders.arm, "b.ball('ink',hand")
TIE = marker(raiders.cuirass, 'with b.at((-.107,.925,.152)')
COLLAR = marker(raiders.cuirass, '[(1.365,.133,.115)')


def part(frame):
    # forge keeps indices in surface submission order, even after vertex dedup.
    while frame.f_globals['__name__'] == 'forge':
        frame = frame.f_back
    fn, line, local = frame.f_code, frame.f_lineno, frame.f_locals
    if fn is raiders.boot.__code__:
        base = 1 if local['s'] < 0 else 4
        return base + (0 if line < SOLE else 2 if line < CALF else 1)
    if fn is raiders.arm.__code__:
        base = 7 if local['s'] < 0 else 10
        if line < ELBOW:
            return base + int(local['lower'])
        return base+1 if line < CAP else 0 if line < GLOVE else base+2
    if fn is raiders.sabre.__code__:
        return 12
    if fn is raiders.coil_lock.__code__:
        return 9
    if fn is raiders.skirts.__code__:
        return 13 if local['s'] < 0 else 14
    if fn is raiders.cuirass.__code__ and TIE <= line < COLLAR:
        return 15
    assert fn in (raiders.cuirass.__code__, raiders.skull.__code__, raiders.helmet.__code__), SOURCE[line-1]
    return 0


class Tagged(forge.Mesh):
    def __init__(self):
        super().__init__(uvscale=2.5)
        self.tags = {}

    def surface(self, m, *args, **kw):
        super().surface(m, *args, **kw)
        tag = part(sys._getframe(1))
        spans = self.tags.setdefault(m, [])
        if not spans or spans[-2] != tag:
            spans.extend((tag, 0))
        spans[-1] += len(self.groups[m][0][-1]) // 3


def table(name):
    model = Tagged()
    for side in (-1, 1):
        raiders.boot(model, name, side)
    raiders.cuirass(model, name)
    raiders.helmet(model, name)
    for side in (-1, 1):
        raiders.arm(model, name, side)
    glb = (ART/'Web'/f'{name}.glb').read_bytes()
    size = struct.unpack_from('<I', glb, 12)[0]
    doc = json.loads(glb[20:20+size])
    binary = glb[28+size:]
    hbr = (ROOT/'Unity/Assets/Resources/Harbor'/f'{name}.bytes').read_bytes()
    assert struct.unpack_from('<4sI', hbr) == (b'HBR1', len(model.groups))
    offset, rows = 8, []
    totals = np.zeros(16, dtype=int)
    for i, (mat, v, ix) in enumerate(model.batches()):
        assert doc['materials'][i]['name'] == mat
        assert struct.unpack_from('<II', hbr, offset+36) == (len(v), len(ix))
        offset += 44
        for data, view in zip((v, ix), doc['bufferViews'][2*i:2*i+2]):
            start = view['byteOffset']
            assert data.tobytes() == binary[start:start+view['byteLength']] == hbr[offset:offset+data.nbytes], (name, mat)
            offset += data.nbytes
        spans = model.tags[mat]
        per_corner = np.repeat(spans[::2], np.array(spans[1::2])*3)
        vertex_bone = np.full(len(v), -1)
        vertex_bone[ix] = per_corner
        assert (vertex_bone >= 0).all() and (vertex_bone[ix] == per_corner).all(), f'{name}/{mat} shares a vertex across joints'
        totals += np.bincount(per_corner[::3], minlength=16)
        # A topology guard, not a content hash. Both clients check before binding.
        check = 2166136261
        for index in ix.tolist():
            check = ((check ^ index)*16777619) & 0xffffffff
        rows.append([len(v), check if check < 2**31 else check - 2**32, *spans])
    assert offset == len(hbr) and len(rows) == len(doc['meshes'][0]['primitives'])
    assert all(totals[:13]) and totals[15] and (all(totals[13:15]) == (name != 'Crew'))
    return rows, totals


def literal(data, cs):
    indent = '        ' if cs else ''
    start = 'static readonly int[][][] Runs = {' if cs else 'const runs = ['
    a, b = ('new int[][] {', '}') if cs else ('[', ']')
    lines = [start]
    for name, rows in zip(NAMES, data):
        lines.append(f'  {a} // {name}')
        for row in rows:
            fields = ', '.join(map(str, row))
            lines.append('    ' + ('new[] { ' + fields + ' },' if cs else '[' + fields + '],'))
        lines.append('  ' + b + ',')
    lines.append(b + ';')
    return '\n'.join(indent + line for line in lines)


if __name__ == '__main__':
    result = [table(name) for name in NAMES]
    values = [rows for rows, counts in result]
    if '--js' in sys.argv or '--cs' in sys.argv:
        print(literal(values, '--cs' in sys.argv))
    else:
        for name, (_, counts) in zip(NAMES, result):
            print(f'{name}: {counts.sum()} triangles, GLB = HBR1 = generator, 0 mixed joints; {counts.tolist()}')
        for cs, path in ((False, 'Playtest/src/PoseRig.js'), (True, 'Unity/Assets/Scripts/Client/Fencing.cs')):
            assert literal(values, cs) in (ROOT/path).read_text(encoding='utf8'), f'Stale skin map: {path}'
        print('Both embedded maps match.')
