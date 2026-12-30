"""Offline CPU-only HUD checks, always in a fresh Evidence/MedbayUI directory."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SCRIPTS = ROOT / 'Unity/Assets/Scripts'


def fingerprint(stage):
    inputs = list(HERE.glob('*.cs')) + [HERE / 'MedbayUI.csproj']
    if stage:
        inputs.append(ROOT / 'Evidence/Builds/Stage-O/SolarCutthroats.dll')
    else:
        inputs.extend(SCRIPTS.glob('Simulation/*.cs'))
        inputs.extend(p for p in SCRIPTS.glob('Session/*.cs') if p.name != 'Direct.cs')
    return ''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(ROOT).as_posix()}\n'
                   for p in sorted(inputs))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stage-o', action='store_true', help='reference the archived assembly, not current sources')
    parser.add_argument('--crew', type=int, choices=range(3, 13))
    parser.add_argument('--case', choices=['repair', 'mutiny', 'terms', 'last', 'skiff', 'capacity', 'prize', 'wreck'])
    args = parser.parse_args()
    root = ROOT / 'Evidence/MedbayUI'
    root.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix='stage-o-' if args.stage_o else 'source-', dir=root))
    print(out, flush=True)
    sources = fingerprint(args.stage_o)
    (out / 'inputs.sha256').write_text(sources, encoding='utf-8')
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        work = Path(tmp)
        env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   MSBUILDDISABLENODEREUSE='1', MSBuildEnableWorkloadResolver='false', DOTNET_EnableDiagnostics='0')
        for key in ('DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'NUGET_SCRATCH', 'NUGET_PLUGINS_CACHE_PATH',
                    'NUGET_HTTP_CACHE_PATH', 'APPDATA', 'LOCALAPPDATA', 'TMP', 'TEMP', 'TMPDIR'):
            (work / key).mkdir()
            env[key] = str(work / key)

        def run(log, *cmd):
            proc = subprocess.run(['dotnet', *cmd], cwd=HERE, env=env, stdout=subprocess.PIPE,
                                  stderr=subprocess.STDOUT, timeout=180, encoding='utf-8', errors='replace')
            (out / log).write_text(proc.stdout, encoding='utf-8')
            print(proc.stdout.strip()[-1600:], flush=True)
            return proc.returncode

        code = run('build.log', 'build', 'MedbayUI.csproj', '-c', 'Release', '--artifacts-path', str(work),
                   '--disable-build-servers', '-m:1', '-nr:false', '-p:StageO=' + str(args.stage_o).lower())
        if not code:
            dll = work / 'bin/MedbayUI/release/MedbayUI.dll'
            code = run('audit.log', str(dll), str(args.crew or 0), args.case or 'all')
    if fingerprint(args.stage_o) != sources:
        print('Inputs changed during run; repeat against stable sources.')
        return 2
    return code


if __name__ == '__main__':
    raise SystemExit(main())