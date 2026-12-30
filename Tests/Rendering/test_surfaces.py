"""Exercise the asset gate on real files, then corrupt inputs in memory (no project writes)."""
import io
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tools/Rendering'))


class SurfaceChecks(unittest.TestCase):
    def setUp(self):
        self.assertTrue((ROOT / 'Tools/Rendering/check_surfaces.py').is_file(), 'missing surface validator')
        import check_surfaces
        self.check = check_surfaces

    def test_authored_surfaces(self):
        results = self.check.inspect_maps(self.check.FOLDER)
        self.assertEqual(set(results), {'metal', 'gold', 'wood', 'cloth', 'glass', 'rock'})
        self.assertTrue(all(row['min_alpha'] < row['max_alpha'] for row in results.values()))

    def test_planet_maps_and_cloud_cutout(self):
        maps, coverage = self.check.inspect_planets(self.check.FOLDER)
        self.assertEqual(set(maps), {'Earth', 'Night', 'Moon', 'Clouds'})
        self.assertEqual(set(maps.values()), {(4096, 2048)})
        self.assertTrue(0.25 < coverage < 0.3, coverage)

    def test_clouds_cannot_be_opaque_or_fully_clipped(self):
        from PIL import Image
        with Image.open(self.check.FOLDER / 'Clouds.png') as source:
            sample = source.crop((0, 0, 32, 32))
            with self.assertRaisesRegex(ValueError, 'alpha'):
                self.check.cloud_coverage(sample.convert('RGB'))
            for alpha in (107, 108):
                sample.putalpha(alpha)
                with self.assertRaisesRegex(ValueError, 'cutout'):
                    self.check.cloud_coverage(sample)

    def test_missing_smoothness_channel(self):
        from PIL import Image
        with Image.open(self.check.FOLDER / 'metal_M.png') as source:
            with self.assertRaisesRegex(ValueError, 'RGBA'):
                self.check.mask_range(source.convert('RGB'), 'metal')

    def test_sky_must_be_complete(self):
        with (self.check.FOLDER / 'Sky.hdr').open('rb') as source:
            with self.assertRaisesRegex(ValueError, 'truncated'):
                self.check.inspect_sky(io.BytesIO(source.read(4096)))

    def test_sky_must_be_equirectangular(self):
        with (self.check.FOLDER / 'Sky.hdr').open('rb') as source:
            header = source.read(1024)
        with self.assertRaisesRegex(ValueError, '2:1'):
            self.check.inspect_sky(io.BytesIO(header.replace(b'+X 4096', b'+X 2048')))


if __name__ == '__main__':
    unittest.main()
