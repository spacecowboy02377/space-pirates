"""Private offline rule build; never patch, build or run a shared project."""
import argparse
import collections
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEST = ROOT / 'Evidence' / 'WatchAudit'
RULES = ('Reach', 'Trials', 'Triage', 'Simulation', 'Session', 'ArcSafety')


def sha(data):
    return hashlib.sha256(data).hexdigest()


def console(data):
    # Redirected .NET Console output may still use the Windows OEM code page.
    try:
        return data.decode('utf-8')
    except UnicodeDecodeError:
        return data.decode('oem' if os.name == 'nt' else 'cp437')


def environment(stage):
    env = dict(os.environ, DOTNET_PROCESSOR_COUNT='1', DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_EnableDiagnostics='0',
               MSBUILDDISABLENODEREUSE='1', MSBuildEnableWorkloadResolver='false',
               GIT_CONFIG_NOSYSTEM='1', GIT_CONFIG_GLOBAL=os.devnull)
    for key in ('DOTNET_CLI_HOME', 'APPDATA', 'LOCALAPPDATA', 'TMP', 'TEMP', 'TMPDIR', 'NUGET_PACKAGES',
                'NUGET_HTTP_CACHE_PATH', 'NUGET_PLUGINS_CACHE_PATH', 'NUGET_SCRATCH'):
        path = stage / key
        path.mkdir()
        env[key] = str(path)
    return env


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--proposal', action='store_true', help='apply the isolated proposals to a fresh private source snapshot')
    parser.add_argument('--rules', action='store_true', help='also compile and execute unchanged sibling suites in private')
    parser.add_argument('--record', action='store_true', help='replay in another process, verify identical results and write evidence')
    parser.add_argument('scenarios', nargs='*', help='optional scenario name filter for development only')
    opt = parser.parse_args()
    if opt.record and opt.scenarios:
        parser.error('record requires the entire matrix')
    lane = 'proposal' if opt.proposal else 'baseline'
    DEST.mkdir(parents=True, exist_ok=True)
    files = sorted(p for group in ('Simulation', 'Session') for p in (ROOT / 'Unity/Assets/Scripts' / group).glob('*.cs')
                   if p.name != 'Direct.cs')
    inputs = {p.relative_to(ROOT): p.read_bytes() for p in files}
    changes = sorted(HERE.glob('*.patch')) if opt.proposal else []
    if opt.proposal and not changes:
        raise SystemExit('No local proposal')
    with tempfile.TemporaryDirectory(dir=DEST, prefix='private-') as tmp:
        stage = Path(tmp)
        env = environment(stage)
        snap = stage / 'snapshot'
        for rel, data in inputs.items():
            (snap / rel).parent.mkdir(parents=True, exist_ok=True)
            (snap / rel).write_bytes(data)
        for patch in changes:
            subprocess.run(['git', 'apply', '--no-index', str(patch)], cwd=snap, env=env, check=True)

        def dotnet(*args):
            return subprocess.run(['dotnet', *args], cwd=HERE, env=env, capture_output=True, timeout=180)

        def build(suite):
            dst = stage / suite
            run = dotnet('build', 'WatchAudit.csproj', '-c', 'Release', '-m:1', '-nr:false', '--disable-build-servers',
                         '-p:Snapshot=' + snap.as_posix(), '-p:Suite=' + suite, '-p:BaseOutputPath=' + dst.as_posix() + '/bin/',
                         '-p:BaseIntermediateOutputPath=' + dst.as_posix() + '/obj/', '-o', str(dst / 'out'))
            if run.returncode:
                raise SystemExit((run.stdout + run.stderr).decode('utf-8', 'replace'))
            return str(dst / 'out/WatchAudit.dll')

        stats = {'lane': lane, 'sdk': dotnet('--version').stdout.decode().strip(),
                 'sourceSHA256': {k.as_posix(): sha(v) for k, v in inputs.items()},
                 'privateChanges': {k.as_posix(): sha((snap / k).read_bytes()) for k, v in inputs.items()
                                    if (snap / k).read_bytes() != v}, 'rules': {}}
        exe = build('WatchAudit')
        run = dotnet(exe, *opt.scenarios)
        if run.stderr or run.returncode not in (0, 1):
            raise SystemExit((run.stdout + run.stderr).decode('utf-8', 'replace'))
        rows = [json.loads(line) for line in run.stdout.splitlines()]
        if not rows or len({(r['test'], r['design'], r['crew']) for r in rows}) != len(rows):
            raise SystemExit('Empty or duplicate cases')
        for key in sorted({r['test'] for r in rows}):
            group = [r for r in rows if r['test'] == key]
            counts = collections.Counter(r['status'] for r in group)
            stats.setdefault('cases', {})[key] = dict(counts)
            sample = next((r for r in group if r['status'] == 'error'), None)
            if not sample and not opt.record:
                sample = next((r for r in group if r['status'] != 'pass'), group[0])
            print(key, dict(counts), json.dumps(sample, separators=(',', ':')) if sample else '', flush=True)
        if any(r['status'] == 'error' for r in rows):
            raise SystemExit('Invalid fixture or unexpected outcome; evidence not recorded')
        stats['totals'] = dict(collections.Counter(r['status'] for r in rows))
        print(lane, len(rows), stats['totals'], flush=True)
        if opt.record:
            again = dotnet(exe)
            if (again.stdout, again.stderr, again.returncode) != (run.stdout, run.stderr, run.returncode):
                raise SystemExit('Non-deterministic replay')
            stats['identicalProcesses'] = 2
            stats['traceSHA256'] = sha(run.stdout)
        if opt.rules:
            for suite in RULES:
                result = dotnet(build(suite))
                print(suite, result.returncode, flush=True)
                if result.returncode:
                    raise SystemExit((result.stdout + result.stderr).decode('utf-8', 'replace'))
                stats['rules'][suite] = {'exit': result.returncode, 'stdout': console(result.stdout).splitlines()}
        if any((ROOT / k).read_bytes() != v for k, v in inputs.items()):
            print('Concurrent edits outside this lane; evidence anchored to the captured source hashes.')
            stats['concurrentChanges'] = [k.as_posix() for k, v in inputs.items() if (ROOT / k).read_bytes() != v]
        if opt.record:
            stats['auditSHA256'] = {f.name: sha(f.read_bytes()) for f in sorted(HERE.iterdir()) if f.is_file() and f.suffix != '.md'}
            (DEST / f'{lane}.jsonl').write_bytes(run.stdout)
            (DEST / f'{lane}.json').write_text(json.dumps(stats, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
        return run.returncode


if __name__ == '__main__':
    raise SystemExit(main())
