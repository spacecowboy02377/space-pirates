"""Offline camera replay: link managed methods, load the real Flight stage, and never write to game sources."""
import argparse
import gzip
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import tempfile
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/FocusRelease'
REC = ROOT / 'Evidence/Breakup'
SRC = ROOT / 'Unity/Assets/Scripts'
STAGE = SRC / 'Client/OrbitalStage.cs'
WEB = ROOT / 'Playtest/src/stage.js'
PANEL = SRC / 'Session/Instruments.cs'
CORE = [p for group in ['Session', 'Simulation'] for p in sorted((SRC / group).glob('*.cs'))
        if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs')]
LENS = ROOT / 'Tests/Sightline/Platform.cs'
SIGHT = LENS.parent
TACTICAL = SRC / 'Client/TacticalDisplay.cs'
KIT = SRC / 'Client/StageKit.cs'
GLOBE = SRC / 'Client/GlobePose.cs'
PATCH = OUT / 'focus.patch'
TAPE = REC / 'tape.jsonl.gz'
SAMPLES = REC / 'samples.json'
ENGINE = Path(os.getenv('UnityData') or ElementTree.parse(
    ROOT/'Tests/UnityCompile/References/Directory.Build.props').findtext('.//UnityData')) / 'Managed/UnityEngine'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def section(s, start, stop):
    i = s.index(start)
    return s[i:s.index(stop, i)]


def method(s, name):
    return re.search(r'^        (?:internal |static )?(?:Vector3|void) '+name+r'\(.*?^        }', s, re.M | re.S)[0]


def linked(s):
    # Preserve the actual field declarations, pose, targeting, camera body and Draw call.
    # Only the art graph, mesh/HUD calls and native-only operations are replaced by CPU sinks.
    stage = s[STAGE]
    sig = re.search(r'public static Vector3 P\(V v\).*?;', s[KIT])[0]
    dispatch = section(stage, 'stations.Draw(w,s,self);', 'berth.Draw(w,s,self,dt);').split(';', 1)[1]
    return '\n'.join([
        'using System;using UnityEngine;using Solar;using static UnityEngine.Mathf;using static StageKit;',
        'using Quaternion=Rotation;using Transform=PoseNode;',
        'static class StageKit { '+sig+' }', 'partial class Capture {',
        section(stage, '        readonly List<int> delete=', '        public OrbitalStage(').split('\n', 1)[1],
        method(stage, 'Pose'), method(stage, 'DuelFrame'), method(stage, 'FrameCamera'), method(s[TACTICAL], 'Tracked'),
        'void DrawLens(World w,Hand self,Ship s,Readout ui,float dt,bool input,bool focus){', dispatch, '}', '}'
    ])


def patched(original):
    """Strictly validate and apply every source hunk in memory only."""
    src = dict(original)
    files = PATCH.read_text('utf-8').split('--- a/')[1:]
    assert files
    for chunk in files:
        h, *hunks = chunk.split('@@ -')
        name, dest = h.splitlines()
        path = ROOT / name
        assert dest == '+++ b/'+name and path in (STAGE, WEB, PANEL) and hunks
        old = src[path].splitlines(True)
        new, start = [], 0
        for hunk in hunks:
            header, *body = hunk.splitlines(True)
            at, count, to, size = map(int, re.fullmatch(r'(\d+),(\d+) \+(\d+),(\d+) @@\n', header).groups())
            before = [l[1:] for l in body if l[0] in ' -']
            after = [l[1:] for l in body if l[0] in ' +']
            assert len(before) == count and len(after) == size and at > start
            assert old[at-1:at-1+count] == before, f'{name}:{at} source changed; rebase patch'
            new.extend(old[start:at-1])
            assert len(new) == to-1
            new.extend(after)
            start = at-1+count
        src[path] = ''.join(new+old[start:])
    return src


def latest(path, suffix):
    return max((p for p in path.glob('8.*') if (p/suffix).exists()),
               key=lambda p: tuple(map(int, p.name.split('.')))) / suffix


def probe(work, src):
    env = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_HOME=str(work),
               DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_EnableDiagnostics='0', DOTNET_PROCESSOR_COUNT='2')
    def call(*args, data=None):
        result = subprocess.run(args, cwd=work, env=env, input=data, capture_output=True, timeout=75)
        if result.returncode or result.stderr:
            raise RuntimeError(f'{args[0]} exit {result.returncode}: '+(result.stderr or result.stdout)[:2500].decode('utf-8','replace'))
        return result.stdout
    def write(name, text):
        (work/name).write_text(text, encoding='utf-8', newline='\n')
    for p in CORE+[GLOBE]:
        write(p.name, src[p])
    write('Lens.cs', src[LENS].split('    Capture f=>this;')[0]+'}\n')
    write('Camera.cs', linked(src))
    write('changes.json', json.dumps({WEB.as_uri():src[WEB]}))
    net = Path(shutil.which('dotnet')).parent
    compiler = latest(net/'sdk', 'Roslyn/bincore/csc.dll')
    refs = sorted(latest(net/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll'))
    refs += [ENGINE/'UnityEngine.CoreModule.dll']
    write('compile.rsp','\n'.join(['-nologo','-nostdlib+','-langversion:9','-warnaserror+','-optimize+',
        '-out:Replay.dll', *[f'-r:"{p}"' for p in refs], *[p.name for p in sorted(work.glob('*.cs'))], f'"{HERE/"Replay.cs"}"']))
    write('Replay.runtimeconfig.json',json.dumps({'runtimeOptions':{'tfm':'net8.0',
        'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    logs = call('dotnet', compiler, '-noconfig', '@compile.rsp')
    if logs: raise RuntimeError(logs.decode())
    # Compile, but do not run, the old direct-FrameCamera caller via its own read-only linker.
    write('Compatibility.cs', runpy.run_path(str(SIGHT/'run.py'))['link'](src))
    write('compat.rsp', '\n'.join(['-nologo','-nostdlib+','-langversion:9','-warnaserror+','-optimize+',
        '-out:Compatibility.dll', *[f'-r:"{p}"' for p in refs+[ENGINE/'UnityEngine.TextRenderingModule.dll']],
        *[p.name for p in CORE+[GLOBE]], 'Compatibility.cs', f'"{LENS}"', f'"{SIGHT/"Scenarios.cs"}"']))
    logs = call('dotnet', compiler, '-noconfig', '@compat.rsp')
    if logs: raise RuntimeError(logs.decode())
    def record():
        feed = call('dotnet', 'Replay.dll', ENGINE, TAPE)
        return call('node', '--disable-warning=ExperimentalWarning', HERE/'measure.mjs', SAMPLES, data=feed)
    raw = record()
    assert raw == record(), 'replay not repeatable'
    return dict(json.loads(raw), sightlineCompile=True)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--current', action='store_true', help='exercise the live source tree as-is (red before integration)')
    args = cli.parse_args()
    meta = json.loads((REC/'managed.json').read_bytes())
    assert sha(TAPE) == meta['gzip'] and len(gzip.decompress(TAPE.read_bytes()).splitlines()) == meta['rows']
    OUT.mkdir(exist_ok=True, parents=True)
    files = CORE+[STAGE, WEB, KIT, TACTICAL, LENS, GLOBE, SRC/'Client/CanvasHud.cs']
    inputs = set(files + [TAPE, SAMPLES, ROOT/'Tests/Parallax/sink.mjs', ROOT/'Tests/Sightline/loader.mjs',
                          SIGHT/'run.py', SIGHT/'Scenarios.cs', HERE/'run.py', HERE/'measure.mjs', HERE/'Replay.cs'] + sorted(WEB.parent.glob('*.js')))
    if not args.current: inputs.add(PATCH)
    def hashes(): return {p.relative_to(ROOT).as_posix():sha(p) for p in sorted(inputs)}
    initial = hashes()
    original = {p:p.read_text('utf-8-sig') for p in files}
    plans = {'current':original} if args.current else {'before':original, 'patched':patched(original)}
    runs = {}
    for name, src in plans.items():
        with tempfile.TemporaryDirectory(dir=OUT, prefix='cpu-') as place:
            runs[name] = r = probe(Path(place), src)
        for client, branches in r['loss'].items():
            print(name, client, ' '.join(f"{k}: {s['pan']:.4f} deg, in frame={s['visible']}" for k,s in branches.items()))
        print(name, r['frames'], 'paired frames,', len(r['failures']), 'failures:', r['failures'][:10])
    if not args.current:
        before, after = runs['before'], runs['patched']
        assert before['stimulus'] == after['stimulus'], 'gameplay state or HUD target changed'
        assert before['controls'] == after['controls'], 'control pose regression'
        for client in before['loss'].values():
            for k in ('hit','air'): assert 145 < client[k]['pan'] < 155 and not client[k]['visible']
    assert initial == hashes(), 'inputs changed while running; retry'
    dest = 'current.json' if args.current else 'comparison.json'
    (OUT/dest).write_text(json.dumps(dict(repeats=2, runs=runs, inputs=initial), indent=2)+'\n', encoding='utf-8')
    return int(bool(r['failures']))


if __name__ == '__main__':
    raise SystemExit(main())
