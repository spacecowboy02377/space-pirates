"""Verify the trial changed presentation only, comparing both runs' recorded live outputs."""
import json
from pathlib import Path

OUT=Path(__file__).resolve().parents[2]/'Evidence/Nameplates'


def verify():
    before,after=(json.loads((OUT/(stem+'.json')).read_text('utf8')) for stem in ('actual','trial'))
    for key in ('sources','checks','snapshots','stateSHA256','actions'):
        if before[key]!=after[key]:
            raise ValueError('A/B mismatch on '+key+'. Rerun both against a stable tree.')
    if after['issues']:
        raise ValueError(after['issues'])
    projections=after['flight']
    if not all(i['separated'] and i['match'] and all(plate['correct'] for plate in i['markers']) for i in projections):
        raise ValueError('Missing, mismatched, or overlapping Flight labels')
    counts={key:sum(key in item for item in after['actions']) for key in ['order','phase']}
    phases=sorted({i['phase'] for i in projections})
    if not {'fallback','engage','accepted crew','original watch'}<=set(phases):
        raise ValueError('Not all marker transitions exercised')
    rows=[f"Actual issues: {len(before['issues'])}; isolated trial: {len(after['issues'])}.",
          f"Unchanged: {after['snapshots']} serialized world samples, {counts['order']} remote commands, {counts['phase']} selection/key/tone traces.",
          f"Identity checks: {after['checks']}; native text advances: {len(after['draws'])}; Flight projections: {len(projections)} ({phases}).",
          'Tightest recorded advances / available native width (reference pixels):']
    rows.extend(f"{key}: {op['advance']:g} / {op['width']:g}  {op['text']}" for key,op in after['tightest'].items())
    summary='\n'.join(rows)+'\n'
    (OUT/'comparison.txt').write_text(summary,encoding='utf8')
    print(summary)


if __name__=='__main__':
    verify()
