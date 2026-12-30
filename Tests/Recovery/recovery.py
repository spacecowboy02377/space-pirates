"""Run on Windows with `python -B Tests/Recovery/recovery.py` (Python 3.11+, websockets 15+).

Actual Check-D player. No browser, other listener, app instance or input save.
The exclusive empty Saves directory is archived with the trace on exit. Exit 1
means at least one check failed; confirm completed=true before interpreting.
"""
import asyncio
from datetime import datetime, timezone
import hashlib
from http.client import HTTPConnection
import json
from pathlib import Path
import re
import socket
import struct
import subprocess
import time
import traceback

from websockets.asyncio.client import connect
from websockets.exceptions import InvalidStatus

ROOT = Path('D:/space pirates')
EXE = ROOT / 'Evidence/Builds/Check-D/Builds/Playtest/SolarCutthroats.exe'
OUT = ROOT / 'Evidence/Recovery'
SAVES = OUT / 'Saves'
PORT = 39189


def require(ok, message):
    if not ok:
        raise AssertionError(message)


def hand(data):
    return next(h for h in data['world']['people'] if h['id'] == data['id'])


def ship(data):
    return next(s for s in data['world']['ships'] if s['id'] == hand(data)['ship'])


def outfit(data):
    return {**{k: hand(data)[k] for k in ('credits', 'kit', 'blade', 'gun', 'contract')},
            **{k: ship(data)[k] for k in ('design', 'plates', 'rig', 'level', 'crawl')}}


def brief(data):
    if not data.get('world'):
        return data
    h, s = hand(data), ship(data)
    return dict(frame=data['world']['frame'], paused=data['paused'], status=data['status'],
                notice=data['notice'], room=data['ui']['room'], tab=data['ui']['tab'],
                hand={k: h[k] for k in ('name', 'credits', 'kit', 'blade', 'contract', 'progress', 'tank', 'x', 'z')},
                ship={k: s[k] for k in ('design', 'p', 'f', 'pitch', 'yaw', 'throttle', 'nav', 'cargo', 'gold', 'docked', 'crawl', 'flares')})


class Tab:
    def __init__(self, ws):
        self.ws = ws
        self.last = {}

    async def send(self, op, **values):
        await self.ws.send(json.dumps(dict(op=op, **values)))

    async def press(self, key):
        await self.send('press', key=key, x=0, y=0)

    async def until(self, condition, timeout=5):
        try:
            async with asyncio.timeout(timeout):
                while True:
                    self.last = json.loads(await self.ws.recv())
                    if condition(self.last):
                        return self.last
        except TimeoutError as e:
            raise AssertionError(f'No matching frame: {brief(self.last)}') from e

    async def start(self, design, name, allow_busy=False):
        await self.send('start', mode='solo', crew=4, raid=False, design=design, name=name)
        data = await self.until(lambda d: (d['ui'] and d['world'] and hand(d)['name'] == name)
                                or (allow_busy and not d['world'] and d['status']))
        if not data['world']:
            return data
        require(ship(data)['design'] == design and not data['online'], brief(data))
        return data

    async def market(self):
        await self.press('dock')
        await self.until(lambda d: ship(d)['docked'])
        await self.press('market')
        await self.until(lambda d: d['ui']['room'] == 5)
        await self.walk(0, 1, lambda d: hand(d)['z'] >= 2.5)

    async def sail(self):
        await self.send('move', x=1, y=1, z=1)
        return await self.until(lambda d: ship(d)['throttle'] > .08 and ship(d)['p']['x'] > 0)

    async def stop(self):
        await self.send('stop')
        return await self.until(lambda d: d['world'] is None and d['ui'] is None and not d['paused'] and not d['id'])

    async def walk(self, x, z, reached):
        # Like Flight's held keys, refresh input during long walks, then release.
        async with asyncio.timeout(5):
            while True:
                await self.send('move', x=x, y=0, z=z)
                d = await self.until(lambda _: True)
                if reached(d):
                    await self.send('move', x=0, y=0, z=0)
                    return await self.until(lambda n: n['world']['frame'] >= d['world']['frame'] + 3)

    def reset_tcp(self):
        # Winsock linger {on,0}: abort the transport without stop, key-up or WS close.
        sock = self.ws.transport.get_extra_info('socket')
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack('HH', 1, 0))
        self.ws.transport.abort()


