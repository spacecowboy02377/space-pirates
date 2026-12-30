"""Run offline FlightFocus and existing controller suites, isolating all output."""
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/FlightFocus'


def call(*args, cwd=ROOT, report=None):
    result = subprocess.run(list(map(str, args)), cwd=cwd, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True, encoding='utf-8', errors='replace')
    if report:
        (OUT/report).write_text(result.stdout, encoding='utf8')
    if result.returncode:
        raise SystemExit(result.stdout[-3500:])
    return result.stdout


def browser_suite(name, directory, report):
    log = call('node', '--test', f'Tests/{name}/check.mjs', cwd=directory, report=report)
    print(name+':', ', '.join(re.findall(r'^# ((?:pass|fail|skipped) \d+)', log, re.M)))


def controls(tmp):
    # Entry point selects only the existing Controls test; no Wall, saves or host.
    test = ROOT / 'Tests/FrameTime'
    src = ROOT / 'Unity/Assets/Scripts'
    call('node', test/'input.mjs', ROOT/'Playtest/src/flight.js', tmp/'trace.json')
    sdk, base = re.findall(r'^(8\.\S+) \[([^\]]+)\]', call('dotnet', '--list-sdks'), re.M)[-1]
    compiler = Path(base)/sdk/'Roslyn/bincore/csc.dll'
    refs = max((Path(base).parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'),
               key=lambda p: tuple(map(int, p.parents[1].name.split('.'))))
    (tmp/'Replay.cs').write_text('''
static partial class Checks {
    public static int Replay(string[] args) {
        output=args[1];
        Controls(System.Text.Json.JsonSerializer.Deserialize<Trace[]>(File.ReadAllText(args[0])));
        foreach (var error in failures) Console.WriteLine(error);
        return failures.Count;
    }
}
class Replay { static int Main(string[] args) => Checks.Replay(args); }
''', encoding='utf8')
    dll = tmp/'Replay.dll'
    dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{
        'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}), encoding='utf8')
    call('dotnet', compiler, '-nologo', '-optimize+', '-main:Replay', '-out:'+str(dll),
         *('-r:'+str(p) for p in refs.glob('*.dll')), *(src/'Simulation').glob('*.cs'),
         *(p for p in (src/'Session').glob('*.cs') if p.name != 'Direct.cs'),
         test/'Checks.cs', tmp/'Replay.cs', cwd=tmp)
    call('dotnet', dll, tmp/'trace.json', OUT, cwd=tmp)
    cases = json.loads((OUT/'controls.json').read_text())['cases']
    print('FrameTime Controls:', len(cases), 'cases passed')


def existing(tmp):
    # The legacy runners derive their evidence path from import.meta.url. Stage
    # byte-for-byte copies rather than overwriting their screenshots and traces.
    def copy(rel):
        (tmp/rel).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT/rel, tmp/rel)
    info = 'Evidence/Recovery/latest.json'
    copy(info)
    run = json.loads((tmp/info).read_text())['run']
    assert re.fullmatch(r'\d{8}T\d{6}\.\d{6}Z', run)
    copy(f'Evidence/Recovery/{run}/input-frame.json')
    copy('Playtest/qa/recovery.mjs')
    copy('Tests/LinkRecovery/check.mjs')
    copy('Playtest/package.json')
    copy('Art/Anchors/fleet.json')
    copy('Tools/Heraldry/catalog.mjs')
    shutil.copytree(ROOT/'Playtest/src', tmp/'Playtest/src')
    call('node', '--experimental-vm-modules', 'Playtest/qa/recovery.mjs', cwd=tmp)
    print('Recovery controller passed')
    links = []
    try:
        for rel in ['Playtest/node_modules', 'Unity/Assets/Resources']:
            (tmp/rel).parent.mkdir(parents=True, exist_ok=True)
            call('node', '-e', "require('node:fs').symlinkSync(process.argv[1],process.argv[2],'junction')", ROOT/rel, tmp/rel)
            links.append(tmp/rel)
        browser_suite('LinkRecovery', tmp, 'link.tap')
    finally:
        for path in links:
            path.rmdir() if os.name == 'nt' else path.unlink()


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as directory:
        os.environ.update(TEMP=directory, TMP=directory, TMPDIR=directory, DOTNET_CLI_HOME=directory,
                          DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                          DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true')
        controls(Path(directory))
        if '--controls' not in sys.argv:
            browser_suite('FlightFocus', ROOT, 'focus.tap')
            existing(Path(directory))
