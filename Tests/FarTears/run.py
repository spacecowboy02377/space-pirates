"""CPU LOD cutout parity. See README.md for evidence, fail gates and boundaries."""
import argparse
import csv
import json
import os
from pathlib import Path
import re
import sys

sys.dont_write_bytecode = True
for key in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[key] = '1'

import numpy as np
from atlas import ROOTS, measure, read_tier, register
from capture import BASELINE, DESIGNS, EVIDENCE, ROOT, capture, digest, freeze
from coverage_uv import compare

KINDS = ('glb', 'scf')


def score(key, kind, zone, levels):
    (near, a), (far, b) = levels
    c, d = a[kind][key], b[kind][key]
    left = measure(near, kind, c, zone)
    right = measure(far, kind, d, zone)
    delta = compare(left, right)
    assert compare(left, left)['iou'] > .999999 or left['area'] == 0
    delta.update(anchor_flip=c['anchor'][0] * d['anchor'][0] < 0,
                 anchor_shift=float(np.linalg.norm(np.subtract(c['anchor'], d['anchor']))),
                 no_overlap=not delta['missing'] and delta['iou'] == 0,
                 skin_loss=any(m['front'] == 0 or m['back'] == 0 for m in (left, right)))
    delta['no_through'] = not (left['through'] and right['through'])
    delta['through_majority'] = not delta['no_through'] and (left['through_port']-.5)*(right['through_port']-.5)<0
    delta['swap_fail'] = any(delta[k] for k in ('no_through','clear','panel_change','skin_loss','no_overlap'))
    delta['fail'] |= delta['swap_fail']
    row = dict(key=key, kind=kind, design=key[:2], zone=ROOTS[zone], **delta)
    for label, result, cut in (('near', left, c), ('far', right, d)):
        for field in ('panel','area','port','starboard','front','back','through','through_port'):
            row[f'{label}_{field}'] = result[field]
        for i, axis in enumerate('xyz'):
            row[f'{label}_{axis}'] = result['xyz'][i] if result['xyz'] else None
            row[f'{label}_anchor_{axis}'] = cut['anchor'][i]
    return row


def analyze(out, tape, n, only):
    rows, inventory = [], []
    for code in DESIGNS:
        hits = {h['key']:h for h in tape if h['design']==int(code)}
        if only and only not in hits:
            continue
        levels = [read_tier(out, code, tier, n) for tier in ('near','far')]
        near, far = (atlas for atlas, _ in levels)
        register(near, far)
        assert all(k.keys() == hits.keys() for _, cuts in levels for k in cuts.values())
        for name, panel in near.items():
            inventory.append(dict(design=code, name=name, root=ROOTS[panel.zone], islands=len(panel.footprint),
                                  samples=len(panel.sample), near_faces=len(panel.area), far_faces=len(far[name].area)))
        for h in hits.values():
            if only and h['key'] != only:
                continue
            for kind in KINDS:
                rows.append(score(h['key'], kind, h['hole']['zone'], levels))
        del levels, near, far
        print(f'{code}: registered {sum(i["design"]==code for i in inventory)} curtains, {1 if only else len(hits)} shots', flush=True)
    assert len(rows) == 2 * (1 if only else len(tape)), 'case not found or missing tier'
    return rows, inventory


