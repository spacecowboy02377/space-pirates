"""Silk Knife | The swallow and the kris.  python -B generate.py

All dimensions are in metres in Web/05.glb's right-handed space. The sampled
iron roll is a construction datum only; no part of the ship is exported.
Use Blender background mode with render.py for the two-GLB Cycles proof.
"""
from pathlib import Path
import json
import math
import os
import struct
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
os.environ['OPENBLAS_NUM_THREADS'] = '1'
import numpy as np
from check import HULL, PIECE, read_glb, validate

# Broad faces catch warm diffuse light; only the honed bevels are pale gilt.
BRONZE, GOLD, GILT, SILK, TIDE = range(5)
FINISH = [
    ('BlackenedBronze', '38262b', .67, .42),
    ('AntiqueGold', 'ce8844', .76, .34),
    ('BurnishedGilt', 'ffdf99', .72, .28),
    ('RoseSilk', 'ff3785', .23, .27),
    ('CyanSilk', '27e2f5', .23, .25),
]


def guard():
    _, groups = read_glb(HULL)
    p = groups['Bow_iron'][0].astype(float)
    # The reverse curl is a decagonal billet with a duplicated seam vertex.
    seam = np.linalg.norm(p - [-.890, -1.010, 18.760], axis=1)
    start = np.flatnonzero(seam < 1e-4)[0]
    ribs = p[start:start+49*11].reshape(49,11,3)
    assert np.allclose(ribs[:,0],ribs[:,10]) and np.allclose(ribs[-1,5],[.021,3.276,23.63])
    return ribs


class Dies:
    def __init__(self):
        self.ribs = guard()
        # The billet twists below the knee; a constant facet angle there
        # leaves the ends of the forked tail floating above the iron. Use
        # the actual diagonal on each of the three forward faces per rib.
        courses = self.ribs[3:21,6:10]
        start = (4*np.arange(len(courses)-1)[:,None] + np.arange(3)).ravel()
        index = (start[:,None]+[0,5,1,0,4,5]).reshape(-1,3)
        a,b,c = courses.reshape(-1,3)[index].transpose(1,0,2)
        self.front = a,b-a,c-a
        self.solids = [[] for _ in FINISH]

    def face(self, u, v, h):
        a,ab,ac = self.front
        x,y = u[...,None]-a[:,0], v[...,None]-a[:,1]
        det = ab[:,0]*ac[:,1]-ab[:,1]*ac[:,0]
        s = (x*ac[:,1]-y*ac[:,0])/det
        t = (y*ab[:,0]-x*ab[:,1])/det
        inside = (s>=-1e-8) & (t>=-1e-8) & (s+t<=1+1e-8)
        assert inside.any(-1).all(), 'Die outside the three front facets'
        z = a[:,2]+s*ab[:,2]+t*ac[:,2]
        z0 = np.where(inside,z,-np.inf).max(-1)
        return np.stack([u,v,z0+h],axis=-1)

    def flank(self, side):
        # Unroll the outer surface between the spine and the existing rose
        # line. Each course follows the actual facet break of the GLB.
        def wrap(u,v,h):
            i,j = v.astype(int), u.astype(int)
            ds,dt = (v-i)[...,None],(u-j)[...,None]
            def at(k):
                a,b = self.ribs[k,j], self.ribs[k,j+1]
                p = a+(b-a)*dt
                center = self.ribs[k,5]*[0,1,1]
                q = p + (p-center) * (h/self.ribs[k,5,0])[...,None]
                return q * [side,1,1]
            return at(i)*(1-ds)+at(i+1)*ds
        return wrap

    def carve(self, die, order, profile, materials, scale=1.):
        """Sweep a closed, hard-beveled section; smooth only along the cut.

        The first two rails form the buried wall. Remaining rails form a
        chased rim and a recessed, crowned field. Close the back in bronze.
        """
        station, center, width, lift = np.array(order).T[:,:,None]
        assert (width > 0).all() and (np.diff(station[:,0]) > 0).all()
        across, depth = np.asarray(profile).T
        u = center + width * across
        v = np.broadcast_to(station,u.shape)
        scale = np.minimum(scale, .24 + width * 18)
        h = lift + depth * scale
        # Key the long edges below the skin, even under an arched crossover.
        h[:,[0,-1]] = np.minimum(h[:,[0,-1]], -.017)
        rings = die(u,v,h).astype('<f4').astype(float)
        count = len(profile)
        assert len(materials) == count
        strips = []
        for j, material in enumerate(materials):
            strip = rings[:,[j,(j+1)%count]].reshape(-1,3)
            a = 2*np.arange(len(rings)-1)
            ix = (a[:,None]+[0,1,3,0,3,2]).reshape(-1,3)
            strips.append((material,strip,ix))
        # Fan centres follow the die, not a planar average across the crease.
        mid = die(center,station,np.full_like(center,-.009))
        for i,rev in ((0,True),(-1,False)):
            p = np.concatenate([mid[i],rings[i]])
            a = np.arange(count)
            ix = np.column_stack([a*0,a+1,(a+1)%count+1])
            strips.append((BRONZE,p,ix[:,::-1] if rev else ix))
        # The same profile is used for both hands. Determine the solid's
        # handedness from the complete skin, including its end cheeks.
        a,b,c = (np.concatenate([p[ix] for _,p,ix in strips])-mid[0]).transpose(1,0,2)
        reverse = np.sum(np.cross(a,b)*c) < 0
        for material,p,ix in strips:
            self.solids[material].append((p, ix[:,::-1] if reverse else ix))

    def jewel(self, x, y, rx, ry, base, height, color, n=8):
        # Small star-cut lens in a bronze socket with a polished table.
        angle = np.arange(n)*2*math.pi/n
        levels = [(1.,-.032), (1.,.005), (.76,.028), (.60,.03), (.43,height)]
        bands = [BRONZE,GOLD,GILT,color]
        rings = [self.face(x+rx*k*np.cos(angle),y+ry*k*np.sin(angle),np.full(n,base+h)) for k,h in levels]
        k = np.arange(n); q=(k+1)%n
        for i,mat in enumerate(bands):
            p = np.stack([rings[i][k],rings[i][q],rings[i+1][q],rings[i+1][k]],axis=1)
            ix = (4*k[:,None]+[0,1,2,0,2,3]).reshape(-1,3)
            self.solids[mat].append((p.reshape(-1,3),ix))
        for ring,mat,flip in [(rings[0],BRONZE,True),(rings[-1],color,False)]:
            tri = np.column_stack([k*0,k+1,q+1])
            self.solids[mat].append((np.vstack([ring.mean(0),ring]),tri[:,::-1] if flip else tri))


