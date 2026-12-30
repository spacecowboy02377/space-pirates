"""Offline TraceMix listener regression; no game build, sockets, save or audio device."""
import base64
import gzip
import hashlib
import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile

import numpy as np

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT))
from Tests.Soundings import check as bank
from Tests.TraceMix import run as trace

OUT = ROOT/'Evidence/MixFix'
SINK = ROOT/'Tests/Soundings'
# Actual occupied stations in the same four-hull TraceMix recording. Replay one
# dropped packet at the helm; in queued, two intact deliveries share a DSP tick.
SEATS = {'helm': (1, 243), 'cabin': (-2, 240), 'gun1': (5, 240), 'gun3': (9, 240),
         'gun5': (10, 240), 'queued': (5, 240)}


def scenes():
    name = 'live.jsonl.gz'
    raw = gzip.decompress((trace.OUT/name).read_bytes())
    assert hashlib.sha256(raw).hexdigest() == json.loads(trace.text(trace.OUT/'inputs.json'))['uncompressed'][name]
    tape = {r['w']['frame']:r['w'] for r in map(json.loads, raw.splitlines())
            if r['test']=='broadside-fast' and 'w' in r}
    assert any(e['kind']=='missile' and e['id']==58 for e in tape[237]['events'])
    assert not any(e['id']==56 for e in tape[240]['events'])  # don't restore from a shot
    tests = {}
    for key, (hand, end) in SEATS.items():
        frames = [213, 219, 225, 231, 237, end]
        tests[key] = [dict(world=tape[f], listener=hand, time=((end if key=='queued' and f==237 else f)-213)/30)
                      for f in frames]
        tests[key][0]['start'] = True
    # Original TraceMix gunner: the expendable laser has only 22 ms left.
    # Don't discard a live right contact just to save that tail.
    tests['gunner'] = [dict(t,listener=2) for t in tests['cabin']]
    tests['unskipped'] = [dict(world=tape[f],listener=5,time=(f-183)/30) for f in range(183,241,3)]
    tests['unskipped'][0]['start'] = True
    # Alert + active volley -> repeat -> new voyage with a recent history entry.
    dock = dict(world=bank.cases['dock'][-1]['world'], listener=8, time=.92, start=True)
    tests['restart'] = [*tests['gun1'],dict(tests['gun1'][-1],time=.91),dock,dict(time=.93,stop=True)]
    return tests


