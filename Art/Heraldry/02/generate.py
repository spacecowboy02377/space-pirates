"""Keelwing | The Meridian Bird. Rebuild locally: python -B generate.py

Sculpted in Web glTF coordinates in metres: +Y up, +Z bow. No hull or
reference geometry is included. The single mesh is attached at identity.
"""
import os
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import json
import struct
from pathlib import Path
from math import cos, sin, pi, radians
import numpy as np

OUT=Path(__file__).resolve().parent
TAU=2*pi
GOLD, LIGHT, NIGHT, BLUE, SEA=range(5)
METALS=[('Burnished gold','da852c',.74,.36),('Pale gilt','ffda78',.71,.29),
        ('Blue black champleve','0c1d3c',.38,.39),('Cobalt enamel','1259b1',.21,.26),
        ('Lagoon spinel','42e1ef',.26,.20)]
NAME='Bow_KeelwingMeridian'
X,Y,Z=np.eye(3)


def vec(*v):
    return np.array(v,dtype=float)


def unit(v):
    v=np.asarray(v)
    return v/np.linalg.norm(v,axis=-1,keepdims=True)


class Carving:
    def __init__(self):
        self.groups=[[] for _ in METALS]

    def count(self):
        return sum(len(g) for g in self.groups)

    def solid(self,points,faces,materials,crease=40):
        """Orient closed shells, retaining hard cut edges and soft worked faces."""
        p=np.array(points,float)
        f=np.array(faces,int)
        a,b,c=p[f].transpose(1,0,2)
        normals=np.cross(b-a,c-a)
        signed=np.sum((a-p.mean(0))*normals)
        if signed<0:
            f=f[:,::-1];normals=-normals
        normals=unit(normals)
        assert np.isfinite(normals).all()
        corner=np.repeat(normals[:,None,:],3,axis=1)
        if crease:
            threshold=cos(radians(crease))
            for i in range(len(p)):
                rows,cols=np.nonzero(f==i)
                if not len(rows):continue
                n=normals[rows]
                corner[rows,cols]=unit((n@n.T>=threshold)@n)
        for tri,norm,mat in zip(p[f],corner,materials):
            self.groups[mat].append(np.concatenate((tri,norm),axis=1))

    def loft(self,rings,mat,crease=40,closed=False):
        """Sweep rings. A singleton is a true pole, never a zero-area cap."""
        points=[]; faces=[]; mats=[]; sections=[]
        for ring in rings:
            sections.append(list(range(len(points),len(points)+len(ring))))
            points.extend(ring)
        n=max(map(len,sections))
        def emit(face,i,j):
            faces.append(face);mats.append(mat(i,j) if callable(mat) else mat)
        for i,(a,b) in enumerate(zip(sections,sections[1:]+(sections[:1] if closed else []))):
            for j in range(n):
                k=(j+1)%n
                if len(a)>1:emit((a[j],a[k],b[j%len(b)]),i,j)
                if len(b)>1:emit((a[k%len(a)],b[k],b[j]),i,j)
        if not closed:
            for i,ring in [(-1,sections[0][::-1]),(len(rings)-1,sections[-1])]:
                for j in range(1,len(ring)-1):emit((ring[0],ring[j],ring[j+1]),i,0)
        self.solid(points,faces,mats,crease)

    def turned(self,origin,a,b,profile,n,mat,crease=44,closed=False):
        axis=np.cross(a,b)
        circle=[a*cos(t*TAU/n)+b*sin(t*TAU/n) for t in range(n)]
        rings=[[origin+off*axis+radius*c for c in (circle if radius else [circle[0]])] for off,radius in profile]
        self.loft(rings,mat,crease,closed)

    def bead(self,origin,a,b,size,depth,mat,n=8):
        self.turned(origin,a,b,[(-depth,0),(0,size),(.58*depth,.8*size),(depth,0)],n,mat,52)

    def tube(self,path,radii,axis,mat,n=6,crease=56):
        path=np.array(path)
        dirs=unit(np.gradient(path,axis=0))
        rings=[]
        for c,d,r in zip(path,dirs,radii):
            a=unit(np.cross(d,axis));b=np.cross(d,a)
            rings.append([c+r*(a*cos(TAU*j/n)+b*sin(TAU*j/n)) for j in range(n)] if r else [c])
        self.loft(rings,mat,crease)

    def feather(self,warp,control,width,base,height,style,n=7):
        """A chisel-cut quill with a pitched spine and individually gilded edges."""
        a,b,c,d=np.array(control)
        # Lateral fraction and height. The rear facet beds into the preceding tier.
        profile=[(-1,.08),(-.75,.54),(-.12,.9),(.05,1),(.76,.61),(1,.12),(.65,-.38),(-.61,-.38)]
        rings=[]
        for i,t in enumerate(np.linspace(0,1,n)):
            s=1-t
            q=s**3*a+3*t*s*s*b+3*t*t*s*c+t**3*d
            du,dv=unit(s*s*(b-a)+2*t*s*(c-b)+t*t*(d-c))
            ortho=vec(-dv,du)
            taper=sin(pi*(t**.8))**.74 if 0<i<n-1 else 0
            bed=base[0]*s+base[1]*t
            if taper:
                ring=[warp(*(q+ortho*(width*w*taper)),bed+height*taper*h) for w,h in profile]
            else:ring=[warp(*q,bed)]
            rings.append(ring)
        self.loft(rings,lambda i,j:style[j],34)

    def write(self,path):
        d={'asset':{'version':'2.0','generator':'Keelwing / Meridian Bird'},'scene':0,
           'scenes':[{'nodes':[0]}],'nodes':[{'name':NAME,'mesh':0}],
           'meshes':[{'name':NAME,'primitives':[]}], 'materials':[],
           'buffers':[],'bufferViews':[],'accessors':[]}
        data=bytearray()
        def buf(arr,kind):
            vertex=kind=='VEC3'
            a={'bufferView':len(d['bufferViews']),'componentType':5126 if vertex else 5123,
               'type':kind,'count':len(arr),'min':arr.min(0).reshape(-1).tolist(),'max':arr.max(0).reshape(-1).tolist()}
            d['bufferViews'].append({'buffer':0,'byteOffset':len(data),'byteLength':arr.nbytes,'target':34962 if vertex else 34963})
            data.extend(arr.tobytes()); data.extend(b'\0'*(-len(data)%4))
            d['accessors'].append(a)
            return len(d['accessors'])-1
        for i,group in enumerate(self.groups):
            label,color,metal,rough=METALS[i]
            c=np.array(list(bytes.fromhex(color)))/255
            linear=np.where(c<.04045,c/12.92,((c+.055)/1.055)**2.4)
            pbr={'baseColorFactor':[*linear.tolist(),1.0],'metallicFactor':metal,'roughnessFactor':rough}
            d['materials'].append({'name':label,'alphaMode':'OPAQUE','doubleSided':False,'pbrMetallicRoughness':pbr})
            rows=np.asarray(group,dtype='<f4').reshape(-1,6)
            vs,ids=np.unique(rows,axis=0,return_inverse=True)
            assert len(vs)<65536
            d['meshes'][0]['primitives'].append({'mode':4,'material':i,'attributes':{
                'POSITION':buf(vs[:,:3],'VEC3'),'NORMAL':buf(vs[:,3:],'VEC3')},'indices':buf(ids.ravel().astype('<u2'),'SCALAR')})
        d['buffers']=[{'byteLength':len(data)}]
        header=json.dumps(d,separators=(',',':')).encode();header+=b' '*(-len(header)%4)
        glb=struct.pack('<4sIII4s',b'glTF',2,28+len(data)+len(header),len(header),b'JSON')+header+struct.pack('<I4s',len(data),b'BIN\0')+data
        path.write_bytes(glb)


