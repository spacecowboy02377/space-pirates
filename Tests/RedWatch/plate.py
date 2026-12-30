"""Player instruction card. Only crop real renders; keep callouts in the margins."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

INK, PAPER, BRASS, RULE = '#08131e', '#f3eddf', '#dfbd82', '#30505c'
STATES = [
    ('breach', (185, 87), '#ff927b', '01  /  OPEN', 'Stay for 3 seconds', 'H opens Repairs. Select the leak.', 'Stay until the tool takes over.'),
    ('weaving', (322, 139), '#76dcff', '02  /  HANDS FREE', '15 seconds to seal', 'The robot is welding. You can go.', 'Air still escapes until it finishes.'),
    ('sealed', (185, 87), '#76e7c7', '03  /  SEALED', 'Check the hull', 'The cabin is holding pressure.', 'Fix the outer skin outside or dock.'),
]


def draw_plate(source):
    metrics = json.loads((source/'metrics.json').read_text())
    assert not metrics['errors'] and not metrics['equal']
    records = {(c['name'], c['quality']):c for c in metrics['captures']}
    assert len(records) == 18
    for tier in (0, 1, 2):
        assert records['breach', tier]['red'] > 0 and records['weaving', tier]['blue'] > 0
        assert records['sealed', tier]['changed'] == records['sealed', tier]['limb']
    pad, gap, width, height = 48, 20, 512, 434
    sheet = Image.new('RGB', (pad*2 + width*3 + gap*2, 810), INK)
    d = ImageDraw.Draw(sheet)
    def text(x, y, s, size, colour=PAPER, font='consola', room=width, anchor='lt'):
        face = ImageFont.truetype('C:/Windows/Fonts/'+font+'.ttf', size)
        assert d.textlength(s, font=face) <= room, s
        d.text((x,y),s,font=face,fill=colour,anchor=anchor)
    end = sheet.width-pad
    text(pad, 32, 'SOLAR CUTTHROATS   /   DAMAGE CONTROL', 24, BRASS, room=760)
    text(end, 32, '02  KEELWING   /   PORT BATTERY 2', 24, BRASS, room=620, anchor='rt')
    d.line((pad, 73, end, 73), RULE, 2)
    text(pad, 99, 'Reading a hull breach', 48, PAPER, 'georgiab', 920)
    text(end, 118, 'FLIGHT   /   IN-ENGINE REPLAY', 21, '#91adb8', room=600, anchor='rt')
    crops = []
    for i, (stem, (x,y), colour, stage, title, first, second) in enumerate(STATES):
        left = pad+i*(width+gap)
        path = source/(stem+'.png')
        with Image.open(path) as im:
            assert im.size == (1280,720)
            crop = im.convert('RGB').crop((x,y,x+width,y+height))
        sheet.paste(crop, (left,176))
        crops.append((left,crop.tobytes(),sha256(path.read_bytes()).hexdigest()))
        d.rectangle((left,610,left+width-1,614),colour)
        text(left,636,stage,25,colour,'consolab')
        text(left,680,title,32,PAPER,'georgiab')
        text(left,733,first,23)
        text(left,766,second,23)
    return sheet, crops


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('renders',type=Path)
    p.add_argument('image',type=Path)
    p.add_argument('--check',action='store_true')
    args=p.parse_args()
    result,crops=draw_plate(args.renders)
    if not args.check:
        with args.image.open('xb') as file:
            result.save(file,format='PNG')
    with Image.open(args.image) as im:
        assert im.size==result.size and im.tobytes()==result.tobytes()
        for left,pixels,stamp in crops:
            assert im.crop((left,176,left+512,610)).tobytes()==pixels
            print('PASS unscaled crop:',stamp)
