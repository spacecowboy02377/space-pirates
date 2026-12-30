"""Admission checks on live shared sources; build entirely under Evidence/VersionGate."""
from pathlib import Path
from importlib.util import module_from_spec, spec_from_file_location
import argparse
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/VersionGate'
# Reuse the same isolated .NET home, caches and source inventory as the loopback matrix.
spec = spec_from_file_location('crossplay', HERE.parent / 'CrossPlay/run.py')
crossplay = module_from_spec(spec)
spec.loader.exec_module(crossplay)


def command(name, args, cwd, env, timeout=150):
    result = subprocess.run(args, cwd=cwd, env=env, timeout=timeout, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, encoding='utf-8', errors='replace')
    (OUT / (name + '.log')).write_text(result.stdout, encoding='utf-8')
    if result.returncode or name in ('VersionGate', 'CrossPlay'):
        print(result.stdout.strip())
    print(name, 'exit', result.returncode, flush=True)
    return int(result.returncode != 0)


def build(work, env, name, project=None):
    project = project or name
    suite = work / 'Tests' / name
    app = work / 'app' / name
    code = command(name + '-build', ['dotnet', 'build', suite / (project + '.csproj'), '--artifacts-path',
                   work / 'artifacts' / name, '--disable-build-servers', '--configfile',
                   HERE.parent / 'LongWire/NuGet.Config', '-p:NuGetAudit=false', '-p:UseSharedCompilation=false',
                   '-c', 'Release', '-m:1', '-v:q', '-o', app], work, env)
    if code:
        return None
    return app / (project + '.dll')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--matrix', action='store_true', help='also run the pinned Flight-03 loopback matrix')
    opt = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    data = crossplay.sources()
    with tempfile.TemporaryDirectory(prefix='work-', dir=OUT) as tmp:
        work = Path(tmp)
        env = crossplay.environment(work)
        shutil.copyfile(HERE.parent / 'LongWire/global.json', work / 'global.json')
        for name, body in data.items():
            target = work / 'Unity/Assets/Scripts' / name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(body)
        project = work / 'Tests/VersionGate'
        project.mkdir(parents=True)
        for name in ('Program.cs', 'VersionGate.csproj'):
            shutil.copyfile(HERE / name, project / name)
        dll = build(work, env, 'VersionGate')
        status = 1 if dll is None else command('VersionGate', ['dotnet', dll], work, env)
        if opt.matrix:
            status |= command('CrossPlay', [sys.executable, '-B', HERE.parent / 'CrossPlay/run.py',
                              '--strict', '--out', OUT / 'CrossPlay'], ROOT, env)
    if data != crossplay.sources():
        raise SystemExit('Game inputs changed during run; rerun')
    return status


if __name__ == '__main__':
    sys.exit(main())
