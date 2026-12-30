"""Run live-source watch tests and optional adjacent suites in private .NET 8 outputs."""
import argparse
from collections import Counter
import json
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEST = ROOT / 'Evidence/WatchFix'
AUDIT = HERE.parent / 'WatchAudit'
sys.dont_write_bytecode = True
sys.path.insert(0, str(AUDIT))
from run import environment, sha, console, RULES

GUARDS = ('HandoverFix', 'FrameTime', *RULES, 'AllegianceFix', 'PrizeFix', 'FirstWatch', 'ShipLog')
# The old `battery` case assumes an operator change bypasses reload. The new
# `hot-battery` case covers the same matrix without weakening the barrel clock.
WATCH = ('recall-walk', 'recall-89', 'robot-90', 'standby-first', 'manual-first',
         'drive-relief', 'duel', 'priority', 'critical', 'fleet-bot', 'fleet-human',
         'focus-bot', 'focus-human', 'focus-disabled', 'pressure-walk', 'pressure-place',
         'pressure-control-walk', 'pressure-control-place')


def bound_fleet():
    # Use the presenter row bound to this exact hand and prize. The old Panel
    # helper still requires that the key is visible before issuing the press.
    original = (AUDIT / 'FleetOrders.cs').read_bytes()
    old = b'Panel("appoint");'
    if original.count(old) != 1:
        raise SystemExit('Review the historical appointment selector')
    # The historical drill supplied only the escort; press the unique current row
    # so its immutable destination also passes through the actual presenter.
    current = original.replace(old, b'Panel("appoint:"+captain.id+":"+rival.id);')
    current = current.replace(b'void Panel(string key) {', b'void Panel(string key) { if(key.StartsWith("command:")) key=ui.View().items.Single(a=>a.key.StartsWith(key+":")).key;')
    return current.replace(b'x.key=="command:"+rival.id ',b'x.key.StartsWith("command:"+rival.id+":") ')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--rules', action='store_true', help='also run prior checks including HandoverFix (local loopback only)')
    parser.add_argument('--record', action='store_true', help='replay and write results under Evidence/WatchFix/after (or legacy with --legacy)')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--extra', action='store_true', help='run only the extra cases')
    mode.add_argument('--legacy', action='store_true', help='run the complete original audit, including the obsolete early-fire attempt')
    parser.add_argument('tests', nargs='*', help='scenario filter (development only)')
    opt = parser.parse_args()
    if opt.record and (opt.tests or opt.extra):
        parser.error('record needs a complete audit')
    if opt.record and not (opt.rules or opt.legacy):
        parser.error('use --rules to record a complete current run')
    DEST.mkdir(parents=True, exist_ok=True)
    scripts = ROOT / 'Unity/Assets/Scripts'
    def inputs():
        groups = [scripts / 'Simulation', scripts / 'Session', AUDIT, HERE]
        files = [HERE / 'check.py', HERE / 'WatchFix.csproj', AUDIT / 'WatchAudit.csproj',
                 AUDIT / 'global.json', AUDIT / 'NuGet.Config', AUDIT / 'run.py']
        if opt.rules:
            groups += [scripts / 'Network'] + [HERE.parent / s for s in (*GUARDS, 'Flotilla', 'Reach/Rules')]
            files += [HERE.parent / 'Reach/Rules/Rules.csproj', HERE.parent / 'HandoverFix/HandoverFix.csproj',
                      ROOT / 'Art/Anchors/fleet.json']
        files += [p for folder in groups for p in sorted(folder.glob('*.cs'))]
        return {p.relative_to(ROOT).as_posix(): sha(p.read_bytes()) for p in files}
    report = {'inputs': inputs(), 'rules': {}}
    with tempfile.TemporaryDirectory(prefix='private-', dir=DEST) as tmp:
        stage = Path(tmp)
        env = environment(stage)
        bound = stage / 'FleetOrders.cs'
        if not opt.legacy:
            bound.write_bytes(bound_fleet())
            report['boundFleetSHA256'] = sha(bound.read_bytes())
        def dotnet(*args):
            # WatchAudit's pinned SDK and offline NuGet config. Never use a sibling's bin/obj.
            return subprocess.run(['dotnet', *args], cwd=AUDIT, env=env, capture_output=True, timeout=180)
        report['sdk'] = dotnet('--version').stdout.decode().strip()
        if not report['sdk'].startswith('8.'):
            raise SystemExit('Need .NET 8 SDK')
        def build(suite):
            folder = stage / suite
            project = {'WatchFix': HERE / 'WatchFix.csproj',
                       'WatchAudit': (AUDIT / 'WatchAudit.csproj' if opt.legacy else HERE / 'WatchFix.csproj'),
                       'HandoverFix': HERE.parent / 'HandoverFix/HandoverFix.csproj',
                       'FrameTime': HERE.parent / 'Reach/Rules/Rules.csproj'}.get(suite, AUDIT / 'WatchAudit.csproj')
            result = dotnet('build', str(project), '-c', 'Release', '--disable-build-servers', '-m:1', '-nr:false',
                            '-p:UseAppHost=false', '-p:UseSharedCompilation=false', '-p:NuGetAudit=false',
                            '-p:DefaultItemExcludes=obj/**',
                            '-p:BoundFleet=' + bound.as_posix(),
                            '-p:RestoreConfigFile=' + (AUDIT / 'NuGet.Config').as_posix(),
                            '-p:Snapshot=' + ROOT.as_posix(), '-p:Suite=' + suite,
                            '-p:BaseIntermediateOutputPath=' + folder.as_posix() + '/obj/',
                            '-p:BaseOutputPath=' + folder.as_posix() + '/bin/', '-o', str(folder / 'out'))
            if result.returncode:
                raise SystemExit(console(result.stdout + result.stderr))
            return str(folder / 'out' / (project.stem + '.dll'))
        records = {}
        suites = ['WatchAudit'] if opt.legacy else ['WatchFix'] if opt.extra else ['WatchAudit', 'WatchFix']
        for suite in suites:
            exe = build(suite)
            names = opt.tests or (WATCH if suite=='WatchAudit' and not opt.legacy else ())
            result = dotnet(exe, *names)
            if result.stderr or result.returncode not in (0, 1):
                raise SystemExit(console(result.stdout + result.stderr))
            if opt.record:
                again = dotnet(exe, *names)
                if (result.returncode, result.stdout, result.stderr) != (again.returncode, again.stdout, again.stderr):
                    raise SystemExit('Non-deterministic ' + suite)
            rows = [json.loads(line) for line in result.stdout.splitlines()]
            keys = {(r['test'], r['design'], r['crew']) for r in rows}
            if len(keys) != len(rows) or (not rows and not opt.tests):
                raise SystemExit('Empty or duplicate cases in ' + suite)
            counts = Counter(r['status'] for r in rows)
            print(suite, dict(counts), flush=True)
            for test in sorted({r['test'] for r in rows}):
                group = [r for r in rows if r['test'] == test]
                print(test, dict(Counter(r['status'] for r in group)), flush=True)
                for status in ('error', 'fail'):
                    sample = next((r for r in group if r['status'] == status), None)
                    if sample:
                        print(sample, flush=True)
            if rows:
                records[suite] = result.stdout
                report[suite] = {'counts': dict(counts), 'sha256': sha(result.stdout), 'exit': result.returncode}
        if not records:
            raise SystemExit('No matching cases')
        if opt.rules:
            for suite in GUARDS:
                result = dotnet(build(suite))
                print(suite, result.returncode, flush=True)
                report['rules'][suite] = {'exit': result.returncode, 'log': console(result.stdout + result.stderr).splitlines()}
                if result.returncode:
                    print('\n'.join(report['rules'][suite]['log']))
        if opt.record:
            changed = set(inputs().items()) ^ set(report['inputs'].items())
            if changed:
                raise SystemExit('Sources changed; retry: ' + ', '.join(sorted({k for k,v in changed})))
            out = DEST / ('legacy' if opt.legacy else 'after')
            out.mkdir(exist_ok=True)
            report['identicalProcesses'] = 2
            for name, data in records.items():
                (out / (name + '.jsonl')).write_bytes(data)
            (out / 'results.json').write_text(json.dumps(report, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
        return int(any(report[name]['exit'] for name in records) or any(r['exit'] for r in report['rules'].values()))


if __name__ == '__main__':
    raise SystemExit(main())
