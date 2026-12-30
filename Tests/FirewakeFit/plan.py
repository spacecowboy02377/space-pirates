"""Plot two saved contacts in plan, with the ship hidden. Labels use check.py's 3D results."""
import hashlib
import json
from math import cos, sin
from PIL import Image, ImageDraw, ImageFont
from check import OUT, CASES, TARGET, models, np

S = 2
W,H = 680,370
SCALE = 300
GOLD, FOG, SKY, RED = '#ffcd83','#d8e3ec','#62e5da','#ff8069'
BG,FIELD = '#0a1119','#121f2e'
page = Image.new('RGB',(S*1440,S*1064),BG)


def label(layer,xy,text,size=19,ink=FOG,font='consola',anchor='lm'):
    layer.text(tuple(S*a for a in xy),text,fill=ink,anchor=anchor,
               font=ImageFont.truetype('C:/Windows/Fonts/'+font+'.ttf',S*size))


def scanner(sample):
    # Same box as the Flight scan. Show its four footprint corners.
    t=sample['frame']; c,s=cos(.044*t),sin(.044*t)
    offset=.84*sin(.21*t)
    corners = [(-1.19,offset-.016),(-1.19,offset+.016),(1.19,offset+.016),(1.19,offset-.016)]
    return np.array([sample['outlet']+np.array([-c*x+s*y,0,-s*x-c*y]) for x,y in corners])


def panel(mesh,measure,blade):
    tile = Image.new('RGB',(W*S,H*S),FIELD)
    pen = ImageDraw.Draw(tile)
    foot = CASES['walk_stops'][0]
    case = next(r for r in CASES['scanner_contacts'] if r['frame']==8505)
    center = foot if blade else case['outlet']
    env = measure['envelopes_m']
    radius = env['captain_bind_radius' if blade else 'scanner_radius']
    def xy(p):
        return (round(S*(111+SCALE*(center[0]-p[0]))),round(S*(261-SCALE*(p[2]-center[2]))))
    for i in range(-2,10):
        x = S*(111+75*i); y = S*(261+75*i)
        pen.line((x,0,x,S*H),fill='#1d3041',width=S)
        pen.line((0,y,S*W,y),fill='#1d3041',width=S)
    # No height clipping: all relief depths and all y positions contribute.
    for name,_,p,f in models.glb(mesh):
        if name!='Bow_Firewake_Umber': continue
        tri=p[f]
        for a in tri[(tri[:,:,0].max(1)<0)&(tri[:,:,2].min(1)<center[2]+1.1)]:
            pen.polygon([xy(v) for v in a],fill='#af7045')
    for name,_,p,f in models.glb(mesh):
        if not name.startswith('Bow_') or name.endswith('Umber'): continue
        tri=p[f]
        for a in tri[(tri[:,:,0].max(1)<0)&(tri[:,:,2].min(1)<center[2]+1.1)]:
            pen.polygon([xy(v) for v in a],fill=GOLD)
    x,y = xy(center);r = round(S*SCALE*radius)
    for angle in range(-52,16,3):
        pen.arc((x-r,y-r,x+r,y+r),angle,angle+1.9,fill=SKY,width=2*S)
    if blade:
        for _,mat,p,f in models.captain_model():
            for face in p[f]+foot:
                pen.polygon([xy(v) for v in face],fill=SKY if mat in ('ice','steel') else '#327e87')
        witness = CASES['deck_contacts'][0]['point']
        count = sum(r['client']=='Flight' for r in measure['bind_hits'])
        caption = 'BLADE  /  FORWARD STOP'
        detail = 'Ice + steel contact' if count else 'Clear at both stops'
    else:
        points = scanner(case)
        pen.polygon([xy(v) for v in points],fill=SKY)
        witness = points[:2].mean(0)
        count = next(d['hit'] for d in measure['flight']['scanner'] if d['frame']==case['frame'])
        caption = 'SCANNER  /  FLIGHT 8505'
        detail = 'Bar contacts crest' if count else 'Clear through full sweep'
    pen.ellipse((x-6*S,y-6*S,x+6*S,y+6*S),fill=BG,outline=SKY,width=S*2)
    x,y=xy(witness)
    pen.ellipse((x-19*S,y-19*S,x+19*S,y+19*S),outline=RED if count else SKY,width=2*S)
    pen.rectangle((0,0,341*S,76*S),fill=BG)
    label(pen,(16,19),caption,18,GOLD)
    label(pen,(16,50),detail,19,RED if count else SKY)
    return tile


def main():
    pen = ImageDraw.Draw(page)
    label(pen,(28,44),'10    /    Firewake deck clearance',40,'#ffebc5','georgia')
    label(pen,(1410,48),'SHEARWATER     /     PORT CHEEK     /     PLAN',19,GOLD,anchor='rm')
    label(pen,(28,99),'Bow up, outboard right. Hull hidden. Gold = crest footprint. Teal = equipment and its sweep about the marked pivot.',18)
    for i,(tag,path) in enumerate((('before',OUT/'before.glb'),('after',TARGET))):
        x = 28+704*i
        result = json.loads((OUT/'before.json' if not i else OUT.parent/'Fairlead/fit.json').read_bytes())
        assert hashlib.sha256(path.read_bytes()).hexdigest()==result['glb_sha256']
        label(pen,(x,155),('01   /   ORIGINAL RETURNS','02   /   GUNWALE REFIT')[i],22,GOLD)
        for j,blade in enumerate((True,False)):
            page.paste(panel(path,result,blade),(S*x,S*(184+392*j)))
    label(pen,(28,991),'Contact labels come from mesh tests, not projected overlap. Each grid square is 0.25 m.',18)
    label(pen,(28,1026),'Top: captain in Flight bind pose. Bottom: rotating scanner at the recorded port repair socket.',18)
    page.resize((1440,1064),Image.Resampling.LANCZOS).save(OUT.parent/'Fairlead/clearance.png')


if __name__=='__main__':
    main()
