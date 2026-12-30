"""From project root: python -B Tests/ClearSignal/run.py. 0 green, 1 regression, 2 setup error."""
from pathlib import Path
import hashlib
import os
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence' / 'ClearSignal'
SRC = HERE.parents[1] / 'Unity' / 'Assets' / 'Scripts'


def sources():
    return ''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(SRC).as_posix()}\n'
                   for group in ('Simulation', 'Session') for p in sorted((SRC / group).glob('*.cs'))
                   if p.name not in {'Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs'})


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='private-', dir=OUT) as temp:
        stage = Path(temp)
        env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_USE_MSBUILD_SERVER='0', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', MSBUILDDISABLENODEREUSE='1',
                   MSBuildEnableWorkloadResolver='false', DOTNET_EnableDiagnostics='0')
        for key in ('DOTNET_CLI_HOME', 'TEMP', 'TMP', 'TMPDIR', 'APPDATA', 'LOCALAPPDATA',
                    'NUGET_SCRATCH', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'NUGET_PLUGINS_CACHE_PATH'):
            (stage / key).mkdir()
            env[key] = str(stage / key)

        def dotnet(name, *args):
            result = subprocess.run(['dotnet', *args], cwd=HERE, env=env, timeout=120,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            (OUT / name).write_bytes(result.stdout)
            print(result.stdout.decode('utf-8', errors='replace').replace('\r\n', '\n').rstrip(), flush=True)
            return result.returncode

        before = sources()
        if dotnet('build.log', 'build', 'ClearSignal.csproj', '-c', 'Release', '--disable-build-servers',
                  '-m:1', '-nr:false', '--artifacts-path', stage / 'artifacts', '-o', stage / 'app'):
            return 2
        result = dotnet('results.log', stage / 'app' / 'ClearSignal.dll')
        if before != sources():
            print('Shared sources changed during the run. Repeat before citing results.')
            return 2
        (OUT / 'sources.sha256').write_text(before, encoding='utf-8')
        return result


if __name__ == '__main__':
    raise SystemExit(main())
