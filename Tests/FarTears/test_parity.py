"""Small scoring controls. The fleet regression itself is run.py."""
import unittest

import numpy as np

from coverage_uv import compare, summarize
from atlas import islands, fraction_port


class Geometry(unittest.TestCase):
    def test_joined_patches_count_once_but_overlaid_streamer_separately(self):
        # Two patches joined by a later face. A disconnected streamer shares UV space.
        uv = np.array([[0,0],[0,1],[1,1],[2,0],[2,1],[1,0],[0,0],[1,0],[1,.5]])
        result = islands(np.array([[0,1,2],[3,4,5],[2,5,0],[2,4,5],[6,7,8]]),uv)
        self.assertEqual(sorted(list(v) for v in result.values()), [[0,1,2,3],[4]])

    def test_one_face_can_join_three_existing_islands(self):
        uv = np.array([[0,0],[0,1],[1,1],[2,0],[2,1],[1,0],[3,0],[3,1],[4,.5],[5,0],[5,1],[6,0],[6,1]])
        result = islands(np.array([[0,1,2],[3,4,5],[6,7,8],[7,9,10],[7,11,12],[2,7,3]]),uv)
        self.assertEqual(len(result), 1)

    def test_crossing_triangle_is_split_by_area(self):
        np.testing.assert_allclose(fraction_port(np.array([[-1.,1,1],[-1.,-1,1],[1.,2.,3.],[-2.,-1.,0.]])),
                                   [.25,.75,0.,1.])


class Controls(unittest.TestCase):
    def test_matching_names_and_equal_areas_cannot_hide_an_opposite_side(self):
        # A left/right pair on the SAME named sheet, plus another sheet reusing its UVs.
        xyz = np.array([[-2., 0., 0.], [2., 0., 0.]])
        def cut(name, i):
            return summarize({name: (np.array([i]), xyz[[i]], np.array([1.]))})
        a = cut('Curtain_A', 0)
        same = compare(a, a)
        self.assertEqual(same['iou'], 1)
        self.assertFalse(same['fail'])
        flip = compare(a, cut('Curtain_A', 1))
        self.assertTrue(flip['opposite'] and flip['fail'])
        self.assertEqual(flip['iou'], 0)
        other = compare(a, cut('Curtain_B', 0))
        self.assertTrue(other['panel_change'] and other['fail'])
        self.assertEqual(other['iou'], 0)
        self.assertFalse(other['opposite'])
        self.assertTrue(compare(a, summarize({}))['fail'])
        self.assertTrue(compare(summarize({}), summarize({}))['fail'])

    def test_clear_majority_flip_fails_even_with_substantial_overlap(self):
        def halves(w):
            return summarize({'A': (np.arange(2), np.array([[-1.,0,0],[1.,0,0]]), np.array([w, 100-w]))})
        result = compare(halves(61), halves(39))
        self.assertGreater(result['iou'], .5)
        self.assertTrue(result['fail'])
        self.assertFalse(compare(halves(51), halves(49))['fail'])

    def test_dominant_side_is_area_weighted_not_vertex_count_or_anchor(self):
        near = summarize({'A': (np.arange(3), np.array([[2., 0, 0], [1., 0, 0], [-2., 0, 0]]), np.array([1., 1., 9.]))})
        far = summarize({'A': (np.arange(3), np.array([[2., 0, 0], [1., 0, 0], [-2., 0, 0]]), np.array([5., 5., 1.]))})
        delta = compare(near, far)
        self.assertTrue(delta['opposite'])
        self.assertAlmostEqual(delta['iou'], 3 / 19)


if __name__ == '__main__':
    unittest.main()
