"""Offline native menu: real Flight/CanvasHud, the managed BerthRepair GUI and in-memory Wire.
Run python -B Tests/OwnHands/check.py [--full] [--record NAME] from the workspace.
--full also compiles a private copy of UnityCompile against the installed editor APIs.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile

from PIL import ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/OwnHands'
SRC = Path('Unity/Assets/Scripts')
HUD = SRC / 'Client/CanvasHud.cs'
NET = Path(shutil.which('dotnet')).parent
FIXTURE = runpy.run_path(str(ROOT / 'Tests/BerthRepair/run.py'))


def sources(full):
    paths = ['Tests/RadioWatch/Lab.cs', 'Tests/NativeLayout/Surface.cs', 'Tests/NativeLayout/Lens.cs',
             'Tests/OwnHands/Probe.cs', 'Tests/BerthRepair/run.py', 'Tests/OwnHands/check.py']
    paths = [Path(p) for p in paths]
    for folder in ('Simulation', 'Session', 'Network', 'Client', 'Art', 'Rendering'):
        paths.extend(p.relative_to(ROOT) for p in (ROOT / SRC / folder).glob('*.cs'))
    if full:
        project = Path('Tests/UnityCompile')
        paths.extend(p.relative_to(ROOT) for p in (ROOT / 'Tests/NativeLayout').glob('*.cs'))
        paths.append(Path('Tests/NativeLayout/check.py'))
        paths.extend([project / 'Player.csproj', project / 'References/Directory.Build.props'])
        paths.extend(p.relative_to(ROOT) for p in (ROOT / project / 'References').glob('*/*.csproj'))
    return {p: (ROOT / p).read_bytes() for p in sorted(paths)}


def fixture(tmp):
    # Adapt only the managed surface, in private. Record field rectangles without their values.
    FIXTURE['stubs'](tmp)
    path = tmp / 'Surface.cs'
    one = FIXTURE['one']
    text = one(path.read_text('utf-8'), 'int length,GUIStyle s)=>value;', '''int length,GUIStyle s){
            if(recording)Add("masked", "Field", r, Ops.Last(o=>o.Kind=="text").Text, default);
            return value;
        }''')
    text = one(text, 'if(recording && Ops.Last', '''if(recording)Add("field", "Field", r, Ops.Last(o=>o.Kind=="text").Text, default);
            if(recording && Ops.Last''')
    path.write_text(text, 'utf-8')
    (tmp / 'Usings.cs').write_text(''.join('global using System' + s + ';\n' for s in
        ('', '.Collections.Generic', '.Linq', '.IO', '.Threading', '.Threading.Tasks')), 'utf-8')


def replay(tmp, run):
    fixture(tmp)
    latest = FIXTURE['latest']
    csc = latest(NET / 'sdk', 'Roslyn/bincore/csc.dll')
    refs = latest(NET / 'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0')
    shared = [p for folder in ('Simulation', 'Session', 'Network')
              for p in (tmp / SRC / folder).glob('*.cs') if p.name != 'Wire.cs']
    cs = [*tmp.glob('*.cs'), *shared, tmp / HUD, tmp / SRC / 'Client/Flight.cs', tmp / 'Tests/OwnHands/Probe.cs']
    rsp = [*(f'-r:"{p}"' for p in sorted(refs.glob('*.dll'))), *(f'"{p}"' for p in sorted(cs))]
    (tmp / 'probe.rsp').write_text('\n'.join(rsp), 'utf-8')
    run('dotnet', csc, '-noconfig', '-nologo', '-nostdlib+', '-warnaserror+', '-optimize-',
        '-define:ENABLE_LEGACY_INPUT_MANAGER', '-out:OwnHands.dll', '@probe.rsp')
    framework = dict(name='Microsoft.NETCore.App', version='8.0.0')
    (tmp / 'OwnHands.runtimeconfig.json').write_text(json.dumps(
        dict(runtimeOptions=dict(tfm='net8.0', framework=framework))), 'utf-8')
    return run('dotnet', 'OwnHands.dll', allow=(2,))


def typefit(tmp):
    # Logical draw-space metrics, as in NativeLayout/typefit.py; not a Unity render.
    fonts = {'Consolas': ('consola.ttf', 'cour.ttf'), 'Bahnschrift': ('bahnschrift.ttf', 'segoeui.ttf', 'arial.ttf')}
    result = []
    for op in json.loads((tmp / 'labels.json').read_bytes()):
        w, h = op['rect'][2:]
        for face in fonts[op['font']]:
            font = ImageFont.truetype(face, op['size'])
            width, height = font.getlength(op['text']), font.font.height
            if width > w or height > h:
                raise SystemExit(f"Text overflow: {op['text']} {face} {width}x{height} in {w}x{h}")
            result.append(dict(text=op['text'], face=face, size=op['size'], width=width, height=height, rect=op['rect']))
    print(f'PASS {len(result)} installed-font fits at logical draw size (not rendered pixels)')
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--full', action='store_true')
    parser.add_argument('--record', type=str, help='fresh report stem under Evidence/OwnHands')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if args.record and (not args.record.isalnum() or (OUT / (args.record + '.json')).exists()):
        parser.error('Use a fresh alphanumeric report stem')
    files = sources(args.full)
    log = []
    with tempfile.TemporaryDirectory(prefix='private-', dir=OUT) as scratch:
        tmp = Path(scratch)
        for p, data in files.items():
            (tmp / p).parent.mkdir(parents=True, exist_ok=True)
            (tmp / p).write_bytes(data)
        env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   DOTNET_PROCESSOR_COUNT='2', DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_EnableDiagnostics='0')
        for var in ('TEMP', 'TMP', 'TMPDIR', 'DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'NUGET_SCRATCH'):
            env[var] = scratch

        def run(*cmd, allow=()):
            child = subprocess.run(cmd, cwd=tmp, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=180)
            text = child.stdout.decode('utf-8', 'replace').replace(str(tmp), '[private]').replace('\r', '').strip()
            log.append(dict(command=[str(x).replace(str(tmp), '[private]') for x in cmd], exit=child.returncode, output=text.splitlines()))
            for line in text.splitlines():
                if ': warning ' not in line or 'BuiltInPackages' not in line:
                    print(line, flush=True)
            if child.returncode not in (0, *allow):
                raise SystemExit(f'{cmd[1]} exited {child.returncode}')
            return child.returncode

        result = replay(tmp, run)
        metrics = [] if result else typefit(tmp)
        if args.full:
            sdk = FIXTURE['latest'](NET / 'sdk', 'Roslyn/bincore/csc.dll').parents[2].name
            (tmp / 'global.json').write_text(json.dumps({'sdk': {'version': sdk}}), 'utf-8')
            (tmp / 'NuGet.Config').write_text('<configuration><packageSources><clear/></packageSources></configuration>', 'utf-8')
            run('dotnet', 'build', 'Tests/UnityCompile/Player.csproj', '-c', 'Release', '-p:Full=true',
                '--disable-build-servers', '-p:RestoreConfigFile=' + str(tmp / 'NuGet.Config'), '-p:NuGetAudit=false', '-v:q')
            if not (tmp / 'Tests/UnityCompile/bin/Release/netstandard2.1/Assembly-CSharp.dll').is_file():
                raise SystemExit('Missing private Assembly-CSharp assembly')
            run(sys.executable, '-B', 'Tests/NativeLayout/check.py')
        if files != sources(args.full) or (tmp / HUD).read_bytes() != files[HUD]:
            raise SystemExit('Inputs changed during test; retry on a stable snapshot')
    hashes = {p.as_posix(): hashlib.sha256(b).hexdigest() for p, b in files.items()}
    print('CanvasHud:', hashes[HUD.as_posix()])
    if args.record:
        with (OUT / (args.record + '.json')).open('x', encoding='utf-8') as file:
            json.dump(dict(result=result, full=args.full, commands=log, metrics=metrics, sha256=hashes), file, indent=2, ensure_ascii=False)
    return result


if __name__ == '__main__':
    raise SystemExit(main())
