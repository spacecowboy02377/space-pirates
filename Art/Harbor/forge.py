"""Analytic mesh workshop. Units metres; +Y up, +Z front. Flat facets intentionally keep hard, engraved highlights."""
from contextlib import contextmanager
import json
from math import sin,cos,pi,tau,sqrt
from pathlib import Path
import struct
import numpy as np

BASE = Path(__file__).resolve().parent
RES = BASE.parents[1]/'Unity/Assets/Resources/Harbor'
KEYS = ('metal','gold','wood','cloth','glass')
# Finish family, tint, metallic, smoothness and emissive radiance (sRGB)
PAINT = {
    'ink': ('metal','141e32',.51,.48,None),
    'iron': ('metal','374860',.56,.46,None),
    'steel': ('metal','778ba4',.61,.56,None),
    'ivory': ('metal','efdcb2',.32,.43,None),
    'gold': ('gold','ffbf58',.66,.57,None),
    'brass': ('gold','ac572a',.63,.41,None),
    'wood': ('wood','894328',.13,.35,None),
    'suit': ('cloth','242339',.09,.34,None),
    'coat': ('cloth','3e2553',.11,.31,None),
    'wine': ('cloth','b51f49',.14,.38,None),
    'sea': ('cloth','137080',.16,.34,None),
    'saffron': ('metal','e76427',.32,.40,None),
    'lens': ('glass','0c1330',.45,.82,None),
    'ice': ('glass','62faff',.08,.54,'32eafa'),
    'rose': ('glass','ff419b',.07,.50,'ff196d'),
    'sun': ('glass','ffbc44',.08,.50,'ff8e18'),
    'mint': ('glass','8effbc',.09,.50,'4affa4'),
    'pearl': ('glass','fff8e0',.08,.45,'ffedbc'),
    'canvas': ('cloth','594c9e',.14,.31,'372576'),
    'silk': ('cloth','c2257b',.16,.47,'8e164b'),
}

def rgb(h): return tuple(int(h[i:i+2],16)/255 for i in (0,2,4)) if h else (0.,0.,0.)
def linear(c): return [v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c]
def unit(p): return p/np.linalg.norm(p)
def rot(x=0,y=0,z=0):
    a,b,c,d,e,f=cos(x),sin(x),cos(y),sin(y),cos(z),sin(z)
    return np.array([[e*c,e*d*b-f*a,e*d*a+f*b],[f*c,f*d*b+e*a,f*d*a-e*b],[-d,c*b,c*a]])

def along(p,q):
    y = unit(np.subtract(q,p)); h = (0,0,1) if abs(y[2])<.92 else (1,0,0)
    x = unit(np.cross(y,h)); return np.stack((x,y,np.cross(x,y)),axis=1)

def sweep(pts):
    # Ear clipping lets the same solid support cutlasses, flaring coat tails and insignia.
    def turn(a,b,c): return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    more=list(range(len(pts)))
    while len(more)>3:
        for j,k in enumerate(more):
            i,l = more[j-1],more[(j+1)%len(more)]; a,b,c=pts[i],pts[k],pts[l]
            if turn(a,b,c)<=1.e-12: continue
            if any(min(turn(a,b,pts[u]),turn(b,c,pts[u]),turn(c,a,pts[u]))>=-1.e-12 for u in more if u not in (i,k,l)): continue
            yield i,k,l
            more.pop(j); break
        else: raise ValueError(f'Self-intersecting outline: {pts}')
    yield tuple(more)

