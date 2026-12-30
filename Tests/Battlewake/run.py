"""Private, offline combat and Foley A/B. All temporary data stays under Evidence/Battlewake."""
import argparse, base64, gzip, hashlib, json, os, re, struct, subprocess, sys, tempfile, wave
from pathlib import Path
import numpy as np

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Battlewake'
sys.path.insert(0,str(ROOT))
from Tests.MixFix import check as mix
from Tests.Soundings import check as bank
from Tests.TraceMix import run as trace
from Tests.ImpactRead.run import run

WATCH=ROOT/'Tests/RadioWatch'
SCRIPT=ROOT/'Unity/Assets/Scripts'
WEB=ROOT/'Playtest/src/audio.js'
SOUND=SCRIPT/'Client/Soundings.cs'
DAMAGE=SCRIPT/'Simulation/Damage.cs'
REFS=[ROOT/'Tests/Wreckage/bin/Release/net8.0'/name for name in ('UnityEngine.CoreModule.dll','UnityEngine.AudioModule.dll')]
RATES=['48000','44100']
FRAMES=(690,810)

def edit(s,old,new):
    assert s.count(old)==1, old
    return s.replace(old,new)

def fight(work):
    # Use RadioWatch's real Direct, GameSession, Flight, ProximityVoice and Bridge with its in-memory device edges.
    lab=edit(trace.text(WATCH/'Lab.cs'),'public float First;', 'public float First; public float[] Pcm;')
    lab=edit(lab,'First=pcm[0]', 'Pcm=pcm.ToArray(); First=pcm[0]')
    (work/'Lab.cs').write_text(lab,encoding='utf-8')
    ns=['System','System.IO','System.Collections.Generic','System.Linq','System.Threading','System.Threading.Tasks']
    (work/'Imports.cs').write_text(''.join(f'global using {s};\n' for s in ns))
    sources=[*(work/p.name if p==DAMAGE else p for p in sorted((SCRIPT/'Simulation').glob('*.cs'))),
             *sorted((SCRIPT/'Session').glob('*.cs')),SCRIPT/'Client/Flight.cs',SCRIPT/'Network/ProximityVoice.cs',
             *sorted((SCRIPT/'Network').glob('Voice*.cs')),ROOT/'Playtest/Host/Bridge.cs',
             *(p for p in sorted(WATCH.glob('*.cs')) if p.name!='Lab.cs'),'Lab.cs','Imports.cs',HERE/'Fight.cs']
    mix.compile_cs(work,'Fight',sources,'-define:ENABLE_LEGACY_INPUT_MANAGER;DIRECT','-main:Battlewake','-langversion:12')
    raw=run(work,'dotnet','Fight.dll')
    rows=[]
    for line in raw.splitlines():
        row=json.loads(line)
        if 'world' in row:rows.append(row)
        else:radio=row
    rows[0]['start']=True
    return rows,radio

def check_fight(rows):
    worlds={r['world']['frame']:r['world'] for r in rows}
    w=worlds[690]
    events=[e for e in w['events'] if e['frame']==690]
    hits=[e for e in events if e['kind']=='impact']
    assert len(hits)==2 and len({e['who'] for e in hits})==2 and all(e['text'].startswith('Cannon') for e in hits),events
    assert all(sum(e['kind']==k for e in events)==1 for k in ['breach','tear'])
    for frame in (690,810):
        before,after=worlds[frame-3],worlds[frame]
        shots=before['shots']
        assert len(shots)==2 and all(b['kind']==0 for b in shots) and not after['shots']
        arrivals=[e for e in after['events'] if e['frame']==frame]
        assert sorted(e['kind'] for e in arrivals if e['kind'] in ('impact','breach','tear'))==['breach','impact','impact','tear'], arrivals
        assert {e['ship'] for e in arrivals if e['kind']=='impact'}=={b['owner'] for b in shots}
    assert w['people'][0]['tank']==7 and worlds[810]['people'][0]['tank']==3 and worlds[897]['people'][0]['room']==0
    assert worlds[687]['people'][0]['job']!=0 and not w['people'][0]['job']
    assert w['holes'][0]['done']==1140 and w['holes'][0]['open'] and worlds[1140]['events'][-1]['kind']=='seal'
    return events

