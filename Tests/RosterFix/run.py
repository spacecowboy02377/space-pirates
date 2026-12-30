"""Private, feed-free SDK 8 compile, ReadablePilot replay and real Chromium input -> host actions."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/RosterFix'
SCRIPTS = Path('Unity/Assets/Scripts')
NET = Path(shutil.which('dotnet')).parent


def latest(folder, rel):
    return max((p for p in folder.glob('8.*') if (p / rel).is_dir()),
               key=lambda p: tuple(map(int, p.name.split('.')))) / rel


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--patch', action='store_true', help='apply the handoff to a private copy before testing')
    parser.add_argument('--quick', action='store_true', help='only run the live button test')
    args = parser.parse_args()
    out = OUT / ('candidate' if args.patch else 'source')
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='scratch-', dir=OUT) as directory:
        tmp = Path(directory)
        env = dict(os.environ, TMP=directory, TEMP=directory, TMPDIR=directory, DOTNET_CLI_HOME=directory,
                   NODE_PATH=str(ROOT/'Playtest/node_modules'), DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_EnableDiagnostics='0',
                   DOTNET_PROCESSOR_COUNT='2', READABLE_STAGE=str(tmp))
        inputs, codes = {}, {}

        def copy(rel, dest=None):
            target = tmp / (dest or rel)
            target.parent.mkdir(exist_ok=True, parents=True)
            shutil.copyfile(ROOT/rel, target)
            inputs[Path(rel).as_posix()] = digest(target)
            return target

        def run(name, command, required=True):
            proc = subprocess.run(command, cwd=tmp, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                  encoding='utf8', timeout=480)
            (out/(name+'.log')).write_text(proc.stdout, encoding='utf8')
            print(name, proc.returncode, proc.stdout if proc.returncode or name != 'keys' else 'passed', flush=True)
            codes[name] = proc.returncode
            if required:
                proc.check_returncode()

        def apply(label, path):
            inputs[path.relative_to(ROOT).as_posix()] = digest(path)
            run(label, ['git', 'apply', str(path)])

        files = [copy(p.relative_to(ROOT)) for area in ['Simulation', 'Session', 'Network']
                 for p in sorted((ROOT/SCRIPTS/area).glob('*.cs')) if p.name != 'ProximityVoice.cs']
        files.append(copy('Tests/RosterFix/Pilot.cs'))
        for f in ['flight.js', 'hud.js', 'style.css', 'index.html', 'stage.js', 'audio.js', 'mark.svg']:
            copy('Playtest/src/'+f)
        for f in ['Tests/RosterFix/live.mjs', 'Tests/PanelKeys/check.mjs', 'Tests/ViewAccess/layout.mjs',
                  'Tests/ReadablePilot/run.mjs', 'Tests/ReadablePilot/hud.mjs', 'Tests/ReadablePilot/replay.fsx',
                  'Playtest/package.json']:
            copy(f)
        for font in ['ibm-plex-mono', 'cinzel', 'barlow-condensed']:
            copy(f'Evidence/Builds/Stage-Q/Flight/fonts/{font}.woff2', f'Flight/fonts/{font}.woff2')
            weight = 400 if font == 'ibm-plex-mono' else 600
            copy(f'Playtest/node_modules/@fontsource/{font}/files/{font}-latin-{weight}-normal.woff2')
        if 'function panelKey(' not in (tmp/'Playtest/src/flight.js').read_text('utf8'):
            apply('panel', ROOT/'Evidence/PanelKeys/panel-keys.patch')
        if args.patch:
            apply('roster', OUT/'roster.patch')
        refs = ['-r:'+str(p) for p in latest(NET/'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0').glob('*.dll')]
        compiler = latest(NET/'sdk', 'Roslyn/bincore')/'csc.dll'
        run('compile', ['dotnet', compiler, '-nologo', '-noconfig', '-nostdlib+', '-langversion:9',
                        '-warnaserror+', '-debug:portable', '-checksumalgorithm:SHA256', '-out:SolarCutthroats.dll',
                        *refs, *[p.relative_to(tmp) for p in files]])
        (tmp/'SolarCutthroats.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {'tfm':'net8.0',
            'framework': {'name':'Microsoft.NETCore.App', 'version':'8.0.0'}}}), encoding='ascii')
        if not args.quick:
            run('replay', ['node', 'Tests/ReadablePilot/run.mjs'], required=False)
            shutil.copytree(tmp/'Evidence/ReadablePilot', out/'replay', dirs_exist_ok=True)
            run('keys', ['node', '--test', 'Tests/PanelKeys/check.mjs'], required=False)
        run('buttons', ['node', 'Tests/RosterFix/live.mjs', out], required=False)
        applied = {p.relative_to(tmp).as_posix(): digest(p) for p in [*files, *(tmp/'Playtest/src').iterdir()]}
        changed = [p for p, h in inputs.items() if h != digest(ROOT/p)]
        (out/'inputs.json').write_text(json.dumps(dict(source=inputs, tested=applied, changed=changed,
                                                      exits=codes), indent=2)+'\n', encoding='utf8')
        if changed:
            print('Source moved while probing:', changed)
        return int(bool(changed) or any(codes.values()))


if __name__ == '__main__':
    raise SystemExit(main())
