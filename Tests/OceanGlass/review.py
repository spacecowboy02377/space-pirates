"""Gather actual captured frames without regrading. Labels outside all crops."""
import json
import sys
from PIL import Image, ImageDraw, ImageFont
from fixture import OUT


def make(name, label, cases, w=560, crop=True, delta=False):
    d=(OUT/name).resolve(); assert d.parent==OUT
    manifest=json.loads((d/'views.json').read_text())
    cols=['A','B']+(['delta'] if delta else [])
    sheet=Image.new('RGB', (len(cols)*(w+10)+10,len(cases)*(w//3 if crop else w*9//16)+len(cases)*39+54),'#0b1019')
    draw=ImageDraw.Draw(sheet)
    font=ImageFont.load_default(16); small=ImageFont.load_default(13)
    receipt=json.loads((d/'receipt.json').read_text())
    tag='04.4' if receipt['rebuiltJS']==receipt['retailJS'] else 'Live'
    for i,t in enumerate([tag+'   /   Stock','OceanGlass   /   Candidate','Delta   /   brighter coral, darker cyan, 5x'][:len(cols)]):
        draw.text((13+i*(w+10),10),t,fill='#90dce6',font=font)
    y=42
    for key in cases:
        desc=manifest[key]['meta']['args']; header=key+'   |   '+('recorded free launch' if not desc else f'{abs(desc[0])} deg {"W" if desc[0]<0 else "E"}, {abs(desc[1])} deg {"S" if desc[1]<0 else "N"}    t = {desc[2]}s    R = {desc[3]}m')
        draw.text((13,y),header,fill='#ecdfba',font=small);y+=22
        for i,c in enumerate(cols):
            im=Image.open(d/f'{key}-{c}.png').convert('RGB');a,b=im.size
            if crop:
                cx,cy=a//2,round((1-manifest[key]['meta']['spot'][1])*b/2) if desc else int(b*.7)
                cy=min(b-w//6,max(w//6,cy));im=im.crop((cx-w//2,cy-w//6,cx+w//2,cy-w//6+w//3))
            else: im=im.resize((w,w*9//16),Image.Resampling.LANCZOS)
            sheet.paste(im,(10+i*(w+10),y))
        y+=im.height+17
    sheet.save(d/(label+'.png'))


def motion(name):
    d=(OUT/name).resolve();assert d.parent==OUT
    sheet=Image.new('RGB',(1192,1132),'#0b1019');draw=ImageDraw.Draw(sheet)
    f=ImageFont.load_default(16);small=ImageFont.load_default(13)
    for i,step in enumerate((0,24,47)):
        draw.text((13+394*i,10),'Frame '+str(step),font=f,fill='#90dce6')
    for j,(key,title) in enumerate([('pan','Pacific  /  pan'),('coast','Baja  /  orbit'),('inland','Inland  /  orbit')]):
        y=42+j*360
        draw.text((13,y),title+'      Above: live stock      Below: candidate',font=small,fill='#ecdfba')
        for i,step in enumerate((0,24,47)):
            im=Image.open(d/f'{key}-{step}.png').convert('RGB')
            for arm in (0,1):
                sheet.paste(im.crop((384*arm,32,384*arm+384,192)),(10+i*394,y+22+164*arm))
    sheet.save(d/'Motion.png')


if __name__=='__main__':
    name=sys.argv[1]
    make(name,'Detail',['Pacific','Baja','Desert','Overcast','Cities'],552,delta=False)
    make(name,'Orbit',['Launch','Baja','Pacific','Cities'],624,False)
    make(name,'Range',['Atlantic','DateLine','Greenland','Coast','Grazing','Terminator'],552)
    make(name,'Lean',['PacificLean','BajaLean','CitiesLean'],552)
    if (OUT/name/'coast-0.png').exists():motion(name)
