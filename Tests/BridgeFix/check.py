"""Real Flight bridge, isolated publishes only. See Evidence/BridgeFix/REPORT.md."""
import argparse
import asyncio
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import traceback

ROOT = Path(__file__).resolve().parents[2]
QA = ROOT / 'Evidence/BridgeFix'
sys.path.insert(0, str(ROOT / 'Tests/Recovery'))
import recovery as r


async def repro(run):
    await run.boot()
    run.reload()
    expected = {}
    for design in (5, 10):
        expected[design] = await r.stale_writer(run, design, existing=design == 10)
        run.check(run.ledger(design) == expected[design], f'{design:02}: suit survives second tab',
                  saved=run.ledger(design), expected=expected[design])
    for code in (1000, 1001):
        tab = await run.tab()
        await tab.start(2, 'Goodbye')
        await tab.ws.close(code, 'leaving')
        run.check(tab.ws.close_code == code and tab.ws.protocol.close_rcvd is not None,
                  f'close {code} acknowledged', received=tab.ws.close_code, reason=tab.ws.close_reason)
    live = await run.tab()
    await live.start(24, 'Live')
    await r.crash(run, live)
    tab = await run.tab()
    for design, bank in expected.items():
        loaded = r.outfit(await tab.start(design, 'Restart'))
        run.check(loaded == bank, f'{design:02}: suit survives forced restart', expected=bank, loaded=loaded)
        await tab.stop()
    await tab.ws.close()
    await r.slots(run)


async def launch(tab, design, *, fresh=False):
    version = tab.last['version']
    await tab.send('start', mode='solo', design=design, crew=4, name='Sailor', fresh=fresh)
    return await tab.until(lambda d: d['version'] > version and (d['world'] or d['status']))


def busy(frame, design):
    return (not frame['world'] and not frame['ui'] and not frame['online']
            and not frame['id'] and f'{design:02}' in frame['status']
            and 'in use' in frame['status'].lower())


async def leases(run):
    await run.boot()
    tabs = await asyncio.gather(*(run.tab() for _ in range(8)))
    frames = await asyncio.gather(*(launch(tab, 2, fresh=True) for tab in tabs))
    owners = [t for t, f in zip(tabs, frames) if f['world']]
    run.check(len(owners) == 1 and sum(busy(f, 2) for f in frames) == 7,
              'simultaneous starts: one owner, seven explicit refusals',
              owners=len(owners), messages=[f['status'] for f in frames])
    owner = owners[0]
    others = [t for t in tabs if t is not owner]
    await asyncio.gather(*(t.ws.close() for t in others[2:]))
    other, rival = others[:2]
    await owner.send('pause')
    await owner.until(lambda d: d['paused'])
    rejected = await launch(rival, 2)
    run.check(busy(rejected, 2), 'pause retains lease even against a retry', status=rejected['status'])
    await other.start(5, 'Separate')
    await other.press('dock')
    await other.until(lambda d: r.ship(d)['docked'])
    run.check(run.ledger(5)['design'] == 5 and not (run.saves / 'Captain-02.json').exists(),
              'other hull saves while original remains paused in space')
    peer = r.Run(run.folder, exe=run.exe, saves=run.saves, site=run.site, port=0)
    peer.trace = run.trace
    try:
        await peer.boot()
        cross = await peer.tab()
        denied = await launch(cross, 2, fresh=True)
        run.check(busy(denied, 2), 'independent process cannot bypass lease with fresh', status=denied['status'])
        await owner.stop()
        await cross.start(2, 'Handover')
        await cross.market()
        await cross.press('buy:4')
        committed = r.outfit(await cross.until(lambda d: r.hand(d)['kit'] == 1))
        await peer.kill()
        await asyncio.wait_for(cross.ws.wait_closed(), 5)
        loaded = r.outfit(await rival.start(2, 'Survivor'))
        run.check(loaded == committed == run.ledger(2), 'killed owner releases lease with purchase intact',
                  expected=committed, loaded=loaded)
    finally:
        await peer.kill()
    await other.start(24, 'Switch')
    await owner.start(5, 'Vacated')
    run.check(r.ship(owner.last)['design'] == 5, 'start on another hull releases prior lease')
    await rival.ws.close(code=1000)
    await other.start(2, 'Reuse')
    run.check(r.outfit(other.last) == committed and rival.ws.close_code == 1000,
              'acknowledged close releases design for immediate reuse')
    await asyncio.gather(other.ws.close(), owner.ws.close())


