"""Assemble a lossless comparison of unscaled HUD crops from the two reviewed runs."""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont
from check import BASE, check

# These are different runs at the same decisions, not a combined or synthetic game screen.
PAIRS = {'free': ('release-free-mkuq3_91','candidate-free-dmow1vcw'),
         'iron': ('release-iron-4xu9vmyb','candidate-iron-65fsg1xu')}
OUT = BASE / 'comparison.png'


def proof():
    for groups in PAIRS.values():
        assert not any(check(groups[0]).values()) and all(check(groups[1]).values())
    image = Image.new('RGB',(1152,1084),'#071321')
    draw = ImageDraw.Draw(image)
    def caption(x,y,s,size,fill='#f2f4ec',bold=False):
        font = ImageFont.truetype('C:/Windows/Fonts/segoeui' + ('b' if bold else '') + '.ttf',size)
        assert x + draw.textlength(s,font=font) < image.width-10
        draw.text((x,y),s,fill,font=font)
    caption(34,16,'First sortie   /   Keelwing',31,bold=True)
    caption(34,62,'Solo · Free sail     /     Unscaled browser captures from separate voyages     /     No input or economy changes',17,'#adc6d4')
    for x,t,c in [(34,'Flight-04-3   /   shipped','#ffcc7d'),(596,'Private build   /   proposed guidance','#86efe1')]:
        caption(x,105,t,21,c,True); draw.line((x,141,x+520,141),fill=c,width=2)
    sections = [
        (160,'First stop   ·   40 m from Iron 2, empty hold, no contract','free','18-stopped',(380,6,900,90)),
        (310,'Chart   ·   Iron 2 row still has keyboard focus after Enter','iron','13-chart-enter',(460,6,980,103)),
        (475,'Iron run paid   ·   509 cr, back at Anchorage','iron','24-bank',(460,8,980,131)),
        (655,'F1   ·   End scrolls to the mining and port instructions','free','05-guide-end',(820,185,1136,561))]
    stored = []
    for y,title,route,frame,rect in sections:
        caption(34,y,title,18,'#ddedfa',True)
        for x,run in zip((34,596), PAIRS[route]):
            with Image.open(BASE/run/'screenshots'/(frame+'.jpg')) as photo:
                crop = photo.convert('RGB').crop(rect)
            pt = x+(520-crop.width)//2,y+36
            image.paste(crop,pt)
            stored.append((pt + (pt[0]+crop.width, pt[1]+crop.height), crop.tobytes()))
    if sys.argv[1:] == ['--check']:
        with Image.open(OUT) as saved:
            assert image.size == saved.size and image.tobytes() == saved.tobytes()
    else:
        assert len(sys.argv) == 1
        with OUT.open('xb') as f:
            image.save(f,format='PNG')
    with Image.open(OUT) as saved:
        assert all(saved.crop(rect).tobytes()==data for rect,data in stored)
    print('PASS',len(stored),'unscaled, RGB-identical HUD crops:',OUT)


if __name__ == '__main__':
    proof()
