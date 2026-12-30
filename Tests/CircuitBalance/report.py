"""Validate independent matrices and reduce the C# telemetry, without simulating any flight."""
from collections import Counter
from itertools import permutations, product
from statistics import median
import csv
import re

FLEET = {'02': 'Keelwing', '05': 'Silk Knife', '10': 'Shearwater', '24': 'Secondhand Ghost'}
TIERS = ('0', '1', '2', '3')
TEARS = ('Clean', 'Auto', 'Held', 'Capped')
LEVELS = ('95', '285', '625')
HELM = ('prograde', 'retrograde', 'polar-head', 'polar-tail')
DUOS = ('Duel', 'Chase', 'Cutoff', 'Reverse30')
QUADS = ('Ring', 'Pairs', 'Pass')
SECONDS = 300


def read(folder, name):
    with (folder / name).open(encoding='utf-8', newline='') as f:
        return list(csv.DictReader(f))


def exact(actual, expected, label):
    got, want = Counter(actual), Counter(expected)
    if got != want:
        raise ValueError(f'{label}: missing {sum((want-got).values())}, unexpected {sum((got-want).values())}')


def check_laps(laps):
    routes = [*product(HELM, LEVELS), ('chart-prograde', '285'), ('chart-retrograde', '285')]
    controls = [(h, '0', 'Clean', '0', 'spawn', '285') for h in FLEET]
    expected = [(*key, *leg) for *key, leg in product(FLEET, TIERS, TEARS, '123', routes)]
    keys = ('hull', 'weave', 'tear', 'triplet', 'route', 'altitude_m')
    exact((tuple(r[k] for k in keys) for r in laps), expected + controls, 'laps')
    for r in laps:
        t = int(r['ticks']) / 30
        if abs(t-float(r['seconds'])) > .0001 or r['band'] != ('short' if t<120 else 'long' if t>300 else 'in'):
            raise ValueError(f'inconsistent elapsed time: {r}')
        if (r['tear']=='Auto') != (float(r['repair_s'])>0):
            raise ValueError(f'inconsistent watch: {r}')
        if r['route']=='spawn' and r['band']!='in':
            raise ValueError(f'launch benchmark regression: {r}')


def check_hunts(rows):
    duo = [(m, sign, '-'.join(f), p, '0') for m, sign, f, p in
           product(('0','6'), ('1','-1'), product(FLEET, repeat=2), DUOS)]
    quad = [(m, sign, '-'.join(f), p, seat) for (m, sign), f, p, seat in
            product((('0','1'),('6','-1')), permutations(FLEET), QUADS, '0123')]
    keys = ('mark', 'direction', 'fleet', 'tactic', 'seat')
    exact((tuple(r[k] for k in keys) for r in rows), duo+quad, 'hunter records')
    matches, starts = {}, {}
    for r in rows:
        key = tuple(r[k] for k in keys[:4])
        if matches.setdefault(r['match'],key) != key:
            raise ValueError('inconsistent seat allocation')
        a, b = r['assigned'], r['any']
        if len(a)!=SECONDS or len(b)!=SECONDS or set(a)-set('-FLC') or set(b)-set('-FL'):
            raise ValueError('bad encounter trace')
        if any((x in 'LC' and y!='L') or (x!='-' and y=='-') for x,y in zip(a,b)):
            raise ValueError('assigned contact missing from any-rival union')
        if r['tactic'] in DUOS and a.replace('C','L') != b:
            raise ValueError('two-player union must equal assigned')
        if r['tactic'] in ('Chase','Reverse30'):
            initial = (r['start_m'], r['start_gap_deg'], r['start_frame'], a[:30])
            if starts.setdefault(key[:3], initial) != initial:
                raise ValueError('unmatched chase before reversal')
    exact(matches.values(), set(k[:4] for k in duo+quad), 'matches')


def measure(trace):
    windows = list(re.finditer('[CL]+',trace))
    sight = re.search('[FCL]',trace)
    return dict(first_focus_s=sight.start()+1 if sight else '', focus_s=SECONDS-trace.count('-'),
                first_shot_s=windows[0].start()+1 if windows else '', shot_s=sum(len(w[0]) for w in windows),
                windows=len(windows), longest_dry_s=max(map(len,re.findall('[-F]+',trace)), default=0))


