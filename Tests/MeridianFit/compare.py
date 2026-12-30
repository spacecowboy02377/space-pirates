"""Compare visible pixels on identical depth-tested CPU views of the real source GLBs."""
import sys
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'Evidence/MeridianFit'
sys.path.insert(0,str(ROOT/'Art/Heraldry/02'))
import proof


def main():
    _, ship = proof.read_glb(proof.SHIP)
    width, height = 864, 676
    sheet = Image.new('RGB',(2*width+54,2*height+148),'#08111d')
    draw = ImageDraw.Draw(sheet)
    def text(x,y,title,color='#f6f0e4',size=21):
        path = Path('C:/Windows/Fonts/consola.ttf')
        font = ImageFont.truetype(str(path),size) if path.exists() else ImageFont.load_default(size=size)
        draw.text((x,y),title,font=font,fill=color)
    text(20,15,'02   /   KEELWING     •     THE MERIDIAN BIRD     /     SOURCE MESHES AT IDENTITY','#66dbe9',23)
    areas = {}
    for col,(name,path) in enumerate([('Original',OUT/'original.glb'),('Refit',proof.KIT)]):
        _, kit = proof.read_glb(path)
        x = 18 + col*(width+18)
        text(x,55,f"{name.upper()}   /   {sum(len(k[4]) for k in kit):,} triangles",'#f5ce83')
        for row,(az,el) in enumerate([(5,-7),(34,-13)]):
            y = 90 + row*(height+12)
            image, mask = proof.render(ship+kit,[0,-.4,19.4],7.8,az,el,width,height)
            areas.setdefault(str(az),{})[name] = int((mask==2).sum())
            sheet.paste(image,(x,y))
    text(18,2*height+113,'DEPTH TESTED   /   5° FORE, 34° QUARTER   /   IDENTICAL CAMERAS AND 7.8 m VIEW WIDTH','#9dafc3',18)
    sheet.save(OUT/'comparison.png')
    (OUT/'coverage.json').write_text(json.dumps(areas,indent=2))
    print('Visible samples:',areas)
    for angle,a in areas.items():
        assert a['Refit'] >= .9*a['Original'], f'{angle}° silhouette lost'


if __name__=='__main__':
    main()
