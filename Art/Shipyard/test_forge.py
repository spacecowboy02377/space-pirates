"""Offline delivery gates. Run with python -B -m unittest discover in Shipyard."""
import unittest
from pathlib import Path
import numpy as np

HERE=Path(__file__).resolve().parent
PARTS=['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail']
DESIGNS=(2,5,10,24)

class ForgeTest(unittest.TestCase):
    def test_indexed_surface_orientation_and_tangent(self):
        self.assertTrue((HERE/'forge.py').is_file(),'The offline indexed ship mesh builder is missing')
        from forge import Yard, V, box, rod, sheet
        yard=Yard(2)
        mesh=yard.batch('Hull','brass')
        box(mesh,(0,0,0),(2,1,2))
        rod(mesh,(3,0,0),(3,5,0),.3,10)
        p,n,uv,t,f=mesh.finish()
        self.assertTrue((n[p[:,0]==1,0]>=0).all())
        self.assertTrue((n[p[:,1]==5,1]>=0).all())
        self.assertTrue(np.allclose((n*t[:,:3]).sum(axis=1),0,atol=1e-4))
        chk=yard.batch('ForeSail','linen','Curtain_Test')
        sheet(chk,lambda u,v:V(2*u,5*v,1),3,4,reverse=False,two=True)
        p,n,uv,t,f=chk.finish()
        self.assertEqual(f.shape,(48,3))
        self.assertEqual(set(n[:,2]),{-1.,1.})
        self.assertTrue(np.allclose(t[:,0],1))
        self.assertTrue((np.cross(n,t[:,:3])*t[:,3:])[:,1].min()>.99)

class ExchangeTest(unittest.TestCase):
    def test_web_unity_handedness(self):
        self.assertTrue((HERE/'exchange.py').is_file(),'No GLB / Unity transport implemented')
        from forge import Yard, sheet,V
        from exchange import web, unity, parse_glb, parse_fleet
        y=Yard(2); y.mat('trim','gold','a55035',.8,.45)
        for g in PARTS: sheet(y(g,'trim'),lambda u,v:V(3+u,2+v,7),1,1)
        blocks=[(m,*m.finish()) for m in y.batches.values()]
        doc,webdata=parse_glb(web(y,blocks)); materials,parts=parse_fleet(unity(y,blocks))
        self.assertEqual([doc['nodes'][i]['name'] for i in doc['scenes'][0]['nodes']],PARTS)
        self.assertEqual([p[0] for p in parts],PARTS)
        self.assertEqual(materials[0][0],'gold')
        for (g,name,index,p,n,uv,t,f),(wp,wn,wu,wt,wf) in zip(parts,webdata):
            self.assertTrue(np.array_equal(p*[-1,1,1],wp))
            self.assertTrue(np.array_equal(n*[-1,1,1],wn))
            self.assertTrue(np.allclose(uv*[1,-1]+[0,1],wu))
            self.assertTrue(np.allclose(t*[-1,1,1,1],wt))
            self.assertTrue(np.array_equal(f[:,[0,2,1]],wf))
            tri=wp[wf[0]]; self.assertTrue(np.dot(np.cross(tri[1]-tri[0],tri[2]-tri[0]),wn[0])>0)

if __name__=='__main__': unittest.main()
