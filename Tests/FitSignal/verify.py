"""Check paired traces: preserve controls, wording, backplates, inputs and colours exactly."""
import argparse
from collections import Counter
from functools import cache
import gzip
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, __version__

from record import HERE, HUD, OUT, VERSIONS, digest, layout_gates, load, need, save

FONTS={'Consolas':'consola.ttf','Bahnschrift':'bahnschrift.ttf','Georgia':'georgia.ttf',
       'Courier New':'cour.ttf','Segoe UI':'segoeui.ttf','Arial':'arial.ttf'}


@cache
def face(name, size):
    return ImageFont.truetype(FONTS[name],size)


def target(op):
    if op['kind']!='text' or op['owner']!='Sail':return None
    x,y,w,h=op['rect']
    if [x,y,w,h]==[39,68,280,24]:return 'role'
    if (x,w) in ((32,293),(22,303)) and y in (240,269,298,327) and h==28:return 'rail'
    return None


def rows(d):
    with gzip.open(d/'actual.draws.jsonl.gz','rt',encoding='utf-8') as src:
        yield from map(json.loads,src)


@cache
def measure(font,size,text,width,height,anchor='MiddleLeft'):
    f=face(font,size)
    def advance(s):
        # Bound the missing-box width for CJK, never treat tofu as glyph coverage.
        return max(f.getlength(s),sum(max(f.getlength(c),size if ord(c)>0x2fff else 0) for c in s))
    parts=text.split(' ')
    lines=[parts[0]]
    for word in parts[1:]:
        trial=lines[-1]+' '+word
        if advance(trial)>width and word:
            lines[-1]=lines[-1].rstrip();lines.append(word)
        else:lines[-1]=trial
    line=f.font.height
    widths=[advance(t) for t in lines]
    heights=len(lines)*line
    # Record actual monochrome ink in a padded mask *before* cropping. Nominal
    # line pitch is not the same as the ink bbox or the OS/Unity line spacing.
    mask,box=raster(font,size,width,height,lines,anchor)
    x,y,r,b=box
    ink=mask.getbbox()
    pixels=lambda im:sum(im.histogram()[1:])
    vertical=pixels(mask)-pixels(mask.crop((0,y,mask.width,b)))
    return dict(font=font,size=size,width=width,height=height,anchor=anchor,advance=f.getlength(text),bounded=advance(text),lineHeight=line,
                lines=lines,widths=widths,heightUsed=heights,fits=max(widths)<=width and heights<=height,
                ink=[ink[0]-x,ink[1]-y,ink[2]-x,ink[3]-y],verticalInkOutside=vertical,
                inkOutside=pixels(mask)-pixels(mask.crop(box)))


def raster(font,size,width,height,lines,anchor):
    f=face(font,size);pitch=f.font.height
    pad=48
    mask=Image.new('L',(width+2*pad,height+2*pad))
    pen=ImageDraw.Draw(mask)
    a,d=f.getmetrics()
    baseline=pad+(height-(len(lines)-1)*pitch+a-d)//2
    need(anchor in ('MiddleCenter','MiddleLeft'),'unknown anchor')
    for j,line in enumerate(lines):
        offset=(width-int(f.getlength(line)))//2 if anchor=='MiddleCenter' else 0
        pen.text((pad+offset,baseline+j*pitch),line,fill=255,font=f,anchor='ls')
    return mask,(pad,pad,pad+width,pad+height)


def bounds(record,op):
    k=record['scale']/op['drawScale']
    return tuple(round(v*k,2) for v in op['rect'][2:])


def check_sources(d, suffix):
    meta=load(d/'inputs.json')
    need(meta['patch']==digest((HERE/'CanvasHud.patch').read_bytes()),'patch hash mismatch')
    runs=[]
    for side,key in [('before','hud'),('after','trial')]:
        sub=d/(side+suffix);s=load(sub/'actual.json');fit=load(sub/'typefit.json')
        need(s['centres']==s['hiddenCentres'] and not s['problems'],'interaction failure')
        need(meta[key]==s['sources'][HUD.as_posix()]==s['compiledHud']['CanvasHud.cs'],'wrong HUD')
        need(s['frames']==fit['frames'] and digest((sub/'actual.draws.jsonl.gz').read_bytes())==fit['traceSHA256'],'trace mismatch')
        need(fit['pillow']==__version__ and all(digest(Path(face(n,14).path).read_bytes())==h for n,h in fit['fontSHA256'].items()),'metrics drift')
        need(bool(fit['wrapRisks'])==(side=='before'),'lost negative control or passing candidate')
        if not suffix:
            layout_gates(s,fit,d.name,(sub/'run.txt').read_text('utf-8'))
        for k in ('sources','compiledHud'):s[k].pop(HUD.as_posix() if k=='sources' else 'CanvasHud.cs')
        runs.append((s,fit))
    (a,fa),(b,fb)=runs
    need(a==b,'changed counts, probes, actions, minima, coverage or non-HUD sources')
    need(fa['labels']==fb['labels'] and fa['fontSHA256']==fb['fontSHA256'],'changed label or font inventory')
    return a,fa,fb


