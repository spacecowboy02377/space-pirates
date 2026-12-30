"""Make a first-watch contact sheet from verified, unretouched browser crops."""
import hashlib
import json
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

base = Path(__file__).resolve().parents[2]/'Evidence/AirWindow'
label = sys.argv[1] if len(sys.argv)>1 else 'candidate'
assert label.replace('-','').isalnum()
out = base/label
report = json.loads((out/'browser.json').read_bytes())
assert report['pass'] and report['after']==label and not report['errors']
# Verify all saved screenshots against the renderer's report before choosing crops.
for name, digest in report['screens'].items():
    assert hashlib.sha256((out/name).read_bytes()).hexdigest()==digest, name
    with Image.open(out/name) as image:
        assert image.size==((800,500) if name.startswith('800-') else (1280,720)), name
        image.verify()
print('Verified',len(report['screens']),'screens and',len(report['samples']),'renders;',report['alarms']['cases'],'alarm boundaries')

bg, panel, rule = '#071522', '#0c2032', '#284457'
white, text, cyan, gold, red = '#fff4d9','#dbe6ed','#70e4e3','#e6bf80','#ff9d88'
canvas = Image.new('RGB',(1120,1186),bg)
draw = ImageDraw.Draw(canvas)
face = lambda file,size:ImageFont.truetype(file+'.ttf',size)
mono, title, body, head, small = face('consolab',18),face('georgiab',44),face('segoeui',21),face('segoeuib',24),face('segoeui',17)

def line(x,y,s,font,color,width):
    bounds=draw.textbbox((x,y),s,font=font,anchor='lt')
    assert bounds[2]<=x+width and bounds[3]<=canvas.height,(s,bounds)
    draw.text((x,y),s,font=font,fill=color,anchor='lt')

def crop(x,y,name):
    file='800-'+name+'.png'
    assert file in report['screens']
    row=next(s for s in report['samples'] if s['name']==name and s['width']==800)
    for el in ['alarm','advice']:
        l,t,w,h=row['rects'][el];assert 232<=l and 38<=t and l+w<=568 and t+h<=106,(name,el,row['rects'][el])
    with Image.open(out/file) as frame:
        strip=frame.crop((232,38,568,106)).resize((504,102),Image.Resampling.LANCZOS)
        canvas.paste(strip,(x,y))
    draw.rectangle((x-1,y-1,x+504,y+102),outline=rule)

line(40,32,'SOLAR CUTTHROATS   /   04.4   /   FIRST WATCH',mono,cyan,1040)
line(40,69,'When should I go below?',title,white,1040)
line(40,134,'Press 2 to refill your suit. If you leave during placement, the repair stops.',body,text,1040)
draw.line((40,182,1080,182),fill=rule,width=2)
line(40,205,'04.4   /   EMPTY SUIT',mono,red,504)
line(576,205,'PRIVATE PATCH   /   SAME TICK',mono,cyan,504)
crop(40,237,'old-dry-hurt');crop(576,237,'dry-hurt')
line(40,361,'At zero air, the old alarm still says to hold. Here the player has already lost 5.2 HP.',body,text,1040)
rows=[('board-critical','01   /   Boarding a rival',[
    '2 refills you on their lower deck. B takes you',
    'home. If you are the last boarder, B can',
    'end surrender talks.']),
    ('keel-offer','02   /   At the keel',[
    'With 5.5 s in your tank, a 3 s placement',
    'leaves 2.5 s. Allow 2 s to get below.',
    'Walking to the breach costs air too.']),
    ('keel-free','03   /   Once the robot starts',[
    'Press 2 now. The robot works for 15 s on',
    'its own. The leak still drains the ship until',
    'the robot seals it.']),
    ('pressure-tie','04   /   If the seal is too late',[
    'The ship spends air before the seal closes.',
    'A tie loses the ship. Going below refills you;',
    'dock if you can to restore the reserve.'])]
for i,(frame,heading,lines) in enumerate(rows):
    y=414+i*164
    draw.rectangle((24,y,1096,y+153),fill=panel)
    crop(40,y+26,frame)
    line(576,y+16,heading,head,gold,504)
    for j,s in enumerate(lines):line(576,y+56+j*28,s,body,text,504)
draw.line((40,1089,1080,1089),fill=rule,width=2)
line(40,1111,'Even at 0 kPa, a cabin can refill your suit while that hull has reserve gas.',body,cyan,1040)
line(40,1152,'Magnified HUD crops from 800 × 500 Flight captures. Separate examples, not a continuous run.',small,text,1040)
path=out/'first-watch.png'
canvas.save(path)
print(path,hashlib.sha256(path.read_bytes()).hexdigest())
