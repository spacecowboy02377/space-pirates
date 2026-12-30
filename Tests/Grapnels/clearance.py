"""Segment vs actual dual-client rest meshes. Run with python -B from the project root."""
import collections
import json
from pathlib import Path
import subprocess
import sys
import numpy as np

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parents[1] / 'Tools/Anchors'))
from geometry import Surface, load

# Keep the same exact two-sided triangle probe as the hull tools, with a coarse
# spatial grid to cull distant sails and hull sections during the sweep.
class Hull:
    def __init__(self, number):
        self.mesh = Surface(load(f'{number:02}').values())
        self.lower, self.upper = self.mesh.lo.min(axis=1), self.mesh.hi.max(axis=1)
        self.cache = {}

    def test(self, points):
        p = self.mesh
        for i, (a, b) in enumerate(zip(points, points[1:])):
            lo, hi = np.minimum(a,b), np.maximum(a,b)
            if (lo > self.upper).any() or (hi < self.lower).any():
                continue
            cell = tuple((lo // 3).astype(int))
            if cell not in self.cache:
                lower = np.asarray(cell)*3-.001
                indices = np.flatnonzero(((p.lo.T<lower+9.002)&(p.hi.T>lower)).all(axis=1))
                sub = Surface.__new__(Surface)
                sub.triangles = p.triangles[indices]
                sub.lo, sub.hi = p.lo[:,indices], p.hi[:,indices]
                sub.ends = np.searchsorted(indices,p.ends)
                sub.names = p.names
                self.cache[cell] = sub
            assert (hi-lo).max()<6
            name = self.cache[cell].first(a,b-a,1)[1]
            if name:
                return i,name

hulls = {number:Hull(number) for number in (2,5,10,24)}
rows = subprocess.check_output(['node',here/'sections.mjs'],text=True).splitlines()
cases = collections.Counter()
miss = []
for row in rows:
    info = json.loads(row)
    if info.get('skip'):
        cases['skipped']+=1
        continue
    cases['rendered']+=1
    for k,trace in enumerate(info['lines']):
        points = np.asarray(trace['points'])
        hit = hulls[trace['hull']].test(points)
        if hit:
            i,name=hit
            miss.append((info['distance'],info['i'],info['j'],k,trace['hull'],i,name,points[i].round(2).tolist()))
print(len(rows),dict(cases),'piercings:',len(miss),collections.Counter((d,c.split('_')[0]) for d,_,_,_,_,_,c,_ in miss))
for m in miss[:15]:print(m)
assert not miss,'a grapnel crosses a hull'
assert cases['rendered']>len(rows)*.75
