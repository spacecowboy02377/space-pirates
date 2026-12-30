"""Offline QA for the Shearwater fittings. Run with python -B fit.py (NumPy)."""
from pathlib import Path
from collections import Counter
import json
import struct
import numpy as np

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1]
BASE = ART / 'Shipyard/Web/10.glb'
KIT = HERE / '10.glb'


def load(path):
    assert path.is_file(), f'Missing {path}'
    b = path.read_bytes()
    magic, version, total, length, kind = struct.unpack_from('<4sIII4s', b)
    assert (magic, version, total, kind) == (b'glTF', 2, len(b), b'JSON')
    d = json.loads(b[20:20 + length])
    start = length + 28
    assert struct.unpack_from('<I4s', b, start - 8) == (len(b)-start, b'BIN\0')
    assert d['buffers'] == [{'byteLength':len(b)-start}]

    def data(index):
        a = d['accessors'][index]
        v = d['bufferViews'][a['bufferView']]
        dt = {5126:'<f4',5123:'<u2',5125:'<u4'}[a['componentType']]
        count = {'SCALAR':1,'VEC3':3}[a['type']] * a['count']
        assert v['byteOffset'] % 4 == 0 and v['byteLength'] == count * np.dtype(dt).itemsize
        return np.frombuffer(b, dt, count, start+v['byteOffset']).reshape(a['count'], -1)

    parts = {}
    for node in d['nodes']:
        if 'mesh' not in node:
            continue
        assert not {'translation','rotation','scale','matrix'}.intersection(node)
        name = node['name']
        mesh = d['meshes'][node['mesh']]
        assert mesh['name'] == name and name not in parts
        pr, = mesh['primitives']
        assert pr.get('mode',4) == 4
        a = pr['attributes']
        if path == KIT:
            assert set(a) == {'POSITION','NORMAL'}
        p = data(a['POSITION'])
        n = data(a['NORMAL'])
        f = data(pr['indices']).reshape(-1,3)
        assert f.max() < len(p) and np.isfinite(p).all() and p.shape == n.shape
        acc = d['accessors'][a['POSITION']]
        assert np.allclose(p.min(0),acc['min']) and np.allclose(p.max(0),acc['max'])
        parts[name] = (p,n,f,pr['material'])
    return d, parts


def geometry(d, parts):
    assert d['asset']['version'] == '2.0' and not {'textures','images','skins','animations'}.intersection(d)
    root, = d['scenes'][d['scene']]['nodes']
    assert set(d['nodes'][root]['children']) == set(range(len(d['nodes']))) - {root}
    assert 0 < len(d['materials']) <= 5
    for m in d['materials']:
        b = m['pbrMetallicRoughness']
        assert m['alphaMode'] == 'OPAQUE' and b['baseColorFactor'][3] == 1
        assert 0 <= min(b['baseColorFactor']) <= max(b['baseColorFactor']) <= 1
        assert 0 <= b['metallicFactor'] <= 1 and 0 <= b['roughnessFactor'] <= 1
    draws = set()
    sides = {'Bow':[], 'Stern':[]}
    for name,(p,n,f,m) in parts.items():
        section = name.split('_', 1)[0]
        assert (section,m) not in draws and 0 <= m < len(d['materials'])
        draws.add((section,m))
        assert np.allclose(np.linalg.norm(n,axis=1),1,atol=.0001)
        a,b,c = f.T
        cross = np.cross(p[b]-p[a],p[c]-p[a])
        assert (np.linalg.norm(cross,axis=1)>1.e-9).all(),name
        assert ((cross*(n[a]+n[b]+n[c])).sum(1)>0).all(),name
        sides[section].append(p[f].astype(float))
    tris = {k:np.vstack(v) for k,v in sides.items()}
    count = sum(len(t) for t in tris.values())
    assert count < 5500, count
    for section,t in tris.items():
        # Across material and normal seams the stampings must still be closed.
        verts, inv = np.unique(t.reshape(-1,3), axis=0, return_inverse=True)
        f = inv.reshape(-1,3)
        edges = Counter((a,b) for face in f for a,b in zip(face,np.roll(face,-1)))
        assert all(v==1 and edges[b,a]==1 for (a,b),v in edges.items()), section+' open or nonmanifold edge'
        print(section, len(t), 'triangles, bounds', verts.min(0).round(3), verts.max(0).round(3))
    print(count, 'triangles;', len(draws), 'batches;', len(d['materials']), 'materials; closed and wound')
    return tris


