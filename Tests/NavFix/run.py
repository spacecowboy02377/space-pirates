"""Run offline flight checks with private .NET 8 outputs. No shared bins or reports."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
SOAK = HERE.parent / 'WorldSoak'  # Reuse SDK pin and offline restore settings.
REGRESSIONS = ('Simulation', 'Session', 'Trials', 'PrizeAudit', 'PilotBook', 'FirstWatch', 'TradeAudit')


def run(name):
    with tempfile.TemporaryDirectory(prefix='obj-', dir=HERE) as scratch:
        folder = Path(scratch)
        env = dict(os.environ, DOTNET_PROCESSOR_COUNT='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_HOME=scratch, TMP=scratch, TEMP=scratch, TMPDIR=scratch,
                   NUGET_PACKAGES=scratch+'/packages', NUGET_SCRATCH=scratch+'/nuget',
                   MSBUILDDISABLENODEREUSE='1')
        print('===', name, '===', flush=True)
        project = HERE.parent / name / (name+'.csproj')
        build = subprocess.run(['dotnet', 'build', project, '-c', 'Release', '-m:1', '-v:q',
                                '--disable-build-servers', '-p:UseSharedCompilation=false',
                                '-p:DefaultItemExcludes=obj/**', '-p:NuGetAudit=false',
                                '--configfile', SOAK / 'NuGet.Config',
                                '-p:BaseIntermediateOutputPath='+scratch+'/obj/', '-o', folder/'out'],
                               cwd=SOAK, env=env, timeout=90)
        if build.returncode:
            return False
        return subprocess.run(['dotnet', folder/'out'/(name+'.dll')], cwd=scratch,
                              env=env, timeout=90).returncode == 0


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--regressions', action='store_true', help='also run the offline gameplay suites')
    args = parser.parse_args()
    projects = ('NavFix',) + (REGRESSIONS if args.regressions else ())
    results = [run(name) for name in projects]
    print(f'{sum(results)}/{len(results)} suites passed')
    raise SystemExit(0 if all(results) else 1)
