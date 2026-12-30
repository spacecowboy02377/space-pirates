"""Isolated, real-time client for the frozen Flight Test Bridge. No simulation hooks."""
from contextlib import contextmanager
from hashlib import sha256
from http.client import HTTPConnection
import json
from pathlib import Path
import socket
import subprocess
from threading import Event, Thread
from time import monotonic

from websockets.sync.client import connect

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / 'Evidence/Builds/Stage-K'
SITE = BUILD / 'Flight'
EXE = BUILD / 'SolarCutthroats.exe'
PORT = 39465
ORIGIN = f'http://127.0.0.1:{PORT}'
EVIDENCE = ROOT / 'Evidence/Career'


def check(condition, why):
    if not condition:
        raise AssertionError(why)


def fingerprint():
    return {str(p.relative_to(BUILD)): sha256(p.read_bytes()).hexdigest()
            for p in (EXE, EXE.with_suffix('.dll'), SITE/'flight.js', SITE/'index.html')}


class Run:
    def __init__(self, name):
        check(name.isascii() and name.replace('-', '').isalnum(), 'Use a new short run name')
        self.folder = EVIDENCE / name
        self.saves = self.folder / 'saves'
        self.folder.mkdir(parents=True, exist_ok=False)
        self.saves.mkdir()
        self.begin = monotonic()
        self.boot = 0
        self.records = []
        self.hashes = fingerprint()
        self.record('build', files=self.hashes, origin=ORIGIN)

    def record(self, mark, **data):
        entry = dict(seconds=round(monotonic()-self.begin, 3), boot=self.boot, mark=mark, **data)
        self.records.append(entry)
        with (self.folder/'trace.jsonl').open('a', encoding='utf-8') as out:
            print(json.dumps(entry, ensure_ascii=False), file=out)
        return entry

    def slot(self, design):
        return self.saves / f'Captain-{design:02}.json'

    def disk(self, design):
        return json.loads(self.slot(design).read_text(encoding='utf-8-sig'))

    @contextmanager
    def host(self):
        # Never connect to a preexisting service, even if it happens to speak Flight.
        with socket.socket() as probe:
            if hasattr(socket, 'SO_EXCLUSIVEADDRUSE'):
                probe.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
            probe.bind(('127.0.0.1', PORT))
        self.boot += 1
        args = [str(EXE), '--site', str(SITE), '--no-browser', '--port', str(PORT), '--saves', str(self.saves)]
        ready = Event()
        log = self.folder / f'host-{self.boot}.log'
        proc = subprocess.Popen(args, cwd=self.folder, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                stdin=subprocess.DEVNULL, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))

        def output():
            with log.open('wb') as stream:
                for line in proc.stdout:
                    stream.write(line)
                    stream.flush()
                    if line.strip().endswith(ORIGIN.encode()) and b'SOLAR CUTTHROATS' in line:
                        ready.set()

        reader = Thread(target=output, daemon=True)
        reader.start()
        try:
            check(ready.wait(12) and proc.poll() is None, f'No owned host ready; see {log}')
            http = HTTPConnection('127.0.0.1', PORT, timeout=5)
            try:
                for resource in ('index.html', 'flight.js'):
                    http.request('GET', '/' + resource)
                    resp = http.getresponse()
                    check(resp.status == 200 and resp.read() == (SITE/resource).read_bytes(), resource)
            finally:
                http.close()
            check(proc.poll() is None, 'Owned host exited')
            self.record('host', pid=proc.pid, args=args, site_verified=True)
            with connect(f'ws://127.0.0.1:{PORT}/flight', origin=ORIGIN, proxy=None,
                         open_timeout=5, close_timeout=3) as ws:
                yield Deck(self, ws)
        finally:
            if proc.poll() is None:
                proc.terminate()
            proc.wait(timeout=8)
            reader.join(timeout=2)
            proc.stdout.close()
            self.record('host closed', pid=proc.pid)


