"""Pin 04.5 gameplay observations to real releases. Read-only; never opens a match."""
import argparse
from copy import deepcopy
from hashlib import sha256
from itertools import product
from pathlib import Path
import re
import runpy
import sys
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
E = ROOT/'Evidence'
R = E/'Release045'
D = R/'Source/Build 04.5/Evidence'
ARMADA = E/'Armada/HarbourCheckA'
SHIP_IDS = [2,5,10,24]
REGRESSION = ['deep-20261230T080255Z-xm2qrj0f','pvp-20261230T080255Z-_0dc9m61']
BUILD = R/'Source/Build 04.5/Builds'
AGAIN = R/'Source/Second pass/Builds'
old = runpy.run_path(str(HERE.parent/'Release043/receipts.py'))
sha,load,serving = (old[k] for k in ('sha','load','serving'))
trigger = runpy.run_path(str(HERE.parent/'TriggerGuard/trace.py'))['check']
archives = runpy.run_path(str(HERE/'verify.py'))['archives']
inspect = runpy.run_path(str(HERE.parent/'SourceKit/check.py'))['inspect']


def startup(rep,served,exe):
    assert rep['ok'] and rep['cleaned'] and rep['exeSha256']==exe
    assert rep['served']==[served['/flight.js']]*2 and not rep['early']['navigation']
    assert rep['card']['focus']=='note' and len(rep['hosts'])==2
    assert all(h['exit']>=h['stopped']>h['ready'] for h in rep['hosts'])


def recovery(served,exe):
    startup(load(E/'PortProof/run-oc8od1vf/report.json'),served,exe)
    for token,phase,reason in [
        ('czyamg16','first-time','404 /surface/Earth.png'), ('p9n29ia7','loopback health','404 /flight.js'),
        ('wb8g4wv3','loopback: startup','Cannot find Flight/index.html'), ('tm52ije4','preflight','occupied or unavailable')]:
        rep=load(E/f'PortProof/run-{token}/report.json')
        assert not rep['ok'] and rep['cleaned'] and rep['phase']==phase and reason in rep['error']
    print('PASS interruption, blocked early retry, two launches and four intentional failures')


def private(rep):
    assert len(rep['private'])==7
    voice=re.search(r'From bow: (\d+) sent, (\d+) nearby, (\d+) outside the radius; key-up ends capture',rep['private'][2])
    assert voice and int(voice[1])>0 and voice[1]==voice[2] and int(voice[3])==0
    assert '3-second placement' in rep['private'][4] and '15-second sail fix' in rep['private'][4]
    assert 'Reconnect restores' in rep['private'][5]


def walkthrough(root,ids,travel,gestures,served,exe):
    old['flight'](root,ids,served,exe)
    folder=root/'PortProof'/travel
    v=load(folder/'summary.json')
    assert v['ok'] and v['cleaned'] and v['exeSha256']==exe and not v['warnings']
    serving(v,served)
    private(v)
    assert len(v['files'])==36 and {p.name:sha(p) for p in (folder/'Frames').iterdir()}==v['files']
    assert [p['design'] for p in v['prizes']]==SHIP_IDS and len(v['stats'])==4
    for prize in v['prizes']:
        outcome,loot=('accept',160) if prize['design'] in (5,24) else ('execute',205)
        assert prize['choice']==outcome and prize['hold'].endswith(f'{loot} hold')
        assert prize['command'].startswith('Recall #') and prize['patrol'].startswith('Order #')
    for kind,token in zip(['click','row'],gestures,strict=True):
        case=root/'TriggerGuard'/f'{kind}-{token}'
        serving(load(case/'report.json'),served)
        print(kind,trigger(case,False))
    print('PASS capture terms, prize commands and voice:',v['private'][2])


def counts(rep):
    assert rep['closed'] and rep['ok'] and not rep['short'] and not rep['errors']
    rows=rep['rows']
    matrix=set(product(SHIP_IDS,range(3,13)))
    assert len(rows)==len(matrix) and {(r['design'],r['count']) for r in rows}==matrix
    for row in rows:
        n=row['count']
        assert row['released'] and row['seen']==dict(design=row['design'],online=True,host=False,
            ships=1,crew=n,hp=[[2,240],[1,160],[1,160]]+[[0,120]]*(n-3),captain=True,hired=n-1,distinct=n)


