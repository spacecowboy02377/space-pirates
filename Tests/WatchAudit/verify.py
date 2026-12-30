"""Verify paired WatchAudit evidence, including matching inputs and full case coverage."""
from collections import Counter
import json
from run import DEST, HERE, RULES, sha


def require(ok, label):
    if not ok:
        raise SystemExit(f'Invalid evidence: {label}')


def load(lane):
    details = json.loads((DEST / (lane + '.json')).read_bytes())
    raw = (DEST / (lane + '.jsonl')).read_bytes()
    require(sha(raw) == details['traceSHA256'] and details['identicalProcesses'] == 2, lane + ' replay')
    require(set(details['rules']) == set(RULES) and all(v['exit'] == 0 for v in details['rules'].values()), lane + ' suites')
    for name, digest in details['auditSHA256'].items():
        require(sha((HERE / name).read_bytes()) == digest, 'audit changed: ' + name)
    rows = [json.loads(line) for line in raw.splitlines()]
    by_case = {(r['test'], r['design'], r['crew']): r for r in rows}
    require(len(rows) == len(by_case) and all(r['error'] is None for r in rows), lane + ' errors/duplicates')
    require(Counter(r['status'] for r in rows) == details['totals'], lane + ' status count')
    for test, counts in details['cases'].items():
        expected = {(d, n) for d in (2, 5, 10, 24) for n in (range(3, 4) if test.startswith('pressure-control-') else range(3, 13))}
        require({(d, n) for t, d, n in by_case if t == test} == expected, test + ' matrix')
        require(Counter(by_case[test, d, n]['status'] for d, n in expected) == counts, test + ' statuses')
    print(lane, len(rows), details['totals'], 'regression suites', len(details['rules']))
    return details, by_case


def event(run, name):
    return next(e for e in run['trace'] if e['name'] == name)


def main():
    old, baseline = load('baseline')
    new, proposal = load('proposal')
    for key in ('sourceSHA256', 'auditSHA256', 'sdk'):
        require(old[key] == new[key], 'different ' + key)
    require(not old['privateChanges'] and set(new['privateChanges']) == {
        'Unity/Assets/Scripts/Simulation/' + s + '.cs' for s in ('Navigation', 'Watch')}, 'unexpected build overlay')
    require(baseline.keys() == proposal.keys(), 'different cases')
    require(all(v['status'] == 'pass' for v in proposal.values()), 'proposal did not pass')
    same = sum(r == proposal[k] for k, r in baseline.items())
    require(all(proposal[k] == r for k, r in baseline.items() if r['status'] == 'pass'), 'changed passing trace')
    print('identical passing traces', same, 'corrected', len(baseline) - same)
    for name in ('duel', 'pressure-walk', 'pressure-place', 'drive-relief'):
        cases = [k for k in baseline if k[0] == name and (name == 'duel' or k[2] == 3)]
        for label, sample in [('baseline', baseline), ('proposal', proposal)]:
            delays = [event(sample[k], 'dispatch')['data']['wait'] for k in cases]
            print(name, label, len(cases), 'dispatch ticks', sorted(set(delays)), 'seconds', sorted({round(v/30, 3) for v in delays}))
    for phase in ('walk', 'place'):
        for design in (2, 5, 10, 24):
            case = ('pressure-' + phase, design, 3)
            control = baseline['pressure-control-' + phase, design, 3]
            first = event(baseline[case], 'new leak')
            require(first == event(proposal[case], 'new leak'), 'proposal changed preconditions')
            other = event(control, 'new leak')
            fields = ('air', 'pressure', 'hull', 'ticks', 'lossAt')
            require(first['frame'] == other['frame'] and all(first['data'][x] == other['data'][x] for x in fields), 'unmatched pressure control')
            require(event(control, 'outcome')['data']['mode'] == 'Sailing', 'control failed')
            require(event(baseline[case], 'outcome')['data']['mode'] == 'Suffocated', 'pressure failure not reproduced')
            require(event(proposal[case], 'outcome')['data']['mode'] == 'Sailing', 'proposal did not rescue ship')
    print('matched pressure controls and outcomes; all checks passed')


if __name__ == '__main__':
    main()
