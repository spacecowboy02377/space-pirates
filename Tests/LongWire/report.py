"""Summarize only measured samples. Do not pool the held runs into steady latency."""
import csv
import json
import math
from statistics import median


SCENES = ('sailing', 'recovery', 'battle', 'salvo', 'inFlight', 'repair')
RTT = (0, 60, 140, 300)


def p95(values):
    return sorted(values)[math.ceil(len(values) * .95) - 1]


def table(heading, data):
    rows = [heading, ['---'] * len(heading), *data]
    return '\n'.join('| ' + ' | '.join(str(x) for x in row) + ' |' for row in rows)


def summarize(out):
    runs = json.loads((out/'results.json').read_text(encoding='utf-8'))
    groups = {t: [r for r in runs if r['rtt'] == t] for t in RTT}
    assert len(runs) == len(set((r['rtt'], r['seed']) for r in runs)) == 25
    assert [len(g) for g in groups.values()] == [1, 8, 8, 8]
    with (out/'recovery-seed34.csv').open(newline='', encoding='utf-8') as file:
        trace = list(csv.DictReader(file))
    checks = [r[k]['network'] for r in runs for k in SCENES]
    shots = [s for r in runs for k in SCENES[2:] for s in r[k]['shots']]
    assert all(s['visibleAckMs'] >= s['wireAckMs'] >= s['hostMs'] and s['visibleImpactMs'] >= s['impactMs'] for s in shots)
    assert len(shots) == len(runs) * 4 * 8
    for r in runs:
        normal, held = r['battle'], r['salvo']
        assert normal['shots'][4:] == held['shots'][4:], 'post-hold salvos diverged'
        assert normal['repair']['pressToSealMs'] == r['repair']['repair']['pressToSealMs']
        assert r['sailing']['lookoutMs'] == r['recovery']['lookoutMs']
        assert r['recovery']['candidate']['releaseStepM'] <= 2.001
    totals = (f"{len(checks)} host/peer runs; {sum(n['packets'] for n in checks):,} packets; "
              f"{sum(n['frames'] for n in checks):,} snapshots compared; {len(shots)} remote shots confirmed; "
              f"{sum(n['denials'] for n in checks)} expected refusals.")
    print('PASS', totals)
    motion, gap, fire, interruption, repair, network = [], [], [], [], [], []
    for rtt, group in groups.items():
        rows = [r for r in trace if int(r['rtt_ms']) == rtt]
        assert len(rows) == 139 and all(int(row['peer_frame']) <= int(row['host_frame']) for row in rows)
        assert len({row['peer_frame'] for row in rows if 6000 <= float(row['time_ms']) < 7000}) == 1
        assert sum(float(row['time_ms']) == 7000 for row in rows) == 1
        clean = [r['sailing'] for r in group]
        held = [r['recovery'] for r in group]
        battle = [r['battle'] for r in group]
        hits = [s for b in battle for s in b['shots']]
        delayed = [r['inFlight']['shots'][3] for r in group]
        fix = [b['repair'] for b in battle]
        ack = [s['visibleAckMs'] for s in hits]
        network.append([rtt, group[0]['jitter'], max(r['network']['joinMs'] for r in clean),
                        max(r['network']['maxFrameGapMs'] for r in clean), max(r['network']['maxFrameGapMs'] for r in held),
                        max(r['lookoutMs'] for r in held)])
        motion.append([rtt, max(r['ageP95Ms'] for r in clean),
                       *(max(r[k]['errorP95M'] for r in clean) for k in ('raw', 'unity', 'flight')),
                       *(max(r[k]['stepP95M'] for r in clean) for k in ('raw', 'unity', 'flight'))])
        gap.append([rtt, max(r['peakAgeMs'] for r in held), sum(r['hardSnaps'] for r in held),
                    *(max(r[k]['releaseStepM'] for r in held) for k in ('unity', 'flight', 'candidate')),
                    *(max(r[k]['settlesMs'] for r in held) for k in ('unity', 'flight', 'candidate'))])
        fire.append([rtt, len(hits), p95([s['hostMs'] for s in hits]), p95([s['wireAckMs'] for s in hits]),
                     round(median(ack), 1), p95(ack), max(ack), p95([s['visibleImpactMs'] for s in hits]),
                     f"{sum(b['retryShowedReady'] for b in battle)}/{len(battle)}", max(b['staleReadyMs'] for b in battle)])
        interruption.append([rtt, max(r['salvo']['shots'][3]['visibleAckMs'] for r in group),
                             max(s['visibleAckMs'] for s in delayed), min(s['signalAgeTicks'] for s in delayed),
                             sum(s['boltVisible'] for s in delayed), max(r['salvo']['shots'][4]['visibleAckMs'] for r in group)])
        repair.append([rtt, *(max(r[k] for r in fix) for k in ('hitToHudMs', 'pressToRouteMs', 'pressToDeployMs',
                       'freeLagMs', 'sealLagMs', 'pressToSealMs')), max(r['repair']['repair']['freeLagMs'] for r in group)])
        print(f"{rtt:3} ms: visible ACK p95 {p95(ack):7.3f} ms; Unity / Flight release {gap[-1][3]} / {gap[-1][4]} m")
    lines = [
        '# LongWire 34 | Measurements', totals,
        'Milliseconds unless noted. One no-jitter control, eight seeds per delayed RTT. Maxima across seeds except where marked. '
        'Matched holds are separate trials, not included in steady timings. See [method and reproduction](Report.md).',
        '## Joining, delivery and control',
        table(['RTT', 'One-way jitter ±', 'Join → world', 'Frame gap', 'Gap with hold', 'Post-hold lookout'], network),
        '## Root position at 60 Hz',
        'Worst per-seed nearest-rank p95, t = [3,12) s. Error = distance from the current authoritative position; step = movement per display sample. U = Unity model, F = Flight Test model.',
        table(['RTT', 'Snapshot age', 'Raw error m', 'U error m', 'F error m', 'Raw step m', 'U step m', 'F step m'], motion),
        '### One-second hold during full sail',
        'Release step in metres; settle = time from release until within 0.10 m of the matched uninterrupted display for the rest of the window. C = test-only capped Unity correction.',
        table(['RTT', 'Peak age', 'U snaps (count)', 'U step', 'F step', 'C step', 'U settle', 'F settle', 'C settle'], gap),
        '## Remote repeater, clean link',
        'Shot timings pooled across seeds, nearest-rank p95. Press → host commit → first matching snapshot → 60 Hz sample. Impact includes interceptions. “Ready” counts the apparent ready state on the refused 200 ms retry. Stale = sampled ready time with Reloading still set, before the next trigger.',
        table(['RTT', 'Shots', 'Host p95', 'Wire p95', 'Seen median', 'Seen p95', 'Seen max', 'Impact seen p95', 'Ready on retry', 'Stale'], fire),
        '### One-second hold on shot 4',
        'The hold either catches the outbound trigger or catches confirmation after host acceptance. Age and live bolt count are at the first visible confirmation of the second case. Shot 5 is the next fresh trigger after the outbound hold.',
        table(['RTT', 'Trigger held', 'ACK held', 'Min age ticks', 'Live bolts', 'Shot 5 seen'], interruption),
        '## Remote cabin repair',
        'Worst times, including auto-walk. Handoff and seal lag measure host transition → visible transition. Last column only: a hold spans handoff.',
        table(['RTT', 'Hit → HUD', 'Press → route', 'Press → deploy', 'Handoff lag', 'Seal lag', 'Press → seal', 'Held handoff lag'], repair),
        'Raw evidence: [all profiles and per-shot observations](results.json) · [60 Hz recovery trace, seed 34](recovery-seed34.csv).',
    ]
    (out/'Metrics.md').write_text('\n\n'.join(lines) + '\n', encoding='utf-8')