def compact(rows, folder):
    data = []
    for r in rows:
        item = {k:v for k,v in r.items() if k not in ('assigned','any')}
        item.update(measure(r['assigned']), close_s=r['assigned'].count('C'))
        item.update({'any_'+k:v for k,v in measure(r['any']).items()})
        data.append(item)
    with (folder/'hunts.csv').open('w',encoding='utf-8',newline='') as f:
        writer = csv.DictWriter(f, fieldnames=data[0], lineterminator='\n')
        writer.writeheader()
        writer.writerows(data)
    return data


def select(rows, **spec):
    return [r for r in rows if all(r[k]==v for k,v in spec.items())]


def span(rows, key='seconds', digits=1):
    v = [float(r[key]) for r in rows]
    return f'{min(v):.{digits}f}–{max(v):.{digits}f}'


def med(values):
    v = [x for x in values if x!='']
    return f'{median(v):.1f}' if v else '—'


def lap_report(laps, add):
    helm = [r for r in laps if r['route'] in HELM]
    chart = [r for r in laps if r['route'].startswith('chart')]
    clean = select(helm, tear='Clean')
    add('## Powered laps · elapsed seconds from rest')
    add('')
    add('Clean manual medians over three weather frames. Each cell is **downwind / upwind**. Spawn is a separate stock frame-zero control.')
    add('')
    add('|Hull|Spawn|Weave|95 m|285 m|625 m|')
    add('|---|---:|---:|---:|---:|---:|')
    for h,name in FLEET.items():
        spawn = float(select(laps, hull=h, route='spawn')[0]['seconds'])
        for tier in ('0','3'):
            sample = select(clean, hull=h, weave=tier)
            cells = [' / '.join(med(float(r['seconds']) for r in select(sample, altitude_m=alt, route=tack))
                                for tack in HELM[:2]) for alt in LEVELS]
            add(f'|{h} {name}|{spawn:.1f}|{tier}|'+'|'.join(cells)+'|' if tier=='0' else '| | |3|'+'|'.join(cells)+'|')
    add('')
    add('All orientations, including matched polar starts. Chart rows use the pilot to follow six actual belt selections, changing altitude. The finish requires one full signed revolution; timers continue beyond 300 s.')
    add('')
    add('|Route|Fore curtain|Weave|Range (s)|In 120–300 s|Short|Long|')
    add('|---|---|---|---:|---:|---:|---:|')
    labels = dict(Clean='Intact', Auto='One hit, watch on', Held='One hit, watch off', Capped='Two hits, same wing, watch off')
    for name, rows in [('Helm',helm), ('Chart',chart)]:
        for tear in TEARS:
            for tiers in (('0',), ('1','2','3')):
                sample = [r for r in rows if r['tear']==tear and r['weave'] in tiers]
                counts = Counter(r['band'] for r in sample)
                add(f"|{name}|{labels[tear]}|{'0' if len(tiers)==1 else '1–3'}|{span(sample)}|{counts['in']}/{len(sample)}|{counts['short']}|{counts['long']}|")
    add('')
    add(f"The default watch completed one-hit repairs in {span(select(helm,tear='Auto'),'repair_s')} s. Maximum finish offsets: helm {max(float(r['return_m']) for r in helm):.2f} m, chart {max(float(r['return_m']) for r in chart):.2f} m.")
    add('')
    add('**Why not divide circumference by speed?** On the intact helm grid:')
    add('')
    for key,name in [('cruise_eta_s','Nominal fitted cruise'), ('sixth_eta_s','Distance in second six')]:
        errors = [abs(float(r[key])-float(r['seconds'])) for r in clean]
        wrong = sum((120<=float(r[key])<=300) != (r['band']=='in') for r in clean)
        add(f'- {name}: median absolute error {median(errors):.1f} s, worst {max(errors):.1f} s; {wrong}/{len(clean)} wrong in/out classifications.')
    phase = [r for r in clean if r['route'].startswith('polar')]
    add(f"- On the same polar heading, opening six-second wind projection ranged from {span(phase,'wind6',2)}; whole-lap means were {span(phase,'wind_lap',2)}. Direction and phase are not interchangeable.")
    add('')


