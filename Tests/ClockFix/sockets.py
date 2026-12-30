"""Real Kestrel, real WebSockets and TCP. Only generated constant PCM, never a capture device."""
import asyncio
from contextlib import asynccontextmanager
import hashlib
import json
import re
import secrets
import socket
import struct
import time
import traceback

import recovery as r
from websockets.exceptions import ConnectionClosedError


async def limited_tab(run):
    # Limit the TCP receive window *before* connecting. Stop consuming once the peer is online.
    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.setsockopt(socket.SOL_SOCKET, socket.SO_RCVBUF, 16384)
    sock.setblocking(False)
    await asyncio.get_running_loop().sock_connect(sock, ('127.0.0.1', run.port))
    ws = await r.connect(f'ws://127.0.0.1:{run.port}/flight', sock=sock, origin=run.origin, proxy=None,
                         compression=None, max_queue=1, ping_interval=None, close_timeout=2)
    tab = r.Tab(ws)
    run.tabs.append(tab)
    await tab.until(lambda d: d['world'] is None)
    return tab


async def finish(tab, reason, delay=0):
    # The single-message client queue can otherwise pause TCP before the close reply.
    closing = asyncio.create_task(tab.ws.close(1001, reason))
    try:
        if delay:
            await asyncio.sleep(delay)
        async with asyncio.timeout(4):
            async for _ in tab.ws:
                pass
    except ConnectionClosedError as exc:
        return tab.ws.close_code, str(exc)
    finally:
        await closing
    return tab.ws.close_code, tab.ws.close_reason


@asynccontextmanager
async def silent_after_join(port):
    # Keep draining TCP snapshots. Drop this one client's *return* traffic after admission,
    # so the host must service its idle timer rather than hitting the send queue limit.
    muted = asyncio.Event()
    tasks = set()

    async def relay(reader, writer, uplink=False):
        try:
            while data := await reader.read(65536):
                if not uplink or not muted.is_set():
                    writer.write(data)
                    await writer.drain()
        except ConnectionError:
            return
        finally:
            writer.close()

    async def forward(reader, writer):
        tasks.add(asyncio.current_task())
        remote, out = await asyncio.open_connection('127.0.0.1', port)
        await asyncio.gather(relay(reader, out, True), relay(remote, writer))

    async with await asyncio.start_server(forward, '127.0.0.1', 0) as proxy:
        try:
            yield proxy.sockets[0].getsockname()[1], muted
        finally:
            for task in tasks:
                if not task.done():
                    task.cancel()
            await asyncio.gather(*tasks, return_exceptions=True)


def pulse(value):
    return b'\xfa' + struct.pack('<h', value) * 320


def audio(data):
    r.require(len(data) == 652, f'Unexpected PCM length: {len(data)}')
    sender, gain, pan, first = struct.unpack_from('<iffh', data)
    r.require(0 < gain <= 1 and -1 <= pan <= 1, 'invalid gain/pan')
    return sender, first


async def join(run, port, code, name):
    tab = await run.tab()
    await tab.send('start', mode='join', address='127.0.0.1', port=port, code=code, join=-1, crew=4, design=2, name=name)
    await tab.until(lambda d: d['world'] and d['online'] and not d['host'] and d['id'] > 1)
    return tab


