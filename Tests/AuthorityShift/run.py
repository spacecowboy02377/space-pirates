"""python -B Tests/AuthorityShift/run.py NEW-NAME [--baseline] [SUITE ...] — isolated .NET 8, offline."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
GAME = ROOT / 'Unity/Assets/Scripts'
# Only Flotilla and HandoverFix open sockets, via the loopback-only Flotilla fixture.
SUITES = {'AuthorityShift', 'Session', 'Trials', 'HandoverFix', 'Flotilla', 'LongWire', 'Succession',
          'MarketFix', 'TradeAudit', 'PrizeFix', 'AllegianceFix', 'ClaimFix', 'StationRace', 'PopulationFinal',
          'Simulation', 'RoutePlan', 'HelmPause', 'MountLock', 'WatchFix', 'ShopActions', 'BoardBalance', 'NavFix'}


def environment(stage):
    env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
               MSBUILDDISABLENODEREUSE='1', MSBuildEnableWorkloadResolver='false', DOTNET_EnableDiagnostics='0')
    for key in ('DOTNET_CLI_HOME', 'TMP', 'TEMP', 'TMPDIR', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH',
                'NUGET_PLUGINS_CACHE_PATH', 'NUGET_SCRATCH', 'APPDATA', 'LOCALAPPDATA'):
        path = stage / key
        path.mkdir()
        env[key] = str(path)
    return env


def fingerprint():
    return {p.relative_to(GAME).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for part in ('Simulation', 'Session') for p in sorted((GAME / part).glob('*.cs'))}


def check(suite, out, stage, env, override):
    def dotnet(log, *args):
        proc = subprocess.run(['dotnet', *args], cwd=HERE, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                              timeout=180, encoding='utf-8', errors='replace')
        (out / log).write_text(proc.stdout, encoding='utf-8')
        if proc.returncode or log.endswith('.log') and not log.endswith('.build.log'):
            print(proc.stdout.strip()[-1500:], flush=True)
        return proc.returncode

    if suite == 'StationRace':
        from StationRace.run import pin_cpu
        pin_cpu()
        env = dict(env, DOTNET_PROCESSOR_COUNT='1')
    build = stage / suite
    project = HERE.parent / suite / (suite + '.csproj')
    code = dotnet(suite + '.build.log', 'build', str(project), '-c', 'Release', '--artifacts-path', str(build), *override,
                  '-o', str(build / 'app'), '--disable-build-servers', '-m:1', '-nr:false',
                  '-p:RestoreConfigFile=' + str(HERE.parent / 'Armada/NuGet.Config'), '-p:NuGetAudit=false',
                  '-p:UseSharedCompilation=false', '-p:Lab=' + build.as_posix() + '/')
    if code:
        return code
    dll = str(build / 'app' / (suite + '.dll'))
    if suite == 'Flotilla':
        first = dotnet('resume.log', dll, '--resume-steering')
        return first or dotnet('Flotilla.json', dll)
    if suite == 'LongWire':
        from LongWire.report import summarize
        code = dotnet('LongWire.log', dll, str(out))
        if not code:
            summarize(out)
        return code
    return dotnet(suite + '.log', dll)


def main():
    before = sys.argv[2:3] == ['--baseline']
    suites = sys.argv[3 if before else 2:] or ['AuthorityShift']
    if before and not set(suites) <= {'AuthorityShift', 'StationRace', 'WatchFix'}:
        raise SystemExit('--baseline is only for AuthorityShift, StationRace and WatchFix')
    if len(sys.argv) < 2 or not re.fullmatch(r'[a-zA-Z0-9_-]{1,32}', sys.argv[1]) or not set(suites) <= SUITES:
        raise SystemExit(__doc__)
    sys.path.insert(0, str(HERE.parent))
    out = ROOT / 'Evidence/AuthorityShift' / sys.argv[1]
    out.mkdir(parents=True, exist_ok=False)
    results = {}
    original = fingerprint()
    sources = original.copy()
    with tempfile.TemporaryDirectory(prefix='private-', dir=out) as work:
        stage = Path(work)
        env = environment(stage)
        override = []
        if before:
            # Substitute only the archived GameSession whose hash matches the original red run.
            old = ROOT / 'Evidence/InputBurst/frozen/Unity/Assets/Scripts/Session/GameSession.cs'
            key = 'Session/GameSession.cs'
            sources[key] = hashlib.sha256(old.read_bytes()).hexdigest()
            if sources[key] != '68f8ea064dd3dfff343054928015845747ff57ac7bed3b2af60017b8020eee4e':
                raise SystemExit('Baseline is not the tested pre-fix file')
            copy = stage / 'sources'
            for file in sources:
                (copy / file).parent.mkdir(exist_ok=True, parents=True)
                shutil.copyfile(old if file == key else GAME / file, copy / file)
            override = ['-p:' + name + '=' + copy.as_posix() for name in ('Source', 'Game', 'Scripts')]
        for suite in suites:
            print('Testing', suite, flush=True)
            results[suite] = check(suite, out, stage, env, override)
            print(suite, 'exit', results[suite], flush=True)
    current = fingerprint()
    changed = sorted(k for k in original.keys() | current.keys() if original.get(k) != current.get(k))
    (out / 'index.json').write_text(json.dumps(dict(results=results, sha256=sources, changed=changed), indent=2), encoding='utf-8')
    if changed:
        print('Game sources changed during run:', changed)
    return int(any(results.values()) or bool(changed))


if __name__ == '__main__':
    sys.exit(main())
