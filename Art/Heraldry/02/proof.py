"""CPU-only depth-tested comparison against the Keelwing Web asset. Run python -B proof.py."""
from pathlib import Path
from collections import Counter
import os
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import json
import struct
from math import radians, sin, cos
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT=Path(__file__).resolve().parent
ART=OUT.parents[1]
SHIP=ART/'Shipyard/Web/02.glb'
KIT=OUT/'02.glb'


def read_glb(path):
    b=path.read_bytes()
    magic,version,size,length,tag=struct.unpack_from('<4sIII4s',b)
    assert (magic,version,size,tag)==(b'glTF',2,len(b),b'JSON')
    doc=json.loads(b[20:20+length])
    size,tag=struct.unpack_from('<I4s',b,20+length)
    assert tag==b'BIN\x00' and size+28+length==len(b)
    assert not any(any(k in node for k in ('translation','scale','rotation','matrix')) for node in doc['nodes'])
    def get(i):
        a=doc['accessors'][i]
        v=doc['bufferViews'][a['bufferView']]
        assert not v.get('byteStride')
        start=28+length+v.get('byteOffset',0)+a.get('byteOffset',0)
        dtype={5126:'<f4',5123:'<u2',5125:'<u4'}[a['componentType']]
        width={'SCALAR':1,'VEC3':3}[a['type']]
        arr=np.frombuffer(b,dtype,a['count']*width,start).reshape(-1,width)
        assert start%4==0 and arr.nbytes<=v['byteLength']
        return arr
    pieces=[]
    for node in doc['nodes']:
        if 'mesh' not in node: continue
        for pr in doc['meshes'][node['mesh']]['primitives']:
            mat=doc['materials'][pr['material']]
            p,n=(get(pr['attributes'][key]) for key in ('POSITION','NORMAL'))
            f=get(pr['indices']).reshape(-1,3)
            pieces.append((node['name'],mat,p,n,f))
    return doc,pieces


def check():
    assert KIT.is_file(), 'Missing 02 bow kit'
    d,kit=read_glb(KIT)
    assert d['scenes']==[{'nodes':[0]}] and d['scene']==0
    assert len(d['nodes'])==len(d['meshes'])==1 and d['nodes'][0]['mesh']==0
    assert all(x['name'].startswith('Bow_') for x in d['nodes']+d['meshes'])
    assert not set(d).intersection(('textures','animations','images','skins','cameras'))
    assert len(kit)==len(d['materials'])<=5
    tris=sum(len(f) for _,_,_,_,f in kit)
    assert 0<tris<5500, tris
    for pr,(_,m,p,n,f) in zip(d['meshes'][0]['primitives'],kit):
        assert pr.get('mode',4)==4 and set(pr['attributes'])=={'POSITION','NORMAL'}
        assert m.get('alphaMode','OPAQUE')=='OPAQUE' and 'Texture' not in str(m)
        color=m['pbrMetallicRoughness']['baseColorFactor']
        assert len(color)==4 and color[3]==1 and all(0<=x<=1 for x in color)
        assert p.shape==n.shape and len(f) and np.isfinite(p).all() and np.isfinite(n).all()
        assert f.max()<len(p) and np.allclose(np.linalg.norm(n,axis=1),1,atol=.0001)
        a,b,c=p[f].transpose(1,0,2)
        s=np.cross(b-a,c-a)
        assert np.linalg.norm(s,axis=1).min()>1e-8, m['name']
        assert (np.sum(s*n[f].mean(1),axis=1)>0).all(), m['name']
        print(m['name'],len(f),'tris')
    faces=np.vstack([p[f] for _,_,p,_,f in kit])
    edges=Counter((tuple(a),tuple(b)) for f in faces for a,b in zip(f,np.roll(f,1,axis=0)))
    assert all(c==1 and edges[b,a]==1 for (a,b),c in edges.items()),'Open or duplicated edges'
    p=np.vstack([piece[2] for piece in kit])
    print('Total',tris,'tris. Bounds (GLB m)',p.min(0),p.max(0))
    anchors=json.loads((ART/'Anchors/fleet.json').read_text())['02']
    assert p[:,1].max()<anchors['deck']['plankY'] and p[:,2].min()>14
    # Hull-relative X reflection per Anchors README. The kit AABB must clear every
    # outgoing muzzle/jet half-line, including the entire aperture, not just its centre.
    lo,hi=p.min(0),p.max(0)
    for group in ('guns','trim','drives','lance'):
        gaps=[]
        for entry in anchors[group] if group!='lance' else [anchors['lance']]:
            centre,axis=np.asarray([entry['center'],entry['direction']])*[-1,1,1]
            separations=np.where(axis>=0,centre-hi,lo-centre)
            gap=max(separations)-max(entry.get('size',[0]))/2
            assert gap>0,(group,gap)
            gaps.append(gap)
        print(group,'lower bound clearance',round(min(gaps),3),'m')
    return kit,tris


