"""Strict optical outline contract for the controlled binary orthographic masks."""
from base import check
import json,sys

def compare(out):
    d=json.loads((out/'render.json').read_text())
    assert not d['errors'] and d['branch']=='trial'
    cases=[x for row in d['rows'].values() for x in row['coverage']]
    assert len(d['rows'])==4 and len(cases)==108 and min(x['pixels'] for x in cases)>40000
    result={k:sum(c[k] for c in cases) for k in ('pixels','gained','lost','rows')}
    print('108 isolated iron + shell comparisons at 20 mm/px:',result,flush=True)
    assert not (result['gained'] or result['lost'] or result['rows']),'Projected hull outline changed'
    return result

if __name__=='__main__':compare(check(sys.argv[1])/(sys.argv[2] if len(sys.argv)>2 else 'masks'))
