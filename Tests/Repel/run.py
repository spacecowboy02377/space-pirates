"""Private, offline .NET 8 rules replay. Always use one frozen input set for both lanes."""
from pathlib import Path
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence' / 'Repel'
OBJ = HERE / 'obj'
PATCH = HERE / 'repel.patch'
SCRIPTS = ROOT / 'Unity' / 'Assets' / 'Scripts'
SUITES = ('BoardBalance', 'FirstWatch', 'Trials', 'SimulationTests', 'SessionTests')
ENV = dict(os.environ, DOTNET_CLI_HOME=str(OBJ / 'cli'), NUGET_PACKAGES=str(OBJ / 'packages'),
           TMP=str(OBJ / 'tmp'), TEMP=str(OBJ / 'tmp'), TMPDIR=str(OBJ / 'tmp'),
           DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
           DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
           MSBUILDDISABLENODEREUSE='1', DOTNET_EnableDiagnostics='0')


def invoke(*args, cwd=HERE, check=True):
    p = subprocess.run(args, cwd=cwd, env=ENV, capture_output=True, text=True, encoding='utf-8', errors='replace')
    if check and p.returncode:
        sys.exit(p.stdout + p.stderr)
    return p


def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def inputs(base):
    return {p.relative_to(base).as_posix(): digest(p) for p in sorted(base.glob('*/*.cs'))}


def prepare(base, alt, proposal, refresh):
    (OBJ / 'tmp').mkdir(parents=True, exist_ok=True)
    if refresh or not base.exists():
        if base.exists():
            shutil.rmtree(base)
        folders = {'Simulation': SCRIPTS / 'Simulation', 'Session': SCRIPTS / 'Session'}
        folders.update({s: ROOT / 'Tests' / s.removesuffix('Tests') for s in SUITES})
        for directory, src in folders.items():
            (base / directory).mkdir(parents=True)
            for file in src.glob('*.cs'):
                if file.name != 'Direct.cs':
                    shutil.copyfile(file, base / directory / file.name)
    for group in ('Simulation', 'Session', *SUITES):
        if not any((base / group).glob('*.cs')):
            sys.exit(f'Incomplete freeze: {group}; inspect sources and retry with --refresh')
    if not proposal:
        return base.name
    if alt.exists():
        shutil.rmtree(alt)
    shutil.copytree(base / 'Simulation', alt / 'Simulation')
    invoke('git', 'apply', '--check', '-p4', str(PATCH), cwd=alt)
    invoke('git', 'apply', '-p4', str(PATCH), cwd=alt)
    changed = [p.name for p in (alt / 'Simulation').glob('*.cs') if digest(p) != digest(base / 'Simulation' / p.name)]
    if changed != ['Watch.cs']:
        sys.exit(f'Unexpected proposal scope: {changed}')
    return alt.name


def compile_suite(snapshot, lane, suite):
    sub = f'{lane}/{suite}'
    invoke('dotnet', 'build', 'Repel.csproj', '--disable-build-servers', '-m:1', '--source', str(HERE),
           '-c', 'Release', '--nologo', f'-p:Snapshot={snapshot}', f'-p:Lane={lane}', f'-p:Suite={suite}',
           f'-p:BaseIntermediateOutputPath=obj/build/{sub}/', f'-p:BaseOutputPath=bin/{sub}/')
    print(f'{lane}: {suite} compiled')
    return HERE / 'bin' / sub / 'Release' / 'net8.0' / 'Repel.dll'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--refresh', action='store_true', help='replace the private freeze with current source')
    parser.add_argument('--joint', action='store_true', help='separate snapshot for concurrent watch work')
    parser.add_argument('--proposal', action='store_true')
    parser.add_argument('--record', action='store_true', help='require identical audit replay before saving')
    parser.add_argument('--suite', choices=('Repel', *SUITES), default='Repel')
    parser.add_argument('cases', nargs='*')
    a = parser.parse_args()
    base = OBJ / ('joint' if a.joint else 'frozen')
    alt = OBJ / ('combined' if a.joint else 'proposal')
    lane = prepare(base, alt, a.proposal, a.refresh)
    sdk = invoke('dotnet', '--version').stdout.strip()
    if not sdk.startswith('8.'):
        sys.exit('Need SDK 8, found ' + sdk)
    dll = compile_suite(base.name, lane, a.suite)
    cmd = ('dotnet', str(dll), *a.cases)
    result = invoke(*cmd, check=False)
    if a.record:
        if result.returncode not in (0, 1) or 'ERROR ' in result.stdout or result.stderr:
            sys.exit(result.stdout + result.stderr + 'Invalid run; evidence not updated')
        if a.cases:
            sys.exit('Do not overwrite full evidence with filtered results')
        if a.suite != 'Trials':
            replay = invoke(*cmd, check=False)
            if (replay.returncode, replay.stdout, replay.stderr) != (result.returncode, result.stdout, result.stderr):
                sys.exit('Non-deterministic output; evidence not updated')
        out = EVIDENCE / lane
        out.mkdir(parents=True, exist_ok=True)
        meta = {'sdk': sdk, 'frozen': inputs(base), 'patch': digest(PATCH) if a.proposal else None,
                'tests': {p.name: digest(p) for p in sorted(HERE.glob('*.cs'))},
                'watch': digest(OBJ / lane / 'Simulation' / 'Watch.cs')}
        (out / 'inputs.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='utf-8')
        (out / (a.suite + '.txt')).write_text(f'Exit {result.returncode} | .NET {sdk} | '
            + ('includes timed soak' if a.suite == 'Trials' else 'identical replay x2') + '\n'
            + result.stdout + result.stderr, encoding='utf-8')
    print(result.stdout, end='')
    print(result.stderr, file=sys.stderr, end='')
    return result.returncode


if __name__ == '__main__':
    raise SystemExit(main())
