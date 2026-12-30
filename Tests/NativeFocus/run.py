"""Run the native, in-memory suites under .NET 8; no restore, shared builds or Unity."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
TESTS = ROOT / 'Tests'
SRC = ROOT / 'Unity/Assets/Scripts'
OUT = ROOT / 'Evidence/NativeFocus'


def run(temp, *args):
    return subprocess.run(['dotnet', *map(str, args)], cwd=temp, stdout=subprocess.PIPE,
                          stderr=subprocess.STDOUT, text=True, encoding='utf-8', errors='replace')


def fingerprint(paths, temp):
    digest = hashlib.sha256()
    for path in paths:
        relative = path.relative_to(temp if path.is_relative_to(temp) else ROOT)
        digest.update(relative.as_posix().encode('utf-8') + b'\0')
        digest.update(hashlib.sha256(path.read_bytes()).digest())
    return digest.hexdigest()


def check(temp, suites):
    # Use the installed compiler and reference pack directly: no restore or compiler server.
    shutil.copyfile(TESTS/'HelmPause/global.json', temp/'global.json')
    version = run(temp, '--version').stdout.strip()
    sdk = next(Path(s.split('[', 1)[1].rstrip(']')) / version
               for s in run(temp, '--list-sdks').stdout.splitlines() if s.startswith(version+' ['))
    assert version.startswith('8.')
    compiler = sdk/'Roslyn/bincore/csc.dll'
    refs = max((sdk.parents[1]/'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'),
               key=lambda p: tuple(map(int, p.parents[1].name.split('.'))))
    usings = temp/'Usings.cs'
    usings.write_text(''.join('global using System'+ns+';\n' for ns in
                              ('', '.Collections.Generic', '.IO', '.Linq', '.Net.Http', '.Threading', '.Threading.Tasks')))
    harness = temp/'RadioWatch'
    harness.mkdir()
    for path in (TESTS/'RadioWatch').glob('*.cs'):
        shutil.copyfile(path, harness/path.name)
    common = [*sorted((SRC/'Simulation').glob('*.cs')), *sorted((SRC/'Session').glob('*.cs')),
              SRC/'Client/Flight.cs', SRC/'Network/ProximityVoice.cs', *sorted((SRC/'Network').glob('Voice*.cs'))]
    log = ['Offline .NET SDK '+version+' | managed callbacks, synthetic input/audio, in-memory Wire',
           'Flight.cs sha256 '+hashlib.sha256((SRC/'Client/Flight.cs').read_bytes()).hexdigest()]
    common_hash = fingerprint(common, temp)
    log.append('Linked production sources sha256 '+common_hash)
    failed = False
    for name in suites:
        files = [harness/'Lab.cs', TESTS/'HelmPause/Program.cs']
        options = []
        if name == 'RadioWatch':
            files = [*sorted(harness.glob('*.cs')), ROOT/'Playtest/Host/Bridge.cs']
        if name == 'NativeFocus':
            files.append(TESTS/'NativeFocus/Checks.cs')
            options.append('-main:FocusChecks')
        dll = temp/(name+'.dll')
        inputs = fingerprint([usings, *files], temp)
        dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{
            'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
        build = run(temp, compiler, '-noconfig', '-nostdlib+', '-nologo', '-optimize+', '-warnaserror+',
                    '-define:ENABLE_LEGACY_INPUT_MANAGER;DIRECT', '-out:'+str(dll), *options,
                    *('-r:'+str(p) for p in refs.glob('*.dll')), usings, *common, *files)
        log.append(f'\n{name} build exit={build.returncode} | suite inputs sha256 {inputs}')
        if common_hash != fingerprint(common, temp) or inputs != fingerprint([usings, *files], temp):
            raise RuntimeError(f'{name}: inputs changed during the run; retry on stable sources')
        if build.returncode:
            log.append(build.stdout.rstrip())
            failed = True
            continue
        result = run(temp, dll, '--strict')
        log.extend([result.stdout.rstrip(), f'{name} exit={result.returncode}'])
        failed |= result.returncode != 0
    return '\n'.join(log)+'\n', failed


if __name__ == '__main__':
    names = ['HelmPause', 'RadioWatch', 'NativeFocus']
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--suite', choices=names, action='append')
    parser.add_argument('--out', help='Optional evidence file name, e.g. green.txt')
    args = parser.parse_args()
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as scratch:
        os.environ.update(TEMP=scratch, TMP=scratch, TMPDIR=scratch, DOTNET_CLI_HOME=scratch,
                          DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                          DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true')
        trace, failures = check(Path(scratch), args.suite or names)
    print(trace, end='')
    if args.out:
        if Path(args.out).name != args.out or not args.out.endswith('.txt'):
            parser.error('expected a .txt file name under Evidence/NativeFocus')
        (OUT/args.out).write_text(trace, encoding='utf-8')
    raise SystemExit(int(failures))
