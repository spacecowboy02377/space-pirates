"""Validate the evidence gates with existing textures, not purported player captures."""
import math
from pathlib import Path
import sys
import tempfile
import unittest

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tools/PlayerSmoke'))
import run as smoke


class Capture(unittest.TestCase):
    def test_pixel_checks(self):
        with Image.open(ROOT / 'Unity/Assets/Resources/Surface/Earth.png') as earth:
            original = earth.convert('RGB').resize((640, 360))
        moved = ImageChops.offset(original, 52, 0)
        self.assertGreater(smoke.motion(original, moved), .01)
        with self.assertRaisesRegex(ValueError, 'frozen'):
            smoke.motion(original, original.copy())
        with self.assertRaisesRegex(ValueError, 'blank'):
            smoke.motion(Image.new('RGB', original.size), moved)
        moved.paste((255, 0, 255), (100, 60, 200, 120))
        with self.assertRaisesRegex(ValueError, 'magenta'):
            smoke.motion(original, moved)

    def test_logs(self):
        smoke.check_log('GfxDevice: creating device client; threaded=1\nDirect3D 11.0\n')
        for text in ('Shader error in HDRP/Lit', 'ERROR: Shader Solar/OrbitalHaze is not supported on this GPU',
                     'NullReferenceException: Object reference', 'MissingReferenceException: Shader',
                     'd3d11: failed to create buffer', 'DXGI_ERROR_DEVICE_REMOVED',
                     'Unable to find shader Hidden/Solar', 'Shader Unsupported: Hidden/Solar',
                     "Shader 'HDRP/Lit' is unsupported", "Shader 'Solar/OrbitalHaze' not found",
                     'Failed to initialize graphics', 'Graphics device lost', 'Invalid pass index 2 in DrawMesh',
                     'Incomplete Surface/gold maps: using HDRP defaults for missing channels.', ''):
            with self.subTest(text=text), self.assertRaises(ValueError):
                smoke.check_log(text)

    def test_samples(self):
        self.assertEqual(smoke.percentiles(range(1, 101), 60), {'count': 100, 'p50': 50, 'p95': 95, 'p99': 99})
        for values in ([], [1] * 59, [math.nan] * 60, [math.inf] * 60, [0] * 60, [-1] * 60, [True] * 60):
            with self.assertRaises(ValueError):
                smoke.percentiles(values, 60)

    def test_partial_evidence_rejected(self):
        with self.assertRaisesRegex(ValueError, 'hulls'):
            smoke.validate_hulls([], ROOT)
        with self.assertRaisesRegex(ValueError, 'hulls'):
            smoke.validate_hulls([{'design': d} for d in (2, 2, 10, 24)], ROOT)

    def test_bad_pixels_and_incomplete_run_never_publish(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp:
            run_dir = Path(tmp)
            with self.assertRaises(FileNotFoundError):
                smoke.verify_run(run_dir)
            (run_dir / 'Player.log').write_text('Shader error in HDRP/Lit')
            with self.assertRaisesRegex(ValueError, 'Player.log'):
                smoke.verify_run(run_dir)
            self.assertFalse((run_dir / 'summary.json').exists())
            png = run_dir / 'invalid.png'
            png.write_bytes(b'\x89PNG\r\n\x1a\n')
            with self.assertRaises(OSError):
                smoke.read_png(png)
            Image.new('RGB', (1, 1)).save(png)
            with self.assertRaises(ValueError):
                smoke.read_png(png)


if __name__ == '__main__':
    unittest.main()
