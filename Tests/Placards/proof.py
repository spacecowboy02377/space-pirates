"""Inspect the saved pixels, not a new drawing of the proposed marks."""
import json
import math
from pathlib import Path
from statistics import median
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Evidence/Placards'


def font(family,size):
    weight=400 if family=='ibm-plex-mono' else 600
    return ImageFont.truetype(ROOT/'Playtest/node_modules/@fontsource'/family/'files'/f'{family}-latin-{weight}-normal.woff2',size)


def contrast(img,rect):
    # Exclude the left rail and all borders. Compare the brightest 1% of glyph pixels with median ink.
    x,y,w,h=rect
    patch=img.crop((x+6,y+2,x+w-5,y+h-2))
    def linear(c):
        v=c/255
        return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
    values=sorted(.2126*linear(r)+.7152*linear(g)+.0722*linear(b) for r,g,b in patch.convert('RGB').get_flattened_data())
    return round((values[int(len(values)*.99)]+.05)/(median(values)+.05),2)


def check():
    data=json.loads((OUT/'placements.json').read_text('utf8'))
    proof=Image.new('RGB',(1184,744),'#04101e');d=ImageDraw.Draw(proof)
    mono=font('ibm-plex-mono',13);head=font('cinzel',26);aqua='#82f0e3';gold='#ffcf82';white='#f6f0e2'
    d.text((25,16),'Solar Cutthroats   /   Boarding',font=head,fill=white)
    d.text((1158,31),'PLACARDS    01   /   NATIVE-SIZE CROPS',font=mono,fill=aqua,anchor='rm')
    d.line((24,64,1160,64),fill='#254b5d')
    for row,(y,dimensions,clip,entries) in enumerate([
        (80,'960x600',(55,208,423,364),['reference','flight-board','managed-board']),
        (280,'800x520',(0,154,368,310),['legacy-board','flight-board','managed-board']),
        (480,'800x520',(0,184,368,340),['flight-switch','managed-switch','flight-attack'])]):
        for i,source in enumerate(entries):
            x=24+i*384
            if source=='reference':image=ROOT/data['reference'];title='ScreenQA  /  original'
            else:
                image=OUT/f'{source}-{dimensions}.png'
                title={'legacy-board':'Flight  /  archived','flight-board':'Flight  /  integrated','managed-board':'C# draw replay  /  integrated',
                    'flight-switch':'Flight  /  Crew selection','managed-switch':'C# draw replay  /  Crew','flight-attack':'Flight  /  boarding'}[source]
            cut=clip if row<2 else ((138,149,506,305) if i==2 else (49,208,417,364))
            d.text((x,y),title,font=mono,fill=gold if i==0 and row<2 else aqua)
            d.text((x+368,y),dimensions,font=mono,fill='#c3d4e2',anchor='ra')
            with Image.open(image) as img:
                assert img.size==tuple(map(int,dimensions.split('x')))
                proof.paste(img.crop(cut),(x,y+25))
    d.line((24,678,1160,678),fill='#254b5d')
    d.text((24,691),'Gold corners mark the actual opponent. A square marks a repair. A hidden fighter never gets a substitute.',font=mono,fill=white)
    d.text((24,714),'Flight: CPU SwiftShader. C#: managed HUD draw list over Flight art, not a Unity player capture.',font=mono,fill='#9cbacb')
    proof.save(OUT/'comparison.png')
    metrics=[];times={}
    for f in data['rows']:
        if f['timing']:times[str(f['width'])]=round(median(f['timing']),4)
        for view in ['flight','managed']:
            path=OUT/f"{view}-{f['tag']}-{f['width']}x{f['height']}.png"
            if not path.exists():continue
            with Image.open(path) as img:
                assert img.size==(f['width'],f['height'])
                if view=='managed':boxes=[(p['text'],p['rect']) for p in f['nativeMarks']]
                else:boxes=[(p['text'],[p['box'][k] for k in ('x','y','width','height')]) for p in f['marks'] if p['box']]
                for text,rect in boxes:
                    value=contrast(img,rect)
                    metrics.append({'image':path.name,'text':text,'glyphInkRatio':value})
    low=min(metrics,key=lambda m:m['glyphInkRatio'])
    print('Scope paint median ms',times,'; crop checks',len(metrics),'; lowest glyph/ink sample',low)
    assert low['glyphInkRatio']>=4.5,low
    (OUT/'pixels.json').write_text(json.dumps({'scopeMedianMs':times,'measurements':metrics},indent=2,ensure_ascii=False)+'\n','utf8')


