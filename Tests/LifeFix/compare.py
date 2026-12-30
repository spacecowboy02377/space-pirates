"""Check isolated deltas, rerun the old experiment on private copies, and seal the evidence."""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import check as c


def load(name):
    return json.loads((c.OUT / (name+'.json')).read_bytes())


def experiment():
    # Distinguish the original candidate from the final resource implementation.
    with TemporaryDirectory(dir=c.OUT) as temp:
        work = Path(temp)
        files = c.snapshot(work, 'before', work)
        for path in c.OWNED + c.WIRING:
            private = work/path
            original = private.read_text(encoding='utf-8-sig')
            private.write_text(c.wiring(path, original, c.BASE/'candidate.diff'), encoding='utf-8')
        c.native.compile_cs(work, files, api=True)
        c.probe(work, files)
        def run(case): return c.native.run(['Probe.dll',c.ROOT,case,'3'],work,gate=True)
        owners = run('owners')
        trials = [run('cost') for _ in range(5)]
        assert all(t['clean'] and t['allocated']==trials[0]['allocated'] for t in trials)
        c.save(c.OUT/'experiment.json', {'candidateSha256':c.native.sha(c.BASE/'candidate.diff'),
               'owners':owners, 'allocationSamples':[t['allocated'] for t in trials]})
        print('Private original candidate:', owners['errors'], trials[0]['allocated'])


def verify():
    c.check_baseline()
    experiment()
    modes = ('before','owned','paired','unwired','bridge')
    signatures = {m:load(m+'/inputs') for m in modes}
    result = {'matchedInputs':len(json.loads((c.BASE/'inputs.json').read_bytes())),
              'changedProductionScripts':sorted(c.OWNED), 'privateOnly':sorted(c.WIRING), 'modes':{}}
    for a,b,expected in [('before','owned',c.OWNED), ('owned','paired',c.WIRING),
                         ('owned','unwired',c.WIRING), ('unwired','bridge',c.WIRING)]:
        assert signatures[a].keys() == signatures[b].keys()
        assert {k for k,v in signatures[a].items() if signatures[b][k]!=v} == set(expected)
    for name in c.OWNED: assert signatures['owned'][name]==c.native.sha(c.SRC/name)
    remain = 'fleet png crest stage wake berth finish livery swap rootFirst'.split()
    for m in modes:
        report = load(m+'/verification')
        assert report['inputsSha256']==c.native.sha(c.OUT/m/'inputs.json')
        assert report['baselineSha256']==c.native.sha(c.OUT/'before.zip')
        for name,digest in report['tests'].items():
            assert digest==c.native.sha((c.HERE if name.endswith(('.py','.cs')) else c.OUT)/name)
        expected = (set(c.native.CASES)-set(c.native.HEALTHY)) | {'owners','malformed'} if m=='before' else (
                   set(remain) if m in ('owned','unwired') else set())
        assert set(report['failures'])==expected and report['passed']==(not expected)
        assert set(report['cases'])==set(c.CASES)
        for case,row in report['cases'].items():
            assert row['clean']==load(m+'/'+case)['clean']==(case not in expected)
        for case,count in [('malformed',34),('owners',6)]:
            test = load(m+'/'+case)
            assert test['rejections']==len(test['details'])==count
            if m!='before': assert not any(d['left'] for d in test['details']) and not test['unowned']
        cost = load(m+'/cost')
        assert len(cost['samples'])==5 and all(s==cost['allocated'] for s in cost['samples'])
        result['modes'][m] = {'expectedFailures':sorted(expected), 'passedCases':len(c.CASES)-len(expected),
                              'allocatedBytes':cost['allocated'], 'receipt':c.native.sha(c.OUT/m/'verification.json')}
    legacy = load('legacy')
    assert len(legacy['byteIdentical'])==10
    assert all(c.native.sha(c.ROOT/path)==digest for path,digest in legacy['sources'].items())
    assert load('experiment')['owners']['errors']==['Berth enamel: 1 unowned']
    lines = (c.OUT/'integration.diff').read_text(encoding='utf-8').splitlines()
    for marker in ('--- a/', '+++ b/'):
        assert sorted(s for s in lines if s.startswith(marker)) == [marker+'Unity/Assets/Scripts/'+p for p in sorted(c.WIRING)]
    result['sha256'] = {f.name:c.native.sha(f) for f in [*sorted(c.HERE.glob('*.py')),c.HERE/'Owners.cs',
        c.OUT/'experiment.json',c.OUT/'legacy.json',c.OUT/'integration.diff',c.OUT/'test-boundaries.diff',
        c.OUT/'before.zip',c.OUT/'pre-wiring.zip',c.BASE/'candidate.diff',c.BASE/'inputs.json']}
    c.save(c.OUT/'verification.json',result)
    print('Verified controlled comparisons:', result['modes'])


if __name__ == '__main__': verify()
