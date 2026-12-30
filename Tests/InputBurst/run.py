"""Offline Flight regressions. Compile and run unchanged suites in a private source snapshot."""
from pathlib import Path
import argparse, hashlib, json, os, shutil, subprocess, sys, tempfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/InputBurst'
OWN = ('Playtest/src/flight.js', 'Playtest/Host/Bridge.cs')
SCRIPTS = 'Unity/Assets/Scripts/'


def stage(tmp, base=ROOT):
    inputs = ['README.md', 'Docs/Field-guide.md', 'Art/Insignia/SolarCutthroats.ico', 'Playtest/package.json',
              'Art/Anchors/fleet.json', 'Tools/Heraldry/catalog.mjs']
    for folder in ('Playtest/src', 'Playtest/Host', *(SCRIPTS + d for d in ('Simulation','Session','Network','Client')),
                   *('Tests/'+d for d in ('FrameTime','ClockFix','FlightFocus','ViewAccess','KeyParity','HelmPause',
                                           'RadioWatch','StartFresh','InputBurst','BridgeFix','Flight','Recovery'))):
        source = ROOT if folder=='Tests/InputBurst' else base
        inputs.extend(p.relative_to(source).as_posix() for p in (source/folder).iterdir() if p.is_file())
    for name in inputs:
        (tmp/name).parent.mkdir(parents=True, exist_ok=True)
        source = ROOT if name in OWN or name.startswith('Tests/InputBurst/') else base
        shutil.copyfile(source/name, tmp/name)
    shutil.copytree(base/'Playtest/node_modules', tmp/'Playtest/node_modules')
    shutil.copyfile(tmp/'Tests/RadioWatch/global.json', tmp/'global.json')  # installed .NET 8 targeting pack


def execute(tmp, *cmd, allow=()):
    result = subprocess.run(cmd, cwd=tmp, timeout=180, encoding='utf-8', errors='replace',
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    if result.returncode and result.returncode not in allow:
        print(result.stdout)
        result.check_returncode()
    return result


def parity(tmp, output):
    # Run all original cases, including known guest/controller differences. Gate this work's local contracts.
    run = execute(tmp, 'node', 'Tests/KeyParity/run.mjs', allow=(1,))
    if not (tmp/'Evidence/KeyParity/results.json').exists():
        raise RuntimeError(run.stdout)
    print(execute(tmp, 'node', 'Tests/KeyParity/inspect.mjs').stdout)
    result = json.loads((tmp/'Evidence/KeyParity/results.json').read_bytes())
    assert run.returncode == int(bool(result['failures']))
    groups = ('burst.', 'fresh.', 'aim.', 'helm.', 'stations.', 'pause.', 'radio.binding-', 'restricted.surrender', 'walk.', 'repair.use')
    rows = [c for c in result['cases'] if c['id'].startswith(groups)]
    for group in groups:
        assert any(c['id'].startswith(group) for c in rows)
    failed = [c['id'] for c in rows if not c['worldParity'] or c['differingSteps'] or not all(ok for _,ok in c['checks'])]
    print('Local mismatches:', failed)
    keep = ('order','press','room','kind','slot','focus','ammo','shots','spot','nav','lock','docked','trim','shot','frame')
    witnesses = {}
    for c in rows:
        if not (c['id'].startswith(('burst.','fresh.')) or c['id']=='aim.diagonal'):
            continue
        native = c['initial']
        for step in c['events']:
            native.update(step['unityDelta'])
        web = native | c['events'][-1]['webOverrides']
        witnesses[c['id']] = dict(equal=c['worldParity'], final={k:web[k] for k in keep},
                                  packets=[p for e in c['events'] for p in e['packets']])
    assert len(witnesses) == 19
    summary = dict(summary=result['summary'], hashes=result['hashes'], mismatches=failed, witnesses=witnesses,
                   localCases=len(rows), localChecks=sum(len(c['checks']) for c in rows),
                   otherFindings=[(f['id'],f['what']) for f in result['failures'] if not f['id'].startswith(groups)])
    (OUT/output).write_text(json.dumps(summary, indent=2)+'\n', encoding='utf-8')
    if failed:
        raise SystemExit(1)


def build(tmp):
    execute(tmp, 'dotnet', 'build', 'Tests/InputBurst/Probe.csproj', '-c', 'Release', '--disable-build-servers',
            '--artifacts-path', tmp/'obj', '-o', tmp/'bin', '-v:q')
    return tmp/'bin/Probe.dll'


def edges(tmp):
    result = execute(tmp, 'node', '--no-warnings=ExperimentalWarning', 'Tests/InputBurst/edges.mjs', build(tmp))
    print(result.stdout)
    (OUT/'edges.txt').write_text(result.stdout, encoding='utf-8')


def browser(tmp):
    result = execute(tmp, 'node', 'Tests/InputBurst/browser.mjs', build(tmp), ROOT/'Evidence/Builds/Stage-J/Flight')
    print(result.stdout)
    (OUT/'browser.txt').write_text(result.stdout, encoding='utf-8')


def checks(tmp, name):
    commands = {
        'clock': [sys.executable, '-B', 'Tests/FrameTime/run.py'],
        'faults': [sys.executable, '-B', 'Tests/ClockFix/run.py', 'faults', '--out', 'private'],
        'voice': ['node', 'Tests/RadioWatch/run.mjs'],
        'focus': ['node', '--test', 'Tests/FlightFocus/check.mjs'],
        'bank': [sys.executable, '-B', 'Tests/StartFresh/run.py'],
    }
    result = execute(tmp, *commands[name], allow=(1,))
    text = result.stdout.replace(str(tmp), '<private>')
    print(text)
    (OUT/(name+'.txt')).write_text(text, encoding='utf-8')
    if result.returncode:
        raise SystemExit(result.returncode)
    for path in (tmp/'Evidence').rglob('*.json'):
        if path.name in ('controls.json', 'faults.json', 'wall.json'):
            shutil.copyfile(path, OUT/path.name)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('suite', choices=('parity','edges','browser','clock','faults','voice','focus','bank'))
    parser.add_argument('--frozen', action='store_true', help='Use a pre-staged Evidence/InputBurst/frozen snapshot except for files under test')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT, prefix='work-') as folder:
        tmp = Path(folder)
        os.environ.update(TEMP=folder, TMP=folder, TMPDIR=folder, DOTNET_CLI_HOME=folder,
                          DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                          DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_CLI_USE_MSBUILD_SERVER='0',
                          PYTHONUTF8='1', PYTHONDONTWRITEBYTECODE='1')
        stage(tmp, OUT/'frozen' if args.frozen else ROOT)
        print({name:hashlib.sha256((tmp/name).read_bytes()).hexdigest() for name in OWN}, flush=True)
        if args.suite=='parity':
            parity(tmp, 'parity.json' if args.frozen else 'current.json')
        elif args.suite=='edges':
            edges(tmp)
        elif args.suite=='browser':
            browser(tmp)
        else:
            checks(tmp,args.suite)


if __name__ == '__main__':
    main()
