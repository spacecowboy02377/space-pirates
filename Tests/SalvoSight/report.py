"""Compare actual HDR/TAA canvas pixels, never a second implementation of the FX."""
import json
import math
import os
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

scratch = Path(os.environ['TMPDIR'])
frames = scratch / 'frames'
out = Path(__file__).resolve().parents[2] / 'Evidence' / 'SalvoSight'
out.mkdir(parents=True, exist_ok=True)
raw = json.loads((frames / 'records.json').read_text())
assert raw['meta']['level'] == 1 and 'SwiftShader' in raw['meta']['renderer'] and not raw['errors']
jobs = {r['key']: {s['tick']: s for s in r['frames']} for r in raw['reports']}
assert len(jobs) == 40 and len(set(jobs)) == len(raw['reports'])
for k, points in jobs.items():
    assert all(s['worldTick'] == n - n % 3 and s['draws'] > 0 for n, s in points.items())

def image(k, n):
    name = f"{k.replace(':', '-')}-{n}.png"
    with Image.open(frames / name) as im:
        assert im.size == (1600, 900)
        return im.convert('RGB')

def pair(k, n):
    a, b = image(k + ':clean', n), image(k, n)
    d = np.abs(np.asarray(b, dtype=np.int16) - np.asarray(a, dtype=np.int16)).max(axis=2)
    return a, b, d

def local_mask(d, xy, r=12):
    x, y = np.round(xy).astype(int)
    yy, xx = np.ogrid[y-r:y+r+1, x-r:x+r+1]
    return d[y-r:y+r+1, x-r:x+r+1][(xx+.5-xy[0])**2 + (yy+.5-xy[1])**2 <= r*r]

def centroid(d, xy, r=13):
    x, y = np.round(xy).astype(int)
    yy, xx = np.ogrid[y-r:y+r+1, x-r:x+r+1]
    w = np.maximum(0., d[y-r:y+r+1, x-r:x+r+1].astype(float)-24)
    w[(xx+.5-xy[0])**2 + (yy+.5-xy[1])**2 > r*r] = 0
    assert w.sum() > 0, f'No visible change at {xy}'
    return [round(float(np.sum((q+.5)*w)/w.sum()), 2) for q in (xx, yy)]

def crop(im, x, y, w, h):
    x, y = round(x), round(y)
    assert x >= 0 and y >= 0 and x + w <= im.width and y + h <= im.height, (x,y,w,h)
    return im.crop((x,y,x+w,y+h))

ink, white, gold, muted = '#0a121d', '#f5f4ef', '#f8c27f', '#acc5d9'
def txt(im, x, y, s, size=18, color=white, bold=False):
    font = ImageFont.truetype('C:/Windows/Fonts/' + ('seguisb' if bold else 'segoeui') + '.ttf', size)
    pen = ImageDraw.Draw(im)
    assert x + pen.textlength(s, font) < im.width, s
    pen.text((x,y), s, font=font, fill=color, anchor='lt')

def plate(w, h, title, sub):
    im = Image.new('RGB', (w,h), ink)
    txt(im, 24, 20, 'SOLAR CUTTHROATS     /     SALVO SIGHT     89', 15, gold, True)
    txt(im, 24, 48, title, 31, white, True)
    txt(im, 24, 94, sub, 17, muted)
    return im

def put_pair(sheet, a, b, box, y):
    for i, im in enumerate((a,b)):
        sheet.paste(crop(im,*box), (24+i*(box[2]+12), y))