def stage_check():
    folder=OUT/'stage-q'
    run=json.loads((folder/'run.json').read_text('utf8'))
    assert run['closed'] and run['removedSaves'] and run['result']=='PASS' and not run['errors']
    shots={(r['tag'],r['width']):r for r in run['live']+run['replay'] if 'photo' in r}
    readings=[]
    for (tag,w),row in shots.items():
        h=row['height']
        with Image.open(folder/row['photo']) as img:
            assert img.size==(w,h)
            if tag not in ('pressure','low'):continue
            # The stationary fore-lock lens puts the pivot at 34.67% of screen height.
            # Sample inside the ticks, outside the hub. The flag is more orange than the needle.
            radius=.048*h;x=w//2;y=round(.34667*h);span=range(-round(radius),round(radius)+1)
            nw=se=flag=0
            for i in span:
                for j in span:
                    if not .28*radius<math.hypot(i,j)<.52*radius:continue
                    r,g,b=img.getpixel((x+i,y+j))[:3]
                    if r>160 and g>100 and b<135 and g>.62*r:
                        nw+=i<0 and j<0;se+=i>0 and j>0
                    if j>0 and r>202 and g<.59*r and b<70:flag+=1
            readings.append(dict(photo=row['photo'],pressure=row['pressure'],upperLeft=nw,lowerRight=se,orange=flag))
            if tag=='low':assert nw>se+4 and flag>8,readings[-1]
            else:assert se>nw+4 and flag==0,readings[-1]
    assert len(readings)==6
    (folder/'dial-pixels.json').write_text(json.dumps(readings,indent=2)+'\n','utf8')
    print('Stage-Q: brass needle and low flag verified in',len(readings),'screenshots')
    proof=Image.new('RGB',(1322,854),'#04101e');d=ImageDraw.Draw(proof)
    mono=font('ibm-plex-mono',14);head=font('cinzel',26);aqua='#82f0e3';gold='#ffcf82';white='#f6f0e2'
    d.text((22,13),'Solar Cutthroats   /   Stage Q',font=head,fill=white)
    d.text((1300,29),'FLIGHT   /   CHROME   /   NATIVE-SIZE CROPS',font=mono,fill=aqua,anchor='rm')
    d.line((22,53,1300,53),fill='#254b5d')
    def crop(tag,w,origin,left,top,height=340):
        row=shots[tag,w]
        with Image.open(folder/row['photo']) as img:
            proof.paste(img.crop((left,top,left+414,top+height)),origin)
    for n,(tag,w,title,left,top) in enumerate([
        ('raid',800,'Live boarding',None,None),('strike',1280,'Live sidearm',None,None),('board',800,'Defence + nanites',15,116),
        ('mutiny',960,'Mutiny / P2 selected',183,176),('redflag',800,'Mutiny / P3 hit',62,68),('pressure',800,'Fore lock / 100 to 23 kPa',193,104)]):
        row=shots[tag,w];x=22+432*(n%3);y=68+378*(n//3)
        d.text((x,y),title,font=mono,fill=gold if n<2 else aqua)
        d.text((x+414,y),f"{w}x{row['height']}",font=mono,fill='#c3d4e2',anchor='ra')
        if left is None:
            a,b,c,e=row['marks'][0]['box'];left=max(0,min(w-414,a+c//2-207));top=max(0,min(row['height']-340,b+e//2-170))
        if tag=='pressure':
            crop(tag,w,(x,y+24),left,top,166);crop('low',w,(x,y+198),left,top,166)
        else:crop(tag,w,(x,y+24),left,top)
    d.text((22,824),'Gold titles: solo play. Teal: recorded C# sessions replayed in the same package. No private match or Unity player.',font=mono,fill=white)
    proof.save(folder/'proof.png')


if __name__=='__main__':check()
