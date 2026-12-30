"""Make ungraded 1:1 crops of verified Flight captures. No rendering or AI replacement."""
from pathlib import Path
import json,hashlib
from PIL import Image, ImageDraw, ImageFont
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Evidence/SternGlass';DIR=OUT/'Proof'
load=lambda name:json.loads((DIR/(name+'.json')).read_bytes())
frames={a:load(a)['views'] for a in ('before','after')};m=load('contrast');assert not m['issues']
labels={'02':('Keelwing','Azure','#7EBEFF'),'05':('Silk Knife','Lagoon','#6ED9CF'),'10':('Shearwater','Ember','#FF9F70'),'24':('Secondhand Ghost','Control','#ECD0A5')}
font=lambda n,size:ImageFont.truetype('C:/Windows/Fonts/'+n+'.ttf',size)
title=font('segoeuisl',37);text=font('segoeuib',20);info=font('consola',16);caption=font('segoeui',17)
light='#F6EDDC';grey='#A3B5C2';amber='#DDAC68';rule='#293949'

def render(suffix,heading,sub,layout):
    width=278+sum(2*(cw+12)+20 for _,_,cw,ch in layout);height=148+4*(max(q[-1] for q in layout)+18)+52
    sheet=Image.new('RGB',(width,height),'#0B1420');d=ImageDraw.Draw(sheet)
    d.text((27,17),heading,fill=light,font=title);d.text((30,72),sub,font=caption,fill=grey)
    x=264
    for label,tag,cw,ch in layout:
        for arm in ('Before','After'):
            d.text((x,113),label.upper()+'   /   '+arm.upper(),font=info,fill=amber if arm=='After' else grey)
            x+=cw+12
        x+=20
    for r,(id,(name,finish,accent)) in enumerate(labels.items()):
        y=147+r*(max(q[-1] for q in layout)+18);x=264;d.line((27,y-10,width-27,y-10),fill=rule)
        d.text((27,y+19),id+'    '+name,fill=light,font=text);d.text((27,y+55),finish,font=caption,fill=accent)
        data=m['views'][id+'-'+layout[0][1]];a,b=data['luma']
        d.text((27,y+94),f"Y'   {a:.1f} → {b:.1f}",font=info,fill=grey);d.text((27,y+118),f"{data['n']:,} core pixels",font=info,fill=grey)
        for label,tag,cw,ch in layout:
            key=id+'-'+tag;bounds=m['views'][key]['bbox'];x0=(bounds[0]+bounds[2]-cw)//2;y0=(bounds[1]+bounds[3]-ch)//2
            for arm in ['before','after']:
                p=DIR/(key+'-'+arm+'.png');assert hashlib.sha256(p.read_bytes()).hexdigest()==frames[arm][key]['png']
                with Image.open(p) as im:
                    assert 0<=x0 and x0+cw<=im.width and 0<=y0 and y0+ch<=im.height
                    sheet.paste(im.convert('RGB').crop((x0,y0,x0+cw,y0+ch)),(x,y))
                d.rectangle((x-1,y-1,x+cw,y+ch),outline=rule);x+=cw+12
            x+=20
    d.text((27,height-40),"Flight High   /   WebGL 2   /   1920 × 1080   /   1:1 crops   /   Y' = median pane luma (8-bit); label refers to first pair.",font=caption,fill=grey)
    sheet.save(OUT/(suffix+'.png'))

render('Glass','Stern glass  /  Low sun','Key altitude +5.66°   •   Held helm view and seven-section hull at 5.23 s. No global lighting, sky or camera change between arms.',[('Helm','low',288,240),('Broken','broken',288,240)])
render('Transom','Transom  /  Close quarter','Same low sun, closer 25° orbit. Brass ribs and trim retain their original material; drive and trim lamps are independent.',[('Aft quarter','quarter',620,500)])
render('Launch','Gallery  /  Both sides','Start posture at +56.68° solar altitude. Reverse view at +5.66° on the opposite flank.',[('Launch','launch',320,288),('Reverse','reverse',352,288)])
