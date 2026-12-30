"""Flight 04.5: replay the paired Eclipse, deck watch and boarding visibility receipts."""
from copy import deepcopy
from itertools import product
import json
from math import dist
from pathlib import Path


E = Path(__file__).resolve().parents[2]/'Evidence'
R = E/'Release045/Source/Build 04.5/Evidence/Deck'
N = E/'Sextant/CutNativeB'
SHIPS = ('02', '05', '10', '24')
ON_DECK = ('cross', 'helm', 'defend', 'board', 'deck')
IN_CABIN = ('below', 'cabin')
CONTESTED = ON_DECK + IN_CABIN
STATES = CONTESTED + ('before', 'clear', 'home', 'standdown', 'watch')
LAP = ('port', 'dusk', 'night', 'deck', 'cabin', 'dawn', 'return')
SIZES = ((800, 520), (960, 600), (1280, 720), (1920, 1080))


def read(name):
    return json.loads((R/name).read_bytes())


def names(states):
    return {f'{ship}-{case}' for ship,case in product(SHIPS, states)}


def unique(rows, expected, key):
    by_key = {key(row):row for row in rows}
    assert len(rows) == len(by_key) and by_key.keys() == expected
    return by_key


def frames(name, states, quality='q'):
    data = read(name)
    assert not data['errors']
    if quality == 'q':
        assert data['glasses'] == data['lamps'] == 10
    return unique(data['captures'], set(product(names(states), range(3))),
                  lambda r: (r['name'],r[quality])).values()


def light(r):
    state = r['name'][3:]
    size = r['size']
    assert size == 1280*720 and r['repeated'] < size*.0005
    if state in ('port','return'):
        assert r['changed'] <= (0 if r['quality'] else size*.0005)
        return
    if state in ('night','deck','cabin'):
        assert r['zeroDiff'] == 0
    if state == 'night':
        assert r['shadow'] > size*.001
    assert r['shadow'] > 5*max(1,r['lighter'],r['repeated'])


def crew(r):
    state = r['name'][3:]
    assert r['deckCount'] == (10 if state in ON_DECK else 0)
    assert r['cabinCount'] == (4 if state in IN_CABIN else 0)
    if state in CONTESTED:
        assert r['actors'] == r['onScreen'] == 24
    if state in ('board','deck'):
        assert r['unstable'] < 460 and r['exposed'] > 2000
        assert r['raised'] > .05*r['exposed'] and r['delta'] > .5


def night(r):
    assert r['noise'] < .0005*r['pixels'] and r['darker'] < .001*r['pixels']
    assert r['brighter'] > .10*r['pixels'] and r['gain'] > 4 and r['raised'] > .35*r['near']
    assert r['clip'] < .01*r['brighter']


def marker(r):
    if r['name'][3:] not in CONTESTED:
        assert not r['bars']
        return
    assert r['present'] and r['foe'] and not r['hits']
    if 'id' in r:
        assert r['ink'] > 65
    bars = sorted(r['bars'], key=lambda bar:-bar[2])
    assert [round(bar[2]) for bar in bars] == [15,11,7,3]
    tip = (bars[-1][0]+1.5, bars[-1][1]+1)
    assert min(dist(tip,r[k]) for k in ('head','foot')) < 9


def sight(r):
    assert (r['w'],r['h']) == (960,540)
    for who,station in [('own','defend'),('target','cross')]:
        mask = r[who]
        assert mask['full'] > 0 and mask['vessel'] >= .95*mask['full']
        assert mask['crowded'] >= .50*mask['full']
        if r['name'][3:] == station:
            assert mask['vessel'] == mask['full']


def reject(check, case, field, value):
    changed = deepcopy(case)
    obj = changed
    for key in field[:-1]:
        obj = obj[key]
    obj[field[-1]] = value
    try:
        check(changed)
    except AssertionError:
        return
    raise AssertionError(f'Accepted invalid {case["name"]}: {field}')


def verify():
    assert (R/'Crew.json').read_bytes() == (N/'session.json').read_bytes() == (E/'Binnacle/DayB.json').read_bytes()
    assert (R/'Lap.json').read_bytes() == (E/'Umbra/frames.json').read_bytes()
    assert set(read('Crew.json')) == names(STATES) and set(read('Lap.json')) == names(LAP)
    for f in ('draw.json','sight.json','twins.json'):
        assert (R/'Watch'/f).read_bytes() == (E/'Sextant/TwinsB'/f).read_bytes(), f
    transit = frames('Transit/metrics.json', LAP, 'quality')
    party = frames('Raid/party.json', STATES)
    darkness = frames('Night/data.json', ('deck',))
    for check, samples in ((light,transit),(crew,party),(night,darkness)):
        for sample in samples:
            check(sample)
    print(f'PASS {len(transit)} solar occlusion pairs, {len(party)} crew frames and {len(darkness)} night pairs')
    watch = read('Watch/draw.json')
    assert not watch['errors']
    rows = [json.loads(line) for line in (N/'draw.jsonl').read_bytes().splitlines()]
    sizes = set(product(names(STATES),SIZES))
    def key(r):
        return r['name'],(r['width'],r['height'])
    web = unique(watch['draw'], sizes, key)
    native = unique(rows, sizes, key)
    for k,r in web.items():
        other = native[k]
        assert (r['id'],r['foe']) == (other['Id'],other['foe'])
        marker(r)
        marker(other)
    marked = sum(bool(r['bars']) for r in rows)
    assert marked == 112
    depths = unique(read('Watch/sight.json'), names(CONTESTED), lambda r:r['name'])
    for name,r in depths.items():
        ref = web[name,(1280,720)]
        assert (r['own']['id'],r['target']['id']) == (ref['id'],ref['foe'])
        sight(r)
    twins = unique(read('Watch/twins.json'), set(SHIPS), lambda r:r['key'])
    assert [twins[k]['open'] for k in SHIPS] == [26938,25274,29358,27114]
    assert all(t['closed'] > t['open'] > t['distant'] > 0 for t in twins.values())
    print(f'PASS {len(rows)} paired HUD views, {marked} marks each, {len(depths)} paired masks, four independent ship clones')
    reject(sight,depths['02-defend'],['own','vessel'],0)
    reject(sight,depths['24-cross'],['target','crowded'],0)
    reject(marker,web['10-cross',(800,520)],['bars'],[])
    reject(crew,next(r for r in party if r['name']=='05-cabin'),['deckCount'],10)
    reject(light,next(r for r in transit if r['name']=='24-night'),['zeroDiff'],1)
    reject(night,next(iter(darkness)),['raised'],0)
    print('PASS rejected six observation faults. Flight WebGL + managed Unity layout, not Unity GPU evidence.')


if __name__ == '__main__':
    if not __debug__:
        raise SystemExit('Do not disable assertions')
    verify()