def hunt_report(data, raw, add):
    count = len({r['match'] for r in data})
    add('## From beyond the horizon to an accepted shot')
    add('')
    add(f'{count} five-minute simulations, {len(data)} scored hunter tracks. All rivals were initially valid chart destinations but occluded. Once per second, try focus and a ready hull-aimed lance on an isolated copy. A **window** is a continuous run of accepted samples. These are opportunities, not hits, reload-limited volleys or independent players in a live survey.')
    add('')
    add('|Policy|Hunters|Ever focus|Ever launch|By 60 s|Within 200 m|Median first shot¹|Time fireable|Windows / hunter|Median window²|')
    add('|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
    for p in DUOS+QUADS:
        sample = select(data, tactic=p)
        for prefix in (('','any_') if p in QUADS else ('',)):
            first = [r[prefix+'first_shot_s'] for r in sample]
            seen = sum(r[prefix+'focus_s']>0 for r in sample)
            launched = sum(t!='' for t in first)
            early = sum(t!='' and t<=60 for t in first)
            close = sum(r['close_s']>0 for r in sample) if not prefix else '—'
            occ = sum(r[prefix+'shot_s'] for r in sample)/(len(sample)*SECONDS)
            lengths = [len(w) for r in select(raw,tactic=p) for w in re.findall('[LC]+',r['any' if prefix else 'assigned'])]
            add(f"|{p}{' · any' if prefix else ''}|{len(sample)}|{seen}|{launched}|{early}|{close}|{med(first)} s|{occ:.1%}|{len(lengths)/len(sample):.2f}|{med(lengths)} s|")
    add('')
    add('¹ Successful tracks only. Misses remain in the counts and time denominators. ² Sampled duration, clipped at five minutes. Paired pilots can hold a single long standoff; passing crews have repeated brief opportunities. “Any” is the union of rival windows, not a sum of opponent-seconds.')
    add('')
    add('Two-captain trials score the hunter only. Duel = both plot each other; Chase = plot a full-throttle runner; Cutoff = opposite-heading pass from the start; Reverse30 = break the same chase after 30 s with W+D through a half-turn. Four-captain trials score everyone: Ring = plot the next ship; Pairs = reciprocal courses; Pass = cross in opposing directions.')
    add('')
    src = select(data,tactic='Chase')
    rev = select(data,tactic='Reverse30')
    key = lambda r: (r['fleet'],r['mark'],r['direction'])
    prior = {key(r):r['shot_s'] for r in src}
    saves = sum(not prior[key(r)] and r['shot_s']>0 for r in rev)
    losses = sum(prior[key(r)]>0 and not r['shot_s'] for r in rev)
    add(f"Matched half-turn: {saves}/{sum(not v for v in prior.values())} otherwise dry chases acquired a shot; {losses}/{sum(v>0 for v in prior.values())} previously successful chases lost all opportunities.")


def summarise(folder):
    laps, raw = read(folder,'laps.csv'), read(folder,'encounters.csv')
    check_laps(laps)
    check_hunts(raw)
    data = compact(raw,folder)
    lines = ['# Circuit balance · offline shared C# rules', '',
             '[Method and replay](../../Tests/CircuitBalance/README.md) · [Laps](laps.csv) · [Hunter results](hunts.csv) · [1 Hz traces](encounters.csv) · [Source hashes](inputs.sha256)', '']
    lap_report(laps,lines.append)
    hunt_report(data,raw,lines.append)
    (folder/'report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8',newline='\n')
    missed = sum(r['band']!='in' for r in laps)
    print(f'{len(laps)} complete circuits; {missed} outside 120–300 s including damage stress cases')
    print(f"{len({r['match'] for r in data})} matches; {len(data)} scored tracks; {len(data)*SECONDS} hunter-seconds")
    return missed
