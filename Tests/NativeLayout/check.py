"""Offline .NET 8 Roslyn: snapshot both native partials, session, rules and camera method."""
import argparse
import difflib
import hashlib
import json
import os
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/NativeLayout'
SRC = ROOT / 'Unity/Assets/Scripts'
NET = Path(shutil.which('dotnet')).parent


def latest(base, suffix):
    versions = (p for p in base.glob('8.*') if (p / suffix).exists())
    return max(versions, key=lambda p: tuple(map(int, p.name.split('.')))) / suffix


def snapshot():
    files = [p for d in ('Session','Simulation') for p in sorted((SRC / d).glob('*.cs')) if p.name != 'Direct.cs']
    files += [SRC / 'Client' / name for name in ('CanvasHud.cs','TacticalDisplay.cs','Placards.cs','Manometer.cs','OrbitalStage.cs','Flight.cs','GlobePose.cs')]
    files += sorted(HERE.glob('*.cs')) + sorted(HERE.glob('*.py'))
    return {p: p.read_bytes() for p in files}


def camera(text):
    # Same first settled pose as the game, no interpolation history or OS input.
    method = re.search(r'^        static void DuelFrame\(.*?^        void FrameCamera\(.*?^        }', text, re.S | re.M)[0]
    # Link the occupied-hull selection and cabin draw dispatch from Draw,
    # excluding the planet animation and the rest of the renderer.
    draw = text[text.index('        public void Draw(World '):]
    holder = draw[draw.index('var home='):draw.index('float time=')]
    cabin = draw[draw.index('bool indoors='):draw.index('if(indoors)')]
    return '''using UnityEngine;using static Solar.StageKit;using static UnityEngine.Mathf;
namespace Solar {public sealed partial class OrbitalStage {
    internal static void DrawDial(World w,Hand self,Manometer manometer,GameObject cabin,GameObject market){
        ''' + holder + '\n        ' + cabin + '''
    }
''' + method + '\n}}\n'


def run(tmp, files, stem):
    env = dict(os.environ, DOTNET_CLI_HOME=str(tmp), DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_NOLOGO='1', DOTNET_EnableDiagnostics='0',
               DOTNET_PROCESSOR_COUNT='2', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               TMP=str(tmp), TEMP=str(tmp), TMPDIR=str(tmp))
    csc = latest(NET / 'sdk', 'Roslyn/bincore/csc.dll')
    refs = sorted(latest(NET / 'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0').glob('*.dll'))
    changes = []
    for path, payload in files.items():
        if path.suffix != '.cs':
            continue
        if path.name == 'OrbitalStage.cs':
            payload = camera(payload.decode('utf-8-sig')).encode('utf-8')
        elif path.name == 'GlobePose.cs':
            # Keep the camera constraints. Planet spin uses native quaternion constructors.
            text = payload.decode('utf-8-sig')
            payload = (text[:text.index('static Quaternion Axis')] + text[text.index('const float EyeRadius='):]).encode('utf-8')
        elif path.name == 'Flight.cs':
            toast = re.search(r'void Show\(\).*?Announce\((".*?")\);', payload.decode('utf-8-sig'), re.S)[1]
            payload = ('static class Launch { public const string Toast=' + toast + '; }').encode('utf-8')
        if stem == 'control' and path.name in ('CanvasHud.cs','TacticalDisplay.cs'):
            from control import candidate
            src = payload.decode('utf-8-sig').replace('\r\n','\n')
            trial = candidate(path.name, src)
            rel = path.relative_to(ROOT).as_posix()
            changes.extend(difflib.unified_diff(src.splitlines(True), trial.splitlines(True), 'a/'+rel, 'b/'+rel))
            payload = trial.encode('utf-8')
        (tmp / path.name).write_bytes(payload)
    config = {'runtimeOptions': {'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
    (tmp / 'Record.runtimeconfig.json').write_text(json.dumps(config), encoding='utf-8')
    build = subprocess.run(['dotnet', csc, '-nologo', '-noconfig', '-nostdlib+', '-langversion:9', '-optimize-',
                    '-warnaserror+', '-out:Record.dll', *['-r:' + str(p) for p in refs],
                    *[p.name for p in sorted(tmp.glob('*.cs'))]], cwd=tmp, env=env)
    if build.returncode:
        raise SystemExit('Private C# compile failed.')
    subprocess.run(['dotnet','Record.dll'], cwd=tmp, env=env, check=True)
    report = json.loads((tmp / 'summary.json').read_text('utf-8'))
    report['mode'] = stem
    report['sources'] = {p.relative_to(ROOT).as_posix(): hashlib.sha256(data).hexdigest() for p,data in files.items()}
    report['compiledHud'] = {name: hashlib.sha256((tmp / name).read_bytes()).hexdigest()
                             for name in ('CanvasHud.cs','TacticalDisplay.cs','Placards.cs','Manometer.cs')}
    (tmp / 'summary.json').write_text(json.dumps(report, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    current = snapshot()
    if current != files:
        changed = [p.name for p in files.keys() | current.keys() if files.get(p) != current.get(p)]
        raise RuntimeError(f'Sources changed during replay: {changed}. Retry against a stable snapshot.')
    for src, dest in [('draws.jsonl.gz','.draws.jsonl.gz'),('summary.json','.json')]:
        (tmp / src).replace(OUT / (stem + dest))
    if changes:
        (OUT / 'control.patch').write_text(''.join(changes), encoding='utf-8', newline='\n')
    print(f"{stem}: {report['frames']} repaints, {report['centres']} centre probes, failures: {report['problems']}", flush=True)
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--compare', action='store_true', help='also build an isolated HUD proposal and verify A/B parity')
    args = parser.parse_args()
    files = snapshot()
    OUT.mkdir(parents=True, exist_ok=True)
    for stem in (('actual','control') if args.compare else ('actual',)):
        with tempfile.TemporaryDirectory(prefix=stem + '-', dir=OUT) as sandbox:
            result = run(Path(sandbox), files, stem)
    if args.compare:
        from verify import compare
        compare()
    return int(bool(result['problems']))


if __name__ == '__main__':
    raise SystemExit(main())
