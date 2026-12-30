"""Small counterexamples for the safety audit's geometry; no art fixtures."""
from types import SimpleNamespace
import unittest
import numpy as np

import audit
from clearance import distance, intersects_prism, packet_contact
from damage import bind_cuts, panel_hit


class Cloth(unittest.TestCase):
    def test_outboard_projection_does_not_assume_clients_open_both_skins(self):
        # The old inboard vertex search selects the other panel. The target's
        # centroid is also outside the tear radius, despite the face covering it.
        def sheet(name, group, x, z):
            p = np.array([[x, 0., z], [x+8, 0., z], [x, 8., z]])
            return SimpleNamespace(name=name, group=group, p=p, f=np.array([[0, 1, 2], [0, 2, 1]]))
        pieces = [sheet('Curtain_Inner', 'ForeSail', 2, -.5),
                  sheet('Curtain_Wing', 'ForeSail', 5, 0),
                  sheet('Curtain_OtherBank', 'AftSail', 5, .1)]
        model = {'sails': [{'mesh': 'Curtain_Wing', 'group': 'ForeSail', 'center': [6, .5, 0]}]}
        row = {'label': 'Curtain_Wing', 'hit': {'area': 'ForeSail', 'at': [6, .5, .1], 'loss': 1}}
        out = {'panels': [], 'cloth_errors': [], 'tear_misses': []}
        panel_hit(row, model, {m.name:m for m in pieces}, out)
        panel, = out['panels']
        self.assertEqual(panel['selected'], 'Curtain_Wing')
        self.assertEqual(panel['tear'], [6, .5, 0])
        self.assertNotIn('unity_cut_sides', panel)
        self.assertNotIn('flight_cut', panel)
        self.assertFalse(out['cloth_errors'] or out['tear_misses'])

        # A correct anchor cannot excuse a missing reverse face on the distant mesh.
        near = dict(name=panel['panel'], trial='lance', hit=panel['actual'], loss=panel['loss'],
                    area=panel['area'], anchor=panel['tear'], pair=panel['pair'], flight={'worst': -1},
                    level='near', unity_sides=2, ok=True)
        far = dict(near, level='far', unity_sides=1, ok=False)
        bind_cuts(out, [near, far])
        self.assertEqual(panel['unity_cut_sides'], 2)
        self.assertTrue(panel['flight_cut'])
        self.assertEqual(out['tear_misses'], [dict(name='Curtain_Wing', trial='lance', level='far')])


class Geometry(unittest.TestCase):
    def test_triangle_interiors_not_just_corners_or_bounding_boxes(self):
        tri = np.array([[[-4., -4., 1.], [4., -4., 1.], [0., 4., 1.]]])
        self.assertEqual(distance(tri, [0, 0, 0], [0, 0, 2]), 0)
        self.assertAlmostEqual(distance(tri, [0, 0, 0], [0, 0, .5]), .5)
        self.assertAlmostEqual(distance(tri, [-2, 0, 1], [2, 0, 1]), 0)
        self.assertAlmostEqual(distance(tri, [-2, -5, 0], [-2, -5, 2]), 1)
        self.assertGreater(distance(tri, [3, 3, 0], [3, 3, 2]), 0)
        self.assertTrue(intersects_prism(tri, [-.1, -.1, 0], [.1, .1, 2]))
        self.assertFalse(intersects_prism(tri, [3, 3, 0], [4, 4, 2]))

    def test_swept_core_is_not_a_flash_card_or_a_forward_ray(self):
        path = np.array([[0., 0., 0.], [0., 0., 10.]])
        def trial(x, z):
            tri = np.array([[[x, -.1, z], [x, .1, z], [x, 0., z+.01]]])
            lo, hi = tri.min(1), tri.max(1)
            kit = SimpleNamespace(triangles=tri, lo=lo.T, hi=hi.T, lower=lo[0], upper=hi[0])
            return audit.width(kit, path, {'kind': 4, 'launch': [0., 0., 222.]})
        self.assertEqual(trial(0., -7.9), (True, None))  # Longer, slimmer packet only.
        self.assertEqual(trial(.274, 9.), (False, 0))
        self.assertEqual(trial(.276, 0.), (False, None))  # A glow card is much wider.

    def test_width_order_resolves_a_glancing_edge_before_a_face_in_the_same_tick(self):
        def surface(name, x, z):
            tri = np.array([[[x, -2., z], [x, 2., z], [x+4., 0., z]]])
            lo, hi = tri.min(1), tri.max(1)
            return SimpleNamespace(triangles=tri, lo=lo.T, hi=hi.T, lower=lo[0], upper=hi[0],
                                   ends=[1], names=[name])
        kit, hull = surface('edge', .3, 2.), surface('base', -2., 2.2)
        path = np.array([[0., 0., -1.], [0., 0., 0.], [0., 0., 5.]])
        order = audit.sweep_order(kit, hull, path, .5, 1)
        self.assertTrue(order['crest_first'])
        self.assertAlmostEqual(order['metre'], 2.6)
        self.assertAlmostEqual(order['original']['metre'], 2.7)
        self.assertEqual(order['part'], 'edge')
        self.assertEqual(order['original']['part'], 'base')

    def test_beam_width_and_rear_half_are_not_a_zero_width_forward_ray(self):
        tri = np.array([[[.2, -.2, -1], [.2, .2, -1], [.2, 0, -.5]]])
        self.assertTrue(packet_contact(tri, [0, 0, 0], [0, 0, 1], .275, 7.5))
        self.assertFalse(packet_contact(tri, [0, 0, 0], [0, 0, 1], .165, 7.5))
        self.assertFalse(packet_contact(tri, [0, 0, 0], [1, 0, 0], .275, 7.5))


if __name__ == '__main__':
    unittest.main()