def compare(d,suffix):
    a,fa,fb=check_sources(d,suffix)
    seen=set();views=set();panels=set();activities=set();counts=Counter();labels=Counter();samples={};risks=Counter();changes=Counter();slots=set()
    for left,right in zip(rows(d/('before'+suffix)),rows(d/('after'+suffix)),strict=True):
        key=left['id'];need(key not in seen,'duplicate '+key);seen.add(key);views.add(left['view'])
        ops=left.pop('ops');trial=right.pop('ops')
        need(left==right and not left.get('problems'),key+': changed input, action, flag or scroll')
        if suffix:
            counts['visible']+=len(left['hits']);slots.add(left['slot'])
        else:
            panels.add(left['panel']);activities.add(left['activity'])
            if d.name=='current' and left['scenario']=='fire-limit-denied':
                need(left['Toast']=='Fire limit • wait for a shot to clear' and any(o.get('text')==left['Toast'] for o in ops),'lost current fire-limit refusal')
                counts['fireRefusal']+=1
        for index,(x,y) in enumerate(zip(ops,trial,strict=True)):
            counts['ops']+=1
            if x['kind']=='button':
                counts['buttons']+=1
                if 'visible' not in x:counts['visible']+=1
            cls=target(x)
            if x!=y:
                need(cls and cls==target(y) and 'visible' not in x and x['anchor']=='MiddleLeft',key+': non-target changed')
                permitted=dict(x,font=y['font'],size=y['size'])
                if cls=='rail':
                    need(x['rect']==[32,x['rect'][1],293,28],key+': old signal row moved')
                    mono='Courier New' if suffix in ('-arial','-segoe') else 'Consolas'
                    permitted.update(rect=[22,x['rect'][1],303,28],anchor='MiddleCenter',font=mono,size=12)
                    if not suffix:
                        plate=ops[index-1]
                        need(plate['owner']=='Sail' and plate['kind']=='fill' and plate['rect']==y['rect'] and plate==trial[index-1],key+': not within original plate')
                need(permitted==y and 12<=y['size']<=x['size'],key+': altered wording, tint, size, or geometry outside plate')
                changes[cls]+=1
            if x['kind']!='text' or 'visible' in x or not x.get('text'):continue
            counts['labels']+=1
            w,h=bounds(left,x)
            if not cls:continue
            text=x['text'];labels[cls]+=1
            idx=(cls,text)
            pair=(x['font'],x['size'],y['font'],y['size'],y['anchor'],y['rect'][2])
            if idx not in samples:
                need(w==int(w) and h==int(h),'non-integral box')
                old,new=(measure(o['font'],o['size'],text,int(bounds(left,o)[0]),int(h),o['anchor']) for o in (x,y))
                samples[idx]=dict(id=key,kind=cls,text=text,style=pair,width=int(w),height=int(h),rgba=y['rgba'],before=old,after=new,count=0)
            m=samples[idx];need(m['style']==pair,key+': unstable style')
            m['count']+=1
            if m['before']['advance']>w and 2*m['before']['lineHeight']>h:risks[text]+=1
            need(m['after']['fits'],key+': word-wrap overflow: '+text)
            need(m['after']['inkOutside']==0,key+': Pillow crop: '+text)
            if not suffix:need(len(m['after']['lines'])==1,key+': expected one line in the stock recording')
    need(len(seen)==a['frames'] and len(views)==10 and counts['labels']==fa['labels'],'missing frame, view or exposed label')
    need(counts['visible']==a['centres'] and labels['role']==a['frames'],'missing probes / role')
    need(risks==Counter({r['text']:r['occurrences'] for r in fa['wrapRisks']}),'risk mismatch')
    if suffix:
        need(slots=={-1,0,1,2,3} and len(samples)==1173 and labels['rail']==a['events'],'missing rail coverage')
    else:
        need(panels==set(range(9)) and counts['buttons']==a['buttons'],'button or panel loss')
        need(all(any(t.startswith(k) for t in activities) for k in ('Deploying','Extract')),'lost action progress')
        need(all(s['before']['verticalInkOutside']>0 and s['after']['inkOutside']==0 for s in samples.values() if s['text'] in risks),'negative-control pixels')
        if d.name=='current':need(counts['fireRefusal']==10,'missing saturation coverage')
    result=dict(frames=len(seen),visible=a['centres'],hidden=a['hiddenCentres'],labels=fa['labels'],distinct=fa['unique'],
                oldRisks=len(risks),oldOccurrences=sum(risks.values()),newRisks=len(fb['wrapRisks']),stylesChanged=dict(changes),
                targets=dict(labels),ops=counts['ops'],controls=counts['buttons'],
                twoLineSamples=sum(len(s['after']['lines'])==2 for s in samples.values()),
                verticalInkOutside=sum(s['after']['verticalInkOutside']>0 for s in samples.values()),
                edgeInkOutside=sum(s['after']['inkOutside']>0 for s in samples.values()),
                traceHashes=[fa['traceSHA256'],fb['traceSHA256']])
    if not suffix:
        result.update(checks=a['checks'],scenes=a['scenes'],trayRows=a['trayRows'],fireRefusal=counts['fireRefusal'])
    else:result.update(boards=a['boards'],receipts=a['receipts'])
    return result,list(samples.values())


def verify(root, versions, destination):
    destination.mkdir(parents=True,exist_ok=False)
    summary={}
    for v in versions:
        d=root/v;summary[v]={}
        for suffix in (['','-matrix','-segoe','-arial'] if v=='current' else ['','-matrix']):
            k=suffix.lstrip('-') or 'layout'
            result, samples=compare(d,suffix)
            summary[v][k]=result
            if v=='current':save(destination/(k+'.json'),samples)
            print(v,k,result['frames'],'frames,',result['labels'],'labels,',result['oldRisks'],'->',result['newRisks'],
                  'wrap risks;',result['verticalInkOutside'],'vertical,',result['edgeInkOutside'],'any ink edge samples',flush=True)
    save(destination/'summary.json',summary)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('name');parser.add_argument('report');parser.add_argument('--version',choices=(*VERSIONS,'all'),default='all')
    a=parser.parse_args();need(a.name.isalnum() and a.report.isalnum(),'alphanumeric labels only')
    verify(OUT/a.name,VERSIONS if a.version=='all' else [a.version],OUT/a.report)