def unit(v):
    return np.asarray(v)/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)


def crosses(first,second):
    """Pairs of triangle indices: an edge of first pierces the face of second."""
    start=first
    rays=np.roll(first,-1,axis=1)-start
    a,b,c=(second[:,i,None,:] for i in range(3))
    e1,e2=b-a,c-a
    p=np.cross(rays,e2)
    det=(e1*p).sum(-1)
    det[np.abs(det)<1.e-12]=np.nan
    s=start-a
    q=np.cross(s,e1)
    u=(s*p).sum(-1)/det; v=(rays*q).sum(-1)/det; t=(e2*q).sum(-1)/det
    return ((t>0)&(t<1)&(u>0)&(v>0)&(u+v<1)).any(axis=1)


def mount_check(kit,ship):
    """Check the finished GLB for unsupported pieces, even tiny studs."""
    pieces=np.vstack([p[f] for _,_,p,_,f in kit]).astype(float)
    shell=[]; protected=[]
    for name,_,p,_,f in ship:
        if not name.startswith(('Bow_','Keel_')):continue
        q=p[f]
        q=q[((q.min(1)<pieces.max((0,1)))&(q.max(1)>pieces.min((0,1)))).all(1)]
        shell.extend(q)
        protected.extend([name in ('Bow_lamp','Bow_ion','Bow_flux','Bow_deck')]*len(q))
    shell=np.asarray(shell,float)
    p=np.vstack((pieces,shell))
    n=len(pieces)
    parent=np.arange(n+1)
    def root(i):
        while parent[i]!=i:
            parent[i]=parent[parent[i]];i=parent[i]
        return i
    def join(i,j):
        i,j=root(i),root(j)
        if i!=j:parent[i]=j
    prev={}
    for i,face in enumerate(pieces):
        for v in face:join(i,prev.setdefault(tuple(v),i))
    bounds=p.min(1),p.max(1)
    lo,hi=bounds
    hull_hits=[]
    for k in range(0,n,64):
        chunk=np.arange(k,min(k+64,n))
        mask=np.arange(len(p))[None,:]>chunk[:,None]
        for dim in [2,1,0]:
            mask&=lo[chunk,dim,None]<=hi[None,:,dim]
            mask&=hi[chunk,dim,None]>=lo[None,:,dim]
        i,j=np.nonzero(mask); i+=k
        ok=crosses(p[i],p[j])|crosses(p[j],p[i])
        for a,b in zip(i[ok],j[ok]):
            if b>=n:
                assert not protected[b-n], 'Intersection with lamp, thruster or deck'
                hull_hits.append(a)
            join(a,min(b,n))
    g=np.array([root(i) for i in range(n)])
    for i in np.unique(g[g!=root(n)]):
        q=pieces[g==i]
        print('Disconnected',len(q),'faces',q.min((0,1)).round(3),q.max((0,1)).round(3))
    print(len(set(hull_hits)),'triangles seated on the original bow or keel')
    assert (g==root(n)).all(), 'Unseated ornament'


