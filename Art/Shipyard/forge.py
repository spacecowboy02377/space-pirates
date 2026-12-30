"""Small indexed modelling tools. Authored in Unity metres: X starboard, Y up, Z bow.
Topology is kept per-surface until normals and UV derivatives have been solved.
"""
from collections import OrderedDict
from math import sin, cos, pi, tau, sqrt
from pathlib import Path
import numpy as np

HERE=Path(__file__).resolve().parent
DEST=HERE.parents[1]/'Unity/Assets/Resources/Fleet'
PARTS=('Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail')
NAMES={2:'Keelwing',5:'Silk Knife',10:'Shearwater',24:'Secondhand Ghost'}
def V(*a): return np.array(a,dtype=float)
X,Y,Z=V(1,0,0),V(0,1,0),V(0,0,1)
def norm(v): return v/max(1e-12,float(v@v)**.5)
def cross(a,b): return V(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def frame(axis):
    w=norm(np.asarray(axis)); u=norm(cross(Y if abs(w[1])<.9 else Z,w)); return u,cross(w,u),w
def lerp(a,b,x): return a+(b-a)*x
def sample(a,b,n): return [lerp(a,b,i/n) for i in range(n+1)]
def arc(a,b,c,n=9):
    a,b,c=map(np.asarray,(a,b,c)); return [(1-t)**2*a+2*(1-t)*t*b+t*t*c for t in sample(0,1,n)]
def curve(points,n=4):
    """Catmull-Rom through control vertices, including the two ends."""
    p=np.array([points[0],*points,points[-1]],float); out=[]
    for a,b,c,d in zip(p,p[1:],p[2:],p[3:]):
        for t in sample(0,1,n)[:-1]: out.append(b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*b-a-3*c+d))))
    return out+[p[-1]]
def rows(a): return a/np.maximum(1e-25,np.linalg.norm(a,axis=1,keepdims=True))

class Batch:
    def __init__(self,group,finish,name):
        self.group,self.finish_id,self.name=group,finish,name
        self.p=[]; self.uv=[]; self.f=[]; self.wrap=[]
    def add(self,p,uv,f,reverse=False):
        b=len(self.p); self.p.extend(p); self.uv.extend(uv)
        if reverse: self.f.extend((a+b,c+b,d+b) for a,d,c in f)
        else: self.f.extend((a+b,c+b,d+b) for a,c,d in f)
    def finish(self):
        # Solve on the same precision vertices the clients will actually receive.
        p=np.array(self.p,'f').astype('d'); uv=np.array(self.uv,'f').astype('d'); f=np.array(self.f,'i')
        i,j,k=f.T; a,b=p[j]-p[i],p[k]-p[i]; s,t=uv[j]-uv[i],uv[k]-uv[i]
        fn=np.cross(a,b); area=np.linalg.norm(fn,axis=1); det=s[:,0]*t[:,1]-s[:,1]*t[:,0]
        ok=(area>1e-9)&(abs(det)>1e-15)
        f=f[ok]; fn=fn[ok]; a,b,s,t=a[ok],b[ok],s[ok],t[ok]; det=det[ok,None]
        ft=rows((t[:,1:]*a-s[:,1:]*b)/det)*area[ok,None]; fb=rows((s[:,:1]*b-t[:,:1]*a)/det)*area[ok,None]
        def average(src):
            data=np.zeros_like(p)
            for j in f.T: np.add.at(data,j,src)
            if self.wrap:
                i,j=np.array(self.wrap).T; data[i]=data[j]=data[i]+data[j]
            return rows(data)
        n=average(fn); tan=average(ft); bit=average(fb)
        tangent=rows(tan-n*(tan*n).sum(axis=1,keepdims=True))
        small=np.linalg.norm(tangent,axis=1)<.98
        if small.any(): tangent[small]=np.array([frame(nn)[0] for nn in n[small]])
        w=np.where((np.cross(n,tangent)*bit).sum(axis=1)<0,-1,1)
        used,idx=np.unique(f,return_inverse=True)
        return (*(np.ascontiguousarray(x[used],'<f4') for x in (p,n,uv,np.column_stack([tangent,w]))),idx.reshape(-1,3).astype('<i4'))

class Yard:
    def __init__(self,design):
        self.design=design; self.batches=OrderedDict(); self.materials={}; self.paints={}
    def batch(self,group,finish,name=None):
        assert group in PARTS
        name=name or (group+'_'+finish)
        key=group,finish,name
        if key not in self.batches: self.batches[key]=Batch(*key)
        return self.batches[key]
    def mat(self,id,key,tint,met,gloss,emit=(0,0,0),paint=''):
        rgb=tuple(int(tint[i:i+2],16)/255 for i in (0,2,4))
        self.materials[id]=(key,rgb,met,gloss,emit,paint)
    def __call__(self,group,finish): return self.batch(group,finish)

