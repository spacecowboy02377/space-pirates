"""Offline .NET replay. Every build and log goes into a new private evidence folder."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/DrillBell'
FROZEN = ROOT / 'Evidence/Release045/Source/Build 04.5'
SRC = Path('Unity/Assets/Scripts')
NET = Path(shutil.which('dotnet')).parent
BRIDGE = Path('Playtest/Host/Bridge.cs')
FRONT = [BRIDGE, SRC/'Client/Flight.cs', SRC/'Client/CanvasHud.cs', SRC/'Client/TacticalDisplay.cs',
         Path('Playtest/src/flight.js'), Path('Playtest/src/index.html'), Path('Playtest/src/hud.js')]
MANAGED = [SRC/'Session/Direct.cs',*(SRC/'Network'/f'{n}.cs' for n in ('VoicePacket','VoiceCapture','ProximityVoice'))]
FIXTURES = [Path('Tests')/p for p in ['RadioWatch/Lab.cs','NativeLayout/Surface.cs','NativeLayout/Lens.cs',
            'HelmPause/Program.cs','BerthRepair/run.py','KeyParity/Replay.cs','KeyParity/web.mjs','DrillBell/web.mjs']]
REGRESSION = [Path('Tests')/p for p in ['RepairRoute/Checks.cs', 'Triage/Checks.cs', 'Session/DeckChecks.cs', 'FirstWatch/Program.cs']]
PATCH = HERE / 'drill.patch'


def sha(b):
    return hashlib.sha256(b).hexdigest()


def latest(folder, leaf):
    return max((p for p in folder.glob('8.*') if (p/leaf).is_file() or (p/leaf).is_dir()),
               key=lambda p: tuple(map(int, p.name.split('.')))) / leaf


def snapshot(current):
    fromdir = ROOT if current else FROZEN
    manifest = {n: h for h, n in (s.split('  ',1) for s in (FROZEN/'SHA256SUMS.txt').read_text('utf-8-sig').splitlines() if s)}
    shared = [p.relative_to(fromdir) for d in ('Simulation','Session') for p in sorted((fromdir/SRC/d).glob('*.cs'))
              if p.name not in ('SoloSlot.cs','Direct.cs','VoyageFile.cs')]
    raw = {p:(fromdir/p).read_bytes() for p in shared+FRONT+MANAGED}
    if not current:
        for p, data in raw.items():
            if manifest.get(p.as_posix()) != sha(data):
                raise ValueError(f'Source does not match 04.5 manifest: {p}')
    tests = [*REGRESSION,*FIXTURES, *(p.relative_to(ROOT) for p in HERE.glob('*.cs')), Path('Tests/DrillBell/run.py')]
    raw.update({p:(ROOT/p).read_bytes() for p in tests})
    return raw


def run(opts, tmp, dest):
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_EnableDiagnostics='0',
               DOTNET_PROCESSOR_COUNT='2', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1')
    env.update({k:str(tmp) for k in ('TEMP','TMP','TMPDIR','DOTNET_CLI_HOME','NUGET_PACKAGES','NUGET_SCRATCH')})
    csc = latest(NET/'sdk', 'Roslyn/bincore/csc.dll')
    refs = latest(NET/'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0')
    raw = snapshot(opts.current)
    report = {'source':'working copy' if opts.current else '04.5 (manifest checked)', 'sdk':csc.parents[2].name,
              'inputs':{p.as_posix():sha(b) for p,b in raw.items()}, 'commands':[]}
    for p,b in raw.items():
        (tmp/p).parent.mkdir(exist_ok=True, parents=True)
        (tmp/p).write_bytes(b.replace(b'\r\n', b'\n'))

    def command(*args, data=None, allow=()):
        proc = subprocess.run(args, env=env, cwd=tmp, input=data, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=90)
        text = proc.stdout.decode('utf-8','replace').replace(str(tmp),'[private]').replace('\r','')
        report['commands'].append({'args':list(map(str,args)), 'exit':proc.returncode, 'log':text.splitlines()})
        print(text.rstrip(), flush=True)
        if proc.returncode and proc.returncode not in allow:
            raise RuntimeError(f'{args[0]} {args[1]} failed ({proc.returncode})')
        return proc.returncode

    if not opts.baseline:
        diff = PATCH.read_bytes().replace(b'\r\n',b'\n')
        allowed = {p.as_posix() for p in FRONT+[SRC/'Session'/f'{s}.cs' for s in ['DrillBell','GameSession','Instruments','Panels','Telemetry']]}
        for line in diff.decode().splitlines():
            if line.startswith(('--- ', '+++ ')) and line != '--- /dev/null' and (line[4:6] not in ('a/','b/') or line[6:] not in allowed):
                raise ValueError('Unexpected patch path '+line)
        report['patch'] = sha(diff)
        command('patch','-p1','--batch','--forward','--fuzz=0',data=diff)
    shared = [p.relative_to(tmp) for d in ('Simulation','Session') for p in sorted((tmp/SRC/d).glob('*.cs')) if p.name!='Direct.cs']
    report['tested'] = {p.as_posix():sha((tmp/p).read_bytes()) for p in shared+FRONT+MANAGED}
    # Direct csc has none of the Web SDK's implicit imports; compile the controller body verbatim.
    imports = b'using System;using System.IO;using System.Collections.Generic;using System.Threading;using System.Threading.Tasks;\n'
    (tmp/BRIDGE).write_bytes(imports+(tmp/BRIDGE).read_bytes())
    framework = {'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
    def build(name, files, main, version=9, options=()):
        args = [f'-r:"{p}"' for p in sorted(refs.glob('*.dll'))] + [f'"{p}"' for p in shared+files]
        (tmp/(name+'.rsp')).write_text('\n'.join(args)+'\n', encoding='utf-8')
        command('dotnet',csc,'-nologo','-noconfig','-nostdlib+','-deterministic+','-warnaserror+',
                f'-langversion:{version}',f'-main:{main}',f'-out:{name}.dll',*options,'@'+name+'.rsp')
        (tmp/(name+'.runtimeconfig.json')).write_text(json.dumps(framework),encoding='utf-8')

    lab = Path('Tests/DrillBell')
    build('Replay',[BRIDGE,lab/'Replay.cs',lab/'Edges.cs',*REGRESSION],'Replay')
    code = command('dotnet','Replay.dll',allow=(1,))
    if not code:
        fixtures(tmp)
        build('Clients',[BRIDGE,lab/'Clients.cs',lab/'Edges.cs',SRC/'Client/Flight.cs',SRC/'Client/CanvasHud.cs',
              *MANAGED,*(p.relative_to(tmp) for p in tmp.glob('*.cs'))],'Clients',12,['-define:DIRECT;ENABLE_LEGACY_INPUT_MANAGER'])
        code = command('dotnet','Clients.dll',allow=(1,))
        code |= command('node','web.mjs',allow=(1,))
    for item in ('trace.json','ordinary.json','web.json'):
        if (tmp/item).is_file():
            (tmp/item).replace(dest/item)
    if raw != snapshot(opts.current) or (not opts.baseline and sha(PATCH.read_bytes().replace(b'\r\n',b'\n')) != report['patch']):
        raise RuntimeError('A source or test input changed while running; discard this run')
    report['unchanged'] = True
    report['exit'] = code
    report['artifacts'] = {p.name:sha(p.read_bytes()) for p in dest.iterdir() if p.is_file()}
    (dest/'audit.json').write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf-8')
    return code


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('run', help='new evidence folder name, e.g. try1')
    ap.add_argument('--current',action='store_true',help='copy working sources instead of the frozen release')
    ap.add_argument('--baseline',action='store_true',help='unpatched control: expected exit 1 (no Drill)')
    opts = ap.parse_args()
    if not re.fullmatch('[a-zA-Z0-9_-]+',opts.run) or (OUT/opts.run).exists():
        ap.error('Choose an unused simple run name')
    sys.stdout.reconfigure(encoding='utf-8')
    dest = OUT/opts.run
    dest.mkdir(parents=True,exist_ok=False)
    with tempfile.TemporaryDirectory(dir=dest,prefix='compile-') as work:
        return run(opts,Path(work),dest)


if __name__=='__main__':
    raise SystemExit(main())