class Deck:
    def __init__(self, run, ws):
        self.run, self.ws = run, ws
        self.f = self.last_press = -10
        self.live = False

    def send(self, op, **params):
        check(op in ('start', 'stop', 'move', 'press'), op)
        packet = dict(op=op, **params)
        self.run.record('input', frame=self.f if self.live else None, packet=packet)
        self.ws.send(json.dumps(packet))

    def receive(self):
        msg = json.loads(self.ws.recv(timeout=5))
        check(not msg['status'] and not msg['online'], (msg['status'], msg['online']))
        self.live = bool(msg['ui'])
        if not self.live:
            return
        self.w, self.u = msg['world'], msg['ui']
        self.f = self.w['frame']
        self.h = next(p for p in self.w['people'] if p['id'] == msg['id'])
        self.s = next(s for s in self.w['ships'] if s['id'] == self.h['ship'])
        self.rows = {r['key']: r for r in self.u['items'] if r['key']}
        self.notice = msg['notice']
        check(self.u['rank'] == 2 and not self.h['bot'] and self.s['id'] == self.u['ship'], 'Not the human captain')

    def until(self, test, limit=5):
        end = monotonic()+limit
        while monotonic() < end:
            self.receive()
            if self.live and test():
                return
        raise AssertionError(self.mark('timeout'))

    def start(self, design, raid=False):
        self.last_press = -10
        self.send('start', name='Cove', design=design, crew=4, mode='solo', raid=raid)
        self.until(lambda: self.s['design'] == design and self.u['room'] == 1)
        check(sum(not p['bot'] for p in self.w['people']) == 1, 'Not solo')
        check(len(self.w['ships']) == (4 if raid else 1), 'Wrong encounter')
        self.mark('launch', raid=raid)

    def leave(self):
        self.mark('leave')
        self.send('stop')
        end = monotonic()+5
        while self.live and monotonic() < end:
            self.receive()
        check(not self.live, 'No leave acknowledgement')

    def press(self, key, test, limit=5):
        # Keyboard shortcuts or a genuine enabled row/context action. No raw orders.
        if self.f < self.last_press + 6:
            self.until(lambda: self.f >= self.last_press+6)
        if key not in ('dock', 'market', 'tab:1', 'tab:3', 'tab:6', 'home', 'course', 'mine', 'board', 'primary'):
            check(key in self.rows or key == self.u['secondaryKey'], ('HUD action unavailable', key, self.u['items']))
        self.last_press = self.f
        self.send('press', key=key, x=0, y=0)
        self.until(test, limit)

    def walk(self, vendor):
        check(self.u['room'] == 5 and self.u['tab'] == 6, 'Market required')
        x = {'Shipwright': -7, 'Armourer': 0, 'Factor': 7}[vendor]
        end, renew = monotonic()+7, 0
        while self.u['useLabel'] != vendor:
            if monotonic() >= end:
                raise AssertionError(('Could not reach', vendor, self.mark('walk failed')))
            if monotonic() >= renew:
                dx = x - self.h['x']
                self.send('move', x=0 if abs(dx)<1 else (1 if dx>0 else -1), y=0, z=int(self.h['z'] < 3))
                renew = monotonic()+.08
            self.receive()
        self.send('move', x=0, y=0, z=0)
        stop = self.f
        self.until(lambda: self.f >= stop+3 and self.u['useLabel'] == vendor)
        self.mark('stall', vendor=vendor)

    @property
    def hold(self):
        return self.s['cargo']+self.s['gold']

    def ledger(self):
        return {**{k: self.h[k] for k in ('credits', 'kit', 'blade', 'gun', 'contract')},
                **{k: self.s[k] for k in ('design', 'crawl', 'plates', 'rig', 'level')}}

    def bank(self):
        actual = self.run.disk(self.s['design'])
        check(actual == self.ledger(), ('Port save mismatch', self.ledger(), actual))
        return actual

    def mark(self, mark, **data):
        ui = {k: self.u[k] for k in ('heading', 'items', 'useLabel', 'primary', 'secondary', 'target', 'details',
                                      'distance', 'speed', 'advice', 'activity', 'fraction', 'roomName', 'tankMax', 'duel')}
        return self.run.record(mark, frame=self.f, ledger=self.ledger(), hold=self.hold, progress=self.h['progress'],
                               docked=self.s['docked'], x=self.h['x'], z=self.h['z'], ui=ui, notice=self.notice,
                               log=[e['text'] for e in self.w['events'] if e['ship']==self.s['id']][-4:], **data)
