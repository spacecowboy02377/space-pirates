"""Validate the experiment matrix and recheck the four gates from raw centres."""
import csv
from collections import defaultdict
from itertools import product
import math

HULLS = {'02':'Keelwing', '05':'Silk Knife', '10':'Shearwater', '24':'Secondhand Ghost'}
DIRECTIONS = ('prograde','retrograde')
CHART = ('chart','nudge','cancel','stop','browse')
REPAIR = ('brake','auto','resume','standby')
ROUTES = ('direct','tack','partial','topup') + CHART + REPAIR


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def rows(work, name):
    with (work / (name+'.csv')).open(encoding='utf-8', newline='') as f:
        return list(csv.DictReader(f))


def key(row):
    return row['hull'],row['route'],row['direction']


def matrix(work, name, routes, count=1):
    groups = defaultdict(list)
    for row in rows(work,name):
        groups[key(row)].append(row)
    require(set(groups)==set(product(HULLS,routes,DIRECTIONS)) and
            all(len(g)==count for g in groups.values()), 'incomplete '+name)
    return groups


def check_gates(lap, points):
    # All launches face +Z. Directly verify physical 0/90/180/270/360 centres
    # without using yaw, simulated velocity or the C# unwrapped angle.
    start = tuple(float(points[0][k]) for k in 'xyz')
    r = math.hypot(*start)
    sign = 1 if lap['direction']=='prograde' else -1
    last = -1
    for index,point in enumerate(points):
        p = tuple(float(point[k]) for k in 'xyz')
        projection = sum(a*b for a,b in zip(p,start))/r
        deg = math.degrees(math.atan2(sign*p[2],projection))
        require(abs(math.remainder(deg-index*90,360))<.2 and
                int(point['gate_deg'])==index*90 and last<int(point['tick']), 'wrong gate')
        last = int(point['tick'])
    require(math.dist(start,p)<99 and abs(math.dist(start,p)-float(lap['closure_m']))<.02,
            'failure to close')
    require(last==int(lap['ticks']) and abs(last/30-float(lap['seconds']))<.001, 'lap timer')
    expected = 'short' if last<120*30 else 'long' if last>300*30 else 'in'
    require(lap['band']==expected, 'band')


def span(values, digits=1):
    a = list(map(float,values))
    return f'{min(a):.{digits}f}–{max(a):.{digits}f}'


