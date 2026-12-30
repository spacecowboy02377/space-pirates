"""python -B Tests/CrewRange/run.py NAME [--verify]  (fresh NAME for each run)"""
import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEST = ROOT / 'Evidence/CrewRange'
ARMADA = ROOT / 'Tests/Armada'
CONTROLS = {'short': 'requested crew not fully seated', 'rank': 'rank or HP',
            'helm': 'missing helm denial', 'noticket': 'unrestored berth',
            'wrongside': 'no authoritative shot', 'spare': 'expected refusal'}


def need(ok, why):
    if not ok:
        raise SystemExit('FAIL: ' + why)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def snapshot():
    paths = [p for d in ('Simulation', 'Session', 'Network')
             for p in (ROOT / 'Unity/Assets/Scripts' / d).glob('*.cs')]
    paths += [*ARMADA.glob('*.cs'), *(ARMADA / n for n in ('Armada.csproj', 'NuGet.Config', 'global.json')),
              HERE / 'CrewRange.cs', HERE / 'run.py']
    return {p.relative_to(ROOT).as_posix(): digest(p.read_bytes()) for p in sorted(paths)}


def run(folder):
    index = {'utc': datetime.datetime.now(datetime.timezone.utc).isoformat(), 'sourceRoot': ROOT.as_posix(),
             'command': f'python -B Tests/CrewRange/run.py {folder.name}', 'sha256': snapshot(), 'controls': {}}
    (folder / 'inputs.sha256').write_bytes(''.join(f'{sha}  {p}\n' for p, sha in index['sha256'].items()
                                                   if p.startswith('Unity/')).encode())
    with tempfile.TemporaryDirectory(dir=folder, prefix='private-') as tmp:
        stage = Path(tmp)
        project = stage / 'Tests/Armada'
        for name, sha in index['sha256'].items():
            path = project / 'CrewRange.cs' if name == 'Tests/CrewRange/CrewRange.cs' else stage / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes((ROOT / name).read_bytes())
            need(digest(path.read_bytes()) == sha, 'source changed copying ' + name)
        env = os.environ.copy()
        for key in ('DOTNET_CLI_HOME', 'TMP', 'TEMP', 'TMPDIR', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH',
                    'NUGET_PLUGINS_CACHE_PATH', 'NUGET_SCRATCH', 'APPDATA', 'LOCALAPPDATA'):
            (stage / key).mkdir()
            env[key] = str(stage / key)
        env.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                   DOTNET_EnableDiagnostics='0', MSBUILDDISABLENODEREUSE='1', MSBuildEnableWorkloadResolver='false')

        def dotnet(*args):
            return subprocess.run(['dotnet', *args], cwd=project, env=env, capture_output=True, text=True,
                                  encoding='utf-8', errors='replace', timeout=180)

        index['sdk'] = dotnet('--version').stdout.strip()
        need(index['sdk'].startswith('8.0.'), 'requires a stable .NET 8 SDK')
        build = dotnet('build', 'Armada.csproj', '-c', 'Release', '--disable-build-servers', '-m:1', '-nr:false',
                       '-p:StartupObject=CrewRange', '-o', str(stage / 'out'))
        index['buildExit'] = build.returncode
        (folder / 'build.txt').write_text(build.stdout + build.stderr, encoding='utf-8')
        need(not build.returncode, build.stdout + build.stderr)
        index['unchangedDuringBuild'] = snapshot() == index['sha256']
        need(index['unchangedDuringBuild'], 'source drift during build')
        dll = stage / 'out/Armada.dll'
        index['dllSha256'] = digest(dll.read_bytes())
        for key, reason in CONTROLS.items():
            result = dotnet(dll, key)
            need(result.returncode == 1 and reason in result.stderr, f'bad negative control: {key}\n' + result.stderr)
            index['controls'][key] = {'exit': result.returncode, 'failure': result.stderr.splitlines()[0]}
            print('RED', key, index['controls'][key]['failure'], flush=True)
        trial = dotnet(dll)
        index['runExit'] = trial.returncode
        if trial.stderr:
            (folder / 'failure.txt').write_text(trial.stderr, encoding='utf-8')
        cases = trial.stdout.encode('utf-8')
        (folder / 'cases.jsonl').write_bytes(cases)
        index['casesSha256'] = digest(cases)
        index['unchangedAtEnd'] = snapshot() == index['sha256']
    (folder / 'index.json').write_text(json.dumps(index, indent=2) + '\n', encoding='utf-8')
    need(not trial.returncode and index['unchangedAtEnd'], trial.stderr or 'source drift at end')