async def slow(run):
    host = await limited_tab(run)
    code = secrets.token_hex(16)
    await host.send('start', mode='host', name='Captain', crew=5, design=2, code=code)
    banner = (await asyncio.wait_for(run.proc.stdout.readline(), 5)).decode().strip()
    endpoint = re.fullmatch(r'TEST 127\.0\.0\.1:([1-9][0-9]{3,4})', banner)
    r.require(endpoint, 'not a private listener: ' + banner)
    port = int(endpoint[1])
    observer = await join(run, port, code, 'Observer')
    async with silent_after_join(port) as (proxy, mute):
        idle = await join(run, proxy, code, 'Silent')
        first = await host.until(lambda d: d['channels'] == 2)
        start = time.monotonic()
        mute.set()
        calls = 457
        frames = []
        heard = []
        latency = None

        async def watch():
            nonlocal latency
            async with asyncio.timeout(17):
                while True:
                    raw = await observer.ws.recv()
                    now = time.monotonic() - start
                    if isinstance(raw, bytes):
                        heard.append(audio(raw))
                        continue
                    data = json.loads(raw)
                    if not data['world']:
                        break
                    world = data['world']
                    captain = next(h for h in world['people'] if h['id'] == 1)
                    if not frames or frames[-1][1] != world['frame']:
                        frames.append((round(now, 4), world['frame']))
                    if captain['room'] == 2 and latency is None:
                        latency = now - burst_at
                    if now >= 16:
                        break

        async def burst():
            nonlocal burst_at
            await asyncio.sleep(3)
            burst_at = time.monotonic() - start
            await host.send('pause')  # Must be ignored while hosting.
            for _ in range(calls):
                await host.send('room', n=99)  # Each denial increments the local notice sequence exactly once.
            await host.send('room', n=2)
            await host.ws.send(pulse(8192)[:-2])
            valid = pulse(8192)
            await host.ws.send([valid[:1], valid[1:]])
            await observer.ws.send(pulse(6144))  # Obsolete before the UI becomes writable again.

        async def expire():
            async with asyncio.timeout(15):
                while True:
                    raw = await idle.ws.recv()
                    if isinstance(raw, bytes):
                        audio(raw)  # This peer can still hear both active speakers until eviction.
                        continue
                    idle.last = json.loads(raw)
                    if not idle.last['world'] and 'Disconnected' in idle.last['notice']:
                        return time.monotonic() - start

        burst_at = None
        _, _, expired = await asyncio.gather(watch(), burst(), expire())
        elapsed = time.monotonic() - start
        gaps = [b[0]-a[0] for a, b in zip(frames, frames[1:])]
        run.check(len(frames) >= 145 and frames[-1][1]-frames[0][1] >= 465 and max(gaps) < .8,
                  'healthy peer keeps receiving snapshots past the idle timeout', seconds=elapsed,
                  count=len(frames), first=frames[0], last=frames[-1], max_gap=max(gaps, default=None))
        run.check(11 < expired < 13.5 and idle.last['status'] == 'Connection closed.',
                  'host evicts the silent peer before its own timeout', seconds=expired, status=idle.last['status'])
        run.check(latency is not None and 0 <= latency < 1 and heard == [(1, 8192)],
                  'tail command and only valid PCM arrive during host UI stall', latency=latency, heard=heard)
        if elapsed < 15:
            run.log('observer disconnected; no surviving peer for the recovery checks')
            host.reset_tcp()
            return
        ticks = [first['world']['frame']]
        stale = []
        # Reopen the deliberately constrained TCP window. A fresh uplink advertises it even
        # on Windows when the sender's zero-window probe timer has backed off for seconds.
        sock = host.ws.transport.get_extra_info('socket')
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_RCVBUF, 1024 * 1024)
        thaw = time.monotonic()
        await host.send('ping')
        latest = first
        try:
            async with asyncio.timeout(6):
                while True:
                    raw = await host.ws.recv()
                    if isinstance(raw, bytes):
                        stale.append(audio(raw))
                        continue
                    latest = json.loads(raw)
                    ticks.append(latest['world']['frame'])
                    if ticks[-1] >= frames[-1][1] and latest['channels'] == 1:
                        break
        finally:
            run.log('host UI drain', seconds=time.monotonic()-thaw, count=len(ticks), last=ticks[-1],
                    channels=latest['channels'], denials=latest['signal']-first['signal'])
        skip = max(b - a for a, b in zip(ticks, ticks[1:]))
        run.check(skip > 360 and not latest['paused'] and latest['signal']-first['signal'] == calls
                  and latest['ui']['room'] == 2 and latest['channels'] == 1,
                  'host coalesces obsolete views, not commands', frames=ticks, skip=skip,
                  denials=latest['signal']-first['signal'], channels=latest['channels'])
        await observer.ws.send(pulse(4096))
        async with asyncio.timeout(2):
            while True:
                raw = await host.ws.recv()
                if isinstance(raw, bytes):
                    block = audio(raw)
                    if block == (observer.last['id'], 4096):
                        break
                    stale.append(block)
        run.check(not stale, 'fresh voice resumes without replaying stalled speech', stale=stale)
        replies = await asyncio.gather(*(finish(t, 'done') for t in [host, idle, observer]))
        files = [p.name for p in run.saves.iterdir()]
        run.check(all(reply == (1001, 'done') for reply in replies) and not files,
                  'online closes acknowledged with no solo writes', replies=replies, files=files)


