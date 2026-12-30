"""Run from this directory with python -B verify.py [test names]. No Unity process."""
from pathlib import Path
import json
import struct
import unittest
import numpy as np

HERE = Path(__file__).resolve().parent
RES = HERE.parents[1]/'Unity/Assets/Resources/Harbor'
MODELS = ('Captain','Officer','Crew','Port','Market')
KEYS = ('metal','gold','wood','cloth','glass')


def glb(name):
    data = (HERE/'Web'/f'{name}.glb').read_bytes()
    magic, version, length, n, tag = struct.unpack_from('<4sIII4s',data)
    assert (magic,version,length,tag) == (b'glTF',2,len(data),b'JSON')
    doc = json.loads(data[20:20+n]); size, bin_tag = struct.unpack_from('<I4s',data,20+n)
    store = memoryview(data)[28+n:]
    assert bin_tag == b'BIN\0' and len(store) == size == doc['buffers'][0]['byteLength']
    def access(i):
        a = doc['accessors'][i]; view = doc['bufferViews'][a['bufferView']]
        start = view['byteOffset'] + a.get('byteOffset',0)
        count = {'SCALAR':1,'VEC2':2,'VEC3':3}[a['type']]
        dtype = {5126:'<f4',5123:'<u2',5125:'<u4'}[a['componentType']]
        stride = view.get('byteStride',count*np.dtype(dtype).itemsize)
        assert view['byteOffset']%4==0 and view['byteOffset']+view['byteLength'] <= size
        assert start+(a['count']-1)*stride+count*np.dtype(dtype).itemsize <= view['byteOffset']+view['byteLength']
        return np.ndarray((a['count'],count),dtype,store,start,(stride,np.dtype(dtype).itemsize))
    assert len(doc['meshes'])==len(doc['nodes'])==1 and doc['nodes'][0]['mesh']==0
    for prim in doc['meshes'][0]['primitives']:
        attrs = prim['attributes']; mat = doc['materials'][prim['material']]
        verts = np.column_stack([access(attrs[key]) for key in ('POSITION','NORMAL','TEXCOORD_0')])
        pos = doc['accessors'][attrs['POSITION']]
        assert np.allclose(np.min(verts[:,:3],0),pos['min']) and np.allclose(np.max(verts[:,:3],0),pos['max'])
        yield mat, verts, access(prim['indices']).reshape(-1,3)


def bytesfile(path):
    with path.open('rb') as f:
        magic, count = struct.unpack('<4sI',f.read(8)); assert magic == b'HBR1' and 0<count<=20
        for _ in range(count):
            key, r,g,b, metal, shine, er,eg,eb, n,t = struct.unpack('<I8fII',f.read(44))
            assert 0 < n < 65536 and t%3==0 and t>0
            v = np.frombuffer(f.read(32*n),'<f4').reshape(n,8)
            faces = np.frombuffer(f.read(2*t),'<u2').reshape(-1,3)
            yield (KEYS[key],(r,g,b),metal,shine,(er,eg,eb)), v, faces
        assert not f.read()


def linear(col):
    c = np.asarray(col)
    return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)