def sweep(knots, steps=2, side=1):
    """Sections (course, transverse centre, half-width, stand-off)."""
    p = np.array(knots,dtype=float)
    p[:,1] *= side
    dv = np.diff(p[:,0])
    slopes = np.diff(p[:,1:],axis=0)/dv[:,None]
    tangent = (slopes[1:]+slopes[:-1])*.5
    tangent[slopes[1:]*slopes[:-1] <= 0] = 0
    tangent = np.vstack([slopes[0],tangent,slopes[-1]])
    result = []
    for i,(a,b) in enumerate(zip(p,p[1:])):
        for t in np.arange(steps)/steps:
            v = a[0]+dv[i]*t
            z = a[1:] + (b[1:]-a[1:])*t*t*(3-2*t)
            z += dv[i]*t*(1-t)*((1-t)*tangent[i]-t*tangent[i+1])
            result.append([v,*z])
    return np.vstack([result,p[-1]])


# Hard chisel shoulders and a raised ridge through a two-tone blade. The
# non-symmetric fuller distinguishes a keris from a stripe or lightning bolt.
STEEL = [(-1,-.027),(-1,.031),(-.81,.062),(-.36,.090),(-.21,.080),
         (.04,.119),(.76,.059),(1,.03),(1,-.027)]
EDGE = [BRONZE,GILT,GOLD,BRONZE,GILT,GOLD,GILT,BRONZE,BRONZE]
BORDER = [(-1,-.024),(-1,.006),(-.8,.036),(-.64,.03),(.13,.047),
          (.66,.03),(.82,.036),(1,.006),(1,-.024)]
PLUME = [(-1,-.019),(-1,.01),(-.72,.039),(-.10,.061),(.7,.04),(1,.012),(1,-.019)]
TINE = [(-1,-.02),(-1,.012),(-.13,.041),(1,.011),(1,-.02)]


def bezel(color):
    return [BRONZE,GOLD,GILT,color,color,GOLD,GILT,BRONZE,BRONZE]


def quill(color,shade=GOLD):
    return [BRONZE,shade,color,color,GILT,BRONZE,BRONZE]