class Run:
    def __init__(self, folder, *, exe=EXE, saves=SAVES, port=PORT, site=None):
        self.folder = folder
        self.exe, self.saves, self.requested_port, self.site = exe, saves, port, site
        self.trace = []
        self.failures = []
        self.proc = None
        self.tabs = []

    def ledger(self, design):
        path = self.saves / f'Captain-{design:02}.json'
        return json.loads(path.read_text(encoding='utf-8-sig'))

    def log(self, event, **values):
        row = dict(event=event, **values)
        self.trace.append(row)
        print(event, json.dumps(values, ensure_ascii=True) if not event.startswith('PASS ') else '', flush=True)

    def check(self, condition, test, **evidence):
        self.log(('PASS ' if condition else 'FAIL ') + test, **evidence)
        if not condition:
            self.failures.append(test)

    async def boot(self):
        require(self.proc is None, 'player already running')
        self.proc = await asyncio.create_subprocess_exec(
            str(self.exe), '--no-browser', '--port', str(self.requested_port), '--saves', self.saves.as_posix(),
            *(['--site', self.site.as_posix()] if self.site else []),
            cwd=self.folder, stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.STDOUT,
            creationflags=subprocess.CREATE_NO_WINDOW)
        # Never probe an existing instance. Only a successful bind prints this exact banner.
        banner = (await asyncio.wait_for(self.proc.stdout.readline(), 15)).decode(errors='replace').strip()
        self.log('boot', pid=self.proc.pid, banner=banner)
        match = re.fullmatch(r'SOLAR CUTTHROATS   /   http://127\.0\.0\.1:([1-9][0-9]{0,4})', banner)
        require(match and int(match[1]) <= 65535 and self.requested_port in (0, int(match[1])),
                'Player did not acquire its own loopback port')
        self.port = int(match[1])
        self.origin = f'http://127.0.0.1:{self.port}'

    async def kill(self):
        if self.proc is not None:
            p = self.proc
            if p.returncode is None:
                p.kill()  # TerminateProcess on our own child handle only.
            output, _ = await asyncio.wait_for(p.communicate(), 8)
            self.log('child exited', pid=p.pid, code=p.returncode, output=output.decode(errors='replace')[:1000])
            self.proc = None

    def reload(self):
        http = HTTPConnection('127.0.0.1', self.port, timeout=4)
        try:
            for path, marker in [('/', b'id="launch"'), ('/flight.js', b'/flight')]:
                http.request('GET', path)
                response = http.getresponse()
                body = response.read()
                require(response.status == 200 and marker in body, f'Failed reload: {path}')
                self.log('reload', path=path, status=response.status, sha256=hashlib.sha256(body).hexdigest())
        finally:
            http.close()

    async def tab(self):
        require(self.proc is not None and self.proc.returncode is None, 'player exited')
        ws = await connect(f'ws://127.0.0.1:{self.port}/flight', origin=self.origin, proxy=None,
                           compression=None, open_timeout=4, close_timeout=1)
        tab = Tab(ws)
        self.tabs.append(tab)
        idle = await tab.until(lambda _: True)
        require(idle['world'] is None and idle['ui'] is None and idle['id'] == 0 and not idle['paused'], idle)
        return tab


