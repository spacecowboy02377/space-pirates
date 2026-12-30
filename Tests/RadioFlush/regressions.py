"""python -B Tests/RadioFlush/regressions.py — keep legacy test output in a disposable tree."""
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/RadioFlush'


def stage(tmp):
    # Several runners resolve their output relative to their own source file.
    for name in ('Tests/RadioWatch', 'Tests/Simulation', 'Tests/Soundings', 'Tests/LinkRecovery',
                 'Tests/FlightFocus', 'Playtest/src', 'Unity/Assets/Scripts/Simulation',
                 'Unity/Assets/Scripts/Session', 'Unity/Assets/Scripts/Network',
                 'Unity/Assets/Resources/Foley', 'Unity/Assets/Resources/Cards'):
        shutil.copytree(ROOT/name, tmp/name, ignore=shutil.ignore_patterns('bin', 'obj', '__pycache__'))
    for name in ('Playtest/package.json', 'Playtest/Host/Bridge.cs', 'Art/Anchors/fleet.json',
                 'Tools/Heraldry/catalog.mjs', 'Tests/ViewAccess/layout.mjs',
                 'Unity/Assets/Scripts/Client/Flight.cs', 'Unity/Assets/Scripts/Client/Soundings.cs'):
        (tmp/name).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT/name, tmp/name)
    shutil.copyfile(tmp/'Tests/RadioWatch/global.json', tmp/'global.json')


def run(tmp, name, *command):
    p = subprocess.run(command, cwd=tmp, capture_output=True, text=True, encoding='utf8', errors='replace')
    log = p.stdout + p.stderr
    (OUT/name).write_text(log, encoding='utf8')
    if p.returncode:
        print(log[-3000:])
        return False
    counts = re.findall(r'^# (pass \d+|fail \d+|skipped \d+)', log, re.M)
    print(name, ', '.join(counts) if counts else log.strip().splitlines()[-1])
    return True


def soundings(tmp):
    # Exercise both reference mixes without the Unity editor, managed modules or shared builds.
    for project in ['Simulation', 'Soundings']:
        if not run(tmp, project+'.log', 'dotnet', 'build', 'Tests/'+project, '-c', 'Release',
                   '--disable-build-servers', '-p:TargetFrameworks=net8.0', '-p:RestoreSources='+str(tmp)):
            return False
    suite = runpy.run_path(str(tmp/'Tests/Soundings/check.py'))
    cases = suite['cases']
    report = dict(scenarios=len(cases), snapshots=sum(map(len, cases.values())), bank_clips=len(suite['pcm']))
    for label, cmd in [('Flight', ['node', 'Tests/Soundings/web.mjs']),
                       ('CPU probe', ['dotnet', 'Tests/Soundings/bin/Release/net8.0/Soundings.dll'])]:
        report[label] = suite['verify'](suite['run'](cmd))
    (OUT/'Soundings.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf8')
    print('Soundings:', len(cases), 'scenarios and', report['snapshots'], 'snapshots per client')
    return True


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as folder:
        tmp = Path(folder)
        os.environ.update(TMP=folder, TEMP=folder, TMPDIR=folder, DOTNET_CLI_HOME=folder,
                          DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                          DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false')
        stage(tmp)
        modules = tmp/'Playtest/node_modules'
        subprocess.run(['node', '-e', "require('node:fs').symlinkSync(process.argv[1],process.argv[2],'junction')",
                        ROOT/'Playtest/node_modules', modules], check=True, cwd=tmp)
        try:
            passed = [run(tmp, 'RadioWatch.txt', 'node', 'Tests/RadioWatch/run.mjs')]
            for suite in ('LinkRecovery', 'FlightFocus'):
                passed.append(run(tmp, suite+'.tap', 'node', '--test', 'Tests/'+suite+'/check.mjs'))
            passed.append(soundings(tmp))
        finally:
            modules.rmdir() if os.name == 'nt' else modules.unlink()
        return 0 if all(passed) else 1


if __name__ == '__main__':
    raise SystemExit(main())
