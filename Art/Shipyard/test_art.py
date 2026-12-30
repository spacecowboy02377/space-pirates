"""Solar paint and hull acceptance checks, including the original reference constraints."""
import unittest,io
import numpy as np
from pathlib import Path
from PIL import Image
from forge import HERE,Yard,DEST,NAMES,PARTS
from exchange import parse_fleet,parse_glb

class PaintTest(unittest.TestCase):
    def test_painted_solar_skins(self):
        self.assertTrue((HERE/'paint.py').exists(),'Missing photovoltaic / sail artwork')
        from paint import fabric
        for d in NAMES:
            tex=Image.open(io.BytesIO(fabric(d,'great'))); a=np.array(tex.convert('RGB'))
            self.assertGreaterEqual(tex.width,1024)
            self.assertGreater(a.astype(float).std(axis=(0,1)).max(),18)
            if d==24:
                self.assertGreater((a.min(axis=2)>225).mean(),.06,'Skull must read in white on violet')
                self.assertLess(a[:,:,1].mean(),175)
            if d==2: self.assertGreater(a[:,:,2].mean(),a[:,:,0].mean()+55)
            if d==10: self.assertGreater(a[:,:,0].mean(),a[:,:,2].mean()+65)
            if d==5: self.assertGreater(a[:220,:,0].mean(),a[-220:,:,0].mean()+35)

class ShellTest(unittest.TestCase):
    def test_walkable_loft_and_ion_mounts(self):
        self.assertTrue((HERE/'hull.py').exists(),'Missing modular hulls')
        from hull import Hull
        for d in NAMES:
            y=Yard(d); h=Hull(y); h.build()
            self.assertTrue(set(PARTS[:5]).issubset({m.group for m in y.batches.values()}))
            for g,zmin,zmax in [('Stern',-20,-7),('Hull',-7,7),('Bow',7,20)]:
                m=y(g,'deck'); p,n,uv,t,f=m.finish(); deck=p[n[:,1]>.99]
                self.assertAlmostEqual(deck[:,1].max(),2,places=3)
                self.assertLessEqual(deck[:,2].min(),zmin+.15)
                self.assertGreaterEqual(deck[:,2].max(),zmax-.15)
                self.assertTrue(np.all(p[:,2]>=zmin-.01) and np.all(p[:,2]<=zmax+.01))
            p=y('Drive','ion').finish()[0]
            self.assertTrue(np.all(p[:,2]<-18)); self.assertTrue(p[:,0].min()<-2 and p[:,0].max()>2)
            if d==24:
                self.assertGreater(p[:,2].min(),-20.8)
                self.assertLess(np.ptp(p[:,2]),.25,'Ghost slats must be flush')
            for g in ('Bow','Stern'):
                p=y(g,'ion').finish()[0]; self.assertTrue(p[:,0].min()<-2 and p[:,0].max()>2)
            self.assertGreater(np.ptp(y('Hull','shell').finish()[0][:,0]),8)
            self.assertLess(y('Keel','iron').finish()[0][:,1].min(),-4.1)

class RigTest(unittest.TestCase):
    def test_destructible_canvas(self):
        self.assertTrue((HERE/'rig.py').exists(),'Missing rigging')
        from rig import sailplan
        from hull import Hull
        for d in NAMES:
            y=Yard(d); h=Hull(y); sailplan(h)
            cloth=[]; upper=[]
            for m in y.batches.values():
                if m.group not in ('ForeSail','AftSail'): continue
                p,n,uv,t,f=m.finish(); upper.append(p[:,1].max())
                if m.name.startswith('Curtain'):
                    self.assertTrue(np.array_equal(uv.min(axis=0),[0,0]) and np.array_equal(uv.max(axis=0),[1,1]))
                    self.assertEqual(y.materials[m.finish_id][0],'cloth')
                    self.assertTrue(y.materials[m.finish_id][-1] in y.paints)
                    self.assertGreater(len(f),90)
                    self.assertTrue(np.allclose(np.linalg.norm(n,axis=1),1,atol=.001))
                    cloth.append(m)
            self.assertGreaterEqual(len(cloth),{2:8,5:4,10:2,24:5}[d])
            self.assertEqual(set(m.group for m in cloth),{'ForeSail','AftSail'})
            self.assertGreater(max(upper),21.8); self.assertLessEqual(max(upper),29.9)
            if d==2: self.assertEqual(sum('Wing' in m.name for m in cloth),4)
            if d==24: self.assertTrue(any('Skull' in m.name for m in cloth))

class OrnamentTest(unittest.TestCase):
    def test_distinct_sculpted_fore_and_aft(self):
        self.assertTrue((HERE/'carving.py').exists(),'Missing head rails and galleries')
        from carving import carvings
        from hull import Hull
        for d in NAMES:
            y=Yard(d); h=Hull(y); carvings(h)
            win=y('Stern','window').finish()[0]
            self.assertGreater(np.ptp(win[:,1]),2.71)
            self.assertGreater(np.ptp(win[:,0]),6)
            self.assertLess(win[:,2].min(),-18)
            self.assertGreater(np.ptp(win[:,2]),4)
            p=np.vstack([m.finish()[0] for m in y.batches.values() if m.group=='Bow' and m.f])
            self.assertGreater(p[:,2].max(),{2:24.,5:23.,10:34.,24:22.}[d])
            self.assertGreater(p[:,1].max(),3.25)
            if d==10:
                flukes=y('Bow','blade').finish()[0]
                self.assertGreater(np.ptp(flukes[:,0]),6)
                self.assertGreater(np.ptp(flukes[:,1]),6)

class ReferenceTest(unittest.TestCase):
    def test_mizzen_seated_on_roof(self):
        from rig import sailplan
        from hull import Hull
        from carving import GALLERIES
        for d,z in ((2,-12.51),(5,-11.18),(24,-13.083)):
            y=Yard(d); sailplan(Hull(y)); p=np.array(y('AftSail','iron').p)
            foot=p[(np.abs(p[:,2]-z)<.53)&(np.abs(p[:,0])<.68)]
            roof=max(h for _,h,w,center,depth,*rest in GALLERIES[d] if abs(z-center)<depth)
            self.assertLessEqual(foot[:,1].min(),roof+.02,d)
    def test_fanned_bow_silhouette(self):
        from exchange import parse_fleet
        for d in (5,10):
            _,parts=parse_fleet((DEST/('%02d.bytes'%d)).read_bytes())
            tops=np.vstack([p[p[:,1]>10] for g,m,i,p,*rest in parts if m.startswith('Curtain')])
            self.assertLess(tops[:,0].min(),-3.7); self.assertGreater(tops[:,0].max(),3.7)
    def test_articulated_transom(self):
        from hull import Hull
        from carving import carvings
        for d in NAMES:
            y=Yard(d); h=Hull(y); h.build(); carvings(h)
            p=np.array(y('Stern','brass').p)
            self.assertGreater(((p[:,2]<-20.02)&(p[:,1]<1.84)).sum(),140,d)

if __name__=='__main__': unittest.main()
