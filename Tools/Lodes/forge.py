"""Build the shared ore blueprint. No per-frame hull computation or runtime file loading.

python -B Tools/Lodes/forge.py --write   # regenerate the two marked tables after an edit
python -B Tools/Lodes/forge.py           # check that both clients ship the same blueprint
"""
from collections import Counter, defaultdict
from heapq import heappop, heappush
from itertools import combinations
from pathlib import Path
import random
import sys

import numpy as np

ROOT = Path(__file__).resolve().parents[2]


def unit(a):
    return a / np.linalg.norm(a, axis=-1, keepdims=True)


def tiles():
    # Unevenly spaced sites. The dual of their spherical hull gives each stone an
    # ordered polygon, sharing its perimeter vertices exactly with adjoining plates.
    rng = random.Random(7901)
    sites = []
    while len(sites) < 76:
        v = unit(np.array([rng.gauss(0, 1) for _ in range(3)]))
        if not sites or np.max(sites @ v) < .967:
            sites.append(v)
    sites = np.array(sites)
    triples = np.array(list(combinations(range(len(sites)), 3)))
    a,b,c = sites[triples.T]
    normal = unit(np.cross(b-a,c-a))
    normal *= np.sign((normal*a).sum(1))[:,None]
    plane = (normal*a).sum(1)
    hull = (normal @ sites.T).max(1) < plane + 1e-9
    # Blend away slivers at almost co-circular sites before quantisation.
    corners = unit(.54*normal[hull]+.46*unit((a+b+c)[hull]))
    polygons = []
    for i, site in enumerate(sites):
        ids = np.flatnonzero((triples[hull]==i).any(1))
        x = np.cross(site, [0,1,0])
        y = np.cross(site, x)
        angle = np.arctan2(corners[ids]@y, corners[ids]@x)
        polygons.append(ids[angle.argsort()].tolist())
    return corners, polygons


def veins(corners, polygons):
    graph = defaultdict(dict)
    edges = Counter()
    for poly in polygons:
        for i,j in zip(poly, poly[1:]+poly[:1]):
            graph[i][j] = np.linalg.norm(corners[i]-corners[j])
            edges[i,j] += 1
    assert all(n == edges[j,i] == 1 for (i,j),n in edges.items())
    assert len(graph) == len(corners) == 2*len(polygons)-4
    # Six offset crystal beds and smaller splinters along the adjoining faults.
    # (direction, relative height %, crystals in fan)
    beds = [((.20,.78,.55),104,7), ((-.95,.14,.26),86,5), ((-.21,-.88,.47),72,4),
            ((.79,-.26,.49),87,6), ((.65,.37,-.75),91,5), ((-.44,-.48,-.81),105,7),
            ((-.36,.88,-.41),43,3), ((.30,-.81,-.54),39,2), ((-.66,-.56,.22),40,2),
            ((-.23,.04,1),38,3), ((.88,.54,.01),31,2), ((-.91,.22,-.54),38,2)]
    fans = [(int((corners@v).argmax()),h,n) for v,h,n in beds]
    assert len({i for i,_,_ in fans}) == len(fans)
    ore = set()
    for start, stop in [(0,9),(9,1),(9,3),(1,8),(8,2),(2,3),(3,4),(4,10),
                        (4,6),(6,0),(5,7),(5,11),(11,1),(5,4),(7,2)]:
        queue = [(0, fans[start][0], [])]
        seen = set()
        while queue:
            d, i, path = heappop(queue)
            if i in seen:
                continue
            seen.add(i)
            if i == fans[stop][0]:
                ore.update(path)
                break
            for j, cost in graph[i].items():
                heappush(queue, (d+cost, j, path+[tuple(sorted((i,j)))]))
    return ore, fans


def blueprint():
    corners, polygons = tiles()
    ore, fans = veins(corners, polygons)
    # One-based IDs. A negative ID marks the outgoing edge as ore-bearing.
    rings = []
    for poly in polygons:
        rings.append(len(poly))
        for i,j in zip(poly, poly[1:]+poly[:1]):
            rings.append((i+1)*(-1 if tuple(sorted((i,j))) in ore else 1))
    print(f'{len(corners)} junctions, {len(polygons)} plates, {len(ore)} live faults, {sum(n for _,_,n in fans)} crystals')
    return {'Joints':np.rint(corners*1000).astype(int).ravel(), 'Rings':rings, 'Beds':np.array(fans).ravel()}


def embed(path, data):
    source = path.read_text(encoding='utf-8')
    start, end = '// BEGIN shared fracture tables', '// END shared fracture tables'
    before, after = source.split(start)[0], source.split(end)[1]
    cs = path.suffix == '.cs'
    space = '        ' if cs else ''
    block = [start]
    for key, values in data.items():
        head, tail = ('static readonly short[] '+key+' = {','};') if cs else ('const '+key+' = [','];')
        block.append(head)
        for i in range(0,len(values),24):
            block.append('    '+','.join(map(str,values[i:i+24]))+',')
        block.append(tail)
    block.append(end)
    generated = before+('\n'+space).join(block)+after
    if source != generated:
        if '--write' not in sys.argv:
            raise SystemExit(f'Blueprint out of date: {path}')
        path.write_text(generated,encoding='utf-8',newline='\n')


if __name__ == '__main__':
    recipe = blueprint()
    for name in ['Playtest/src/lodes.js','Unity/Assets/Scripts/Art/Lodes.cs']:
        embed(ROOT/name, recipe)
