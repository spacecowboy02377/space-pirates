"""Build and run the in-memory OpenWorld executable, using only the installed .NET 8 SDK."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence' / 'OpenWorld'


def fingerprint():
    scripts = ROOT / 'Unity' / 'Assets' / 'Scripts'
    files = [f for area in ('Session', 'Simulation') for f in sorted((scripts / area).glob('*.cs'))
             if f.name != 'Direct.cs']
    return ''.join(f'{hashlib.sha256(f.read_bytes()).hexdigest()}  {f.relative_to(ROOT).as_posix()}\n' for f in files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--save', action='store_true', help='record the completed suite in Evidence/OpenWorld')
    parser.add_argument('scenario', nargs='?', default='all',
                        choices=('all','raid','fleet','free','cap','gold','ore','ai','replay'))
    args = parser.parse_args()
    if args.save and args.scenario != 'all':
        parser.error('only save a full audit')
    with tempfile.TemporaryDirectory(dir=HERE, prefix='build-') as temp:
        work = Path(temp)
        env = dict(os.environ, DOTNET_CLI_HOME=temp, TMP=temp, TEMP=temp, TMPDIR=temp,
                   DOTNET_PROCESSOR_COUNT='1', DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   MSBUILDDISABLENODEREUSE='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   DOTNET_EnableDiagnostics='0', DOTNET_GCHeapHardLimit='8000000',
                   NUGET_PACKAGES=temp+'/packages', NUGET_HTTP_CACHE_PATH=temp+'/http',
                   NUGET_SCRATCH=temp+'/scratch', NUGET_PLUGINS_CACHE_PATH=temp+'/plugins')
        before = fingerprint()
        subprocess.run(['dotnet','build','OpenWorld.csproj','-c','Release','-m:1','-v:q',
                        '--disable-build-servers','-p:UseSharedCompilation=false',
                        '-p:BaseIntermediateOutputPath='+temp+'/obj/', '-o',temp+'/out'],
                       cwd=HERE, env=env, check=True, timeout=90)
        if before != fingerprint():
            raise RuntimeError('Game rules changed during compilation; rerun on a coherent revision')
        def run(scenario, folder):
            result = subprocess.run(['dotnet',temp+'/out/OpenWorld.dll',scenario,str(folder / 'orders.tsv')],
                                    cwd=HERE, env=env, stdout=subprocess.PIPE, encoding='utf-8', timeout=240)
            print(result.stdout, end='', flush=True)
            return result
        result = run(args.scenario, EVIDENCE if args.scenario == 'replay' else work)
        if args.save and result.returncode in (0,1) and result.stdout.endswith('END\n'):
            replay = run('replay', work)
            if replay.returncode or 'REPLAY OK:' not in replay.stdout:
                raise RuntimeError('Trace replay failed; keeping previous evidence')
            EVIDENCE.mkdir(parents=True, exist_ok=True)
            (EVIDENCE / 'results.txt').write_text(result.stdout, encoding='utf-8', newline='\n')
            (EVIDENCE / 'replay.txt').write_text(replay.stdout, encoding='utf-8', newline='\n')
            (EVIDENCE / 'sources.sha256').write_text(before, encoding='utf-8', newline='\n')
            (EVIDENCE / 'orders.tsv').write_bytes((work / 'orders.tsv').read_bytes())
        if before != fingerprint():
            print('Note: shared sources changed after compilation; results reflect the compiled snapshot.')
        return result.returncode


if __name__ == '__main__':
    sys.exit(main())