def verify(work):
    laps = {k:v[0] for k,v in matrix(work,'laps',ROUTES).items()}
    gates = matrix(work,'gates',ROUTES,5)
    for k,lap in laps.items():
        check_gates(lap,gates[k])
    dock = rows(work,'dock')
    matrix(work,'dock',CHART)
    legs = rows(work,'legs')
    matrix(work,'legs',CHART,5)
    steering = matrix(work,'steering',REPAIR)
    controls = rows(work,'controls')
    require([x['hull'] for x in controls]==list(HULLS), 'missing negative controls')
    def sec(h,r,d):
        return float(laps[h,r,d]['seconds'])
    def select(routes):
        return [row for row in laps.values() if row['route'] in routes]
    def times(routes):
        return span(x['seconds'] for x in select(routes))
    def outliers(routes):
        return sum(x['band']!='in' for x in select(routes))
    for h,d in product(HULLS,DIRECTIONS):
        def turn(r,when):
            return float(steering[h,r,d][0][when+'_D_deg'])
        require(turn('auto','first') < turn('brake','first') and
                abs(turn('auto','second')-turn('brake','second')) < .05, 'turn recovery')
        require(sec(h,'auto',d)<sec(h,'resume',d)<sec(h,'standby',d), 'watch effect')
    normal = tuple(r for r in ROUTES if r not in ('partial','standby'))
    require(not outliers(normal), 'unexpected full-power or repaired exception')
    delta = [sec(h,'direct',DIRECTIONS[1])-sec(h,'direct',DIRECTIONS[0]) for h in HULLS]
    penalty = [sec(h,'tack',d)-sec(h,'direct',d) for h,d in product(HULLS,DIRECTIONS)]
    def crosses(d,field):
        return span((laps[h,'tack',d][field] for h in HULLS),0)
    def travel(errors):
        return span(x['travel_4s_m'] for x in legs if x['interruption'] in errors)
    def repair(route):
        return span(v[0]['elapsed_to_repair_s'] for k,v in steering.items() if k[1]==route)
    total = len(laps)
    summary = (f"{total} laps, {total-outliers(ROUTES)} inside 120–300 s; "
               f"exceptions: {outliers(('partial',))} at partial throttle, {outliers(('standby',))} with unpatched damage. "
               f"{len(legs)} ore stops and {len(dock)} docks passed.")
    print(summary)
    table = []
    for h,name in HULLS.items():
        cells = [' / '.join(f'{sec(h,r,d):.1f}' for d in DIRECTIONS)
                 for r in ('chart','browse','direct','tack','auto','standby','partial')]
        table.append('| '+h+' '+name+' | '+' | '.join(cells)+' |')
    broken = [f"{v['hull']} {v['direction']} {float(v['seconds']):.1f}s" for v in select(['standby']) if v['band']!='in']
    def yaw(hull,route):
        return float(steering[hull,route,'prograde'][0]['first_D_deg'])
    turns = '; '.join(f"{h}: {yaw(h,'brake'):.1f}° → {yaw(h,'auto'):.1f}°" for h in HULLS)
    tip = ('**One wording fix:** the short helm tip says `Q / E climb`; use `Q / E descend / climb`. '
           if any('Q / E climb' in c['helm_tip'] for c in controls) else '')
    extra = [f"{r['hull']} {r['route']} {r['direction']}" for r in dock if float(r['O_s'])>300]
    report = f"""# Sailing trial · launch to one signed revolution

{summary} The {len(select(normal))} runs excluding partial-only and watch-off took **{times(normal)} s**. Stock ships, no initial-condition edits. [Commands & method](../../Tests/SailingTrial/README.md) · [lap table](laps.csv) · [raw gate positions](gates.csv) · [order log](orders.csv) · [sources](inputs.sha256).

Seconds, favourable / adverse direction, **including** starting turns or matched waiting, decisions and setbacks. Columns are separate voyages. `Chart` and `Browse` allow 2 and 8 seconds per selection; the timer ends at 360°, not at docking.

| Hull | Chart | Browse | Direct | Zigzag | Hit: auto | Hit: off | 52% sail |
|---|---:|---:|---:|---:|---:|---:|---:|
{chr(10).join(table)}

- **Motion, not yaw.** Zero progress spinning in place; astern subtracts progress. All runs crossed four ordered quadrants, passed within {max(float(x['antipode_miss_deg']) for x in laps.values()):.1f}° of the antipode, strayed at most {max(float(x['max_off_plane_deg']) for x in laps.values()):.2f}° from the launch plane and closed within {max(float(x['closure_m']) for x in laps.values()):.2f} m. [Controls](controls.csv).
- **Wind matters; beating is optional.** Direct headwind added {span(delta)} s over tailwind. The zigzags crossed the wind {crosses('retrograde','true_tacks')} times upwind or {crosses('prograde','gybes')} times downwind. They added {span(penalty)} s versus the same-direction straight runs, never improving net progress here. No mandatory no-go angle: the current drive still pushes into wind.
- **Damage.** A rival’s lance hit the fore curtain. One-second turns, intact → hit: {turns}. Auto repaired the curtain in {repair('auto')} s and the next steering test matched intact; resuming the watch after a delay took {repair('resume')} s from impact. Over five minutes on standby: {', '.join(broken)}. [Paired steering](steering.csv).
- **Novice controls.** A 0.6 s W press latched 52% and took {times(['partial'])} s. Topping up after 12 s brought it to {times(['topup'])} s. A steering nudge or another Enter cancels the pilot, **not** the throttle: {travel(('A','Enter'))} m travelled in four seconds versus {travel(('C',))} m with C. Enter replotted the same selection. [Berths](legs.csv) reached {span(x['berth_m'] for x in legs)} m, at {span((x['berth_mps'] for x in legs),2)} m/s after one second. [Docking](dock.csv) after the lap took the total to {span(x['O_s'] for x in dock)} s. Dockings past 300 s: {", ".join(extra) or "none"}.

The field guide, Stations and F1 have the correct control directions. {tip}No shared text changed. Simulated inputs and HUD data, not a human study or a renderer test. These measurements are not a universal guarantee for other altitudes, upgrades, weather phases or damage loads; see [CircuitBalance](../CircuitBalance/report.md) for the earlier separate grid.
"""
    (work/'report.md').write_text(report,encoding='utf-8')
