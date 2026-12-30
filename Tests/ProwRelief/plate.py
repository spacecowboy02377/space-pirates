"""Pair matched 04.4 captures, require an identical A/A, publish native-pixel plates."""
import json, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from bench import sha, fresh, OUT, emit
from survey import png, text

LABEL='#dbc293';WHITE='#f5f2e9';BODY='#b6cbd5';TEAL='#8fe3d4';BG='#0b131e'

def load(directory):return json.loads((directory/'report.json').read_bytes())

def image(directory,key):return Image.open(directory/(key+'.png')).convert('RGB')

def view(a,b,key,x,y):
    if x.get('scopeSha'):
        for f in (a,b): assert sha((f/(key+'-scope.png')).read_bytes())==x['scopeSha']
    for f,r in [(a,x),(b,y)]:
        assert sha((f/(key+'.png')).read_bytes())==r['sha']
        assert r['glError']==0 and r['section']=='Bow' and len(r['sections'])==7
    for k,v in x.items():
        if k not in ('tally','total','sha'):assert y[k]==v,(key,k)
    if key in ('split','fracture'):assert x['state']==3 and abs(x['local'][14])>1
    if key=='reenter':assert True in x['swaps'] and x['swaps'][-1]==False
    A,B=x['tally'],y['tally'];n=(0 if key=='far' else 2504)
    for k in ('main','shadow','bow'):assert A[k][0]==B[k][0]
    assert x['total']['calls']==y['total']['calls']
    shadow=B['shadow'][1]-A['shadow'][1]
    assert shadow in (0,n) and all(B[k][1]-A[k][1]==n for k in ('main','bow'))
    assert y['total']['triangles']-x['total']['triangles']==n+shadow
    aa,bb=[np.asarray(image(f,key),dtype=np.int16) for f in (a,b)]
    diff=np.abs(aa-bb).max(2);r,c=np.nonzero(diff>10)
    box=[int(v) for v in (c.min(),r.min(),c.max(),r.max())] if len(c) else None
    if key=='far':assert x['sha']==y['sha'] and x['tier']=='far' and not diff.any()
    else:assert len(r) and x['tier']=='near'
    if key=='belly':assert not (diff[300:,:]>10).any()
    if key in ('helm','face','sun'):
        for xx,yy,z in x['screenEyes']:
            xi,yi=round(xx),round(yy);assert diff[yi-4:yi+5,xi-4:xi+5].max()<=2
    return dict(type=x['witness']['mode'],tier=x['tier'],state=x['state'],frame=x['frames'][-1],metres_to_root=round(x['distance'],2),visible_delta_pixels_gt10=len(r),bbox_gt10=box,main_ghost=[A['main'],B['main']],main_bow=[A['bow'],B['bow']],shadow_ghost=[A['shadow'],B['shadow']],scene=[x['total'],y['total']],extra_tri=[n,shadow,n+shadow])


def validate(a,b,repeat):
    x,y,z=[load(f) for f in (a,b,repeat)];assert x==z and not x['errors'] and not y['errors']
    for k in ('browser','script','driver','releaseSha','prefixSha','breakup','fleetPerf','packets'):assert x[k]==y[k]
    assert sorted(k for k,v in x['served'].items() if v!=y['served'][k])==['hull/24.glb','hull/lod/24.glb']
    assert set(x['reports'])==set(y['reports']) and len(y['reports'])==13
    for k,r in x['reports'].items():assert sha((repeat/(k+'.png')).read_bytes())==r['sha']
    for root,meta in [(fresh(x['arm']),x),(fresh(y['arm']),y)]:
        assert all(meta['served'][url]==sha((root/path).read_bytes()) for url,path in [('hull/24.glb','Art/Shipyard/Web/24.glb'),('hull/lod/24.glb','Art/ShipLOD/Web/24.glb')])
    data={k:view(a,b,k,v,y['reports'][k]) for k,v in x['reports'].items()}
    print('Matched camera, matrices, pose, damage, input packets, scope, exact A/A. Fortunes:')
    for k,m in data.items():print(k,m['visible_delta_pixels_gt10'],m['extra_tri'])
    return {'reference':a.name,'candidate':b.name,'repeat':repeat.name,'build':y['arm'],'identical_AA':len(z['reports']),'driver':x['driver'],'browser':x['browser'],'notes':'Each pair is [before,after]. main, bow and shadow fields are [submissions, triangles] for that model; Bow is included in main. scene includes other ships and post passes. extra_tri = main, shadow, scene. Pixel threshold: max absolute RGB channel >10 out of 255. Distances are from camera to ship root, not lens to figurehead.','views':data}


