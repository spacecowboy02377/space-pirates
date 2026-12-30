"""Compile the 04.4 Session and managed HUD offline. Never touch a player, SDK home or save."""
import argparse
import difflib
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
BASE = ROOT / 'Evidence/AirWindow'
RELEASE = ROOT / 'Evidence/Release044/Staging/Unity'
SRC = Path('Unity/Assets/Scripts')
NET = Path(shutil.which('dotnet')).parent


def sha(data):
    return hashlib.sha256(data).hexdigest()


def latest(base, suffix):
    return max((p for p in base.glob('8.*') if (p / suffix).exists()),
               key=lambda p: tuple(map(int, p.name.split('.')))) / suffix


def fit(file):
    labels = json.loads(file.read_bytes())
    faces = {'Bahnschrift': 'bahnschrift.ttf', 'Consolas': 'consola.ttf'}
    fonts, wraps, risks = {}, [], []
    for c in labels['cells']:
        key = c['font'], c['size']
        if key not in fonts:
            fonts[key] = ImageFont.truetype(faces[key[0]], key[1])
        font = fonts[key]
        width, height = c['rect'][2:]
        lines = ['']
        for word in c['text'].split():
            trial = (lines[-1] + ' ' + word).strip()
            if font.getlength(trial) > width:
                lines.append(word)
            else:
                lines[-1] = trial
        if len(lines) > 1:
            wraps.append(lines)
        if len(lines)*font.font.height > height or any(font.getlength(line) > width for line in lines):
            risks.append(c['text'])
    return dict({k:v for k,v in labels.items() if k!='cells'}, unique=len(labels['cells']), wraps=wraps, risks=risks)


def apply_to_copy(tmp, env, diff):
    allowed = {prefix+'/Unity/Assets/Scripts/Session/'+n+'.cs' for prefix in ('--- a', '+++ b')
               for n in ('Triage', 'Telemetry', 'Instruments', 'Panels')}
    for line in diff.decode().splitlines():
        if line.startswith(('--- ', '+++ ')) and line not in allowed:
            raise ValueError('Not a Session diff: '+line)
    subprocess.run(['patch', '-p1', '--batch', '--forward', '--fuzz=0'], input=diff, cwd=tmp, env=env, check=True)


def after_roster(tmp, diff):
    # A different private proposal wraps the same single H status verb in its own worker block.
    # Use exactly the stock oxygen predicate there, changing no roster title, key, timing or style.
    file = 'Unity/Assets/Scripts/Session/Panels.cs'
    main, panel = diff.split(('--- a/'+file+'\n').encode())
    old = '(b.worker==H.id?"Hold ":"Placing ")'
    new = '(b.worker==H.id&&!r.leaveJob?"Hold ":"Placing ")'
    assert old.encode() in panel and new.encode() in panel
    source = (tmp/file).read_text('utf-8')
    assert source.count(old)==1, 'review changed roster before combining'
    hunk = ''.join(difflib.unified_diff(source.splitlines(True), source.replace(old,new).splitlines(True), 'a/'+file,'b/'+file,n=2))
    return main+hunk.encode()


