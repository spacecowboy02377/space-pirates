"""Isolated, offline reaction-window measurement. Run with python -B."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / HERE.name
SRC = ROOT / 'Unity/Assets/Scripts'
FLIGHT = ROOT / 'Playtest/src'


def fingerprint():
    files = [*HERE.glob('*.py'), *HERE.glob('*.mjs'), *HERE.glob('*.cs*'),
             *(SRC / 'Simulation').glob('*.cs'), *(SRC / 'Session').glob('*.cs'),
             SRC / 'Network/Wire.cs', SRC / 'Client/Salvos.cs', SRC / 'Client/Flight.cs',
             SRC / 'Client/InterceptField.cs', SRC / 'Client/CanvasHud.cs', FLIGHT / 'intercept-field.js',
             ROOT / 'Playtest/Host/Bridge.cs', ROOT / 'Playtest/node_modules/three/build/three.module.js',
             *(FLIGHT / s for s in ('flight.js','stage.js','salvos.js','assets.js','globe-pose.js','ships.js','hud.js','audio.js'))]
    return {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(files)}


def build(work):
    env = os.environ.copy()
    for key in ('DOTNET_CLI_HOME','HOME','USERPROFILE','APPDATA','LOCALAPPDATA','NUGET_PACKAGES',
                'NUGET_HTTP_CACHE_PATH','NUGET_PLUGINS_CACHE_PATH','NUGET_SCRATCH','TEMP','TMP','TMPDIR'):
        folder = work / key
        folder.mkdir()
        env[key] = str(folder)
    env.update(DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
               MSBuildEnableWorkloadResolver='false', MSBUILDDISABLENODEREUSE='1', DOTNET_EnableDiagnostics='0',
               DOTNET_CLI_USE_MSBUILD_SERVER='0', DOTNET_PROCESSOR_COUNT='2')
    for src in HERE.glob('*.cs*'):
        shutil.copyfile(src, work / src.name)
    (work / 'empty').mkdir()
    # Project-local SDK selection lives only in the disposable staging tree.
    (work / 'global.json').write_text('{"sdk":{"version":"8.0.100","rollForward":"latestFeature"}}')
    cmd = dict(env=env, cwd=work, text=True, encoding='utf-8')
    sdk = subprocess.check_output(['dotnet','--version'], **cmd).strip()
    assert sdk.startswith('8.'), sdk
    output = work / 'artifacts'
    subprocess.run(['dotnet','build','FireWindow.csproj','--artifacts-path',output,'--disable-build-servers',
                    '-c','Release','-v:q','-m:1','-p:Scripts='+str(SRC)],check=True,**cmd)
    return cmd, output / 'bin/FireWindow/release/FireWindow.dll', sdk


def read_cues(cmd, name):
    stream = subprocess.check_output(['node','--disable-warning=ExperimentalWarning',HERE/'cues.mjs',name],**cmd)
    return [json.loads(line) for line in stream.splitlines()]


def measure(work, cmd, dll, step):
    from itertools import product
    from windows import HULLS,KIND,RTTS,PHASES,queue,evaluate,replays,SAMPLES
    from check import verify,validate_raid,guidance,independent_pumps

    independent_pumps()
    subprocess.run(['dotnet',dll,str(step)],check=True,**cmd)
    rows={}
    for rec in read_cues(cmd,'samples.jsonl'):
        key=tuple(rec[k] for k in ('design','kind','metres','phase'))
        assert key not in rows
        rows[key]=rec
    ds=range(40,541,step)
    results=evaluate(rows,ds)
    verify(rows,results,queue,set(product(HULLS,KIND,ds,PHASES)))
    requests = replays(rows,results)
    (work/'orders.txt').write_text('\n'.join(requests)+'\n',encoding='utf-8')
    data=subprocess.check_output(['dotnet',dll,'replay'],**cmd)
    checks=[]
    for (command,intent),line in zip(requests.items(),data.splitlines(),strict=True):
        v=json.loads(line)
        assert command==f"{v['design']} {KIND[v['kind']]} {v['metres']} {v['phase']} {v['after']} {v['key']} {v['packet']}"
        assert v['Deflected']==intent['expected'] and v['Hit']!=intent['expected'],(v,intent)
        checks.append({**intent,**v})
    delays = sorted({-1}.union(*(queue(r,250,60,n) for r in RTTS for n in SAMPLES)))
    trials = subprocess.check_output(['dotnet',dll,'raid',*map(str,delays)],**cmd)
    (work/'raid.jsonl').write_text(trials,encoding='utf-8')
    raid={(v['design'],v['delay']):v for v in read_cues(cmd,'raid.jsonl')}
    validate_raid(raid,delays)
    print(f'{len(rows)} cases; {len(results)} timing rows; {len(checks)} queued controls; {len(raid)} fresh Raid runs.',flush=True)
    if step==1:guidance(rows,results,checks)
    return rows,results,checks,raid


def main():
    if not __debug__:raise SystemExit('Do not use python -O')
    from report import artifacts
    from check import check_saved
    parser = argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group()
    mode.add_argument('--quick',action='store_true',help='private 10 m smoke sweep; no published files')
    mode.add_argument('--publish',action='store_true',help='create evidence once; never replace it')
    mode.add_argument('--compare',action='store_true',help='compare a new run against the existing proof, read-only')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if args.publish and any(p.is_file() for p in OUT.iterdir()):
        parser.error('proof already exists; use --compare')
    before=fingerprint()
    with tempfile.TemporaryDirectory(dir=OUT,prefix='private-') as temp:
        work=Path(temp)
        cmd,dll,sdk=build(work)
        node=subprocess.check_output(['node','--version'],**cmd).strip()
        result=measure(work,cmd,dll,10 if args.quick else 1)
        assert before==fingerprint(), 'inputs changed during run'
        if args.quick:return
        data=artifacts(*result,sdk,node,before)
        proof=work/'proof';proof.mkdir()
        for name,content in data.items():(proof/name).write_bytes(content)
        check_saved(proof)
        if args.publish:
            for name in data:
                with (OUT/name).open('xb') as sink:sink.write(data[name])
            check_saved(OUT)
        elif args.compare:
            check_saved(OUT)
            for name,content in data.items():
                assert (OUT/name).read_bytes()==content, f'changed: {name}'
            print('Every artifact, source digest and result matched.')
        else:
            import sys
            sys.stdout.reconfigure(encoding='utf-8')
            print(data['summary.md'].decode())


if __name__=='__main__':
    main()