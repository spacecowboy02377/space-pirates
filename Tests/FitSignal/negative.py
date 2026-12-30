"""Ablation: a 1px trim passes the stock examples but must fail on legal wide callsigns."""
import argparse
from check import apply
from record import HUD, OUT, digest, need, record, save, snapshot


def ablate(dest):
    dest.mkdir(parents=True,exist_ok=False)
    source=snapshot('current')
    trial=apply(source,dest)
    site=b'Text(notice,22,top,303,28,12,tint,2,TextAnchor.MiddleCenter)'
    need(trial[HUD].count(site)==1,'changed ablation point')
    trial[HUD]=trial[HUD].replace(site,b'Text(notice,32,top,293,28,13,tint)')
    a=record(trial,dest/'layout','current')
    b=record(trial,dest/'matrix','current',True)
    need(not a['wrapRisks'] and b['wrapRisks'],'missing discriminatory power')
    w=next(r for r in b['wrapRisks'] if r['text']=='W'*18+' boarded Secondhand Ghost')
    need(w['advance']==358 and len(w['views'])==10 and w['lineHeight']*2>w['height'],'lost over-wide witness')
    need(snapshot('current')==source,'source changed')
    save(dest/'negative.json',dict(current=digest(source[HUD]),mutant=digest(trial[HUD]),layout=len(a['wrapRisks']),matrix=len(b['wrapRisks']),witness=w))
    print('Ablation correctly rejected:',len(b['wrapRisks']),'risks in supplemental test.')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('name');a=p.parse_args()
    need(a.name.isalnum(),'alphanumeric label required');ablate(OUT/a.name)
