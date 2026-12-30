"""Audit placement against a matched baseline. No Unity, sockets or save I/O."""
import argparse
import difflib
import json
import re
from pathlib import Path

import replay
from replay import OUT, PLACEMENT, SUITES, EXTRA, OVERLAYS
import verify as footing
from mesh import audit as mesh_audit

footing.OUT=OUT
PLACED={'Simulation/Fleet.cs','Simulation/Navigation.cs'}


def status(variant,suite):
    name=variant+'-'+suite
    manifest=OUT/(name+'.json');log=OUT/(name+'.log')
    if not manifest.exists() or not log.exists():return None
    item=json.loads(manifest.read_text('utf8'))
    if item['sha256']!=replay.footing.digest(log) or item['inputs']!=replay.inputs(variant,suite):return None
    return item


def refresh(variant,suites):
    for suite in suites:
        if status(variant,suite) is None:replay.replay(variant,suite)


def deck(v):
    log=footing.log(v,'DeckSpacing')
    rows=re.findall(r'^SCAN (.*?) frame=(\d+) live=(\d+) pairs=(\d+) crowded=(\d+) gap=([\d.-]+)$',log,re.M)
    scans={name:tuple(map(int,(frame,hands,pairs,crowded)))+(float(gap),) for name,frame,hands,pairs,crowded,gap in rows}
    assert len(rows)==len(scans)==58 and 'ERROR' not in log
    for n in (3,4,12):
        for label in ('welcome-1','revived','recovered-coup','landing','withdraw','settled','appointed-and-refilled'):
            assert f'crew{n}/{label}' in scans
        assert scans[f'crew{n}/landing'][1]==2*n
    assert scans['three-crews/Deck'][1]==scans['three-crews/Cabin'][1]==32
    assert scans['hired-watch/transfer'][1]==scans['forced-cast-off'][1]==12
    assert {'two-reliefs','two-resumes','watch-crossing','medbay-enlist','pending-room/join'}<=set(scans)
    pairs=sum(r[2] for r in scans.values());hits=sum(r[3] for r in scans.values())
    count=sum(r[3]>0 for r in scans.values());gap=min(r[4] for r in scans.values() if r[2])
    assert f'CHECKS {len(scans)} samples, {pairs} pairs, {count} crowded samples, {hits} under90cm, minimum={gap:.4f}m, rule failures=0' in log
    blades={n:(int(h),int(total)) for n,h,total in re.findall(r'^BLADES (\d+v\d+) (\d+)/(\d+)',log,re.M)}
    assert blades['3v3']==(9,9) and blades['4v4']==(16,16) and blades['12v12'][1]==144
    if v=='baseline':assert count and gap==0
    else:assert count==hits==0 and gap>=.9
    return dict(samples=len(rows),pairs=pairs,crowded=count,under90cm=hits,minimum=gap,blades=blades),{k:r[:3] for k,r in scans.items()}


def patch_text(variant):
    diff=''
    for key in sorted(PLACED):
        path='Unity/Assets/Scripts/'+key
        a,b=[(PLACEMENT[v]/Path(key).name).read_text('utf8').splitlines(True) for v in ('baseline',variant)]
        assert a!=b
        diff+=''.join(difflib.unified_diff(a,b,'a/'+path,'b/'+path))
    return diff


def audit(variant,suites):
    stale=[v+'-'+s for v in ('baseline',variant) for s in suites if status(v,s) is None]
    assert not stale,'Missing, changed or stale: '+', '.join(stale)
    summary={};results={};same=[]
    for v in ('baseline',variant):
        regular,labels=footing.audit(v);extra,rows=deck(v)
        if v=='baseline':a,b=labels,rows
        else:assert labels==a and rows==b and regular['repair']==summary['baseline']['footing']['repair']
        summary[v]={'footing':regular,'deck':extra}
    for suite in suites:
        before,after=(status(v,suite) for v in ('baseline',variant))
        delta={s for s in set(before['inputs'])|set(after['inputs']) if before['inputs'].get(s)!=after['inputs'].get(s)}
        assert delta==PLACED,(suite,delta)
        pair=[before['exit'],after['exit']]
        results[suite]={'exit':pair,'baseline':before['sha256'],variant:after['sha256']}
        left,right=(footing.log(v,suite) for v in ('baseline',variant))
        if left==right:same.append(suite)
        if suite in ('Footing','DeckSpacing'):
            assert pair==[1,0] and before['identicalRepeat'] and after['identicalRepeat']
        elif suite=='ChainOfCommand' and pair!=[0,0]:
            assert pair==[0,1] and '6 passed | 2 failed | 0 errors' in right
            assert re.findall('^FAIL (.*?): frame 57: forced return',right,re.M)==['journey','officer-cut']
        elif suite=='SpacedJourney':
            assert pair==[1,0] and '8 passed' in right
        elif suite in ('Succession','MarketFix'):
            assert pair in ([0,0],[1,1]) and left==right,(suite,pair)
            if pair==[1,1]:assert ('ObservedSuccession' if suite=='Succession' else 'ObservedMarket') in suites
        else:
            assert pair==[0,0],(suite,pair)
            if suite=='Repel':
                normalize=lambda s:re.sub(r'same anchor [\d.]+m','same anchor --',s)
                assert normalize(left)==normalize(right) and '144/144 passed' in right
            elif suite=='Trials':
                normalize=lambda s:re.sub(r'avg snapshot .*','snapshot --',s)
                assert normalize(left)==normalize(right) and '108000 ticks' in right
                summary['soak']=[s.splitlines()[-1] for s in (left,right)]
            else:assert left==right,suite
    watch=footing.log(variant,'WatchDrill').splitlines()
    assert len(watch)==60 and all(x.startswith('WATCH ') for x in watch)
    assert '12/12 passed' in footing.log(variant,'StationRace') and '13/13 passed' in footing.log(variant,'ThreeFlags')
    assert '35 passed' in footing.log(variant,'ObservedSuccession' if 'ObservedSuccession' in suites else 'Succession')
    assert '31/31 passed' in footing.log(variant,'BoardBalance') and '53/53 passed' in footing.log(variant,'DefendWatch')
    sites=sum(map(int,re.findall(r'PASS \d+ (\d+) sites',footing.log(variant,'Reach'))));assert sites==459
    mesh=mesh_audit(variant)
    assert all(not row.get('contact') and not row.get('unresolved') for pose in mesh[variant].values() for row in pose.values())
    patch=OUT/'placement.patch'
    patch.write_text(patch_text(variant),encoding='utf8',newline='\n')
    summary.update(suites=results,identicalLogs=same,watchObservations=len(watch)*60,repairSites=sites,
                   contactSha256=replay.footing.digest(OUT/'contacts.json'),patchSha256=replay.footing.digest(patch))
    (OUT/'summary.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf8')
    print('Verified',variant,'matched source pairs',len(suites),'clear samples',len(a)+len(b),
          'watch observations',summary['watchObservations'],'repair sites',sites)
    print('Nonzero suite exits (original, placement):',[(k,v['exit']) for k,v in results.items() if any(v['exit'])])


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('variant',choices=('sandbox','live'),default='live',nargs='?')
    parser.add_argument('--refresh',action='store_true',help='rerun stale and missing lanes only')
    parser.add_argument('--list-stale',action='store_true')
    args=parser.parse_args()
    suites=SUITES+EXTRA
    if args.list_stale:
        for v in ('baseline',args.variant):print(v,*[s for s in suites if not status(v,s)])
    else:
        if args.refresh:
            for v in ('baseline',args.variant):refresh(v,suites)
        audit(args.variant,suites)
