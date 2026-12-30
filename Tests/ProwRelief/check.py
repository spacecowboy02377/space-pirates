"""The polished work must live entirely in the original bow batches, below the lance."""
import json, sys
from pathlib import Path
from bench import INPUT, NEAR, OUT, fresh, emit, sha
import numpy as np
sys.path.insert(0,str(INPUT/'Tools/Anchors'))
sys.path.insert(0,str(INPUT/'Tests/CrestSafety'))
import geometry as geo, export as anchors, clearance
from exchange import parse_fleet, parse_glb

def pair(root):
    a,b=[(root/p).read_bytes() for p in NEAR]
    doc,glbs=parse_glb(a);materials,batches=parse_fleet(b)
    assert list(geo.PARTS)==[doc['nodes'][j]['name'] for j in doc['scenes'][0]['nodes']]
    assert len(doc['nodes'])==len(batches)+7 and doc['scenes'][0]['name']=='Secondhand Ghost'
    for j,(row,(p,n,u,t,f)) in enumerate(zip(batches,glbs,strict=True)):
        group,name,index,pos,norm,uv,tan,tri=row
        assert doc['nodes'][j+7]=={'mesh':j,'name':name} and j+7 in doc['nodes'][geo.PARTS.index(group)]['children']
        assert doc['meshes'][j]['name']==name and doc['meshes'][j]['primitives'][0]['material']==index
        assert np.array_equal(p*[-1,1,1],pos) and np.array_equal(n*[-1,1,1],norm) and np.array_equal(f[:,[0,2,1]],tri)
        assert np.array_equal(u[:,0],uv[:,0]) and np.array_equal(u[:,1],1-uv[:,1]) and np.array_equal(t*[-1,1,1,1],tan)
        assert np.isfinite(np.column_stack([pos,norm,uv,tan])).all()
        assert np.allclose(np.linalg.norm(norm,axis=1),1,atol=.001) and np.allclose(np.linalg.norm(tan[:,:3],axis=1),1,atol=.001)
        assert np.allclose((norm*tan[:,:3]).sum(1),0,atol=.001)
        x,y,z=pos[tri].transpose(1,0,2);fn=np.cross(y-x,z-x)
        assert (np.linalg.norm(fn,axis=1)>1.e-10).all() and ((fn*norm[tri].sum(1)).sum(1)>0).all(),name
    return materials,batches

def added(root):
    old,ob=pair(INPUT);new,nb=pair(root);assert old==new
    delta=[];orig=[];all_parts={};changes={}
    for before,after in zip(ob,nb,strict=True):
        g,m,i,p,n,u,t,f=after; bp=before[3];bf=before[-1]
        assert before[:3]==after[:3] and all(np.array_equal(a,b[:len(a)]) for a,b in zip(before[3:],after[3:])),m+' original changed'
        orig.append(geo.Mesh(g,m,bp.astype(float),None,None,bf))
        all_parts[m]=geo.Mesh(g,m,p.astype(float),n.astype(float),u.astype(float),f)
        if len(bp)==len(p):assert len(f)==len(bf);continue
        assert m in {'Bow_brass','Bow_iron','Bow_inset'} and g=='Bow' and np.min(f[len(bf):])>=len(bp)
        changes[m]=[len(p)-len(bp),len(f)-len(bf)]
        delta.append(geo.Mesh(g,m,p.astype(float),None,None,f[len(bf):]))
    assert delta, 'Missing chased mask: stock bow has no new carved surfaces'
    return geo.Surface(orig),geo.Surface(delta),all_parts,changes

def check(root):
    stock,kit,parts,changes=added(root)
    hull=geo.Surface(parts.values());model=json.loads((INPUT/'Art/Anchors/fleet.json').read_bytes())['24']
    drives,jets,extras=anchors.propulsion('24',parts);sails,hits=anchors.cloth(parts)
    measured=anchors.numbers(dict(bounds=dict(min=hull.lo.min(1),max=hull.hi.max(1)),lance=anchors.lance(parts,hull),guns=anchors.guns('24',parts,hull),drives=drives,trim=jets,driveExtras=extras,sails=sails,sailHits=hits,deck=anchors.deck(parts,hull)))
    assert all(model[k]==v for k,v in measured.items()),'Shifted gameplay contact'
    lo=kit.lo.min(1);hi=kit.hi.max(1);tri=kit.triangles
    assert lo[1]>.04 and hi[1]<2.69 and lo[2]>17.4 and hi[2]<22.36 and max(abs(lo[0]),abs(hi[0]))<3.1, (lo,hi)
    assert len(tri)<=2800,'near budget'
    assert not clearance.intersects_prism(tri,[-5,2,-20],[5,4.5,20]),'deck'
    lance=np.array(model['lance']['center']);gap=clearance.distance(tri,lance,lance+[0,0,510])-.275
    assert gap>0
    data={'added_vtx_tri':changes,'near_total':[len(parts),sum(len(m.p) for m in parts.values()),len(hull.triangles)],'extra_faces':len(tri),'base_faces':len(stock.triangles),'bounds_m':[lo.tolist(),hi.tolist()],'reverified':list(measured),'lance':model['lance'],'lance_gap_m':float(gap),'glb_sha':sha((root/NEAR[0]).read_bytes())}
    print(json.dumps(data,indent=1));return data
if __name__=='__main__':
    target=fresh(sys.argv[1]);report=check(target)
    if '--record' in sys.argv: emit(target/'geometry.json',json.dumps(report,indent=2).encode())
