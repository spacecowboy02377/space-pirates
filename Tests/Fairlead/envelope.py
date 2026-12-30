"""Supplemental layout tools. The independent CrestSafety and art suites are the release gates."""
import importlib.util
import numpy as np
from probe import ROOT, audit, clearance, label, models, pieces


def load_fit():
    spec = importlib.util.spec_from_file_location('shearwater_fit',ROOT/'Art/Heraldry/10/fit.py')
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class Reservation:
    """Conservative layout bound: finite sweeps + full-radius capsule around both half-packets."""
    def __init__(self, shots, low, high):
        limits = (np.array(low),np.array(high))
        data = []
        for n, row in enumerate(shots):
            kind = row['kind']
            radius,half = audit.CORES[kind]
            half = max(half,audit.SLIM[kind][1])
            path = np.array(row['own'])
            axis = clearance.unit(row['launch']-path[0])
            a = np.vstack((path[0]-half*axis,path[:-1]))
            b = np.vstack((path[0]+half*axis,path[1:]))
            overlap = ((np.maximum(a,b)+radius>=limits[0]) & (np.minimum(a,b)-radius<=limits[1])).all(1)
            for i in np.flatnonzero(overlap):
                data.append((n,int(i)-1,a[i],b[i],radius))
        index, tick, a, b, radius = zip(*data)
        self.shots = shots
        self.tick = np.array(tick)
        self.index = np.array(index)
        self.a,self.b,self.radius = np.array(a),np.array(b),np.array(radius)
        self.lo = np.minimum(self.a,self.b)-self.radius[:,None]
        self.hi = np.maximum(self.a,self.b)+self.radius[:,None]
        self.low,self.high = limits

    def near(self,tri,pad):
        lo,hi = tri.min((0,1))-pad,tri.max((0,1))+pad
        assert (lo>=self.low).all() and (hi<=self.high).all(), (lo,hi)
        return np.flatnonzero(((self.hi>=lo) & (self.lo<=hi)).all(1))

    def nearest(self,tri,pad=.1):
        # Finite-axis capsule vs triangle. Cull on per-face bounding sphere, then
        # evaluate the surviving pairs without sampling either the mesh or the shot.
        ids = self.near(tri,pad)
        if not len(ids): return []
        mid = tri.mean(1)
        rad = np.linalg.norm(tri-mid[:,None],axis=2).max(1)
        hits = []
        for start in range(0,len(ids),64):
            rows = ids[start:start+64]
            a = self.a[rows,None]
            d = self.b[rows,None]-a
            v = mid-a
            f = np.clip(clearance.dot(v,d)/clearance.norm2(d),0,1)
            close = clearance.norm2(v-d*f[...,None]) <= (rad+self.radius[rows,None]+pad)**2
            for ix in np.flatnonzero(close.any(1)):
                id = rows[ix]
                gap = clearance.distance(tri[close[ix]],self.a[id],self.b[id])-self.radius[id]
                if gap <= pad:
                    hits.append((float(gap),label(self.shots[self.index[id]]),int(self.tick[id]),int(self.index[id])))
        return sorted(hits)


def seating(tri,parts):
    """Connectivity to the original ship through closed castings; no proximity threshold."""
    groups = pieces(tri)
    ids = np.empty(len(tri),int)
    for j, group in enumerate(groups): ids[group]=j
    links = {i:set() for i in range(len(groups))}
    fit = load_fit()
    for a,b in fit.intersecting(tri,tri):
        for i,j in set(zip(ids[a],ids[b])):
            if i!=j:
                links[i].add(j)
                links[j].add(i)
    lo,hi = tri.min((0,1)),tri.max((0,1))
    contacts = {}
    for name,mesh in parts.items():
        if (mesh.p.min(0)>hi).any() or (mesh.p.max(0)<lo).any(): continue
        body = mesh.p[mesh.f]
        body = body[((body.max(1)>=lo)&(body.min(1)<=hi)).all(1)]
        hit = {int(i) for a,b in fit.intersecting(tri,body) for i in a}
        if hit: contacts[name]=hit
    seated = {int(ids[i]) for hit in contacts.values() for i in hit}
    count = len(seated)
    while True:
        nxt = seated | {i for j in seated for i in links[j]}
        if nxt==seated: break
        seated = nxt
    floats = {str(i):tri[group].mean((0,1)).round(4).tolist() for i,group in enumerate(groups) if i not in seated}
    return dict(pieces=len(groups), directly_seated=count, contacts={k:len(v) for k,v in contacts.items()},floating=floats)