names = ['Cannon', 'Missile', 'Repeater', 'Solar laser', 'Storm lance']
ticks = [26,26,25,24,26]
observations, drift, turn = [], [], []
summary=plate(1120,1570,'Five rounds at the helm', 'Keelwing   /   1600 × 900   /   High   /   native crops   /   10 Hz packets, 30 fps presentation')
for i, side in enumerate(('day','night')):
    txt(summary,24+536*i,132,side.upper()+' SIDE',17,gold,True)
    sheet=plate(1120,1570,'Lit hemisphere' if i==0 else 'Night hemisphere', 'Matched raw canvas crops, 1:1. Only the projectile and its launch event are omitted in the control.')
    txt(sheet,24,132,'CONTROL    /    SAME FRAME',17,gold,True)
    txt(sheet,560,132,'LIVE    /    WORLD.ACT',17,gold,True)
    for kind, (name,n) in enumerate(zip(names,ticks)):
        key=f'{side}-{kind}-1-run'
        z=jobs[key][n]
        assert z['kind']==kind and abs(z['sunDot'])>.98 and (z['sunDot']>0)==(not i)
        before, after, d = pair(key, n)
        assert not pair(key, 23)[2].any(), 'Unmatched control before shot: '+key
        launches=[]
        for t in (24,25,26):
            s=jobs[key][t]
            changes=d if n==t else pair(key,t)[2]
            historical=local_mask(changes,s['flash'])
            present=local_mask(changes,s['anchor'])
            launches.append(dict(tick=t,ageMs=round((t-s['fire'])*1000/30),gapPx=s['deltaPx'],
                                 launchSignal=int(historical.max()),mountedSignal=int(present.max()),
                                 historicalPixels=int((historical>=24).sum()),mountedPixels=int((present>=24).sum())))
        head, launch = z['path'][0], z['flash']
        assert head and launch
        x=max(0, round((head[0]+launch[0])/2-238))
        y=round((head[1]+launch[1])/2-112)
        box=(x,y,524,234)
        assert all(x+15<q[0]<x+509 and y+15<q[1]<y+219 for q in (head,launch))
        signal=local_mask(d,head)
        # A presence witness only, not a claim that humans identify the class.
        count=int(np.count_nonzero(signal>=24))
        assert count>0, (key,count)
        observed=centroid(d,head)
        measure=round(math.dist(head,observed),2)
        age=round((n-z['fire'])*1000/30)
        row=167+kind*279
        title=f'{name}    /    +{age} ms'
        txt(sheet,24,row,title,19,white,True)
        txt(sheet,560,row,f'{count} changed pixels near head',16,muted)
        put_pair(sheet,before,after,box,row+29)
        txt(summary,24+536*i,row,title,19,white,True)
        summary.paste(crop(after,*box),(24+536*i,row+29))
        observations.append(dict(key=key,name=name,ms=age,frame=n,normalizedSun=z['sunDot'],head=head,weightedCenter=observed,flashes=launches,
                                 peakDelta=int(signal.max()),pixels24=count,centerError=measure,box=box,mountGapPx=z['deltaPx']))
        if kind==2 and side=='day':
            for t,im in [('before',before),('after',after)]:im.save(out/f'repeater-{t}.png')
    sheet.save(out/f'{side}.png')
summary.save(out/'SalvoSight.png')
print('Visible head pixels / 24 RGB levels:', [(q['name'],q['pixels24']) for q in observations])

for camera in ('helm','close'):
    for lag in ([1,2,3] if camera=='helm' else [1,3]):
        for motion in (['run'] if lag==2 else ['still','run']):
            k=f'day-0-{lag}-{motion}:{camera}'
            for n in (24,25,26):
                r=jobs[k][n]
                if n-r['fire']>3: continue
                a,b,d=pair(k,n)
                center=centroid(d,r['flash'],14 if camera=='helm' else 24)
                drift.append(dict(key=k,tick=n,ageMs=round(1000*(n-r['fire'])/30),speed=r['speed'],mount=r['anchor'],
                                  launch=r['flash'],gapMetres=r['deltaM'],gapPx=r['deltaPx'],center=center,
                                  observedGapPx=round(math.dist(center,r['anchor']),2),adjacent=r['adjacent'],
                                  centerToAdjacentPx=round(math.dist(center,r['adjacent']),2)))

