"""Report physical cable / sail intersections on the actual, baked delivery meshes."""
from pathlib import Path
import sys
sys.path.insert(0,Path(__file__).resolve().parent.as_posix())
from forge import *
from exchange import parse_fleet
from mathutils.bvhtree import BVHTree
failures=[]
for d in NAMES:
    _,parts=parse_fleet((DEST/('%02d.bytes'%d)).read_bytes())
    trees={name:BVHTree.FromPolygons(p.tolist(),f.tolist(),all_triangles=True) for g,name,m,p,n,uv,t,f in parts if 'Sail' in g}
    print('SHIP',d)
    for g,name,mi,p,n,uv,t,f in parts:
        if not name.startswith('Curtain'):continue
        result={}
        for ob,tree in trees.items():
            if ob==name or not ('iron' in ob or 'Curtain' in ob) or ('Wing' in name and 'iron' in ob):continue
            hits=trees[name].overlap(tree)
            if hits:
                ii=np.unique([a for a,b in hits]); xyz=p[f[ii,0]]
                if ob.startswith('Curtain'): failures.append((d,name,ob,len(ii)))
                elif 'Wing' not in name:
                    center=uv[f[ii]].mean(axis=1); interior=np.all((center>.1)&(center<.9),axis=1)
                    if not interior.any(): continue
                    failures.append((d,name,ob,'stay crossing'))
                    core=set(ii[interior]); cable={j for a,j in hits if a in core}
                    obp,obf=next((r[3],r[7]) for r in parts if r[1]==ob)
                    for face in sorted(cable)[:1]:
                        active=np.unique(obf[face]); last=0
                        while len(active)>last:
                            last=len(active);active=np.unique(obf[np.isin(obf,active).any(axis=1)])
                        print('STAY',obp[active].min(axis=0),obp[active].max(axis=0))
                    xyz=xyz[interior]; ii=ii[interior]
                result[ob]=(len(ii),xyz.min(axis=0).round(1).tolist(),xyz.max(axis=0).round(1).tolist())
        print(name,[(key,n,tuple(round(v,1) for v in lo),tuple(round(v,1) for v in hi)) for key,(n,lo,hi) in result.items()])
assert not failures, failures
