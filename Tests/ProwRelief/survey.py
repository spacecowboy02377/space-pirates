"""Display original controls, never modify or generate the references."""
from pathlib import Path
import json, hashlib, struct, zipfile
from PIL import Image, ImageDraw, ImageFont, ImageOps

BASE = Path(__file__).resolve().parents[2]
OUT = BASE/'Evidence/ProwRelief'
DEV = BASE/'Builds/Milestones/Solar-Cutthroats-04-4-developer.zip'
PLAY = BASE/'Builds/Milestones/Flight-04-4.zip'
FLIGHT = 'Builds/Playtest/Flight/'
KIT = ('02','05','10','24')

def emit(path, data):
    path.parent.mkdir(parents=True,exist_ok=True)
    with path.open('xb') as f: f.write(data)

def png(path, image):
    path.parent.mkdir(parents=True,exist_ok=True)
    with path.open('xb') as f: image.save(f,'PNG')

def text(size):
    return ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',size)

def main():
    locked = BASE/'Art/Locked'
    docs = json.loads((locked/'approved.json').read_bytes())
    layout=Image.new('RGB',(1840,1840),'#0d1420'); draw=ImageDraw.Draw(layout)
    columns=['LOCKED    /    front','LOCKED    /    broadside','SHIPYARD    /    bare','FITTED    /    casting']
    for x,label in enumerate(columns): draw.text((x*460+14,4),label,font=text(22),fill='#e3be7f')
    data={}
    with zipfile.ZipFile(DEV) as archive,zipfile.ZipFile(PLAY) as release:
        for i,k in enumerate(KIT):
            rec=docs[k]; row=[]
            for suffix in (['Bow.jpg','Broadside.jpg'] if k=='24' else ['front.jpg','profile.jpg']):
                p=next(a for a in rec['files'] if a.endswith('/'+suffix));row.append(locked/p)
                assert hashlib.sha256(row[-1].read_bytes()).hexdigest()==rec['files'][p]
            row.extend([BASE/f'Art/Shipyard/Renders/{k}_bow.png',BASE/f'Art/FittedFleet/Renders/{k}_casting.png'])
            for j,p in enumerate(row):
                im=ImageOps.contain(Image.open(p).convert('RGBA'),(450,408),Image.Resampling.LANCZOS)
                layout.paste(im,(460*j+(460-im.width)//2,450*i+40+(408-im.height)//2),im)
            draw.text((14,450*i+446),f'{k}   {rec["name"]}    /    {rec["source"]}',font=text(18),fill='white')
            file=f'Art/Heraldry/{k}/{k}.glb'; blob=archive.read(file)
            assert blob==(BASE/file).read_bytes()
            d=json.loads(blob[20:20+struct.unpack_from('<I',blob,12)[0]])
            nodes=[o['name'] for o in d['nodes'] if 'name' in o]
            def count(side):
                return sum(d['accessors'][p['indices']]['count']//3 for m in d['nodes'] if 'mesh' in m and m['name'].startswith(side) for p in d['meshes'][m['mesh']]['primitives'])
            checks={}
            for art,folder in [('Shipyard',''),('ShipLOD','lod/')]:
                src=f'Art/{art}/Web/{k}.glb'; asset=release.read(FLIGHT+f'hull/{folder}{k}.glb');assert asset==archive.read(src)==(BASE/src).read_bytes();checks[art]=hashlib.sha256(asset).hexdigest()
            data[k]={'nodes':nodes,'bow':count('Bow_'),'stern':count('Stern_'),'refs':[p.relative_to(BASE).as_posix() for p in row],'glb_sha256':checks}
    print(json.dumps(data,indent=2));emit(OUT/'survey.json',json.dumps(data,indent=2).encode());png(OUT/'survey.png',layout)
if __name__=='__main__':main()