def contents(path):
    return path.read_bytes() if path.is_file() else None


async def storage(run):
    await run.boot()
    primary = run.saves / 'Captain-02.json'
    backup = primary.with_suffix('.json.bak')
    tab = await run.tab()
    await tab.start(2, 'First')
    await tab.market()
    stock = primary.read_bytes()
    run.check(contents(backup) == stock, 'first dock seeds a fallback')
    await tab.press('buy:4')
    suit = r.outfit(await tab.until(lambda d: r.hand(d)['kit'] == 1))
    suit_bytes = primary.read_bytes()
    r.require(suit == run.ledger(2) and suit['credits'] == 165, suit)
    run.check(contents(backup) == stock, 'purchase rotates the prior dock')
    await tab.press('buy:5')
    both = r.outfit(await tab.until(lambda d: r.hand(d)['blade'] == 1))
    r.require(both == run.ledger(2) and both['kit'] == 1, both)
    await tab.press('tab:3')
    await tab.until(lambda d: d['ui']['tab'] == 3)
    await run.kill()
    await asyncio.wait_for(tab.ws.wait_closed(), 5)
    run.check(tab.ws.close_code == 1006 and contents(backup) == suit_bytes,
              'forced exit keeps last distinct purchase in backup', current=both, previous=suit)

    # Damage only our private copies. Exercise a real restart, not just rereading in the same process.
    primary.write_bytes(b'{"design":2,"credits":')
    if not backup.exists():  # Baseline player did not create a backup; still test its reader independently.
        backup.write_bytes(suit_bytes)
    await run.boot()
    tab = await run.tab()
    frame = await launch(tab, 2)
    run.check(frame['world'] and r.outfit(frame) == suit and contents(primary) == contents(backup) == suit_bytes
              and 'backup' in frame['notice'].lower() and frame['signal'] > 0,
              'restart recovers and repairs truncated ledger; first HUD paint reports backup',
              loaded=r.outfit(frame) if frame['world'] else None, status=frame['status'], notice=frame['notice'])
    await tab.stop()

    legacy = json.dumps(dict(suit, version=1, extra='Café'), indent=2, ensure_ascii=False).encode('utf-8-sig')
    for label, data in [('missing', None), ('corrupt', b'{')]:
        primary.write_bytes(legacy)
        if data is None:
            backup.unlink(missing_ok=True)
        else:
            backup.write_bytes(data)
        frame = await launch(tab, 2)
        r.require(frame['world'] and r.outfit(frame) == suit and not frame['notice'], r.brief(frame))
        await tab.send('dock')
        await tab.until(lambda d: r.ship(d)['docked'])
        await tab.stop()
        run.check(primary.read_bytes() == legacy and contents(backup) == legacy.decode('utf-8-sig').encode(),
                  f'compatible BOM ledger left byte-for-byte intact; {label} backup seeded')

    for label, damaged in [('missing', None), ('wrong design', json.dumps(dict(suit, design=5)).encode()),
                           ('incomplete', b'{"design":2,"credits":100}'), ('invalid UTF-8', b'\xff'),
                           ('out-of-range', json.dumps(dict(suit, kit=4)).encode()), ('null', b'null')]:
        backup.write_bytes(suit_bytes)
        if damaged is None:
            primary.unlink(missing_ok=True)
        else:
            primary.write_bytes(damaged)
        frame = await launch(tab, 2)
        run.check(frame['world'] and r.outfit(frame) == suit and contents(primary) == contents(backup) == suit_bytes
                  and 'backup' in frame['notice'].lower() and frame['signal'] > 0,
                  f'{label} primary recovers same hull only', notice=frame['notice'], status=frame['status'])
        await tab.stop()

    # Neither a normal start nor a fresh start may overwrite an unrecoverable slot on dock.
    orphan = primary.with_suffix('.json.interrupted.tmp')
    orphan.write_bytes(suit_bytes)
    for bad, fallback in [(b'{', b'torn'), (None, b'bad backup'), (b'{"design":2}', None),
                          (b'null', json.dumps(dict(suit, design=10)).encode())]:
        for path, value in ((primary, bad), (backup, fallback)):
            if value is None:
                path.unlink(missing_ok=True)
            else:
                path.write_bytes(value)
        for fresh in (False, True):
            frame = await launch(tab, 2, fresh=fresh)
            await tab.press('dock')
            await tab.stop()
            run.check(not frame['world'] and not frame['ui'] and 'recover' in frame['status'].lower()
                      and contents(primary) == bad and contents(backup) == fallback and orphan.read_bytes() == suit_bytes,
                      f'no usable copy: refuse without changing files (fresh={fresh})', status=frame['status'],
                      primary=repr(bad), backup=repr(fallback))
    primary.write_bytes(suit_bytes)
    restored = await tab.start(2, 'ManualRepair')
    run.check(r.outfit(restored) == suit and not restored['notice'] and not restored['status'],
              'failed start leaves slot usable after manual repair')
    await tab.ws.close()


