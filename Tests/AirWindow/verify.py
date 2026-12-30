"""Recheck the saved private comparison and print a small index. No game or browser needed."""
from pathlib import Path
from hashlib import sha256
import json
import re

here = Path(__file__).resolve().parent
base = here.parents[1]/'Evidence/AirWindow'
read = lambda path: json.loads(path.read_bytes())
sha = lambda path: sha256(path.read_bytes()).hexdigest()
patch_sha = sha256((here/'air.patch').read_bytes().replace(b'\r\n',b'\n')).hexdigest()
audit = {name:read(base/name/'audit.json') for name in ('baseline','candidate','working','roster-only','combined')}
report = {'patch':patch_sha, 'managed':{},'browser':{}}
for name, run in audit.items():
    directory=base/name
    assert not run['changedDuringRun'] and not run['managed']['risks']
    assert run['levels']==sha(directory/'levels.json')
    assert run['levels']==audit['baseline']['levels']
    assert all(sha(directory/file)==digest for file,digest in run['frames'].items())
    log=(directory/'probe.log').read_text('utf-8-sig')
    total,failed=map(int,re.search(r'AirWindow: (\d+) assertions, (\d+) failures',log).groups())
    assert failed==sum(map(int,re.findall(r'^FAIL x(\d+)',log,flags=re.M)))
    control=name in ('baseline','roster-only')
    assert run['exit']==int(control) and (failed>0)==control
    if not control:assert run['patch']==patch_sha
    for suite in ('RepairRoute, Triage and Session/DeckChecks','FirstWatchChecks','BridgeDeck','GunneryTests'):
        assert 'PASS '+suite in log
    report['managed'][name]=dict(assertions=total,failed=failed,exit=run['exit'],frames=len(run['frames']),**run['managed'])

for name,other in [('candidate','baseline'),('combined','roster-only')]:
    paired=audit[other];run=audit[name];directory=base/name
    assert paired['inputs']==run['inputs'] and paired.get('roster')==run.get('roster')
    assert set(paired['frames'])==set(run['frames'])
    changes=sorted(p for p,digest in paired['compiled'].items() if digest!=run['compiled'][p])
    assert changes==['Unity/Assets/Scripts/Session/'+s+'.cs' for s in ['Instruments','Panels','Telemetry','Triage']]
    browser=read(directory/'browser.json')
    assert browser['pass'] and browser['before']==other and browser['patch']==patch_sha
    assert not browser['errors'] and not browser['webgl']['lost']
    assert sorted(browser['paired'])==sorted(path.split('.')[0] for path in run['frames'])
    assert (directory/'first-watch.png').is_file()
    assert all(sha(directory/file)==digest for file,digest in browser['screens'].items())
    names=set(browser['paired']);diff=[]
    for size in (800,1280):
        visible={row['name'] for row in browser['samples'] if row['width']==size and not row['problems']}
        assert names<=visible
    for file in run['frames']:
        a=read(directory/file);b=read(base/other/file)
        assert a['world']==b['world']
        fields=[k for k,v in a['ui'].items() if v!=b['ui'][k]]
        assert set(fields)<={'advice','warning','items'}
        for current,previous in zip(a['ui']['items'],b['ui']['items'],strict=True):
            assert current==previous or (not current['key'] and not previous['key'] and current['tone']==previous['tone'])
        if fields:diff.append(file.split('.')[0])
    report['browser'][name]=dict(paired=len(names),sameWorld=True,changedReadouts=diff,chrome=browser['chrome'],
            files=len(browser['files']),renders=len(browser['samples']),screens=len(browser['screens']),
            checks=browser['alarms']['cases'], levels=browser['alarms']['packets'], sourceChanges=changes,
            flight=browser['files']['flight.js'], sheet=sha(directory/'first-watch.png'))
    print(name,len(names),'paired worlds;',len(diff),'changed readouts;',len(browser['samples']),'renders;',len(browser['screens']),'screens')
report['roster']=audit['combined']['roster']
report['afterRoster']=sha(base/'combined/air-after-roster.patch')
assert report['afterRoster']==audit['combined']['afterRoster']
report['workingTreeDrift']=audit['candidate']['workingTreeDrift']
report['workingReplayIdentical']=all(audit['working'][k]==audit['candidate'][k] for k in ('compiled','frames','levels','managed'))
assert report['workingReplayIdentical']
report['testFiles']={p.name:sha(p) for p in sorted(here.iterdir()) if p.suffix in ('.cs','.mjs','.py','.patch')}
(base/'verified.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
print('Verified control failures, candidate suites, packet integrity, current-copy parity and both screenshot sets.')
