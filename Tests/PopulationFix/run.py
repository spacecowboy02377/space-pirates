"""Link unmodified test sources to current rules; no sockets, package feeds or shared outputs."""
from pathlib import Path
import argparse
import os
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
OPEN = HERE.parent / 'OpenWorld'  # pins the installed .NET 8 SDK and clears package feeds


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('suite', nargs='?', default='PopulationFix',
                   choices=('PopulationFix', 'OpenWorld', 'PrizeAudit', 'PrizeFix', 'Succession',
                            'Simulation', 'Session', 'Trials'))
    p.add_argument('scenarios', nargs='*')
    args = p.parse_args()
    if args.scenarios and args.suite != 'OpenWorld':
        p.error('scenario selectors apply to OpenWorld only')
    with tempfile.TemporaryDirectory(dir=HERE, prefix='isolate-') as d:
        env = dict(os.environ, DOTNET_CLI_HOME=d, TEMP=d, TMP=d, TMPDIR=d,
                   DOTNET_NOLOGO='1', DOTNET_PROCESSOR_COUNT='1', DOTNET_EnableDiagnostics='0',
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   MSBUILDDISABLENODEREUSE='1', DOTNET_GCHeapHardLimit='8000000',
                   NUGET_PACKAGES=d+'/packages', NUGET_HTTP_CACHE_PATH=d+'/http',
                   NUGET_SCRATCH=d+'/scratch', NUGET_PLUGINS_CACHE_PATH=d+'/plugins')

        def run(*cmd):
            return subprocess.run(['dotnet', *cmd], cwd=OPEN, env=env, timeout=240).returncode

        project = OPEN/'OpenWorld.csproj' if args.suite == 'OpenWorld' else HERE/'PopulationFix.csproj'
        if run('build', str(project), '-c', 'Release', '-m:1', '-v:q', '--disable-build-servers',
               '-p:UseSharedCompilation=false', '-p:Suite='+args.suite,
               '-p:BaseIntermediateOutputPath='+d+'/obj/', '-o', d+'/out'):
            return 2
        assembly = d+'/out/'+project.stem+'.dll'
        if args.suite != 'OpenWorld':
            return run(assembly)
        status = 0
        for case in args.scenarios or ['all']:
            trace = d+'/orders.tsv'
            outcome = run(assembly, case, trace)
            status = max(status, outcome)
            if outcome in (0, 1):
                status = max(status, run(assembly, 'replay', trace))
        return status


if __name__ == '__main__':
    sys.exit(main())
