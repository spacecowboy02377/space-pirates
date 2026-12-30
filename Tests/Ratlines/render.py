"""Registered CPU inspections. Opaque shipping triangles only, with the original albedo maps."""
from study import *
from PIL import Image, ImageDraw, ImageFont
from raster import merge,raster
import io
import importlib.util

spec=importlib.util.spec_from_file_location('fleet_proof',ROOT/'Tests/ShipLOD/proof.py')
proof=importlib.util.module_from_spec(spec); spec.loader.exec_module(proof)
INK='#0b1320'; GOLD='#f9c980'; TEXT='#f0e9da'; DIM='#aac2d4'; SEA='#78dbc8'
PAPER=OUT/'plates'


def label(im,pos,text,size=22,color=TEXT,face='seguisb'):
    ImageDraw.Draw(im).text(pos,text,font=ImageFont.truetype('C:/Windows/Fonts/'+face+'.ttf',size),fill=color,anchor='lt')


def unit(a):
    return np.asarray(a,float)/np.linalg.norm(a)


class Craft:
    def __init__(self,root,key,far=False):
        path=root/('Art/ShipLOD/Fleet' if far else 'Unity/Assets/Resources/Fleet')/(key+'.bytes')
        mats,rows=parse_fleet(path.read_bytes())
        self.p,self.f,self.mat=merge(rows)
        self.maps={i:np.asarray(Image.open(io.BytesIO(m[-1])).convert('RGB')) for i,m in enumerate(mats) if m[-1]}
        self.n=np.vstack([r[4] for r in rows]); self.uv=np.vstack([r[5] for r in rows])
        self.colors=np.float32([m[1] for m in mats]);self.emit=np.float32([m[4] for m in mats])
        self.metal=np.float32([m[2] for m in mats]);self.gloss=np.float32([m[3] for m in mats])

    def paint(self,direction,center,extent,size=(800,430),ss=2):
        matrix,default,auto=proof.frame(direction,self.p)
        right,down,eye=matrix.T; w,h=np.multiply(ss,size).tolist()
        mid=default if center is None else np.dot(center,matrix[:,:2])
        ppm=w/(extent or auto*1.06)
        pos=self.p@matrix
        pos[:,:2]=(pos[:,:2]-mid)*ppm+[w/2,h/2]
        px,ix,bary=raster(pos,self.f,w,h)
        depth=np.full(w*h,-9999.,np.float32)
        depth[px]=np.einsum('ij,ij->i',bary,pos[self.f[ix],2])
        z=depth.reshape(h,w); occ=np.zeros_like(z)
        for dx,dy in [(-1,0),(0,-1),(1,0),(0,1),(-3,-2),(2,-3),(3,2),(-2,3),(-5,6),(-6,-5),(6,5),(5,-6)]:
            dz=np.roll(z,(dy*ss,dx*ss),(0,1))-z
            scale=ss*np.hypot(dx,dy)/ppm
            occ+=np.clip(dz/scale-.42,0,1)*np.clip(1-dz/(scale*4+.33),0,1)
        ao=1-.056*occ.ravel()[px]; del z,depth,occ
        # Warm key and sky fill, dull reflected rim; no added lights or shader changes in either build.
        key=unit(eye*.50-right*.65-down*.73); half=unit(eye+key)
        alt=unit(eye*.34+right*.86-down*.45); kicker=unit(alt+eye)
        line=np.linspace(0,1,h,dtype=np.float32)[:,None]
        bg=np.float32([20,34,57])+(np.float32([62,95,119])-np.float32([20,34,57]))*line
        image=np.broadcast_to(bg[:,None,:],(h,w,3)).astype('uint8').reshape(-1,3)
        for offset in range(0,len(px),200000):
            a=slice(offset,offset+200000); weights=bary[a]; faces=self.f[ix[a]]; ids=self.mat[ix[a]]
            n=np.einsum('ij,ijk->ik',weights,self.n[faces]); n/=np.maximum(1.e-12,np.linalg.norm(n,axis=1)[:,None])
            rgb=self.colors[ids].copy()
            for slot,tex in self.maps.items():
                mask=ids==slot
                if not mask.any(): continue
                uv=np.einsum('ij,ijk->ik',weights[mask],self.uv[faces[mask]])
                rgb[mask]*=proof.sample(tex,uv)/255
            d=np.clip(n@key,0,1); sky=np.clip(n@alt,0,1); rim=(1-np.clip(n@eye,0,1))**4
            spec1=np.clip(n@half,0,1)**(10+60*self.gloss[ids]); spec2=np.clip(n@kicker,0,1)**45
            lighting=np.array([.57,.60,.70])+d[:,None]*[.64,.57,.44]+sky[:,None]*[.16,.24,.37]
            spec=(spec1+.7*spec2)*(.06+.43*self.metal[ids])
            lit=rgb*lighting+spec[:,None]*([.43,.41,.37]+.70*rgb)+rim[:,None]*[.056,.095,.118]+.23*self.emit[ids]
            image[px[a]]=np.uint8(np.clip(lit*ao[a,None]*255,0,255))
        return Image.fromarray(image.reshape(h,w,3)).resize(size,Image.Resampling.LANCZOS)


