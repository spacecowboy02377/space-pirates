"""Run Solar Cutthroats' offline .NET regression checks, one project at a time."""
import argparse
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import runpy
import subprocess
import tempfile
import time

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence' / 'Regression'

# Explicit commands, not discovery: neighbouring tests can require a live game,
# write to shared paths or open sockets. The full trial includes the short drills.
FAST = ('Simulation', 'Session', 'Trials short')
DEEP = (
    'Simulation', 'Session', 'Trials',
    'BridgeDeck', 'NativeLedger', 'FirstWatch', 'Triage', 'ShipLog',
    'PilotBook', 'BowClearance', 'NavFix', 'RoutePlan', 'RouteAdvice',
    'Geometry', 'Reach --mesh', 'GunDirector', 'ArcSafety', 'RigTrial',
    'PrizeFix', 'PrizeAudit', 'Succession', 'MarketFix', 'Receipts', 'TradeAudit',
    'ShopActions', 'ClaimRace', 'OpenWorld all orders.tsv',
)
# A standalone tier, not an extension of deep. Affinity-bound cases run last.
PVP = ('SeatIntent', 'AuthorityShift', 'PrizeFix', 'PrizeAudit', 'Succession',
       'ReadyTiming', 'StationRace')
PIN = {'WorldSoak': 'pin', 'StationRace': 'pin_cpu'}


def environment(work):
    home = str(work)
    return dict(os.environ, TMPDIR=home, TMP=home, TEMP=home, DOTNET_CLI_HOME=home,
                DOTNET_PROCESSOR_COUNT='1', DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                DOTNET_GENERATE_ASPNET_CERTIFICATE='false', MSBUILDDISABLENODEREUSE='1',
                NUGET_PACKAGES=str(work / 'packages'), NUGET_SCRATCH=str(work / 'scratch'),
                NUGET_HTTP_CACHE_PATH=str(work / 'http'), NUGET_PLUGINS_CACHE_PATH=str(work / 'plugins'))


