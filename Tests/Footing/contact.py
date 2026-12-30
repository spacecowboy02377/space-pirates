"""Cross-cut the rig's indexed core triangles; report positive witnesses, not guessed contacts."""
from collections import defaultdict
from functools import lru_cache
from itertools import combinations
import json
from math import hypot
import re
from measure import measure
from run import OUT


def sections(tris):
    # Only proper cuts. Coplanar edges, vertex touches and missed levels cannot prove a crossing.
    output = defaultdict(list)
    for tri in tris:
        a,b,c = sorted(tri,key=lambda p:p[1])
        lo = int(a[1]*20-.5)
        hi = int(c[1]*20-.5)
        for k in range(lo,hi+1):
            y=(k+.5)/20
            if not a[1]<y<c[1] or y==b[1]:
                continue
            def cut(p,q):
                u=(y-p[1])/(q[1]-p[1])
                return (p[0]+u*(q[0]-p[0]),p[2]+u*(q[2]-p[2]))
            p,q=cut(a,c),cut(a,b) if y<b[1] else cut(b,c)
            output[y].append((p,q))
    return output


def orient(a,b,p):
    return (b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0])


def crossing(a,b,p,q):
    return orient(a,b,p)*orient(a,b,q)<-1e-15 and orient(p,q,a)*orient(p,q,b)<-1e-15


def mesh_witness():
    assert crossing((0,0),(2,2),(0,2),(2,0)) and not crossing((0,0),(1,1),(1,1),(2,0))
    raw={}; model=measure(raw)
    slices = {k:sections(v) for k,v in raw.items()}
    @lru_cache(None)
    def witness(l,r,direction,x,z):
        if hypot(x,z)>model[l]['bindCoreRadius']+model[r]['bindCoreRadius']:
            return 'clear'
        if l==r and direction==1 and x==z==0:
            return 'identical'
        for height, left in slices[l].items():
            right=slices[r].get(height)
            if not right:
                continue
            def place(p): return (x+direction*p[0],z+direction*p[1])
            shifted=[(place(a),place(b)) for a,b in right]
            xlo=min(min(a[0],b[0]) for a,b in shifted); xhi=max(max(a[0],b[0]) for a,b in shifted)
            zlo=min(min(a[1],b[1]) for a,b in shifted); zhi=max(max(a[1],b[1]) for a,b in shifted)
            for a,b in left:
                if max(a[0],b[0])<xlo or min(a[0],b[0])>xhi or max(a[1],b[1])<zlo or min(a[1],b[1])>zhi:
                    continue
                for p,q in shifted:
                    if crossing(a,b,p,q):return height
        return 'unresolved'
    return list(model), witness


def check():
    ranks, witness=mesh_witness()
    result={}
    for variant in ('baseline','candidate'):
        labels={}
        log=(OUT/(variant+'-Footing.log')).read_text('utf8')
        for name, trace in re.findall(r'^TRACE (.*?) \| (.*)$',log,re.M):
            crew=[]
            for token in trace.split():
                who,rank,away,xz=token.split(':')
                crew.append((int(who),ranks[int(rank)],-1 if int(away) else 1,*map(float,xz.split(','))))
            view={}
            for side,sign in [('Unity',1),('Flight',-1)]:
                hits=[];clear=0;unresolved=0
                for (i,l,f,a,b),(j,r,g,c,d) in combinations(crew,2):
                    status=witness(l,r,f*g,sign*f*(c-a),f*(d-b))
                    if status=='clear':clear+=1
                    elif status=='unresolved':unresolved+=1
                    else:hits.append([i,j,status])
                view[side]={'separatedByBound':clear,'unresolved':unresolved,'confirmed':len(hits),'examples':hits[:3]}
            labels[name]=view
        result[variant]=labels
        assert len(labels)==10 and 'forced hatch 24' in labels
        assert labels['grating/Pip-Vale']['Unity']['confirmed']==int(variant=='baseline')
        assert all(v['Flight']['confirmed']==v['Unity']['confirmed']==0 for k,v in labels.items() if variant=='candidate' and k!='forced hatch 24')
    (OUT/'contacts.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf8')
    for label in result['baseline']:
        print(label,[(name, data[label]['Unity']['confirmed'], data[label]['Flight']['confirmed']) for name,data in result.items()])


if __name__=='__main__':
    check()
