"""Offline net8 harness. All temporary paths belong to this one run."""
from pathlib import Path
import os
import subprocess
import sys
import tempfile

from report import summarize

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence' / 'LongWire'


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='.work-', dir=OUT) as work:
        root = Path(work)
        env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', MSBUILDDISABLENODEREUSE='1',
                   TEMP=work, TMP=work, TMPDIR=work, DOTNET_CLI_HOME=work,
                   NUGET_PACKAGES=str(root/'packages'), NUGET_HTTP_CACHE_PATH=str(root/'http'),
                   NUGET_PLUGINS_CACHE_PATH=str(root/'plugins'), NUGET_SCRATCH=str(root/'nuget'))
        opts = dict(cwd=HERE, env=env)
        build = subprocess.run(['dotnet', 'build', 'LongWire.csproj', '-c', 'Release',
                                '--disable-build-servers', '--artifacts-path', work,
                                '-p:UseSharedCompilation=false', '-v:q'], **opts)
        if build.returncode:
            return 2
        dll = root/'bin'/'LongWire'/'release'/'LongWire.dll'
        code = subprocess.run(['dotnet', str(dll), str(OUT), *sys.argv[1:]], **opts).returncode
        if not code and len(sys.argv) == 1:
            summarize(OUT)
        return code


if __name__ == '__main__':
    sys.exit(main())
