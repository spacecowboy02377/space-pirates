"""Additional capture checks; replaying the legacy swap scores stays possible."""
import json
import os
import unittest

import numpy as np

from capture import BASELINE, DESIGNS, EVIDENCE, digest


class Placement(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.out = EVIDENCE / os.environ.get('FAR_TEARS_RUN', 'final')
        cls.tape = json.loads((cls.out/'hits.json').read_bytes())['tape']
        cls.levels = {}
        for code in DESIGNS:
            for tier in ('near','far'):
                cls.levels[code,tier] = [json.loads((cls.out/f'{code}-{tier}-{kind}.json').read_bytes())
                                         for kind in ('scf','glb')]

    def test_same_command_hits_and_cloth_as_checked(self):
        self.assertEqual(len(self.tape), 2978)
        # The archived square-trim battery predates target-bound orders. Replay
        # it unchanged, but pin radial trim to the independent shipped 04.4 kit.
        # Tests/Suncloth/legacy.py reproduces both from the same battery.
        if 'at' in self.tape[0]['order']:
            self.assertTrue(all(x['order']['at'] is None for x in self.tape))
            expected = '668abd82a85c615f5915e683e9b4e864d55c5fec3a3ec03750b8c49f7d4e620f'
        else:
            expected = digest(BASELINE/'hits.json')
        self.assertEqual(digest(self.out/'hits.json'), expected)
        for (code,tier), pair in self.levels.items():
            keys = {h['key'] for h in self.tape if h['design']==int(code)}
            for kind, data in zip(('scf','glb'), pair):
                before = json.loads((BASELINE/f'{code}-{tier}-{kind}.json').read_bytes())
                self.assertEqual(data['panels'], before['panels'])
                self.assertEqual(data['cuts'].keys(), keys)

    def test_live_swap_and_return_both_clients(self):
        expected = {code:sum(h['design']==int(code) for h in self.tape) for code in DESIGNS}
        for name in ('handoff.json','native-handoff.json'):
            self.assertTrue((self.out/name).is_file(),f'no live {name} measurements')
            data = json.loads((self.out/name).read_bytes())
            self.assertEqual(data['tested'],expected)
            self.assertEqual(data['ranges'],[290,291,226,225])

    def test_two_clients_project_the_same_hit_including_wings(self):
        worst = max((float(np.linalg.norm(np.subtract(cut['anchor'], web['cuts'][key]['anchor']))), key, tier)
                    for (_,tier), (native,web) in self.levels.items()
                    for key,cut in native['cuts'].items())
        self.assertLess(worst[0], 2e-5, worst)

    def test_no_one_sided_fringe_on_either_tier(self):
        for (code,tier), (native,_) in self.levels.items():
            mates = {}
            for panel in native['panels']:
                f = np.array(panel['f']).reshape(-1,3)
                q = np.array(panel['uv'])[f]
                ab,ac = q[:,1]-q[:,0],q[:,2]-q[:,0]
                front = ab[:,0]*ac[:,1] > ab[:,1]*ac[:,0]
                reverse = np.empty(len(f),int)
                reverse[front] = np.flatnonzero(~front)
                reverse[~front] = np.flatnonzero(front)
                self.assertTrue(np.array_equal(np.array(panel['p'])[f],np.array(panel['p'])[f[reverse][:,[0,2,1]]]))
                mates[panel['name']] = reverse
            for key,cut in native['cuts'].items():
                self.assertEqual(len(cut['removed']),1,key)
                for panel,faces in cut['removed'].items():
                    self.assertTrue(faces,key)
                    self.assertEqual(set(faces),set(mates[panel][faces]),(key,tier,panel))


if __name__ == '__main__':
    unittest.main()