AZURE=[GOLD,LIGHT,GOLD,BLUE,LIGHT,GOLD,NIGHT,GOLD]
LAPIS=[GOLD,BLUE,SEA,BLUE,LIGHT,GOLD,NIGHT,GOLD]
GILT=[GOLD,GOLD,LIGHT,LIGHT,GOLD,GOLD,NIGHT,GOLD]


def cheek(u,y,h,side):
    """Fair the 02 bow sections (u = 20 - z) across the narrow existing mouldings."""
    yy=[-1.5,-1,-.6,-.2,.2,.8]
    widths=[(.1,.13,.14,.14,.15,.21),(.15,.17,.21,.32,.46,.62),
            (.22,.36,.65,.81,.95,1.04),(.44,.83,1.03,1.22,1.31,1.39),
            (1.0,1.26,1.47,1.59,1.69,1.74),(1.51,1.82,2,2.12,2.21,2.25),
            (2.09,2.41,2.55,2.68,2.73,2.75),(2.26,2.56,2.70,2.84,2.93,2.94)]
    radius=np.interp(u,[0,.5,1,1.5,2,3,4,4.5],[np.interp(y,yy,k) for k in widths])
    return vec(side*(radius+h),y,20-u)


def vanes(s):
    # A swept wrist, long pointed primaries and a second tier of short coverts.
    for sign in [-1,1]:
        def wing(u,y,h):
            # Lift the wrists off the stem, then roll the plumage aft onto the
            # cheeks. The movement dies out at the original long primary tips.
            lift=np.interp(u,[0,.45,1.1,2,3.3,4.4],[.63,.59,.42,.17,.04,0])
            sweep=np.interp(u,[0,.55,.85,1.5,2.5],[0,.36,.34,.16,0])
            return cheek(u+sweep,y+lift,h,sign)
        # Tuck the inboard quill under the throat and carry the next two
        # aft. Leave a real opening between the gilt bail and the fan.
        primaries=[
            ((.16,.30),(.47,.18),(.37,-.69),(1.24,-1.67),.144),
            ((.32,.42),(1.48,.13),(1.91,-1.03),(2.32,-1.78),.164),
            ((.55,.50),(1.60,.05),(1.92,-1.21),(2.67,-1.80),.225),
            ((.76,.57),(1.68,-.12),(1.95,-1.14),(3.11,-1.63),.15),
            ((.96,.63),(1.79,-.14),(2.19,-1.03),(3.68,-1.34),.24),
            ((1.06,.67),(1.94,-.15),(2.64,-.86),(3.91,-.98),.228),
            ((1.16,.74),(2.17,-.03),(3.04,-.66),(4.22,-.61),.195)]
        for i,(*ctrl,w) in enumerate(primaries):
            # Stand the central strip of lapis proud of both flanking quills.
            bed=(.222,.155) if i==2 else (.11+i*.016,.075)
            s.feather(wing,ctrl,w,bed,.154,AZURE if i%2 else LAPIS)
        for i in range(4):
            t=i/3
            s.feather(wing,[(.02+.71*t,.31+.22*t),(.43+.73*t,.30+.51*t),
                            (.44+1.11*t,-.03+.45*t),(.68+1.53*t,-.29+.12*t)],
                      .168,(.196+.086*t,.245),.183,GILT if i%2==0 else AZURE,6)
        s.feather(wing,[(-.11,.31),(.70,.6),(.71,1.16),(1.49,.73)],.236,(.16,.18),.23,AZURE,8)
        s.feather(wing,[(.75,.76),(1.38,1.04),(1.75,.14),(2.97,-.27)],.138,(.26,.136),.157,GILT,7)
        # Scroll at the carpal joint, flaring out of the leading gilded rail.
        curl=[(.01,.34,.25),(.36,.53,.34),(.75,.8,.37),(.925,.866,.367),(1.06,.87,.37),
              (1.18,.826,.38),(1.24,.76,.4),(1.259,.66,.427),(1.23,.58,.45),
              (1.10,.51,.44),(.99,.59,.43),(1.01,.68,.44),(1.08,.67,.45)]
        s.tube([wing(*q) for q in curl],[.03,.063,.061,.059,.057,.056,.054,.052,.05,.044,.038,.032,.024],X, LIGHT,5)
        # A pair of stepped shoulder sockets fixes the swept wings to the throat.
        s.tube([vec(sign*x,y,z) for x,y,z in [(.16,.85,20.1),(.35,.86,19.95),(.50,.89,19.82),(.78,.98,19.61)]],[.128,.141,.111,.085],Y,lambda i,j: LIGHT if i==1 else GOLD,8,42)
        s.bead(vec(.47*sign,.884,19.988),unit(X-.56*sign*Z),Y,.063,.04,SEA,8)


