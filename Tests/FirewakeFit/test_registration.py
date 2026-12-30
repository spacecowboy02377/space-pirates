"""Reject an old installation, a remap, a damaged die and an off-centre mount."""
import sys
import unittest

import registration as reg


class Mount(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.original = reg.classic()
        cls.fitted = reg.geometry((reg.BENCH if '--bench' in sys.argv else reg.ROOT) / reg.BIRD)

    def test_fitted(self):
        self.assertLess(reg.compare(self.original, self.fitted), 3e-6)

    def test_classic_is_not_refitted(self):
        with self.assertRaisesRegex(AssertionError, 'registration'):
            reg.compare(self.original, self.original)

    def test_material_boundary(self):
        palette, triangles = self.fitted
        wrong = list(palette)
        wrong[0] = (palette[0][0], 'new lacquer', palette[0][2])
        with self.assertRaisesRegex(AssertionError, 'materials'):
            reg.compare(self.original, (wrong, triangles))

    def test_unrelated_blade_vertex(self):
        palette, triangles = self.fitted
        wrong = triangles.copy()
        wrong[reg.pieces(wrong)[65][0], 1, 0] -= .002
        with self.assertRaises(AssertionError):
            reg.compare(self.original, (palette, wrong))

    def test_unseated_cuff_keeps_topology(self):
        palette, triangles = self.fitted
        wrong = triangles.copy()
        wrong[reg.pieces(wrong)[69], :, 2] += .001
        with self.assertRaisesRegex(AssertionError, 'registration'):
            reg.compare(self.original, (palette, wrong))


if __name__ == '__main__':
    unittest.main(argv=[s for s in sys.argv if s != '--bench'])
