"""Shearwater / Firewake.  python -B generate.py [--proof]

The kit is already in Web/10.glb coordinates, metres, +Y up and +Z forward.
There are no source ship triangles in the export. Requires NumPy. Run review.py
for editor-free CPU proof and coverage, or use --proof for Blender 5.2 Cycles.
Replay the captain and scanner with python -B Tests/FirewakeFit/check.py at root.
"""
import os
os.environ['OPENBLAS_NUM_THREADS'] = '1'
from collections import defaultdict
from math import cos, sin, tau
import json
from pathlib import Path
import struct
import sys
import numpy as np
import fit

U, B, G, R, A = range(5)
FINISHES = [
    ('Umber', '471e18', .53, .42),
    ('Bronze', 'bd6235', .73, .34),
    ('ChasedGold', 'ffd68c', .73, .29),
    ('Carmine', 'db1032', .27, .31),
    ('Amber', 'ff8118', .30, .27),
]


def material(label, color, metallic, rough):
    s = np.array(list(bytes.fromhex(color)))/255.
    lin = np.where(s<=.04045,s/12.92,((s+.055)/1.055)**2.4)
    return dict(name='Firewake_'+label,alphaMode='OPAQUE',doubleSided=False,
                pbrMetallicRoughness=dict(baseColorFactor=[*lin.tolist(),1.0],
                                          metallicFactor=metallic,roughnessFactor=rough))


class Foundry:
    """Closed die-formed parts. Section order and handedness can be reversed."""
    def __init__(self):
        self.batches = defaultdict(list)

    def cast(self, group, rings, bands, cap, radial=False):
        p = np.array(rings, dtype='<f4').astype(float)
        rows,n,_ = p.shape
        assert len(bands)==(rows-1 if radial else n)
        faces = []
        for step,(a,b) in enumerate(zip(p,p[1:])):
            for i in range(n):
                mat = bands[step if radial else i]
                j = (i+1)%n
                faces.extend(((mat,a[i],b[i],b[j]),(mat,a[i],b[j],a[j])))
        for ring,alloy in ((p[0],U if radial else cap),(p[-1,::-1],cap)):
            for i in range(1,n-1):
                faces.append((alloy,ring[0],ring[i],ring[i+1]))
        t = np.array([f[1:] for f in faces])
        a,b,c = (t-t[0,0]).transpose(1,0,2)
        if (np.cross(a,b)*c).sum() < 0:
            t = t[:,[0,2,1]]
        for (m,*_),tri in zip(faces,t):
            self.batches[group,m].append(tri)

    def stamp(self, plane, rows, z, arch, back, colors, edge=U, split=.51):
        """Stations: (run, lower edge, upper edge[, extra rise[, return depth]]). Each row
        is a keel-ridged section with a chased lip and a recessed underside."""
        group, at = plane
        fs = {2:(0,split,1),3:(0,split,.89,1),4:(0,.105,split,.89,1)}[len(colors)]
        rings = []
        for x,lo,hi,*relief in rows:
            assert hi>lo
            rise = z + (relief[0] if relief else 0)
            depth = relief[1] if len(relief)>1 else back
            scale = min(1.,(hi-lo)/max(.06,arch*1.85))
            cross = []
            for f in fs:
                k = 0 if f in (0,1) else 1 if f==split else .51
                cross.append(at(x,lo+(hi-lo)*f,rise+arch*k*scale))
            # A triangular return flange bites into the supporting metal,
            # avoiding a hidden flat strip on the reverse of each feather.
            cross.append(at(x,.5*(hi+lo),rise-depth))
            rings.append(cross)
        self.cast(group,rings,[*colors,edge,edge],edge)

    def coin(self,plane,x,y,rx,ry,profile,colors,cap,n=10,offset=0):
        group,at = plane
        rings = [[at(x+rx*r*cos(tau*i/n+offset),y+ry*r*sin(tau*i/n+offset),h)
                  for i in range(n)] for h,r in profile]
        self.cast(group,rings,colors,cap,radial=True)