motion=plate(1248,1104,'The flash slides aft', 'Battery 5   /   Keelwing   /   raw 1:1 crops centered on the same rendered mount   /   no reticles or painted marks')
for i,text in enumerate(['Before arrival','First frame   ·   +33 ms','Same packet   ·   +100 ms']):txt(motion,24+i*404,137,text,18,gold,True)
for i,(camera,m,label) in enumerate([('helm','still','Stationary   /   default 72 m helm'),('helm','run','Under way   /   default 72 m helm'),('close','run','Under way   /   38 m orbit')]):
    key=f'day-0-1-{m}:{camera}'
    y=173+i*224
    last=jobs[key][26]
    txt(motion,24,y,label + f"    ·    launch point to mount at +100 ms: {last['deltaPx']:.1f} px",18,white,True)
    for j,n in enumerate((23,24,26)):
        x0,y0=jobs[key][n]['anchor']
        motion.paste(crop(image(key,n),x0-196,y0-75,392,177),(24+j*404,y+29))
txt(motion,24,850,'First visible frame when the command falls just after the previous send   /   +100 ms',18,gold,True)
for j,(camera,m) in enumerate([('helm','still'),('helm','run'),('close','run')]):
    key=f'day-0-3-{m}:{camera}'
    z=jobs[key][24]
    x0,y0=z['anchor']
    txt(motion,24+j*404,882,('72 m' if camera=='helm' else '38 m')+f"   /   {z['speed']:.1f} m/s   /   {z['deltaPx']:.1f} px",17,white,True)
    motion.paste(crop(image(key,24),x0-196,y0-75,392,177),(24+j*404,911))
motion.save(out/'motion.png')
print('First seen at 100 ms:',[(z['key'], z['gapPx'],z['observedGapPx']) for z in drift if z['tick']==24 and z['ageMs']==100])

# A signed screen-space check against independent 30 Hz server positions reprojected through each viewing matrix.
# The visible rear of the fading wake should follow the old arc, not the reflected continuation in front.
curve='curve-1-1-run'
board=plate(1160,611,'A guided turn from the target ship', 'Silk Knife   /   upward trim and a moving target   /   consecutive 10 Hz arrivals   /   unchanged 1:1 crops')
for n in range(96,106):
    z=jobs[curve][n]
    p=np.asarray(z['path'])
    v=p[0]-p[-1]
    angle=math.degrees(math.acos(np.clip(np.dot(p[0]-p[1],p[-2]-p[-1])/(np.linalg.norm(p[0]-p[1])*np.linalg.norm(p[-2]-p[-1])),-1,1)))
    a,b,d=pair(curve,n)
    change=lambda q:int(local_mask(d,q,3).max())
    back=[change(q) for q in p[1:6]]
    ahead=[change(2*p[0]-q) for q in p[1:6]]
    mid=p[3]
    norm=np.array([-v[1],v[0]])/np.linalg.norm(v)
    bend=np.dot(mid-p[-1],norm)
    # Search a perpendicular slice at t-100 ms, where the trail has not faded out.
    ys,xs=np.indices((23,23));xy=np.stack((xs+round(mid[0])-11,ys+round(mid[1])-11),axis=-1)
    offset=xy+.5-mid
    mask=np.abs(offset@(v/np.linalg.norm(v)))<1.6
    weights=d[xy[:,:,1],xy[:,:,0]].astype(float)*mask
    weights[weights<8]=0
    assert weights.sum()>0
    spine=float((weights*(offset@norm)).sum()/weights.sum())
    assert min(back)>max(ahead) and bend*(bend+spine)>0, ('wake direction',n)
    turn.append(dict(tick=n,head=p[0].tolist(),rawTurnDeg=round(angle,2),rearMax=back,forwardMax=ahead,
                     expectedBowPx=round(float(bend),2),observedBowPx=round(float(bend)+spine,2),path=p.tolist()))
    if n%3==0:
        j=(n-96)//3
        txt(board,24+281*j,148,f'Frame {n}    /    +{(n-96)*1000//30} ms',17,gold,True)
        board.paste(crop(b,1148,221,269,378),(24+281*j,181))
        if n==99:b.save(out/'crossing.png')
board.save(out/'turn.png')
print('Wake bow / opposite-side delta:',[(z['tick'],z['expectedBowPx'],z['observedBowPx'],max(z['forwardMax'])) for z in turn[::3]])
(out/'measurements.json').write_text(json.dumps(dict(exposures=observations,drift=drift,turn=turn),indent=2))
(out/'capture.json').write_text(json.dumps(raw,indent=2))
