"""Compact proof alongside complete HUD samples. Re-score recorded traces without recompiling."""
from csv import writer
from hashlib import sha256
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from freeze import OUT
from oracle import audit, require, titles

HERE=Path(__file__).resolve().parent


def digest(data):
    return sha256(data).hexdigest()


def manifest(inputs):
    paths=sorted(p for p in HERE.iterdir() if p.suffix in {'.py','.cs','.mjs'})
    return {'input': {name:digest(data) for name,data in sorted(inputs.items())},
            'replay': {p.name:digest(p.read_bytes()) for p in paths}}


def trace(result):
    return (json.dumps(result,sort_keys=True,ensure_ascii=False,separators=(',',':'))+'\n').encode('utf8')


def table(result):
    rows=StringIO()
    w=writer(rows,delimiter='\t',lineterminator='\n')
    w.writerow(['sample','age','host','seen','actor','host post','seen post','expected','ticks left','primary','secondary','Unity','Flight',
                'notice','Unity notice visible','Flight toast','command','want','verdict','host message','failed checks'])
    for f in result['frames']:
        a,s,u,r=f['authority'],f['snapshot'],f['presenter'],f['actual']
        observed=''
        if r:
            if r['hp']:observed=f"{r['eventKind']} -{r['hp']} HP"
            elif r['kind']>=0:observed=f"round {r['kind']}; -{r['ammo']} ammo"
            elif r['denied'] or r['message']:observed='refused'
            elif r['orders']:observed=','.join(r['orders'])
            else:observed='no dispatch'
        notice=s['Notice']
        w.writerow([f['id'],f['age'],f['tick'],s['frame'],a['who'],a['room']+':'+str(a['slot']),s['room']+':'+str(s['slot']),
                    f['expect'],f['remaining'],u['primary'],u['secondary'],*titles(f).values(),notice,notice if notice in f['native']['lines'] else '',
                    f['web']['text'].get('toast',''),f['action'],f['outcome'],observed,r['message'] if r else '',','.join(f['failed'])])
    return rows.getvalue().encode('utf8')


def publish(result,stem,hashes):
    raw=trace(result);tsv=table(result)
    require(len(hashes)==2 and all(value==digest(raw) for value in hashes),'non-repeatable observations')
    proof=dict(sha256=hashes,table=digest(tsv),summary=result['summary'],cadence=result['cadence'],
               readoutDifferences=result['readoutDifferences'],runtime=result['runtime'],sdk=result['sdk'],node=result['node'])
    with TemporaryDirectory(dir=OUT,prefix='publish-') as tmp:
        for ext,data in [('json',raw),('tsv',tsv),('proof.json',(json.dumps(proof,indent=2)+'\n').encode())]:
            filename=f'{stem}.{ext}'
            f=Path(tmp)/filename
            f.write_bytes(data)
            f.replace(OUT/filename)


def verify(stem,inputs):
    proof=json.loads((OUT/f'{stem}.proof.json').read_bytes())
    raw=(OUT/f'{stem}.json').read_bytes();tsv=(OUT/f'{stem}.tsv').read_bytes()
    require(proof['sha256']==[digest(raw)]*2 and proof['table']==digest(tsv),'digest mismatch')
    result=json.loads(raw)
    require(result['files']==manifest(inputs),'inputs or harness have changed; replay again')
    require(table(result)==tsv,'table is not the recorded trace')
    require(trace(audit(result))==raw and all(proof[k]==result[k] for k in ('summary','cadence','runtime','sdk','node','readoutDifferences')),'recomputed verdicts differ')
    return result