def cheek(yard,side):
    # The original die uses distance aft, height and relief. Mount the bill and
    # vane ends at the bow rail, not in the broadside or lookout shot lanes.
    def surface(x,y,h):
        aft = .62+4.5*(x+1.49)/6.54
        band = 1.922+.382*aft-.017*aft*aft
        flare = .30*np.clip((aft-2)*.49,0,1)-.062
        flare -= .34*np.clip((3-y)*.68,0,1)*np.clip((2.9-x)*.82,0,1)
        flare += .14*np.clip(1.45-x,0,2.45)*np.clip((y-1)*.60,0,1)
        # Fold the breast into the brass; sweep the vanes down over the planks.
        shoulder = .36*np.clip((3-y)*.76,0,1)*np.clip((3-x)*.95,0,1)
        shear = 3.86+.48*(y-3)-.088*x-.18*np.clip(x-1.8,0,3.4)
        tip = .16*np.clip((x-3)*.52,0,1)
        return side*(band+.40*h+flare),shear,20-aft+shoulder+tip
    plane = ('Bow',surface)
    def blade(*args,**kwargs): yard.stamp(plane,*args,**kwargs)
    def die(*args,**kwargs): yard.coin(plane,*args,**kwargs)

    # Full-depth roots bite into the brass. Beyond the last seat the ground
    # rolls outboard with the vanes and the returns taper to a folded lip.
    # A deep triangular rib here would project inboard into the blade sweep.
    blade([(-.62,3.26,3.56),(-.4,2.64,3.91),(-.1,1.88,4.12),(.34,1.43,4.07),
           (.91,1.06,3.80),(1.46,.70,3.46),(1.8,1.30,3.29),(2.38,1.84,3.09),
           (3.35,2.08,2.84,.06,.12),(4.14,2.34,2.41,.20,.025)],.042,.083,.285,(B,U,U,B))
    blade([(-.19,2.26,2.64),(.08,1.78,2.52),(.47,1.30,2.22),(.98,.96,1.93),
           (1.47,.63,1.57),(1.72,.97,1.24),(1.95,1.31,1.34)],.106,.15,.233,(G,B,U,B))
    blade([(.25,1.81,2.11),(.6,1.34,2.22),(1.07,1.11,1.97),(1.46,.87,1.57),
           (1.51,.82,.85)],.231,.084,.184,(B,R,A,G))
    for i,(x,y) in enumerate(((.25,1.74),(.57,1.41),(.89,1.17),(1.21,.95))):
        die(x,y,.052,.052,[(.146,1),(.289,.83)],(B,),G,6,.26)

    # The three flight feathers flare at the shoulder and ease back at the
    # tips. Keep the long fork and enamel pattern in profile. The middle
    # feather clears the rotating scanner even on its inboard return.
    blade([(.28,2.21,2.39),(.68,1.72,2.57),(1.22,1.52,2.48),(1.87,1.58,2.22),
           (2.45,1.81,2.23),(3.12,1.90,2.15),(3.88,1.81,1.84,0,.016)],.139,.158,.252,(G,R,A,B))
    blade([(.52,2.19,2.55),(.96,1.93,2.91),(1.53,1.96,2.81),(2.25,2.13,2.58),
           (2.75,2.18,2.62),(3.38,2.13,2.69,.04,.20),(4.15,2.18,2.53,.099,.04),
           (4.91,2.47,2.49,0,.024)],
          .179,.145,.31,(G,R,R,B),split=.55)
    blade([(.75,2.54,2.84),(1.32,2.26,3.29),(1.96,2.46,3.23),(2.58,2.59,3.01),
           (3.26,2.64,3.13),(4.0,2.75,3.13,.11,.054),(4.54,2.94,3.17,0,.022),
           (5.05,3.44,3.47,0,.027)],
          .206,.136,.35,(G,R,A,G),split=.65)
    blade([(.67,2.44,2.72),(1.1,2.22,3.02),(1.51,2.40,2.96),(1.98,2.64,2.88),
           (2.58,2.82,2.845)],.296,.114,.183,(B,R,G))
    blade([(1.69,2.07,2.10),(2.24,2.19,2.37),(2.9,2.28,2.48),(3.49,2.30,2.39,.055),
           (3.99,2.29,2.30,.095)],.308,.045,.117,(B,A))

    # Bifurcating flame crest and ear streamers. The negative space above
    # the ram's top rail is left open, not filled with an opaque plaque.
    blade([(-.26,3.68,3.85),(.02,3.47,4.12),(.45,3.51,4.19),(.89,3.71,4.09),
           (1.44,3.80,4.01),(1.98,3.72,4.08),(2.45,3.88,4.17),(2.9,4.31,4.33)],
          .124,.143,.19,(B,R,A,G))
    blade([(.18,3.58,3.81),(.55,3.33,4.05),(1.16,3.35,3.86),(1.67,3.43,3.67),
           (2.19,3.37,3.73),(2.65,3.36,3.64),(3.12,3.67,3.695)],.178,.147,.242,(G,R,R,B))
    blade([(.49,3.27,3.53),(1.00,3.05,3.66),(1.53,3.14,3.50),(2.09,3.23,3.39),
           (2.56,3.34,3.36)],.213,.098,.237,(B,A,G))

    # Domed cheek and downward, folded breast.
    blade([(-.62,3.13,3.53),(-.47,2.91,3.79),(-.19,2.84,4.00),(.10,2.61,4.10),
           (.40,2.14,4.00),(.7,1.79,3.77),(1.06,1.54,3.36),(1.37,1.36,2.73),
           (1.63,1.38,2.06),(1.88,1.55,1.57)],.231,.249,.209,(B,R,R,G),split=.62)
    blade([(-.41,2.95,3.18),(-.23,2.47,3.22),(.09,2.12,2.97),(.54,1.75,2.43),
           (1.11,1.53,1.88),(1.59,1.24,1.27)],.314,.117,.221,(G,A,R,B))
    blade([(-.19,2.77,2.92),(.15,2.35,3.03),(.55,2.21,2.67),(.97,2.05,2.33),
           (1.49,1.91,1.94)],.414,.082,.155,(B,R,G))
    blade([(.03,3.13,3.33),(.4,2.81,3.55),(.82,2.70,3.37),(1.18,2.79,3.19),
           (1.59,3.03,3.08)],.424,.078,.20,(G,R,A,B))

    # Opening between the two bill halves, a hook and a raised nasal ridge.
    blade([(-1.32,3.10,3.13),(-1.10,3.04,3.27),(-.88,2.98,3.33),(-.55,2.96,3.45),
           (-.26,3.16,3.24)],.347,.132,.226,(B,G,U),split=.31)
    blade([(-1.49,2.86,2.91),(-1.44,2.89,3.18),(-1.29,3.146,3.406),(-1.07,3.21,3.53),
           (-.73,3.23,3.64),(-.52,3.19,3.59),(-.32,3.26,3.43)],.379,.164,.29,(U,B,G,G),split=.44)
    blade([(-.95,3.42,3.44),(-.77,3.38,3.486),(-.64,3.425,3.46)],.53,.027,.081,(U,B))
    # Long dark eye socket and fire-opal iris under a polished brow.
    blade([(-.55,3.44,3.53),(-.37,3.31,3.69),(-.11,3.24,3.83),(.20,3.27,3.79),
           (.56,3.47,3.73),(.91,3.76,3.78)],.457,.103,.229,(B,U,U,B))
    # Set the iris after shaping the rail. Counter-shear the coin and pupil so
    # the broadside sees a round stone instead of the slant of the feathers.
    def iris(x,y,h):
        dx=.76*(x+.126)
        return surface(dx-.126,3.522+1.15*(y-3.522)+dx*.088/.48,h)
    def eye(*args): yard.coin(('Bow',iris),*args)
    eye(-.126,3.522,.207,.196,[(.49,1),(.568,1),(.604,.78),(.631,.59)],(B,G,A),A,12)
    eye(-.147,3.539,.094,.111,[(.606,1),(.652,.79)],(U,),U,9)
    eye(-.19,3.584,.033,.033,[(.643,1),(.669,.83)],(G,),G,6)
    blade([(-.57,3.544,3.59),(-.35,3.602,3.78),(-.05,3.71,3.897),(.38,3.75,3.97),
           (.79,3.824,3.963),(1.23,4.111,4.137)],.54,.083,.233,(B,G,A),split=.48)
    blade([(-.33,3.223,3.26),(-.05,3.11,3.237),(.27,3.055,3.27),(.68,3.14,3.32),
           (1.01,3.369,3.39)],.481,.055,.143,(G,A))


