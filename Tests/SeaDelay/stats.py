"""Validate receipts and print independent per-profile timing and action summaries."""
import argparse
import collections
import hashlib
import json
import math
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Evidence/SeaDelay'
PROFILES=[(rtt,j) for rtt,spread in [(60,8),(120,15),(200,25)] for j in (0,spread)]
GAPS=[0,50,100,150,200,250,350]


def load(label,verify=True):
    assert label.replace('-', '').replace('_', '').isalnum()
    path=OUT/label
    manifest=json.loads((path/'manifest.json').read_text(encoding='utf-8'))
    assert manifest['unchanged'] and not manifest['smoke']
    for name,h in manifest['files'].items():
        assert hashlib.sha256((path/name).read_bytes()).hexdigest()==h, name
    if verify:
        for name,h in manifest['source'].items():
            assert hashlib.sha256((ROOT/name).read_bytes()).hexdigest()==h, name
    with (path/'trials.jsonl').open(encoding='utf-8') as f:
        data=[json.loads(line) for line in f]
    assert [(x['rtt'],x['spread'],x['phase']) for x in data]==[(r,j,p) for r,j in PROFILES for p in range(0,100,5)]
    for x in data:
        t=x['times']
        assert 0<x['Denied']==1 and min(x['Ages'])>=0 and max(x['Ages'])<=9
        assert t['PlaceHost']==9000 and t['FillHost']==45000 and t['RobotLogLag']==t['RobotLag']
        for gun in ('Cannon','Lance'):
            assert t[gun+'UI']==t[gun+'Log'] and t[gun+'Host']<t[gun+'UI']<=t[gun+'ImpactUI']
            assert 0<t[gun+'FrameWait']<=300
        assert [c['gap'] for c in x['chords']]==GAPS
        cue=x['onCue']
        assert cue['gap']==-1 and cue['published'] and not cue['refused'] and 0<=cue['fireAge']<=9
        for c in x['chords']:
            assert c['refused']==(c['fireAge']>9)
            assert not c['refused'] or (0<=c['retryAge']<=9 or 0<=c['retryOnUpdateAge']<=9)
    return data,manifest


def stats(samples):
    ordered=sorted(v/3 for v in samples)
    n=len(ordered)
    assert n
    return dict(n=n,lo=round(ordered[0],3),p50=round(ordered[math.ceil(n*.5)-1],3),
                p95=round(ordered[math.ceil(n*.95)-1],3),hi=round(ordered[-1],3))


def summary(data):
    result=[]
    for rtt,j in PROFILES:
        cohort=[x for x in data if x['rtt']==rtt and x['spread']==j]
        d={k:stats(x['times'][k] for x in cohort) for k in cohort[0]['times']}
        for k in ('SnapshotGaps','FrameDelays','InputDelays'):
            d[k]=stats(v for x in cohort for v in x[k])
        d['CueShotUI']=stats(x['onCue']['response'] for x in cohort)
        for k in ('Cannon','Lance'):
            early=[x['times'][k+'FalseReady'] for x in cohort if x['times'][k+'FalseReady']]
            d[k+'FlashOnly']=stats(early) if early else {'n':0}
        ch=[c for x in cohort for c in x['chords']]
        breakdown=[]
        for gap in GAPS:
            g=[c for c in ch if c['gap']==gap]
            ok=[c for c in g if not c['refused']]
            deny=[c for c in g if c['refused']]
            breakdown.append(dict(gap=gap,accepted=len(ok),expired=len(deny),confirmed=sum(c['published'] for c in g),
                expiredConfirmed=sum(c['published'] for c in deny),acceptedEarly=sum(c['early']>0 for c in ok),
                deniedEarly=sum(c['early']>0 for c in deny),
                ack=stats(c['response'] for c in ok) if ok else None,
                denial=stats(c['response'] for c in deny) if deny else None,
                retryRefused=sum(c['retryAge']>9 for c in deny),
                ages=dict(sorted(collections.Counter(c['fireAge'] for c in g).items()))))
        counts={k:sum(x[k] for x in cohort) for k in ('Up','Down','Frames','Clamps')}
        result.append(dict(rtt=rtt,jitter=j,n=len(cohort),counts=counts,ms=d,chords=breakdown))
    return result


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('label')
    ap.add_argument('--archive',action='store_true',help='verify saved results without requiring today’s matching source files')
    ap.add_argument('--json',action='store_true')
    args=ap.parse_args()
    data,m=load(args.label,not args.archive)
    s=summary(data)
    if args.json:
        print(json.dumps(s,indent=2));return
    print(args.label,m['exits'])
    print('Columns (RTT, +/-jitter ms) ',[(x['rtt'],x['jitter']) for x in s])
    for k in s[0]['ms']:
        print(k, ' '.join(f"{v['lo']}/{v['p50']}/{v['p95']}/{v['hi']}" if v['n'] else '-' for v in (x['ms'][k] for x in s)))
    for x in s:
        print(x['rtt'],x['jitter'], 'flashes', [x['ms'][k+'FlashOnly']['n'] for k in ('Cannon','Lance')],
              '(gap/accepted/published/expiredAlreadyPublished/retryRefused/early)',
              ' '.join('/'.join(str(c[k]) for k in ['gap','accepted','confirmed','expiredConfirmed','retryRefused','acceptedEarly']) for c in x['chords']))
    print('Aggregate', {k:sum(x['counts'][k] for x in s) for k in s[0]['counts']})
    print('Expiry notices',collections.Counter(c['notice'] for x in data for c in x['chords'] if c['refused']))


if __name__=='__main__':
    main()
