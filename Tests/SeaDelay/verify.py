"""Compare full stock/candidate/repeat receipts, actions, timing, trial rows and replay logs."""
import argparse
from collections import Counter
import copy
import json
from pathlib import Path

from stats import OUT, load, summary, GAPS

GUARDS=('VersionGate','TriggerGuard','AuthorityShift','MountLock','StationRace')
EXPIRY='Shot expired • check the station and press again'
OLD='Face that gun port toward a visible enemy within 510 m'


def compare_inputs(a,b,c):
    assert not a['candidate'] and b['candidate'] and c['candidate']
    for m in (a,b,c):
        assert m['exits']=={'SeaDelay':int(not m['candidate']),**{name:0 for name in GUARDS}},m['exits']
        assert set(m['files'])=={name+'.log' for name in m['exits']}|{'events.jsonl','trials.jsonl'}
    assert a['source']=={k:v for k,v in b['source'].items() if k!='Tests/SeaDelay/candidate.patch'}
    assert a['compiled']=={Path(k).name:v for k,v in a['source'].items() if k.startswith('Unity/')}
    assert a['compiled'].keys()==b['compiled'].keys()
    diff=sorted(k for k in a['compiled'] if a['compiled'][k]!=b['compiled'][k])
    assert diff==['Explain.cs','GameSession.cs'],diff
    for name in GUARDS:
        assert a['files'][name+'.log']==b['files'][name+'.log'],name
    assert b==c,'candidate replay manifest differs'
    return diff


def compare_rows(old,new):
    result=Counter()
    for a,b in zip(old,new,strict=True):
        x=copy.deepcopy(a)
        for weapon in ('Cannon','Lance'):
            key=weapon+'FalseReady'
            result['settledShots']+=1
            result['settledFlashes']+=int(x['times'][key]>0)
            x['times'][key]=0
        for c in [*x['chords'],x['onCue']]:
            if c['refused']:
                result['expired']+=1
                result['beforeDenial']+=int(c['early']>0)
                result['alsoExpiredOnFirstRetry']+=int(c['retryAge']>9)
                assert not c['published'] and c['notice']==c['afterRetry']==OLD
                c['notice']=EXPIRY
                c['afterRetry']=''
            elif c['gap']>=0:
                result['acceptedFixedGap']+=1
                result['fixedGapFlashes']+=int(c['early']>0)
            else:
                result['acceptedOnCue']+=1
                result['cueFlashes']+=int(c['early']>0)
            c['early']=0
        assert x==b,(a['rtt'],a['spread'],a['phase'],[k for k in x if x[k]!=b[k]])
    assert result['settledFlashes']>0 and result['expired']>0 and result['fixedGapFlashes']>0
    assert result['settledShots']==2*len(old) and result['acceptedOnCue']==len(old)
    assert result['acceptedFixedGap']+result['expired']==len(old)*len(GAPS)
    return dict(result)


def traces(label):
    with (OUT/label/'events.jsonl').open(encoding='utf-8') as f:
        for line in f:
            yield json.loads(line)


def compare_events(labels,old):
    count=Counter()
    expected=[(x['rtt'],x['spread'],x['phase'],x['seed'],gap) for x in old for gap in (*GAPS,-1,None)]
    observed=[]
    for a,b in zip(traces(labels[0]),traces(labels[1]),strict=True):
        count['sessions']+=1
        if 'spread' in a:
            observed.append(tuple(a.get(k) for k in ('rtt','spread','phase','seed','gap')))
        elif a.get('edge') or a.get('swap'):
            count['reloadOrPostChange']+=1
        else:
            assert a['witness']
            count['witness']+=1
            for row,want in [(a,['Pending','Lance Ready','Lance Ready','Lance 18.0 s']),
                             (b,['Pending','Pending','Pending','Lance 18.0 s'])]:
                ui=[e for e in row['Trace'] if e['tag']=='UI']
                assert [e['detail']['readiness'] for e in ui]==want
                assert [e['detail']['seen'] for e in ui]==[6,9,12,15]
                assert [e['u'] for e in ui]==[1100,1200,1500,1800]
                assert [e['u'] for e in row['Trace'] if e['tag']=='Run']==[1365]
        for before,after in zip(a['Trace'],b['Trace'],strict=True):
            tag=before['tag']
            count['events']+=1
            if tag=='Run':
                count['orders']+=1
            if tag=='Denied' and before['detail']['Notice']==OLD and after['detail']['Notice']==EXPIRY:
                before['detail']['Notice']=EXPIRY
                count['expiryLabelsIncludingRetries']+=1
            if tag in ('CannonUI','LanceUI','UI') and before['detail']['readiness']!=after['detail']['readiness']:
                assert before['detail']['readiness'] in ('Ready','Lance Ready')
                assert after['detail']['readiness']=='Pending' and not after['detail'].get('confirmed',False)
                before['detail']['readiness']='Pending'
                count['changedPreReceiptReadouts']+=1
        assert a==b,('trace changed',count['sessions'])
    assert expected==observed and count['witness']==1 and count['reloadOrPostChange']==6
    return dict(count)


def recaps(data):
    return {
        'paths':{k:sum(x[k] for x in data) for k in ('Frames','Up','Down','Clamps')},
        'rosterFirst':sum(x['times']['CrewRow']<x['times']['ReefPlayable'] for x in data),
        'fireAges':dict(sorted(Counter(c['fireAge'] for x in data for c in x['chords']).items())),
        'cueAges':dict(sorted(Counter(x['onCue']['fireAge'] for x in data).items())),
        'summary':summary(data),
    }


def main():
    if not __debug__:
        raise SystemExit('Python assertions must be enabled')
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('labels',nargs=3,metavar='LABEL',help='stock candidate repeat')
    ap.add_argument('--archive',action='store_true',help='check receipts without requiring live game files to match')
    ap.add_argument('--out',help='save the report with this new simple filename stem in Evidence/SeaDelay')
    opts=ap.parse_args()
    assert len(set(opts.labels))==3
    (old,a),(new,b),(again,c)=[load(k,not opts.archive) for k in opts.labels]
    diff=compare_inputs(a,b,c)
    assert new==again
    delta=compare_rows(old,new)
    checks=compare_events(opts.labels,old)
    assert checks['expiryLabelsIncludingRetries']==delta['expired']+delta['alsoExpiredOnFirstRetry']
    report=dict(labels=opts.labels,liveSourcesVerified=not opts.archive,privateDelta=diff,stockOnlyFailures=delta,
                compared=checks,guardLogsUnchanged=GUARDS,identicalReplay=sorted(b['files']),
                matchingTimingAndDisposition=True,stock=recaps(old),candidate=recaps(new))
    if opts.out:
        assert opts.out.replace('-','').replace('_','').isalnum()
        with (OUT/(opts.out+'.json')).open('x',encoding='utf-8',newline='\n') as f:
            json.dump(report,f,indent=2);f.write('\n')
    print('PASS',len(old),'voyages per run; all timings and decisions unchanged; private source delta:',diff)
    print('Stock-only UI findings and sample counts:',delta)
    print('Events cross-checked:',checks)
    print('Five unchanged guard logs; repeat reproduced every measured log byte for byte.')


if __name__=='__main__':
    main()