CLOSE={
    '02':((1,.16,-.34),(3.95,3.85,10.6),6.2),
    '05':((-1,.19,-.31),(-3.32,3.70,11),6.3),
    '10':((-1,.14,-.28),(-3.95,4.05,9.90),6.75),
    '24':((1,.12,-.35),(4.35,4.02,-3.98),6.45),
}
# Opposite side to the fitting portrait: show clearance and routing against the unaltered canvas.
BANK={
    '02':((-1,.12,-.52),(-2.4,8.35,-5.3),21.5),
    '05':((1,.12,.44),(1.7,9.34,10),26.),
    '10':((1,.12,.43),(2.9,9.55,-.60),26.),
    '24':((-1,.04,-.42),(-3,8.20,-6.45),21.7),
}


def sheet(key,views,cache):
    out=Image.new('RGB',(1696,1790),INK)
    label(out,(38,27),'SHIPYARD     /     STANDING RIGGING                                         04.4    •    GEOMETRY STUDY',18,GOLD,'consola')
    label(out,(37,61),key+'    '+NAMES[int(key)],42,TEXT,'georgia')
    for i,caption in enumerate(('EXISTING    /    SHIPPING MESH','PROPOSED    /    RAIL-SEATED SHROUDS')):
        x=38+i*820; label(out,(x,137),caption,19,SEA if i else DIM,'consola')
        for j,(name,_,size,title) in enumerate(views):
            image=cache[i][name]; y=[171,659,1147][j]
            out.paste(image,(x,y)); label(out,(x,y+size[1]+12),title,17,DIM)
    label(out,(38,1747),'CPU   /   matched orthographic pairs   •   original embedded paint   •   neutral study light   •   base ships without runtime effects',18,GOLD,'consola')
    out.save(OUT/(key+'-comparison.png'))


def build(key,quick=False):
    PAPER.mkdir(exist_ok=True,parents=True)
    size=(800,436); side='Starboard' if CLOSE[key][0][0]>0 else 'Port'
    views=[('close',CLOSE[key],size,side+'  /  Lower fittings and first steps'),
           ('bank',BANK[key],size,('Port' if side=='Starboard' else 'Starboard')+'  /  Clear leads across the lower sail plan'),
           ('whole',((-.99,.17,-.25),None,None),(800,546),'Port quarter  /  Full silhouette')]
    cache=[]
    for i,root in enumerate([ROOT,LAB]):
        ship=Craft(root,key); cache.append({})
        for name,(direction,center,extent),size,title in (views[:1] if quick else views):
            if name=='whole':
                mat,origin,span=proof.frame(direction,ship.p)
                if not i:
                    frame=mat,origin,span
                    width,height=np.ptp(ship.p@mat[:,:2],axis=0)
                    full=max(width,height*size[0]/size[1])*1.06
                center=frame[0][:,:2]@frame[1]; extent=full
            image=ship.paint(direction,center,extent,size,ss=2 if quick else 3)
            image.save(PAPER/f'{key}-{name}-{("after" if i else "before")}.png')
            cache[i][name]=image
            print(key,i,name,flush=True)
    if not quick: sheet(key,views,cache)


if __name__=='__main__':
    for key in [k for k in sys.argv[1:] if k in ANCHORS] or list(ANCHORS): build(key,'--quick' in sys.argv)
