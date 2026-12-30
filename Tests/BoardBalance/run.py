"""Offline, isolated .NET 8 replay. Only replace the record after matching clean runs."""
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence' / 'BoardBalance'
OBJ = HERE / 'obj'
TMP = OBJ / 'tmp'
ENV = dict(os.environ, DOTNET_CLI_HOME=str(OBJ / 'cli'), NUGET_PACKAGES=str(OBJ / 'packages'),
           TMP=str(TMP), TEMP=str(TMP), DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
           DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',
           DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', MSBUILDDISABLENODEREUSE='1')


def dotnet(*args, capture=False):
    return subprocess.run(['dotnet', *args], cwd=HERE, env=ENV, text=True,
                          encoding='utf-8', errors='replace', capture_output=capture)


def main(args):
    TMP.mkdir(parents=True, exist_ok=True)
    build = dotnet('build', 'BoardBalance.csproj', '--disable-build-servers', '-m:1',
                   '--source', str(HERE), '-c', 'Release', '--nologo')
    if build.returncode:
        return build.returncode
    command = ['bin/Release/net8.0/BoardBalance.dll', *args]
    first = dotnet(*command, capture=True)
    print(first.stdout, end='')
    if first.stderr:
        print(first.stderr, end='', file=sys.stderr)
    if first.returncode or args:
        return first.returncode
    repeat = dotnet(*command, capture=True)
    if (first.stdout, first.stderr, first.returncode) != (repeat.stdout, repeat.stderr, repeat.returncode):
        print('Replay mismatch; evidence not replaced.', file=sys.stderr)
        return 2
    sdk = dotnet('--version', capture=True).stdout.strip()
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'results.txt').write_text(f'.NET SDK {sdk} | net8.0 Release | identical replay x2\n'
                                      + first.stdout + first.stderr, encoding='utf-8')
    print('Replay matched. Evidence/BoardBalance/results.txt')
    return 0


if __name__ == '__main__':
    raise SystemExit(main(sys.argv[1:]))
