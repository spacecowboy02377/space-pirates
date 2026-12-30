"""Inspection cutaway: isolate one actual bank, its fighting top and its side rail. No redrawn wires."""
from render import *
from safety import added,view
from joints import rail_faces


BANKS={'02':('AftSail',1),'05':('ForeSail',-1),'10':('ForeSail',-1),'24':('AftSail',1)}


def isolate(root,other,key,group,side):
    rows=parts_at(root,key); changed=added(parts_at(other,key),rows)
    stays=next(bank for g,s,bank in ladders(rows) if (g,s)==(group,side))
    p=platform(key,group)
    # Match only original emitted triangles, including their real winding, normals and material slots.
    selected=[]
    for name,tri in zip(changed.names,np.split(changed.triangles,changed.ends[:-1])):
        if name.startswith(('ForeSail','AftSail')) and not name.startswith(group):continue
        if not name.startswith(group):
            feet=np.array([q[0][0] for q in stays]);tri=tri[(tri[:,:,2].mean(1)>feet[:,2].min()-.35)&(tri[:,:,2].mean(1)<feet[:,2].max()+.35)]
        selected.append(tri[tri[:,:,0].mean(1)*side>0])
    for row in rows:
        if row[0]!=group or not row[1].endswith(('_iron','_brass','_inset')):continue
        for c,r,t in sweeps(row):
            if np.linalg.norm(c[-1]-p)<.001 and r.max()>1: selected.append(t)
            elif np.max(abs(c[:,0]))<.005 and abs(c[:,2].mean()-p[2])<2.8 and np.ptp(c[:,1])>8 and r.max()>.23:selected.append(t)
            elif np.max(abs(c[:,0]))<.005 and abs(c[:,2].mean()-p[2])<.01 and np.abs(c[:,1]-p[1]).max()<.99 and r.max()>1:selected.append(t)
    for name in ('Bow','Hull','Stern'):selected.append(rail_faces(rows,name,side))
    ship=Craft(root,key); tokens=view(np.vstack(selected).astype('f'))
    mask=np.isin(view(ship.p[ship.f].astype('f')),tokens)
    assert mask.sum()==len(tokens),(key,mask.sum(),len(tokens))
    ship.f,ship.mat=ship.f[mask],ship.mat[mask]
    extent=np.vstack([q[0] for q in stays]);return ship,extent


def plate():
    out=Image.new('RGB',(1624,1458),INK)
    label(out,(30,25),'SHIPYARD    /    LOAD PATHS                                 04.4   •   INSPECTION CUTAWAY',18,GOLD,'consola')
    label(out,(30,56),'From rail to fighting top',36,TEXT,'georgia')
    for j,(key,(group,side)) in enumerate(BANKS.items()):
        x=30+(j%2)*795;y=125+(j//2)*630
        name=('Port' if side<0 else 'Starboard')+'  /  '+('Foremast' if group=='ForeSail' else 'Mainmast')
        label(out,(x,y),key+'    '+NAMES[int(key)]+'   •   '+name,21,TEXT)
        a,ea=isolate(ROOT,LAB,key,group,side);b,eb=isolate(LAB,ROOT,key,group,side)
        eye=(side,.055,-.32 if key!='05' else -.55)
        matrix,centre,_=proof.frame(eye,np.vstack([ea,eb]));mid=matrix[:,:2]@centre
        size=(374,530); dx,dy=np.ptp(np.vstack([ea,eb])@matrix[:,:2],axis=0);width=max(dx+2.4,(dy+3.65)*size[0]/size[1]);
        for i,model in enumerate((a,b)):
            label(out,(x+i*386,y+36),('EXISTING','PROPOSED')[i],16,SEA if i else DIM,'consola')
            out.paste(model.paint(eye,mid,width,size,3),(x+i*386,y+63))
        print(key,group,side,flush=True)
    label(out,(30,1398),'CPU   /   same camera per pair   •   actual near triangles   •   cloth, opposite bank and unrelated details hidden for inspection',16,GOLD,'consola')
    out.save(OUT/'Load-paths.png')


if __name__=='__main__':plate()