def compile_and_run(tmp, dest, current, apply, roster):
    env = dict(os.environ, **{n: str(tmp) for n in ['TMP', 'TEMP', 'TMPDIR', 'DOTNET_CLI_HOME']},
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_EnableDiagnostics='0',
               DOTNET_PROCESSOR_COUNT='2', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1')
    game = ROOT if current else RELEASE
    manifest = {name: digest for digest, name in (r.split('  ', 1) for r in
                (RELEASE/'SHA256SUMS.txt').read_text('utf-8-sig').splitlines() if r)} if not current else {}
    scripts = [p.relative_to(game) for d in ('Simulation', 'Session') for p in sorted((game / SRC / d).glob('*.cs'))
               if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs')]
    scripts += [SRC / 'Client' / (file+'.cs') for file in ('CanvasHud', 'TacticalDisplay', 'Placards', 'Manometer', 'OrbitalStage', 'GlobePose','Soundings')]
    tests = [Path('Tests') / file for file in ('AirWindow/Probe.cs', 'AirWindow/Managed.cs', 'AirWindow/Levels.cs', 'RepairRoute/Checks.cs',
             'Triage/Checks.cs', 'Session/DeckChecks.cs', 'FirstWatch/Program.cs', 'BridgeDeck/Program.cs', 'GunDirector/Program.cs',
             'NativeLayout/Surface.cs', 'NativeLayout/Dial.cs', 'NativeLayout/Lens.cs')]
    raw = {p: (game / p).read_bytes() for p in scripts}
    if not current:
        for p, data in raw.items():
            assert sha(data) == manifest[p.as_posix()], f'Staged Unity mismatch: {p}'
    drift = [p.as_posix() for p in scripts if raw[p] != (ROOT / p).read_bytes()]
    raw.update({p: (ROOT / p).read_bytes() for p in tests})
    report = {'game': 'current' if current else '04.4', 'workingTreeDrift': drift,
              'inputs': {p.as_posix(): sha(data) for p, data in raw.items()}}
    for p, data in raw.items():
        (tmp/p).parent.mkdir(parents=True, exist_ok=True)
        (tmp/p).write_bytes(data.replace(b'\r\n', b'\n'))
    # NativeLayout extracts only the camera and globe constraints. Both HUD partials compile in full.
    camera = runpy.run_path(str(ROOT/'Tests/NativeLayout/check.py'))['camera']
    stage = tmp / SRC / 'Client/OrbitalStage.cs'
    stage.write_bytes(camera(stage.read_text('utf-8-sig')).encode())
    globe = tmp / SRC / 'Client/GlobePose.cs'
    text = globe.read_text('utf-8-sig')
    globe.write_bytes((text[:text.index('static Quaternion Axis')] + text[text.index('const float EyeRadius='):]).encode())
    # The actual level calculation has no engine dependency. Do not run any audio device code.
    sound = tmp / SRC / 'Client/Soundings.cs'
    code = sound.read_text('utf-8-sig')
    method = code[code.index('static int Danger('):code.index('void Bell(')]
    sound.write_bytes(('using Solar; static partial class Levels {\n'+method+'}\n').encode())
    if roster:
        companion = (ROOT/'Evidence/RepairRoster/roster.patch').read_bytes().replace(b'\r\n',b'\n')
        apply_to_copy(tmp, env, companion)
        report['roster'] = sha(companion)
    if apply:
        diff = (HERE/'air.patch').read_bytes().replace(b'\r\n', b'\n')
        report['patch'] = sha(diff)
        if roster:
            diff = after_roster(tmp,diff)
            report['afterRoster'] = sha(diff)
        apply_to_copy(tmp, env, diff)
    report['compiled'] = {p.as_posix(): sha((tmp/p).read_bytes()) for p in raw}
    csc = latest(NET / 'sdk', 'Roslyn/bincore/csc.dll')
    refs = latest(NET / 'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0')
    (tmp/'Air.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {'tfm': 'net8.0',
        'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}), encoding='utf-8')
    build = subprocess.run(['dotnet', csc, '-nologo', '-noconfig', '-nostdlib+', '-langversion:9', '-warnaserror+',
                            '-main:AirWindow', '-out:Air.dll', *['-r:'+str(p) for p in sorted(refs.glob('*.dll'))], *raw],
                           cwd=tmp, env=env)
    if build.returncode:
        raise SystemExit('Private managed compile failed')
    result = subprocess.run(['dotnet', 'Air.dll'], cwd=tmp, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    dest.mkdir(parents=True, exist_ok=False)
    if roster and apply:
        (dest/'air-after-roster.patch').write_bytes(diff)
    (dest/'probe.log').write_bytes(result.stdout)
    sys.stdout.buffer.write(result.stdout)
    report['exit'] = result.returncode
    if (tmp/'levels.json').exists():
        (tmp/'levels.json').replace(dest/'levels.json')
        report['levels'] = sha((dest/'levels.json').read_bytes())
    if (tmp/'managed.json').exists():
        (tmp/'managed.json').replace(dest/'managed.json')
        report['managed'] = fit(dest/'managed.json')
        print('Managed fit:', {k: len(v) if k == 'wraps' else v for k, v in report['managed'].items()})
        report['exit'] = report['exit'] or int(bool(report['managed']['risks']))
    report['frames'] = {}
    for frame in sorted(tmp.glob('*.frame.json')):
        report['frames'][frame.name] = sha(frame.read_bytes())
        frame.replace(dest/frame.name)
    report['changedDuringRun'] = [p.as_posix() for p in raw if raw[p] != ((game if p in scripts else ROOT)/p).read_bytes()]
    (dest/'audit.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
    if report['changedDuringRun']:
        raise RuntimeError('Source changed during replay: '+str(report['changedDuringRun']))
    return report['exit']


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('name', help='fresh evidence directory under Evidence/AirWindow')
    parser.add_argument('--current', action='store_true', help='use working tree instead of frozen 04.4')
    parser.add_argument('--patch', action='store_true', help='apply air.patch in temporary tree only')
    parser.add_argument('--roster', action='store_true', help='test the separate private roster proposal first, in the copy only')
    args = parser.parse_args()
    if not args.name.replace('-', '').isalnum() or (BASE/args.name).exists():
        parser.error('fresh simple name required')
    BASE.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=BASE, prefix='run-') as folder:
        raise SystemExit(compile_and_run(Path(folder), BASE/args.name, args.current, args.patch, args.roster))
