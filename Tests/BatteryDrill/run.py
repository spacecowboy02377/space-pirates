"""Offline reproducible GameSession drill. No third-party packages or player state."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence' / HERE.name
ANCHORS = ROOT / 'Art/Anchors/fleet.json'
SCRIPTS = ROOT / 'Unity/Assets/Scripts'


def inputs():
    digest = hashlib.sha256()
    files = [ANCHORS, *HERE.glob('*.cs'), HERE / 'BatteryDrill.csproj', HERE / 'run.py',
             HERE / 'global.json', HERE / 'NuGet.Config', *(SCRIPTS / 'Simulation').glob('*.cs')]
    files.extend(p for p in (SCRIPTS / 'Session').glob('*.cs')
                 if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs'))
    for path in sorted(files):
        digest.update(path.relative_to(ROOT).as_posix().encode() + b'\0' + path.read_bytes() + b'\0')
    return digest.hexdigest()


def run(work, repeats):
    env = os.environ.copy()
    for key in ('DOTNET_CLI_HOME', 'HOME', 'USERPROFILE', 'APPDATA', 'LOCALAPPDATA',
                'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'NUGET_PLUGINS_CACHE_PATH',
                'NUGET_SCRATCH', 'TEMP', 'TMP', 'TMPDIR'):
        path = work / key
        path.mkdir()
        env[key] = str(path)
    env.update(DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_CLI_USE_MSBUILD_SERVER='0',
               MSBUILDDISABLENODEREUSE='1', DOTNET_EnableDiagnostics='0',
               DOTNET_PROCESSOR_COUNT='2', MSBuildEnableWorkloadResolver='false')

    # Some Windows SDKs create a relative NuGet migration marker by the project.
    # Stage only the harness. The simulation and session remain linked at source.
    before = inputs()
    for file in [*HERE.glob('*.cs'), HERE / 'BatteryDrill.csproj', HERE / 'NuGet.Config', HERE / 'global.json']:
        (work / file.name).write_bytes(file.read_bytes())

    def dotnet(*args):
        return subprocess.check_output(['dotnet', *args], env=env, cwd=work,
                                       text=True, encoding='utf-8', errors='replace')

    version = dotnet('--version').strip()
    if not version.startswith('8.'):
        raise SystemExit('An already installed .NET 8 SDK is required')
    artifacts = work / 'out'
    try:
        print(dotnet('build', 'BatteryDrill.csproj', '--artifacts-path', artifacts, '-p:Scripts='+str(SCRIPTS),
                     '-c', 'Release', '--disable-build-servers', '-m:1', '-v:q').strip(), flush=True)
    except subprocess.CalledProcessError as exc:
        raise SystemExit(exc.output) from exc
    dll = artifacts / 'bin/BatteryDrill/release/BatteryDrill.dll'
    results = [dotnet(dll, ANCHORS) for _ in range(repeats)]
    if before != inputs():
        raise SystemExit('Source changed during run; rerun before using evidence.')
    if len(set(results)) != 1:
        raise SystemExit('Repeated simulation reports disagree.')
    return dict(sdk=version, inputsSHA256=before, identicalRuns=repeats, **json.loads(results[0]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--strict', action='store_true', help='also fail on gameplay discrepancies')
    parser.add_argument('--once', action='store_true', help='debug pass only; do not publish evidence')
    args = parser.parse_args()
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=EVIDENCE, prefix='isolated-') as temp:
        report = run(Path(temp), 1 if args.once else 2)
        text = json.dumps(report, indent=2) + '\n'
        print(text, end='')
        if not args.once:
            result = Path(temp) / 'report.json'
            result.write_text(text, encoding='utf-8')
            result.replace(EVIDENCE / result.name)
    if report['errors']:
        return 1
    return 2 if args.strict and report['findings'] else 0


if __name__ == '__main__':
    raise SystemExit(main())
