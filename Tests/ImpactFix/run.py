"""Offline replay of the integrated shot renderers. Never patch the game tree."""
import gzip
import hashlib
import json
from pathlib import Path
import shutil
import sys
import tempfile

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/ImpactFix'
sys.path.insert(0, str(ROOT / 'Tests/ImpactRead'))
import run as probe
from check import audit, insist

GUNS = 'Unity/Assets/Scripts/Simulation/Guns.cs'


def live_native(work):
    # ImpactRead's historical same-barrel relay is now illegal. Fire from two
    # occupied posts, then exchange seats while the rounds are in flight.
    fixture = work / 'fixture'
    fixture.mkdir()
    original = probe.HERE
    shutil.copyfile(original/'Native.cs', fixture/'Native.cs')
    source = (original/'Fire.cs').read_text(encoding='utf-8')
    old = probe.between(source, '            scope.Press("cabin"); extra[0].Press("gun:0");', '        } else {')
    exchange = '''            Launch(extra[0],0,zone);
            scope.Press("cabin"); extra[0].Press("gun:0"); scope.Press("gun:2");
            Check(W.Player(gun.Id).slot==2 && W.Player(peers[3].Id).slot==0,"gunner exchange");
'''
    source = source.replace(old, exchange).replace('"relay"','"pair-hull"').replace('"twin-drive"','"pair-drive"')
    (fixture/'Fire.cs').write_text(source, encoding='utf-8')
    try:
        probe.HERE = fixture
        return probe.native(work)
    finally:
        probe.HERE = original


def check_pairs(tape):
    for name, zone in [('pair-hull',1),('pair-drive',4)]:
        rows = [r for r in tape if r.get('test') == name]
        shots = [r for r in rows if r['type']=='fire']
        ends = [r for r in rows if r['type']=='end']
        insist(len(ends)==2 and ends[-1]['zones']==[zone,zone], name, 'wounds')
        insist(len({s['fire']['who'] for s in shots})==2 and ends[0]['p']!=ends[1]['p'], name, 'distinct contacts')
        arrival = next(r for r in rows if r['type']=='view' and r['w']['frame']>=ends[0]['frame'])
        insist(arrival['w']['frame']>=ends[1]['frame'], name, 'not in the same packet')
        by_post = {p['slot']:p['id'] for p in arrival['w']['people'] if p['room']==3 and p['ship']==shots[0]['owner']}
        insist(by_post[2]==shots[0]['fire']['who'] and by_post[0]==shots[1]['fire']['who'], name, 'handoff')


def swaps(work, tape):
    # Same assembly inputs and device sinks as the live replay, with a separate entry point.
    sdk, home = probe.run(work, 'dotnet', '--list-sdks').strip().splitlines()[-1].split(' [')
    compiler = Path(home.rstrip(']')) / sdk / 'Roslyn/bincore/csc.dll'
    probe.run(work, 'dotnet', compiler, '-noconfig', '@args.rsp', '-main:Swap', '-out:Swap.dll', HERE/'Swap.cs')
    native = probe.run(work, 'dotnet', 'exec', '--runtimeconfig', 'Probe.runtimeconfig.json', 'Swap.dll')
    flight = probe.run(work, 'node', HERE/'swap.mjs')
    views = [row for row in tape if row['type'] == 'view']
    counts = {}
    for key, trace, unit, ttl in [('managed', native, 9, 12), ('three', flight, 18, 14)]:
        active = stale = 0
        for r, line in zip(views, trace.splitlines(), strict=True):
            row = json.loads(line)
            w = r['w']
            context = (key, r['test'], w['frame'])
            insist((row['test'],row['frame']) == context[1:], 'swap order', context)
            # Fresh view, immediate change of ship/station and back, then a one-second
            # stall on the identical snapshot. No restarting TTLs or backfilled sparks.
            n = len(r['own']['view']['sparks']) // 9 * unit
            gun, foe = (sum(r[view]['view']['columns'])*4 for view in ('own','enemy'))
            expected = [[n,n,gun],[0,n,foe],[0,n,gun],[0,0,0],[0,0,0]]
            insist(row['steps'] == expected, context, 'view/expiry', row['steps'], expected)
            hits = [e for e in w['events'] if e['kind']=='impact' and e['who']]
            fresh = sum(w['frame']-e['frame'] <= ttl for e in hits)
            insist(row['cold'] == fresh * unit, context, 'stale join', row['cold'], fresh)
            stale += len(hits)-fresh
            active += n//unit
        insist(stale and active, key, 'no hits or expiry exercised')
        counts[key] = dict(frames=len(views), contacts=active, expiredHistorySkipped=stale)
    return counts


def inputs():
    files = [HERE / name for name in ('run.py', 'swap.mjs', 'Swap.cs')]
    return probe.inputs() | {f.relative_to(ROOT).as_posix(): hashlib.sha256(f.read_bytes()).hexdigest() for f in files}


def main():
    OUT.mkdir(exist_ok=True, parents=True)
    manifest = inputs()
    with tempfile.TemporaryDirectory(dir=OUT) as temp:
        work = Path(temp)
        probe.stage(work, manifest, False)
        tape = live_native(work)
        check_pairs(tape)
        flight = json.loads(probe.run(work, 'node', probe.HERE / 'flight.mjs'))
        report = audit(tape, flight)
        report['privateGuns'] = False
        report['compiledGunsSHA256'] = hashlib.sha256((work / GUNS).read_bytes()).hexdigest()
        print(report['summary'], flush=True)
        if not report['failures']:
            summary = report['summary']
            for metric, minimum in dict(cases=24, shots=32, views=167, hit=27, miss=3, deflection=2).items():
                insist(summary[metric] >= minimum, 'missing coverage', metric, summary[metric])
            for client in ('native', 'flight'):
                insist(summary[client+'LaunchBursts'] == 0, client, 'extra muzzle flash')
                insist(summary[client+'ContactBursts'] == summary['hit'], client, 'contact count')
            report['swaps'] = swaps(work, tape)
            print(report['swaps'], flush=True)
            loss = [json.loads(line) for line in (work/'air.jsonl').read_text(encoding='utf-8-sig').splitlines()]
            report['loss'] = [[row['design'], row['stage'], row['w']['frame'], row['emitted']//9] for row in loss]
            insist([r[:2] for r in report['loss']] == [[h,s] for h in (2,5,10,24)
                   for s in ('unpaired','air','relaunch')], 'incomplete air-loss trace')
            print('Both clients: unpaired wounds, full reserve loss and relaunch across four designs', flush=True)
        insist(manifest == inputs(), 'inputs changed during replay')
        name = 'regression' if report['failures'] else 'live'
        dest = OUT / name
        dest.mkdir(exist_ok=True)
        (dest / 'inputs.json').write_text(json.dumps(manifest, indent=2) + '\n')
        (dest / 'report.json').write_text(json.dumps(report, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
        (dest / 'tape.jsonl.gz').write_bytes(gzip.compress((work / 'tape.jsonl').read_bytes(), mtime=0))
        (dest / 'flight.json.gz').write_bytes(gzip.compress(json.dumps(flight).encode(), mtime=0))
        if 'loss' in report:
            (dest / 'air.jsonl.gz').write_bytes(gzip.compress((work/'air.jsonl').read_bytes(), mtime=0))
        return 1 if report['failures'] else 0


if __name__ == '__main__':
    raise SystemExit(main())