def render(pieces,centre,width,angle,elevation,w,h,clip=-100):
    ang,el=map(radians,(angle,elevation))
    view=np.array([sin(ang)*cos(el),sin(el),cos(ang)*cos(el)])
    right=np.array([cos(ang),0,-sin(ang)])
    up=np.cross(view,right)
    t=np.array([right,-up,view]).T
    scale=w/width
    depth=np.full((h,w),-1e5,np.float32)
    colors=np.zeros((h,w,3),np.float32)
    norm=np.zeros_like(colors)
    ids=np.zeros((h,w),np.uint8)
    metal=np.zeros_like(depth)
    xx=np.arange(w,dtype=np.float32)[None,:]
    yy=np.arange(h,dtype=np.float32)[:,None]
    for name,m,p,n,f in pieces:
        q=((p-centre)@t*[scale,scale,1]+[w/2,h/2,0]).astype('f')
        tri=q[f]
        low=tri.min(1);high=tri.max(1)
        vis=(low[:,0]<w)&(low[:,1]<h)&(high[:,0]>=0)&(high[:,1]>=0)&(high[:,2]>=clip)
        if not vis.any():continue
        pbr=m['pbrMetallicRoughness']
        col=np.asarray(pbr.get('baseColorFactor',[1,1,1,1])[:3])
        mt=pbr.get('metallicFactor',1)
        is_kit=name=='Bow_KeelwingMeridian'
        if m['name'] in ('silk','great'):col=[.047,.63,.84]
        if m['name']=='flag':col=[.015,.011,.025]
        col=col+np.asarray(m.get('emissiveFactor',[0,0,0]))*.6
        left,bottom=np.maximum(np.ceil(low[vis,:2]).astype(int),0).T
        rightx,top=np.minimum(np.floor(high[vis,:2]).astype(int)+1,[w,h]).T
        p0,p1,p2=tri[vis].transpose(1,0,2)
        u=p1-p0; v=p2-p0
        det=u[:,0]*v[:,1]-v[:,0]*u[:,1]
        nn=n[f[vis]]
        for i in np.flatnonzero((left<rightx)&(bottom<top)&(abs(det)>1e-6)):
            if is_kit and det[i]>0: continue
            x0,y0,z0=p0[i]; xa,xb,ya,yb=left[i],rightx[i],bottom[i],top[i]
            x=xx[:,xa:xb]-x0; y=yy[ya:yb,:]-y0
            r=(x*v[i,1]-y*v[i,0])/det[i]
            s=(y*u[i,0]-x*u[i,1])/det[i]
            z=z0+r*u[i,2]+s*v[i,2]
            msk=(r>=-1e-5)&(s>=-1e-5)&(r+s<=1.00001)&(z>depth[ya:yb,xa:xb])
            a,b=np.nonzero(msk)
            if not len(a):continue
            idx=(a+ya,b+xa)
            depth[idx]=z[a,b]
            colors[idx]=col
            metal[idx]=mt
            ids[idx]=2 if is_kit else 1
            A,B,C=nn[i]
            norm[idx]=A+r[a,b,None]*(B-A)+s[a,b,None]*(C-A)
    # Deferred CPU shading in linear space. A small screen-space contact term
    # shows the actual occlusion at the joints without baking anything in GLB.
    key=unit(view*.63+up*.93-right*.69)
    rim=unit(view*.17+right*.96+up*.24)
    sky=np.linspace([18,31,46],[6,13,24],h)[:,None,:]
    rgb=np.broadcast_to(sky,(h,w,3)).astype(np.uint8).copy()
    occ=np.zeros((h,w),np.float32)
    for r in [.021,.073,.18]:
        d=max(1,int(scale*r))
        for dy,dx in [(d,0),(-d,0),(0,d),(0,-d),(d,d),(-d,-d),(-d,d),(d,-d)]:
            dz=np.roll(depth,(dy,dx),(0,1))-depth
            occ+=((dz>r*.55)&(dz<r*9)).astype('f')*.036
    for y0 in range(0,h,96):
        sl=slice(y0,y0+96)
        N=unit(norm[sl]); c=colors[sl]; mt=metal[sl,:,None]
        N=np.where((N@view<0)[:,:,None],-N,N)
        l=np.maximum(0,N@key); r=np.maximum(0,N@rim)
        spec=np.maximum(0,N@unit(key+view))**36+.6*np.maximum(0,N@unit(rim+view))**56
        lit=(.24+.68*l+.26*r+.13*(N@up))[:,:,None]*c
        lit+=spec[:,:,None]*(mt*c+.20)*.83
        lit*=1-occ[sl,:,None]
        mask=ids[sl]!=0
        rgb[sl][mask]=np.uint8(np.clip(lit[mask],0,1)**(1/2.2)*255)
    return Image.fromarray(rgb),ids