def grid(m,p,uv,cols,reverse=False,wrap=False,keep=None):
    f=[]
    for j in range(len(p)//cols-1):
        for i in range(cols-1):
            if keep is not None and not keep(i,j): continue
            a=j*cols+i; b=a+cols
            f.extend(((a,a+1,b+1),(a,b+1,b)))
    if wrap:
        o=len(m.p); m.wrap.extend((o+i,o+i+cols-1) for i in range(0,len(p),cols))
    m.add(p,uv,f,reverse)

def sheet(m,fn,nu,nv,reverse=False,two=False,keep=None,tex=None):
    uv=[(i/nu,j/nv) for j in range(nv+1) for i in range(nu+1)]
    p=[fn(u,v) for u,v in uv]
    if tex: uv=[tex(u,v) for u,v in uv]
    grid(m,p,uv,nu+1,reverse,keep=keep)
    if two: grid(m,p,uv,nu+1,not reverse,keep=keep)

def quad(m,a,b,c,d,out=None,s=1,t=1):
    rev=out is not None and cross(np.subtract(b,a),np.subtract(c,a))@out<0
    m.add((a,b,c,d),((0,0),(s,0),(s,t),(0,t)),((0,1,2),(0,2,3)),rev)

def fan(m,points,out):
    """Convex planar hard end face with projected UVs."""
    p=np.array(points); mid=p.mean(axis=0); u,v,_=frame(out)
    uv=np.column_stack([(p-mid)@u,(p-mid)@v]); rev=cross(p[0]-mid,p[1]-mid)@out<0
    m.add([mid,*p],[(0.,0.),*uv],[(0,i+1,(i+1)%len(p)+1) for i in range(len(p))],rev)

def box(m,pos,size,axes=(X,Y,Z)):
    c=np.asarray(pos); h=[axis*r*.5 for axis,r in zip(axes,size)]
    for i in range(3):
        u,v=h[(i+1)%3],h[(i+2)%3]
        for s in (-1,1):
            q=c+s*h[i]; quad(m,q-u-v,q+u-v,q+u+v,q-u+v,s*h[i],size[(i+1)%3],size[(i+2)%3])

def beam(m,a,b,w,d,up=Y):
    a,b=map(np.asarray,(a,b)); z=norm(b-a); x=norm(cross(up,z)) if abs(up@z)<.999 else frame(z)[0]
    box(m,(a+b)/2,(w,d,float((b-a)@z)),(x,cross(z,x),z))

def chamfer(c,u,v,w,h,b):
    x=w*.5; y=h*.5; b=min(b,.92*x,.92*y)
    return [c+u*i+v*j for i,j in ((x-b,y),(-x+b,y),(-x,y-b),(-x,-y+b),(-x+b,-y),(x-b,-y),(x,-y+b),(x,y-b))]

def plate(m,c,u,v,w,h,d,b=.08,rim=.02):
    """Convex cut-corner stamping; u and v lie on the decorated face."""
    c=np.asarray(c); n=norm(cross(u,v)); r=min(rim,d*.34,w*.16,h*.16)
    rings=[chamfer(c+n*a,u,v,w-e*2,h-e*2,b) for a,e in ((-d*.5,0),(d*.5-r,0),(d*.5,r))]
    fan(m,rings[0],-n); fan(m,rings[-1],n)
    for aa,bb in zip(rings,rings[1:]):
        for i in range(8): quad(m,aa[i-1],aa[i],bb[i],bb[i-1])

def revolve(m,c,axis,profile,n=12,caps=True,basis=None,stretch=1.,phase=0.):
    u,v,w=frame(axis) if basis is None else basis
    c=np.asarray(c); radial=[u*cos(t+phase)+v*sin(t+phase)*stretch for t in sample(0,tau,n)]
    p=[]; uv=[]; length=0
    for j,(x,r) in enumerate(profile):
        if j:
            a,b=profile[j-1]; length+=sqrt((x-a)**2+(r-b)**2)
        p.extend(c+w*x+r*q for q in radial); uv.extend((i/n,length) for i in range(n+1))
    grid(m,p,uv,n+1,wrap=True)
    if caps: fan(m,p[:n],-w); fan(m,p[-n-1:-1],w)

def rod(m,a,b,r,n=8,r2=None,caps=True):
    a,b=map(np.asarray,(a,b)); d=b-a; l=float(d@d)**.5
    if l>1e-5: revolve(m,a,d,[(0,r),(l,r if r2 is None else r2)],n,caps)

def ring(m,c,axis,r,t,n=16,k=5):
    # trace from the inside across the near lip and around to the inside again
    revolve(m,c,axis,[(t*sin(a),r+t*cos(a)) for a in sample(-pi,pi,k)],n,False)

def knob(m,c,r,n=8,axis=Y,stretch=1):
    revolve(m,c,axis,[(-r*stretch*.98,.19*r),(-.6*r*stretch,.8*r),(0,r),(.6*r*stretch,.8*r),(.98*r*stretch,.19*r)],n)

def hose(m,path,r=.045,n=6,end=None,caps=False):
    path=np.array(path); path=path[np.r_[True,np.linalg.norm(np.diff(path,axis=0),axis=1)>1e-5]]
    if len(path)<2: return
    cs=[(cos(t),sin(t)) for t in sample(0,tau,n)]
    p=[]; uv=[]; u,v,w=frame(path[1]-path[0]); start=w; l=0
    for j,c in enumerate(path):
        if j: l+=float(np.linalg.norm(c-path[j-1]))
        w=norm(path[min(j+1,len(path)-1)]-path[max(j-1,0)])
        v=norm(cross(w,u)); u=cross(v,w); f=j/(len(path)-1)
        radius=r(f) if callable(r) else lerp(r,end if end is not None else r,f)
        p.extend(c+radius*(u*x+v*y) for x,y in cs); uv.extend((i/n,l) for i in range(n+1))
    grid(m,p,uv,n+1,wrap=True)
    if caps: fan(m,p[:n],-start); fan(m,p[-n-1:-1],w)

def scroll(m,c,u,v,r,angle,turn=1.2,t=.08,lead=None):
    path=[np.asarray(c)+r*(1-.92*f)*(u*cos(angle+f*tau*turn)+v*sin(angle+f*tau*turn)) for f in sample(0,1,21)]
    if lead is not None: path=arc(np.asarray(lead),path[0]+norm(path[0]-path[1])*r*.68,path[0],6)[:-1]+path
    hose(m,path,t,6,t*.37,True)

def line(m,a,b,sag=.25,r=.029):
    a,b=map(np.asarray,(a,b)); hose(m,arc(a,(a+b)*.5-2*sag*Y,b,7),r,5)