async def neutral(run, tab, expected, label):
    # No zero input is sent on the new session. Stale steering would be visible here.
    first = tab.last
    data = await tab.until(lambda d: d['world']['frame'] >= first['world']['frame'] + 24)
    s = ship(data)
    ok = (outfit(data) == expected and not data['paused'] and data['ui']['room'] == 1
          and data['ui']['tab'] == 0 and not s['docked'] and hand(data)['progress'] == 0
          and s['p'] == {'x': 0, 'y': 1250, 'z': 0} and s['f'] == {'x': 0, 'y': 0, 'z': 1}
          and not any(s[k] for k in ('throttle', 'nav', 'cargo', 'gold', 'pitch', 'yaw')))
    run.check(ok, label, first_frame=first['world']['frame'], observed=brief(data), expected=expected)


async def reconnects(run):
    tab = await run.tab()
    first = await tab.start(2, 'Kit')
    # Real solo frame for the optional, graphics-free flight.js keyboard replay.
    (run.folder / 'input-frame.json').write_text(json.dumps(first), encoding='utf-8')
    await tab.market()
    await tab.press('buy:4')
    await tab.until(lambda d: hand(d)['kit'] == 1)
    await tab.walk(1, 0, lambda d: hand(d)['x'] >= 6.5)
    await tab.press('quest:1')
    d = await tab.until(lambda d: hand(d)['contract'] == 1)
    bank = outfit(d)
    require(bank['credits'] == 165 and bank['kit'] == 1 and run.ledger(2) == bank, bank)
    run.log('suit and Iron run banked at port', saved=bank)
    await tab.press('dock')
    await tab.until(lambda d: not ship(d)['docked'] and d['ui']['room'] == 1)
    await tab.press('tab:3')
    run.log('RST during held D+E+W', state=brief(await tab.sail()))
    start = time.monotonic()
    tab.reset_tcp()
    resumed = await run.tab()
    await resumed.start(2, 'Back')
    run.log('immediate reconnect to first playable frame', ms=round((time.monotonic()-start)*1000, 1))
    await neutral(run, resumed, bank, 'transport reset clears movement and tab, retains bank')
    await resumed.sail()
    await resumed.send('pause')
    await resumed.until(lambda d: d['paused'])
    await resumed.stop()
    await resumed.start(2, 'New')
    await neutral(run, resumed, bank, 'stop while paused resets keys and pause on same socket')
    await resumed.ws.close(code=1000)
    run.check(resumed.ws.close_code == 1000, 'normal WebSocket close acknowledged',
              sent=1000, observed=resumed.ws.close_code, reason=resumed.ws.close_reason,
              close_frame_received=resumed.ws.protocol.close_rcvd is not None)
    run.reload()
    fresh = await run.tab()
    await fresh.start(2, 'Reload')
    await neutral(run, fresh, bank, 'normal HTTP and socket reload allows fresh flight')
    await fresh.ws.close()
    return bank


async def slots(run):
    # Seven anchors force each new attempt to reuse the slot just vacated.
    anchors = [await run.tab() for _ in range(7)]
    live = await run.tab()
    try:
        extra = await run.tab()
    except InvalidStatus as err:
        require(err.response.status_code == 403, str(err))
        run.log('eight tabs admitted; ninth refused', status=err.response.status_code)
    else:
        await extra.ws.close()
        run.check(False, 'eight-tab limit')
    timings = []
    for i in range(12):
        await live.start(10, f'Burst{i}')
        await live.send('move', x=1, y=0, z=1)
        await live.until(lambda d: ship(d)['throttle'] > 0)
        t = time.monotonic()
        if i % 2:
            await live.ws.close(code=1000)
        else:
            live.reset_tcp()
        refused = 0
        while True:
            try:
                live = await run.tab()
                break
            except InvalidStatus as err:
                require(err.response.status_code == 403 and refused < 8, f'Slot unavailable: {err}')
                refused += 1
                await asyncio.sleep(.02)  # bounded retry following a real 403, never hide the first attempt
        timings.append(dict(drop='close' if i % 2 else 'RST', refused=refused, ms=round((time.monotonic()-t)*1000, 1)))
    run.check(not any(x['refused'] for x in timings), 'immediate eighth-slot reuse without retry', attempts=timings)
    await asyncio.gather(*(t.ws.close() for t in [*anchors, live]))
    refill = [await run.tab() for _ in range(8)]
    run.check(len(refill) == 8, 'all eight slots reusable after churn')
    await asyncio.gather(*(t.ws.close() for t in refill))


