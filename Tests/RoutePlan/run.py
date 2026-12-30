"""Build and run the source-linked, offline RoutePlan checks. No game launch."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys

here = Path(__file__).resolve().parent
out = here.parents[1] / 'Evidence' / 'RoutePlan'
build = out / 'build'
tmp = out / 'tmp'
for folder in (out / 'cli', tmp, out / 'nuget'):
    folder.mkdir(parents=True, exist_ok=True)
env = dict(os.environ, DOTNET_CLI_HOME=str(out / 'cli'), DOTNET_CLI_TELEMETRY_OPTOUT='1',
           DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_NOLOGO='1',
           DOTNET_GENERATE_ASPNET_CERTIFICATE='false', NUGET_PACKAGES=str(out / 'nuget'),
           NUGET_HTTP_CACHE_PATH=str(tmp / 'http'), NUGET_SCRATCH=str(tmp),
           TEMP=str(tmp), TMP=str(tmp), TMPDIR=str(tmp), MSBUILDDISABLENODEREUSE='1')
def manifest():
    root = here.parents[1]
    rules = root / 'Unity' / 'Assets' / 'Scripts'
    paths = [*(rules / 'Simulation').glob('*.cs'), *(rules / 'Session').glob('*.cs'),
             rules / 'Network' / 'VoicePacket.cs', *here.glob('*.cs'), here / 'RoutePlan.csproj']
    return ''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(root).as_posix()}\n'
                   for p in sorted(paths) if p.name not in ('Direct.cs', 'VoyageFile.cs'))


inputs = manifest()
subprocess.run(['dotnet', 'build', 'RoutePlan.csproj', '-c', 'Release', '--configfile', 'NuGet.Config',
                '--disable-build-servers', '-p:UseSharedCompilation=false', '--artifacts-path', str(build)],
               cwd=here, env=env, check=True)
dll = build / 'bin' / 'RoutePlan' / 'release' / 'RoutePlan.dll'
result = subprocess.run(['dotnet', str(dll), *sys.argv[1:]], cwd=here, env=env,
                        stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
if manifest() != inputs:
    raise SystemExit('Linked sources changed during the run. Rerun for stable evidence.')
stem = 'focused' if sys.argv[1:] else 'voyage'
(out / (stem + '.log')).write_bytes(result.stdout)
(out / (stem + '.sha256')).write_text(inputs, encoding='utf-8', newline='\n')
sys.stdout.buffer.write(result.stdout)
sys.exit(result.returncode)
