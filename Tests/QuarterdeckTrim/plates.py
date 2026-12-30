"""Native-pixel A/B crops only; captions in the margins, no grading or retouching."""
from pathlib import Path
import sys, json, re
from PIL import Image, ImageDraw, ImageFont
from lab import OUT, sha

navy='#071522';line='#325367';gold='#ffc877';aqua='#7ddad9';ice='#f0f0e4';fog='#a4b9c8'
fonts=Path('C:/Windows/Fonts')
def font(size,face='bahnschrift'):return ImageFont.truetype(str(fonts/(face+'.ttf')),size)
def plate(root,file,title,tag,rows):
    f=root/'Frames';caps=json.loads((f/'readings.json').read_bytes())['arms']
    w=752;x0=42;x1=x0+w+16;W=x1+w+x0;H=142+sum(h+50 for _,_,_,h,_,_ in rows)+56
    page=Image.new('RGB',(W,H),navy);draw=ImageDraw.Draw(page)
    def text(x,y,s,px,ink,face='bahnschrift',side='lm'):
        draw.text((x,y),s,font=font(px,face),fill=ink,anchor=side)
    text(x0,30,'SOLAR CUTTHROATS     /     WEATHER DECK                                    '+tag,17,aqua)
    text(W-x0,30,'FLIGHT   /   HIGH   /   1920 × 1080',17,fog,side='rm')
    text(x0,78,title,46,ice,'constanb')
    for x,ink,which in [(x0,fog,'A     /     BEFORE     ·     04.3'),(x1,gold,'B     /     AFTER     ·     QUARTERDECK')]:
        draw.line((x,112,x+w-1,112),fill=ink,width=2);text(x,134,which,19,ink)
    top=156
    for case,cx,y,h,caption,detail in rows:
        for x,arm in [(x0,'before'),(x1,'after')]:
            p=f/f'{case}-{arm}.png';assert sha(p)==caps[arm]['images'][case]['png']
            with Image.open(p) as image:
                assert image.size==(1920,1080) and cx>=w//2 and cx+w//2<=1920 and y+h<=1080
                page.paste(image.crop((cx-w//2,y,cx+w//2,y+h)),(x,top))
        top+=h; text(x0,top+21,caption,20,ice);text(x1,top+21,detail,19,gold)
        top+=50
    draw.line((x0,top-3,W-x0,top-3),fill=line)
    text(x0,top+18,'Matched camera and simulation     /     1:1 crops from unmodified gameplay frames',16,fog)
    text(W-x0,top+18,'PRIVATE PROTOTYPE',16,aqua,side='rm')
    page.save(root/file)

if __name__=='__main__':
    label=sys.argv[1];assert re.fullmatch('[a-zA-Z0-9_-]+',label);d=OUT/label
    plate(d,'Quill.png','The privateer’s mark','I    •    INLAY  &  FITTINGS',[
        ('Bow',960,162,692,'10   /   SHEARWATER     •     Foredeck','Split brass quills follow the taper. The lit course marks stay clear.'),
        ('Aft',960,428,364,'05   /   SILK KNIFE     •     Aft watch','Paired hemp falls run through brass fairleads beside the sockets.')])
    plate(d,'Hatch.png','From the hatch to the rail','II    •    ON FOOT',[
        ('Deck',960,119,728,'02   /   KEELWING     •     At the airlock','Oak fillets carry the line forward from the existing compass.'),
        ('Repair',842,166,598,'24   /   SECONDHAND GHOST     •     Two breaches','The leak ring and the active tool remain distinct on the red timber.')])
    plate(d,'Service.png','A clear line to the repair','III    •    SERVICE',[
        ('AtSocket',832,415,478,'10   /   SHEARWATER     •     Approach with E available','The socket, segmented ring and prompt remain visible.'),
        ('Robot',832,415,478,'10   /   SHEARWATER     •     Hands free','The robot takes over at the same socket after installation.')])
    print('Three matched native-scale proof plates:',d)
