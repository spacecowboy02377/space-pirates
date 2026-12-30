"""Run a fresh local Flight-04-3 sortie; only this script starts and supervises the player."""
import argparse
import hashlib
from http.client import HTTPConnection
import json
from pathlib import Path, PurePosixPath
import shutil
import sys
import tempfile
import zipfile

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / 'FirstSortie'
ARCHIVE = ROOT / 'Builds' / 'Milestones' / 'Flight-04-3.zip'
sys.path.insert(0, str(HERE.parent / 'PortProof'))
import owned

owned.ADDRESS = ('127.0.0.1', 39783)
owned.ORIGIN = 'http://127.0.0.1:39783'


def digest(path):
    with path.open('rb') as data:
        return hashlib.file_digest(data, 'sha256').hexdigest()


def stage(app, report):
    app.mkdir()
    report['archive'] = str(ARCHIVE.relative_to(ROOT))
    report['zipSha256'] = digest(ARCHIVE)
    entries = {}
    with zipfile.ZipFile(ARCHIVE) as package:
        for name in package.namelist():
            if not name.startswith('Builds/Playtest/') or name.endswith('/'):
                continue
            sub = name.removeprefix('Builds/Playtest/')
            if sub != 'SolarCutthroats.exe' and not sub.startswith('Flight/'):
                continue
            parts = PurePosixPath(sub).parts
            if any(x in ('.', '..') or ':' in x or '\\' in x for x in parts):
                raise ValueError(name)
            path = app.joinpath(*parts)
            path.parent.mkdir(parents=True, exist_ok=True)
            with package.open(name) as src, path.open('xb') as dest:
                shutil.copyfileobj(src, dest)
            entries[sub] = digest(path)
    report['releaseFiles'] = entries
    assert 'SolarCutthroats.exe' in entries and 'Flight/flight.js' in entries


def health(app):
    served = {}
    for which in ('index.html', 'style.css', 'flight.js'):
        conn = HTTPConnection(*owned.ADDRESS, timeout=6)
        try:
            conn.request('GET', '/' if which == 'index.html' else '/' + which)
            res = conn.getresponse()
            data = res.read()
            assert res.status == 200 and data and data == (app / 'Flight' / which).read_bytes(), which
            served[which] = hashlib.sha256(data).hexdigest()
        finally:
            conn.close()
    return served


def exercise(out, work, app, env, report, route):
    saves = work / 'saves'
    saves.mkdir()
    exe = app / 'SolarCutthroats.exe'
    args = [str(exe), '--no-browser', '--port', str(owned.ADDRESS[1]), '--saves', str(saves)]
    log = out / 'player.log'
    report['exeSha256'] = digest(exe)
    report['args'] = args[1:]
    report['freshBank'] = not any(saves.iterdir())
    owned.free()
    with owned.owned(args, app, env, log) as player:
        report['pid'] = player.pid
        owned.check_owner(player, exe, saves, log)
        report['served'] = health(app)
        print('Owned', owned.ORIGIN, player.pid, flush=True)
        probe = [shutil.which('node'), str(HERE / 'sail.mjs'), route]
        with owned.owned(probe, work, env, out / 'sail.log') as node:
            code = node.wait(timeout=210)
        print((out / 'sail.log').read_text(encoding='utf-8', errors='replace')[-2600:], flush=True)
        report['browserExit'] = code
        owned.check_owner(player, exe, saves, log)
        if code:
            raise RuntimeError('Browser rehearsal failed; see ' + str(out / 'sail.log'))
        report['leaseReleased'] = not list(saves.glob('*.lock'))
        assert report['leaseReleased']
        report['stoppedByHarness'] = player.poll() is None
    report['playerExit'] = player.returncode


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('version', choices=['release', 'current', 'candidate'])
    parser.add_argument('route', choices=['free', 'iron', 'detour'])
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(dir=OUT, prefix=args.version + '-' + args.route + '-'))
    work = out / 'private'
    app = work / 'app'
    print(out, flush=True)
    env = owned.environment(work)
    chrome = Path('C:/Program Files/Google/Chrome/Application/chrome.exe')
    if chrome.is_file():
        env['GAME_BROWSER'] = str(chrome)
    report = {'version': args.version, 'route': args.route, 'origin': owned.ORIGIN,
              'probeSha256': digest(HERE / 'sail.mjs'), 'passed': False}
    try:
        owned.free()
        stage(app if args.version == 'release' else work / 'stock', report)
        if args.version != 'release':
            from private_build import prepare
            prepare(work, app, env, report, args.version)
        exercise(out, work, app, env, report, args.route)
        report['passed'] = True
    finally:
        try:
            shutil.rmtree(work)
            report['privateTreeRemoved'] = not work.exists()
            owned.free()
            report['portReleased'] = True
        finally:
            (out / 'host.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
