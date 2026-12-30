"""Check the sender as well as the deliberate target in every recorded grid trial."""
import json, sys
from contact import rows, C, np, width, packet, first, CORES
from check import added, fresh, emit


def inspect(target):
    stock,kit,_,_=added(target);kit.low=kit.lo.min(1);kit.high=kit.hi.max(1)
    total=ticks=0;bad=[]
    for idx,r in enumerate(rows('held')):
        p=np.asarray(r['own']);hit=first(kit,p);sweep=width(kit,p,CORES[r['kind']][0]);launch=packet(kit,p,r)
        if hit or launch or sweep is not None:bad.append([idx,hit,sweep,launch])
        total+=1;ticks+=len(p)-1
    assert total==9216
    print(total,ticks,len(bad),bad[:3]);assert not bad
    return dict(shots=total,ticks=ticks,own_contacts=bad,scorch_plane_m=20,minimum_z=float(kit.low[2]),gap_over_largest_scorch_m=float(kit.low[2]-20-.82))
if __name__=='__main__':
    target=fresh(sys.argv[1]);data=inspect(target)
    if '--record' in sys.argv:emit(target/'reserve.json',json.dumps(data,indent=2).encode())
