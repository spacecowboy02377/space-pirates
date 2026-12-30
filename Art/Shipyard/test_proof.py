"""Verify complete camera proofs and exported mesh counts in the art handoff."""
from forge import HERE, NAMES
from PIL import Image
import json,unittest
class ProofTest(unittest.TestCase):
    def test_catalog(self):
        p=HERE/'Renders'/'Fleet.jpg'
        self.assertTrue(p.is_file(),'No fleet overview')
        with Image.open(p) as img: self.assertEqual(img.size,(3200,2450))
        info=json.loads((HERE/'catalog.json').read_text(encoding='utf-8'))
        self.assertEqual(len(info),4)
        for i,x in enumerate(info):
            self.assertEqual(x['name'],NAMES[x['design']]); self.assertIn('Curtain',x['curtains'][0]);self.assertGreater(x['triangles'],50000)
            with Image.open(HERE/'Renders'/('%02d_plate.jpg'%x['design'])) as img: self.assertEqual(img.size,(3200,2250))
if __name__=='__main__': unittest.main()
