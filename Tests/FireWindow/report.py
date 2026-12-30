"""Evidence is small, deterministic and self-contained; no append-only shared logs."""
import csv
import gzip
import hashlib
import io
import json
from collections import Counter
from itertools import product
from windows import HULLS, KIND, RTTS, REACTIONS, PRESENT, SAMPLES, PHASES, intervals, budget, timings, queue


BANDS = ('all','tight','late','short','early','offscreen','no_pair','mixed','miss','refused')
POINTS = (40, 60, 75, 100, 110, 125, 150, 160, 175, 200, 250, 300, 350, 400, 450, 475, 485, 500, 510)


def csv_bytes(records):
    table=io.StringIO(newline='')
    it=iter(records)
    first=next(it)
    w=csv.DictWriter(table,fieldnames=list(first),lineterminator='\n')
    w.writeheader();w.writerow(first);w.writerows(it)
    return table.getvalue().encode('utf-8')


def bands(windows):
    for (h,k,r,ms,hz,n),groups in windows.items():
        assert not set(groups)-set(BANDS)
        yield dict(design=h,round=k,rtt_ms=r,response_ms=ms,display_hz=hz,packet=n,
                   **{label:intervals(groups.get(label,[])) for label in BANDS})


def budgets(rows):
    for h,k,d,r in product(HULLS,KIND,POINTS,RTTS):
        trio=[rows[h,k,d,a] for a in PHASES]
        status,start,stop=budget(trio,r)
        at=[v['end'] for v in trio if v['result']=='hit']
        yield dict(design=h,round=k,metres=d,rtt_ms=r,first_cue=status,earliest_press_ms=start,latest_press_ms=stop,
                   impact_min_ms=round(min(at)*1000/30,1) if at else '',impact_max_ms=round(max(at)*1000/30,1) if at else '')


def pumps():
    for r,ms,hz,n in product(RTTS,REACTIONS,PRESENT,SAMPLES):
        q=queue(r,ms,hz,n);times=timings(r,ms,hz,n)
        yield dict(rtt_ms=r,response_ms=ms,display_hz=hz,packet=n,
                   host_poll_min_ms=min(times),host_poll_max_ms=max(times),
                   steps_since_packet1_min=min(q),steps_since_packet1_max=max(q),
                   first_possible_order_age_ticks=min(q)+1,last_possible_order_age_ticks=max(q)+3)