def compile_cs(work, target, sources, *extra):
    version, home = trace.run(work, 'dotnet', '--list-sdks').strip().splitlines()[-1].split(' [')
    base = Path(home.rstrip(']'))
    compiler = base/version/'Roslyn/bincore/csc.dll'
    ref = max((base.parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'), key=lambda p:tuple(map(int,p.name.split('.'))))
    args = ['-nologo','-nostdlib+','-warnaserror+','-optimize+','-target:exe', '-out:'+target+'.dll', *extra]
    args += [f'-r:"{p}"' for p in sorted((ref/'ref/net8.0').glob('*.dll'))] + [f'"{p}"' for p in sources]
    (work/'args.rsp').write_text('\n'.join(args), encoding='utf-8')
    trace.run(work,'dotnet',compiler,'-noconfig','@args.rsp')
    (work/(target+'.runtimeconfig.json')).write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
        'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))


def playback(work, tests):
    trace.devices(work)
    # Select the listener by ID at the two test device boundaries, without
    # modifying either mixer or even reordering a received world's people.
    def adapt(source, old, new):
        assert source.count(old)==1, old
        return source.replace(old,new)
    cs = adapt(trace.text(SINK/'Probe.cs'), 'world.people[0]',
               'tick.TryGetProperty("listener",out var id)?world.Player(id.GetInt32()):world.people[0]')
    (work/'Probe.cs').write_text(cs,encoding='utf-8')
    compile_cs(work, 'Mix', [*sorted((trace.SRC/'Simulation').glob('*.cs')),trace.SOUND,'Probe.cs'], '-langversion:9')
    js = adapt(trace.text(SINK/'web.mjs'), '../../Playtest/src/audio.js', (ROOT/'Playtest/src/audio.js').as_uri())
    js = adapt(js,'time,start,world:w','time,start,listener,world:w')
    js = adapt(js,'const h=w.people[0]', 'const h=listener?w.people.find(p=>p.id===listener):w.people[0]')
    (work/'web.mjs').write_text(js,encoding='utf-8')
    payload = json.dumps(list(tests.values())).encode()
    result = {}
    for label, cmd in [('Flight',['node','web.mjs']), ('Unity',['dotnet','Mix.dll'])]:
        env = dict(os.environ,DOTNET_EnableDiagnostics='0',DOTNET_CLI_HOME=str(work),DOTNET_CLI_TELEMETRY_OPTOUT='1')
        p = subprocess.run(cmd,cwd=work,input=payload,env=env,stdout=subprocess.PIPE,check=True)
        states = iter(map(json.loads,p.stdout.splitlines()))
        result[label] = {key:[next(states) for _ in case] for key,case in tests.items()}
        assert next(states,None) is None
    return result


def radio(work):
    # Private RadioWatch: actual ProximityVoice, VoicePacket, Flight and Bridge,
    # with synthetic hardware and in-memory transport. No shared obj/bin or restore.
    watch = ROOT/'Tests/RadioWatch'
    lab = trace.text(watch/'Lab.cs')
    assert lab.count('First=pcm[0]')==1
    lab = lab.replace('public float First;', 'public float First; public float[] Pcm;')
    lab = lab.replace('First=pcm[0]', 'Pcm=pcm.ToArray(); First=pcm[0]')
    (work/'Lab.cs').write_text(lab,encoding='utf-8')
    namespaces = ['System','System.IO','System.Collections.Generic','System.Linq','System.Threading','System.Threading.Tasks']
    (work/'Imports.cs').write_text(''.join(f'global using {s};\n' for s in namespaces))
    src = trace.SRC
    sources = [*sorted((src/'Simulation').glob('*.cs')), *sorted((src/'Session').glob('*.cs')),
               src/'Client/Flight.cs',src/'Network/ProximityVoice.cs',*sorted((src/'Network').glob('Voice*.cs')),
               ROOT/'Playtest/Host/Bridge.cs', *(p for p in sorted(watch.glob('*.cs')) if p.name!='Lab.cs'),
               'Lab.cs','Imports.cs',HERE/'Radio.cs']
    compile_cs(work,'Radio',sources,'-define:ENABLE_LEGACY_INPUT_MANAGER;DIRECT','-main:MixRadio','-langversion:12')
    def run(*args):
        return trace.run(work,'dotnet','Radio.dll',*args)
    blocks = json.loads(run('--mix'))
    assert len(blocks)==24
    gates = run('--strict').splitlines()
    gates += trace.run(work,'node',watch/'worklet.mjs').splitlines()
    pipe = subprocess.run(['node','--no-warnings','--experimental-vm-modules',watch/'web.mjs','--strict'],
                          input=run('--bridge').encode(),cwd=work,stdout=subprocess.PIPE,check=True)
    gates += pipe.stdout.decode().splitlines()
    assert gates and all(line.startswith('PASS ') for line in gates), gates
    return blocks, gates


def continuity(data):
    lost = []
    for label, rows in data.items():
        last, repeat, fresh, stop = rows['restart'][-4:]
        assert bank.voice(last,'alarm')['gain']>.08 and len(bank.shots(last))==9
        assert bank.shots(last)==bank.shots(repeat) and not bank.shots(fresh) and not stop
        assert len(fresh)==2 and all(a['loop'] and a['gain']==0 for a in fresh)
        assert bank.voice(rows['unskipped'][-1],'missile')['pan']<-.7
        right = [v['name'] for v in rows['gunner'][-1] if v['pan']>0 and v['start']==.9]
        assert sorted(right)==['breach','breach','impact','impact'], (label,'lost contact to spent laser',right)
        for key in SEATS:
            before, after = rows[key][-2:]
            missile = bank.voice(before,'missile')
            assert missile['pan']<-.7 and missile['gain']>0
            assert sum(a['gain'] for a in bank.shots(after) if a['name']!='alarm')<=1.00001
            for kind in ['impact','breach']:
                assert any(v['name']==kind and v['pan']>0 and v['gain']>0 for v in after), (key,kind)
            for old in [a for a in before if a['pan']<0 and a['name'] in ('missile','breach','impact')]:
                same = [v for v in after if all(v[k]==old[k] for k in ('name','pan','pitch','start'))]
                if not same:
                    lost.append((label,key,old['name']))
                else:
                    assert 0 < same[0]['gain'] <= old['gain']
    assert not lost, ('distinct port voices cut by duplicate starboard layers', lost)


def radio_stem(blocks, label):
    # The same synthetic samples were checked at ProximityVoice.SetData and the
    # Bridge boundary. Resample only for this common linear, pre-master reference.
    rate = bank.rate
    result = np.zeros((2, rate))
    for row in blocks:
        packet = base64.b64decode(row['body'])
        _, gain, pan = struct.unpack_from('<iff',packet)
        raw = np.frombuffer(packet,'<i2',offset=12)/32768
        t = np.arange(rate//50)*16000/rate
        mono = np.interp(t,np.arange(len(raw)),raw)*gain
        angle = (1+pan)*np.pi/4
        # Native lead 40 ms, Flight lead 45 ms (checked in offline.mjs).
        i = round(rate*(row['start']-.04+(.005 if label=='Flight' else 0)))
        result[:,i:i+len(t)] += np.array([np.cos(angle),np.sin(angle)])[:,None]*mono
    return result


def reference(rows, t, speech):
    # Use actual asset phases, traced EQ, pan and settled gains. Evaluate the
    # second delivery onwards with no subsequent orders. No limiter credit.
    offset = round(t*bank.rate)
    def stem(match):
        selected = [a for a in rows if match(a)]
        return bank.reference(selected,origin=0)[:,offset:offset+bank.rate]
    beds = stem(lambda a:a['loop'])
    missile = stem(lambda a:a['name']=='missile')
    breach = stem(lambda a:a['name']=='breach' and a['pan']<0)
    impact = stem(lambda a:a['name']=='impact' and a['pan']>0)
    alarm = stem(lambda a:a['name']=='alarm')
    total = stem(lambda _:True)+speech
    assert np.isfinite(total).all() and np.max(np.abs(total))<1
    peak = bank.db(max(bank.tp(c) for c in total))
    assert peak < 0
    def margin(signal):
        return bank.db(bank.rms50(signal)/bank.rms50(beds))
    def relative(signal):
        span = slice(0,bank.rate//5)
        return bank.db(np.linalg.norm(signal[:,span])/np.linalg.norm((total-signal)[:,span]))
    assert margin(missile)>8 and margin(breach)>0 and margin(impact)>10 and relative(speech)>-12
    return dict(estimated4xPeakDb=peak,missileOverBeds50msDb=margin(missile),
                portBreachOverBeds50msDb=margin(breach),portBreachVsRest200msDb=relative(breach),
                impactOverBeds50msDb=margin(impact),missileVsRest200msDb=relative(missile),
                radioVsRest200msDb=relative(speech),alarmVsRest200msDb=relative(alarm) if alarm.any() else None)


def render_web(work, tests, blocks):
    selection = {k:tests[k] for k in ('helm','gun1','queued')}
    payload = dict(rows=selection,quiet=tests['restart'][-2],blocks=blocks)
    env = dict(os.environ,TMP=str(work),TEMP=str(work),TMPDIR=str(work))
    p = subprocess.run(['node',HERE/'offline.mjs'],input=json.dumps(payload).encode(),env=env,cwd=work,
                       stdout=subprocess.PIPE,check=True)
    result = json.loads(p.stdout)
    for hz in ('44100','48000'):
        for key in selection:
            row = result[hz][key]
            assert row['voiceStarts']==len(blocks) and row['newSessionNonzero']==0
            for kind in (['missile','radio'] if key=='helm' else ['missile','breach','radio','alarm']):
                assert row['ab'][kind]['deltaRmsDb'] > -55, (key,kind,'missing destination contribution')
    return result


def measurements(label, rows, tests, blocks):
    speech = radio_stem(blocks,label)
    old = json.loads(trace.text(OUT/'before.json'))['states'][label]
    result = {}
    for key, (listener, frame) in SEATS.items():
        a,b = old[key]
        previous,state = rows[key][-2:]
        assert bank.shots(previous)==bank.shots(a), (label,key,'mismatched before control')
        assert [v for v in state if v['name']=='alarm']==[v for v in b if v['name']=='alarm']
        def port(xs):
            return {v['name'] for v in xs if v['pan']<0 and v['name'] in ('missile','breach','impact')}
        missing = sorted(port(a)-port(b))
        assert 'missile' in missing and not port(previous)-port(state)
        values = reference(state,tests[key][-1]['time'],speech)
        result[key] = dict(listener=listener,frame=frame,cutBefore=missing,cutAfter=sorted(port(previous)-port(state)),**values)
    return result


def inputs():
    paths = [ROOT/'Playtest/src'/name for name in ('audio.js','flight.js','sampler.js','pcm.js')]
    paths += [trace.SOUND,trace.SRC/'Client/Flight.cs',trace.SRC/'Network/ProximityVoice.cs',
              *sorted((trace.SRC/'Session').glob('*.cs')),*sorted((trace.SRC/'Simulation').glob('*.cs')),
              ROOT/'Tests/TraceMix/run.py',ROOT/'Tests/ImpactRead/run.py',
              *sorted((trace.SRC/'Network').glob('Voice*.cs')),ROOT/'Playtest/Host/Bridge.cs',
              trace.OUT/'live.jsonl.gz',OUT/'before.json',ROOT/'Tests/SoundDeck/offline.mjs',
              *sorted(trace.BANK.glob('*.wav'))]
    for folder in (SINK,HERE,ROOT/'Tests/RadioWatch'):
        paths.extend(p for p in folder.iterdir() if p.suffix in ('.cs','.py','.mjs'))
    return {p.relative_to(ROOT).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(paths)}


def main():
    OUT.mkdir(exist_ok=True,parents=True)
    digest = inputs()
    tests = scenes()
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work = Path(tmp)
        data = playback(work,{**tests,**bank.cases})
        continuity(data)
        base = {label:bank.verify({k:rows[k] for k in bank.cases}) for label,rows in data.items()}
        print('PASS: two mixers;',len(bank.cases),'Soundings cases and',len(tests),'broadside checks each',flush=True)
        blocks, gates = radio(work)
        print('PASS:',len(gates),'radio checks;',len(blocks),'synthetic routed packets',flush=True)
        linear = {label:measurements(label,rows,tests,blocks) for label,rows in data.items()}
        browser = render_web(work,tests,blocks)
        print('PASS: compressed Flight destination at 44.1 and 48 kHz, post-load reference for both clients')
        report = dict(soundings=base,traceMix=linear,flightOffline=browser,radioChecks=gates,sha256=digest)
        assert inputs()==digest, 'inputs changed during run'
        tmpfile = work/'report.json'
        tmpfile.write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
        tmpfile.replace(OUT/'report.json')


if __name__=='__main__':
    main()