async def upgrade(run):
    old = QA / 'red/SolarCutthroats.exe'
    r.require(old.is_file() and old.resolve() == old and old != run.exe, 'need the private pre-fix publish')
    source = r.Run(run.folder, exe=old, saves=run.saves, site=run.site, port=0)
    source.trace = run.trace
    primary = run.saves / 'Captain-05.json'
    backup = primary.with_suffix('.json.bak')
    try:
        run.log('pre-fix player', dll_sha256=hashlib.sha256(old.with_suffix('.dll').read_bytes()).hexdigest())
        await source.boot()
        old_tab = await source.tab()
        await old_tab.start(5, 'Previous')
        await old_tab.market()
        await old_tab.press('buy:4')
        previous = r.outfit(await old_tab.until(lambda d: r.hand(d)['kit'] == 1))
        await source.kill()
        await asyncio.wait_for(old_tab.ws.wait_closed(), 5)
        r.require(old_tab.ws.close_code == 1006 and not backup.exists() and run.ledger(5) == previous,
                  'expected a genuine unwrapped pre-fix save')
        original = primary.read_bytes()
    finally:
        await source.kill()
    await run.boot()
    tab = await run.tab()
    loaded = await tab.start(5, 'After')
    run.check(r.outfit(loaded) == previous and not loaded['notice'] and primary.read_bytes() == original,
              'post-crash upgrade reads unmodified old player ledger', loaded=r.outfit(loaded))
    await tab.market()
    run.check(contents(primary) == contents(backup) == original, 'first unchanged dock seeds legacy fallback')
    await tab.press('buy:5')
    current = r.outfit(await tab.until(lambda d: r.hand(d)['blade'] == 1))
    run.check(run.ledger(5) == current == dict(previous, credits=65, blade=1) and contents(backup) == original,
              'new purchase extends old loadout, keeping original in .bak', prior=previous, current=current)
    await tab.ws.close()


async def io_faults(run):
    await run.boot()
    primary = run.saves / 'Captain-02.json'
    backup = primary.with_suffix('.json.bak')
    tab = await run.tab()
    await tab.start(2, 'Faults')
    await tab.market()
    baseline = primary.read_bytes(), backup.read_bytes()
    # A real Windows reader without FILE_SHARE_DELETE prevents atomic replacement.
    with primary.open('rb'):
        await tab.press('buy:4')
        frame = await tab.until(lambda d: r.hand(d)['kit'] == 1)
        run.check('unable to save' in frame['status'].lower() and not list(run.saves.glob('*.tmp'))
                  and (primary.read_bytes(), backup.read_bytes()) == baseline,
                  'blocked replace reports failure without damaging either copy', status=frame['status'])
    await tab.press('tab:3')
    retried = await tab.until(lambda d: d['ui']['tab'] == 3)
    run.check(run.ledger(2) == r.outfit(retried) and 'unable' not in retried['status'].lower(),
              'failed write does not suppress a retry', status=retried['status'])
    intact = primary.read_bytes(), backup.read_bytes()
    # Damage after loading must not be mistaken for a brand-new slot on the next commit.
    primary.write_bytes(b'torn during run')
    backup.write_bytes(b'torn as well')
    await tab.press('buy:5')
    bought = await tab.until(lambda d: r.hand(d)['blade'] == 1)
    run.check('unable to save' in bought['status'].lower() and primary.read_bytes() == b'torn during run'
              and backup.read_bytes() == b'torn as well', 'unrecoverable mid-run damage is not overwritten',
              status=bought['status'], primary=repr(primary.read_bytes()), backup=repr(backup.read_bytes()))
    replacement = json.dumps(dict(r.outfit(bought), credits=321)).encode()
    primary.write_bytes(replacement)
    backup.write_bytes(intact[1])
    await tab.press('tab:4')
    changed = await tab.until(lambda d: d['ui']['tab'] == 4)
    run.check('unable to save' in changed['status'].lower() and primary.read_bytes() == replacement
              and backup.read_bytes() == intact[1], 'a different externally restored ledger is not clobbered',
              status=changed['status'])
    primary.write_bytes(intact[0])
    await tab.press('tab:2')
    retried = await tab.until(lambda d: d['ui']['tab'] == 2)
    run.check(run.ledger(2) == r.outfit(bought) and backup.read_bytes() == intact[0],
              'restoring the original copies allows retry without duplicate charges', saved=run.ledger(2))
    await tab.ws.close()