def summary(rows,windows,checks,raid):
    tally=Counter(r['result'] for r in rows.values())
    def band(h,k,r,ms=250,n=1):return windows[h,k,r,ms,60,n]['all']
    def common(k,r,ms=250,n=1):return sorted(set.intersection(*(set(band(h,k,r,ms,n)) for h in HULLS)))
    def times(k,d):
        tr=[rows[h,k,d,a] for h,a in product(HULLS,PHASES)]
        hits=[round(v['end']*1000/30) for v in tr if v['result']=='hit']
        if not hits:return 'miss'
        return (str(min(hits)) if min(hits)==max(hits) else f'{min(hits)}–{max(hits)}')+('¹' if len(hits)!=len(tr) else '')
    def table(lines, header, items):
        lines.extend(['','| '+' | '.join(header)+' |','|'+'|'.join(['---']*len(header))+'|'])
        for row in items:lines.append('| '+' | '.join(map(str,row))+' |')
        lines.append('')
    lines=['# Can the lookout get L in on time?', '',
        '**Yes for some shots, not all.** Take a lookout with **5** and track the firing ship with **T** before it shoots. Tap **L** to intercept. '
        '**Space** (labelled “Point defence”) shoots a repeater at the selected ship below 110 m. It never targets the incoming round. '
        '**F** marks a rival, not its shot. Check **K → Intercept**, not the generic “Ready” line.', '',
        '## First projected cue · 250 ms response · 60 Hz display', '',
        '**Metres on the target readout**, inclusive. Each range passes every sampled launch phase and queue alignment, '
        'on all four hulls. “Tight” below it means an early packet or favourable queue can still work. '
        'These are timing limits assuming an unobstructed, noticed cue, not measured human performance. Zero RTT still uses a guest’s 10 Hz snapshots.']
    table(lines,['Incoming','0 ms RTT','100 ms RTT','200 ms RTT','200 ms + one more packet'],
        ([k,*(intervals(common(k,r)) for r in RTTS),intervals(common(k,200,n=2))] for k in KIND))
    lines += ['- **Up close, anticipate.** At 100 m and 200 ms RTT the 250 ms watch can cover cannon and missile on the first cue; '
        'repeater, lance and laser are already too fast. If you expect a close volley, cover it *before* launch. '
        'A flash can appear in the very packet that reports damage. At 100 m a laser lands in 200 ms: at 200 ms RTT, even an immediate response is too late. A charge spent afterwards does not undo it.',
        '- **Do not reflexively screen a distant missile.** At 510 m the field can expire before interception. '
        'In these runs a tap **650 ms after the first cue** worked on all hulls at every RTT; this means total delay, not an extra 650 ms. '
        'Do not generalise that delay to faster rounds, shorter ranges or a closing target.',
        '- **Confirm only when there is time.** A second distinct update costs 100 ms. Repeated display frames can be the same packet extrapolated. '
        'There is no incoming-shot countdown. An enemy flash is not proof of aim or impact. The fire and “Shot deflected” receipts belong to the shooter.',
        '- **A screen covers the ship**, not one projectile. It is nominally 3.6 s with six shared charges and a 6 s rearm. '
        'Use a new L press; there is no queued retry. Do not wait for a 37 m prompt: there is none. Your own field is hidden in the lookout sight. A contact burst is feedback, not an advance warning.','',
        '## Per-hull range card', '',
        'Each cell: **all timings** / *tight nearer band*. From 40 m to just below the tight band, no tested 250 ms first-cue reaction works. '
        'The upper ends have different meanings: cannon trajectories can miss, early missile fields can lapse, and launch range is measured from the muzzle, not the ship centre.']
    def cell(h,k,r):
        groups=windows[h,k,r,250,60,1]
        return f"**{intervals(groups['all'])}** / {intervals(groups.get('tight',[])) or '—'}"
    table(lines,['Mirror pair','Incoming','0 ms RTT','100 ms RTT','200 ms RTT'],
          ([f'{h:02} {HULLS[h]}',k,*(cell(h,k,r) for r in RTTS)] for h,k in product(HULLS,KIND)))
    lines+=['## Time available','',
        'Unscreened **launch-to-hit ms**, rounded from actual fixed steps across hulls and phases. Not centre distance divided by speed. '
        'Launch time is **not** visible to the player. The command must reach the host before the damaging step.']
    table(lines,['Round','m/s','40 m','100 m','150 m','300 m','510 m'],
        ([k,rows[2,k,100,1]['speed'],*(times(k,d) for d in (40,100,150,300,510))] for k in KIND))
    lines+=['**Time to press L after the first projected cue** at 200 ms RTT, allowing for the return queue. '
        'Latest whole 10 ms delay that works on all hulls in all sampled alignments. “—” means no common delay, not necessarily no favourable phase.']
    def latest(k,d):
        clocks=[budget([rows[h,k,d,a] for a in PHASES],200) for h in HULLS]
        if any(v[0]!='window' for v in clocks):return '—'
        stop=min(v[2] for v in clocks)
        assert max(v[1] for v in clocks)==0
        return stop
    table(lines,['Round','100 m','150 m','200 m','300 m'],
          ([k,*(latest(k,d) for d in (100,150,200,300))] for k in KIND))
    lines+=['**How much does recognition time change this?** All-hull first-cue ranges, 200 ms RTT, 60 Hz. These are explicit response budgets, not population estimates.']
    table(lines,['Incoming',*(str(ms)+' ms' for ms in REACTIONS)],
          ([k,*(intervals(common(k,200,ms)) for ms in REACTIONS)] for k in KIND))
    lines+=['## Reality check · fresh Raid, stationary captain','',
        'The first raider fires **during** the watch step, unlike the between-step range trials. Its first packet already includes one movement step. '
        'The unaltered Raid guest was on watch before launch. All first shots below were repeaters and hit without L. '
        'At 200 ms RTT the 250 ms tap lands on the last safe step in the slower alignment. Waiting for packet two loses the shot.']
    def raid_rows():
        for h in HULLS:
            sample=raid[h,-1]
            def result(r,n):
                hits=[raid[h,q]['screen'] for q in queue(r,250,60,n)]
                return 'save' if all(hits) else 'hit' if not any(hits) else 'tight'
            yield [f"{h:02} ← {sample['attacker']:02}",sample['metres'],sample['start'],round(sample['end']*1000/30),
                   *(result(r,1)+' / '+result(r,2) for r in RTTS)]
    table(lines,['Watch ← rival','m','First packet (tick)','ms left at snapshot','0 ms: first / second','100 ms: first / second','200 ms: first / second'],raid_rows())
    lines+=['## Suggested lookout prompt','',
        '> **L** screen incoming fire · **Space** shoot ship (<110 m) · **F** mark · **K** check screen. Close volley? Screen early. Long missile? Let it close.', '',
        '## What was measured','',
        f"- {len(rows):,} independent inputs: four same-design pairs, five weapons, each whole metre from 40–540, three packet phases. "
        f"{tally['hit']:,} unprotected hits, {tally['miss']:,} misses and {tally['refused']:,} launch refusals. Never count a miss as an interception. "
        f"{len(checks)} peer command replays checked boundary successes and failures, plus {len(raid)} fresh Raid runs.",
        '- Shared 30 Hz rules and real compressed 10 Hz peer packets, plus the Flight lookout camera and Salvos geometry on CPU. '
        'A cue is a projected flash or round core in the locked 16:9 view, not access to the target ID or launch timestamp. '
        'The second-packet variant requires a projected head in both snapshots. No occlusion, brightness, player recognition, device latency or network jitter was measured.',
        '- A nominal unstalled Flight bridge flushes the snapshot next pump, the peer polls and presents it, the player responds, and the next control is polled before the host step. '
        'At 250 ms / 60 Hz the host processes L after '+', '.join(f"{min(queue(r,250,60,1))+1}–{max(queue(r,250,60,1))+3} steps at {r} ms" for r in RTTS)+
        ' since the range launch. Stalls and competing traffic fall outside this schedule. This is not a local-host or native player measurement.',
        '- Range setup: stationary broadside targets, stock Port 3 or bow-on helm lance, hull lock, zero trim, no mark, one weather window. '
        'Other headings, mounts, relative motion, zones and wind can move both edges. Round thresholds away from danger rather than playing to the metre.', '',
        'See [method and reproduction](../../Tests/FireWindow/README.md), [all range bands](ranges.csv), [cue-to-key budgets](budgets.csv), '
        '[pump times](queue.csv), [command receipts](replays.json), [Raid](raid.json) and [per-shot records](shots.csv.gz).']
    return '\n'.join(lines)+'\n'


def artifacts(rows,windows,checks,raid,sdk,node,fingerprint):
    def encode(v):return (json.dumps(v,ensure_ascii=False,indent=2)+'\n').encode()
    raw=csv_bytes(rows.values())
    out={'summary.md':summary(rows,windows,checks,raid).encode(), 'ranges.csv':csv_bytes(bands(windows)),
         'budgets.csv':csv_bytes(budgets(rows)), 'queue.csv':csv_bytes(pumps()),
         'shots.csv.gz':gzip.compress(raw,mtime=0), 'replays.json':encode(checks), 'raid.json':encode(list(raid.values()))}
    assert gzip.decompress(out['shots.csv.gz'])==raw
    out['manifest.json']=encode(dict(sdk=sdk,node=node,inputs=fingerprint,
        sha256={k:hashlib.sha256(v).hexdigest() for k,v in out.items()}))
    return out