def states_at(states,rows,frame=690):
    return next(v for r,v in zip(rows,states,strict=True) if r['world']['frame']==frame)

def stage(work,patch):
    # Strict unified-diff application to private copies only. Neither git nor a shared working tree is involved.
    paths=(DAMAGE,SOUND,WEB)
    originals={p.relative_to(ROOT).as_posix():p for p in paths}
    revised={p:trace.text(p) for p in paths}
    if patch:
        items=trace.text(HERE/'battlewake.patch').split('--- a/')
        assert not items[0] and len(items)==4
        for item in items[1:]:
            rel,header,body=item.split('\n',2)
            assert header=='+++ b/'+rel
            p=originals.pop(rel)
            old=revised[p].splitlines(True); fresh=[]; i=0
            for hunk in body.split('@@ -')[1:]:
                meta,chunk=hunk.split('\n',1)
                a,b,c,d=map(int,re.fullmatch(r'(\d+),(\d+) \+(\d+),(\d+) @@',meta).groups())
                lines=chunk.splitlines(True)
                prev=[v[1:] for v in lines if v[0] in ' -']; nxt=[v[1:] for v in lines if v[0] in ' +']
                assert i<=a-1 and b==len(prev) and d==len(nxt) and prev==old[a-1:a-1+b],(p,meta)
                fresh.extend(old[i:a-1]);assert len(fresh)==c-1
                fresh.extend(nxt);i=a-1+b
            revised[p]=''.join(fresh+old[i:]);assert revised[p]!=trace.text(p)
        assert not originals
    for p,s in revised.items(): (work/p.name).write_text(s,encoding='utf-8',newline='\n')
    (work/'sampler.js').write_text(trace.text(WEB.with_name('sampler.js')),encoding='utf-8')
    (work/'package.json').write_text('{"type":"module"}')

def playback(work,tests):
    # Reuse the MixFix listener and WAV sinks, pointing at only the private mixer sources.
    trace.devices(work)
    cs=edit(trace.text(mix.SINK/'Probe.cs'),'world.people[0]',
            'tick.TryGetProperty("listener",out var id)?world.Player(id.GetInt32()):world.people[0]')
    (work/'Probe.cs').write_text(cs,encoding='utf-8')
    src=[*(work/p.name if p==DAMAGE else p for p in sorted((SCRIPT/'Simulation').glob('*.cs'))),'Soundings.cs','Probe.cs']
    mix.compile_cs(work,'SoundingsApi',src[:-1],'-langversion:9','-target:library',*[f'-r:"{p}"' for p in REFS])
    mix.compile_cs(work,'Mix',src,'-langversion:9')
    js=edit(trace.text(mix.SINK/'web.mjs'),'../../Playtest/src/audio.js','./audio.js')
    js=edit(js,'time,start,world:w','time,start,listener,world:w')
    js=edit(js,'const h=w.people[0]', 'const h=listener?w.people.find(p=>p.id===listener):w.people[0]')
    (work/'web.mjs').write_text(js,encoding='utf-8')
    data=json.dumps(list(tests.values())).encode()
    result={}
    for label,cmd in [('Flight',['node','web.mjs']),('Unity',['dotnet','Mix.dll'])]:
        env=dict(os.environ,TMP=str(work),TEMP=str(work),TMPDIR=str(work),DOTNET_EnableDiagnostics='0',
                 DOTNET_CLI_HOME=str(work),DOTNET_CLI_TELEMETRY_OPTOUT='1')
        p=subprocess.run(cmd,cwd=work,input=data,stdout=subprocess.PIPE,env=env,check=True)
        states=iter(map(json.loads,p.stdout.splitlines()))
        result[label]={key:[next(states) for _ in seq] for key,seq in tests.items()}
        assert next(states,None) is None
    return result

def scene(rows,listener=1):
    result=[dict(r,listener=listener,time=(r['world']['frame']-660)/30) for r in rows if 660<=r['world']['frame']<=837]
    result[0]['start']=True
    return result

