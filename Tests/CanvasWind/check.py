"""Run the packaged-mesh checks in dependency order without starting either client."""
import argparse
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def run(*cmd):
    result = subprocess.run(cmd, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    if result.returncode:
        sys.stderr.buffer.write(result.stdout)
        raise SystemExit(result.returncode)
    print('PASS', Path(cmd[-1]).name, flush=True)


def managed(project):
    run('dotnet', 'build', '-c', 'Release', '--no-restore', '--disable-build-servers',
        '-m:1', '-v:q', project)
    run('dotnet', project.parent / 'bin/Release/net8.0' / (project.stem + '.dll'))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--pixels', action='store_true', help='also recheck existing Flight captures')
    args = parser.parse_args()
    os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',
                      DOTNET_PROCESSOR_COUNT='1', OPENBLAS_NUM_THREADS='1', OMP_NUM_THREADS='1')
    os.environ.pop('PYTHONOPTIMIZE', None)  # mesh.py and pixels.py use assertions
    run('node', HERE / 'flight.mjs')
    managed(HERE / 'Check.csproj')
    run(sys.executable, '-B', HERE / 'mesh.py')
    run('node', HERE / 'parity.mjs')
    managed(HERE / 'Playback/Playback.csproj')
    run('node', HERE / 'sparse.mjs')
    if args.pixels:
        run(sys.executable, '-B', HERE / 'pixels.py')