def operator(path):
    with ZipFile(path) as z:
        sig=lambda name:sha256(z.read(name)).hexdigest()
        launcher=sig('HOST.cmd')
        assets={k:sig('Builds/Playtest/Flight/'+k) for k in ['index.html','flight.js','pcm.js','style.css']}
        program=sig('Builds/Playtest/SolarCutthroats.exe')
    rep=load(R/'Berths/berths.json')
    assert rep['program']==program and rep['served']==assets
    counts(rep)
    for root,expected in [(R,launcher),(D,None)]:
        log=load(root/'HostUI/party.json')
        assert log['program']==program and log['served']==assets and log['launcher']==expected
        assert log['ok'] and not log['errors'] and log['released'] and len(log['checks'])==6
        assert len(set(log['ships']))==2 and 'No host ship' in log['refusal']
    tcp=(R/'Harbour/live.log').read_text(encoding='utf-8')
    assert 'PASS 166 simulation and session checks' in tcp and 'PASS 32 simultaneous TCP players, 12/12/8' in tcp
    print('PASS 40 browser launches (one player + hired hands), 32 TCP clients and two three-client crew handovers')


def native(kit,unity):
    lifetime=E/'Gallery/NativeFullB/full'
    metrics=load(lifetime/'verification.json')
    assert metrics['passed'] and not metrics['failures'] and not metrics['inputChangesDuringRun']
    assert len(metrics['cases'])==27 and all(c['clean'] for c in metrics['cases'].values())
    assert sha(lifetime/'inputs.json')==metrics['inputsSha256']
    hud=load(R/'ShippedLayout/actual.json')
    hud['sources']={k.removeprefix('Evidence/Release045/Staging/Unity/'):v for k,v in hud['sources'].items()}
    assert hud==load(R/'NativeLayout/actual.json') and not hud['failedFrames'] and not hud['problems']
    assert hud['coverage']['beacon']==60 and hud['coverage']['beaconWithTray']==181
    parity=load(D/'KeyParity/results.json')
    assert not parity['summary']['failed'] and not parity['summary']['divergentWorlds']
    assert len(parity['summary']['controls'])==45 and parity['summary']['checks']>=636
    gate=load(R/'Contracts.json')
    assert len(gate['exit'])==11 and not any(gate['exit'].values()) and not gate['changedDuringReplay']
    armada=load(ARMADA/'index.json')
    assert armada['unchangedDuringBuild'] and armada['unchangedAtEnd'] and not any(armada['results'].values())
    records=[hud['sources'],load(lifetime/'inputs.json'),parity['hashes'],gate['sourceSha256'],armada['sha256']]
    for inputs in records:
        assert kit.keys() & inputs.keys()
        for name,value in inputs.items():
            if name.startswith('Unity/Assets/Scripts/'):
                assert unity[name]==value,name
            if name.startswith(('Unity/Assets/Scripts/','Playtest/src/')) or name in kit:
                assert kit[name]==value,name
    print('PASS managed only:',hud['frames'],'repaints,',len(metrics['cases']),'resource cases,',parity['summary']['checks'],'controls, 11 contract suites')


def lights():
    control=D/'Lamps'
    assert sha(control/'frames.json')==sha(E/'RedWatch/modelA/frames.json')
    levels=[0,1,2]
    scenes=['sound','breach','weaving','sealed','pressure','salvo']
    for variant in ('Player','Control'):
        data=load(control/variant/'metrics.json')
        assert not data['errors'] and data['samples']==13 and data['equal']==(variant=='Control')
        frames=data['captures']
        assert len(frames)==18 and {(c['name'],c['quality']) for c in frames}==set(product(scenes,levels))
        for c in frames:
            if data['equal'] or c['name'] in ('sound','sealed'):
                assert c['changed']==c['limb'] and c['limb']<c['pixel']*.0005
            else:
                key={'weaving':'blue','pressure':'changed'}.get(c['name'],'red')
                assert c[key]>c['pixel']*(.01 if key=='changed' else .005)
    print('PASS cabin warning lights: 18 paired renders and 18 controls')