def blade_claws(yard):
    # The asymmetric cutters do not share an axis. Each clutch takes the local
    # radius of its actual blade, with a notch for the bright root bearing.
    # Clock the centre pair toward the upper facets, and roll the low
    # clutch below its spar. No change to the sharpened die or hub radius.
    mounts = [((0,3.786,21.729),(0,.136,1),.917,(-1,1),54),
              ((-.627,4.752,21.167),(-.35,.579,1),.823,(-1,),0),
              ((.627,2.66,21.167),(.35,-.083,1),.823,(1,),-67)]
    for center,axis,r,sides,clock in mounts:
        w = np.array(axis)/np.linalg.norm(axis)
        u = np.cross([0,1,0],w); u /= np.linalg.norm(u)
        v = np.cross(w,u)
        for sign in sides:
            angle = np.deg2rad(clock*sign)
            radial = sign*(u*cos(angle)+v*sin(angle))
            across = v*cos(angle)-u*sin(angle)
            def contact(s,t,h):
                flare = np.interp(s,[-.03,.24,.49,.74,1.7,2.3],[1.13,1.17,.855,.713,.638,.715])
                return center+w*s+across*(t*r)+radial*(r*(flare-.13*abs(t))+h)
            plane = ('Bow', contact)
            yard.stamp(plane,[(.028,-.276,.276),(.236,-.327,.327),(.51,-.217,.217),
                              (.86,-.148,.148),(1.21,-.262,.262),(2.04,-.009,.009)],
                       .064,.102,.19,(B,G,B),split=.46)
            # Red hot-cut fuller follows the die's sharp shoulder, not the hull axis.
            yard.stamp(plane,[(.089,-.012,.012),(.24,-.142,.142),(.49,-.096,.096),
                              (.81,-.054,.054),(1.21,-.124,.124),(1.83,-.007,.007)],
                       .159,.046,.108,(R,A))
            for s in (-1,1):
                def tine(x,y,h): return contact(x,s*y,h)
                yard.stamp(('Bow',tine),[(.078,.146,.273),(.262,.13,.444),(.531,.251,.54),
                                         (.851,.375,.615),(1.41,.467,.483)],.043,.098,.17,(B,G))


