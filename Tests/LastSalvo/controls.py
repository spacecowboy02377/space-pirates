"""Negative controls against the recorded battle, in memory. No browser or ZIP extraction."""
from copy import deepcopy
import json
import unittest

from check import action
from detail import TAKE, TRACE_SHA, digest


class BadLog(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path=TAKE/'take.json'
        assert digest(path)==TRACE_SHA
        cls.original=json.loads(path.read_bytes())
        action(cls.original)

    def setUp(self):
        self.take=deepcopy(self.original)
        self.own=self.take['world'][0]['ship']

    def reject(self):
        with self.assertRaises((AssertionError,ValueError,StopIteration)):
            action(self.take)

    def test_pressed_trigger_required(self):
        self.take['inputs']=[s for s in self.take['inputs'] if s['action']!='down Space']
        self.reject()

    def test_not_just_a_hull_wound(self):
        for s in self.take['world']:
            s['wounds']=[b for b in s['wounds'] if b[1]!=5]
        self.reject()

    def test_same_crew_is_not_same_shooter(self):
        next(e for e in self.take['events'] if e['kind']=='missile' and e['ship']==self.own)['who']=-1
        self.reject()

    def test_no_missile_from_the_helm(self):
        for s in self.take['world']:
            if s['ammo']==66:
                s['station']='Helm'
        self.reject()

    def test_disabled_does_not_prove_split(self):
        self.take['events']=[e for e in self.take['events'] if e['kind']!='explosion']
        self.reject()

    def test_early_salvage(self):
        next(e for e in self.take['events'] if e['ship']==self.own and e['kind']=='ore')['frame']-=120
        self.reject()

    def test_no_free_ammunition(self):
        for s in self.take['world']:
            s['ammo']=max(67,s['ammo'])
        self.reject()

    def test_broken_clock(self):
        self.take['world'][-1]['t']+=240
        self.reject()

    def test_lock_must_stay_on_target_until_impact(self):
        next(s for s in self.take['world'] if s['mode']==1)['lock']+=1
        self.reject()

    def test_clip_cannot_end_at_explosion(self):
        self.take['world']=[s for s in self.take['world'] if s['mode']!=3]
        self.reject()


if __name__=='__main__':
    if not __debug__:
        raise SystemExit('Use normal Python with checks enabled')
    unittest.main()
