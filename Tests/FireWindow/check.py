"""Offline contracts on measured UI, commands and deadlines. No source-string assertions."""
from itertools import product


def verify(rows, windows, queue, expected):
    assert set(rows) == expected, 'incomplete or unexpected hull/weapon/range/phase matrix'
    for key, row in rows.items():
        assert row['phase'] == key[-1]
        if row['result'] != 'hit':
            assert row['first'] == row['last'] == -1
            continue
        assert 0 <= row['first'] <= row['last'] < row['end']
        assert row['testedLast'] and row['testedFirst']
        assert row['cue1'] and (row['head1'] or row['flash1']), key
        if row['phase'] >= row['end']:
            assert not row['head1'] and row['flash1'], key
    assert any(r['first'] > 0 for r in rows.values()), 'long inbound must exercise an early expiry'
    assert any(r['flash1'] and not r['head1'] for r in rows.values()), 'need an impact before a snapshot'
    for hull,kind in product((2,5,10,24),('cannon','missile','bullet','lance','laser')):
        for rtt in (0,100,200):
            assert windows[hull,kind,rtt,250,60,1]['all'], (hull,kind,rtt)
            assert windows[hull,kind,rtt,250,60,1]['late'], (hull,kind,rtt)
        for phase in range(1,4):
            close = rows[hull,kind,100,phase]
            far = rows[hull,kind,300,phase]
            assert close['result'] == far['result'] == 'hit'
            assert close['end'] < far['end']
    # Every extra 100 ms on this pump grid must cost exactly three 30 Hz host steps.
    for rtt, reaction, hz, sample in product((0,100),(200,250,350,500),(30,60),(1,2)):
        start = queue(rtt,reaction,hz,sample)
        assert {q+3 for q in start} == queue(rtt+100,reaction,hz,sample)
        if sample == 1:
            assert {q+3 for q in start} == queue(rtt,reaction,hz,2)


def independent_pumps():
    """Enumerate bridge events in 1/3 ms units, independent of the closed-form queue."""
    from windows import RTTS, REACTIONS, PRESENT, SAMPLES, queue, timings
    for r,ms,hz,n in product(RTTS,REACTIONS,PRESENT,SAMPLES):
        polls=set();steps=set()
        # One exact tie and a wild-phase point within each of the three host bins.
        for guest,raf in product((0,1,15,29),range(3000//hz)):
            # The first packet is generated after this pump's network pass.
            receipt=30+300*(n-1)+r*3//2+guest
            edge=receipt+raf+ms*3
            dispatch=receipt
            while dispatch<edge:dispatch+=30
            arrival=dispatch+r*3//2
            poll=0
            while poll<arrival:poll+=30
            polls.add(poll//3)
        for t,debt in product(polls,range(30)):
            count=0
            for _ in range(10,t,10):  # receive happens before the step on t
                debt+=30
                if debt>=100:debt-=100;count+=1
            steps.add(count)
        assert sorted(polls)==timings(r,ms,hz,n)
        assert steps==queue(r,ms,hz,n)


def validate_raid(raid,delays):
    from windows import HULLS,queue
    assert set(raid)==set(product(HULLS,delays))
    for h in HULLS:
        base=raid[h,-1]
        assert base['hit'] and not base['screen'] and base['kind']==2
        assert base['end']==max(queue(200,250,60,1))+1
        for d in delays:
            sample=raid[h,d]
            assert sample['head1'] and sample['head2'] and sample['flash1']
            assert sample['start']==base['start'] and sample['metres']==base['metres']
            assert sample['screen']==(0<=d<base['end']) and sample['hit']!=sample['screen']


def guidance(rows,windows,checks):
    from windows import HULLS,KIND,RTTS,PHASES,queue
    for h,k in product(HULLS,KIND):
        group=windows[h,k,200,250,60,1]
        if k=='laser':
            for a in PHASES:
                t=rows[h,k,100,a]
                assert t['end']==6 and t['last']<a+min(queue(200,0,60,1))
        assert 100 in group['all' if k in ('cannon','missile') else 'late']
        for r in RTTS:
            band=windows[h,k,r,250,60,1]
            assert max(band['late'])<min(band['tight'])<=max(band['tight'])<min(band['all'])
            if k=='missile':
                for a,q in product(PHASES,queue(r,650,60,1)):
                    trace=rows[h,k,510,a]
                    assert trace['first']<=a+q<=trace['last']
    for h in HULLS:
        controls=[v for v in checks if v['design']==h and v['metres']==100 and v['kind']=='cannon' and v['rtt']==0]
        assert any(v['op']=='fire' and v['firedBack'] and v['Hit'] for v in controls)
        assert any(v['op']=='flare' and v['Deflected'] and not v['Hit'] for v in controls)
    assert all('Shot deflected' not in v['log'] for v in checks)
    assert any(v['after']>=v['impact'] and v['Hit'] and v['flares']==5 for v in checks)


def check_saved(out):
    import csv,gzip,hashlib,json
    from windows import HULLS,KIND,RTTS,REACTIONS,PRESENT,SAMPLES,PHASES,queue,evaluate
    from report import bands,budgets,pumps,csv_bytes,summary
    manifest=json.loads((out/'manifest.json').read_text(encoding='utf-8'))
    for name,digest in manifest['sha256'].items():
        assert digest==hashlib.sha256((out/name).read_bytes()).hexdigest(), name
    with gzip.open(out/'shots.csv.gz','rt',encoding='utf-8',newline='') as f:
        rows={}
        for rec in csv.DictReader(f):
            for name in ('design','metres','phase','end','first','last','catchTick','speed'):rec[name]=int(rec[name])
            for name in ('cue1','cue2','head1','head2','flash1','flash2','testedFirst','testedLast'):
                assert rec[name] in ('True','False');rec[name]=rec[name]=='True'
            key=tuple(rec[n] for n in ('design','kind','metres','phase'))
            assert key not in rows
            rows[key]=rec
    ds=range(40,541)
    results=evaluate(rows,ds)
    verify(rows,results,queue,set(product(HULLS,KIND,ds,PHASES)))
    assert set(results)==set(product(HULLS,KIND,RTTS,REACTIONS,PRESENT,SAMPLES))
    independent_pumps()
    for filename,expected in [('ranges.csv',bands(results)),('budgets.csv',budgets(rows)),('queue.csv',pumps())]:
        assert csv_bytes(expected)==(out/filename).read_bytes(), filename
    checks=json.loads((out/'replays.json').read_text(encoding='utf-8'))
    raid={(r['design'],r['delay']):r for r in json.loads((out/'raid.json').read_text(encoding='utf-8'))}
    validate_raid(raid,{-1}.union(*(queue(r,250,60,n) for r in RTTS for n in SAMPLES)))
    guidance(rows,results,checks)
    assert (out/'summary.md').read_text(encoding='utf-8')==summary(rows,results,checks,raid)
    print(f'Proof OK: {len(rows)} shots/refusals, {len(results)} timing rows, {len(checks)} peer inputs, {len(raid)} Raid runs.')


if __name__ == '__main__':
    from pathlib import Path
    if not __debug__:raise SystemExit('Do not use python -O')
    check_saved(Path(__file__).resolve().parents[2]/'Evidence/FireWindow')