def step(phase, command, cwd, env, timeout, transcript):
    transcript.append(f'[{phase}] {json.dumps(command)}')
    try:
        proc = subprocess.run(command, cwd=cwd, env=env, stdout=subprocess.PIPE,
                              stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, timeout=timeout,
                              creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    except subprocess.TimeoutExpired as error:
        status, code = 'TIMEOUT', None
        transcript.append((error.stdout or b'').decode('utf-8', errors='replace'))
        output = f'{phase} exceeded {timeout}s'
    except OSError as error:
        status, code, output = 'ERROR', None, str(error)
    else:
        code = proc.returncode
        status = 'PASS' if code == 0 else 'FAIL'
        output = proc.stdout.decode('utf-8-sig', errors='replace').replace('\r\n', '\n')
    transcript.extend([output, f'[{phase}: {status}, exit {code}]'])
    return status, code, output


def run_case(case, folder, timeout):
    name, *args = case.split()
    suite = 'Regression' if name in ('SeatIntent', 'ReadyTiming') else name
    project = ROOT / 'Tests' / suite / f'{name}.csproj'
    log = folder / f'{name}.log'
    started = time.monotonic()
    status, phase, code = 'PASS', 'setup', None
    output = ''
    transcript = []
    scenarios = {}
    print(f"RUN  {case}", flush=True)
    try:
        with tempfile.TemporaryDirectory(dir=folder, prefix='w-') as scratch:
            work = Path(scratch)
            env = environment(work)
            if name in PIN:
                # Only import the affinity helper. The sibling CLIs own shared
                # workspaces and reports; neither main() may run here.
                if os.name != 'nt' and not hasattr(os, 'sched_setaffinity'):
                    raise OSError(f'{name} requires Windows or Linux CPU affinity')
                pin = runpy.run_path(str(project.with_name('run.py'))).get(PIN[name])
                if not callable(pin):
                    raise OSError(f'{name}: missing {PIN[name]} affinity helper')
                pin()
            # The SDK's artifacts layout redirects both bin and obj, and still
            # excludes pre-existing bin/obj trees from implicit Compile globs.
            build = ['dotnet', 'build', str(project), '-c', 'Release', '-v:q', '-m:1',
                     '--configfile', str(HERE / 'NuGet.Config'), '-p:NuGetAudit=false',
                     '--disable-build-servers', '-p:UseSharedCompilation=false', '-p:UseAppHost=false',
                     '--artifacts-path', str(work / 'b'), '-o', str(work / 'out')]
            if name == 'StationRace':
                # Directory.Build.props otherwise points obj at Evidence/StationRace.
                build += ['-p:Variant=linked', '-p:Lab=' + work.as_posix() + '/']
            launch = ['dotnet', str(work / 'out' / f'{name}.dll')]
            phase = 'build'
            status, code, output = step(phase, build, HERE, env, timeout, transcript)
            if status == 'PASS':
                phase = 'run'
                if name == 'OpenWorld':
                    env.update(DOTNET_EnableDiagnostics='0', DOTNET_GCHeapHardLimit='8000000')
                status, code, output = step(phase, launch + args, work, env, timeout, transcript)
                # An invalid setup aborts OpenWorld's aggregate loop. Exercise the
                # remaining coverage independently; never replace the original red.
                if name == 'OpenWorld' and code == 2 and 'INVALID SETUP:' in output:
                    for scenario in ('raid', 'fleet', 'cap', 'free', 'gold', 'ore', 'ai'):
                        command = launch + [scenario, scenario + '.tsv']
                        label, rc, _ = step(scenario, command, work, env, timeout, transcript)
                        scenarios[scenario] = rc if rc is not None else label
    except OSError as error:
        status, code, output = 'ERROR', None, str(error)
        transcript.append(output)
    seconds = round(time.monotonic() - started, 2)
    log.write_text('\n'.join(transcript), encoding='utf-8')
    print(f'{status} {name} ({seconds:.2f}s, {phase}, exit {code}) - {log.name}', flush=True)
    diagnostics = []
    if status != 'PASS':
        lines = [line.strip() for line in output.splitlines() if line.strip()]
        issues = [line for line in lines if re.search(r'^FAIL|^ERROR|^INVALID SETUP:|Unhandled exception|: error ', line)]
        diagnostics = issues or lines[-4:]
        for line in diagnostics[:5]:
            print('  ' + line[:300], flush=True)
    if scenarios:
        print('  Diagnostic exits: ' + ', '.join(f'{key}={val}' for key, val in scenarios.items()))
    return dict(name=name, args=args, status=status, phase=phase, exit_code=code, seconds=seconds,
                log=log.name, diagnostics=diagnostics, scenarios=scenarios)


def execute(plan, tier, timeout):
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%SZ')
    folder = Path(tempfile.mkdtemp(prefix=f'{tier}-{stamp}-', dir=EVIDENCE))
    print(f'{tier}: {len(plan)} projects - {folder}', flush=True)
    started = time.monotonic()
    results = [run_case(case, folder, timeout) for case in plan]
    failed = [r['name'] for r in results if r['status'] != 'PASS']
    passed = len(results) - len(failed)
    seconds = round(time.monotonic() - started, 2)
    summary = dict(tier=tier, started_utc=stamp, seconds=seconds, passed=passed,
                   failed=len(failed), timeout=timeout, results=results)
    (folder / 'summary.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
    print(f'{tier}: {passed} passed, {len(failed)} failed in {seconds:.2f}s')
    if failed:
        print('Failed: ' + ', '.join(failed))
    return 1 if failed else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    tiers = parser.add_mutually_exclusive_group()
    parser.set_defaults(tier='fast')
    tiers.add_argument('--deep', dest='tier', action='store_const', const='deep', help='full trial and extended offline audits')
    tiers.add_argument('--pvp', dest='tier', action='store_const', const='pvp',
                       help='headless crew, prize and fire timing checks (StationRace: Windows/Linux)')
    parser.add_argument('--world-soak', action='store_true', help='add the affinity-bound navigation stress test to --deep (Windows/Linux)')
    parser.add_argument('--list', action='store_true', help='print projects and arguments without building')
    parser.add_argument('--only', nargs='+', metavar='PROJECT', help='restrict the selected tier to these names')
    parser.add_argument('--timeout', type=int, default=300, metavar='SECONDS', help='limit per build or execution (default: 300)')
    args = parser.parse_args()
    if args.timeout < 1:
        parser.error('--timeout must be a positive number of seconds')
    plan = {'fast': FAST, 'deep': DEEP, 'pvp': PVP}[args.tier]
    if args.world_soak:
        if args.tier != 'deep':
            parser.error('--world-soak requires --deep')
        plan += ('WorldSoak',)
    if args.only:
        unknown = set(args.only) - {case.split()[0] for case in plan}
        if unknown:
            parser.error('not in this tier: ' + ', '.join(sorted(unknown)) + '; check --list, --deep --list or --pvp --list')
        plan = [case for case in plan if case.split()[0] in args.only]
    if args.list:
        print(*plan, sep='\n')
        return 0
    return execute(plan, args.tier, args.timeout)


if __name__ == '__main__':
    raise SystemExit(main())