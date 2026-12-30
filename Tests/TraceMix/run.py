"""Run offline CPU command→wire→voice regression from the repository root."""
import argparse
import gzip
import hashlib
import json
from collections import defaultdict
from pathlib import Path
import shutil
import sys
import tempfile
import wave

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/TraceMix'
SRC = ROOT / 'Unity/Assets/Scripts'
BANK = ROOT / 'Unity/Assets/Resources/Foley'
SOUND = SRC / 'Client/Soundings.cs'
GUNS = SRC / 'Simulation/Guns.cs'
DAMAGE = SRC / 'Simulation/Damage.cs'
PRIOR = ROOT / 'Tests/ImpactRead/impact.patch'
SOURCES = sorted((SRC / 'Simulation').glob('*.cs')) + [p for p in sorted((SRC / 'Session').glob('*.cs'))
            if p.stem not in {'Direct', 'SoloSlot', 'VoyageFile'}] + [SOUND, HERE / 'Trace.cs']
sys.path.insert(0, str(ROOT))
from Tests.TraceMix.audit import require, compare_clients, report
from Tests.ImpactRead.run import run, between  # subprocess env pinned to the test directory, no restore


def text(path):
    return path.read_text(encoding='utf-8-sig')


def manifest():
    files = [*SOURCES, PRIOR, *BANK.glob('*.wav'), *HERE.glob('*.py'), HERE / 'flight.mjs']
    files += [ROOT / name for name in ('Tests/ImpactRead/run.py', 'Tests/ImpactRead/Native.cs',
              'Tests/Soundings/Probe.cs', 'Tests/Soundings/web.mjs', 'Playtest/src/audio.js', 'Playtest/src/sampler.js')]
    return {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(files)}


def devices(work):
    # Reuse only the device adapters, never their old fixtures. Validate the PCM
    # assumptions used for both CPU clocks before accepting a voice measurement.
    for src in BANK.glob('*.wav'):
        with wave.open(str(src)) as pcm:
            require((pcm.getframerate(), pcm.getnchannels(), pcm.getsampwidth(), pcm.getnframes()*2+44) ==
                    (48000, 1, 2, src.stat().st_size), src, 'unexpected PCM layout')
            require(any(pcm.readframes(pcm.getnframes())), src, 'silent asset')
        dest = work / src.relative_to(ROOT)
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dest)
    stub = text(ROOT / 'Tests/Soundings/Probe.cs').split('class Probe {')[0]
    marker = 'clip = c; scale = gain; start = AudioSettings.dspTime;'
    require(stub.count(marker) == 1, 'managed sink changed')
    (work/'Device.cs').write_text(stub.replace(marker, marker+' Ear.Started(this);'), encoding='utf-8')
    web = text(ROOT/'Tests/Soundings/web.mjs').split('// Packet playback')[0]
    (work/'device.mjs').write_text(web.replace("import {Foley} from '../../Playtest/src/audio.js';", ''), encoding='utf-8')
    # Second selection-only witness. The live bus itself is compiled straight
    # from the original Soundings.cs, not from an extracted or modified copy.
    stub = between(text(ROOT/'Tests/ImpactRead/Native.cs'), '    partial class Cues {', '    partial class Labels {')
    draw = between(text(SOUND), '        static int Danger(', '        public void Dispose()')
    (work/'Cues.cs').write_text('using System;using System.Collections.Generic;using UnityEngine;namespace Solar {\n'
                               + stub + 'partial class Cues {\n' + draw + '}}\n', encoding='utf-8')


def control(work, variant):
    # Separate, one-variable counterfactuals. Fixture commands and the two sound
    # clients never change. All replacement compilands die with the scratch dir.
    if variant == 'live':
        return {}
    source = DAMAGE if variant == 'priority' else GUNS
    body = text(source)
    if variant == 'labelsOff':
        removed = [line[1:] for line in text(PRIOR).splitlines() if line.startswith('- ')]
        for prefix in ('Say(s,Sound[kind]', 'Say(owner,shield?'):
            old, = [line for line in removed if line.strip().startswith(prefix)]
            current, = [line for line in body.splitlines() if line.strip().startswith(prefix)]
            body = body.replace(current, old)
        post, = [line for line in body.splitlines() if 'string postName=' in line]
        body = body.replace(post, '')
    elif variant == 'withoutMiss':
        dispatch = between(body, '                else if(b.gunner>0', '                shots.RemoveAt(i);')
        require(dispatch.count('Say(') == 1 and '"miss"' in dispatch, 'miss path changed')
        body = body.replace(dispatch, '')
    elif variant == 'priority':
        # Same IDs, cap and consumers. Sacrifice a text-only miss rather than
        # a still-fresh signal; don't preserve an old head beyond the sound window.
        original = 'if(events.Count>24)events.RemoveAt(0);'
        if original not in body:
            return {}  # once production changes, run the contract on that implementation
        body = body.replace(original, '''if(events.Count>24){
                int i=frame-events[0].frame<=12?events.FindIndex(e=>e.kind=="miss"):-1;
                events.RemoveAt(i<0?0:i);
            }''')
    else:
        raise ValueError(variant)
    require(body != text(source), 'empty control', variant)
    staged = work / (variant + '.cs')
    staged.write_text(body, encoding='utf-8')
    return {source: staged}