def controls(rows):
    # Supplemental allocation test only: two distinct jobs and one duplicate in one packet.
    place=dict(bank.signal(101,26,'patch'),who=4)
    handoff=dict(bank.signal(102,27,'robot'),who=8)
    overlap=[bank.tick(0,0,start=True),bank.tick(.8,24),bank.tick(.9,27,place,handoff,dict(handoff,id=103))]
    return {'battle':rows,'cut':scene(rows),'mate':scene(rows,4),'enemy':scene(rows,2),'overlapJobs':overlap}

def reference(state,t,name,radio):
    # Traced pan/lowpass/gain + actual bank, as in Soundings. No Unity native DSP claim.
    voice=mix.radio_stem(radio['packets'],name)
    gain=radio['master'] if name=='Unity' else .67
    stems={'radio':voice*gain}
    for v in state:
        key=v['name']
        if key in ('click','patch'):key='robot'
        elif key=='impact':key+=('L' if v['pan']<0 else 'R')
        signal=bank.reference([v],origin=t,seconds=1)*gain
        stems[key]=stems.get(key,0)+signal
    total=sum(stems.values())
    peak=bank.db(max(bank.tp(c) for c in total))
    assert peak<0 and np.isfinite(total).all()
    levels={}
    for k,x in stems.items():
        sample=x[:,:bank.rate//2];rest=(total-x)[:,:bank.rate//2]
        levels[k]=dict(rmsDb=bank.db(np.sqrt(np.mean(sample**2))),vsRestDb=bank.db(np.linalg.norm(sample)/np.linalg.norm(rest)))
        if k=='alarm':levels[k]['peakHz']=int(np.argmax(abs(np.fft.rfft(sample[0])))*2)
    return dict(estimated4xDb=peak,cues=levels)

def device_checks(name,states,tests,radio,patched):
    suite=bank.verify({key:states[key] for key in bank.cases})
    full=states['battle'];rows=tests['battle']
    assert bank.voice(states_at(full,rows,600),'patch')['pitch']==1
    assert len([v for v in states_at(full,rows,1140) if v['name']=='seal'])==1
    bells={v['start']:v for state in full for v in state if v['name']=='alarm'}
    exterior=[int(round(t*30+411)) for t in bells if t*30+411<=891]
    assert exterior==[690,810,882],(name,exterior)
    ship=[next(v for state in states[k] for v in state if v['name']=='alarm') for k in ('leak','low','dry')]
    assert np.allclose([b['pitch'] for b in ship],[.9,1,1.1])
    alarms=[bank.voice(states_at(full,rows,f),'alarm') for f in FRAMES]
    if patched:
        assert not any(v['name']=='click' for v in states_at(full,rows,690)),(name,'robot indistinguishable from ordinary click')
        assert bank.voice(states_at(full,rows,690),'patch')['pitch']<.85,(name,'handoff sounds like placement')
        assert max(b['pitch'] for b in ship)+.08<alarms[0]['pitch']<alarms[1]['pitch']-.10,(name,'suit shares ship alarm')
        assert all(v['pitch']<1.2 for t,v in bells.items() if t*30+411>891),'suit repeats below deck'
        assert sorted(v['pitch'] for v in bank.shots(states['overlapJobs'][-1]))==[.74,1],(name,'placement swallowed handoff or stacked a duplicate')
    else:
        assert bank.voice(states_at(full,rows,690),'click')['pitch']==1
        assert np.allclose([v['pitch'] for v in alarms],[1,1.1])
    mate=states_at(states['mate'],tests['mate']);enemy=states_at(states['enemy'],tests['enemy'])
    assert 'click' in [v['name'] for v in mate] and not any(v['name']=='patch' for v in mate)
    assert not any(v['name'] in ('click','patch') for v in enemy),'private cue on enemy'
    snapshots=[]
    for i,f in enumerate(FRAMES):
        sample=states_at(states['cut'],tests['cut'],f)
        hit=[v for v in sample if v['name']=='impact']
        assert len(hit)==i+1 and any(v['pan']<0 for v in hit)
        if i:assert any(v['pan']>0 for v in hit)
        assert bank.voice(sample,'tear')['pan']<0 and bank.voice(sample,'breach')['pan']*(-1 if not i else 1)>0
        assert sum(v['gain'] for v in bank.shots(sample) if v['name']!='alarm')<=1.00001
        snapshots.append(dict(frame=f,voices=sample,reference=reference(sample,(f-660)/30,name,radio)))
    return dict(soundings=suite,exteriorBells=exterior,pairs=snapshots)

def browser(work,cut,radio):
    payload=dict(scene=cut,packets=radio['packets'])
    (work/'scene.json').write_text(json.dumps(payload),encoding='utf-8')
    # Playwright creates the isolated profile under TEMP. Do not substitute the Windows user-profile path.
    env=dict(os.environ,TEMP=str(work),TMP=str(work),TMPDIR=str(work))
    report=json.loads(subprocess.check_output(['node',HERE/'offline.mjs'],cwd=work,env=env,timeout=90))
    for rate in RATES:
        result=report[rate]
        expected=[list(struct.unpack_from('<iff',base64.b64decode(b['body']))) for b in radio['packets'][:2]]
        assert result['routes']==expected and result['packets']==2*len(radio['packets'])
        assert [len(t) for t in result['trace']]==[7,7]
        assert all(e['rmsDb']> -45 for k in ('tear','breach','alarm','radio','impactL') for e in result['delta'][k])
        assert result['delta']['impactR'][0] is None and result['delta']['impactR'][1]['rmsDb']> -45
    return report

def render(work,patched,live):
    stage(work,patched and not live)
    rows,radio=fight(work);handoff=check_fight(rows)[-1]
    assert len(radio['packets'])==24
    tests=controls(rows);legacy=mix.scenes()
    data=playback(work,{**tests,**bank.cases,**legacy})
    mix.continuity(data)
    clients={k:device_checks(k,states,tests,radio,patched) for k,states in data.items()}
    assert (handoff['kind'],handoff['who'])==(('robot',1) if patched else ('click',0))
    for i in range(2):
        def order(client):
            return sorted(clients[client]['pairs'][i]['voices'],key=lambda v:(v['name'],v['pan']))
        for js,cs in zip(order('Flight'),order('Unity'),strict=True):
            assert js['name']==cs['name'] and js['loop']==cs['loop']
            assert all(abs(js[k]-cs[k])<(1.0 if k=='hz' else .0001) for k in ('gain','pan','pitch','hz','start')), (js,cs)
    actual=browser(work,tests['cut'],radio)
    if patched:
        for rate in RATES:
            d=actual[rate]['delta']
            assert d['robot'][0]['vsRestDb']> -15 and d['alarm'][0]['peakHz']>=500 and d['alarm'][1]['peakHz']>=550
    signals=[dict(e) for e in rows[-1]['world']['events'] if e['frame']>=444]
    report=dict(sha256={p.name:digest(work/p.name) for p in [DAMAGE,SOUND,WEB]},
                signals=signals,managedMaster=[radio[k] for k in ('master','muted','resumed')],
                syntheticBlocks=len(radio['packets']),soundingsCount=len(bank.cases),mixFixCount=len(legacy),
                clients=clients,flightOffline=actual)
    # Normalize exactly the changed signal, then compare every field of every received world.
    for r in rows:
        for e in r['world']['events']:
            if e['id']==handoff['id'] and patched:
                assert e['kind']=='robot' and e['who']==r['listener']
                e.update(kind='click',who=0)
    report['worldCount']=len(rows)
    report['normalizedWorldHash']=hashlib.sha256(json.dumps(rows,sort_keys=True).encode()).hexdigest()
    report['radioHash']=hashlib.sha256(json.dumps(radio,sort_keys=True).encode()).hexdigest()
    return report,(work/'flight.pcm').read_bytes()

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def inputs():
    paths=[*REFS,*sorted((SCRIPT/'Simulation').glob('*.cs')),*sorted((SCRIPT/'Session').glob('*.cs')),
           *sorted((SCRIPT/'Network').glob('Voice*.cs')),SCRIPT/'Network/ProximityVoice.cs',SCRIPT/'Client/Flight.cs',
           SOUND,WEB,WEB.with_name('sampler.js'),ROOT/'Playtest/Host/Bridge.cs',*trace.BANK.glob('*.wav'),
           *WATCH.glob('*.cs'),trace.OUT/'live.jsonl.gz',trace.OUT/'inputs.json',ROOT/'Tests/TraceMix/run.py',
           ROOT/'Tests/ImpactRead/Native.cs',ROOT/'Tests/ImpactRead/run.py',ROOT/'Tests/MixFix/check.py',
           ROOT/'Tests/SoundDeck/offline.mjs',*mix.SINK.glob('*.cs'),*mix.SINK.glob('*.mjs'),mix.SINK/'check.py',
           HERE/'Fight.cs',HERE/'run.py',HERE/'offline.mjs',HERE/'battlewake.patch']
    return {p.relative_to(ROOT).as_posix():digest(p) for p in sorted(paths)}

def compare(before,after):
    assert all(before[k]==after[k] for k in ['normalizedWorldHash','radioHash','managedMaster'])
    for client in ('Unity','Flight'):
        for i in range(2):
            def untouched(report):
                return [v for v in report['clients'][client]['pairs'][i]['voices'] if v['name'] not in ('alarm','click','patch')]
            assert untouched(before)==untouched(after),('changed combat gain',client,i)
    for rate in RATES:
        a,b=[v['flightOffline'][rate]['delta'] for v in [before,after]]
        assert b['robot'][0]['vsRestDb']-a['robot'][0]['vsRestDb']>12
        for k in ('tear','breach','radio','impactL','impactR'):
            assert all(abs(x['rmsDb']-y['rmsDb'])<.2 for x,y in zip(a[k],b[k]) if x),(rate,k)
        assert all(y['rmsDb']>=x['rmsDb'] and y['peakHz']>=x['peakHz']+70 for x,y in zip(a['alarm'],b['alarm']))

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--live',action='store_true',help='check integrated sources as-is, without applying a patch')
    parser.add_argument('--out',help='save JSON and unnormalized, effects-only 48 kHz A/B to a fresh evidence subdirectory')
    args=parser.parse_args();OUT.mkdir(exist_ok=True,parents=True)
    if args.out:
        assert re.fullmatch('[A-Za-z0-9][A-Za-z0-9_-]{0,40}',args.out) and not (OUT/args.out).exists(),'need a fresh label'
    manifest=inputs();reports={};clips={}
    for name in (['live'] if args.live else ['before','after']):
        with tempfile.TemporaryDirectory(dir=OUT) as tmp:
            report,clip=render(Path(tmp),name!='before',args.live)
        assert len(clip)==48000*6*4
        reports[name]=report;clips[name]=clip
        result=report['flightOffline']['48000'];delta=result['delta']
        print(name,'robot',delta['robot'][0]['vsRestDb'],'dB vs rest, alarm',[d['peakHz'] for d in delta['alarm']],
              'Hz, Flight 4x peak',result['meter']['whole']['approx4xDb'],'dBFS',flush=True)
    if not args.live:
        compare(reports['before'],reports['after'])
        assert clips['before'][:48000*4]==clips['after'][:48000*4] and clips['before']!=clips['after']
    changed={p for p,v in inputs().items() if v!=manifest.get(p)}
    assert not changed,('inputs changed during run',changed)
    if args.out:
        dest=OUT/args.out;dest.mkdir()
        for name,clip in clips.items():
            path=dest/f'{name}.wav'
            with wave.open(str(path),'wb') as w:
                w.setparams((2,2,48000,0,'NONE','not compressed'));w.writeframes(clip)
            reports[name]['wavSha256']=digest(path)
        (dest/'report.json').write_text(json.dumps(dict(inputs=manifest,**reports),indent=2)+'\n',encoding='utf-8')
    print('PASS',report['worldCount'],'received worlds;',report['soundingsCount'],'Soundings +',report['mixFixCount'],
          'read-only MixFix controls/client; Unity managed API and device sink; Flight 44.1/48 kHz offline.')

if __name__=='__main__':main()
