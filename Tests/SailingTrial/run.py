"""Run only the current in-memory sailing trial. No game builds or saves."""
from pathlib import Path
from tempfile import TemporaryDirectory
import hashlib
import os
import shutil
import subprocess
import sys
from report import verify

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SCRIPTS = ROOT / 'Unity' / 'Assets' / 'Scripts'
OUT = ROOT / 'Evidence' / 'SailingTrial'


def manifest():
    files = [*(SCRIPTS / 'Simulation').glob('*.cs'),
             *(p for p in (SCRIPTS / 'Session').glob('*.cs')
               if p.name not in {'Direct.cs','SoloSlot.cs','VoyageFile.cs'}),
             *(p for p in HERE.iterdir() if p.suffix in {'.py','.cs','.csproj','.json','.Config'}),
             *(ROOT / p for p in ('Playtest/src/flight.js','Playtest/src/hud.js','Playtest/Host/Bridge.cs',
               'Docs/Field-guide.md','Docs/First-voyage.html','Docs/Stations.html'))]
    return {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(files)}


def main():
    before = manifest()
    baseline = {p: h for h, p in (l.split('  ',1) for l in
        (ROOT/'Evidence/CircuitBalance/inputs.sha256').read_text().splitlines())}
    changes = [p for p,h in before.items() if p in baseline and h != baseline[p]]
    print('Changed shared sources vs CircuitBalance:', ', '.join(changes) or 'none',flush=True)
    with TemporaryDirectory(dir=HERE, prefix='work-') as temp:
        work = Path(temp)
        env = dict(os.environ, DOTNET_PROCESSOR_COUNT='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_HOME=temp, TMP=temp, TEMP=temp, TMPDIR=temp,
                   NUGET_PACKAGES=str(work / 'packages'), NUGET_SCRATCH=str(work / 'scratch'),
                   NUGET_HTTP_CACHE_PATH=str(work / 'http'), NUGET_PLUGINS_CACHE_PATH=str(work / 'plugins'),
                   MSBUILDDISABLENODEREUSE='1')
        subprocess.run(['dotnet','build','SailingTrial.csproj','-c','Release','-m:1','-v:q',
                        '--disable-build-servers','--artifacts-path',str(work / 'artifacts'),
                        '--configfile',str(HERE / 'NuGet.Config')],
                       cwd=HERE, env=env, check=True, timeout=95)
        dll = work / 'artifacts/bin/SailingTrial/release/SailingTrial.dll'
        subprocess.run(['dotnet',dll,work], cwd=HERE,env=env,check=True,timeout=90)
        verify(work)
        if before != manifest():
            raise SystemExit('Inputs changed mid-test. Repeat against current sources.')
        if '--write' in sys.argv:
            OUT.mkdir(exist_ok=True)
            for p in [*work.glob('*.csv'),work/'report.md']:
                shutil.copyfile(p, OUT/p.name)
            (OUT/'inputs.sha256').write_text(''.join(f'{h}  {p}\n' for p,h in before.items()))


if __name__=='__main__':
    main()
