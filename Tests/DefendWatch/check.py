"""Build a fresh offline snapshot; never write another suite's bin, obj or reports."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/DefendWatch'
WATCH = Path('Unity/Assets/Scripts/Simulation/Watch.cs')
PATCH = Path('Tests/Repel/repel.patch')
SUITES = ('DefendWatch', 'Repel', 'BoardBalance', 'FirstWatch', 'Simulation', 'Session',
          'Trials', 'WatchAudit', 'WatchFix')
sys.dont_write_bytecode = True
# Reuse the exact WatchFix roster, bound appointment helper and offline environment.
fix = runpy.run_path(str(ROOT / 'Tests/WatchFix/check.py'))


def versions(stage):
    # The historical proposal has one hunk. Match all context, not its stale line number.
    patch = (stage / PATCH).read_text(encoding='utf-8').splitlines(keepends=True)
    assert len([s for s in patch if s.startswith('@@')]) == 1 and patch[2].startswith('@@')
    src = (stage / WATCH).read_bytes()
    newline = b'\r\n' if b'\r\n' in src else b'\n'
    old, new = (''.join(s[1:] for s in patch[3:] if s[0] != sign).encode().replace(b'\n', newline)
                for sign in '+-')
    if src.count(old) == 1 and new not in src:
        return src, src.replace(old, new)
    if src.count(new) == 1 and old not in src:
        return src.replace(new, old), src
    raise SystemExit('Skipper context changed: review the proposal before comparing')


def freeze(stage, suites):
    groups = {'Unity/Assets/Scripts/Simulation', 'Unity/Assets/Scripts/Session',
              'Tests/Repel', 'Tests/DefendWatch', 'Tests/BoardBalance', *('Tests/' + suite for suite in suites)}
    if {'WatchFix', 'WatchAudit'} & set(suites):
        groups.update(('Tests/WatchAudit', 'Tests/WatchFix'))
    files = [PATCH, Path('Playtest/qa/prize.mjs'), Path('Tests/WatchAudit/NuGet.Config'),
             Path('Tests/WatchAudit/run.py'), Path('Tests/WatchFix/check.py'),
             Path('Tests/DefendWatch/DefendWatch.csproj'), Path('Tests/DefendWatch/global.json'),
             Path('Tests/DefendWatch/check.py')]
    files += [p.relative_to(ROOT) for folder in groups for p in (ROOT / folder).glob('*.cs')
              if p.name != 'Direct.cs']
    for path in files:
        (stage / path).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT / path, stage / path)
    return {p.as_posix(): sha256((stage / p).read_bytes()).hexdigest() for p in sorted(files)}


def run(stage, suites, compare, record):
    inputs = freeze(stage, suites)
    env = fix['environment'](stage)
    cwd = stage / 'Tests/DefendWatch'
    bound = stage / 'BoundFleet.cs'
    if {'WatchFix', 'WatchAudit'} & set(suites):
        bound.write_bytes(fix['bound_fleet']())
        inputs['BoundFleet.cs'] = sha256(bound.read_bytes()).hexdigest()

    def dotnet(*args):
        return subprocess.run(['dotnet', *args], cwd=cwd, env=env, capture_output=True,
                              text=True, encoding='utf-8', errors='replace', timeout=180)

    sdk = dotnet('--version').stdout.strip()
    if not sdk.startswith('8.'):
        raise SystemExit('Need SDK 8, got ' + sdk)
    lanes = dict(zip(('original', 'proposal'), versions(stage))) if compare else {'current': (stage / WATCH).read_bytes()}
    bad = False
    for lane, source in lanes.items():
        (stage / WATCH).write_bytes(source)
        report = {'sdk': sdk, 'inputs': {**inputs, WATCH.as_posix(): sha256(source).hexdigest()}, 'results': {}}
        if record:
            dest = record / lane
            dest.mkdir(parents=True)
        for suite in suites:
            build = dotnet('build', 'DefendWatch.csproj', '-c', 'Release', '--disable-build-servers',
                           '--artifacts-path', stage / 'artifacts' / lane / suite, '-m:1', '-nr:false',
                           '--source', stage / 'NUGET_PACKAGES', '-p:Suite=' + suite,
                           '-p:BoundFleet=' + bound.as_posix(), '-p:RestoreConfigFile=' +
                           (stage / 'Tests/WatchAudit/NuGet.Config').as_posix())
            if build.returncode:
                raise SystemExit(build.stdout + build.stderr)
            exe = stage / 'artifacts' / lane / suite / 'bin/DefendWatch/release/DefendWatch.dll'
            args = fix['WATCH'] if suite == 'WatchAudit' else ('--strict',) if suite == 'BoardBalance' else ()
            result = dotnet(exe, *args)
            log = result.stdout
            if result.stderr or not log or result.returncode not in (0, 1):
                raise SystemExit(log + result.stderr)
            info = {'exit': result.returncode, 'sha256': sha256(log.encode()).hexdigest()}
            if suite in ('WatchAudit', 'WatchFix'):
                rows = [json.loads(line) for line in log.splitlines()]
                assert len({(r['test'], r['design'], r['crew']) for r in rows}) == len(rows)
                info['counts'] = Counter(r['status'] for r in rows)
                log = str(info['counts']) + '\n' + '\n'.join(str(r) for r in rows if r['status'] != 'pass')
            print(lane, suite, 'exit', result.returncode, log.strip().splitlines()[-1], flush=True)
            if result.returncode:
                bad = True
                print('\n'.join([s for s in log.splitlines() if s.startswith(('FAIL', 'ERROR'))][:5]))
            report['results'][suite] = info
            if record:
                (dest / (suite + '.txt')).write_text(log, encoding='utf-8', newline='\n')
        if record:
            (dest / 'results.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    return int(bad)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--compare', action='store_true', help='also replay the pre-fix behaviour (expected red)')
    cli.add_argument('--record', metavar='NEW_NAME', help='save logs to a NEW Evidence/DefendWatch subfolder')
    cli.add_argument('suites', nargs='*')
    opt = cli.parse_args()
    if set(opt.suites) - set(SUITES):
        cli.error('Available: ' + ', '.join(SUITES))
    OUT.mkdir(parents=True, exist_ok=True)
    folder = None
    if opt.record:
        if not opt.record.replace('-', '').isalnum():
            cli.error('Choose a short new alphanumeric name')
        folder = OUT / opt.record
        folder.mkdir()
    with TemporaryDirectory(prefix='sandbox-', dir=OUT) as temp:
        sys.exit(run(Path(temp), opt.suites or SUITES, opt.compare, folder))
