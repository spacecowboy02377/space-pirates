"""Offline Flight-04 player gate. Supply a fresh Windows app directory or extracted Flight root."""
import argparse
from contextlib import contextmanager
from hashlib import sha256
from http.client import HTTPConnection
import json
from pathlib import Path
import shutil
import stat
import sys
import tempfile
import time
import traceback

from PIL import Image, ImageChops, ImageStat
from websockets.sync.client import connect

sys.dont_write_bytecode = True
from owned import ADDRESS, ORIGIN, check_owner, environment, free, owned

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/PortProof'
EXE = 'SolarCutthroats.exe'
GUIDE = ROOT / 'Tests/GuidePack'
sys.path.insert(0, str(GUIDE))
import check as guides


def local(path):
    if path.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        raise ValueError(f'Redirected input refused: {path}')
    return path


def snapshot(stage, app):
    if str(stage).startswith(('\\\\', '//')):
        raise ValueError('Use a local Windows stage')
    stage = local(stage.absolute())
    if stage == ROOT:
        raise ValueError('Specify a fresh stage, not the development root')
    source = stage
    if not (stage / EXE).is_file() and (stage / 'Builds').is_dir():
        source = local(local(stage / 'Builds') / 'Playtest')
    if not (source / EXE).is_file() or not (source / 'Flight').is_dir():
        raise ValueError(f'Expected SolarCutthroats.exe and Flight/ in {source}')
    local(source / 'Flight')
    app.mkdir()
    for item in source.iterdir():
        if item.name.casefold() == 'saves' or item.name.casefold().startswith('captain-'):
            raise ValueError('Use a fresh stage without player data')
        if item.name == EXE or item.suffix.lower() in {'.dll', '.json'}:
            shutil.copyfile(local(item), app / item.name)

    def validate(directory, names):
        for name in names:
            if name.casefold() == 'saves' or name.casefold().startswith('captain-'):
                raise ValueError('Unexpected player data in Flight/')
            local(Path(directory) / name)
        return []

    shutil.copytree(source / 'Flight', app / 'Flight', copy_function=shutil.copyfile, ignore=validate)
    if source != stage or (stage / 'Docs').exists():
        return stage
    if stage.name.casefold() == 'playtest' and stage.parent.name.casefold() == 'builds':
        return stage.parent.parent
    return ROOT


def health(app):
    served = {}
    for route, name in [('/', 'index.html'), ('/flight.js', 'flight.js'), ('/style.css', 'style.css')]:
        conn = HTTPConnection(*ADDRESS, timeout=5)
        try:
            conn.request('GET', route)
            response = conn.getresponse()
            if response.status != 200:
                raise RuntimeError(f'HTTP {response.status} {route}')
            data = response.read()
            if not data or data != (app / 'Flight' / name).read_bytes():
                raise RuntimeError(f'Served bytes differ or empty: {route}')
            served[route] = sha256(data).hexdigest()
        finally:
            conn.close()
    return served


def reload_slot(bank, design, credits, kit):
    # Close while still in flight. The server must free the solo lease before acknowledging.
    with connect(ORIGIN.replace('http:', 'ws:') + '/flight', origin=ORIGIN, proxy=None,
                 open_timeout=5, close_timeout=4, ping_interval=None) as ws:
        ws.send(json.dumps(dict(op='start', design=design, mode='solo', name='Cove', crew=4, raid=True)))
        deadline = time.monotonic() + 8
        while time.monotonic() < deadline:
            packet = json.loads(ws.recv(timeout=4))
            if packet['status'] and not packet['world']:
                raise RuntimeError(packet['status'])
            if packet['ui'] and packet['world']:
                break
        else:
            raise TimeoutError(f'No live frame for hull {design}')
        hand = next(p for p in packet['world']['people'] if p['id'] == packet['id'])
        ship = next(s for s in packet['world']['ships'] if s['id'] == hand['ship'])
        found = (ship['design'], hand['credits'], hand['kit'])
        if found != (design, credits, kit) or packet['online']:
            raise RuntimeError(f'Wrong solo load: {found}')
        lease = bank / f'Captain-{design:02}.json.lock'
        if not lease.is_file():
            raise RuntimeError(f'Expected live lease for hull {design}')
    if ws.close_code != 1000 or lease.exists():
        raise RuntimeError(f'Unclean close for hull {design}: {ws.close_code}, lock={lease.exists()}')
    return {'hull': design, 'credits': credits, 'kit': kit, 'close': ws.close_code, 'leaseReleased': True}