DIAL=vec(0,-2.096,18.519)
V=unit(vec(0,1,.94)); F=np.cross(X,V)


def star(s,o,a,b,r,h,mat):
    n=np.cross(a,b)
    ring=[o+(cos(i*pi/4)*a+sin(i*pi/4)*b)*(r if i%2==0 else r*.275) for i in range(8)]
    s.loft([[o-n*h*.35],ring,[o+n*h]],mat,0)


def instrument(s):
    # Suspend the full-size astrolabe on the sloped lower cutwater. The two
    # long blue streamers now clasp its rim from the inner wing feathers.
    for side in [-1,1]:
        def tail(x,y,h):
            z=np.interp(-y,[-.25,.4,1,1.5,2,2.55],[18.97,18.94,18.85,18.71,18.36,17.73])
            return vec(x*side,y,z+h)
        s.feather(tail,[(1.18,.24),(.62,-.34),(.25,-1.52),(.96,-2.51)],.218,(-.04,.021),.152,AZURE,8)
        s.feather(tail,[(1.01,.09),(.43,-.55),(.89,-1.57),(1.18,-2.14)],.143,(-.13,-.075),.16,GILT,6)
        # A bifurcated gilt bail runs from both quills to the suspension eye.
        bail=[(.91,-.29,18.972),(.728,-.73,19.028),(.419,-1.16,19.041),
              (.15,-1.406,19.094),(.064,-1.517,19.091)]
        s.tube([vec(side*x,y,z) for x,y,z in bail],[0,.061,.045,.035,0],Z,LIGHT,4,28)
    # Turned backing, raised graduated limb, off-axis ecliptic and suspension eye.
    s.turned(DIAL,X,V,[(-.34,.21),(-.13,.56),(-.075,.689),(.015,.689),(.063,.651),(.063,.601),(.045,.565),(.045,.48),(.053,.461),(.046,.44)],36,
             lambda i,j:[NIGHT,GOLD,GOLD,LIGHT,GOLD,LIGHT,NIGHT,GOLD,BLUE,NIGHT][i],32)
    def polar(a):return cos(a)*X+sin(a)*V
    for i in range(24):
        a=i*TAU/24
        outer=DIAL+.048*F+polar(a)*.571
        inner=DIAL+.054*F+polar(a)*(.482 if i%3==0 else .52)
        width=.018 if i%3==0 else .009
        s.tube([inner,outer],[width,width*.73],F,LIGHT,4,0)
    s.turned(DIAL+.121*V,X,V,[(.046,.307),(.08,.309),(.089,.284),(.046,.278)],24,
             lambda i,j:[GOLD,LIGHT,GOLD,NIGHT][i],20,True)
    for k in range(4):
        a=k*TAU/4
        s.tube([DIAL+.067*F+polar(a)*.054,DIAL+.067*F+polar(a)*.47],[.025,.012],F,GOLD,4,0)
        star(s,DIAL+.082*F+.393*polar(a),X,V,.083,.029,LIGHT)
    # Sighting rule with twin vanes, a faceted stud at the pivot.
    P=polar(.56)
    for side in [-1,1]:
        s.tube([DIAL+.114*F+side*u*P for u in (.063,.225,.405,.515)], [.064,.029,.05,0],F,LIGHT,4,0)
        s.tube([DIAL+.41*side*P+t*F for t in (.094,.20)],[.05,.035],P,GOLD,4,0)
    s.turned(DIAL,X,V,[(.086,.125),(.158,.132),(.178,.093)],12,lambda i,j: GOLD if i==0 else LIGHT,27)
    s.bead(DIAL+.182*F,X,V,.077,.048,SEA,9)
    s.turned(DIAL+.746*V,X,V,[(-.037,.095),(.019,.128),(.064,.102),(.04,.064),(-.007,.059)],12,LIGHT,50,True)


