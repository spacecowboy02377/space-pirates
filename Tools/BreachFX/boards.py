"""Label and arrange real frames only. No effects are painted on the game shots."""
from pathlib import Path
import json
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[2] / 'Evidence' / 'BreachFX'
rows = {s['name']: s for s in json.loads((OUT/'render.json').read_text())['samples']}
FONTS = Path('C:/Windows/Fonts')
INK, FG, MUTED, AQUA, GOLD = '#070F19', '#F7F4E9', '#9BB9CE', '#67F8DE', '#FFBC6D'

def font(size, mono=False):
    return ImageFont.truetype(str(FONTS/('consola.ttf' if mono else 'bahnschrift.ttf')), size)

def label(d, x, y, text, color=FG, size=24, mono=False, anchor='lt'):
    d.text((x,y),text,fill=color,font=font(size,mono),anchor=anchor)

def paste(im, x, y, w, name, view='flight'):
    with Image.open(OUT/f'{name}-{view}.png') as img:
        im.paste(img.convert('RGB').resize((w,w*9//16),Image.Resampling.LANCZOS),(x,y))

def header(im, title, aside):
    d = ImageDraw.Draw(im)
    label(d,32,24,'SOLAR  /  CUTTHROATS     +     DAMAGE CONTROL',AQUA,19,True)
    label(d,32,57,title,FG,40)
    label(d,im.width-32,71,aside,MUTED,18,True,'rt')
    return d

def story():
    frames = [
        ('hull-24','Open breach','Ice crystals and metal vent outboard.'),
        ('low-pressure','Pressure falling','The jet shortens as gas escapes.'),
        ('weave','Nanite weld','The tool traces a honeycomb while air still flows.'),
        ('inside','Inner seal','The jet stops. The cabin starts to refill.'),
        ('refilled','Cabin pressure restored','The reserve air and outer hull are still depleted.'),
        ('scar','Exterior scar','Amber stitches mark the missing plate.'),
        ('outside','Outer repair','The deck socket guides the second weld.'),
        ('restored','Hull restored','No scar, tool or jet remains.')]
    im=Image.new('RGB',(1528,2138),INK)
    d=header(im,'One broadside, two repairs','24   /   SECONDHAND GHOST     •     FLIGHT TEST  /  WEBGL 2')
    for i,(name,title,sub) in enumerate(frames):
        x=32+(i%2)*744;y=125+(i//2)*497
        paste(im,x,y,720,name)
        color=GOLD if i in (0,1,5) else AQUA
        label(d,x,y+418,f'{i+1:02}',color,24,True)
        label(d,x+44,y+418,title,FG,26)
        label(d,x+718,y+418,f"CABIN  {rows[name]['pressure']:5.1f}%",color,21,True,'rt')
        label(d,x+44,y+450,sub,MUTED,19)
    im.save(OUT/'Damage-control.jpg',quality=94,subsampling=0)

def compare():
    selection=[('hull-02','01   /   LEAK    ·    KEELWING'),('weave','02   /   CABIN WELD    ·    SECONDHAND GHOST'),
               ('inside','03   /   TEMPORARY SEAL'),('scar','04   /   EXPOSED PLATING'),('outside','05   /   WEATHER DECK REPAIR')]
    im=Image.new('RGB',(1824,2047),INK);d=header(im,'Breach FX   /   matched cameras','ALL THREE COLUMNS RENDERED IN WEBGL 2')
    for i,text in enumerate(['EXISTING DAMAGE','+  THREE.JS EFFECTS','+  UNITY GEOMETRY REPLAY *']):
        label(d,32+i*592,120,text,AQUA if i else GOLD,21,True)
    for i,(name,title) in enumerate(selection):
        y=163+i*366
        label(d,32,y,title,MUTED,18,True)
        for j,view in enumerate(['before','flight','managed']):
            paste(im,32+j*592,y+26,576,name,view)
    label(d,32,2006,'* The last column uses the C# vertex stream and procedural atlas, not a Unity player or HDRP capture.',GOLD,20)
    im.save(OUT/'Comparison.jpg',quality=94,subsampling=0)

if __name__=='__main__':
    story();compare();print(OUT/'Damage-control.jpg',OUT/'Comparison.jpg')
