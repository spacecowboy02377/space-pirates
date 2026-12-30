"""Run the route checks without writing to another suite or using shared builds."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys

here = Path(__file__).resolve().parent
root = here.parents[1]
out = root / 'Evidence' / 'RouteAdvice'
tmp = out / 'tmp'
for folder in (out / 'cli', tmp, out / 'nuget'):
    folder.mkdir(parents=True, exist_ok=True)
env = dict(os.environ, DOTNET_CLI_HOME=str(out / 'cli'), DOTNET_CLI_TELEMETRY_OPTOUT='1',
           DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_NOLOGO='1',
           DOTNET_GENERATE_ASPNET_CERTIFICATE='false', NUGET_PACKAGES=str(out / 'nuget'),
           NUGET_HTTP_CACHE_PATH=str(tmp / 'http'), NUGET_SCRATCH=str(tmp),
           TEMP=str(tmp), TMP=str(tmp), TMPDIR=str(tmp), MSBUILDDISABLENODEREUSE='1')
suites = ('RouteAdvice', 'RoutePlan', 'FirstWatch', 'PilotBook')


def run(name):
    project = here.parent / name / (name + '.csproj')
    build = out / 'build' / name
    dll = build / 'bin' / name / 'release' / (name + '.dll')
    log = out / (name + '.log')
    with log.open('wb') as stream:
        for args in (['build', str(project), '-c', 'Release', '--configfile', 'NuGet.Config',
                      '--disable-build-servers', '-p:UseSharedCompilation=false', '--artifacts-path', str(build)],
                     [str(dll)]):
            result = subprocess.run(['dotnet', *args], cwd=here, env=env, stdout=stream, stderr=subprocess.STDOUT)
            if result.returncode:
                break
    lines = log.read_text(encoding='utf-8', errors='replace').splitlines()
    print(name, 'FAIL' if result.returncode else 'PASS', lines[-1] if lines else 'no output')
    if result.returncode:
        for line in dict.fromkeys(s for s in lines if any(x in s for x in ('FAIL ', 'ERROR ', 'Exception:', ': error '))):
            print(line[:300])
    return result.returncode != 0


def manifest(names):
    scripts = root / 'Unity' / 'Assets' / 'Scripts'
    paths = [*(scripts / 'Simulation').glob('*.cs'), *(scripts / 'Session').glob('*.cs'),
             scripts / 'Network' / 'VoicePacket.cs']
    for name in names:
        paths.extend((here.parent / name).glob('*.cs*'))
    return ''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(root).as_posix()}\n'
                   for p in sorted(paths) if p.name != 'Direct.cs')


if __name__ == '__main__':
    names = sys.argv[1:] or suites
    if not set(names).issubset(suites):
        raise SystemExit('Expected suites: ' + ', '.join(suites))
    before = manifest(names)
    failures = [n for n in names if run(n)]
    if manifest(names) != before:
        raise SystemExit('Linked sources changed; rerun for stable evidence.')
    if not sys.argv[1:]:
        (out / 'inputs.sha256').write_text(before, encoding='utf-8', newline='\n')
    sys.exit(bool(failures))