def compile_probe(work, variant):
    overrides = control(work, variant)
    version, home = run(work, 'dotnet', '--list-sdks').strip().splitlines()[-1].split(' [')
    base = Path(home.rstrip(']'))
    csc = base / version / 'Roslyn/bincore/csc.dll'
    pack = max((base.parent / 'packs/Microsoft.NETCore.App.Ref').glob('8.*'), key=lambda p: tuple(map(int,p.name.split('.'))))
    opts = ['-nologo', '-nostdlib+', '-langversion:12', '-warnaserror+', '-optimize+', '-target:exe', '-out:Trace.dll']
    opts += [f'-r:"{p}"' for p in sorted((pack/'ref/net8.0').glob('*.dll'))]
    opts += [f'"{overrides.get(p, p)}"' for p in SOURCES] + ['Device.cs', 'Cues.cs']
    (work/'args.rsp').write_text('\n'.join(opts), encoding='utf-8')
    run(work, 'dotnet', csc, '-noconfig', '@args.rsp')
    (work/'Trace.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
             'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))


def parse(tape, flight):
    shots = defaultdict(list)
    views = []
    for row in map(json.loads, tape.splitlines()):
        if 'w' in row:
            views.append(row)
        else:
            shots[row['test']].append(row)
    for values in shots.values():
        values.sort(key=lambda s:s['id'])
    client = list(map(json.loads, flight.splitlines()))
    cases, counts = compare_clients(views, client)
    require(set(cases) == set(shots), 'fixture missing commands')
    return cases, dict(shots), counts, client


def capture(work, variant):
    compile_probe(work, variant)
    tape = run(work, 'dotnet', 'Trace.dll').replace('\r\n', '\n')
    (work/'tape.jsonl').write_text(tape, encoding='utf-8', newline='\n')
    flight = run(work, 'node', HERE/'flight.mjs').replace('\r\n', '\n')
    return tape, flight


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--verify', action='store_true', help='recompute from the archived observations only')
    parser.add_argument('--strict', action='store_true', help='exit 2 on a live selection or delivery regression')
    args = parser.parse_args()
    OUT.mkdir(exist_ok=True, parents=True)
    digest = manifest()
    variants = ('live', 'labelsOff', 'withoutMiss', 'priority')
    results, files = {}, {}
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work = Path(tmp)
        if not args.verify:
            devices(work)
        for variant in variants:
            paths = [variant+suffix+'.jsonl.gz' for suffix in ('', '.flight')]
            if args.verify:
                streams = [gzip.decompress((OUT / name).read_bytes()).decode() for name in paths]
            else:
                streams = capture(work, variant)
            for name, data in zip(paths, streams, strict=True):
                files[name] = hashlib.sha256(data.encode()).hexdigest()
                if not args.verify:
                    (work/name).write_bytes(gzip.compress(data.encode(), mtime=0))
            results[variant] = parse(*streams)
            print(variant, results[variant][2], flush=True)
        summary = report(**results)
        require(digest == manifest(), 'source drift')
        docs = {'inputs.json':dict(inputs=digest, uncompressed=files),'report.json':summary}
        for name, data in docs.items():
            if args.verify:
                require(json.loads(text(OUT/name)) == data, 'stale archive', name)
            else:
                (work/name).write_text(json.dumps(data, indent=2, ensure_ascii=False)+'\n', encoding='utf-8', newline='\n')
        if not args.verify:
            for name in [*files, *docs]:
                (work/name).replace(OUT/name)
        print('Verified' if args.verify else 'Recorded', summary['summary'])
        return 2 if args.strict and summary['lostCues'] else 0


if __name__ == '__main__':
    raise SystemExit(main())