def blade(d):
    # The fuller follows the serpentine blade all the way from the swept
    # shoulder to the point, with its lobes to either side of the stem.
    rows = sweep([(-.744,.012,.007,.002),(-.570,.130,.020,.011),
                  (-.442,.134,.025,.015),(-.215,.169,.044,.016),
                  (-.074,.150,.054,.016),(.293,-.097,.067,.016),
                  (.505,-.070,.071,.016),(.923,.197,.077,.016),
                  (1.180,.221,.079,.016),(1.421,.207,.074,.016),
                  (1.554,.004,.093,.016),(1.698,-.213,.082,.016),
                  (1.834,-.202,.085,.016),(1.954,-.095,.127,.016),
                  (2.029,.012,.136,.016)],3)
    d.carve(d.face,rows,STEEL,EDGE,np.clip((rows[:,0:1]+.784)*5.2,.2,1))
    for side in (-1,1):
        rows = sweep([(1.55,.333,.007,.037),(1.748,.341,.031,.039),
                      (1.907,.226,.064,.042),(1.998,.055,.047,.048)],2,side)
        d.carve(d.face,rows,TINE,[BRONZE,GOLD,GILT,BRONZE,BRONZE])


def swallow(d):
    for s in (-1,1):
        # Leave open iron around the muzzle (y=3): the abeam lances
        # cross both wings here. Terminate each quill with a real point.
        outer = sweep([(1.93,.095,.019,.019),(2.032,.291,.114,.023),
                       (2.20,.464,.116,.032),(2.36,.568,.081,.029),
                       (2.49,.624,.035,.016),(2.585,.634,.005,.003)],3,s)
        d.carve(d.face,outer,BORDER,bezel(SILK),1.32)
        secondary=sweep([(1.97,.128,.023,.047),(2.12,.308,.089,.059),
                         (2.29,.442,.073,.063),(2.43,.490,.040,.044),
                         (2.521,.483,.006,.008)],2,s)
        d.carve(d.face,secondary,PLUME,quill(TIDE))
        pinion=sweep([(1.99,.118,.017,.056),(2.18,.225,.057,.083),
                      (2.33,.304,.037,.068),(2.395,.363,.004,.004)],2,s)
        d.carve(d.face,pinion,TINE,[BRONZE,GILT,GOLD,BRONZE,BRONZE])
        # Two fluted streamers sweep into the crook above the opening.
        plume=sweep([(3.551,.628,.006,.003),(3.782,.566,.049,.026),
                     (4.073,.44,.062,.023),(4.304,.374,.041,.016),
                     (4.546,.406,.006,.002)],2,s)
        d.carve(d.face,plume,BORDER,bezel(SILK))
        barb=sweep([(3.627,.514,.005,.002),(3.878,.433,.039,.023),
                    (4.106,.355,.031,.028),(4.289,.326,.005,.005)],2,s)
        d.carve(d.face,barb,PLUME,quill(TIDE))
        # Forked tail: a pair of silk slips crossing behind the dagger.
        tail = sweep([(-.55,.598,.005,.003),(-.11,.498,.029,.012),
                      (.37,.381,.064,.015),(.81,.419,.070,.015),
                      (1.23,.434,.072,.019),(1.56,.467,.073,.026),
                      (1.79,.381,.076,.025),(1.988,.125,.039,.036)],2,s)
        d.carve(d.face,tail,BORDER,bezel(TIDE))
        flick = sweep([(.38,.593,.004,.002),(.72,.544,.042,.008),
                       (1.06,.416,.048,.065),(1.37,.354,.034,.061),
                       (1.61,.376,.017,.019),(1.77,.387,.005,.024)],2,s)
        d.carve(d.face,flick,TINE,[BRONZE,SILK,SILK,BRONZE,BRONZE])

    # Curved neck, asymmetric crown and a separate, sharply pointed bill.
    body=sweep([(1.897,0,.023,.121),(2.043,0,.114,.098),
                (2.246,0,.173,.092),(2.375,0,.115,.071),
                (2.464,-.031,.116,.064),(2.543,-.073,.08,.049),
                (2.585,-.089,.012,.015)],3)
    d.carve(d.face,body,PLUME,[BRONZE,GILT,GOLD,GILT,GOLD,BRONZE,BRONZE],1.53)
    bill=sweep([(2.445,-.115,.017,.132),(2.473,-.157,.053,.129),
                (2.516,-.196,.018,.116),(2.55,-.221,.003,.094)],2)
    d.carve(d.face,bill,TINE,[BRONZE,GOLD,GILT,BRONZE,BRONZE],.69)
    d.jewel(-.087,2.495,.037,.035,.153,.045,BRONZE)
    d.jewel(.0,2.226,.111,.163,.176,.077,SILK)