def clearances(tris):
    ship = json.loads((ART/'Anchors/fleet.json').read_bytes())['10']
    lock = json.loads((ART/'Locked/approved.json').read_bytes())['10']
    assert ship['name']==lock['name']=='Shearwater' and ship['source']==lock['source']=='Broadside-v2'
    xyz = np.vstack(list(tris.values())) * [-1,1,1]  # GLB to anchor space
    assert np.all(xyz >= ship['bounds']['min']) and np.all(xyz <= ship['bounds']['max'])
    for section,t in tris.items():
        p = t.reshape(-1,3)*[-1,1,1]
        for sail in ship['sails']:
            assert np.any((p.min(0)>sail['max'])|(p.max(0)<sail['min']))
        if section == 'Stern':
            assert p[:,2].max() < -20 and p[:,1].min() > 9
        else:
            assert p[:,2].min()>14.56
            profile=ship['deck']['profile']
            margin = abs(p[:,0])-np.interp(p[:,2], [s['z'] for s in profile], [s['halfWidth'] for s in profile])
            assert margin[(p[:,1]>1.95)&(p[:,2]<20)].min()>0, 'plank intrusion'
    # Conservative swept-radius test: sphere per triangle against the forward half-ray.
    c = xyz.mean(axis=1)
    r = np.linalg.norm(xyz-c[:,None,:],axis=2).max(1)
    def gap(origin,axis,radius):
        offset = c-origin
        along = np.maximum(0,offset@axis)
        return (np.linalg.norm(offset-along[:,None]*axis,axis=1)-r-radius).min()
    for key in ('guns','drives','driveExtras','trim','lance'):
        entries = ship[key] if key!='lance' else [ship[key]]
        margin = min(gap(e['center'],e['direction'],max(e.get('size',[.24]))/2) for e in entries)
        assert margin>0,(key,margin)
        print(key, 'clear by at least %.3f m'%margin)
    # Also protect the foremost *visible* row of gun barrels beyond the playable slots.
    for side in (-1,1):
        for x,y,z,dx,dy,dz in ((2.8214,1.1797,17.270,.9095,.0154,.4154),
                               (3.5426,1.0794,15.496,.9482,.0187,.3171),
                               (2.9702,-.0008,16.825,.8985,-.1177,.4229)):
            origin = [side*x,y,z]
            axis = np.array([side*dx,dy,dz])
            # Subdivide candidate triangles so long, fine points don't inflate the radius bound.
            sub = xyz[xyz[:,:,2].max(1)>14.5]
            for _ in range(3):
                center = sub.mean(1)
                v = center - origin
                d = np.linalg.norm(v - np.maximum(0, v@axis)[:,None]*axis,axis=1)
                sub = sub[d-np.linalg.norm(sub-center[:,None,:],axis=2).max(1)<.31]
                if not len(sub): break
                a,b,c1 = sub.transpose(1,0,2)
                ab,bc,ca = (a+b)/2,(b+c1)/2,(c1+a)/2
                sub = np.concatenate([np.stack(f,1) for f in ((a,ab,ca),(ab,b,bc),(ca,bc,c1),(ab,bc,ca))])
            assert not len(sub),('outer barrel',origin,len(sub))
    print('Fore batteries, decks and curtains clear')


def intersecting(a,b):
    """Triangles that physically cross one another, not just overlapping bounds."""
    def edges_hit(source,target):
        q,r,s=target.transpose(1,0,2)
        n=np.cross(r-q,s-q)
        lines=np.roll(source,-1,axis=1)-source
        dot=lambda x,y: np.sum(x*y,axis=-1)
        den=dot(lines,n[:,None])
        den[abs(den)<1e-12]=np.nan
        offset=source-q[:,None]
        t=-dot(offset,n[:,None])/den
        p=np.cross(offset,lines)
        u=dot(p,(q-s)[:,None])/den
        v=dot(p,(r-q)[:,None])/den
        return ((t>=0)&(t<=1)&(u>=0)&(v>=0)&(u+v<=1)).any(1)
    amin,amax=a.min(1),a.max(1)
    bmin,bmax=b.min(1),b.max(1)
    for start in range(0,len(a),100):
        mask=np.ones((len(a[start:start+100]),len(b)),bool)
        for dim in range(3):
            mask &= amin[start:start+100,dim,None]<=bmax[:,dim]
            mask &= amax[start:start+100,dim,None]>=bmin[:,dim]
        i,j=np.where(mask); i+=start
        if a is b:
            use=i<j; i,j=i[use],j[use]
        use=edges_hit(a[i],b[j])|edges_hit(b[j],a[i])
        yield i[use],j[use]


def contacts(kit,ship):
    for group,t in kit.items():
        # Each surface must connect to the ship either directly or via
        # another fitting: a common vertex or crossing triangle is required.
        parent=list(range(len(t)+1))
        def root(a):
            while a!=parent[a]:
                parent[a]=parent[parent[a]]
                a=parent[a]
            return a
        def join(a,b): parent[root(a)]=root(b)
        by_vertex={}
        for i,face in enumerate(t):
            for v in face: join(i,by_vertex.setdefault(tuple(v),i))
        pieces=len({root(i) for i in range(len(t))})
        for a,b in intersecting(t,t):
            for i,j in zip(a,b): join(i,j)
        contact_counts={}
        lower,upper=t.min((0,1)),t.max((0,1))
        for name,(p,n,f,m) in ship.items():
            if np.any((p.max(0)<lower)|(p.min(0)>upper)): continue
            q=p[f].astype(float)
            q=q[((q.max(1)>=lower)&(q.min(1)<=upper)).all(1)]
            if not len(q): continue
            hits={i for a,b in intersecting(t,q) for i in a}
            if not hits: continue
            assert name in {group+'_'+part for part in ('iron','brass','inset','blade')}, name
            contact_counts[name]=len(hits)
            for i in hits: join(i,len(t))
        floating={root(i) for i in range(len(t))}-{root(len(t))}
        for k in floating:
            q=t[[root(i)==k for i in range(len(t))]]
            print('UNSEATED',len(q),q.min((0,1)).round(3),q.max((0,1)).round(3))
        assert not floating,group+' has detached parts'
        print(group,pieces,'castings seated on',contact_counts)


if __name__ == '__main__':
    kit = geometry(*load(KIT))
    clearances(kit)
    contacts(kit,load(BASE)[1])