def plate(ship,kit,tris):
    sheet=Image.new('RGB',(2352,1312),'#08111d')
    draw=ImageDraw.Draw(sheet)
    ivory,gold,blue,muted='#f6f0e4','#f5ce83','#66dbe9','#9dafc3'
    def text(x,y,label,sz,col,face='consola',anchor='lm'):
        path=Path('C:/Windows/Fonts')/(face+'.ttf')
        font=ImageFont.truetype(str(path),sz) if path.exists() else ImageFont.load_default(size=sz)
        draw.text((x,y),label,font=font,fill=col,anchor=anchor)
    def panel(x,y,w,h,centre,width,az,el):
        # Same camera and depth buffer for both assets, no scene transforms, no paste-over.
        im,ids=render(ship+kit,centre,width,az,el,w*3//2,h*3//2)
        visible=np.count_nonzero(ids==2)
        print('Overlay',az,'deg:',visible,'visible accessory samples')
        assert visible>500 and np.count_nonzero(ids==1)>500
        sheet.paste(im.resize((w,h),Image.Resampling.LANCZOS),(x,y))
    text(40,58,'02   /   Keelwing',52,ivory,'georgia')
    text(535,60,'THE MERIDIAN BIRD     /     GILDED FIGUREHEAD  +  MARINER’S ASTROLABE',23,gold)
    text(2312,60,'BOW    •    1:1 GLB OVERLAY',23,blue,'consolab','rm')
    draw.line((40,102,2312,102),'#36516a',2)
    panel(40,124,1500,1092,[0,-.42,19.2],8.35,8,-7)
    panel(1556,124,756,622,[1.199,10.147,1.286],45.6,31,-3)
    # Keep both the hooked bill and the lower cutwater dial in the quarter view.
    panel(1556,762,756,454,[.925,-.57,19.146],8.42,34,-12)
    draw.line((40,1236,2312,1236),'#36516a',2)
    text(40,1268,'08°  /  FORE',23,blue,'consolab')
    x=260; w=round(1500/8.35)
    draw.line((x,1267,x+w,1267),gold,3)
    for t in (x,x+w):draw.line((t,1260,t,1274),gold,3)
    text(x+w+16,1268,'1 m',21,gold)
    text(590,1268,'Bow_KeelwingMeridian     /     '+f'{tris:,} TRIS     /     {len(kit)} OPAQUE PBR',21,muted)
    text(1556,1268,'31°  /  HULL      34°  /  DETAIL',22,blue,'consolab')
    text(2312,1268,'CPU  ·  Z-BUFFER',20,muted,'consola','rm')
    sheet.save(OUT/'proof.png')


if __name__=='__main__':
    kit,tris=check()
    _,ship=read_glb(SHIP)
    mount_check(kit,ship)
    plate(ship,kit,tris)
