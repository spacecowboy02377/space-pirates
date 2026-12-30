"""Bound unobserved decimal IDs and mixed ASCII callsigns using the measured styles."""
import argparse
from functools import cache
from itertools import product
from string import ascii_letters, digits

from record import OUT, load, need, save
from verify import face, measure

ALLOWED=ascii_letters+digits+' -_'


def cells(text):
    return sum(1+(c in 'DHMNQWmw') for c in text)


@cache
def advances(name, size, chars):
    f=face(name,size)
    table={c:f.getlength(c) for c in chars}
    need(all(f.getlength(a+b)<=table[a]+table[b] for a,b in product(chars,repeat=2)),'positive pair spacing: '+name)
    return table


def witness(text, a, upper):
    m=measure(a['font'],a['size'],text,a['width'],a['height'],a['anchor'])
    need(m['bounded']<=upper<=a['width'] and m['fits'] and m['inkOutside']==0 and len(m['lines'])==1, 'limit failed: '+text)
    return {'text':text,'font':a['font'],'size':a['size'],'upper':upper,'width':a['width'],'unused':a['width']-upper}


def roles(samples):
    cases={}
    for x in samples:
        if x['kind']!='role':continue
        n,suffix=x['text'][1:].split(' ',1)
        a=x['after'];f=face(a['font'],a['size'])
        table=advances(a['font'],a['size'],'#'+digits+' ')
        # Include every digit even at the first position, which over-bounds 10-digit positive int IDs.
        c=max(digits,key=table.get)
        text='#'+c*len(n)+' '+suffix
        upper=sum(f.getlength(ch) for ch in text)
        key=suffix,len(n)
        case=witness(text,a,upper)
        need(cases.setdefault(key,case)==case,'digit-dependent style')
    need(len(cases)==540,'incomplete room/rank/ID-length cross product')
    return {'classes':len(cases),'worst':min(cases.values(),key=lambda v:v['unused'])}


def boarding(samples):
    styles={};hulls=set()
    for x in samples:
        if x['kind']!='rail' or ' boarded ' not in x['text']:continue
        actor,hull=x['text'].rsplit(' boarded ',1)
        if not all(c in ALLOWED for c in actor):continue
        a=x['after'];hulls.add(hull);compact=cells(x['text'])>33
        need(a['size']==(12 if compact else 14),'unexpected rail style')
        styles[compact]=a
    need(len(hulls)==4 and len(styles)==2,'incomplete rail cross product')
    results=[]
    for compact,a in styles.items():
        t=advances(a['font'],a['size'],ALLOWED)
        # For each exact display cost, retain the widest prefix of each length.
        prefixes={0:(0,'')};cases={}
        for length in range(1,19):
            nexts={}
            for cost,(width,word) in prefixes.items():
                for c in ALLOWED:
                    k=cost+cells(c)
                    nexts[k]=max(nexts.get(k,(-1,'')),(width+t[c],word+c))
            prefixes=nexts
            for hull in sorted(hulls):
                suffix=' boarded '+hull
                for cost,(width,word) in prefixes.items():
                    if (cost+cells(suffix)>33)!=compact:continue
                    upper=width+sum(t[c] for c in suffix)
                    cases[hull,length,cost]=witness(word+suffix,a,upper)
        results.append({'classes':len(cases),'worst':min(cases.values(),key=lambda v:v['unused'])})
    return results


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('report');p.add_argument('name');args=p.parse_args()
    need(args.report.isalnum() and args.name.isalnum(),'alphanumeric arguments only')
    dest=OUT/(args.name+'.json');need(not dest.exists(),'choose a fresh filename')
    out={}
    for mode in ('matrix','segoe','arial'):
        samples=load(OUT/args.report/(mode+'.json'))
        out[mode]={'role':roles(samples),'boarding':boarding(samples)}
        print(mode,out[mode])
    save(dest,out)
