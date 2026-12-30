"""Verify both portrait views off-line; no client, build, editor or graphics context."""
import itertools
import os
from pathlib import Path
import sys
import unittest

sys.dont_write_bytecode = True
for key in ('OMP_NUM_THREADS', 'OPENBLAS_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[key] = '1'
import numpy as np
from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Art/HullPortraits'
IDS = ('02', '05', '10', '24')
VIEWS = ('broadside', 'oblique')
# Flight 800x520 (44-45px after rounding) and 1366x768, CanvasHud 720p and
# its reference scale, plus the 1920x1080 slots of both clients.
SLOTS = ((61, 44), (112, 73), (90, 66), (98, 71), (61, 45), (157, 103), (136, 98))
FLIGHT = ((61, 44), (61, 45), (112, 73), (157, 103))
SLOTS += tuple((w, h-2) for w, h in FLIGHT)


def slot(image, size):
    return ImageOps.pad(image, size, method=Image.Resampling.LANCZOS, color=0)


def pic(key, view):
    with Image.open(OUT / f'{key}-{view}.png') as img:
        return img.convert('RGBA')


def button(image, size):
    # The active border occupies the lower two CSS pixels. Reserve them in
    # every button to avoid moving the artwork when focus changes.
    w, h = size
    tile = Image.new('RGBA', size)
    tile.paste(slot(image, (w, h-2)), (0, 0))
    return tile


class Miniatures(unittest.TestCase):
    def test_flight_underline_clearance(self):
        for key, view, size in itertools.product(IDS, VIEWS, FLIGHT):
            with self.subTest(key=key, view=view, size=size):
                tile = button(pic(key, view), size)
                self.assertEqual(tile.size, size)
                self.assertFalse(np.any(np.asarray(tile)[-2:, :, 3]))
                self.assertGreater((np.asarray(tile)[:, :, 3] > 112).mean(), .1)

    def test_payload(self):
        files = sorted(OUT.glob('*.png'))
        expected = {f'{key}-{view}.png' for key in IDS for view in VIEWS}
        self.assertEqual({f.name for f in files}, expected)
        self.assertLessEqual(sum(f.stat().st_size for f in files), 600 * 1024)
        for path in files:
            with self.subTest(path=path.name), Image.open(path) as img:
                self.assertEqual(img.format, 'PNG')
                self.assertEqual(img.mode, 'RGBA')
                self.assertEqual(img.info.get('srgb'), 0)
                self.assertEqual(img.size, (392, 284))
                a = np.asarray(img.convert('RGBA'))[:, :, 3]
                self.assertEqual(int(a.max()), 255)
                self.assertFalse(a[:4].any() or a[-4:].any() or a[:, :4].any() or a[:, -4:].any())
                self.assertGreater((a == 0).mean(), .52)
                self.assertGreater((a == 255).mean(), .10)
                self.assertGreater(((a > 0) & (a < 255)).sum(), 800)

    def test_ui(self):
        for view, size in itertools.product(VIEWS, SLOTS):
            masks = {}
            for key in IDS:
                with self.subTest(key=key, view=view, size=size):
                    small = slot(pic(key, view), size)
                    alpha = np.asarray(small.getchannel('A'))
                    ink = masks[key] = alpha >= 112
                    y, x = np.nonzero(ink)
                    self.assertGreater(np.ptp(x), .61 * size[0])
                    self.assertGreater(np.ptp(y), .53 * size[1])
                    self.assertGreater(ink.mean(), .105)
                    for bg in ('#02050b', '#061322', '#192539'):
                        rgb = Image.alpha_composite(Image.new('RGBA', size, bg), small)
                        light = np.asarray(rgb.convert('L'))
                        # Check the rig and hull independently, even on a selected button.
                        for part in (np.s_[:size[1]//2], np.s_[size[1]//2:]):
                            visible = light[part][ink[part]]
                            self.assertGreater(len(visible), size[0] * size[1] * .023)
                            self.assertGreater(np.percentile(visible, 75), 80)
                            self.assertGreater(np.percentile(visible, 92), 105)
            for a, b in itertools.combinations(masks, 2):
                # Colour-independent identification: overlap cannot masquerade as a duplicate.
                iou = (masks[a] & masks[b]).sum() / (masks[a] | masks[b]).sum()
                self.assertLess(iou, .70, (a, b, view, size))


if __name__ == '__main__':
    unittest.main(verbosity=2)
