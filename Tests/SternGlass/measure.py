"""Image contract for the exterior glazing. No screenshot-dependent bounding boxes."""
import sys, json, hashlib
from pathlib import Path
from PIL import Image, ImageFilter, ImageDraw, ImageFont
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Evidence/SternGlass'
Y=np.array([.2126,.7152,.0722])
MIN_GAIN={'02':18,'05':12,'10':25}
MAX_GAIN={'02':48,'05':36,'10':61}

def grow(mask,radius):
    return np.asarray(Image.fromarray(np.uint8(mask)*255).filter(ImageFilter.MaxFilter(2*radius+1)))>0

def summarize(a,b,mask):
    y0=a@Y; y1=b@Y; change=y1-y0
    diff=np.abs(b-a).max(axis=2)
    # 8/8 coverage is the glass core, 1..8 is the full coverage mask before TAA.
    core=mask==8; anyglass=mask>0
    y,x=np.where(anyglass);assert len(x)>0
    x0,x1,y0b,y1b=int(x.min()),int(x.max()),int(y.min()),int(y.max())
    roi=np.s_[max(y0b-12,0):y1b+13,max(x0-12,0):x1+13]
    close=grow(anyglass[roi],3); outer=grow(anyglass[roi],7)
    surround=close & ~grow(anyglass[roi],1)
    d=change[core]; rgb=[np.median(t[core],axis=0).tolist() for t in (a,b)]
    core_y=[np.median(t[core]) for t in (y0,y1)]
    trim=[np.median(t[roi][surround]) for t in (y0,y1)]
    return dict(bbox=[x0,y0b,x1,y1b],n=int(core.sum()),maskN=len(x),luma=core_y,trim=trim,
                contrast=[x-t for x,t in zip(core_y,trim)],rgb=rgb,
                gain=np.quantile(d,[.05,.5,.95]).tolist(),totalChanged=int((diff>0).sum()),
                changed8=int((diff>=8).sum()),outside7Over1=int((diff>1).sum()-(diff[roi][outer]>1).sum()),
                outside3Over2=int((diff>2).sum()-(diff[roi][close]>2).sum()),
                outside7Max=max(int(diff[roi][~outer].max(initial=0)), int(np.max(diff,where=~rectangle(diff.shape,roi),initial=0))),
                clipped=int(np.any(b[core]>=254,axis=1).sum()),peak=int(b[core].max()),
                p95=float(np.quantile(y1[core],.95)),meanFrameDelta=float(change.mean()),
                maxAbsChannel=int(diff.max()))

def rectangle(shape,roi):
    a=np.zeros(shape,bool);a[roi]=1;return a

def judge(run):
    assert run.name.isidentifier() and run.parent==OUT
    reports=[json.loads((run/(k+'.json')).read_text()) for k in ['before','after']]
    a,b=reports
    issues=[]; views={}
    def gate(ok,why):
        if not ok:issues.append(why)
    gate(a['provenance']['assets']==b['provenance']['assets'],'unmatched asset bytes')
    gate(a['provenance']['gpu']==b['provenance']['gpu'],'unmatched backend')
    gate(a['provenance']['inputs']==b['provenance']['inputs'],'unmatched tapes')
    assert a['views'].keys()==b['views'].keys()
    for key,v in a['views'].items():
        other=b['views'][key]; design,angle=key.split('-');
        for k in ['job','sunAlt','sections','budget','projection','pose','camera','tier','lights','exposure','depthDigest']:
            gate(v[k]==other[k],key+' differs: '+k)
        if angle in ['low','quarter','broken','reverse']:
            gate(4 < v['sunAlt'] < 7,key+' not low sun')
        if angle=='broken':gate(v['job']['wreck']>0 and v['sections']==7 and v['pose'][2][13]<-3,key+' stern not separated')
        files=[]
        for arm,view in zip(('before','after'),(v,other)):
            pair=[]
            for suffix in ['','-mask']:
                p=run/f'{key}-{arm}{suffix}.png';assert hashlib.sha256(p.read_bytes()).hexdigest()==view['png'+suffix]
                with Image.open(p) as im:pair.append(np.asarray(im.convert('RGB' if not suffix else 'L')))
            files.append(pair)
        (left,m),(right,n)=files;gate(np.array_equal(m,n),key+' unmatched visible pane coverage')
        q=summarize(left.astype('f'),right.astype('f'),m);views[key]=q
        print(key,'n',q['n'],'Y',*(round(x,1) for x in q['luma']),'gain',*(round(x,1) for x in q['gain']),
              'trim',*(round(x,1) for x in q['trim']),'rgb',q['rgb'],'changed',q['totalChanged'],'spill',q['outside7Max'])
        gate(q['n']>=40,key+' not enough pane samples')
        if design=='24':gate(q['totalChanged']==0,key+' 24 control changed');continue
        if angle in ['low','launch','broken']:
            gate(MIN_GAIN[design]<=q['gain'][1]<=MAX_GAIN[design],key+' median gain outside bounds')
            gate(q['gain'][0]>=MIN_GAIN[design]*.5,key+' less than 95% of glass lifted')
            gate(q['contrast'][1]>=25,key+' poor glass/surround separation')
        else:gate(q['gain'][1]>=7,key+' weak oblique lift')
        gate(q['clipped']==0 and q['p95']<190,key+' clipped or overpowering')
        gate(q['outside7Over1']==0 and q['outside3Over2']==0,key+' nonlocal effect')
        gate(abs(q['meanFrameDelta'])<.7,key+' frame-wide balance changed')
        r,g,bl=q['rgb'][1]
        gate({'02':bl>g+27 and g>r+12,'05':bl>g and g>r+38 and bl-g<39,'10':r>g+24 and g>bl+9}[design],key+' palette lost')
    for angle in {k.split('-')[1] for k in views}:
        if all(f'{id}-{angle}' in views for id in ('02','05','10','24')):
            target=views['24-'+angle]['luma'][1]
            for id in ('02','05','10'):
                gate(views[id+'-'+angle]['luma'][1]<target-10,angle+' '+id+' competes with Ghost')
    result={'issues':issues,'views':views}
    (run/'contrast.json').write_text(json.dumps(result,indent=2)+'\n')
    if issues:print('REJECT',*issues,sep='\n');return 1
    print('PASS',len(views),'frame pairs');return 0

if __name__=='__main__':sys.exit(judge(OUT/sys.argv[1]))
