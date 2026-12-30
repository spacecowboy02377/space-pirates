"""Build a private single-worker .NET 8 probe, publish only complete offline runs."""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse
import hashlib
import os
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SCRIPTS = ROOT / 'Unity' / 'Assets' / 'Scripts'
OUT = ROOT / 'Evidence' / 'CircuitBalance'


def manifest():
    sources = [*(SCRIPTS / 'Simulation').glob('*.cs'), SCRIPTS / 'Session' / 'Codec.cs',
               *(p for p in HERE.iterdir() if p.suffix in {'.py', '.cs', '.csproj', '.json', '.Config'})]
    return ''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(ROOT).as_posix()}\n'
                   for p in sorted(sources))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write', action='store_true', help='refresh Evidence/CircuitBalance')
    parser.add_argument('--strict', action='store_true', help='require every timed lap to take 120–300 s')
    opts = parser.parse_args()
    before = manifest()
    with TemporaryDirectory(dir=HERE, prefix='work-') as temp:
        work = Path(temp)
        env = dict(os.environ, DOTNET_PROCESSOR_COUNT='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_HOME=temp, TMP=temp, TEMP=temp, TMPDIR=temp,
                   NUGET_PACKAGES=str(work / 'packages'), NUGET_SCRATCH=str(work / 'scratch'),
                   NUGET_HTTP_CACHE_PATH=str(work / 'http'), NUGET_PLUGINS_CACHE_PATH=str(work / 'plugins'),
                   MSBUILDDISABLENODEREUSE='1')
        subprocess.run(['dotnet', 'build', 'CircuitBalance.csproj', '-c', 'Release', '-m:1', '-v:q',
                        '--disable-build-servers', '-p:BaseIntermediateOutputPath=' + temp + '/obj/',
                        '-o', work / 'bin'], cwd=HERE, env=env, check=True, timeout=90)
        data = work / 'data'
        data.mkdir()
        subprocess.run(['dotnet', work / 'bin' / 'CircuitBalance.dll'], cwd=data,
                       env=env, check=True, timeout=360)
        if manifest() != before:
            raise RuntimeError('Linked inputs changed during the run; rerun before publishing')
        (data / 'inputs.sha256').write_text(before, encoding='utf-8', newline='\n')
        from report import summarise
        missed = summarise(data)
        if opts.write:
            OUT.mkdir(parents=True, exist_ok=True)
            for p in sorted(data.iterdir()):
                shutil.copyfile(p, OUT / p.name)
        return int(opts.strict and missed > 0)


if __name__ == '__main__':
    raise SystemExit(main())