class Check(unittest.TestCase):
    def compare(self,name,folder):
        a = list(glb(name)); b = list(bytesfile(folder/f'{name}.bytes'))
        self.assertEqual(len(a),len(b)); self.assertLessEqual(len(a),18)
        self.assertEqual(len(set(m['name'] for m,_,_ in a)),len(a))
        for (mat,v,f),((key,rgb,metal,shine,glow),u,g) in zip(a,b):
            p = mat['pbrMetallicRoughness']; self.assertEqual(mat['extras']['finish'],key)
            self.assertEqual(mat.get('doubleSided',False),key=='cloth')
            np.testing.assert_allclose(linear(rgb),p['baseColorFactor'][:3],atol=2e-6)
            np.testing.assert_allclose(linear(glow),mat['emissiveFactor'],atol=2e-6)
            self.assertAlmostEqual(metal,p['metallicFactor']); self.assertAlmostEqual(1-shine,p['roughnessFactor'])
            self.assertTrue(np.isfinite(v).all()); self.assertLess(int(f.max()),len(v))
            np.testing.assert_array_equal(v,u); np.testing.assert_array_equal(f,g)
            np.testing.assert_allclose(np.linalg.norm(v[:,3:6],axis=1),1,atol=2e-5)
            uv=v[f,6:8]
            self.assertGreater(float(np.min(np.abs(np.linalg.det(uv[:,1:]-uv[:,:1])))),1.e-9,'UV tangent singularity')
            corners = v[f,:3]; normals = np.cross(corners[:,1]-corners[:,0],corners[:,2]-corners[:,0])
            dot = np.sum(normals*v[f,3:6].mean(1),1)
            self.assertTrue((dot>1.e-11).all(),f'{name} {mat["name"]} winding or degenerate triangle {dot.min()}')
        all_faces=np.vstack([v[f,:3] for _,v,f in a]).round(5)
        identity=np.unique(all_faces.reshape(-1,3),axis=0,return_inverse=True)[1].reshape(-1,3)
        self.assertEqual(len(identity),len(np.unique(np.sort(identity),axis=0)),'coincident faces')
        return np.vstack([v[:,:3] for _,v,_ in a])

    def test_closed_sections(self):
        import forge
        unit=forge.Mesh()
        unit.arc('iron',(0,0,0),1,2,1,n=5,b=np.pi/2)
        unit.loft('steel',[(-1,1,1),(0,2,2),(1,1,1)])
        unit.ball('gold',(0,0,0),(1,1,1))
        unit.solid('ivory',[(0,0),(1,0),(1,1),(.5,.5),(0,1)],.5,1)
        for key,v,ix in unit.batches():
            p=v[ix,:3].reshape(-1,3,3)
            vv,fc=np.unique(np.round(p.reshape(-1,3),5),axis=0,return_inverse=True)
            fc=fc.reshape(-1,3); edges=np.vstack([fc[:,[0,1]],fc[:,[1,2]],fc[:,[2,0]]])
            from collections import Counter
            self.assertEqual(Counter(map(tuple,edges)),Counter(map(tuple,edges[:,::-1])),key)
            self.assertGreater(np.sum(p[:,0]*np.cross(p[:,1],p[:,2])),0,key)

    def test_raiders(self):
        signatures=[]
        for name in MODELS[:3]:
            with self.subTest(model=name):
                self.assertTrue((RES/f'{name}.bytes').is_file(),f'{name} not built')
                p=self.compare(name,RES)
                self.assertAlmostEqual(float(p[:,1].min()),0,places=4)
                self.assertTrue(1.76 < p[:,1].max() < 1.97,p.max(0))
                self.assertLess(len(p),22000)
                lights=np.vstack([v[:,:3] for m,v,_ in glb(name) if max(m['emissiveFactor'])>0])
                self.assertTrue(((lights[:,1]>1.53)&(lights[:,2]>.1)).any(),'No forward helmet luminous lenses')
                self.assertTrue(((lights[:,0]>.61)&(lights[:,2]>.18)).any(),'No swept cutlass')
                if name!='Crew': self.assertTrue(((lights[:,0]<-.24)&(lights[:,2]>.31)).any(),'No sidearm')
                signatures.append((len(p),tuple(np.round(p.max(0),2))))
        self.assertEqual(len(set(signatures)),3)

    def test_coat_fasteners(self):
        # A decorative stud must be supported by the coat underneath, not hang in space.
        for key in MODELS[:2]:
            a={m['name']:v[:,:3] for m,v,_ in glb(key)}
            v=a['gold']; studs=v[(np.abs(np.abs(v[:,0])-.237)<.014)&(np.abs(v[:,2]-.115)<.015)&(np.abs(v[:,1]-.811)<.04)]
            self.assertFalse(len(studs),f'unsupported studs outside {key} side seam')

    def test_port(self):
        self.assertTrue((RES/'Port.bytes').is_file(),'Port not built')
        p=self.compare('Port',RES); size=np.ptp(p,axis=0)
        self.assertTrue(92<size[0]<112,size); self.assertTrue(size[1]>44)
        self.assertLess(len(p),125000)
        self.assertLessEqual(np.max(np.abs(p[:,0])),56.)
        r=np.hypot(p[:,0],p[:,2]); y=p[:,1]
        self.assertGreater(((r>31)&(r<48)&(abs(y)<6)).mean(),.22)
        self.assertGreater(((p[:,2]>45)&(abs(p[:,0])<15)).sum(),100,'forward bay')
        self.assertGreater(((y>17)&(r<16)).sum(),100,'watchtower')

    def test_shop_mounts(self):
        import market
        b=market.make()
        # No separate signage parts or display pieces unsupported more than 7 mm above the structure.
        parts=[(m,v[:,:3].min(0),v[:,:3].max(0)) for m,(blocks,_) in b.groups.items() for v in blocks]
        lo=np.array([p[1] for p in parts]); hi=np.array([p[2] for p in parts]); unsupported=[]
        for i,(m,mi,ma) in enumerate(parts):
            overlaps=((mi<=hi+.007)&(ma>=lo-.007)).all(1); overlaps[i]=False
            c=(mi+ma)/2
            if -9.5<c[0]<-7.5 and 1.18<c[1]<2.12 and c[2]<6: continue # projected ship hologram
            if not overlaps.any(): unsupported.append((m,c.round(3).tolist()))
        self.assertEqual(unsupported,[])

    def test_market(self):
        self.assertTrue((RES/'Market.bytes').is_file(),'Market not built')
        p=self.compare('Market',RES); self.assertLess(len(p),122000)
        a=list(glb('Market'))
        floor=[v[f,:3] for _,v,f in a]; triangles=np.vstack(floor)
        # Verify a continuous deck at y=0, including underneath the merchant stations.
        ground=triangles[(np.abs(triangles[:,:,1])<.0001).all(axis=1)]
        self.assertGreater(len(ground),0)
        self.assertTrue((ground[:,:,0].min(1)<=-10).any() and (ground[:,:,0].max(1)>=10).any())
        self.assertTrue((ground[:,:,2].min(1)<=-9).any() and (ground[:,:,2].max(1)>=9).any())
        # No props through the free approach aisle; supporting art starts beyond the walk clamp at +5.
        sel=(np.abs(p[:,0])<=10)&(p[:,2]>=-9)&(p[:,2]<=5.16)&(p[:,1]>.035)&(p[:,1]<2.32)
        self.assertFalse(sel.any(),p[sel][:6])
        for x,glow in [(-7,'ice'),(0,'rose'),(7,'sun')]:
            light=next(v for m,v,f in a if m['name']==glow)
            vendor=(abs(light[:,0]-x)<.25)&(light[:,1]>1.51)&(light[:,1]<1.92)&(light[:,2]<5.95)&(light[:,2]>5.58)
            self.assertTrue(vendor.any(),f'No -Z facing vendor at {x}')
            signage=(abs(light[:,0]-x)<2.6)&(light[:,1]>2.5)&(light[:,1]<5.9)&(light[:,2]<6)&(light[:,2]>4)
            self.assertGreater(int(signage.sum()),48,f'Signage at {x}')

    def test_proofs(self):
        from PIL import Image
        for key in ('Lineup','Port','Market','Web-Lineup','Web-Port','Web-Market'):
            with self.subTest(render=key):
                filename=HERE/'Renders'/f'{key}.png'
                self.assertTrue(filename.is_file(),f'No render of {key}')
                image=Image.open(filename).convert('RGB')
                self.assertGreater(image.width,1200)
                px=np.array(image.resize((192,108)))
                self.assertGreater(px.std(),18)
                self.assertGreater((px.max(axis=2)>96).mean(),.05)
                if key=='Web-Lineup':
                    self.assertTrue((px[:,[0,-1],:]==px[0,0,:]).all(),'lineup out of frame')

    def test_export(self):
        import forge
        unit = forge.Mesh(); unit.box('iron',(0,0,0),(2,4,6)); unit.box('gold',(0,3,0),(1,1,1))
        import tempfile
        global HERE
        original = HERE
        try:
            with tempfile.TemporaryDirectory(dir=HERE) as tmp:
                HERE = Path(tmp); unit.save('Specimen',HERE/'Web',HERE)
                xyz = self.compare('Specimen',HERE)
                np.testing.assert_allclose(xyz.min(0),(-1,-2,-3))
                np.testing.assert_allclose(xyz.max(0),(1,3.5,3))
        finally:
            HERE = original

if __name__ == '__main__': unittest.main(verbosity=2)
