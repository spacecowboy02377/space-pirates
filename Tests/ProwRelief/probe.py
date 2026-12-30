"""Fast sculpt diagnostic by rib, before export. Does not write to the yard."""
import inspect
from contact import C, np, rows, packet, width, CORES
from check import geo
import prow_relief as art
from forge import Yard

def inspect_ribs():
    old=art._leaf; calls=[]
    def monitor(a,b,stations,side=1,normal=art.Z):
        calls.append((inspect.currentframe().f_back.f_lineno,a.finish_id,b.finish_id,stations,side,normal))
        old(a,b,stations,side,normal)
    y=Yard(24);art._leaf=monitor;art.chase(y);art._leaf=old
    allrows=[(i,r,np.array(r['own'])) for i,r in enumerate(rows('ordinary')) if r.get('room') in ['Helm','Lookout']]
    print('added triangles',sum(len(m.f) for m in y.batches.values()))
    for line,ma,mb,stations,side,normal in calls:
        y=Yard(24);old(y('Bow',ma),y('Bow',mb),stations,side,normal)
        meshes=[]
        for m in y.batches.values():
            p,n,u,t,f=m.finish();meshes.append(geo.Mesh('Bow',m.name,p.astype(float),n,u,f))
        kit=geo.Surface(meshes);kit.low=kit.lo.min(1);kit.high=kit.hi.max(1)
        for i,r,path in allrows:
            if (path[0,1]<1.9 or path[0,1]>3.1):continue
            k=r['kind'];a=packet(kit,path,r);w=width(kit,path,CORES[k][0])
            if a or w is not None:
                axis=C.unit(np.array(r['launch'])-path[0]);delta=kit.triangles-path[0];proj=C.dot(delta,axis)[...,None]*axis
                gap=C.distance(kit.triangles,path[w or 0],path[(w or 0)+1])-CORES[k][0]
                distances=np.sqrt(C.point_dist2(proj/CORES[k][1]+(delta-proj)/CORES[k][0],np.zeros(3)))
                near=kit.triangles[distances.argmin()]
                print(line,stations[0][:3],side,i,'segment',w,'launch',a,'gap',round(gap,4),'launch-unit',round(distances.min(),3),'near',np.round(near.mean(0),3))
if __name__=='__main__':inspect_ribs()
