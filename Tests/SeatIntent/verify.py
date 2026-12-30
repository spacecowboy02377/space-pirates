"""Check all replay reports against the untouched guest assertions and summarize the handoff."""
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence/SeatIntent'


def report(name):
    parity = json.loads((OUT / f'{name}-parity.json').read_bytes())
    raw_path = OUT / '.lab' / ('red' if name == 'base' else name) / 'Evidence/KeyParity/results.json'
    if raw_path.is_file():
        assert sha256(raw_path.read_bytes()).hexdigest() == parity['sha256'], name
    suite = (OUT / f'{name}-SeatIntent.log').read_text(encoding='utf8')
    sessions = (OUT / f'{name}-Session.log').read_text(encoding='utf8')
    successes, cases, checks, failures = map(int, re.search(r'(\d+)/(\d+) cases passed, (\d+) checks, (\d+) failures', suite).groups())
    assert cases == successes + failures and suite.count('PASS ') == successes and suite.count('FAIL ') == failures
    assert sessions.count('PASS ') == 18 and 'FAIL' not in sessions
    guests = parity['guests']
    assert len(guests) == len(set(c['id'] for c in guests)) == 13
    assert sum(len(c['checks']) for c in guests) == 28
    errors = parity['guestFailures']
    assert all(isinstance(f['unity'], bool) and isinstance(f['web'], bool) for f in errors)
    assert Counter((f['id'], f['what']) for f in errors) == Counter((c['id'], label) for c in guests for label, ok in c['checks'] if not ok)
    before = [c for c in guests if c['id'].endswith('-before-ack')]
    assert len(before) == 6 and all(c['checks'][0][1] for c in before)
    native_bad = {f['id'] for f in errors if not f['unity']}
    paired_bad = {c['id'] for c in guests if not c['paired'] or not all(ok for _, ok in c['checks'])}
    assert len(parity['failures']) == parity['summary']['failed']
    assert parity['guestLiftAdapter'] == (name in ('paired', 'repeat'))
    if name == 'base':
        assert len(native_bad) == 7 and all(c['id'] in native_bad for c in before) and failures
    else:
        assert failures == 0 and not native_bad
        for c in before:
            edge = c['actions'][-1]['native']
            assert edge['frame'] == 0 and edge['room'] != edge['viewDeck'] and not edge['focus'], (c['id'], edge)
        if name == 'candidate':
            assert paired_bad <= {'guest.captain-hatch-before-ack'}
        else:
            assert not paired_bad and not parity['summary']['divergentWorlds']
    result = dict(directPassed=successes, directCases=cases, directChecks=checks, sessionPassed=sessions.count('PASS '),
        guestLiftAdapter=parity['guestLiftAdapter'], nativeGuestsPassed=len(guests)-len(native_bad),
        nativeBeforeAckPassed=sum(c['id'] not in native_bad for c in before), pairedGuestsPassed=len(guests)-len(paired_bad),
        pairedGuestChecksPassed=28-len(errors), pairedGuestFailures=sorted(paired_bad),
        allCases=parity['summary']['cases'], allChecks=parity['summary']['checks'], allFailures=parity['summary']['failed'],
        differingWorlds=parity['summary']['divergentWorlds'], fullResultsSHA256=parity['sha256'])
    return result, Counter((case, label) for case, label in parity['failures'] if not case.startswith('guest.'))


def main():
    summary = {}
    for name in ('base', 'candidate', 'paired', 'repeat'):
        summary[name], unrelated = report(name)
        if name == 'base':
            baseline = unrelated
        else:
            assert not unrelated - baseline, unrelated - baseline
    for suffix in ('-SeatIntent.log', '-Session.log', '-parity.json'):
        assert (OUT / ('paired' + suffix)).read_bytes() == (OUT / ('repeat' + suffix)).read_bytes(), suffix
    assert summary['paired'] == summary['repeat']
    assert (OUT / 'candidate-SeatIntent.log').read_bytes() == (OUT / 'paired-SeatIntent.log').read_bytes()
    summary['unchangedNonGuestFailures'] = list(unrelated.elements())
    summary['sha256'] = {p.name: sha256(p.read_bytes()).hexdigest() for p in
        [OUT / 'inputs.json', *(HERE / s for s in ['candidate.patch', 'Probe.cs', 'Races.cs', 'run.py', 'verify.py'])]}
    text = json.dumps(summary, indent=2, ensure_ascii=False)
    (OUT / 'summary.json').write_text(text + '\n', encoding='utf8', newline='\n')
    print(text)


if __name__ == '__main__':
    main()
