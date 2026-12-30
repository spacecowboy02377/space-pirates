"""Run offline on frozen source bytes; --write publishes only successful, current results."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from audit import audit

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / HERE.name
SDK, FX = '8.0.408', '8.0.21'


def inputs():
    files = [HERE / 'run.py', HERE / 'audit.py', HERE / 'Probe.csproj']
    for d in [ROOT / 'Unity/Assets/Scripts/Simulation', ROOT / 'Tests/Simulation', ROOT / 'Tests/RigTrial', HERE]:
        files.extend(d.glob('*.cs'))
    return {p.relative_to(ROOT): p.read_bytes() for p in sorted(files)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    options = parser.add_mutually_exclusive_group()
    options.add_argument('--write', action='store_true')
    options.add_argument('--verify', action='store_true', help='also require byte-for-byte replay of the published proof')
    args = parser.parse_args()
    if not __debug__:
        parser.error('assertions required; do not use -O')
    frozen = inputs()
    manifest = ''.join(f'{hashlib.sha256(b).hexdigest()}  {p.as_posix()}\n' for p, b in frozen.items())
    with TemporaryDirectory(dir=HERE, prefix='run-') as tmp:
        work = Path(tmp)
        for p, data in frozen.items():
            target = work / p
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
        assert inputs() == frozen
        env = dict(os.environ, TMP=tmp, TEMP=tmp, TMPDIR=tmp, DOTNET_CLI_HOME=tmp,
                   DOTNET_PROCESSOR_COUNT='1', DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', MSBUILDDISABLENODEREUSE='1',
                   NUGET_PACKAGES=str(work / 'pkg'), NUGET_SCRATCH=str(work / 'temp'),
                   NUGET_HTTP_CACHE_PATH=str(work / 'http'), NUGET_PLUGINS_CACHE_PATH=str(work / 'plugins'))
        (work / 'global.json').write_text(json.dumps({'sdk': {'version': SDK, 'rollForward': 'disable'}}))
        config = work / 'NuGet.Config'
        config.write_text('<configuration><packageSources><clear/></packageSources></configuration>')
        output = work / 'results'
        output.mkdir()

        def dotnet(*cmd, cwd=work):
            run = subprocess.run(['dotnet', *cmd], cwd=cwd, env=env, stdout=subprocess.PIPE,
                                 stderr=subprocess.STDOUT, timeout=120)
            text = run.stdout.decode('utf-8-sig').replace('\r\n', '\n')
            if run.returncode:
                print(text)
                raise SystemExit(run.returncode)
            return text

        if dotnet('--version').strip() != SDK:
            raise RuntimeError('wrong SDK')
        dotnet('build', 'Tests/OrbitalRuns/Probe.csproj', '--disable-build-servers', '-c', 'Release',
               '--configfile', config, '-m:1', '-v:q', '-o', work / 'bin')
        log = dotnet('--fx-version', FX, work / 'bin' / 'Probe.dll', cwd=output)
        if not log.startswith(f'.NET {FX}, 30 Hz World.Step\n'):
            raise RuntimeError('wrong runtime or simulation clock: ' + log.splitlines()[0])
        result = f'SDK {SDK} Release, offline\n' + audit(output) + log
        print(result, end='')
        if inputs() != frozen or any((work / p).read_bytes() != b for p, b in frozen.items()):
            raise RuntimeError('inputs changed; no publication')
        (output / 'inputs.sha256').write_text(manifest, encoding='utf-8', newline='\n')
        (output / 'summary.txt').write_text(result, encoding='utf-8', newline='\n')
        if args.verify:
            for p in output.iterdir():
                if (OUT / p.name).read_bytes() != p.read_bytes():
                    raise RuntimeError('replay differs: ' + p.name)
            print('PASS exact replay, including input hashes')
        if args.write:
            OUT.mkdir(parents=True, exist_ok=True)
            for p in output.iterdir():
                (OUT / p.name).write_bytes(p.read_bytes())


if __name__ == '__main__':
    main()