def transom(yard):
    # The aft seal clasps the scrollwork *above* the upper gallery, well away
    # from the three exhaust apertures and their steering lens.
    def mount(x,y,h):
        return -x, 9.034+y, -20.625-.184*max(0,1-abs(x)/.91)-h
    center = ('Stern',mount)
    for side in (-1,1):
        plane = ('Stern',lambda x,y,h: mount(side*x,y,h))
        def blade(*args,**kwargs): yard.stamp(plane,*args,**kwargs)
        blade([(.30,.135,.84),(.43,.05,1.07),(.79,.14,1.16),(1.13,.24,1.10),
               (1.59,.33,.94),(2.19,.40,1.05),(2.49,.53,1.21)],.044,.072,.155,(B,U,U,G))
        blade([(.33,.36,.55),(.64,.21,.87),(1.11,.27,.74),(1.53,.29,.59),
               (2.10,.273,.49),(2.58,.16,.19)],.11,.114,.194,(G,R,A,B))
        blade([(.27,.46,.69),(.59,.43,1.02),(.91,.49,.94),(1.40,.53,.786),
               (1.87,.45,.772),(2.24,.515,.821),(2.68,.8,.817)],.16,.109,.21,(G,R,R,B))
        blade([(.37,.59,.76),(.71,.74,1.26),(1.09,.75,1.29),(1.52,.73,1.13),
               (1.99,.82,1.10),(2.32,.94,1.246),(2.73,1.43,1.45)],.137,.127,.204,(B,R,A,G))
        blade([(.39,.57,.74),(.73,.57,1.05),(1.04,.694,1.11),(1.37,.814,.91),
               (1.70,.867,.879)],.249,.093,.16,(B,A,G))
        blade([(.58,.35,.39),(.96,.412,.653),(1.36,.487,.624),(1.77,.49,.515)],
              .241,.054,.115,(B,G))
        for x,y in ((1.76,.68),(2.02,.68),(2.28,.732)):
            yard.coin(plane,x,y,.049,.049,[(.2,1),(.303,.81)],(B,),G,6)
    # Recessed umber sun die, centred on the original lantern. The flat
    # underside sits beyond the glass rather than cutting through it.
    shield=('Stern',lambda x,y,z: (-x,9.034+y,-20.88-z))
    yard.coin(shield,0,.862,.533,.568,[(0,1),(.115,1),(.142,.907),(.113,.83)],(U,B,G),U,16)
    # Forged, three-tined bronze mark and inward-turning quillons.
    def vertical(y,x,h): return mount(x,y,h)
    yard.stamp(('Stern',vertical),[(.05,-.018,.018),(.31,-.15,.15),(.47,-.10,.10),
                                  (1.20,-.09,.09),(1.24,-.211,.211),(1.82,-.008,.008)],
               .315,.12,.17,(G,B,G,B))
    for side in (-1,1):
        plane = ('Stern',lambda y,x,h: mount(side*x,y,h))
        yard.stamp(plane,[(.29,.03,.08),(.43,.041,.401),(.566,.2,.549),(.785,.404,.616),
                          (.976,.449,.615),(1.035,.344,.713),(1.505,.518,.533)],
                   .333,.133,.168,(G,B,B,G))
    yard.coin(center,0,.474,.297,.26,[(.28,1),(.48,.94),(.53,.76),(.57,.60)],(U,G,B),R,10)
    yard.coin(center,0,.474,.138,.164,[(.551,1),(.652,.587)],(R,),A,8)