def rules():
    for name,count in zip(REGRESSION,(28,7),strict=True):
        result=load(E/'Regression'/name/'summary.json')
        assert not result['failed'] and count==result['passed']==len(result['results'])
        assert all(r['status']=='PASS' and r['exit_code']==0 for r in result['results'])
    assert load(ARMADA/'cap.json')['summary']['humans']==32
    assert load(ARMADA/'handoff.json')['summary']['staleWalkAccelerations']==0
    for name in ('battle','mirror'):
        data=load(ARMADA/(name+'.json'))
        assert data['peakRemoteSeats']==31 and not data['unexpectedLeaves']
        assert data['commands']['submitted']==data['commands']['received']>0
        assert data['voice']['heard']==data['voice']['expected']>0
        assert data['shots']['fired']==21 and len(data['shots']['damagedShips'])==3
        assert data['walkToHelm']['throttleAt306']==data['summary']['startsOverOneTickLate']==0
    print('PASS 28 world and 7 PvP projects, two 32-player simulation battles')


def fault_trials(served,exe):
    def reject(record,fn,key,value):
        copy=deepcopy(record)
        obj=copy
        for k in key[:-1]:obj=obj[k]
        obj[key[-1]]=value
        try:fn(copy)
        except AssertionError:return
        raise AssertionError('Invalid receipt accepted: '+str(key))
    rep=load(R/'Berths/berths.json')
    reject(rep,counts,['rows',0,'seen','hp',0,1],120)
    reject(rep,counts,['rows',-1,'released'],False)
    reject(rep,counts,['rows'],rep['rows'][:-1])
    rep=load(E/'PortProof/voyages-swlzs17z/summary.json')
    reject(rep,private,['private',2],'From bow: 70 sent, 69 nearby, 0 outside the radius; key-up ends capture')
    reject(rep,lambda doc:serving(doc,served),['hosts',0,'servedSha256','/flight.js'],'0'*64)
    reject(rep,lambda doc:serving(doc,served),['hosts',0,'portReleased'],False)
    reject(load(E/'PortProof/run-oc8od1vf/report.json'),lambda doc:startup(doc,served,exe),['early','navigation'],True)
    print('PASS rejected seven in-memory observation faults')


def main():
    if not __debug__:sys.exit('Do not skip checks with -O')
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--staged',action='store_true')
    args=cli.parse_args()
    paths=archives(args.staged)
    report=load(R/'Release.json')
    assert list(map(sha,paths))==report['archives']
    for folder,kitname in [(BUILD,'Repacked.zip'),(AGAIN,'Second.zip')]:
        assert [sha(folder/path) for path in ('SolarCutthroats-Flight.zip','SolarCutthroats-Unity.zip',kitname)]==report['archives']
    art=load(E/'FleetProof/source-5w6czwxt/result.json')
    assert art==load(D/'FleetProof/source-_609ixfu/result.json') and len(art['outputs'])==68
    served,exe=old['player_hashes'](paths[0])
    assert served['/flight.js']==report['current']['retail']['flight.js'] and exe==report['executables']['current']
    print('PASS two clean rebuilds, 3 archives, 68 regenerated assets:',exe)
    walkthrough(E,['PortProof/run-rtgwo3cy','GunSignal/run-fz3hza3w','BattleRead/run-7hmuipop'],
                'voyages-swlzs17z',('_8u7azem','4beueguc'),served,exe)
    walkthrough(D,['PortProof/run-m0k8v11x','GunSignal/run-xs4qtg6u','BattleRead/run-hjvf8sn7'],
                'voyages-v4sbz0gi',('2uctfib9','3188qwhq'),served,exe)
    recovery(served,exe)
    operator(paths[0])
    native(inspect(paths[2]),inspect(paths[1]))
    lights()
    runpy.run_path(str(HERE/'deck.py'))['verify']()
    rules()
    fault_trials(served,exe)
    print('PASS saved evidence. Not a native Unity launch or internet matchmaking test.')


if __name__=='__main__':
    main()