def flight(d):
    for side in (-1,1):
        # These bands run on the OUTER flanks of the iron crook. At each
        # pass the silk lifts over the other strand, leaving dark cut edges.
        # Start above the rear half of the traversing lance packet as well.
        die = d.flank(side)
        rose = sweep([(15.52,4.23,.010,.005),(16.3,4.15,.099,.012),
                      (19.,4.01,.174,.012),(21.8,3.80,.198,.018),
                      (24.,3.95,.181,.014),(27.,4.17,.156,.048),
                      (29.,4.20,.143,.048),(32.,3.94,.082,.014),
                      (34.4,3.79,.043,.005),(36.1,3.78,.009,.001)],2)
        d.carve(die,rose,PLUME,quill(SILK),.76)
        blue = sweep([(17.12,4.427,.007,.004),(19.,4.341,.105,.009),
                      (22.,4.175,.154,.051),(24.,3.85,.217,.061),
                      (26.,3.677,.201,.013),(29.,3.72,.198,.009),
                      (32.,4.0,.155,.047),(34.,4.21,.158,.05),
                      (37.,4.32,.121,.013),(39.,4.25,.084,.007),
                      (42.,3.98,.009,.001)],3)
        d.carve(die,blue,BORDER,bezel(TIDE),.80)


def packed(strips):
    # Smooth within a bevel, but split the crest. A folded terminal corner
    # uses a flat split rather than an interpolant that points into the metal.
    table,verts,faces = {},[],[]
    for p,ix in strips:
        p = np.asarray(p,'<f4').astype(float)
        a,b,c = p[ix].transpose(1,0,2)
        fn = np.cross(b-a,c-a)
        fn /= np.linalg.norm(fn,axis=1)[:,None]
        normal = np.zeros_like(p)
        for col in ix.T:
            np.add.at(normal,col,fn)
        normal /= np.linalg.norm(normal,axis=1)[:,None]
        for tri,n in zip(ix,fn):
            face = []
            for i in tri:
                vector = normal[i] if normal[i]@n > .1 else n
                vertex = (*p[i],*vector)
                if vertex not in table:
                    table[vertex]=len(verts)
                    verts.append(vertex)
                face.append(table[vertex])
            faces.append(face)
    a = np.array(verts,'<f4')
    return a[:,:3],a[:,3:],np.array(faces,'<u2').ravel()


def export(d):
    root = {'name':'SilkKnife_Heraldry','children':[]}
    asset = {'asset':{'version':'2.0','generator':'Silk Knife | gilt and silk'},
             'scene':0,'scenes':[{'nodes':[0]}],'nodes':[root], 'materials':[],
             'meshes':[], 'accessors':[], 'bufferViews':[]}
    buf = bytearray()
    def accessor(a, coord=False):
        buf.extend(b'\0'*(-len(buf)%4))
        vert = a.ndim == 2
        acc = {'bufferView':len(asset['bufferViews']),'count':len(a),
               'type':'VEC3' if vert else 'SCALAR','componentType':5126 if vert else 5123}
        if coord:
            acc.update(min=a.min(0).tolist(),max=a.max(0).tolist())
        asset['bufferViews'].append({'buffer':0,'byteOffset':len(buf),'byteLength':a.nbytes,
                                     'target':34962 if vert else 34963})
        buf.extend(a.tobytes())
        asset['accessors'].append(acc)
        return len(asset['accessors'])-1
    for i,((name,rgb,metal,rough),strips) in enumerate(zip(FINISH,d.solids)):
        linear=[((x/255+.055)/1.055)**2.4 for x in bytes.fromhex(rgb)]
        pbr={'baseColorFactor':linear+[1.],'metallicFactor':metal,'roughnessFactor':rough}
        asset['materials'].append({'name':name,'alphaMode':'OPAQUE','pbrMetallicRoughness':pbr})
        p,n,idx = packed(strips)
        prim={'attributes':{'POSITION':accessor(p,True),'NORMAL':accessor(n)},
              'indices':accessor(idx),'material':i,'mode':4}
        label = 'Bow_SilkKnife_'+name
        asset['meshes'].append({'name':label,'primitives':[prim]})
        root['children'].append(len(asset['nodes']))
        asset['nodes'].append({'name':label,'mesh':i})
    buf.extend(b'\0'*(-len(buf)%4))
    asset['buffers']=[{'byteLength':len(buf)}]
    js = json.dumps(asset,separators=(',',':')).encode('utf8')
    js += b' '*(-len(js)%4)
    header = struct.pack('<4sIII4s',b'glTF',2,len(js)+len(buf)+28,len(js),b'JSON')
    PIECE.write_bytes(header+js+struct.pack('<I4s',len(buf),b'BIN\0')+buf)


if __name__ == '__main__':
    dies = Dies()
    blade(dies)
    swallow(dies)
    flight(dies)
    export(dies)
    validate()
