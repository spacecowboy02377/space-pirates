"""Unwaived production checks. A failed safety assertion is a finding, not a golden result."""
import unittest

from audit import inspect_fleet


class Fleet(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.results = inspect_fleet()

    def check(self, field):
        for key, result in self.results.items():
            with self.subTest(ship=key, check=field):
                if result[field]:
                    self.fail(f'{len(result[field])} findings, first: {result[field][0]}')

    def test_reference_deck_and_physical_mounts(self):
        self.check('geometry_errors')

    def test_captain_walk_stops(self):
        self.check('deck_contacts')
        self.check('flight_walk_contacts')

    def test_outgoing_battery_fire(self):
        self.check('gun_crossings')
        for key, result in self.results.items():
            with self.subTest(ship=key):
                self.assertFalse([x for x in result['packet_contacts'] if x['room']=='Gun'])

    def test_lookout_fire(self):
        self.check('station_crossings')

    def test_storm_lance_real_bearings(self):
        self.check('lance_crossings')

    def test_swept_projectiles_and_launch_packets(self):
        self.check('packet_contacts')

    def test_launch_probe_covers_every_non_grid_shot(self):
        for key, result in self.results.items():
            with self.subTest(ship=key):
                flight = result['flight_probe']
                self.assertEqual(flight['salvos']['launches'], result['shots'] - result['grid_shots'])
                self.assertGreater(flight['salvos']['live_triangles'], 0)
                self.assertEqual(flight['launch_candidates'], sum(x['launch'] for x in result['packet_contacts']))
                self.assertEqual(flight['launch_mesh_contacts'], len(flight['launch_mesh_indices']))
                for i in flight['launch_mesh_indices']:
                    self.assertTrue(result['packet_contacts'][i]['launch'])

    def test_optical_components_and_registered_outcomes(self):
        for key, result in self.results.items():
            with self.subTest(ship=key):
                cards = result['flight_probe']['salvos']
                self.assertEqual(cards['live_triangles'], cards['round_triangles'] + cards['flash_triangles'])
                self.assertGreater(cards['round_triangles'], 0)
                self.assertGreater(cards['flash_triangles'], 0)
                self.assertEqual(cards['flashes'], cards['launches'], 'launch signal duplicated the flash')
                for item in cards['card_contacts']:
                    self.assertTrue(item['round'] or item['flash'])
                self.assertEqual(result['receipts'].get('impact', 0), result['hits'])
                self.assertEqual(result['receipts'].get('miss', 0), result['shots'] - result['hits'])

    def test_near_far_cuts_are_measured_not_inferred(self):
        for key, result in self.results.items():
            with self.subTest(ship=key):
                for p in result['panels']:
                    for tier in ('near', 'far'):
                        cut = next(c for c in result['cut_probes'] if c['name'] == p['panel']
                                   and c['trial'] == 'lance' and c['level'] == tier)
                        self.assertEqual(cut['hit'], p['actual'])
                        self.assertEqual(cut['loss'], p['loss'])
                        self.assertEqual(cut['unity_sides'], len(set(cut['pair']) & set(cut['removed'])))
                        self.assertLess(cut['flight']['worst'], 0)
                        self.assertTrue(cut['ok'])

    def test_normal_incoming_fire(self):
        self.check('incoming_crossings')

    def test_helm_and_target_views(self):
        self.check('sight_errors')

    def test_scanner_and_exterior_scars(self):
        self.check('scanner_contacts')
        self.check('scar_contacts')

    def test_damage_and_repair(self):
        self.check('repair_errors')

    def test_intact_curtain_hits(self):
        self.check('cloth_errors')

    def test_visible_tear_covers_impact(self):
        self.check('tear_misses')


if __name__ == '__main__':
    unittest.main()
