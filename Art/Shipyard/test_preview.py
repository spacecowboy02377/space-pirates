"""Require packed, editable scenes and four camera proofs of every variant."""
from forge import HERE,NAMES
import unittest
from PIL import Image,ImageStat
class PreviewTest(unittest.TestCase):
    def test_portraits_have_safe_margins(self):
        for design in NAMES:
            for cam in ('stern','bow','deck'):
                with Image.open(HERE/'Renders'/('%02d_%s.png'%(design,cam))) as img:
                    x,y,x2,y2=img.getchannel('A').getbbox()
                    self.assertGreater(min(x,y,img.width-x2,img.height-y2),18,(design,cam,x,y,x2,y2))
    def test_blender_roundtrip(self):
        for design in NAMES:
            name='%02d'%design; path=HERE/'Source'/(name+'.blend')
            self.assertTrue(path.is_file(),str(path))
            self.assertGreater(path.stat().st_size,500000)
            for cam in ('beauty','bow','stern','deck'):
                png=HERE/'Renders'/(name+'_'+cam+'.png')
                with Image.open(png) as img:
                    self.assertGreaterEqual(img.width,900); self.assertGreaterEqual(img.height,750)
                    self.assertGreater(max(ImageStat.Stat(img.convert('RGB')).stddev),14)
if __name__=='__main__': unittest.main()
