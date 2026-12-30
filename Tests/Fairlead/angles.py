"""Independent held-out sample of deliberately aimed lances, not normal fire.

Keep bow aim points, camera angles and simulation identical between models. The
Flight-04 control comes from the immutable pre-refit archive, not from a working
file or a different set of shots. No edits to the contact or shot model.
"""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import tempfile
import zipfile

from bench import ROOT, EVIDENCE, ARCHIVE, TARGET
from probe import models, bounds, read, audit, inputs, np
import traces

BIRD = 'Art/Heraldry/10/10.glb'
ORIGINAL = '90af0fe8dcccf8ebff9ae2f147a8cdfeb98644a15f7724835b3888d7b2f55ec1'
COLS, ROWS = 64, 48
SIDES = (0, -38, 38)
MAIN = """    static void Main(string[] args) {
        foreach(int side in new[]{0,-38,38})
            for(int i=0; i<64; i++) for(int j=0; j<48; j++) {
                var goal=new V(-5+(i+.5f)*10/64,(j+.5f)*7.5f/48,19);
                Fire(10,"grid",new V(side,0,110),Room.Helm,-1,4,Area.Bow,goal);
            }
    }
}
"""


def shots():
    src = (ROOT/'Tests/CrestSafety/Trace.cs').read_text(encoding='utf-8')
    marker = '    static void Main('
    assert src.count(marker)==1
    with tempfile.TemporaryDirectory(dir=EVIDENCE) as name:
        work = Path(name)
        (work/'Trace.cs').write_text(src[:src.index(marker)]+MAIN, encoding='utf-8')
        old = traces.HERE, traces.EVIDENCE
        try:
            traces.HERE = traces.EVIDENCE = work
            return traces.traces()
        finally:
            traces.HERE, traces.EVIDENCE = old


def compare(rows, old, new, hull):
    count = Counter()
    changes = []
    assert len(rows)==COLS*ROWS and len({tuple(r['goal']) for r in rows})==len(rows)
    for index,r in enumerate(rows):
        assert r['design']==10 and r['kind']==4 and r['label']=='grid'
        i,j = divmod(index, ROWS)
        np.testing.assert_allclose(r['goal'],[-5+(i+.5)*10/COLS,(j+.5)*7.5/ROWS,19],atol=1e-6)
        assert r['receipt']==('impact' if r['hit'] else 'miss')
        count[r['receipt']] += 1
        path = np.array(r['rival'])
        a,b = audit.first(old,path),audit.first(new,path)
        if not (a or b):
            continue
        base = audit.first(hull,path)
        count['both' if a and b else 'prior_only' if a else 'refit_only'] += 1
        def classification(prefix, touch):
            if not touch:
                return 'clear'
            count[prefix+'_contacts'] += 1
            if base and touch['metre']>=base['metre']:
                return 'behind'
            count[prefix+'_first'] += 1
            if r['hit']:
                return 'first_hit'
            count[prefix+'_first_without_wound'] += 1
            return 'first_miss'
        pair = (classification('prior', a),classification('refit', b))
        if pair[0]!=pair[1]:
            changes.append([i,j,*pair])
    assert count['impact']+count['miss']==COLS*ROWS
    return dict(counts=dict(sorted(count.items())),changed_cells=changes)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--bench', action='store_true')
    ap.add_argument('--save', action='store_true', help='create Evidence/Fairlead/angles-refit.json once')
    args = ap.parse_args()
    with zipfile.ZipFile(ARCHIVE) as z:
        assert hashlib.sha256(z.read(BIRD)).hexdigest()==ORIGINAL
        old = read(zipfile.Path(z,BIRD))
    candidate = (TARGET if args.bench else ROOT)/BIRD
    new = read(candidate)
    hull = bounds(models.Surface(models.load('10').values()))
    sig = inputs()
    cases = shots()
    assert sig==inputs() and len(cases)==COLS*ROWS*len(SIDES)
    digest = hashlib.sha256(json.dumps(cases,separators=(',',':'),allow_nan=False).encode()).hexdigest()
    report = dict(control_sha256=ORIGINAL,refit_sha256=hashlib.sha256(candidate.read_bytes()).hexdigest(),
                  shots_sha256=digest,samples=len(cases),inputs=sig,stations={},total={})
    aggregate = Counter()
    for k,side in enumerate(SIDES):
        result = compare(cases[k*ROWS*COLS:(k+1)*ROWS*COLS],old,new,hull)
        print('offset',side,result['counts'],flush=True)
        report['stations'][str(side)] = result
        aggregate.update(result['counts'])
    report['total'] = dict(sorted(aggregate.items()))
    print('total',report['total'],digest,flush=True)
    for field in ('contacts','first','first_without_wound'):
        assert aggregate['refit_'+field] <= aggregate['prior_'+field], 'lost dense bow clearance: '+field
    out = EVIDENCE/'angles-refit.json'
    if args.save:
        with out.open('x',encoding='utf-8',newline='\n') as f:
            json.dump(report,f,sort_keys=True,separators=(',',':'),allow_nan=False)
            f.write('\n')
    elif out.is_file() and report['refit_sha256']!=ORIGINAL:
        assert json.loads(out.read_bytes())==report,'held-out results changed'
        print('Replayed every archived comparison.')


if __name__=='__main__':
    main()
