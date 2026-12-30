"""Offline binary end-to-end checks: orientation, UVs, names, glTF transport."""
from pathlib import Path
from forge import PARTS,NAMES,HERE,DEST
from exchange import parse_fleet,parse_glb
import unittest,numpy as np,io
from PIL import Image

class DeliveryTest(unittest.TestCase):
    def test_four_builds(self):
        self.assertTrue((HERE/'build.py').exists(),'No source build entry point')
        for d in NAMES:
            name='%02d'%d; fm=DEST/(name+'.bytes'); wm=HERE/'Web'/(name+'.glb')
            self.assertTrue(fm.is_file() and wm.is_file(),'Deliverables missing for '+name)
            materials,parts=parse_fleet(fm.read_bytes()); doc,web=parse_glb(wm.read_bytes())
            self.assertEqual([doc['nodes'][i]['name'] for i in doc['scenes'][0]['nodes']],list(PARTS))
            self.assertEqual(len(parts),len(web)); self.assertLess(len(parts),65)
            self.assertEqual({b[0] for b in parts},set(PARTS)); self.assertEqual(len(set(b[1] for b in parts)),len(parts))
            self.assertEqual(sum(len(n['children']) for n in doc['nodes'][:7]),len(parts))
            for key,_,_,_,_,png in materials:
                self.assertIn(key,('gold','metal','wood','cloth','glass'))
                if png: Image.open(io.BytesIO(png)).verify()
            points=[]; faces=0; counts={}
            for j,((g,id,mi,p,n,uv,t,f),(wp,wn,wu,wt,wf)) in enumerate(zip(parts,web)):
                self.assertEqual(doc['meshes'][j]['name'],id)
                self.assertEqual(doc['meshes'][j]['primitives'][0]['material'],mi)
                self.assertEqual(doc['nodes'][j+7]['mesh'],j); self.assertIn(j+7,doc['nodes'][PARTS.index(g)]['children'])
                self.assertTrue(np.array_equal(p*[-1,1,1],wp)); self.assertTrue(np.array_equal(n*[-1,1,1],wn))
                self.assertTrue(np.allclose(uv*[1,-1]+[0,1],wu,atol=.0001)); self.assertTrue(np.array_equal(t*[-1,1,1,1],wt))
                self.assertTrue(np.array_equal(f[:,[0,2,1]],wf)); self.assertTrue(f.max()<len(p))
                self.assertTrue(np.isfinite(np.column_stack([p,n,t,uv])).all())
                self.assertTrue(np.allclose(np.linalg.norm(n,axis=1),1,atol=.001),id+' invalid normals')
                self.assertTrue(np.allclose(np.linalg.norm(t[:,:3],axis=1),1,atol=.001),id+' invalid tangents')
                self.assertTrue(np.allclose((n*t[:,:3]).sum(axis=1),0,atol=.001),id+' tangent not orthogonal')
                i,k,l=f.T; a=np.cross(p[k]-p[i],p[l]-p[i]); self.assertGreater(np.linalg.norm(a,axis=1).min(),1.e-10)
                alignment=(a*(n[i]+n[k]+n[l])).sum(axis=1)
                if (alignment<=0).any(): counts[id]=int((alignment<=0).sum())
                points.append(p); faces+=len(f)
                if id.startswith('Curtain'):
                    self.assertEqual(materials[mi][0],'cloth'); self.assertGreater(len(materials[mi][-1]),1000)
                    self.assertTrue(uv.min()>=0 and uv.max()<=1)
            cloud=np.vstack(points)
            print(name,len(parts),'calls;',faces,'tris;',len(cloud),'verts;',cloud.min(axis=0),cloud.max(axis=0),'reversed',counts,flush=True)
            self.assertFalse(counts); self.assertLess(faces,230000)

if __name__=='__main__': unittest.main()