async def transport(run):
    await run.boot()
    # No gaps between contenders: the upgrade and the admission must be atomic.
    results = await asyncio.gather(*(run.tab() for _ in range(16)), return_exceptions=True)
    tabs = [t for t in results if isinstance(t, r.Tab)]
    refused = [e.response.status_code for e in results if isinstance(e, r.InvalidStatus)]
    run.check(len(tabs) == 8 and refused == [403] * 8, 'concurrent upgrades respect eight-tab limit',
              admitted=len(tabs), refused=refused)
    await asyncio.gather(*(t.ws.close(1001, 'reload') for t in tabs))
    run.check(all(t.ws.close_code == 1001 and t.ws.close_reason == 'reload' for t in tabs),
              'parallel close echoes code and reason', replies=[t.ws.close_code for t in tabs])
    first = await run.tab()
    await first.start(2, 'Queue')
    await first.market()
    await first.press('buy:4')
    await first.ws.close(1000, 'leaving')  # No wait for a UI frame in between.
    after = run.ledger(2)
    run.check(first.ws.close_code == 1000 and after['kit'] == 1 and after['credits'] == 165,
              'purchase sent immediately before close is banked before acknowledgement', ledger=after)
    # Keep the original HTTP/origin and real gameplay checks on this same private endpoint.
    env = dict(os.environ, NO_PROXY='*', no_proxy='*')
    proc = await asyncio.create_subprocess_exec(sys.executable, '-B', str(ROOT / 'Tests/Flight/loopback.py'), run.origin,
                                                cwd=run.folder, stdout=asyncio.subprocess.PIPE,
                                                stderr=asyncio.subprocess.STDOUT, env=env)
    try:
        output, _ = await asyncio.wait_for(proc.communicate(), 35)
    finally:
        if proc.returncode is None:
            proc.kill()
            await proc.wait()
    run.check(proc.returncode == 0, 'existing Flight loopback contract', output=output.decode(errors='replace'))


def build_peer(run):
    # Direct Roslyn invocation keeps all fixture output here without another project or NuGet restore.
    sdks = subprocess.check_output(['dotnet', '--list-sdks'], text=True).splitlines()
    version, root = next(line.split(' [') for line in reversed(sdks) if line.startswith('8.'))
    sdk = Path(root.rstrip(']'))
    csc = sdk / version / 'Roslyn/bincore/csc.dll'
    refs = next((sdk.parent / 'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'))
    assembly = shutil.copy(run.exe.with_suffix('.dll'), run.folder)
    subprocess.run(['dotnet', str(csc), '-nologo', '-noconfig', '-nostdlib+', '-out:LoopbackPeer.dll',
                    *[f'-r:{p}' for p in refs.glob('*.dll')], f'-r:{assembly}',
                    str(ROOT / 'Tests/BridgeFix/LoopbackPeer.cs')], check=True, cwd=run.folder)