def write_csv(path, rows):
    with path.open('w', newline='',encoding='utf-8') as f:
        writer=csv.DictWriter(f, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


def stats(rows):
    flags = ('fail','swap_fail','anchor_flip','centroid','majority','clear','opposite','panel_change',
             'missing','skin_loss','no_overlap','no_through','through_majority')
    return dict(n=len(rows), **{f:sum(r[f] for r in rows) for f in flags},
                low_iou=sum(r['iou'] < .5 for r in rows), median_iou=float(np.median([r['iou'] for r in rows])),
                p05_iou=float(np.quantile([r['iou'] for r in rows], .05)),
                max_shift=max((r['shift'] or 0 for r in rows)), max_anchor_shift=max(r['anchor_shift'] for r in rows))


def report(folder, rows, inventory, captures, n):
    tape = {h['key']:h for h in captures['tape']}
    order = sorted(rows, key=lambda r:(not r['opposite'], not r['panel_change'], not r['clear'], not r['majority'], r['iou'], r['key']))
    witness = {r['key'] for r in rows if any(r[k] for k in ('anchor_flip','centroid','majority','through_majority','swap_fail'))}
    for kind in KINDS:
        for code in DESIGNS:
            group = [r for r in rows if r['design']==code and r['kind']==kind]
            if group:
                witness.add(min(group,key=lambda r:r['iou'])['key'])
                witness.add(max(group,key=lambda r:r['shift'] or 0)['key'])
                witness.add(max(group,key=lambda r:r['anchor_shift'])['key'])
    selected = {r['key']:{'input':tape[r['key']]} for r in order if r['key'] in witness}
    for row in rows:
        if row['key'] in selected:
            selected[row['key']][row['kind']] = row
    summary = {}
    lines = ['# Static tear parity', '', f'{len(rows)//2} hits scored independently on two clients. Full tape: {len(tape)} sail hits / {captures["triggers"]} triggers. UV grid {n}, {len(inventory)} named curtains.', '',
             '|Client / hull|Hits|Anchor X flips|Centroid X flips|Majority flips|60% opposite|75% opposite|Panel swaps|No through cut|Zero overlap¹|IoU < .50|Median IoU|5th pct|Max shift m|Swap fails|All fails|',
             '|:--|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|']
    for kind in KINDS:
        for code in (*DESIGNS, 'all'):
            group = [r for r in rows if r['kind']==kind and code in (r['design'],'all')]
            if not group:
                continue
            s = summary[f'{kind}/{code}'] = stats(group)
            lines.append(f'|{kind.upper()} {code}|{s["n"]}|{s["anchor_flip"]}|{s["centroid"]}|{s["majority"]}|{s["clear"]}|{s["opposite"]}|{s["panel_change"]}|{s["no_through"]}|{s["no_overlap"]}|{s["low_iou"]}|{s["median_iou"]:.3f}|{s["p05_iou"]:.3f}|{s["max_shift"]:.3f}|{s["swap_fail"]}|{s["fail"]}|')
        print(kind.upper(),summary[f'{kind}/all'])
    lines += ['', '¹ Both cuts exist; no common removed area at registered addresses. Counts overlap. See Tests/FarTears/README.md for gate and methods.', '',
              '## Witnesses', '', '|Case|Client|Near → far|Port area near → far|Shift m|IoU|', '|:--|:--|:--|--:|--:|--:|']
    for kind in KINDS:
        for r in [r for r in order if r['kind']==kind][:6]:
            lines.append(f'|`{r["key"]}`|{kind}|{r["near_panel"]} → {r["far_panel"]}|{r["near_port"]:.1%} → {r["far_port"]:.1%}|{r["shift"] or 0:.2f}|{r["iou"]:.3f}|')
    lines += ['', '## Residual movement', '']
    for kind in KINDS:
        group = [r for r in rows if r['kind']==kind]
        least = min(group, key=lambda r:r['iou'])
        moved = max(group, key=lambda r:r['shift'] or 0)
        anchor = max(group, key=lambda r:r['anchor_shift'])
        lines.append(f'- {kind.upper()}: minimum IoU {least["iou"]:.6f} (`{least["key"]}`); largest centroid shift {moved["shift"] or 0:.4f} m (`{moved["key"]}`); largest anchor shift {anchor["anchor_shift"]:.4f} m (`{anchor["key"]}`).')
    lines += ['', '[All comparisons](coverage.csv) · [Paired inputs and witnesses](repro.json) · [Registration](curtains.csv) · [All fire commands and breaches](../hits.json) · [Input SHA-256](../sha256.json)']
    if (folder.parent/'handoff.json').exists():
        lines.append('[GLB live near → far → near uniform checks](../handoff.json)')
    if (folder.parent/'native-handoff.json').exists():
        lines.append('[SCF2 live near → far → near index and repair checks](../native-handoff.json)')
    if folder.exists():
        assert json.loads((folder/'summary.json').read_bytes()) == summary, 'replay differs; keep the prior evidence'
        print('Matches recorded summary; no files overwritten.')
        return
    folder.mkdir()
    write_csv(folder / 'coverage.csv', rows)
    write_csv(folder / 'curtains.csv', inventory)
    (folder/'repro.json').write_text(json.dumps(selected,indent=2,allow_nan=False))
    (folder/'report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    (folder/'summary.json').write_text(json.dumps(summary,indent=2,allow_nan=False))


def main():
    p=argparse.ArgumentParser(description=__doc__)
    mode=p.add_mutually_exclusive_group(required=True)
    mode.add_argument('--name', help='fresh evidence name; freeze current sources')
    mode.add_argument('--replay', help='rescore captured CPU buffers, with no build or model reads')
    p.add_argument('--stage', type=Path, help='stage root or Flight folder, GLB assets only')
    p.add_argument('--grid', type=int, default=240, choices=[192,240,320,384,480,720])
    p.add_argument('--case', help='single hit key; inspect without writing a report')
    p.add_argument('--gate', choices=('coverage','swap'), default='coverage', help='swap omits the additional 0.50 IoU gate')
    args=p.parse_args()
    name=args.name or args.replay
    if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_-]*',name) or not __debug__:
        p.error('Use a simple run name and normal Python, not -O')
    out=EVIDENCE/name
    if name == 'checked':
        if not args.replay or not (BASELINE/f'grid-{args.grid}/summary.json').is_file():
            p.error('checked is a read-only reference: replay its recorded 240 or 480 grid')
        out=BASELINE
    if args.name:
        glbs=(ROOT/'Art/Shipyard/Web', ROOT/'Art/ShipLOD/Web')
        if args.stage:
            stage=(ROOT/args.stage).resolve()
            if not stage.is_relative_to(ROOT):
                p.error('Stage must belong to the game')
            folder=stage/'hull' if stage.name=='Flight' else stage/'Flight/hull'
            glbs=(folder,folder/'lod')
        freeze(out)
        capture(out,glbs)
    elif args.stage:
        p.error('Cannot select new assets for a replay')
    manifest=json.loads((out/'sha256.json').read_bytes())
    for path in out.glob('*.json'):
        expected=manifest.get(path.relative_to(ROOT).as_posix())
        if expected and expected != digest(path):
            raise RuntimeError(f'Capture modified: {path}')
    data=json.loads((out/'hits.json').read_bytes())
    assert len({h['key'] for h in data['tape']})==len(data['tape'])
    rows, inventory=analyze(out,data['tape'],args.grid,args.case)
    if args.case:
        print(json.dumps({'input':next(h for h in data['tape'] if h['key']==args.case), 'results':rows},indent=2))
    else:
        report(out/f'grid-{args.grid}', rows, inventory, data, args.grid)
    flag='fail' if args.gate=='coverage' else 'swap_fail'
    return int(any(r[flag] for r in rows))


if __name__=='__main__':
    raise SystemExit(main())