class Mesh:
    def __init__(self, uvscale=1.):
        self.O=np.zeros(3); self.R=np.eye(3); self.groups={}; self.scale=uvscale

    @contextmanager
    def at(self, p=(0,0,0), r=None, s=1.):
        old = self.O,self.R
        self.O = self.O+self.R@p; self.R=self.R@(np.eye(3) if r is None else r)*s
        try: yield self
        finally: self.O,self.R=old

    def surface(self,m,points,faces,smooth=False):
        verts,tri = self.groups.setdefault(m,([],[])); p=np.asarray(points,float)@self.R.T+self.O
        # Compute facets in batches. UVs are world-scale planar projections, never stretched box UVs.
        faces=np.asarray([t for f in faces for t in ([(f[0],f[1],f[2])] if len(f)==3 else [(f[0],f[k],f[k+1]) for k in range(1,len(f)-1)])],dtype=np.int32)
        if not len(faces): return
        if np.linalg.det(self.R)<0: faces=faces[:,::-1]
        corners=p[faces]; n=np.cross(corners[:,1]-corners[:,0],corners[:,2]-corners[:,0]); mag=np.linalg.norm(n,axis=1)
        if mag.min()<1.e-11: raise ValueError(f'zero-area face {m}: {corners[mag.argmin()]}')
        n=n/mag[:,None]; major=np.argmax(np.abs(n),axis=1)
        if smooth:
            normals=np.zeros_like(p); np.add.at(normals,faces,n[:,None,:])
            normals/=np.maximum(1.e-8,np.linalg.norm(normals,axis=1))[:,None]
            normals=normals[faces]
        else: normals=np.broadcast_to(n[:,None,:],corners.shape)
        uvaxes=np.array([[2,1],[0,2],[0,1]])[major]
        uv=np.take_along_axis(corners,uvaxes[:,None,:],axis=2)*self.scale
        block=np.concatenate((corners,normals,uv),axis=2).reshape(-1,8)
        verts.append(block)

    def box(self,m,p,size,r=None):
        x,y,z=(v*.5 for v in size)
        pts=[(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z),(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z)]
        with self.at(p,r): self.surface(m,pts,[(0,1,2,3),(7,6,5,4),(4,5,1,0),(3,2,6,7),(1,5,6,2),(4,0,3,7)])

    def solid(self,m,pts,z,depth):
        pts=list(pts); n=len(pts)
        if sum(x*y2-x2*y for (x,y),(x2,y2) in zip(pts,pts[1:]+pts[:1]))<0: pts.reverse()
        cap=list(sweep(pts)); f=cap+[tuple(k+n for k in reversed(t)) for t in cap]
        f+=[(i+n,(i+1)%n+n,(i+1)%n,i) for i in range(n)]
        self.surface(m,[(x,y,h) for h in (z+depth*.5,z-depth*.5) for x,y in pts],f)

    def plate(self,m,p,size,c=.01,r=None):
        x,y,d=size[0]*.5,size[1]*.5,size[2]; c=min(c,.95*x,.95*y)
        with self.at(p,r): self.solid(m,[(-x+c,-y),(x-c,-y),(x,-y+c),(x,y-c),(x-c,y),(-x+c,y),(-x,y-c),(-x,-y+c)],0,d)

    def loft(self,m,rows,n=12,exp=1.,phase=0.,caps=True,smooth=False):
        # Rows (y, radiusX, radiusZ [,offsetX,offsetZ]); lower to upper. Exponent <1 squarifies.
        def sq(v): return (1 if v>=0 else -1)*abs(v)**exp
        circle=[(sq(sin(tau*i/n+phase)),sq(cos(tau*i/n+phase))) for i in range(n)]
        pts=[(v[0]*row[1]+(row[3] if len(row)>3 else 0),row[0],v[1]*row[2]+(row[4] if len(row)>4 else 0)) for row in rows for v in circle]
        f=[(a+i,a+(i+1)%n,a+(i+1)%n+n,a+n+i) for a in range(0,len(pts)-n,n) for i in range(n)]
        if caps:
            cap=[tuple(range(n-1,-1,-1)),tuple(range(len(pts)-n,len(pts)))]
            if smooth: self.surface(m,pts,cap)
            else: f+=cap
        self.surface(m,pts,f,smooth)

    def ball(self,m,p,radii,n=12,k=7,r=None,smooth=True):
        x,y,z=radii
        with self.at(p,r):
            pts=[(0,-y,0)]+[(x*sin(tau*i/n)*sin(pi*j/k),-y*cos(pi*j/k),z*cos(tau*i/n)*sin(pi*j/k)) for j in range(1,k) for i in range(n)]+[(0,y,0)]
            f=[(0,1+(i+1)%n,i+1) for i in range(n)]
            f+=[(a+i,a+(i+1)%n,a+n+(i+1)%n,a+n+i) for a in range(1,len(pts)-n-1,n) for i in range(n)]
            f+=[(len(pts)-n-1+i,len(pts)-n-1+(i+1)%n,len(pts)-1) for i in range(n)]
            self.surface(m,pts,f,smooth)

    def tube(self,m,p,q,a,b=None,n=8,smooth=False):
        b=a if b is None else b; h=np.linalg.norm(np.subtract(q,p))
        with self.at(p,along(p,q)): self.loft(m,[(0,a,a),(h,b,b)],n,phase=pi/n,smooth=smooth)

    def line(self,m,pts,w,n=6):
        for a,b in zip(pts,pts[1:]): self.tube(m,a,b,w,n=n)

    def beam(self,m,p,q,w,d=None):
        self.box(m,np.add(p,q)*.5,(w,np.linalg.norm(np.subtract(q,p)),d or w),along(p,q))

    def arc(self,m,p,ri,ro,h,n=32,a=0,b=tau,r=None):
        with self.at(p,r):
            rings=[(ro,-h/2),(ro,h/2),(ri,h/2),(ri,-h/2)]
            pts=[(radius*sin(u),y,radius*cos(u)) for u in np.linspace(a,b,n+1) for radius,y in rings]
            f=[(i+j,i+j+4,i+4+(j+1)%4,i+(j+1)%4) for i in range(0,n*4,4) for j in range(4)]
            if abs(b-a-tau)>1.e-6: f+=[(0,1,2,3),(4*n+3,4*n+2,4*n+1,4*n)]
            self.surface(m,pts,f)

    def batches(self):
        for m,(blocks,_) in self.groups.items():
            verts=np.concatenate(blocks).astype('<f4'); verts[:,3:6] = np.round(verts[:,3:6],6)
            v,index=np.unique(verts,axis=0,return_inverse=True); assert len(v)<65536, (m,len(v))
            yield m,v,index.astype('<u2').ravel()

    def save(self,name,web=BASE/'Web',resources=RES):
        web.mkdir(parents=True,exist_ok=True); resources.mkdir(parents=True,exist_ok=True)
        chunks=bytearray(); views=[]; access=[]; prim=[]; mats=[]
        def store(buf,target,stride=None):
            view=dict(buffer=0,byteLength=buf.nbytes,byteOffset=len(chunks),target=target)
            if stride: view['byteStride']=stride
            views.append(view); chunks.extend(buf.tobytes()); chunks.extend(bytes(-len(chunks)%4)); return len(views)-1
        def add(view,kind,n,offset=0,**kw):
            access.append(dict(bufferView=view,type=kind,count=n,byteOffset=offset,componentType=5123 if kind=='SCALAR' else 5126,**kw)); return len(access)-1
        hb=bytearray(struct.pack('<4sI',b'HBR1',len(self.groups))); nv=nt=0
        for i,(m,v,index) in enumerate(self.batches()):
            key,swatch,metal,shine,light=PAINT[m]; tint=rgb(swatch); em=rgb(light)
            hb.extend(struct.pack('<I8fII',KEYS.index(key),*tint,metal,shine,*em,len(v),len(index))); hb.extend(v.tobytes()); hb.extend(index.tobytes())
            nv+=len(v); nt+=len(index)//3
            view=store(v,34962,32); elements=store(index,34963)
            attrs=dict(POSITION=add(view,'VEC3',len(v),min=v[:,:3].min(0).tolist(),max=v[:,:3].max(0).tolist()),NORMAL=add(view,'VEC3',len(v),12),TEXCOORD_0=add(view,'VEC2',len(v),24))
            prim.append(dict(attributes=attrs,indices=add(elements,'SCALAR',len(index)),material=i))
            mats.append(dict(name=m,extras=dict(finish=key),doubleSided=key=='cloth',pbrMetallicRoughness=dict(baseColorFactor=linear(tint)+[1.],metallicFactor=metal,roughnessFactor=1-shine),emissiveFactor=linear(em)))
        doc=dict(asset=dict(version='2.0',generator='Harbor / Solar'),scene=0,scenes=[dict(nodes=[0])],nodes=[dict(name=name,mesh=0)],meshes=[dict(name=name,primitives=prim)],materials=mats,accessors=access,bufferViews=views,buffers=[dict(byteLength=len(chunks))])
        j=json.dumps(doc,separators=(',',':')).encode(); j+=b' '*(-len(j)%4)
        blob=struct.pack('<4sIII4s',b'glTF',2,len(j)+len(chunks)+28,len(j),b'JSON')+j+struct.pack('<I4s',len(chunks),b'BIN\0')+chunks
        (web/(name+'.glb')).write_bytes(blob); (resources/(name+'.bytes')).write_bytes(hb)
        print(f'{name:9s} {nt:6d} triangles | {nv:6d} vertices | {len(mats):2d} batches | {len(blob):8d} glb | {len(hb):8d} bytes')
