"""Cross-check raw XYZ gates and matrix coverage before publishing the compact proof."""
import csv
from itertools import product
from math import atan2, degrees, dist, hypot, remainder
from statistics import fmean

HULLS = ('02', '05', '10', '24')
POLES = ('+X', '-X', '+Z', '-Z', 'incl', 'revIncl')
GUNS = ('Cannon', 'Missile', 'Bullet', 'Laser')


def inventory(rows, keys, expected):
    ids = [tuple(r[k] for k in keys.split()) for r in rows]
    assert len(set(ids)) == len(ids) and set(ids) == set(expected), keys


def gates(r):
    def vec(k):
        return tuple(map(float, r[k].split()))

    def dot(a, b):
        return sum(x*y for x, y in zip(a, b))

    start, pole = vec('origin'), vec('normal')
    assert abs(dist(start, vec('finish'))-float(r['closure_m'])) < .002
    if r.get('status', 'lap') != 'lap':
        assert float(r['net_deg']) < 360 and min(float(r['air_min']), float(r['hull_min'])) == 0
        return
    assert 3600 <= int(r['elapsed_fr']) <= 9000 and abs(int(r['elapsed_fr'])/30-float(r['seconds'])) < .001
    a, b, c = pole
    x, y, z = start
    forward = b*z-c*y, c*x-a*z, a*y-b*x
    for n, key in enumerate(('q1', 'q2', 'q3', 'finish'), 1):
        p = vec(key)
        angle = degrees(atan2(dot(p, forward)/hypot(*forward), dot(p, start)/hypot(*start)))
        assert -.005 < remainder(angle-90*n, 360) < .25, (r, key, angle)


def span(values):
    v = list(map(float, values))
    return f'{min(v):.2f}-{max(v):.2f}'