async def solo(run):
    tab = await limited_tab(run)
    await tab.start(2, 'Solo')
    await tab.ws.send(pulse(4096))
    await tab.ws.send(b'{"op":"dock"}')  # A binary packet isn't a control command.
    frame = await tab.until(lambda d: d['world']['frame'] >= 6)
    run.check(not r.ship(frame)['docked'] and not list(run.saves.glob('*.json')),
              'no commands or saves from binary data in solo', docked=r.ship(frame)['docked'])
    if r.ship(frame)['docked']:
        await tab.send('dock')
        await tab.until(lambda d: not r.ship(d)['docked'])
    command = '{"op":"pause"}'.ljust(4096)  # At the byte limit, followed by an empty final fragment.
    await tab.ws.send([command[:8], command[8:]])
    frozen = await tab.until(lambda d: d['paused'])
    await asyncio.sleep(1.25)
    await tab.send('move', z=1)
    await tab.send('ping')
    again = await tab.until(lambda d: d['paused'])
    await tab.send('pause')
    start = time.monotonic()
    active = await tab.until(lambda d: not d['paused'] and d['world']['frame'] >= frozen['world']['frame'] + 12)
    delta = time.monotonic() - start
    run.check(frozen['world']['frame'] == again['world']['frame'] and .28 < delta < .7 and not r.ship(active)['throttle'],
              'pause freezes clock and controls without resume debt', tick=again['world']['frame'], resume_seconds=delta)
    await tab.market()
    await asyncio.sleep(3)  # Stop consuming. The WebSocket writer backs up, not the reader.
    for _ in range(365):
        await tab.send('ping')
    await tab.press('buy:4')
    await asyncio.sleep(.55)
    before = run.ledger(2)
    run.check(before['kit'] == 1 and before['credits'] == 165,
              'purchase committed before reading UI or closing', ledger=before)
    await tab.press('buy:5')
    reply = await finish(tab, 'slow tab', .1)  # Keep the write pending briefly into the handshake.
    final = run.ledger(2)
    run.check(reply == (1001, 'slow tab') and final['kit'] == final['blade'] == 1
              and final['credits'] == 65 and not list(run.saves.glob('*.lock')),
              'orderly close drains purchase and releases lease before ACK', code=tab.ws.close_code, ledger=final)
    reset = await limited_tab(run)
    loaded = await reset.start(2, 'Reset')
    await asyncio.sleep(2)
    reset.reset_tcp()
    await asyncio.wait_for(reset.ws.wait_closed(), 2)
    await asyncio.sleep(.15)
    other = await run.tab()
    handover = await other.start(2, 'Again', allow_busy=True)
    run.check(handover['world'] and r.outfit(handover) == r.outfit(loaded) == final and reset.ws.close_code == 1006,
              'blocked writer survives reset without stranding lease or changing ledger', code=reset.ws.close_code)
    await other.ws.close(1000)
    oversized = await run.tab()
    await oversized.start(5, 'Reject')
    command = '{"op":"dock"}'.ljust(4097)
    await oversized.ws.send([command[:20], command[20:]])
    await asyncio.wait_for(oversized.ws.wait_closed(), 3)
    run.check(not list(run.saves.glob('Captain-05*')), 'oversized fragmented command not executed; lease freed')


async def churn(run):
    # Stress the exact Recovery admission boundary without other process builds in the same suite.
    for _ in range(10):
        await r.slots(run)


async def exercise(tmp, out, exe, suite):
    folder = tmp / 'live'
    saves = folder / 'Saves'
    saves.mkdir(parents=True)
    run = r.Run(folder, exe=exe, saves=saves, site=exe.parent.parent / 'Flight', port=0)
    complete = False
    try:
        await run.boot()
        await {'solo': solo, 'slow': slow, 'churn': churn}[suite](run)
        complete = True
    except Exception:
        run.log('ERROR', detail=traceback.format_exc())
        raise
    finally:
        await run.kill()
        await asyncio.gather(*(t.ws.close() for t in run.tabs), return_exceptions=True)
        trace = dict(completed=complete, failures=run.failures, events=run.trace,
                     dll=hashlib.sha256(exe.with_suffix('.dll').read_bytes()).hexdigest(),
                     bridge=hashlib.sha256((tmp / 'Playtest/Host/Bridge.cs').read_bytes()).hexdigest())
        (out / (suite + '.json')).write_text(json.dumps(trace, indent=2) + '\n', encoding='utf-8')
    r.require(not run.failures, run.failures)
