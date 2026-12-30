"""Offline SeatIntent replay: private source copies, SDK compiler, no restore or servers."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = ROOT / 'Evidence/SeatIntent'
BASE = OUT / '.lab/base'
GAME = Path('Unity/Assets/Scripts')


def copy_inputs():
    if BASE.exists():
        raise RuntimeError('Frozen baseline exists; pass --reuse to test it, or --refresh for current sources')
    files = ['README.md', 'Docs/Field-guide.md', 'Tests/RadioWatch/Lab.cs', 'Tests/HelmPause/Program.cs',
             'Playtest/Host/Bridge.cs', 'Playtest/package.json', 'Playtest/src/index.html',
             'Art/Anchors/fleet.json', 'Tools/Heraldry/catalog.mjs']
    files.extend(GAME / 'Client' / (name + '.cs') for name in ('Flight', 'OrbitalStage', 'TacticalDisplay', 'CanvasHud'))
    for pattern in ('Tests/KeyParity/*.cs', 'Tests/KeyParity/*.mjs', 'Tests/Session/*.cs', 'Playtest/src/*.js',
                    *(f'{GAME}/{part}/*.cs' for part in ('Session', 'Simulation', 'Network'))):
        files.extend(p.relative_to(ROOT) for p in ROOT.glob(pattern) if p.name != 'Wire.cs')
    files.extend(Path('Playtest/node_modules/three') / name for name in (
        'package.json', 'LICENSE', 'build/three.core.js', 'build/three.module.js',
        'examples/jsm/libs/fflate.module.js', 'examples/jsm/loaders/GLTFLoader.js',
        'examples/jsm/loaders/RGBELoader.js', 'examples/jsm/utils/BufferGeometryUtils.js'))
    for rel in files:
        dst = BASE / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        data = (ROOT / rel).read_bytes()
        if str(rel).endswith('.cs'):
            data = data.replace(b'\r\n', b'\n')
        dst.write_bytes(data)
    manifest = {str(p.relative_to(BASE).as_posix()): hashlib.sha256(p.read_bytes()).hexdigest()
                for p in sorted(BASE.rglob('*')) if p.is_file()}
    dump(OUT / 'inputs.json', manifest)
    print(f'Frozen: {len(manifest)} files (no real Wire)')


def dump(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + '\n', encoding='utf8', newline='\n')


def command(cwd, env, cmd):
    p = subprocess.run(cmd, cwd=cwd, env=env, capture_output=True, encoding='utf8', errors='replace')
    text = p.stdout + p.stderr
    if p.returncode and not (p.returncode == 1 and 'FAIL ' in text):
        raise RuntimeError(f'{cmd[0]} exited {p.returncode}: {text}')
    return text, p.returncode


def parity(tree, env, label):
    # The main candidate uses the untouched KeyParity runner and both original adapters.
    suite = tree / 'Tests/KeyParity'
    entry = suite / 'run.mjs'
    adapter = label in ('paired', 'repeat')
    if adapter:
        # Integration proof for #64 only: compile a transient guest binding. No change to Bridge.cs or JS.
        runner = entry.read_text(encoding='utf8')
        at = "    if(p.endsWith('/Instruments.cs')){"
        assert runner.count(at) == 1
        runner = runner.replace(at, '''    if(p==='Playtest/Host/Bridge.cs'){
      return save('GuestLift.g.cs',exactly(read(p),'if(game.Self?.room==Room.Helm){',
        'if(game.Hosting?game.Self?.room==Room.Helm:panel.HelmInput){'));
    }
''' + at)
        entry = suite / 'seat-run.mjs'
        entry.write_text(runner, encoding='utf8', newline='\n')
    log, rc = command(tree, env, ['node', str(entry)])
    verify, _ = command(tree, env, ['node', 'Tests/KeyParity/inspect.mjs'])
    (OUT / (label + '-parity.log')).write_text(log + verify, encoding='utf8')
    raw = (tree / 'Evidence/KeyParity/results.json').read_bytes()
    data = json.loads(raw)
    guest = [c for c in data['cases'] if c['id'].startswith('guest.')]
    assert len(guest) == 13 and sum(c['id'].endswith('-before-ack') for c in guest) == 6
    rows = []
    for c in guest:
        n = dict(c['initial'])
        transcript = []
        for e in c['events']:
            n.update(e['unityDelta'])
            if not e['keys']:
                continue
            pick = ('order', 'press', 'frame', 'room', 'slot', 'kind', 'focus', 'spot', 'ammo', 'docked', 'tab',
                    'snapshotDeck', 'viewDeck', 'shot', 'axes')
            fields = {k: n[k] for k in pick}
            changes = {k: v for k, v in e['webOverrides'].items() if k in pick}
            transcript.append(dict(keys=e['keys'], native=fields, webDelta=changes, packets=e['packets'], equal=e['equal']))
        rows.append(dict(id=c['id'], checks=c['checks'], paired=c['worldParity'], actions=transcript))
    failed = [(f['id'], f['what']) for f in data['failures']]
    details = [{key: f.get(key) for key in ('id', 'what', 'unity', 'web')} for f in data['failures']
               if f['id'].startswith('guest.')]
    native_bad = sorted({f['id'] for f in details if f['unity'] is not True})
    dump(OUT / (label + '-parity.json'), dict(sha256=hashlib.sha256(raw).hexdigest(), summary=data['summary'],
         failures=failed, guests=rows, keyparityExit=rc, guestLiftAdapter=adapter, guestFailures=details))
    bad = [c['id'] for c in guest if not c['worldParity'] or any(not ok for _, ok in c['checks'])]
    print(f'{label} native guests {len(guest) - len(native_bad)}/{len(guest)}; paired guests {len(guest) - len(bad)}/{len(guest)}; guest lift adapter: {adapter}')
    print('Guest failures:', ', '.join(bad) or 'none')
    print('Whole KeyParity:', data['summary']['failed'], 'failed checks;', 'exit', rc)
    base = OUT / 'base-parity.json'
    if label != 'base' and base.exists():
        prior = json.loads(base.read_bytes())
        added = sorted(set(failed) - set(map(tuple, prior['failures'])))
        print('New failures:', added)
        if added:
            return 1
    return int(bool(bad) or (label == "current" and rc != 0))


def checks(tree, env, label, session):
    lab = tree / 'compiler'
    lab.mkdir(exist_ok=True)
    versions = command(lab, env, ['dotnet', '--list-sdks'])[0]
    version, directory = re.findall(r'^(8\.\S+) \[(.+)\]', versions, re.M)[-1]
    kit = Path(directory) / version
    refs = max((kit.parents[1] / 'packs/Microsoft.NETCore.App.Ref').glob('8.*'),
               key=lambda p: tuple(map(int, p.name.split('.')))) / 'ref/net8.0'
    files = [p for part in ('Simulation', 'Session') for p in sorted((tree / GAME / part).glob('*.cs'))
             if p.name != 'Direct.cs']
    files.extend(sorted(((tree / 'Tests/Session') if session else HERE).glob('*.cs')))
    name = 'Session' if session else 'SeatIntent'
    args = ['-nologo', '-nostdlib+', '-warnaserror+', '-langversion:9', '-optimize+', '-out:' + name + '.dll',
            *(f'-r:"{r}"' for r in sorted(refs.glob('*.dll'))), *(f'"{p}"' for p in files)]
    (lab / 'compile.rsp').write_text('\n'.join(args), encoding='utf8')
    dump(lab / f'{name}.runtimeconfig.json', {'runtimeOptions': {'tfm':'net8.0', 'framework':
         {'name':'Microsoft.NETCore.App', 'version':'8.0.0'}}})
    command(lab, env, ['dotnet', str(kit / 'Roslyn/bincore/csc.dll'), '-noconfig', '@compile.rsp'])
    text, rc = command(lab, env, ['dotnet', name + '.dll'])
    (OUT / f'{label}-{name}.log').write_text(text, encoding='utf8', newline='\n')
    print(label, name, version, text.strip() if rc else f'exit {rc}, {text.count("PASS ")} passes')
    return rc


def main():
    global BASE, OUT
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('variant', choices=['base', 'candidate', 'paired', 'repeat', 'current'])
    p.add_argument('--suite', choices=['all', 'parity', 'direct', 'session'], default='all')
    group = p.add_mutually_exclusive_group()
    group.add_argument('--refresh', action='store_true')
    group.add_argument('--reuse', action='store_true')
    args = p.parse_args()
    if args.variant == 'current':
        # Rebuild the linked tree, never overwrite the historical red proof.
        OUT = OUT / 'linked'
        BASE = OUT / '.lab/base'
        args.refresh, args.reuse = True, False
    if args.refresh and BASE.exists():
        shutil.rmtree(BASE)
    if not BASE.exists() or not args.reuse:
        copy_inputs()
    manifest = json.loads((OUT / 'inputs.json').read_bytes())
    assert all(hashlib.sha256((BASE / name).read_bytes()).hexdigest() == dig for name, dig in manifest.items())
    name = args.variant
    tree = BASE.parent / ('red' if name == 'base' else name)
    if tree.exists():
        shutil.rmtree(tree)
    shutil.copytree(BASE, tree)
    tmp = tree / 'tmp'
    tmp.mkdir()
    env = dict(os.environ, TMP=str(tmp), TEMP=str(tmp), TMPDIR=str(tmp), DOTNET_CLI_HOME=str(tmp),
               DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_CLI_USE_MSBUILD_SERVER='0', DOTNET_PROCESSOR_COUNT='2')
    if name not in ('base', 'current'):
        command(tree, env, ['git', 'apply', '--no-index', '--whitespace=error', str(HERE / 'candidate.patch')])
    changed = sorted(k for k, h in manifest.items() if hashlib.sha256((tree / k).read_bytes()).hexdigest() != h)
    allowed = ['Session/Codec.cs', 'Session/Instruments.cs', 'Simulation/Fleet.cs', 'Simulation/Navigation.cs',
               'Simulation/Prize.cs', 'Client/Flight.cs']
    assert changed == ([] if name in ('base', 'current') else sorted((GAME / rel).as_posix() for rel in allowed)), changed
    result = 0
    if args.suite in ('direct','all'):
        result |= checks(tree, env, name, False)
    if args.suite in ('session','all'):
        result |= checks(tree, env, name, True)
    if args.suite in ('parity','all'):
        result |= parity(tree, env, name)
    return result


if __name__ == '__main__':
    sys.exit(main())