def mesh_data(tris):
    # Reuse positions within smooth runs while retaining the hard arrises.
    tris = np.asarray(tris,dtype='<f4').astype(float)
    p,f = np.unique(tris.reshape(-1,3),axis=0,return_inverse=True)
    f = f.reshape(-1,3)
    a,b,c = tris.transpose(1,0,2)
    normal = np.cross(b-a,c-a)
    normal /= np.linalg.norm(normal,axis=1)[:,None]
    groups = defaultdict(list)
    points, normals, indices = [], [], []
    for face,n in zip(f,normal):
        for vertex in face:
            for j in groups[vertex]:
                if n@normals[j] > .925*np.linalg.norm(normals[j]):
                    normals[j] += n
                    break
            else:
                j = len(points)
                points.append(p[vertex]); normals.append(n.copy()); groups[vertex].append(j)
            indices.append(j)
    n = np.array(normals); n /= np.linalg.norm(n,axis=1)[:,None]
    assert len(n)<65536
    return np.array(points,'<f4'),n.astype('<f4'),np.array(indices,'<u2')


def export(yard):
    d = dict(asset=dict(version='2.0',generator='Shearwater / Firewake'),scene=0,
             scenes=[dict(nodes=[0])],nodes=[dict(name='Shearwater_Firewake',children=[])],
             meshes=[],materials=[material(*m) for m in FINISHES],accessors=[],bufferViews=[])
    payload = bytearray()
    def accessor(a, position=False):
        index = a.ndim==1
        i = len(d['bufferViews'])
        payload.extend(b'\0'*(-len(payload)%4))
        d['bufferViews'].append(dict(buffer=0,byteOffset=len(payload),byteLength=a.nbytes,
                                     target=34963 if index else 34962))
        payload.extend(a.tobytes())
        spec = dict(componentType=5123 if index else 5126,bufferView=i,count=len(a),
                    type='SCALAR' if index else 'VEC3')
        if position:
            spec.update(min=a.min(0).tolist(),max=a.max(0).tolist())
        d['accessors'].append(spec)
        return i
    for (group,m),t in sorted(yard.batches.items()):
        name = group+'_Firewake_'+FINISHES[m][0]
        p,n,f = mesh_data(t)
        pr = dict(attributes=dict(POSITION=accessor(p,True),NORMAL=accessor(n)),indices=accessor(f),
                  material=m,mode=4)
        d['nodes'][0]['children'].append(len(d['nodes']))
        d['nodes'].append(dict(name=name,mesh=len(d['meshes'])))
        d['meshes'].append(dict(name=name,primitives=[pr]))
    payload.extend(b'\0'*(-len(payload)%4))
    d['buffers'] = [dict(byteLength=len(payload))]
    js = json.dumps(d,separators=(',',':'),allow_nan=False).encode()
    js += b' '*(-len(js)%4)
    header = struct.pack('<4sIII4s',b'glTF',2,28+len(js)+len(payload),len(js),b'JSON')
    return header+js+struct.pack('<I4s',len(payload),b'BIN\0')+payload


if __name__ == '__main__':
    _, base = fit.load(fit.BASE)
    assert {'Bow_blade','Bow_brass','Stern_lamp','Stern_brass'} <= base.keys()
    y = Foundry()
    for s in (-1,1): cheek(y,s)
    blade_claws(y)
    transom(y)
    fit.KIT.write_bytes(export(y))
    triangles = fit.geometry(*fit.load(fit.KIT))
    fit.clearances(triangles)
    fit.contacts(triangles,base)
    if '--proof' in sys.argv:
        from proof import render
        render()
