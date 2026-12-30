"""04.5 ZIP; real, isolated solo voyages, normal UI only. Run from project root with -B."""
from hashlib import file_digest, sha256
from http.client import HTTPConnection
from pathlib import Path, PurePosixPath
import argparse
import json
import shutil
import sys
import tempfile
import time
import zipfile

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/LongHaul'
ZIP = ROOT / 'Evidence/Packages/Release045/SolarCutthroats-Flight.zip'
MANIFEST = ROOT / 'Evidence/Release045/Release.json'
EXE = 'SolarCutthroats.exe'
sys.path.insert(0, str(HERE.parent / 'PortProof'))
import owned

owned.ADDRESS = ('127.0.0.1', 39751)
owned.ORIGIN = 'http://127.0.0.1:39751'


def digest(path):
    with path.open('rb') as f:
        return file_digest(f, 'sha256').hexdigest()


def extract(work, info):
    ref = json.loads(MANIFEST.read_bytes())
    info.update(archive=ZIP.relative_to(ROOT).as_posix(), sha256=digest(ZIP), manifestSHA256=digest(MANIFEST))
    if info['sha256'] != ref['archives'][0] or info['sha256'] != 'e80407e85d29fce78ffdf8aba2f4bcb0a4962dcc70e0db67e83d84660015bad7':
        raise ValueError('Not the reviewed 04.5 ZIP')
    dest = work / 'extract'
    dest.mkdir()
    files = info['members'] = {}
    with zipfile.ZipFile(ZIP) as z:
        for name in z.namelist():
            if name.endswith('/'):
                continue
            p = PurePosixPath(name)
            if p.is_absolute() or '..' in p.parts or ':' in name or '\\' in name or 'saves' in name.lower().split('/'):
                raise ValueError(name)
            tgt = dest.joinpath(*p.parts)
            tgt.parent.mkdir(parents=True, exist_ok=True)
            with z.open(name) as src, tgt.open('xb') as dst:
                shutil.copyfileobj(src, dst)
            files[name] = digest(tgt)
    app = dest / 'Builds/Playtest'
    assert files['Builds/Playtest/'+EXE] == ref['executables']['current']
    for fn, expected in ref['current']['retail'].items():
        assert files['Builds/Playtest/Flight/'+fn] == expected
    return app


def health(info):
    served = {}
    for name in ('index.html', 'flight.js', 'style.css', 'pcm.js', 'hull/02.glb'):
        conn = HTTPConnection(*owned.ADDRESS, timeout=7)
        try:
            conn.request('GET', '/' if name == 'index.html' else '/'+name)
            response = conn.getresponse()
            data = response.read()
            assert data and response.status == 200, name
            served[name] = sha256(data).hexdigest()
            assert served[name] == info['members']['Builds/Playtest/Flight/'+name], name
        finally:
            conn.close()
    return served


def launch(work, app, info, phase):
    out = work.parent / phase
    out.mkdir()
    save = work / 'bank'
    profile = work / phase
    env = owned.environment(profile)
    chrome = Path('C:/Program Files/Google/Chrome/Application/chrome.exe')
    if chrome.is_file():
        env['GAME_BROWSER'] = str(chrome)
    exe = app / EXE
    args = [str(exe), '--no-browser', '--port', str(owned.ADDRESS[1]), '--saves', str(save)]
    log = out / 'player.log'
    item = {'name': phase, 'args': args[1:], 'browser': Path(env['GAME_BROWSER']).name}
    info['runs'].append(item)
    owned.free()
    with owned.owned(args, app, env, log) as game:
        try:
            item['pid'] = game.pid
            owned.check_owner(game, exe, save, log)
            item['served'] = health(info)
            print(f'{phase} · owned {owned.ORIGIN} PID {game.pid}, verified ZIP and served bytes', flush=True)
            cmd = [shutil.which('node'), str(HERE / 'sail.mjs'), phase]
            with owned.owned(cmd, profile, env, out / 'sail.log') as client:
                item['browserExit'] = client.wait(timeout=300)
            print((out / 'sail.log').read_text(encoding='utf-8', errors='replace')[-2200:], flush=True)
            owned.check_owner(game, exe, save, log)
            item['leaseReleased'] = not list(save.glob('*.lock'))
            assert item['leaseReleased'] and not (app/'Saves').exists() and not (profile/'Saves').exists()
            item['ledgers'] = {p.name: json.loads(p.read_bytes()) for p in save.glob('*.json')}
        finally:
            item['stoppedByHarness'] = game.poll() is None
    item['exit'] = game.returncode
    owned.free()
    item['portReleased'] = True
    if item['browserExit']:
        raise RuntimeError(f'{phase}: {out / "sail.log"}')
    result = json.loads((out/'play.json').read_bytes())
    assert result['ok'] and not result['errors'] and item['stoppedByHarness']
    if phase != 'crew':
        assert list(item['ledgers']) == ['Captain-02.json']
        ledger = item['ledgers']['Captain-02.json']
        assert all(ledger[k] == v for k, v in result['final'].items()), ledger


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('scenario', nargs='?', choices=('full','iron','crew','gold','quiet'), default='full')
    kind = cli.parse_args().scenario
    OUT.mkdir(exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix=kind+'-', dir=OUT))
    work = out / 'work'
    print(out, flush=True)
    started = time.monotonic()
    info = {'origin': owned.ORIGIN, 'scenario': kind, 'ok': False, 'runs': [], 'scripts': {p.name: digest(p) for p in (HERE/'run.py', HERE/'sail.mjs', HERE.parent/'PortProof/owned.py')}}
    try:
        owned.free()
        work.mkdir()
        (work/'bank').mkdir()
        info['freshBank'] = not any((work/'bank').iterdir())
        app = extract(work, info)
        phases = {'full': ['iron','gold','crew'], 'gold':['quiet','gold']}.get(kind, [kind])
        for phase in phases:
            launch(work, app, info, phase)
        assert digest(app/EXE) == info['members']['Builds/Playtest/'+EXE]
        info['ok'] = True
    finally:
        if work.exists():
            shutil.rmtree(work)
        info.update(cleaned=not work.exists(), seconds=round(time.monotonic()-started, 2))
        with (out/'release.json').open('x', encoding='utf-8') as dest:
            json.dump(info, dest, indent=2)
        print(out/'release.json', flush=True)


if __name__ == '__main__':
    main()
