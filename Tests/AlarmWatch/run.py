"""Build actual shared C# in a disposable, offline tree. No renderer or game files written."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / 'AlarmWatch'
SCRIPTS = Path('Unity/Assets/Scripts')
REGRESSIONS = ('Session', 'BridgeDeck', 'Triage', 'GunDirector')


def run(candidate, suite='AlarmWatch'):
    label = 'candidate' if candidate else 'baseline'
    if suite != 'AlarmWatch':
        label += '-' + suite
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='build-', dir=OUT) as tmp:
        work = Path(tmp)
        env = dict(os.environ, DOTNET_CLI_HOME=tmp, DOTNET_NOLOGO='1',
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', MSBuildEnableWorkloadResolver='false',
                   NUGET_PACKAGES=str(work / 'packages'), NUGET_HTTP_CACHE_PATH=str(work / 'cache'),
                   GIT_CEILING_DIRECTORIES=str(OUT), TEMP=tmp, TMP=tmp, TMPDIR=tmp)
        fingerprint = sha256()
        for group in ('Simulation', 'Session'):
            dst = work / SCRIPTS / group
            dst.mkdir(parents=True)
            for file in sorted((ROOT / SCRIPTS / group).glob('*.cs')):
                if file.name == 'Direct.cs':
                    continue
                data = file.read_bytes()
                fingerprint.update(file.name.encode() + b'\0' + data)
                (dst / file.name).write_bytes(data)
        if candidate:
            subprocess.run(['git', 'apply', '--no-index', '--whitespace=error', HERE / 'priority.patch'],
                           cwd=work, env=env, check=True)
        for file in [HERE / 'AlarmWatch.csproj', HERE / 'global.json', *(HERE.parent / suite).glob('*.cs')]:
            shutil.copyfile(file, work / file.name)
        (work / 'NuGet.Config').write_text('<configuration><packageSources><clear/></packageSources></configuration>')
        result = subprocess.run(['dotnet', 'build', 'AlarmWatch.csproj', '-c', 'Release', '--disable-build-servers',
                                 '-p:Scripts=Unity/Assets/Scripts',
                                 '--configfile', 'NuGet.Config', '--nologo'], cwd=work, env=env)
        result.check_returncode()
        # Only AlarmWatch sets Console.OutputEncoding. Adjacent Windows tests use the console page.
        encoding = 'utf-8'
        if os.name == 'nt' and suite != 'AlarmWatch':
            import ctypes
            encoding = 'cp' + str(ctypes.windll.kernel32.GetConsoleOutputCP() or 65001)
        trial = subprocess.run(['dotnet', 'bin/Release/net8.0/AlarmWatch.dll'], cwd=work, env=env,
                               stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding=encoding)
        report = f'{label} | shared sources SHA-256 {fingerprint.hexdigest()}\n'
        if candidate:
            report += f"patch SHA-256 {sha256((HERE / 'priority.patch').read_bytes()).hexdigest()}\n"
        report += trial.stdout + f'exit {trial.returncode}\n'
        (OUT / f'{label}.txt').write_text(report, encoding='utf-8')
        print(report, end='')
        return trial.returncode


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--candidate', action='store_true', help='apply the proposed diff only to temporary copies')
    parser.add_argument('--suite', choices=('AlarmWatch', *REGRESSIONS), default='AlarmWatch',
                        help='optionally replay an existing adjacent suite under the same restrictions')
    args = parser.parse_args()
    raise SystemExit(run(args.candidate, args.suite))