def audit(out):
    def rows(name):
        with (out / (name+'.csv')).open(encoding='utf-8', newline='') as f:
            return list(csv.DictReader(f))

    laps, chart, curves, shots, repairs, proximity = map(rows, ('laps','chart','curves','shots','curtains','range'))
    routes = dict.fromkeys(('free','raid','guard','crew'), POLES)
    routes.update(dict.fromkeys(('low','high','fight','dive','jink'), POLES[:2]), ferry=('+Y','-Y'))
    inventory(laps, 'hull route pole', ((d,m,p) for d in HULLS for m,ps in routes.items() for p in ps))
    inventory(chart, 'hull pole', product(HULLS, POLES[:2]))
    for r in laps+chart:
        gates(r)
    for d in HULLS:
        plus, minus = (next(r for r in laps if r['hull']==d and r['route']=='free' and r['pole']==p) for p in POLES[:2])
        assert float(plus['wind_dot']) > .5 and float(minus['wind_dot']) < -.5
        assert int(plus['elapsed_fr']) < int(minus['elapsed_fr'])-int(minus['helm_fr'])
    assert all(int(r['rounds']) > 0 for r in laps if r['route']=='crew')
    lines = ['Signed laps, simulated seconds (DNFs excluded from times):']
    for m in ('free','ferry','low','high','chart','raid','guard','fight','crew','dive','jink'):
        runs = chart if m=='chart' else [r for r in laps if r['route']==m]
        ok = [r for r in runs if r.get('status','lap')=='lap']
        dnfs = ' '.join(r['hull']+r['pole']+':'+r['status'] for r in runs if r not in ok)
        lines.append(f"  {m:6} {len(ok):2}/{len(runs):2}  {span(r['seconds'] for r in ok)} s  {dnfs}".rstrip())
    lines.append('Cold starts by design (Free sail / Raid with crew fire), seconds:')
    for d in HULLS:
        times = [span(r['seconds'] for r in laps if r['hull']==d and r['route']==m) for m in ('free','crew')]
        lines.append(f"  {d}: {' / '.join(times)}")

    inventory(curves, 'hull weapon frame', product(HULLS, GUNS, ('3570','5670')))
    inventory(repairs, 'hull curtain state', product(HULLS, ('ForeSail','AftSail'), ('intact','held','watch','patch')))
    staged = [r for r in shots if r['test'] in ('axial','cross')]
    close = [r for r in shots if r not in staged]
    rounds = ('cannon','missile','repeater','laser')
    inventory(staged, 'hull weapon test frame range_m',
              product(HULLS, rounds, ('axial','cross'), ('3570','5670'), ('65.000','420.000')))
    inventory(close, 'hull weapon test', [*product(HULLS, rounds, ('stern','bow','rear')),
                                           *product(HULLS, ('repeater',), ('lookout',))])
    assert all(float(r['loss'])>0 for r in shots if float(r['range_m'])<100)
    inventory(proximity, 'hull weapon moving marked nominal_m',
              product(HULLS, GUNS, ('True','False'), ('True','False'), ('65','150','300','350','400','450')))
    # Keep paired totals rather than the full 24,576-shot zone ledger.
    assert all(len(r['seed_order_zones'])==int(r['n'])==64 and
               sum(z!='-' for z in r['seed_order_zones'])==int(r['hits']) for r in proximity)
    lines.append('Signed metres (-X / +X gust): at 300 m, same +Z bore; at 20 m, bend from default launch line on a 65 m stern shot; unmarked crossing hits at 65 / 450 m:')
    with (out / 'range.csv').open('w', newline='', encoding='utf-8') as f:
        writer = csv.writer(f)
        writer.writerow(['weapon','moving','marked','n_each','hits65','hits450','near_only','far_only','loss_per_hit'])
        for gun in GUNS:
            group = [r for r in proximity if r['weapon']==gun]
            loss, = {float(r['loss_per_hit']) for r in group if r['loss_per_hit']}
            for moving, marked in product(('True','False'), repeat=2):
                pair = [r for r in group if (r['moving'],r['marked'])==(moving,marked)]
                def series(m):
                    return [z!='-' for r in sorted(pair, key=lambda r:r['hull']) if r['nominal_m']==m for z in r['seed_order_zones']]
                near, far = series('65'), series('450')
                assert len(near)==len(far)==256
                writer.writerow([gun,moving,marked,len(near),sum(near),sum(far),sum(a and not b for a,b in zip(near,far)),
                                 sum(b and not a for a,b in zip(near,far)),loss])
                if moving=='True' and marked=='False':
                    bend = [fmean(float(r['x_at_300_m']) for r in curves if r['weapon']==gun and r['frame']==t) for t in ('3570','5670')]
                    kind = rounds[GUNS.index(gun)]
                    stern = [r for r in staged if r['weapon']==kind and r['test']=='cross' and r['range_m']=='65.000']
                    close_bend = [fmean(float(r['bend20_m']) for r in stern if r['frame']==t) for t in ('3570','5670')]
                    assert bend[0]<0<bend[1] and close_bend[0]<0<close_bend[1] and sum(near)>sum(far)
                    assert all(r['zone']=='Stern' for r in stern)
                    lines.append(f'  {gun:7} {bend[0]:+.2f} / {bend[1]:+.2f} m; {close_bend[0]:+.3f} / {close_bend[1]:+.3f} m; {sum(near)} / {sum(far)} hits of {len(near)} each')
    axial = [abs(float(r['bend20_m'])) for r in shots if r['test']=='axial']
    blocked = sum(r['test']=='rear' for r in close)
    lines.append(f"{len(close)} stock-spawn close hits, aim range {span(r['range_m'] for r in close)} m; {blocked} dead-astern denials before rear-quarter hits.")
    lines.append(f"Axial launch controls against/with the gust: max |bend at 20 m| {max(axial):.5f} m. Changing weather remains live.")
    delays, turns, speed = [], [], []
    for d,zone in product(HULLS, ('ForeSail','AftSail')):
        p = {r['state']:r for r in repairs if r['hull']==d and r['curtain']==zone}
        held, clean = p['held'], p['intact']
        delays.append((int(held['lap_fr'])-int(clean['lap_fr']))/30)
        turns.append(100*(1-float(held['turn_deg'])/float(clean['turn_deg'])))
        speed.append(100*(1-float(held['sixth_mps'])/float(clean['sixth_mps'])))
    fixed = [r for r in repairs if r['state'] in ('patch','watch')]
    duration = span((int(r['sealed_fr'])-int(r['hit_fr']))/30 for r in fixed)
    lines.append(f'One cannon tear: {span(speed)}% less speed in second 6; {fmean(turns):.2f}% less yaw; +{span(delays)} s per lap.')
    lines.append(f'{len(fixed)} repairs, impact to seal {duration} s including approach. All retraced intact XYZ each tick.')
    return '\n'.join(lines)+'\n'