def bird(s):
    # The hooked bill turns to port in the front elevation so it reads across
    # the stem, not as a second gun. The neck grows out of a socket under the spar.
    theta=radians(-36)
    A=cos(theta)*X-sin(theta)*Z
    B=sin(theta)*X+cos(theta)*Z
    H=vec(-.866,1.44,21.06)
    def local(x,y,z):return H+x*A+y*Y+z*B
    # Curl the neck out from beneath the spar; the hook still turns to port.
    body=[(0,.701,.115,20.12,.154),(0,.736,.26,20.155,.282),(0,.81,.352,20.20,.361),
          (-.118,.874,.388,20.26,.368),(-.695,.949,.224,20.389,.266),
          (-.812,1.161,.198,20.568,.277),(-.742,1.415,.181,20.856,.226)]
    bank=[0,0,0,.008,.047,.022,0]
    s.loft([[vec(x+w*cos(i*TAU/12),y+tilt*cos(i*TAU/12),z+r*sin(i*TAU/12))
             for i in range(12)] for (x,y,w,z,r),tilt in zip(body,bank)],
           lambda i,j:GOLD if i<1 else BLUE if 1<=j<=4 else NIGHT if 0<=j<=5 else GOLD,52)
    head=[(-.454,-.088,.115,.131),(-.30,-.043,.211,.194),(-.146,.007,.28,.246),
          (.023,.023,.279,.243),(.146,.029,.219,.18),(.24,.015,.126,.097)]
    s.loft([[local(rx*cos(j*TAU/12),y+ry*sin(j*TAU/12),z) for j in range(12)] for z,y,rx,ry in head],
           lambda i,j:LIGHT if j in (2,3) else GOLD if j<7 or j>10 else NIGHT,49)
    # Split mandible and descending unguis, lofted through the hook itself.
    bill=[(.144,.043,.174,.084,0),(.253,.032,.132,.073,0),(.508,.010,.086,.057,0),
          (.743,-.022,.054,.048,.18),(.795,-.059,.047,.044,.75),(.816,-.126,.029,.026,1.55),(.773,-.212,0,0,2.2)]
    rings=[]
    for z,y,rx,ry,a in bill:
        rings.append([local(rx*cos(t*TAU/8),y+ry*sin(t*TAU/8)*cos(a),z+ry*sin(t*TAU/8)*sin(a)) for t in range(8)] if rx else [local(0,y,z)])
    s.loft(rings,lambda i,j:LIGHT if j in (1,2) else GOLD if j<5 or i>2 else NIGHT,40)
    mandible=[(.106,-.07,.157,.067),(.283,-.063,.102,.043),(.611,-.081,.056,.027),(.773,-.104,0,0)]
    s.loft([[local(rx*cos(t*TAU/7),y+ry*sin(t*TAU/7),z) for t in range(7)] if rx else [local(0,y,z)] for z,y,rx,ry in mandible],GOLD,46)
    for side in [-1,1]:
        def temple(z,y,h):
            radius=np.interp(z,[-.50,-.30,-.146,.023,.146,.24],[.08,.211,.28,.279,.219,.126])
            return local(side*(radius+h),y,z)
        s.feather(temple,[(-.47,.055),(-.26,.071),(-.103,.016),(.203,.004)],.105,(-.02,-.015),.045,[GOLD,NIGHT,NIGHT,NIGHT,GOLD,GOLD,NIGHT,GOLD],7)
        s.feather(temple,[(-.44,.16),(-.25,.124),(.04,.18),(.19,.053)],.047,(-.058,-.005),.05,GILT,6)
        e=local(side*.291,.039,-.004)
        s.bead(e,Y,side*B,.081,.043,LIGHT,10)
        s.bead(e+side*.027*A,Y,side*B,.062,.045,SEA,10)
        s.bead(e+side*.056*A+.012*B,Y,side*B,.038,.028,NIGHT,8)
        trim=[(0,.105,.734,20.37),(0,.215,.784,20.43),(-.07,.313,.845,20.45),
              (-.695,.194,.936+side*.045,20.49),(-.805,.179,1.155+side*.021,20.638)]
        s.tube([vec(cx+side*x,y,z) for cx,x,y,z in trim],[.025,.043,.051,.038,.015],X,LIGHT,6)
    # Chased into the double curvature of the enamel throat instead of a flat decal.
    centre=vec(-.046,.86,20.589)
    rays=[]
    for j in range(8):
        x=cos(j*pi/4)*(.151 if j%2==0 else .060)
        y=sin(j*pi/4)*(.142 if j%2==0 else .057)
        z=np.interp(y+.86,[.71,.81,.92,1.01],[20.386,20.57,20.636,20.67])-.98*x*x
        rays.append(vec(x-.046-.62*y,y+.86,z))
    s.loft([[centre-Z*.07],rays,[centre+Z*.068]],LIGHT,0)
    s.bead(centre+.057*Z,X,Y,.042,.024,SEA,8)


def generate():
    s=Carving()
    for fn in (vanes,instrument,bird):
        before=s.count();fn(s);print(fn.__name__,s.count()-before)
    print('Total',s.count())
    assert s.count()<5500
    s.write(OUT/'02.glb')


if __name__=='__main__':
    generate()