def verify(folder):
    index = json.loads((folder / 'index.json').read_bytes())
    need(index['sha256'] == snapshot() and index['unchangedDuringBuild'] and index['unchangedAtEnd'], 'input drift')
    manifest = {p: sha for sha, p in (s.split('  ') for s in (folder / 'inputs.sha256').read_text().splitlines())}
    need(manifest == {p: sha for p, sha in index['sha256'].items() if p.startswith('Unity/')}, 'input manifest')
    need(index['buildExit'] == index['runExit'] == 0 and index['sdk'].startswith('8.0.'), 'build/run')
    for key, reason in CONTROLS.items():
        red = index['controls'][key]
        need(red['exit'] == 1 and reason in red['failure'], 'control ' + key)
    data = (folder / 'cases.jsonl').read_bytes()
    need(digest(data) == index['casesSha256'], 'receipt mismatch')
    rows = [json.loads(line) for line in data.splitlines()]
    need([(r['design'], r['size']) for r in rows] == [(d, n) for d in ('02', '05', '10', '24') for n in range(3, 13)], 'matrix')
    for row in rows:
        n = row['size']
        need(row['runtime'].startswith('8.0.') and row['protocol'] == 4, 'runtime / protocol')
        seats = row['seated']
        need(len(seats) == n and [s[2:] for s in seats] == [[2, 240], [1, 160], [1, 160]] + [[0, 120]] * (n - 3), 'ranks/HP')
        need(all(len({s[i] for s in seats if s[i] > 0}) == n for i in (0, 1)), 'identities')
        need(row['ship'] != row['host'] and row['bind'].startswith('127.0.0.1:') and 1024 <= int(row['bind'].split(':')[1]) <= 65535, 'ships/transport')
        need(row['remotes'] == n + 2 and len(row['support']) == 3 and
             len(set(row['support'] + [s[0] for s in seats])) == n + 3, 'ship membership')
        helm, shots = row['helm'], row['guns']
        guests = [s[0] for s in seats[1:]]
        need(helm['id'] == seats[0][0] and helm['denied'] == guests and helm['reason'] == 'Only the captain steers'
             and helm['throttle'] > 0 and helm['yaw'] > 0 and helm['stopped'] == 0 and
             helm['unauthorizedBrake'] == 'Only the captain can set a course or brake', 'helm')
        need([s[0] for s in shots] == guests and len(set(s[2] for s in shots)) == n - 1 and
             all(s[1] in (1, 3, 5, 7) and s[2] > 0 for s in shots) and row['ammo'] == 70 - len(shots), 'guns')
        need(0 < row['targetHP'] < 100 and row['targetMode'] == ('Drifting' if row['targetHP'] < 18 else 'Sailing'), 'target damage')
        back = row['reconnect']
        need([back['id'], back['from'], back['rank'], back['hp']] == seats[1] and back['ship'] == row['ship'] and
             back['to'] > 0 and back['to'] not in {s[1] for s in seats} and back['rotated'] and back['relief'] < 0 and
             back['left'] < back['returned'] < back['deadline'] == back['left'] + 2701 and
             back['stale'].startswith('Hand already resumed') and shots[0][:2] == [back['id'], 1], 'resume')
        no_room = f"No open berth #{row['ship']} • "
        need(back['held'] == (no_room + '1 held for reconnect. Try later.' if n == 12 else None), 'held berth')
        need(row['full'] == 12 and row['over'] == no_room + 'full (12/12). Ask for another #.', 'overflow')
        need(row['commands'] == 6 + 3 * len(guests) + 4 * ((n - 2) // 4) and row['frame'] > back['returned'], 'commands')
    print('PASS', len(rows), 'cases,', sum(len(r['seated']) for r in rows), 'test-ship seats,',
          sum(len(r['guns']) for r in rows), 'guest shots,', sum(len(r['helm']['denied']) for r in rows),
          'helm denials,', sum(r['reconnect']['rotated'] for r in rows), 'resumes,',
          sum(bool(r['over']) for r in rows), '13th-seat refusals')


if __name__ == '__main__':
    if len(sys.argv) < 2 or not re.fullmatch('[a-zA-Z0-9_-]{1,32}', sys.argv[1]) or sys.argv[2:] not in ([], ['--verify']):
        raise SystemExit(__doc__)
    target = DEST / sys.argv[1]
    if len(sys.argv) == 2:
        target.mkdir(parents=True, exist_ok=False)
        run(target)
    verify(target)
