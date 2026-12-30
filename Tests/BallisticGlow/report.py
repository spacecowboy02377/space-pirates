"""Validate A/B provenance, retain per-tick measurements and show the actual pixels."""
import csv
import hashlib
import json
import shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from measure import scratch, floor, read_image

root=Path(__file__).resolve().parents[2]
out=scratch/'comparison'
out.mkdir(exist_ok=True)
read=lambda path:json.loads(path.read_bytes())
sha=lambda path:hashlib.sha256(path.read_bytes()).hexdigest()
base=read(root/'Evidence/SalvoSight/capture.json')['inputs']['src/salvos.js']
current=sha(root/'Playtest/src/salvos.js')
groups={'high':('stock','trial'),'lean':('stock-lean-quick','trial-lean-quick'),
        'planet':('sun-stock-quick','sun-trial-quick'),'native':('native-stock','native-trial'),
        'nearest':('nearest-stock','nearest-trial')}
summary={'salvosBefore':base,'salvosAfter':current,'managedAfter':sha(root/'Unity/Assets/Scripts/Client/Salvos.cs')}
rows=[]
for group,names in groups.items():
    folders=[scratch/name for name in names]
    ref,now=[read(d/'records.json') for d in folders]
    a,b=[read(d/'measurements.json') for d in folders]
    assert len(a)==len(b) and not ref['errors'] and not now['errors']
    assert ref['inputs']['src/salvos.js']==base and now['inputs']['src/salvos.js']==current
    assert ref['inputs']|{'src/salvos.js':current}==now['inputs']
    # Includes the HUD hash, optics step, camera, wall intersection, draws and all vertex counts.
    for k in ('files','meta','driver','tape','reports'):
        assert ref[k]==now[k],(group,k)
    if group in ('high','native'):floor(now,b)
    positions={(c['key'],z['tick']):(z['x'],z['y']) for c in ref['reports'] for z in c['shots'] if z['off']}
    counts={'drawFramesPerArm':sum(len(c['shots'])//2 for c in now['reports']),
            'preImpact':0,'firstComposites':0,'longRangeBetterSameWorse':[0,0,0],'maxOffDelta':0}
    for old,new in zip(a,b):
        assert all(old.get(k)==v for k,v in new.items() if k not in ('view','raw','screen'))
        key,tick=new['key'],new['tick']
        if new['kind']==0 or key.startswith('watch-') or key=='close-2':
            # Chrome can dither an opaque HTML rail by one byte. Require exact
            # unoccluded apertures, raw + scope, and the same two counts everywhere.
            for term in ('raw','view'):
                assert old.get(term)==new.get(term),(group,key,tick,term)
            if 'screen' in new and new['covered'] and old!=new:
                assert max(new['screen']['peak'],old['screen']['peak'])<=1
            else:assert old==new,(group,key,tick)
        if 'view' in new:
            x,y=positions[key,tick];px,py,_=new['projected']
            u,v=(read_image(d/f'{key}-{tick}-off-view.png') for d in folders)
            yy,xx=np.ogrid[:u.shape[0],:u.shape[1]]
            mask=(xx+.5+x-px)**2+(yy+.5+y-py)**2<=12**2
            delta=int(np.abs(u[mask]-v[mask]).max())
            counts['maxOffDelta']=max(counts['maxOffDelta'],delta)
            assert delta<24,(group,key,tick,'mismatched off controls',delta)
        if new['flight'] and tick<new['hit']:counts['preImpact']+=1
        if tick==new['first']:
            for side in (old,new):
                assert all(side['screen'][k]==side['view'][k] for k in ('pixels24','pixels60','peak','sum'))
            counts['firstComposites']+=1
        if key in ('long-2','limit-2') and new.get('view') and not new['covered'] and not new['gateMetres'] and new['range']>110:
            before,after=old['view']['pixels60'],new['view']['pixels60']
            counts['longRangeBetterSameWorse'][0 if after>before else 1 if after==before else 2]+=1
        item={'group':group,**{k:new[k] for k in ('key','tick','frame','kind','first','hit','range','eye','err','flight','visible','covered','gateMetres','vertices','triangles','draws','sight','hud')}}
        item['x'],item['y']=(new['projected'] or [None,None])[:2]
        for surface in ('raw','view','screen'):
            for label,s in (('before',old),('after',new)):
                for measure in ('pixels24','pixels60','peak','sum'):
                    item[f'{surface}_{label}_{measure}']=s.get(surface,{}).get(measure)
        rows.append(item)
    assert counts['firstComposites']==len(now['reports'])
    summary[group]={**counts,**{k:now[k] for k in ('meta','driver','files','inputs','tape')},
                    'takes':[{k:v for k,v in c.items() if k!='shots'} for c in now['reports']]}
    print(group,counts)
with (out/'frames.csv').open('w',encoding='utf-8',newline='') as f:
    w=csv.DictWriter(f,fieldnames=rows[0]);w.writeheader();w.writerows(rows)
for name in ('stock','trial','planet','incoming'):
    file=scratch/(name+'-paired.json')
    if file.exists():summary[name+'Paired']=read(file)
(out/'capture.json').write_text(json.dumps(summary,indent=1))

# These are browser-composited screenshots, not a reimplementation or false-colour masks.
choices=[('native','limit-2',510,'Repeater  /  510 m'),('native','long-2',510,'Repeater  /  400 m'),
         ('native','watch-3',510,'Lookout  /  102 m'),('nearest','watch-3',515,'Lookout  /  closing'),
         ('native','long-0',510,'Cannon  /  400 m'),('native','close-0',522,'Cannon  /  closing'),
         ('native','raid-02',663,'Raid  /  gate in front')]
ink,cream,ice,gold='#09131f','#f0f1e8','#adc6d8','#f4bf75'
sheet=Image.new('RGB',(1240,166+len(choices)*158),ink)
pen=ImageDraw.Draw(sheet)
def text(x,y,content,size=17,color=cream,bold=False):
    font=ImageFont.truetype('seguisb.ttf' if bold else 'segoeui.ttf',size)
    pen.text((x,y),content,fill=color,font=font,anchor='lt')
text(24,18,'SOLAR CUTTHROATS     /     BALLISTIC GLOW    118',15,gold,True)
text(24,46,'Incoming fire from the starboard watch',30,cream,True)
text(24,90,'1600 × 900  ·  High  ·  live sight and HUD  ·  native crops  ·  counts within 12 px of the projected round  ·  no marks added',17,ice)
for x,t in zip((24,245,479,713,947,1091),('HIT REPLAY','ROUND OFF    1:1','BEFORE    1:1','AFTER    1:1','BEFORE  4×','AFTER  4×')):text(x,126,t,15,gold,True)
for i,(g,key,tick,title) in enumerate(choices):
    s=next(r for r in rows if (r['group'],r['key'],r['tick'])==(g,key,tick))
    y=154+i*158;cx,cy=round(s['x']),round(s['y'])
    text(24,y+11,title,18,cream,True)
    text(24,y+43,f"Tick {tick}  ·  {s['eye']:.1f} m to eye",15,ice)
    for j,n in enumerate((24,60)):
        text(24,y+74+j*25,f"Δ ≥ {n}      {s[f'screen_before_pixels{n}']}  →  {s[f'screen_after_pixels{n}']} px",16,gold if j else cream)
    old,now=groups[g]
    for j,(folder,arm) in enumerate(((old,'off'),(old,'on'),(now,'on'))):
        with Image.open(scratch/folder/f'{key}-{tick}-{arm}.png') as im:
            sheet.paste(im.crop((cx-112,cy-73,cx+112,cy+73)),(245+j*234,y))
            if j:sheet.paste(im.crop((cx-17,cy-17,cx+17,cy+17)).resize((136,136),Image.Resampling.NEAREST),(947+(j-1)*144,y+5))
sheet.save(out/'Incoming.png')
for folder,name,alias in [('native-stock','limit-2-510','Far-before'),('native-trial','limit-2-510','Far-after'),
                          ('native-trial','watch-3-510','Lookout'),('native-trial','raid-02-663','Gate'),
                          ('native-trial','close-0-522','Cannon')]:
    shutil.copyfile(scratch/folder/(name+'-on.png'),out/(alias+'.png'))

# Keep the bottom edge in shot. A head below the viewport must not be presented
# as an on-screen zero or replaced by a zoomed reconstruction.
sheet=Image.new('RGB',(1240,1034),ink);pen=ImageDraw.Draw(sheet)
text(24,20,'SOLAR CUTTHROATS     /     BALLISTIC GLOW    118',15,gold,True)
text(24,48,'The last three frames before impact',30,cream,True)
text(24,92,'High  ·  30 Hz  ·  current effect  ·  counts show pixels with Δ ≥ 60 before → after the native HTML controls are drawn',16,ice)
for i,(key,title) in enumerate([('watch-3','102 m   /   Lookout repeater'),('close-0','100 m   /   Cannon'),('raid-02','Raid   /   Keelwing')]):
    late=[s for s in rows if s['key']==key and s['group']=='nearest' and 1<=s['hit']-s['tick']<=3]
    assert len(late)==3
    y=138+i*299;text(24,y,title+f"    ·    hit at tick {late[0]['hit']}",18,gold,True)
    for j,s in enumerate(late):
        x=24+400*j;tick=s['tick']
        with Image.open(scratch/'nearest-trial'/f'{key}-{tick}-on.png') as im:
            center=s['x'] if s['visible'] else late[j-1]['x']
            left=max(0,min(im.width-392,round(center)-196));top=max(0,min(im.height-216,round(s['y'])-108))
            sheet.paste(im.crop((left,top,left+392,top+216)),(x,y+31))
        suffix=f"{s['view_after_pixels60']} → {s['screen_after_pixels60']} px" if s['visible'] else 'head outside the viewport'
        text(x,y+258,f"Tick {tick}   /   {s['eye']:.1f} m   /   {suffix}",16,ice)
sheet.save(out/'LastFrames.png')
