"""Offline: python -B Tests/MountLock/run.py [suite ...] from the project root."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / 'MountLock'
SUITES = {
    'MountLock': [],
    'PayAudit': ['--strict'],
    'ArcSafety': [],
    'GunDirector': [],
    'RigTrial': [],
    'BatteryDrill': [ROOT / 'Art/Anchors/fleet.json'],
    'WatchAudit': ['critical', 'priority', 'duel'],
    'BoardBalance': [],
    'Simulation': [],
    'Session': [],
    'ShipLog': [],
    'LongWire': ['.'],
    'Trials': [],
}


def run(work, names):
    env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_CLI_USE_MSBUILD_SERVER='0',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', MSBUILDDISABLENODEREUSE='1',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_PROCESSOR_COUNT='2')
    for key in ('DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'NUGET_SCRATCH',
                'HOME', 'USERPROFILE', 'APPDATA', 'LOCALAPPDATA', 'TEMP', 'TMP', 'TMPDIR'):
        (work / key).mkdir()
        env[key] = str(work / key)
    # Copy source only, preserving relative includes. Never build into an existing project's obj/.
    for name in ('global.json', 'NuGet.Config'):
        shutil.copyfile(HERE.parent / 'PayAudit' / name, work / name)
    for folder in ['Unity/Assets/Scripts/Simulation', 'Unity/Assets/Scripts/Session',
                   *('Tests/' + name for name in set(names) | {'PayAudit'})]:
        (work / folder).mkdir(parents=True)
        for file in (ROOT / folder).glob('*'):
            if file.suffix in ('.cs', '.csproj') or file.name == 'NuGet.Config':
                shutil.copyfile(file, work / folder / file.name)

    def dotnet(*args):
        result = subprocess.run(['dotnet', *args], cwd=work, env=env,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        try:
            text = result.stdout.decode('utf-8-sig')
        except UnicodeDecodeError:  # Older drills use the Windows console code page.
            text = result.stdout.decode('oem' if os.name == 'nt' else 'latin-1')
        text = text.replace('\r\n', '\n').strip()
        if result.returncode:
            print(text)
            raise SystemExit(result.returncode)
        return text

    print('SDK', dotnet('--version'), flush=True)
    for script in ('Fleet.cs', 'Guns.cs'):
        data = (work / 'Unity/Assets/Scripts/Simulation' / script).read_bytes()
        print(script, 'sha256', hashlib.sha256(data).hexdigest())
    for name in names:
        print('==', name, '==', flush=True)
        project = work / 'Tests' / name
        dotnet('build', project / (name + '.csproj'), '--disable-build-servers', '-m:1',
               '-p:Snapshot=' + work.as_posix(), '-p:NuGetAudit=false',
               '-p:UseSharedCompilation=false', '-c', 'Release', '-v:q')
        text = dotnet(project / 'bin/Release/net8.0' / (name + '.dll'), *SUITES[name])
        if name == 'WatchAudit':
            rows = [json.loads(line) for line in text.splitlines()]
            for case in SUITES[name]:
                ok = {(r['design'], r['crew']) for r in rows if r['test'] == case and r['status'] == 'pass'}
                if ok != {(h, c) for h in (2, 5, 10, 24) for c in range(3, 13)}:
                    raise SystemExit('Incomplete repair matrix: ' + case)
                print(f'PASS {case}: {len(ok)} hull/crew combinations')
        elif name == 'BatteryDrill':
            report = json.loads(text)
            print(json.dumps(report, indent=2))
            if report['errors'] or {'barrelHandoff', 'relay', 'roundClock', 'watchEvent'} & report['findings'].keys():
                raise SystemExit('Battery drill failed')
        else:
            print(text, flush=True)
        if name == 'LongWire':
            runpy.run_path(str(HERE.parent / name / 'report.py'))['summarize'](work)


if __name__ == '__main__':
    names = sys.argv[1:] or list(SUITES)
    if not set(names) <= SUITES.keys():
        raise SystemExit('Choose suites from: ' + ', '.join(SUITES))
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT, prefix='build-') as scratch:
        run(Path(scratch), names)
