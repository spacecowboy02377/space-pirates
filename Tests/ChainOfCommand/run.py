"""Run the offline .NET rules audit. Arguments are optional exact scenario names."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SCRIPTS = ROOT / 'Unity/Assets/Scripts'
EVIDENCE = ROOT / 'Evidence/ChainOfCommand'


def fingerprint():
    included = [p for p in HERE.iterdir() if p.is_file() and p.suffix in
                {'.cs', '.csproj', '.json', '.Config', '.py'}]
    included.extend(SCRIPTS.glob('Simulation/*.cs'))
    included.extend(p for p in SCRIPTS.glob('Session/*.cs') if p.name != 'Direct.cs')
    return ''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(ROOT).as_posix()}\n'
                   for p in sorted(included))


def main():
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix='run-', dir=EVIDENCE))
    print(out, flush=True)
    inputs = fingerprint()
    (out / 'inputs.sha256').write_text(inputs, encoding='utf-8')
    with tempfile.TemporaryDirectory(dir=out) as work:
        env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_EnableDiagnostics='0', MSBuildEnableWorkloadResolver='false',
                   MSBUILDDISABLENODEREUSE='1', DOTNET_PROCESSOR_COUNT='1')
        for name in ('DOTNET_CLI_HOME', 'APPDATA', 'LOCALAPPDATA', 'NUGET_PACKAGES', 'NUGET_SCRATCH',
                     'NUGET_HTTP_CACHE_PATH', 'NUGET_PLUGINS_CACHE_PATH', 'TEMP', 'TMP', 'TMPDIR'):
            folder = Path(work) / name
            folder.mkdir()
            env[name] = str(folder)

        def run(name, *args):
            r = subprocess.run(['dotnet', *args], cwd=HERE, env=env, stdout=subprocess.PIPE,
                               stderr=subprocess.STDOUT, encoding='utf-8', errors='replace', timeout=180)
            (out / name).write_text(r.stdout, encoding='utf-8')
            if name != 'repeat.log':
                print(r.stdout.strip(), flush=True)
            return r.returncode

        if run('build.log', 'build', 'ChainOfCommand.csproj', '-c', 'Release', '--artifacts-path', work,
               '-m:1', '-nr:false', '--disable-build-servers'):
            return 2
        dll = Path(work) / 'bin/ChainOfCommand/release/ChainOfCommand.dll'
        code = run('audit.log', str(dll), *sys.argv[1:])
        if code in (0, 1):
            repeat = run('repeat.log', str(dll), *sys.argv[1:])
            if code != repeat or (out / 'audit.log').read_bytes() != (out / 'repeat.log').read_bytes():
                print('Replay differed; check both logs.')
                return 2
    if fingerprint() != inputs:
        print('Inputs changed mid-run. Repeat against stable files.')
        return 2
    print('Identical process replays; inputs stable.')
    return code


if __name__ == '__main__':
    raise SystemExit(main())