def guide_jobs(root, work):
    # The stock --browser wrapper creates Evidence/GuidePack. Feed its real offline probe directly.
    names = [*guides.CARDS, 'Docs/Field-guide.md']
    data = {name: guides.exact(root, name).read_bytes() for name in names}
    audit = {'errors': []}
    guides.check_links(root, {name: raw.decode('utf-8-sig') for name, raw in data.items()}, audit)
    if audit['errors']:
        raise ValueError('; '.join(audit['errors'][:5]))
    links = {url for routes in audit['routes'].values() for url in routes}
    jobs = []
    for i, (name, (heading, _, _)) in enumerate(guides.CARDS.items()):
        path = work / f'Isolated card {i}' / name
        path.parent.mkdir(parents=True)
        path.write_bytes(data[name])
        fragments = sorted(url.split('#')[1] for url in links if url.startswith(name + '#'))
        jobs.append(dict(name=name, path=str(path), heading=heading, expected=audit['cards'][name],
                         routes=audit['routes'][name], fragments=fragments))
    return jobs


def check_frames(out, hulls):
    # Check the composited, HUD-free pictures; nonzero WebGL counters alone can mask a blank canvas.
    thumbnails = []
    for hull in hulls:
        name = f'Hull-{hull["design"]:02}.jpg'
        with Image.open(out / name) as image:
            thumb = image.convert('L').resize((80, 45))
        contrast = ImageStat.Stat(thumb).stddev[0]
        if contrast < 5 or any(ImageStat.Stat(ImageChops.difference(thumb, old)).mean[0] < 1 for old in thumbnails):
            raise RuntimeError(f'Blank or repeated framebuffer: {name}')
        hull['contrast'] = round(contrast, 2)
        thumbnails.append(thumb)


