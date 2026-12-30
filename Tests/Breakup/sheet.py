"""Reference sheet from saved WebGL framebuffers. No image synthesis or retiming."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

out=Path(__file__).resolve().parents[2]/'Evidence/Breakup'
hero=Image.new('RGB',(1304,1174),'#0a1320')
draw=ImageDraw.Draw(hero)
def font(size):
    return ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',size)
def label(x,y,msg,size=16,tint='#ecf3fb'):
    draw.text((x,y),msg,font=font(size),fill=tint)
label(16,9,'BREAKUP  /  94     •     Stage-P     /     Secondhand Ghost',24)
label(16,47,'Flight  ·  CPU SwiftShader  ·  Primary WebGL canvas only  ·  First row enlarged, all other rows show the full viewport.',16,'#b9d7dd')
rows=[
 [('air-home-drain','Disabled  ·  torn fore curtain'),('air-home-lost','Air exhausted  ·  closed at loss'),('air-home-lost-cut-control','Control  ·  only the old cut restored')],
 [('coast-home-approach18','Under way  ·  before lethal shot'),('coast-home-lost','Stern hit  ·  loss tick'),('coast-home-age30','+1 s  ·  plates to the left of bow')],
 [('hit-tracked-approach18','Y tracking  ·  Ghost upper left'),('hit-tracked-lost','Lost target  ·  camera turns'),('hit-tracked-age9','+0.3 s  ·  tracking another vessel')],
 [('hit-home-boarded','Repair crew and boarder'),('hit-home-age150','+5 s  ·  rescue eligible'),('hit-home-returned','Replacement #69  ·  clean hull')]]
for j,line in enumerate(rows):
    for i,(stem,caption) in enumerate(line):
        x,y=16+i*426,83+j*272
        with Image.open(out/'frames'/(stem+'.png')) as frame:
            im=frame.convert('RGB')
            if j==0:im=im.crop((266,165,522,309))
            hero.paste(im.resize((420,236),Image.Resampling.LANCZOS),(x,y))
        label(x,y+238,caption,16,'#f7cc89' if j==0 and i==2 else '#ecf3fb')
hero.save(out/'comparison.png')
