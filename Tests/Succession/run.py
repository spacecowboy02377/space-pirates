"""Run from anywhere. No servers, package feeds or shared project builds."""
import os
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence' / 'Succession'
ENV = dict(os.environ, DOTNET_CLI_HOME=str(HERE / 'obj' / 'cli'),
           NUGET_PACKAGES=str(HERE / 'obj' / 'packages'), DOTNET_NOLOGO='1',
           DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
           DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',
           MSBUILDDISABLENODEREUSE='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1')


def run(*args, capture=False):
    return subprocess.run(['dotnet', *args], cwd=HERE, env=ENV, capture_output=capture,
                          text=True, encoding='utf-8', errors='replace')


def main(filters):
    build = run('build', 'Succession.csproj', '-c', 'Release', '--disable-build-servers',
                '--configfile', 'NuGet.Config', '-m:1', '--nologo')
    if build.returncode:
        return build.returncode
    command = ['bin/Release/net8.0/Succession.dll', *filters]
    first = run(*command, capture=True)
    print(first.stdout, end='')
    if first.stderr:
        print(first.stderr, file=sys.stderr)
    if not filters:
        second = run(*command, capture=True)
        if (first.returncode, first.stdout, first.stderr) != (second.returncode, second.stdout, second.stderr):
            print('Non-repeatable run; refusing to overwrite evidence.', file=sys.stderr)
            return 2
        print('Repeat matched (stdout, stderr, exit code).')
        OUT.mkdir(parents=True, exist_ok=True)
        sdk = run('--version', capture=True).stdout.strip()
        (OUT / 'results.txt').write_text(
            f'.NET SDK {sdk} | net8.0 Release | two identical runs | exit {first.returncode}\n'
            + first.stdout + first.stderr, encoding='utf-8')
    return first.returncode


if __name__ == '__main__':
    raise SystemExit(main(sys.argv[1:]))
