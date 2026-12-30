"""Generate overview, proof plates and import manifest from finished meshes and camera outputs."""
import json,random
from PIL import Image,ImageDraw,ImageFont,ImageEnhance
import numpy as np
from forge import NAMES,HERE,DEST,PARTS
from exchange import parse_fleet

R=HERE/'Renders'; WHITE=(254,243,219); AMBER=(230,156,101); BRIGHT=(133,233,233); DIM=(152,175,196); DARK=(6,13,24)
ROLES={2:'ROLL-FIGHTING FRIGATE',5:'PURSUIT XEBEC',10:'RIGGING CUTTER',24:'DECOY GALLEON'}
TINT={2:(15,79,105),5:(61,48,91),10:(37,56,83),24:(57,42,93)}
def label(im,at,text,size,col=WHITE,face='consola',anchor='la'):
    f=ImageFont.truetype('C:/Windows/Fonts/'+face+'.ttf',size)
    ImageDraw.Draw(im).text(at,text,font=f,fill=col,anchor=anchor)

def panel(im,xy,size,d,cam):
    w,h=size; x0,y0=xy; rng=random.Random(d+w+h); xx=(np.arange(w,dtype='f')/w-.46)[None,:]; yy=(np.arange(h,dtype='f')/h-.49)[:,None]
    fade=np.exp(-(xx*xx+yy*yy)*4.2); base=np.array((4.,13.,26.),'f'); bg=base+fade[:,:,None]*(np.array(TINT[d],'f')-base)
    bg+=np.random.default_rng(d).normal(0,1.09,(h,w,1)).astype('f')
    image=Image.fromarray(bg.clip(0,255).astype('uint8')); dr=ImageDraw.Draw(image)
    for i in range(int(w*h*.000145)):
        x,y=rng.randrange(w),rng.randrange(h); power=rng.choice([.12,.09,.21,.26,.34,.62]); color=tuple(round(lerp) for lerp in (power*99+14,power*135+44,power*174+71))
        dr.point((x,y),color)
        if power>.5: dr.point((x+1,y),color); dr.point((x,y+1),color)
    with Image.open(R/('%02d_%s.png'%(d,cam))) as cut:
        cut=cut.convert('RGBA'); rect=cut.getchannel('A').getbbox(); cut=cut.crop(rect)
        cut.thumbnail((round(w*.945),round(h*.926)),Image.Resampling.LANCZOS)
        image.paste(cut,((w-cut.width)//2,(h-cut.height)//2),cut)
    im.paste(image,xy)

def main():
    catalog=[]; grid=Image.new('RGB',(3200,2450),DARK)
    label(grid,(72,49),'Solar Cutthroats',82,WHITE,'georgia')
    label(grid,(3127,87),'SHIPYARD    /    HERO FLEET                            02   05   10   24',29,BRIGHT,anchor='ra')
    for i,(d,title) in enumerate(NAMES.items()):
        name='%02d'%d; mb=DEST/(name+'.bytes'); glb=HERE/'Web'/(name+'.glb')
        mats,parts=parse_fleet(mb.read_bytes()); cloud=np.vstack([p for g,id,mi,p,*rest in parts]); curtains=[b[1] for b in parts if b[1].startswith('Curtain')]
        stats={'design':d,'name':title,'role':ROLES[d],'resource':'Fleet/'+name,'web':'Web/'+name+'.glb','drawBatches':len(parts),'curtains':curtains,
               'vertices':len(cloud),'triangles':sum(len(b[-1]) for b in parts),'unityBounds':np.round([cloud.min(axis=0).astype('d'),cloud.max(axis=0).astype('d')],4).tolist(),
               'glbBytes':glb.stat().st_size,'resourceBytes':mb.stat().st_size,'groups':{g:[b[1] for b in parts if b[0]==g] for g in PARTS}}
        catalog.append(stats)
        x=72+(i%2)*1544; y=182+(i//2)*1124
        panel(grid,(x,y),(1512,986),d,'beauty')
        label(grid,(x+4,y+1004),name+'   /   '+title,47,WHITE,'georgia'); label(grid,(x+1510,y+1023),ROLES[d],25,BRIGHT,anchor='ra')
        plate=Image.new('RGB',(3200,2250),DARK)
        label(plate,(65,46),name+'    /    '+title,83,WHITE,'georgia'); label(plate,(3134,65),'SOLAR CUTTHROATS    /    '+ROLES[d],32,BRIGHT,anchor='ra')
        label(plate,(3134,115),'SHIPYARD    /    PRODUCTION MESH    /    ORTHOGRAPHIC',24,DIM,anchor='ra')
        panel(plate,(63,198),(2021,1301),d,'beauty'); label(plate,(65,1522),'A    /    WEATHER SIDE',28,BRIGHT)
        for j,(cam,caption) in enumerate([('bow','BOW'),('stern','STERN')]):
            a=2110+j*521; panel(plate,(a,198),(503,1301),d,cam); label(plate,(a,1522),('B' if not j else 'C')+'    /    '+caption,28,BRIGHT)
        with Image.open(R/(name+'_deck.png')) as overhead:
            cut=overhead.crop(overhead.getchannel('A').getbbox()).transpose(Image.Transpose.ROTATE_90)
            cut.thumbnail((1920,493),Image.Resampling.LANCZOS); plate.paste(cut,(75+(1998-cut.width)//2,1604+(500-cut.height)//2),cut)
        label(plate,(65,2141),'D    /    PLAN',28,BRIGHT)
        label(plate,(2130,1638),'MESH   /   %02d'%d,30,AMBER)
        for j,(key,k) in enumerate([('TRIANGLES',stats['triangles']),('VERTICES',stats['vertices']),('RENDER BATCHES',len(parts)),('SOLAR CURTAINS',len(curtains)),('DAMAGE ROOTS',len(PARTS))]):
            label(plate,(2130,1722+j*79),key,32,DIM); label(plate,(3084,1722+j*79),format(k,','),34,WHITE,anchor='ra')
        plate.save(R/(name+'_plate.jpg'),quality=94,subsampling=0)
    grid.save(R/'Fleet.jpg',quality=94,subsampling=0)
    (HERE/'catalog.json').write_text(json.dumps(catalog,indent=2)+'\n',encoding='utf-8')
if __name__=='__main__': main()
