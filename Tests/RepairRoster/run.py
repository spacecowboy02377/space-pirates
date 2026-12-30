"""Offline H-panel replay. Only temporary source copies and isolated evidence are written."""
from pathlib import Path
import argparse
import hashlib
import json
import os
import runpy
import shutil
import subprocess
import sys
import tempfile

from PIL import ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/RepairRoster'
SRC = Path('Unity/Assets/Scripts')
NET = Path(shutil.which('dotnet')).parent


def latest(base, suffix):
    return max((p for p in base.glob('8.*') if (p / suffix).exists()),
               key=lambda p: tuple(map(int, p.name.split('.')))) / suffix


def digest(data):
    return hashlib.sha256(data).hexdigest()


def managed_fit(path):
    report = json.loads(path.read_text('utf-8'))
    names = {'Consolas': 'consola.ttf', 'Bahnschrift': 'bahnschrift.ttf'}
    fonts, wraps, risks = {}, [], []
    for cell in report['labels']:
        key = cell['font'], cell['size']
        if key not in fonts:
            fonts[key] = ImageFont.truetype(names[key[0]], key[1])
        font = fonts[key]
        text = cell['text']
        width, height = cell['rect'][2:]
        lines = ['']
        for word in text.split():
            trial = (lines[-1] + ' ' + word).strip()
            if font.getlength(trial) > width:
                lines.append(word)
            else:
                lines[-1] = trial
        if len(lines) > 1:
            wraps.append(lines)
        if len(lines)*font.font.height > height or any(font.getlength(line) > width for line in lines):
            risks.append(text)
    return dict(paints=report['paints'], hits=report['hits'], unique=len(report['labels']), wraps=wraps, risks=risks)


def run(tmp, out, candidate):
    env = dict(os.environ, **{key: str(tmp) for key in ['TMP', 'TEMP', 'TMPDIR', 'DOTNET_CLI_HOME']},
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_EnableDiagnostics='0',
               DOTNET_PROCESSOR_COUNT='2', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    paths = [p.relative_to(ROOT) for d in ('Session', 'Simulation') for p in sorted((ROOT / SRC / d).glob('*.cs'))
             if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs')]
    paths += [Path('Tests') / name for name in ('RepairRoster/Probe.cs', 'RepairRoute/Checks.cs', 'Triage/Checks.cs', 'Session/DeckChecks.cs')]
    paths += [Path('Tests') / name for name in ('RepairRoster/Managed.cs', 'NativeLayout/Surface.cs', 'NativeLayout/Dial.cs', 'NativeLayout/Lens.cs')]
    paths += [SRC / 'Client' / (name+'.cs') for name in ('CanvasHud','TacticalDisplay','Placards','Manometer','OrbitalStage','GlobePose')]
    raw = {p: (ROOT / p).read_bytes() for p in paths}
    for p, data in raw.items():
        (tmp / p).parent.mkdir(parents=True, exist_ok=True)
        (tmp / p).write_bytes(data.replace(b'\r\n', b'\n'))
    report = {'inputs': {p.as_posix(): digest(data) for p, data in raw.items()}}
    # Same camera-only and planet-constraint extracts as NativeLayout. The HUD is unmodified.
    camera = runpy.run_path(str(ROOT / 'Tests/NativeLayout/check.py'))['camera']
    stage = tmp / SRC / 'Client/OrbitalStage.cs'
    stage.write_bytes(camera(stage.read_text('utf-8-sig')).encode())
    globe = tmp / SRC / 'Client/GlobePose.cs'
    text = globe.read_text('utf-8-sig')
    globe.write_bytes((text[:text.index('static Quaternion Axis')] + text[text.index('const float EyeRadius='):]).encode())
    if candidate:
        data = (OUT / 'roster.patch').read_bytes().replace(b'\r\n', b'\n')
        for line in data.decode().splitlines():
            if line.startswith(('--- ', '+++ ')) and line not in {
                prefix + '/Unity/Assets/Scripts/Session/' + name + '.cs'
                for prefix in ('--- a', '+++ b') for name in ('Panels', 'Triage')}:
                raise ValueError('Unexpected path: ' + line)
        subprocess.run(['patch', '-p1', '--batch', '--forward', '--fuzz=0'], input=data, cwd=tmp, env=env, check=True)
        report['patch'] = digest(data)
    report['compiled'] = {p.as_posix(): digest((tmp / p).read_bytes()) for p in paths}
    csc = latest(NET / 'sdk', 'Roslyn/bincore/csc.dll')
    refs = latest(NET / 'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0')
    (tmp / 'Roster.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {'tfm': 'net8.0',
        'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}), encoding='utf-8')
    subprocess.run(['dotnet', csc, '-nologo', '-noconfig', '-nostdlib+', '-langversion:9', '-warnaserror+',
                    '-main:RepairRoster', '-out:Roster.dll', *['-r:' + str(p) for p in sorted(refs.glob('*.dll'))], *paths],
                   cwd=tmp, env=env, check=True)
    result = subprocess.run(['dotnet', 'Roster.dll'], cwd=tmp, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    out.mkdir(exist_ok=True, parents=True)
    (out / 'probe.log').write_bytes(result.stdout)
    sys.stdout.buffer.write(result.stdout)
    if (tmp / 'managed.json').exists():
        (tmp / 'managed.json').replace(out / 'managed.json')
        report['managed'] = managed_fit(out / 'managed.json')
        print('Windows font estimates:', report['managed'])
    report['exit'] = result.returncode or int(bool(report['managed']['risks']))
    report['frames'] = {}
    for frame in sorted(tmp.glob('*.frame.json')):
        report['frames'][frame.name] = digest(frame.read_bytes())
        frame.replace(out / frame.name)
    report['changedDuringRun'] = [p.as_posix() for p in raw if raw[p] != (ROOT / p).read_bytes()]
    (out / 'audit.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    if report['changedDuringRun']:
        raise RuntimeError('Source changed during replay: ' + str(report['changedDuringRun']))
    return report['exit']


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--patch', action='store_true', help='apply roster.patch to private copies only')
    parser.add_argument('--label', default='', help='evidence folder, defaults to actual or candidate')
    args = parser.parse_args()
    if args.label and not args.label.replace('-', '').isalnum():
        parser.error('single label required')
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT, prefix='private-') as folder:
        raise SystemExit(run(Path(folder), OUT / (args.label or ('candidate' if args.patch else 'actual')), args.patch))