async def stale_writer(run, design, existing=False):
    # New ledgers and cached (already saved) ledgers take different Bridge.Save paths.
    a, b = await run.tab(), await run.tab()
    if existing:
        await a.start(design, 'Seed')
        await a.press('dock')
        await a.until(lambda d: ship(d)['docked'])
        await a.stop()
        require(run.ledger(design)['kit'] == 0, 'baseline save missing')
    await a.start(design, 'First')
    second = await b.start(design, 'Second', allow_busy=True)
    await a.market()
    await a.press('buy:4')
    d = await a.until(lambda d: hand(d)['kit'] == 1)
    previous = run.ledger(design)
    require(hand(d)['credits'] == 165 and previous == outfit(d), previous)
    state = {'before': previous, 'design': design, 'second_status': second['status']}
    if second['world']:
        if existing:
            await b.market()
            state['after_dock'] = run.ledger(design)
            await b.press('buy:5')
            d = await b.until(lambda d: hand(d)['blade'] == 1 or d['status'] or d['notice'])
        else:
            await b.press('dock')
            d = await b.until(lambda d: ship(d)['docked'] or d['status'] or d['notice'])
        state.update(after=run.ledger(design), status=d['status'], notice=d['notice'])
        await b.stop()
    await a.stop()
    await asyncio.gather(a.ws.close(), b.ws.close())
    run.log('A buys suit; B '+('buys cutlass from existing save' if existing else 'only docks before first reload'),
            **state, after_stop=run.ledger(design))
    return previous


async def extract(tab):
    await tab.press('ore')
    await tab.press('course')
    await tab.until(lambda d: ship(d)['nav'] != 0)
    await tab.until(lambda d: not ship(d)['nav'] and d['ui']['distance'] <= 54 and d['ui']['speed'] < 8, 25)
    await tab.press('mine')
    await tab.until(lambda d: hand(d)['mine'] != 0)
    return await tab.until(lambda d: ship(d)['cargo'] > 0 and not hand(d)['mine'], 20)


async def crash(run, *active):
    require(run.proc.returncode is None and all(t.ws.close_code is None for t in active), 'not a live crash')
    await run.kill()
    await asyncio.wait_for(asyncio.gather(*(t.ws.wait_closed() for t in active)), 5)
    codes = [t.ws.close_code for t in active]
    run.check(all(c == 1006 for c in codes), 'forced player exit drops live sockets', codes=codes)
    require(not list(run.saves.glob('*.tmp')), 'orphan temporary ledger')
    await run.boot()
    run.reload()


