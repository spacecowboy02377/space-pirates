"""Read-only cross-check outside the three problem batches. Reuse SurfaceProof's directional replay."""
from collections import Counter
import sys
import numpy as np


def screen(parts, probe):
    # T is linear in the barycentrics; Flight B is linear in its vertex bitangents.
    # Unity B is quadratic: if every (Ni x Tj) coefficient points along +V, so
    # does any positive combination on a uniform-W face. Use even the unsymmetrized
    # terms to be conservative. Test every surviving face on the same interior grid.
    counts = Counter()
    failures = {}
    for _,name,_,p,n,uv,t,f in parts:
        counts['faces'] += len(f)
        q=p[f].astype(float)
        norm=n[f].astype(float)
        tangent=t[f].astype(float)
        assert (tangent[:,:,3]==tangent[:,0:1,3]).all(),name
        at=tangent[:,:,:3]
        bn=np.cross(norm[:,:,None],at[:,None,:])*tangent[:,0,3,None,None,None]
        def gradient(coords):
            st=coords[f].astype(float)
            return np.linalg.solve(st[:,1:]-st[:,:1],q[:,1:]-q[:,:1])
        native=gradient(uv)
        file=uv.copy();file[:,1]=-(1-file[:,1])
        web=gradient(file)
        safe=np.ones(len(f),bool)
        for d in (native,web):
            safe &= (at*d[:,0,None]).sum(-1).min(1)>0
            safe &= (bn*d[:,1,None,None]).sum(-1).min((1,2))>0
        counts['positiveByBound']+=int(safe.sum())
        uncertain=np.flatnonzero(~safe)
        counts['gridFaces']+=len(uncertain)
        if not len(uncertain): continue
        for i in range(1,20):
            for j in range(1,20-i):
                axes,front=probe.directional(p,n,uv,t,f[uncertain],np.array([i,j,20-i-j])/20)
                strong=(front>.8)&(abs(axes).min(1)>.5)
                negative=axes.min(1)<0
                counts.update(probes=len(axes), strong=int(strong.sum()),weakNegative=int((~strong&negative).sum()),
                              strongInverted=int((strong&negative).sum()))
                for idx in np.flatnonzero(strong&negative):
                    failures.setdefault(f'{name}/{uncertain[idx]}',dict(weights=[i,j,20-i-j],dots=axes[idx].tolist()))
    return dict(counts=counts,exceptions=failures)


def check(probe):
    sys.path.insert(0,str(probe.ROOT/'Tools/FittedFleet'))
    import surfaces
    results={}; scales=Counter(); castings=Counter()
    for key in probe.fit.HULLS:
        for far in (False,True):
            label=('lod/' if far else '')+key
            parts=probe.pair(key,far)[1]
            if label=='lod/05':
                parts=[p for p in parts if p[1] not in ('Hull_laminate','Bow_laminate','Stern_laminate')]
            results[label]=screen(parts,probe)
            path=probe.ROOT/'Art/FittedFleet'/('Far' if far else 'Near')/(key+'.glb')
            file=probe.fit.decode(path)
            doc=file[0]
            for m in doc['materials']:
                family=m['extras']['finish']; pbr=m[probe.fit.PBR]
                gain=m['normalTexture']['scale']
                assert m['occlusionTexture']['strength']==.45
                scales[f'{family}/{gain}']+=1
                if family=='chase':
                    assert gain==(.48 if pbr['metallicFactor']>.4 else .25)
                    for name,info in [('normal',m['normalTexture']),('orm',m['occlusionTexture']),('albedo',pbr['baseColorTexture'])]:
                        img=doc['images'][doc['textures'][info['index']]['source']]
                        assert probe.fit.data(file,img['bufferView'])==surfaces.stock(family)[name]
                        castings[name]+=1
    # Counter addition discards zero-valued keys (including a clean green arm).
    total=Counter()
    for row in results.values(): total.update(row['counts'])
    report=dict(excluded='lod/05 Hull_laminate, Bow_laminate, Stern_laminate: see paired grid in summary.json',
                bounds=results,totals=total,fittedNormalGains=scales,matchedChaseBindings=castings)
    print(total,scales,castings,flush=True)
    assert total['faces']+3954==645296
    return report
