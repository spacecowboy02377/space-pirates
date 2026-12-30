"""Verify the preserved red run, unrestricted legacy replay and current-rule watch matrix."""
from collections import Counter
import json
from check import AUDIT, DEST, GUARDS, ROOT, bound_fleet, sha


def need(ok, why):
    if not ok:
        raise SystemExit('Invalid watch evidence: ' + why)


def trace(path, digest):
    data = path.read_bytes()
    need(sha(data) == digest, str(path))
    rows = [json.loads(line) for line in data.splitlines()]
    cases = {(r['test'], r['design'], r['crew']): r for r in rows}
    need(len(cases) == len(rows) and cases, 'empty/duplicate cases')
    print(path.parent.name, path.stem, len(cases), dict(Counter(r['status'] for r in rows)))
    return cases


def event(case, name):
    return next(e for e in case['trace'] if e['name'] == name)


def main():
    before = json.loads((DEST / 'before/baseline.json').read_bytes())
    old = trace(DEST / 'before/baseline.jsonl', before['traceSHA256'])
    need(not before['privateChanges'] and before['identicalProcesses'] == 2, 'red run was not unmodified')
    need(sha((ROOT / 'Evidence/WatchAudit/baseline.jsonl').read_bytes()) == before['traceSHA256'],
         'red run did not reproduce the historical trace')
    for name, digest in before['auditSHA256'].items():
        need(sha((AUDIT / name).read_bytes()) == digest, 'original audit changed: ' + name)
    reports = {key: json.loads((DEST / key / 'results.json').read_bytes()) for key in ('after', 'legacy')}
    after, legacy = reports['after'], reports['legacy']
    for report in reports.values():
        need(report['sdk'] == before['sdk'] and report['identicalProcesses'] == 2, 'SDK or replay')
    need(legacy['inputs'].items() <= after['inputs'].items(), 'legacy and current builds diverged')
    for path, digest in after['inputs'].items():
        if path.startswith('Tests/WatchFix/') or path in ('Unity/Assets/Scripts/Simulation/Navigation.cs',
                                                         'Unity/Assets/Scripts/Simulation/Watch.cs'):
            need(sha((ROOT / path).read_bytes()) == digest, 'current file changed: ' + path)
    raw = trace(DEST / 'legacy/WatchAudit.jsonl', legacy['WatchAudit']['sha256'])
    same = trace(DEST / 'after/WatchAudit.jsonl', after['WatchAudit']['sha256'])
    extra = trace(DEST / 'after/WatchFix.jsonl', after['WatchFix']['sha256'])
    need(old.keys() == raw.keys() and len(old) == 688, 'legacy matrix')
    need(legacy['WatchAudit']['exit'] == 1, 'expected unmodified operator-reload conflict')
    need(sha(bound_fleet())==after['boundFleetSHA256'] and 'boundFleetSHA256' not in legacy, 'test selector')
    need(same.keys()=={k for k in raw if k[0]!='battery'}, 'missing non-battery case')
    appointment = {'fleet-bot','fleet-human','focus-bot','focus-human','focus-disabled'}
    for k in same:
        if raw[k] == same[k]:
            continue
        r = raw[k]
        need(k[0] in appointment and r['status']=='error' and not r['failures'] and
             r['error'].endswith(' unavailable panel order appoint'), 'unexpected legacy divergence: ' + str(k))
    need(all(r['status'] == 'pass' for r in [*same.values(), *extra.values()]), 'new run not green')
    need(all(after[s]['exit'] == 0 for s in ('WatchAudit', 'WatchFix')), 'current exit')
    for k in old.keys() - same.keys():
        r = raw[k]
        need(r['status']=='error' and r['error'].startswith('t=42 2: fire ') and not r['failures'], 'unexpected legacy error')
        adjusted = extra['hot-battery', k[1], k[2]]
        need(event(adjusted,'fired') == event(r,'fired') and event(adjusted,'held hot seat')['frame']==42 and
             event(adjusted,'human shot')['frame']==114, 'battery handoff or deadline changed')
    edges = {'mixed-plates', 'two-leaks', 'covered-drive', 'split-drive', 'overlap-standby',
             'critical-plates', 'drift-retask', 'drift-human'}
    expected = {(test,d,3) for test in edges for d in (2,5,10,24)}
    expected |= {('hot-battery',d,n) for test,d,n in old if test=='battery'}
    need(extra.keys()==expected, 'additional watch coverage')
    corrected = {k for k,r in old.items() if r['status']=='fail'}
    preserved = {k for k in same if same[k]==old[k]}
    need(len(corrected)==172 and len(preserved)==476 and corrected == same.keys()-preserved,
         'changed prior pass or missed red case')
    print('corrected', len(corrected), 'identical prior passes', len(preserved), 'current total', len(same)+len(extra))
    for key in corrected:
        test = key[0]
        if test.startswith('recall-'):
            was, now = (event(run[key],'standby')['data'] for run in (old,same))
            need(not was['free'] and not was['actionable'] and now['free'] and now['actionable'], 'standby handoff')
        if test.startswith('focus-'):
            was, now = (event(run[key],'escort bolt')['data'] for run in (old,same))
            need(was['target']==now['target'] and was['zone']=='Hull' and now['zone']=='ForeSail', 'escort bolt')
            need(event(old[key],'after hold')['data']['postHold']==int(test=='focus-disabled') and
                 event(same[key],'after hold')['data']['postHold']==0, 'cease-fire')
    print('fixed by order', dict(sorted(Counter(k[0] for k in corrected).items())))
    for test in ('pressure-walk','pressure-place','drive-relief'):
        keys = sorted(k for k in corrected if k[0]==test)
        for label,data in [('before',old), ('after',same)]:
            waits = sorted({event(data[k],'dispatch')['data']['wait'] for k in keys})
            print(test, label, 'dispatch ticks', waits)
        if test.startswith('pressure-'):
            for key in keys:
                need(event(old[key],'new leak')==event(same[key],'new leak'), 'changed air or hazard')
                need(event(old[key],'outcome')['data']['mode']=='Suffocated' and
                     event(same[key],'outcome')['data']['mode']=='Sailing', 'pressure outcome')
    need(set(after['rules'])==set(GUARDS) and all(v['exit']==0 for v in after['rules'].values()), 'adjacent rules')
    handovers = {s for s in after['rules']['HandoverFix']['log'] if s.startswith('PASS ')}
    need(len(handovers)>=15, 'handover coverage')
    print('PASS', len(GUARDS), 'guard suites; handover cases', len(handovers))


if __name__ == '__main__':
    main()