async def multiplayer(run):
    build_peer(run)
    await run.boot()
    proc = await asyncio.create_subprocess_exec('dotnet', 'exec', '--runtimeconfig',
                                                str(run.exe.with_suffix('.runtimeconfig.json')), 'LoopbackPeer.dll',
                                                cwd=run.folder, stdout=asyncio.subprocess.PIPE,
                                                stderr=asyncio.subprocess.STDOUT)
    try:
        banner = (await asyncio.wait_for(proc.stdout.readline(), 8)).decode().strip()
        match = re.fullmatch(r'127\.0\.0\.1:([1-9][0-9]{3,4}) ([a-f0-9]{32})', banner)
        r.require(match and proc.returncode is None, 'no private peer: ' + banner)
        run.log('test peer', pid=proc.pid, address='127.0.0.1', port=int(match[1]))
        solo, guest = await run.tab(), await run.tab()
        await solo.start(2, 'Bank')
        await solo.market()
        await solo.press('buy:4')
        saved = r.outfit(await solo.until(lambda d: r.hand(d)['kit'] == 1))
        await solo.press('tab:7')
        solo_guide = await solo.until(lambda d: d['ui']['tab'] == 7)
        await solo.send('pause')
        await solo.until(lambda d: d['paused'])
        before = {p.name: p.read_bytes() for p in run.saves.glob('*.json*') if p.suffix != '.lock'}
        await guest.send('start', mode='join', address='127.0.0.1', port=int(match[1]), code=match[2],
                         crew=4, join=0, design=2, name='Remote')
        frame = await guest.until(lambda d: d['online'] and d['world'] and d['ui'])
        run.check(not frame['host'] and frame['id'] > 1 and r.ship(frame)['design'] == 2
                  and r.hand(frame)['credits'] == 250 and r.hand(frame)['kit'] == 0,
                  'private multiplayer joins on occupied solo design with independent loadout',
                  remote=r.outfit(frame), solo=saved)
        await guest.press('tab:7')
        guest_guide = await guest.until(lambda d: d['ui']['tab'] == 7)
        def mentor(d):
            return any(row['key'] == 'mentor' for row in d['ui']['items'])
        run.check(mentor(solo_guide) and not mentor(guest_guide), 'solo guide enabled only in solo Instruments')
        # A second captain spawns farther from Anchorage than the solo tutorial berth.
        await guest.press('home')
        await guest.until(lambda d: r.ship(d)['nav'] == -1)
        approach = await guest.until(lambda d: not r.ship(d)['nav'] and d['ui']['distance'] < 99, 16)
        run.log('remote captain reached Anchorage', distance=approach['ui']['distance'])
        await guest.market()
        await guest.press('buy:5')
        purchase = await guest.until(lambda d: r.hand(d)['blade'] == 1)
        await guest.stop()
        after = {p.name: p.read_bytes() for p in run.saves.glob('*.json*') if p.suffix != '.lock'}
        run.check(before == after and run.ledger(2) == saved and r.hand(purchase)['credits'] == 150,
                  'multiplayer shopping leaves solo primary and backup untouched', remote=r.outfit(purchase))
        run.check(busy(await launch(guest, 2), 2), 'leaving multiplayer does not release the solo owner')
        await asyncio.gather(guest.ws.close(), solo.ws.close())
    finally:
        if proc.returncode is None:
            proc.kill()
        output, _ = await proc.communicate()
        run.log('test peer exited', pid=proc.pid, code=proc.returncode, output=output.decode(errors='replace')[:500])


SUITES = {'repro': repro, 'recovery': r.checks, 'leases': leases, 'storage': storage, 'upgrade': upgrade,
          'io': io_faults, 'transport': transport, 'multiplayer': multiplayer}


async def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('suite', choices=SUITES)
    parser.add_argument('--build', choices=['red', 'green'], default='green')
    args = parser.parse_args()
    exe = QA / args.build / 'SolarCutthroats.exe'
    site = QA / 'Flight'
    r.require(exe.is_file() and exe.resolve() == exe and site.resolve() == site, 'missing or redirected private publish')
    stamp = datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%S.%fZ')
    folder = QA / f'{args.build}-{args.suite}-{stamp}'
    folder.mkdir()
    saves = folder / 'Saves'
    saves.mkdir()
    run = r.Run(folder, exe=exe, saves=saves, site=site, port=0)
    completed = False
    try:
        run.log('private player', exe=exe.as_posix(), saves=saves.as_posix(),
                dll_sha256=hashlib.sha256(exe.with_suffix('.dll').read_bytes()).hexdigest())
        await SUITES[args.suite](run)
        completed = True
    except Exception:
        run.log('ERROR', detail=traceback.format_exc())
        raise
    finally:
        await run.kill()
        await asyncio.gather(*(t.ws.close() for t in run.tabs), return_exceptions=True)
        report = dict(run=stamp, completed=completed, failures=run.failures, events=run.trace)
        (folder / 'report.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
        print('Evidence:', folder, 'completed:', completed, 'failures:', len(run.failures))
    return int(bool(run.failures))


if __name__ == '__main__':
    raise SystemExit(asyncio.run(main()))
