"""Geometry contracts on the delivered meshes; run with python -B."""
import unittest

import numpy as np

from geometry import load


class FleetTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.fleet = {key: load(key) for key in ('02', '05', '10', '24')}

    def test_proxy_clipping(self):
        from verify import clipped_area
        # A rectangle bisected by the positive X face; one triangle on each diagonal.
        p = np.array([[0.,0.,0.], [2.,0.,0.], [2.,1.,0.], [0.,1.,0.]])
        tris = p[[[0,1,2],[0,2,3]]]
        half = np.ones(3)
        self.assertAlmostEqual(clipped_area(tris, np.zeros(3), half), 1)
        self.assertAlmostEqual(clipped_area(tris, np.array([1.,0.,0.]), half), 2)
        self.assertEqual(clipped_area(tris, np.array([0.,5.,0.]), half), 0)

    def test_serialized_export(self):
        import json
        from export import build, encode, OUTPUT
        from geometry import Surface
        raw = encode(build())
        fleet = json.loads(raw)
        self.assertEqual(list(fleet), list(self.fleet))
        self.assertEqual(raw, OUTPUT.read_bytes())
        for key, ship in fleet.items():
            self.assertEqual(ship['source'], 'Ghost-v3' if key == '24' else 'Broadside-v2')
            hull = Surface(self.fleet[key].values())
            for a in ship['guns'] + ship['drives'] + ship['driveExtras'] + ship['trim'] + [ship['lance']]:
                pos = np.array(a.get('exit', a['center']))
                n = np.array(a['direction'])
                self.assertAlmostEqual(np.linalg.norm(n), 1, places=5)
                self.assertIsNone(hull.first(pos + n * .001, n, 35)[1], (key, a))
                if a['kind'] == 'auxiliary':
                    self.assertEqual(hull.first(np.array(a['center']) + n * .001, n, .3)[1], 'Drive_brass')
                    self.assertTrue(.1 < pos[1] - a['center'][1] < .3)
                    self.assertEqual(hull.first(pos + n, -n, 1.1)[1], 'Drive_ion')
                for slat in a.get('slats', []):
                    t, name = hull.first(np.array(slat['center']) + n * 5, -n, 5.1)
                    self.assertEqual(name, 'Drive_ion')
                    self.assertAlmostEqual(t, 5, places=5)
            for a in ship['sails'] + ship['sailHits']:
                m = self.fleet[key][a['mesh']]
                np.testing.assert_allclose(m.p[m.f[a['triangle']]].mean(0), a['center'], atol=1e-6)

    def test_deck_clearance_and_bow_projection(self):
        from export import deck, lance
        from geometry import Surface
        for key, meshes in self.fleet.items():
            hull = Surface(meshes.values())
            data = deck(meshes, hull)
            self.assertEqual(data['plankY'], 2)
            self.assertEqual(len(data['lookouts']), 4)
            np.testing.assert_allclose(data['wheel']['center'], [0, 3.362, -8.797], atol=1e-5)
            self.assertAlmostEqual(data['wheel']['radius'], .755, places=5)
            self.assertEqual(len(data['platforms']), {'02': 4, '05': 3, '10': 2, '24': 5}[key])
            self.assertEqual(len(data['hatches']), 2)
            np.testing.assert_allclose([h['center'][2] for h in data['hatches']], [-1.08, 13.3], atol=1e-5)
            self.assertEqual(data['boarding']['center'][2], 4)
            self.assertGreater(data['lookouts'][1]['center'][1], 7)
            self.assertLessEqual(data['lookouts'][2]['center'][0], 3.75 if key == '05' else 4)
            self.assertGreater(data['helm']['center'][2], -9.8 if key == '10' else -10.01)
            for stand in [data['helm'], data['boarding'], data['spawn'], *data['lookouts']]:
                c = stand['center']
                up = np.array([0., 1., 0.])
                t, _ = hull.first(c + .1 * up, -up, .2)
                self.assertLessEqual(abs(t - .1), .044)  # centerline caulk is below plank tops
                for offset in ([0, .1, 0], [.23, .1, 0], [-.23, .1, 0], [0, .1, .23], [0, .1, -.23]):
                    self.assertIsNone(hull.first(c + offset, up, 1.9)[1], (key, c, offset))
            bow = lance(meshes, hull)
            self.assertEqual(bow['kind'], 'projected')
            self.assertEqual(bow['group'], 'Bow')
            self.assertGreater(bow['center'][2], 20)
            self.assertTrue(np.isinf(hull.first(bow['center'] + [0, 0, .001], bow['direction'], 30)[0]))

    def test_cloth_on_both_sides(self):
        from export import cloth
        for key, meshes in self.fleet.items():
            sails, hits = cloth(meshes)
            self.assertEqual({x['mesh'] for x in sails}, {m for m in meshes if m.startswith('Curtain_')})
            self.assertEqual(len(sails), {'02': 8, '05': 4, '10': 2, '24': 6}[key])
            self.assertEqual(sum(x['layer'] == 'lower' for x in sails), 4 if key == '02' else 0)
            self.assertEqual([x['group'] for x in hits], ['ForeSail', 'AftSail'])
            for x in sails + hits:
                m = meshes[x['mesh']]
                self.assertEqual(m.group, x['group'])
                face = m.f[x['triangle']]
                a, b, c = m.p[face]
                n = np.cross(b - a, c - a)
                np.testing.assert_allclose(x['direction'], n / np.linalg.norm(n), atol=1e-6)
                np.testing.assert_allclose(x['center'], m.p[face].mean(0), atol=1e-6)
                np.testing.assert_allclose(x['uv'], m.uv[face].mean(0), atol=1e-6)
                if 'aim' in x:
                    primary = max((s for s in sails if s['group'] == x['group'] and s['layer'] == 'upper'),
                                  key=lambda s: round(float(s['area']), 6))
                    self.assertEqual((x['mesh'], x['triangle']), (primary['mesh'], primary['triangle']))
                    np.testing.assert_allclose(x['aim'], primary['center'], atol=1e-6)
                    for other in meshes.values():
                        if other.group == m.group and other.name.startswith('Curtain_'):
                            distances = np.linalg.norm(other.p[other.f].mean(1) - x['aim'], axis=1)
                            self.assertLessEqual(np.linalg.norm(x['center'] - x['aim']), min(distances) + 1e-6)
                else:
                    self.assertTrue(np.all(x['min'] <= m.p) and np.all(m.p <= x['max']))
                    self.assertGreater(x['area'], 40)
                    self.assertLess(x['area'], 205)
                    self.assertEqual(x['layer'] == 'lower', 'Wing' in m.name)

    def test_broadside_slots(self):
        from export import guns
        from geometry import Surface
        for key, meshes in self.fleet.items():
            surface = Surface(meshes.values())
            ports = guns(key, meshes, surface)
            self.assertEqual(len(ports), 8)
            for k, gun in enumerate(ports):
                s = 1 if k % 2 else -1
                self.assertEqual(gun['slot'], k)
                self.assertEqual(gun['side'], s)
                np.testing.assert_allclose(gun['seat'], [2.55 * s, 0, 10 - 6 * (k // 2)])
                c, n = gun['center'], gun['direction']
                self.assertGreater(c[0] * s, 3.8)
                self.assertGreater(n[0] * s, .85)
                self.assertLess(abs(c[2] - gun['seat'][2]), 2.1)
                self.assertEqual(gun['kind'], {'02': 'litPort', '05': 'gallery',
                                               '10': 'muzzle', '24': 'muzzle'}[key])
                if key == '24':
                    self.assertGreater(c[1], 1.35)
                    self.assertAlmostEqual(gun['size'][0], .2184, places=5)
                if key == '10':
                    self.assertIn(round(gun['size'][0], 4), (.336, .3696))
                # An outside-in ray must actually touch this surface before any trim or railing.
                t, mesh = surface.first(c + 1.5 * n, -n, 2)
                self.assertAlmostEqual(t, 1.5, places=5, msg=(key, k, mesh))
                self.assertEqual(mesh, gun['mesh'])
                if s == 1:
                    reflected = c * [-1, 1, 1]
                    opposite = ports[k - 1]['center']
                    if key == '05':
                        # Same phase on both pentagonal tubes: point vs flat, not mirrored.
                        delta = np.linalg.norm(reflected - opposite)
                        self.assertAlmostEqual(delta, .036 * (1 - np.cos(np.pi / 5)), delta=.0001)
                    else:
                        np.testing.assert_allclose(reflected, opposite, atol=2e-5)

    def test_thrusters(self):
        from export import propulsion
        expected = {'02': (2.24, -3.59, -21.64), '05': (3.01, -1.042, -21.07),
                    '10': (2.174, -1.01, -21.35), '24': (2.606, -1.72, -20.42)}
        for key, meshes in self.fleet.items():
            drives, trim, extras = propulsion(key, meshes)
            self.assertEqual(len(drives), 2)
            self.assertEqual(len(extras), {'02': 0, '05': 2, '10': 1, '24': 0}[key])
            for s, drive in zip((-1, 1), drives):
                np.testing.assert_allclose(drive['center'], np.array(expected[key]) * [s, 1, 1], atol=2e-6)
                np.testing.assert_allclose(drive['direction'], [0, 0, -1], atol=1e-6)
                if key == '24':
                    self.assertEqual(drive['kind'], 'louvres')
                    np.testing.assert_allclose([x['center'][1] for x in drive['slats']],
                                               [-2.247, -1.72, -1.193], atol=1e-6)
                    np.testing.assert_allclose(drive['size'], [2.924, 1.351], atol=2e-6)
                else:
                    self.assertLess(drive['center'][2], drive['core'][2])
                    self.assertLess(drive['coreRadius'] * 2, drive['size'][0])
            self.assertEqual(len(trim), 4)
            self.assertEqual({(t['pitch'], t['yaw']) for t in trim},
                             {(1, -1), (1, 1), (-1, -1), (-1, 1)})
            for t in trim:
                c, n = t['center'], t['direction']
                self.assertGreater(c[0] * n[0], 2)
                self.assertLess(n[1], -.45)
                self.assertEqual(t['group'], 'Bow' if c[2] > 0 else 'Stern')
                self.assertAlmostEqual(t['size'][0], .688 if key == '24' else .604, places=5)
                self.assertAlmostEqual(np.linalg.norm(n), 1, places=6)
                dist = np.linalg.norm(t['exit'] - c)
                if key == '24':
                    self.assertTrue(.03 < dist < .15)
                    self.assertGreater(n[2], 0)  # even the stern vents cant slightly FORWARD
                else:
                    self.assertAlmostEqual(dist, .648, places=5)

    def test_exact_runtime_pairs(self):
        for key, counts in {'02': (46, 145854), '05': (43, 130980),
                            '10': (41, 157740), '24': (45, 167202)}.items():
            meshes = self.fleet[key]
            self.assertEqual((len(meshes), sum(len(m.f) for m in meshes.values())), counts)
            self.assertEqual({m.group for m in meshes.values()},
                             {'Bow', 'Hull', 'Stern', 'Keel', 'Drive', 'ForeSail', 'AftSail'})
            self.assertEqual(len(meshes['Bow_ion'].caps), 4)
            for cap in meshes['Bow_ion'].caps:
                self.assertEqual(len(cap.rim), 12)
                self.assertAlmostEqual(np.linalg.norm(cap.direction), 1, places=6)
                np.testing.assert_allclose(cap.rim.mean(0), cap.center, atol=2e-6)


if __name__ == '__main__':
    unittest.main(verbosity=2)
