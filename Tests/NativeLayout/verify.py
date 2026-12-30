"""Stream both A/B traces; compare input, order, controls, label retention and edge cues."""
from collections import Counter, defaultdict
import gzip
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / 'Evidence/NativeLayout'


def require(condition, reason):
    if not condition:
        raise AssertionError(reason)


def report(stem):
    s = json.loads((ROOT / f'{stem}.json').read_text('utf-8'))
    require(s['centres'] == s['hiddenCentres'] == sum(s['actions'].values()), 'incomplete centre probes')
    require({f'tab:{i}' for i in range(9)} <= s['actions'].keys(), 'missing panel / log link')
    require({'next','course','relaunch','primary','secondary','repair','mine','board','quest:1','execute','accept'} <= s['actions'].keys(),
            'missing danger / trade / command coverage')
    return s


def rows(stem):
    with gzip.open(ROOT / f'{stem}.draws.jsonl.gz', 'rt', encoding='utf-8') as data:
        yield from map(json.loads, data)


def check_ops(a, b):
    key = a['id']
    ops, trial = a.pop('ops'), b.pop('ops')
    require({k:v for k,v in a.items() if k!='problems'} == {k:v for k,v in b.items() if k!='problems'}, key + ': changed input')
    for op, other in zip(ops, trial, strict=True):
        if op == other:
            continue
        require(op['owner'] in ('Tag','Marker'), key + ': non-projection changed: ' + str(op))
        require(all(op.get(k)==other.get(k) for k in ('kind','owner','text','font','size','anchor','scroll')), key + ': changed label')
        require(op['rect'][2:] == other['rect'][2:], key + ': resized marker')
        if op['kind']=='fill' and min(op['rect'][2:])<=2 and op['owner']=='Tag':
            require(other['rgba'] != op['rgba'], key + ': displaced precision cross still looks on-target')
        else:
            require(op['rgba']==other['rgba'], key + ': changed tint')
        if op.get('text')=='◇':
            mid=int(a['view'].split('x')[0])/(2*a['scale'])
            require((op['rect'][0]+20-mid)*(other['rect'][0]+20-mid)>=-.01, key + ': changed target side')
            require(a['room'] not in ('Gun','Lookout'), key + ': moved a precision sight')
    return ops


def measure_coverage(ops, key, hits, worst):
    # Count each button once per repaint, not twice for the plaque + its label.
    for i, op in enumerate(ops):
        if op['kind'] != 'button' or 'visible' in op:
            continue
        x,y,w,h = op['rect']
        for later in ops[i+1:]:
            if later['kind'] != 'fill' or later['rgba'][3] < .7:
                continue
            l,t,d,e = later.get('visible', later['rect'])
            dx,dy = min(x+w,l+d)-max(x,l), min(y+h,t+e)-max(y,t)
            if min(dx,dy) <= .01:
                continue
            hits[op['key']].add(key)
            pct = 100*dx*dy/(w*h)
            if pct>worst.get('percent',0):
                worst.update(percent=pct, id=key, key=op['key'], bounds=op['rect'], fill=later['rect'])


def compare():
    a, b = report('actual'), report('control')
    for field in ('sources','scenes','frames','panels','views','actions','centres','trayRows','buttons'):
        require(a[field]==b[field], 'unmatched '+field)
    for name, digest in a['compiledHud'].items():
        require(digest==a['sources']['Unity/Assets/Scripts/Client/'+name], 'non-canonical baseline')
    groups=defaultdict(Counter); problems=Counter(); seen=set(); activities=set(); panels=set(); hits=defaultdict(set); worst={}
    for x,y in zip(rows('actual'),rows('control'),strict=True):
        key=x['id'];require(key not in seen,key+': duplicate');seen.add(key)
        panels.add(x['panel']);activities.add(x['activity'])
        ops=check_ops(x,y);problems.update(x['problems'])
        if 'paint-over-button' in x['problems']:
            measure_coverage(ops,key,hits,worst)
        warning=x['warning'].split(' • ')[0].split(' · ')[0] or 'No warning'
        group=groups[warning]
        group['total']+=1; group['actual']+=int(bool(x['problems']));group['control']+=int(bool(y['problems']))
        group['covered']+=int('paint-over-button' in x['problems'])
        require(not y['problems'], key+': '+str(y['problems']))
    require(len(seen)==a['frames']>0 and dict(problems)==a['problems'], 'missing or mismatched captures')
    require(panels >= set(range(9)), 'missing panel')
    require(any(k.startswith('Extract') for k in activities) and any(k.startswith('Deploying') for k in activities), 'missing activities')
    require(hits.keys()>={'course','next'} and len(set().union(*hits.values()))==problems['paint-over-button'], 'missing button witnesses')
    require(not b['problems'] and b['failedFrames']==0, 'control still has failures')
    lines=['# Native HUD · managed draw-call comparison','',
           f"{a['scenes']} scenarios × {len(a['views'])} sizes plus scroll positions: **{a['frames']}** paired repaints. "
           f"Flagged: **{a['failedFrames']} → {b['failedFrames']}**. No changes to button geometry, command routing, non-projected draws or label text.", '',
           f"{a['centres']} visible centre probes and {a['hiddenCentres']} F2-hidden probes per side; {a['trayRows']} action rows checked across the viewport matrix. "
           'CPU geometry, not a Unity render or actual input dispatch. Counts are test observations, not gameplay rates.','',
           '## Earlier button, later paint','',
           ', '.join(f'`{k}`: {len(v)}' for k,v in sorted(hits.items()))+' repaints. Hit rectangles still route. ',
           f"Worst single fill: {worst['percent']:.1f}% of `{worst['key']}` in `{worst['id']}`. "
           f"Button `{worst['bounds']}`, overdraw `{worst['fill']}` [x,y,w,h] in logical units.",'',
           '## Failures per category (not mutually exclusive)','', '| Contract | Current | Trial |','|---|---:|---:|']
    for name,n in sorted(problems.items()):lines.append(f'| {name} | {n} | 0 |')
    lines+=['','## Panels','','| Panel | Repaints | Current flagged | Trial flagged |','|---|---:|---:|---:|']
    for name,n in a['panels'].items():lines.append(f"| {name} | {n} | {a['byPanel'].get(name,0)} | 0 |")
    lines+=['','## Viewports','','| Size | Repaints | Current flagged | Trial flagged | Smallest button side (px) | Smallest requested font (scaled px) |','|---|---:|---:|---:|---:|---:|']
    for name,n in a['views'].items():lines.append(f"| {name} | {n} | {a['byView'].get(name,0)} | 0 | {a['minButtonPx'][name]:.1f} | {a['minFontPx'][name]:.1f} |")
    lines+=['','## Warning families','','| State | Repaints | Current flagged | Button overpaint | Trial flagged |','|---|---:|---:|---:|---:|']
    for name,c in sorted(groups.items()):lines.append(f"| {name} | {c['total']} | {c['actual']} | {c['covered']} | {c['control']} |")
    lines+=['','`actual.json` and `control.json` contain input SHA-256s, per-routing-key counts and first witnesses. `control.patch` is the experimental diff only; nothing was applied.','']
    (ROOT/'comparison.md').write_text('\n'.join(lines),encoding='utf-8')
    print(f"Matched {len(seen)} repaints: {a['failedFrames']} -> {b['failedFrames']} flagged, all labels/actions preserved.")


if __name__ == '__main__':
    compare()
