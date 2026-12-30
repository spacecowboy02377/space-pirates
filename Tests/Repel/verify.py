"""Check the recorded red/green comparison. This is not a demand that future rules stay red."""
from collections import Counter
import json
import re

from run import HERE, OBJ, EVIDENCE, PATCH, SUITES, digest, inputs


def report(lane, suite):
    return (EVIDENCE / lane / (suite + '.txt')).read_text(encoding='utf-8').splitlines()


def metadata(lane):
    info = json.loads((EVIDENCE / lane / 'inputs.json').read_text(encoding='utf-8'))
    assert info['sdk'].startswith('8.')
    assert {p.name: digest(p) for p in sorted(HERE.glob('*.cs'))} == info['tests']
    tree = OBJ / lane / 'Simulation'
    if tree.is_dir():
        actual = {'Simulation/' + p.name: digest(p) for p in tree.glob('*.cs')}
        expected = {k: v for k, v in info['frozen'].items() if k.startswith('Simulation/')}
        expected['Simulation/Watch.cs'] = info['watch']
        assert actual == expected, (lane, 'unexpected source change')
    return info


def cases(lane, expected_exit):
    lines = report(lane, 'Repel')
    assert lines[0].startswith(f'Exit {expected_exit} ') and 'identical replay x2' in lines[0]
    rows = {(int(x[1]), x[2].rstrip(':')): line for line in lines[1:-1] if (x := line.split())}
    assert len(rows) == len(lines)-2 == 144
    assert Counter(hull for hull, _ in rows) == {2: 36, 5: 36, 10: 36, 24: 36}
    bad = [k for k, v in rows.items() if v.startswith('FAIL ')]
    assert len(bad) == (128 if expected_exit else 0)
    assert lines[-1] == f'{len(rows)-len(bad)}/{len(rows)} passed, {len(bad)} policy failures, 0 setup/invariant errors'
    return rows


def siblings(a, b):
    for suite in SUITES:
        left, right = report(a, suite), report(b, suite)
        assert left[0].startswith('Exit 0 '), (a, suite)
        if suite == 'BoardBalance':
            assert left[-1] == '31/31 passed' and right[-1] == '29/31 passed'
            assert {s.split()[1] for s in right if s.startswith('FAIL ')} == {'watch-hand:', 'watch-yield:'}
            def controls(lines):
                return [s for s in lines[1:-1] if ' watch-' not in s]
            assert len(controls(left)) == 28 and controls(left) == controls(right)
        elif suite == 'Trials':
            assert sum(s.startswith('Drive drill ') for s in right) == 4
            assert '108000 ticks' in right[-1] and '60 game minutes' in right[-1]
            assert [s.split('wall ')[0] for s in left] == [s.split('wall ')[0] for s in right]
        else:
            assert left == right, (suite, a, b)
            assert sum(s.startswith('PASS ') for s in right) == {'FirstWatch':14, 'SimulationTests':31, 'SessionTests':18}[suite]


def check(a, b):
    stock, applied = metadata(a), metadata(b)
    assert stock['frozen'] == applied['frozen'] and stock['tests'] == applied['tests']
    assert stock['watch'] == stock['frozen']['Simulation/Watch.cs'] != applied['watch']
    assert stock['patch'] is None and applied['patch'] == digest(PATCH)
    if (OBJ / a).is_dir():
        assert inputs(OBJ / a) == stock['frozen']
    old, new = cases(a, 1), cases(b, 0)
    assert old.keys() == new.keys()
    cross = [k for k in old if k[1] in ('hand', 'from-05', 'from-10', 'from-24')]
    assert len(cross) == 16
    assert all(('captured for 105 with 0 strikes' in old[k]) == (k[0] in (5,24)) for k in cross)
    assert all('Drifting +63t' in new[k] and '+45:D0>3 cutlass@3.07' in new[k] for k in cross)
    assert not any('captured for 105 with 0 strikes' in v for v in new.values())
    for d in (2,5,10,24):
        assert old[d,'anchor'] == new[d,'anchor']
        assert 'ammo=70 flares=6' in new[d,'empty']
        assert 'appointed +160' in new[d,'solo65'] and 'appointed +205' in new[d,'solo-raid']
        assert 'appointed +160' in new[d,'tempo']
    siblings(a, b)
    for label, ledger in ((a, old),(b, new)):
        grid = ''.join(pattern for (_, key), value in ledger.items() if key=='tempo'
                       for pattern in re.findall(r'\d+t=([PR]{5})', value))
        assert len(grid) == 60
        print(f"{label}: {sum(v.startswith('PASS ') for v in ledger.values())}/{len(ledger)} policy cases; "
              f"{sum('captured' in ledger[k] for k in cross)}/16 passive deckhand captures; "
              f"{grid.count('P')}/{len(grid)} stationary tempo prizes")
    return old, new


if __name__ == '__main__':
    assert check('frozen','proposal') == check('joint','combined'), 'joint replay differed'
    print('Both pairs matched. Only Watch.cs changed per pair; unchanged sibling suites except the two obsolete BoardBalance expectations.')
