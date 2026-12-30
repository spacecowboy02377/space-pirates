"""Offline only. Run from the project root: python -B Tests/PayAudit/run.py"""
import os
from pathlib import Path
import subprocess
import sys
import tempfile


HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence' / 'PayAudit'


def run(args):
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='build-', dir=OUT) as root:
        env = dict(os.environ, DOTNET_CLI_HOME=root, TMP=root, TEMP=root, TMPDIR=root,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', MSBUILDDISABLENODEREUSE='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   NUGET_PACKAGES=str(Path(root) / 'packages'))
        # Keep all restore, object, binary and compiler output local to this invocation.
        scratch = Path(root).as_posix()
        build = ['dotnet', 'build', 'PayAudit.csproj', '--disable-build-servers', '-c', 'Release',
                 '-p:BaseIntermediateOutputPath=' + scratch + '/obj/',
                 '-p:BaseOutputPath=' + scratch + '/bin/', '--nologo', '-v:q']
        subprocess.run(build, cwd=HERE, env=env, check=True)
        dll = Path(root) / 'bin' / 'Release' / 'net8.0' / 'PayAudit.dll'
        result = subprocess.run(['dotnet', str(dll), *args], cwd=HERE, env=env,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8')
        print(result.stdout, end='')
        if not args:
            (OUT / 'results.txt').write_text(result.stdout, encoding='utf-8')
        if args == ['--strict', 'rotation', 'relay']:
            (OUT / 'cooldown.txt').write_text(result.stdout, encoding='utf-8')
        return result.returncode


if __name__ == '__main__':
    sys.exit(run(sys.argv[1:]))
