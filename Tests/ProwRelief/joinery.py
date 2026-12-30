"""Weld hard seams for analysis only. Require oriented closed skins and a real path to Bow."""
from collections import Counter, defaultdict
import json, sys
import numpy as np
from check import added, fresh, emit, clearance as C


def components(kit):
    p,inv=np.unique(kit.triangles.reshape(-1,3),axis=0,return_inverse=True)
    f=inv.reshape(-1,3); adj=defaultdict(set)
    tri_edges=np.stack((f,np.roll(f,-1,axis=1)),axis=2).reshape(-1,2)
    edges=Counter(map(tuple,tri_edges))
    rev=[(int(i),int(j)) for i,j in edges if edges[(i,j)]!=1 or edges[(j,i)]!=1]
    assert not rev,('bad directed edges',len(rev),rev[:4])
    for a,b in edges:adj[a].add(b)
    labels=np.full(len(p),-1,dtype=int); blocks=[]
    for i in range(len(p)):
        if labels[i]>=0:continue
        label=len(blocks);pending={i}
        while pending:
            k=pending.pop();labels[k]=label;pending.update(j for j in adj[k] if labels[j]<0)
        blocks.append(kit.triangles[labels[f[:,0]]==label])
    return blocks, len(edges)//2


def through(src,dst):
    # Proper segment interiors x triangle interiors, not just shared points or coincident seams.
    a,b,c=dst.transpose(1,0,2);lo=dst.min(1);hi=dst.max(1);e=b-a;f=c-a
    for u,v in zip(src.reshape(-1,3),np.roll(src,-1,axis=1).reshape(-1,3)):
        if tuple(u)>tuple(v):continue
        m=((lo<=np.maximum(u,v))&(hi>=np.minimum(u,v))).all(1)
        if not m.any():continue
        d=v-u;s=u-a[m];cross=np.cross(d,f[m]);det=C.dot(e[m],cross);det[abs(det)<1.e-14]=np.nan
        x=C.dot(s,cross)/det; y=C.dot(d,np.cross(s,e[m]))/det;t=C.dot(f[m],np.cross(s,e[m]))/det
        tol=1e-5
        if ((x>tol)&(y>tol)&(x+y<1-tol)&(t>tol)&(t<1-tol)).any():return True
    return False


def check(kit,stock):
    blocks,nedge=components(kit);summary=[];seated=set();bad=[];self_hit=[]
    mask=((stock.lo.T<=kit.hi.max(1))&(stock.hi.T>=kit.lo.min(1))).all(1)
    names=np.array(stock.names)[np.searchsorted(stock.ends,np.flatnonzero(mask),side='right')]
    sel=stock.triangles[mask]
    for i,blk in enumerate(blocks):
        low=blk.min((0,1));high=blk.max((0,1));c=(low+high)*.5
        a,b,d=(blk-c).transpose(1,0,2);vol=C.dot(a,np.cross(b,d)).sum()/6
        if vol<=0:bad.append(i)
        if through(blk,blk):self_hit.append(i)
        nearby=((sel.min(1)<=high)&(sel.max(1)>=low)).all(1)
        connection=[]
        for group in np.unique(names[nearby]):
            t=sel[nearby&(names==group)]
            if through(blk,t) or through(t,blk):connection.append(str(group))
        if connection:seated.add(i)
        summary.append(dict(centre=c.round(4).tolist(),faces=len(blk),volume=round(float(vol),8),overlaps=connection))
    direct=len(seated);unseated=set(range(len(blocks)))-seated
    while unseated:
        old=unseated.copy()
        for i in old:
            for j in sorted(seated):
                if through(blocks[i],blocks[j]) or through(blocks[j],blocks[i]):
                    unseated.remove(i);seated.add(i);summary[i]['linked_to']=j;break
        if unseated==old:break
    return dict(closed_blocks=len(blocks),welded_edges=nedge,direct=direct,loose=sorted(unseated),inverted=bad,self_intersect=self_hit,branches=summary)

if __name__=='__main__':
    target=fresh(sys.argv[1]);stock,kit,_,_=added(target);data=check(kit,stock)
    print({k:v for k,v in data.items() if k!='branches'})
    for i,k in enumerate(data['branches']):
        if '--verbose' in sys.argv or i in data['loose']+data['self_intersect']+data['inverted']:print(i,k)
    if '--record' in sys.argv:emit(target/'seating.json',json.dumps(data,indent=2).encode())
    assert not any(data[k] for k in ('loose','self_intersect','inverted'))
    assert {name for b in data['branches'] for name in b['overlaps']}<={'Bow_brass','Bow_inset'}
