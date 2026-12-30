"""Pinpoint which separate castings meet each real round. Not a substitute for CrestSafety."""
import argparse
from collections import defaultdict, Counter
import gzip
import hashlib
import json
import os
import sys

os.environ['OPENBLAS_NUM_THREADS'] = '1'
import numpy as np
from bench import ROOT, EVIDENCE, HULLS, TARGET

sys.path.insert(0, str(ROOT/'Tests/CrestSafety'))
import audit
import clearance
import models

CACHE = EVIDENCE/'shots.json.gz'


def inputs():
    files = [ROOT/'Tests/CrestSafety/Trace.cs', ROOT/'Art/Anchors/fleet.json']
    files.extend(sorted((ROOT/'Unity/Assets/Scripts/Simulation').glob('*.cs')))
    return {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in files}


def trace():
    if not CACHE.is_file():
        sig = inputs()
        rows = audit.traces(EVIDENCE)
        assert sig == inputs(), 'simulation files changed during recording'
        data = json.dumps(dict(inputs=sig,rows=rows), separators=(',',':'), allow_nan=False).encode()
        with CACHE.open('xb') as fp:
            fp.write(gzip.compress(data,compresslevel=3,mtime=0))
    data = json.loads(gzip.decompress(CACHE.read_bytes()))
    assert inputs()==data['inputs'], 'cached simulation differs; rerun the original CrestSafety suite'
    raw = data['rows']
    shots = [r for r in raw if r['label'] not in ('deck','refused','scan')]
    assert len(shots)==7528 and sum(bool(r['hit']) for r in shots)==6755
    return {k:[s for s in shots if s['design']==int(k) and s['label']!='grid'] for k in HULLS}


def read(path):
    parts = []
    for n,m,p,faces in models.glb(path):
        parts.append(models.Mesh(n.split('_')[0],n+'/'+m,p,None,None,faces))
    kit = models.Surface(parts)
    return bounds(kit)


def bounds(surf):
    surf.lower = surf.lo.min(1)
    surf.upper = surf.hi.max(1)
    return surf


def pieces(tri):
    # Rejoin material boundaries and hard-normal splits; keep overlapping castings separate.
    parent = list(range(len(tri)))
    def root(i):
        while i!=parent[i]:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    seen = {}
    for i,face in enumerate(tri):
        for v in face:
            other = seen.setdefault(tuple(v),i)
            parent[root(i)] = root(other)
    groups = defaultdict(list)
    for i in range(len(tri)):
        groups[root(i)].append(i)
    return list(groups.values())


def label(r):
    return f"{r['room'][:1]}{r['slot']}:{int(r['target'][0])},{int(r['target'][2])}:{r['dial']}"


def paths(shots, kit, hull):
    for r in shots:
        own = np.array(r['own'])
        launch, tick = audit.width(kit, own, r)
        if launch or tick is not None:
            yield r, True, own, launch
        inc = np.array(r['rival'])
        cross = audit.contact(kit,hull,inc,False)
        if cross and cross['crest_first']:
            yield r, False, inc[:cross['tick']+2], False


def contacts(t, r, own, path, launch, pad=0):
    kind = r['kind']
    radius = audit.CORES[kind][0] + pad if own else 1e-7 + pad
    lo,hi = t.min((0,1)),t.max((0,1))
    if launch:
        axis = np.array(r['launch'])-path[0]
        for profile in (audit.CORES,audit.SLIM):
            w,h = profile[kind]
            if clearance.packet_contact(t,path[0],axis,w+pad,h):
                yield 'packet'
                break
    inside = (np.maximum(path[1:],path[:-1])+radius >=lo) & (np.minimum(path[1:],path[:-1])-radius <= hi)
    for i in np.flatnonzero(inside.all(1)):
        if clearance.distance(t,path[i],path[i+1])<=radius:
            yield 'sweep' if own else 'inbound'
            break


def report(key, shots, folder, detail):
    kit = read(folder/'Art/Heraldry'/key/(key+'.glb'))
    hull = bounds(models.Surface(models.load(key).values()))
    bad = list(paths(shots,kit,hull))
    print(key,len(shots),'standard;',len(bad),'strict cases;',dict(Counter(r['room'] for r,*_ in bad)))
    if not detail: return len(bad)
    for j,idx in enumerate(pieces(kit.triangles)):
        t = kit.triangles[idx]
        lo, hi = t.min((0,1)), t.max((0,1))
        results = defaultdict(list)
        for args in bad:
            for name in contacts(t,*args):
                results[name].append(label(args[0]))
        if results:
            fmt = lambda v: ','.join(f'{x:.2f}' for x in v)
            print(f'{j:3d} {len(t):3d} {fmt(lo)} : {fmt(hi)}', {k:len(v) for k,v in results.items()})
            if detail>1: print(dict(results))
    return len(bad)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('keys', nargs='*')
    parser.add_argument('--bench',action='store_true')
    parser.add_argument('-v',action='count',default=0)
    args = parser.parse_args()
    shots = trace()
    return int(sum(report(k,shots[k],TARGET if args.bench else ROOT,args.v) for k in args.keys or HULLS)>0)


if __name__=='__main__':
    raise SystemExit(main())