async def checks(run):
    await run.boot()
    run.reload()
    bank = await reconnects(run)
    await slots(run)
    expected5 = await stale_writer(run, 5)
    expected10 = await stale_writer(run, 10, existing=True)
    other = await run.tab()
    await other.start(24, 'Ghost')
    await other.market()
    await other.walk(-1, 0, lambda d: hand(d)['x'] <= -6.5)
    await other.press('buy:0')
    entry = await other.until(lambda d: ship(d)['crawl'])
    ghost = outfit(entry)
    require(ghost == run.ledger(24) and ghost['credits'] < 250 and run.ledger(2) == bank, ghost)
    await other.send('pause')
    await other.until(lambda d: d['paused'])
    main = await run.tab()
    await main.start(2, 'Miner')
    ore = await extract(main)
    require(hand(ore)['progress'] == 1 and run.ledger(2) == bank, brief(ore))
    await main.press('look')
    await main.press('flare')
    await main.until(lambda d: ship(d)['flares'] == 5)
    await main.press('helm')
    await main.until(lambda d: d['ui']['room'] == 1)
    run.log('kill in space: nonempty hold and unbanked Iron run; 24 paused at shipwright',
            live=brief(await main.sail()), docked=brief(other.last), bank=run.ledger(2))
    await crash(run, main, other)
    restored = await run.tab()
    restored5 = await restored.start(5, 'Check')
    run.check(outfit(restored5) == expected5, 'stale same-design dock cannot erase a committed suit',
              expected=expected5, loaded=outfit(restored5))
    await restored.stop()
    restored10 = await restored.start(10, 'CheckExisting')
    merged = dict(expected10, credits=expected10['credits']-100, blade=1)
    run.check(outfit(restored10) in (expected10, merged), 'second purchase cannot undo a suit on an existing save',
              accepted=[expected10, merged], loaded=outfit(restored10))
    await restored.stop()
    await restored.start(24, 'CheckGhost')
    await neutral(run, restored, ghost, 'shipwright upgrade survives crash and does not cross designs')
    await restored.stop()
    restored2 = await restored.start(2, 'Return')
    await neutral(run, restored, bank, 'crash reload retains suit and contract but resets hold, progress, pose and keys')
    run.check(ship(restored2)['flares'] == 6 and restored2['ui']['tankMax'] == 35,
              'consumable reset; pressure suit remains functional', flares=ship(restored2)['flares'], tank=restored2['ui']['tankMax'])
    # Positive control: repeat the same extraction, but this time actually bank it before the crash.
    earned = await extract(restored)
    await restored.press('home')
    await restored.until(lambda d: ship(d)['nav'] == -1)
    await restored.until(lambda d: not ship(d)['nav'] and d['ui']['distance'] < 99, 30)
    await restored.press('dock')
    sold = await restored.until(lambda d: ship(d)['docked'])
    paid = dict(bank, credits=bank['credits']+ship(earned)['cargo']+175, contract=0)
    run.log('kill after docking acknowledgement', state=brief(sold), saved=run.ledger(2))
    await crash(run, restored)
    final = await run.tab()
    loaded = await final.start(2, 'Paid')
    run.check(outfit(sold) == paid == run.ledger(2) == outfit(loaded) and not ship(loaded)['cargo'],
              'docked sale and contract payout persist exactly once', expected=paid, loaded=outfit(loaded))
    await final.stop()
    await final.ws.close()


async def main():
    require(EXE.is_file() and OUT.resolve() == OUT, 'missing Check-D player or redirected evidence path')
    OUT.mkdir(exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%S.%fZ')
    folder = OUT / stamp
    folder.mkdir()
    SAVES.mkdir()  # Refuse any previous or concurrent save directory, even if empty.
    run = Run(folder)
    completed = False
    try:
        with EXE.open('rb') as stream:
            run.log('player', path=EXE.as_posix(), sha256=hashlib.file_digest(stream, 'sha256').hexdigest(),
                    saves=SAVES.as_posix(), port=PORT)
        await checks(run)
        completed = True
    except Exception:
        run.log('ERROR', detail=traceback.format_exc())
        raise
    finally:
        await run.kill()
        await asyncio.gather(*(t.ws.close() for t in run.tabs), return_exceptions=True)
        SAVES.rename(folder / 'Saves')
        report = dict(run=stamp, completed=completed, failures=run.failures, events=run.trace)
        text = json.dumps(report, indent=2, ensure_ascii=False) + '\n'
        (folder / 'report.json').write_text(text, encoding='utf-8')
        (OUT / 'latest.json').write_text(text, encoding='utf-8')
        print('Evidence:', folder, 'completed:', completed, 'failures:', len(run.failures))
    return int(bool(run.failures))


if __name__ == '__main__':
    raise SystemExit(asyncio.run(main()))
