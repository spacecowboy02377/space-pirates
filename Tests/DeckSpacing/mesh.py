"""Static evidence only. Read the same shipped indexed triangles as Footing."""
import ast
from collections import Counter
from functools import lru_cache
from itertools import combinations
import json
from math import hypot
import re

from replay import ROOT, OUT
from contact import mesh_witness
from measure import measure


def sub(a,b):
    return (a[0]-b[0],a[1]-b[1],a[2]-b[2])


def cross(a,b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])


def dot(a,b):
    return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]


def separate(a,b):
    # A strict projection gap proves disjoint faces, including coplanar triangles.
    def edges(t): return [sub(t[i],t[i-1]) for i in range(3)]
    e,f=edges(a),edges(b)
    n,m=cross(e[0],e[1]),cross(f[0],f[1])
    for axis in [n,m]+[cross(x,y) for x in e for y in f]+[cross(n,x) for x in e]+[cross(m,y) for y in f]:
        left=[dot(p,axis) for p in a];right=[dot(p,axis) for p in b]
        margin=1e-6*dot(axis,axis)**.5
        if max(left)+margin<min(right) or max(right)+margin<min(left):return True
    return False


def box(tris):
    coords=list(zip(*(p for t in tris for p in t)))
    return tuple((min(v),max(v)) for v in coords)


def tree(tris):
    bounds=box(tris)
    if len(tris)<=6:return bounds,(),[(box([t]),t) for t in tris]
    dim=max(range(3),key=lambda d:bounds[d][1]-bounds[d][0])
    ordered=sorted(tris,key=lambda tri:sum(v[dim] for v in tri));mid=len(tris)//2
    return bounds,(tree(ordered[:mid]),tree(ordered[mid:])),()


def prove(left,right,dx,dz):
    def apart(a,b):
        return (a[0][0]>b[0][1]+dx+1e-6 or a[0][1]+1e-6<b[0][0]+dx or
                a[1][0]>b[1][1]+1e-6 or a[1][1]+1e-6<b[1][0] or
                a[2][0]>b[2][1]+dz+1e-6 or a[2][1]+1e-6<b[2][0]+dz)
    def visit(a,b):
        if apart(a[0],b[0]):return True
        if a[1] and b[1]:return all(visit(c,d) for c in a[1] for d in b[1])
        if a[1]:return all(visit(c,b) for c in a[1])
        if b[1]:return all(visit(a,d) for d in b[1])
        for bounds,t in a[2]:
            for other,q in b[2]:
                if not apart(bounds,other) and not separate(t,[(x+dx,y,z+dz) for x,y,z in q]):return False
        return True
    return visit(left,right)


def rail_check(poses,radius):
    # Shipyard's deck edge uses the top waterline. Bound the swept actor disk with
    # the narrowest beam it spans; allow .59 m inward for cleats (.44 + .147).
    source=ast.parse((ROOT/'Art/Shipyard/hull.py').read_text('utf8'))
    data={s.targets[0].id:ast.literal_eval(s.value) for s in source.body if isinstance(s,ast.Assign)
          and isinstance(s.targets[0],ast.Name) and s.targets[0].id in ('STATIONS','OFFSETS','SECTIONS')}
    z=data['STATIONS'];result={}
    for design,(width,_) in data['OFFSETS'].items():
        top=data['SECTIONS'][design][-1][1]
        def edge(at):
            i=next(i for i in range(len(z)-1) if z[i]<=at<=z[i+1])
            return top*(width[i]+(width[i+1]-width[i])*(at-z[i])/(z[i+1]-z[i]))
        gaps=[]
        for label in ('12 board + 12','guarded landing, staggered','stopped party after 8t','forced hatch 24','12 stopped at bow'):
            for _,_,_,x,at in poses[label]:
                nearest=min(edge(t) for t in [at-radius,at+radius]+[k for k in z if abs(k-at)<radius])
                gaps.append(nearest-.59-abs(x)-radius)
        result[design]={'poses':len(gaps),'minimumMetres':min(gaps)}
        assert min(gaps)>0,(design,min(gaps))
    return result


def audit(variant):
    simple=[(0.,0.,0.),(1.,0.,0.),(0.,1.,0.)]
    assert not separate(simple,simple) and separate(simple,[(x+2,y,z) for x,y,z in simple])
    assert not separate(simple,[(.1,.1,-1),(.1,.1,1),(.2,.2,1)])
    assert not prove(tree([simple]),tree([simple]),0,0) and prove(tree([simple]),tree([simple]),2,0)
    raw={};models=measure(raw);ranks,witness=mesh_witness();radius=max(row['bindCoreRadius'] for row in models.values())
    assert 2*radius<.9
    @lru_cache(None)
    def model(rank,sign):
        return tree([[(sign*x,y,sign*z) for x,y,z in t] for t in raw[rank]])
    @lru_cache(None)
    def test(l,r,yaw,dx,dz):
        verdict=witness(l,r,yaw,dx,dz)
        if verdict=='clear':return 'radial'
        if verdict!='unresolved':return 'contact'
        return 'disjointSurfaces' if prove(model(l,1),model(r,yaw),dx,dz) else 'unresolved'
    result={'maximumCoreRadius':radius}
    for side in ('baseline',variant):
        poses={};rows={}
        text=(OUT/(side+'-Footing.log')).read_text('utf8')
        for label,line in re.findall(r'^TRACE (.*?) \| (.*)$',text,re.M):
            crew=[];rows[label]={}
            for token in line.split():
                who,rank,away,xz=token.split(':')
                crew.append((int(who),ranks[int(rank)],-1 if int(away) else 1,*map(float,xz.split(','))))
            poses[label]=crew
            for client,sign in [('Unity',1),('Flight',-1)]:
                cases=Counter();flagged=[]
                for (i,l,f,a,b),(j,r,g,c,d) in combinations(crew,2):
                    verdict=test(l,r,f*g,sign*f*(c-a),f*(d-b));cases[verdict]+=1
                    if verdict in ('contact','unresolved'):flagged.append([i,j,verdict])
                rows[label][client]=dict(pairs=sum(cases.values()),**cases,examples=flagged[:3])
                if side!= 'baseline' and flagged:print('CHECK',client,label,flagged)
        assert len(rows)==10 and 'forced hatch 24' in rows
        if side=='baseline':assert rows['12 board + 12']['Unity']['contact']==132
        else:result['railEnvelope']=rail_check(poses,radius)
        result[side]=rows
    (OUT/'contacts.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf8')
    print('Rail envelope',result['railEnvelope'],'\nForced hatch',result[variant]['forced hatch 24'])
    return result


if __name__=='__main__':
    import sys
    audit(sys.argv[1] if len(sys.argv)>1 else 'live')