def font(size):return ImageFont.truetype('C:/Windows/Fonts/seguisb.ttf',size)

def plate(a,b,title,subtitle,rows,out):
    w=700;g=18;pad=28
    height=158+sum(52+box[3]-box[1] for _,_,box in rows)+42
    board=Image.new('RGB',(2*w+g+2*pad,height),BG);pen=ImageDraw.Draw(board)
    pen.text((pad,14),title,fill=WHITE,font=font(34));pen.text((pad,64),subtitle,fill=BODY,font=text(20))
    for j,s in enumerate(['04.4    /    ORIGINAL','24    /    THE MOURNER']):
        x=pad+j*(w+g);pen.rectangle((x,109,x+w-1,111),fill=LABEL if not j else TEAL);pen.text((x,118),s,font=font(18),fill=LABEL if not j else TEAL)
    h=150
    for label,k,box in rows:
        assert box[2]-box[0]==w
        pen.text((pad,h+4),label,font=font(19),fill=WHITE)
        for j,directory in enumerate((a,b)):
            crop=image(directory,k).crop(box);board.paste(crop,(pad+j*(w+g),h+36))
        h+=52+crop.height
    pen.text((pad,h+3),'Same High renderer, pose and camera across each pair. Native pixels, no relighting. Full 1600 × 900 frames: before/ and after/.',font=text(17),fill=BODY)
    png(out,board)


def main():
    a,b,c=[fresh(k) for k in ('before','after','repeat')];data=validate(a,b,c)
    if '--record' not in sys.argv:return
    emit(OUT/'matched.json',json.dumps(data,indent=2).encode())
    plate(a,b,'Secondhand Ghost    /    A mask for the cutwater','The original eyes, horns and centre tooth stay. New brass catches the light on the bridge, cheeks, four tusks and forked chin.',[
        ('01    Front inspection     /     recorded four-ship encounter, frame 233','face',(450,92,1150,842)),
        ('02    Helm orbit     /     zoom 32, torn canvas and the original spar','helm',(450,433,1150,900)),
        ('03    Quarter orbit     /     zoom 35, low side light','quarter',(80,300,780,805))],OUT/'01-Mask.png')
    plate(a,b,'Light, wear and separation','The chisel cuts are geometry in the original finishes, not lights. These are inspection cameras on the recorded poses.',[
        ('01    Turning toward the light     /     twelve-ship replay, frame 13','sun',(447,150,1147,766)),
        ('02    Oblique     /     folded temple leaves tucked up to the triple rail','oblique',(347,170,1047,800)),
        ('03    Broken bow     /     frame 321, advancing with the separated Bow root','fracture',(460,172,1160,778))],OUT/'02-Casting.png')
    plate(a,b,'Orbit checks    /    near, far and split','No extra submissions. A remote Ghost drops to the original far geometry and returns to the carved near hull.',[
        ('01    Damaged upper works     /     local player, zoom 61','hull',(384,77,1084,737)),
        ('02    Keel remains dark     /     local player, zoom 45','belly',(400,93,1100,794)),
        ('03    Far, 295 m     /     remote Ghost on the right, identical frame','far',(745,145,1445,512)),
        ('04    Near again, 195 m     /     entering from the right','reenter',(900,37,1600,417)),
        ('05    Breakup     /     detached sections, frame 285','split',(78,218,778,613))],OUT/'03-Orbits.png')

if __name__=='__main__':main()