class Proof:
    def __init__(self, out, work, report):
        self.out, self.work, self.report = out, work, report
        self.app = work / 'player'
        self.env = environment(work)

    @contextmanager
    def host(self, name, saves):
        self.report['phase'] = name + ': startup'
        free()
        exe, log = self.app / EXE, self.out / (name + '.log')
        args = [str(exe), '--no-browser', '--port', str(ADDRESS[1]), '--saves', str(saves)]
        with owned(args, self.app, self.env, log) as process:
            record = {'phase': name, 'pid': process.pid, 'saves': saves.name}
            self.report['hosts'].append(record)
            try:
                check_owner(process, exe, saves, log)
                self.report['phase'] = name + ' health'
                record['servedSha256'] = health(self.app)
                self.report['phase'] = name
                print(f'PASS {name}: owned {ORIGIN}, served staged page, JS and CSS', flush=True)
                yield process
                check_owner(process, exe, saves, log)
            finally:
                record['stoppedByHarness'] = process.poll() is None
                if record['stoppedByHarness']:
                    process.terminate()
                record['exit'] = process.wait(timeout=8)
                free()
                record['portReleased'] = True

    def probe(self, name, args, timeout, data=None):
        log = self.out / (name + '.log')
        with owned(args, self.work, self.env, log, pipe=data is not None) as child:
            child.communicate(input=data, timeout=timeout)
        text = log.read_text(encoding='utf-8', errors='replace').strip()
        if child.returncode:
            detail = text[-1200:]
            if name == 'browser' and (self.out / 'player.json').is_file():
                errors = json.loads((self.out / 'player.json').read_bytes())['errors']
                detail = '; '.join(errors) or detail
            raise RuntimeError(f'{name} exited {child.returncode}: {detail}')
        return text

    def cards(self, docs):
        self.report['phase'] = 'offline help cards'
        jobs = guide_jobs(docs, self.work)
        result = json.loads(self.probe('cards', ['node', GUIDE / 'offline.mjs'], 75, json.dumps(jobs).encode()))
        if (not result['offline'] or result['errors'] or result['outsideRequests'] or
                set(result['cards']) != set(guides.CARDS)):
            raise RuntimeError(f'Offline guide failure: {result["errors"] or result["outsideRequests"] or "missing cards"}')
        self.report['guides'] = {'root': str(docs), 'cards': list(result['cards']),
                                 'landings': sum(len(c['landings']) for c in result['cards'].values())}
        print(f'PASS {len(jobs)} offline help cards from {docs}', flush=True)

    def interrupt(self, stage):
        self.report['phase'] = 'abrupt stop and manual recovery'
        snapshot(stage, self.app)
        if (self.app / 'SolarCutthroats.dll').is_file():
            raise ValueError('Use a frozen single-file player for --interruption')
        self.report['exeSha256'] = sha256((self.app / EXE).read_bytes()).hexdigest()
        print(self.probe('restart', ['node', HERE / 'restart.mjs'], 210), flush=True)
        trace = json.loads((self.out / 'solo.json').read_bytes())
        if not all(trace[key] for key in ('closed', 'released', 'free', 'complete')) or trace['errors']:
            raise RuntimeError('Incomplete interruption evidence')
        self.report.update(early=trace['early'], card=trace['card'], hosts=trace['children'],
                           served=trace['served'], port=trace['port'])
        self.report['url'] = f"http://127.0.0.1:{trace['port']}"

    def run(self, stage):
        free()
        self.report['phase'] = 'private copy'
        docs = snapshot(stage, self.app)
        self.report['exeSha256'] = sha256((self.app / EXE).read_bytes()).hexdigest()
        managed = self.app / 'SolarCutthroats.dll'
        if managed.is_file():
            self.report['dllSha256'] = sha256(managed.read_bytes()).hexdigest()
        bank = self.work / 'bank'
        bank.mkdir()
        with self.host('loopback', bank):
            output = self.probe('wire', [sys.executable, '-B', ROOT / 'Tests/Flight/loopback.py', ORIGIN], 45)
            print(output, flush=True)
            ledger = json.loads((bank / 'Captain-05.json').read_bytes())
            if (ledger['design'], ledger['credits'], ledger['kit']) != (5, 165, 1) or list(bank.glob('*.lock')):
                raise RuntimeError('Missing purchase or stale solo lease')
            self.report['loopback'] = output.splitlines()
        with self.host('restart', bank):
            self.report['restored'] = reload_slot(bank, 5, 165, 1)
            self.report['reacquired'] = reload_slot(bank, 5, 165, 1)
            print('PASS hull 05 after process restart: 165 cr, kit 1, clean close and reacquisition', flush=True)
        self.cards(docs)
        first = self.work / 'first-time'
        first.mkdir()
        with self.host('first-time', first) as process:
            output = self.probe('browser', ['node', HERE / 'player.mjs'], 180)
            print(output, flush=True)
            player = json.loads((self.out / 'player.json').read_bytes())
            if player['errors'] or [h['design'] for h in player['hulls']] != [2, 5, 10, 24]:
                raise RuntimeError('Browser probe incomplete')
            check_frames(self.out, player['hulls'])
            self.report['player'] = player
            if list(first.glob('*.lock')) or list(first.glob('*.json')):
                raise RuntimeError('Unbanked browser run left a lease or ledger')
            check_owner(process, self.app / EXE, first, self.out / 'first-time.log')
            self.report['afterTabClose'] = reload_slot(first, 24, 250, 0)
        if (self.app / 'Saves').exists() or (self.work / 'Saves').exists():
            raise RuntimeError('Default save path used')
        free()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stage', type=Path, required=True)
    parser.add_argument('--interruption', action='store_true', help='Test banked kit and held input across a real process crash')
    args = parser.parse_args()
    stage = args.stage
    OUT.mkdir(exist_ok=True, parents=True)
    out = Path(tempfile.mkdtemp(prefix='run-', dir=OUT))
    report = {'stage': str(stage), 'url': ORIGIN, 'ok': False, 'phase': 'preflight', 'hosts': []}
    started = time.monotonic()
    work = out / 'work'
    try:
        work.mkdir()
        try:
            proof = Proof(out, work, report)
            if args.interruption:
                proof.interrupt(stage)
            else:
                proof.run(stage)
        finally:
            shutil.rmtree(work)
        report.update(ok=True, phase='complete')
        print('PASS Flight-04: probes complete, owned hosts stopped, disposable files removed')
    except (Exception, KeyboardInterrupt) as exc:
        report['error'] = str(exc) or type(exc).__name__
        (out / 'failure.log').write_text(traceback.format_exc(), encoding='utf-8')
        print(f'FAIL {report["phase"]}: {report["error"]}')
    finally:
        report.update(cleaned=not work.exists(), seconds=round(time.monotonic() - started, 2))
        path = out / 'report.json'
        path.write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
        print(path)
    return int(not report['ok'])


if __name__ == '__main__':
    raise SystemExit(main())
