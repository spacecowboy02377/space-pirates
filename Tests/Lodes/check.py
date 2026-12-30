"""Run from the project root with python -B Tests/Lodes/check.py [--proof]."""
from pathlib import Path
import json
import os
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
os.environ.update(OPENBLAS_NUM_THREADS='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true')
sys.path.insert(0,str(ROOT/'Tools/Lodes'))
import numpy as np
import proof


def execute(*args):
    subprocess.run(args,cwd=ROOT,check=True)


def geometry(shape):
    p,t,slots = shape
    assert np.isfinite(p).all() and np.isfinite(t).all()
    assert len(p)<4096 and np.abs(np.linalg.det(t[:,1:]-t[:,:1])).min()>1e-6
    assert abs(np.linalg.norm(p,axis=-1).max()-1) < 1e-6
    points,index=np.unique(p.reshape(-1,3),axis=0,return_inverse=True)
    tri=index.reshape(-1,3)
    a,b,c=tri.T
    edges=np.column_stack([np.r_[a,b,c],np.r_[b,c,a]])
    directed=set(map(tuple,edges.tolist()))
    assert len(directed)==len(edges) and all((v,u) in directed for u,v in directed),'open or doubled edge'
    # Group by real edge connectivity, independent of triangle or batch order.
    labels=np.arange(len(points))
    while True:
        prev=labels.copy()
        np.minimum.at(labels,edges[:,0],labels[edges[:,1]])
        if np.array_equal(labels,prev):break
    shells=labels[tri[:,0]]
    stone=slots!=1
    assert len(np.unique(shells[stone]))==1,'emissive seams must be part of the same closed rock'
    rock=p[stone].astype(float)
    assert np.all(np.linalg.det(rock)>0),'outward winding'
    # Positive cone weights identify the radial triangle; their sum is the ratio
    # of sample distance to surface distance. Check the real vertices, not anchors.
    cones=np.linalg.inv(rock.transpose(0,2,1))
    def inside(sample):
        coeff=cones@sample
        on_ray=coeff.min(axis=1)>=-1e-5
        assert on_ray.any()
        return coeff[on_ray].sum(axis=1).min()<1
    shards=np.unique(shells[~stone])
    exposed=0
    for s in shards:
        part=points[labels==s]
        r=np.linalg.norm(part,axis=1)
        assert inside(part[r.argmin()]),'floating crystal'
        exposed+=not inside(part[r.argmax()])
        assert np.linalg.det(p[shells==s]).sum()>0,'inverted crystal'
    assert len(shards)>=30 and exposed==len(shards),f'{len(shards)-exposed} tips buried under the mantle'
    return len(shards),exposed


def coverage(models):
    stats=[]
    # Fibonacci sphere of viewing directions; test the exposed silhouette as well
    # as surface colour. The second pass has only the stone and crack floors.
    for m in models:
        for i in range(12):
            y=(i+.5)/6-1
            view=[np.sqrt(1-y*y)*np.cos(i*2.4),y,np.sqrt(1-y*y)*np.sin(i*2.4)]
            mask=proof.silhouette(m,view,128)
            area=np.count_nonzero(mask)
            ore=(mask==2).sum()/area
            vein=(mask==3).sum()/area
            p,t,slot=m
            stone=(p[slot!=1],t[slot!=1],slot[slot!=1])
            beyond=((mask==2)&(proof.silhouette(stone,view,128)==0)).sum()/area
            stats.append((ore,vein,beyond))
    values=np.array(stats)
    assert np.all(values.min(0)>[.07,.002,.025]),values.min(0)
    return {'views':len(stats),'min_visible_ore_pct':round(100*float(values[:,0].min()),2),
            'min_visible_seam_pct':round(100*float(values[:,1].min()),2),
            'min_silhouette_beyond_rock_pct':round(100*float(values[:,2].min()),2)}


def main():
    execute(sys.executable,'-B','Tools/Lodes/forge.py')
    execute('dotnet','build','Tests/Lodes','-c','Release','--nologo','--disable-build-servers')
    execute('dotnet','Tests/Lodes/bin/Release/net8.0/Lodes.dll',proof.OBJ)
    execute('node','Tests/Lodes/flight.mjs',proof.OBJ)
    flight=proof.load('flight');unity=proof.load('unity')
    assert (proof.OBJ/'crystal.bin').read_bytes()==proof.maps()[1].tobytes()
    report={'verification':'CPU only: real Three.js factory and C# managed geometry. No GPU, editor or GameObject execution.',
            'triangle_batches':[int(n) for n in np.bincount(flight[0][2])],'triangles':len(flight[0][0]),
            'variants':len(flight),'crystal_map':'identical RGBA texels'}
    seen=set();errors=[];shards=[]
    for a,b in zip(flight,unity):
        assert np.array_equal(a[2],b[2]) and len(a[0])==report['triangles']
        errors.append([float(np.max(abs(x-y))) for x,y in zip(a[:2],b[:2])])
        assert max(errors[-1])<3e-6,'cross-client geometry drift'
        seen.add(a[0].tobytes())
        info=geometry(a)
        assert info==geometry(b)
        shards.append(info)
    assert len(seen)==len(flight)
    assert len(set(s[0] for s in shards))==1
    report.update(max_position_error=max(e[0] for e in errors),max_uv_error=max(e[1] for e in errors),
                  embedded_shards=shards[0][0],min_exposed_shards=min(s[1] for s in shards))
    belt=json.loads((proof.OBJ/'belt.json').read_text())
    sizes=sorted({5+.15*n['duration'] for n in belt})
    assert len(belt)==32 and len(sizes)==6 and sizes[-1]>2*sizes[0]
    report.update(deposits=len(belt),full_tip_radii_m=sizes)
    report.update(coverage(flight))
    print(json.dumps(report,indent=2))
    proof.OUT.mkdir(parents=True,exist_ok=True)
    (proof.OUT/'metrics.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    if '--proof' in sys.argv:
        proof.sheet(flight,unity,belt,report)


if __name__=='__main__':
    main()
