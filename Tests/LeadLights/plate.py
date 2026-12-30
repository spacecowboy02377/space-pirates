"""Half-scale sight comparison, with the original full PNGs beside it."""
import json
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

source=Path(sys.argv[1]);a=json.loads((source/'result.json').read_bytes())
assert [s['hull'] for s in a]==['02','05','10','24'] and all(s['after']==0 for s in a)
shots=json.loads((source/'Sight/result.json').read_bytes())['frames']
assert len(shots)==4 and all(q['helmChanged']==0 and q['helmPixels']>0 for q in shots)
proof=Image.new('RGB',(1656,1090),'#071320');d=ImageDraw.Draw(proof)
def label(x,y,text,size=20,color='#94d9ce',display=False):
    file='georgiab.ttf' if display else 'consola.ttf'
    font=ImageFont.truetype('C:/Windows/Fonts/'+file,size)
    assert d.textlength(text,font=font)<801,text
    d.text((x,y),text,font=font,fill=color,anchor='lt')
label(20,19,'A clear line of fire',35,'#f8e7c6',True)
label(838,31,'KEELWING   /   TWO CREW STATIONS   /   FLIGHT',19)
for col in (0,1):
    x=20+816*col
    label(x,77,['04.1  /  Port warning across the sights','NEW  /  Approach markers at the helm only'][col],21,['#ffb48a','#88f2d4'][col])
    for y,path in [(111,['before','after'][col]+'-raid-02-672-on.png'),(577,'Sight/near-laser-'+['original','corrected'][col]+'.png')]:
        with Image.open(source/path) as im:
            assert im.size==(1600,900) if y<500 else im.size==(1280,720)
            proof.paste(im.convert('RGB').resize((800,450),Image.Resampling.LANCZOS),(x,y))
label(20,1049,'Top: incoming round at starboard watch.  Bottom: port battery.',19,'#c7dae4')
label(838,1049,'Same camera and shot.  No change to docking or damage.',19,'#c7dae4')
proof.save(source/'Sightlines.jpg',quality=95,subsampling=0)
