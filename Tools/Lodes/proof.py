"""Software proof of actual lode triangles. No browser, WebGL, Unity runtime or downloaded assets."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OBJ = ROOT/'Tests/Lodes/obj'
OUT = ROOT/'Evidence/Lodes'


def load(client):
    shapes = []
    with (OBJ/f'{client}.bin').open('rb') as stream:
        for _ in range(16):
            sizes = np.fromfile(stream, '<i4', count=3)
            assert np.all(sizes%3==0) and np.all(sizes>0)
            data = np.fromfile(stream, '<f4', count=5*sum(sizes)).reshape(-1,3,5)
            if client=='flight':
                data = data[:,[0,2,1]]
                data[:,:,0] *= -1
            shapes.append((data[:,:,:3],data[:,:,3:],np.repeat(np.arange(3),sizes//3)))
        assert stream.read()==b''
    return shapes


def unit(v):
    return v/np.linalg.norm(v,axis=-1,keepdims=True)


def frame(view):
    f = unit(np.array(view, dtype=float))
    x = unit(np.cross([0,1,0],f))
    return np.stack([x,np.cross(f,x),f],axis=1)


def raster(points, side, radius):
    """Orthographic back-face culling + barycentric depth, one sample per pixel."""
    a,b,c = (points*[radius,-radius,1]+[(side-1)/2,(side-1)/2,0]).transpose(1,0,2)
    e,f = b-a,c-a
    det = e[:,0]*f[:,1]-f[:,0]*e[:,1]
    x0,y0 = np.maximum(np.ceil(np.minimum(np.minimum(a,b),c)[:,:2]),0).astype(int).T
    x1,y1 = np.minimum(np.floor(np.maximum(np.maximum(a,b),c)[:,:2])+1,side).astype(int).T
    ids = np.full((side,side),-1,dtype=np.int32)
    depth = np.full((side,side),-2.)
    weights = np.zeros((side,side,2),dtype=np.float32)
    for i in np.flatnonzero((det < -1e-9) & (x0<x1) & (y0<y1)):
        sl = np.s_[y0[i]:y1[i],x0[i]:x1[i]]
        x = np.arange(x0[i],x1[i])-a[i,0]
        y = np.arange(y0[i],y1[i])[:,None]-a[i,1]
        u=(f[i,1]*x-f[i,0]*y)/det[i]
        v=(e[i,0]*y-e[i,1]*x)/det[i]
        z=a[i,2]+u*e[i,2]+v*f[i,2]
        accept = (u>=0) & (v>=0) & (u+v<=1) & (z>depth[sl])
        depth[sl][accept] = z[accept]
        ids[sl][accept] = i
        weights[sl][accept,0] = u[accept]
        weights[sl][accept,1] = v[accept]
    return ids,depth,weights


def silhouette(shape, view, side=144):
    p,_,slots=shape
    p=p@frame(view)
    ids,_,_=raster(p,side,.48*side)
    pixels=np.where(ids<0,0,slots[ids]+1)
    return pixels


def finish(x):
    # ACES approximation, followed by sRGB encoding.
    x=np.clip(x*(2.51*x+.03)/(x*(2.43*x+.59)+.14),0,1)
    return np.where(x<.0031308,12.92*x,1.055*x**(1/2.4)-.055)


def maps():
    tiles=[]
    for i in range(2):
        with (OBJ/f'map{i}.bin').open('rb') as stream:
            w,h=np.fromfile(stream,'<i4',count=2)
            tiles.append(np.fromfile(stream,'u1').reshape(h,w,4))
    return tiles


def shade(shape, materials, view, side=700, scale=1):
    p,tex,slots=shape
    p=p@frame(view)
    radius=.49*side*scale
    ids,depth,uv=raster(p,side,radius)
    hit=ids>=0
    j=ids[hit]
    m=slots[j]
    normal=unit(np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0]))[j]
    t=uv[hit]
    bary=np.column_stack((1-t.sum(1),t))
    point=(p[j]*bary[:,:,None]).sum(1)
    def mat(channel):
        return np.array([a[channel] for a in materials])[m]
    albedo=mat('color')
    roughness=mat('roughness')[:,None]
    metal=mat('metalness')[:,None]
    emission=mat('emission')
    coords=(tex[j]*bary[:,:,None]).sum(1)
    for index,texture in enumerate(maps()):
        here=m==index
        x,y=np.floor((coords[here]%1)*texture.shape[1::-1]).astype(int).T
        albedo[here] *= texture[y,x,:3]/255
        if index==1:
            emission[here] *= texture[y,x,:3]/255
    f0=.04*(1-metal)+albedo*metal
    # Screen-space contact shade only, never draws outside actual mesh samples.
    occ=np.zeros(len(j))
    iy,ix=np.nonzero(hit)
    for angle in np.arange(16)*2.4:
        dx,dy=np.cos(angle),np.sin(angle)
        step=max(1,int(radius*(.012+.055*abs(dx*dy))))
        delta=depth[(iy+round(step*dy))%side,(ix+round(step*dx))%side]-depth[hit]
        occ+=np.clip(delta*22-.4,0,1)*np.clip(1-delta*4,0,1)/16
    nv=normal[:,2:3].clip(.005,1)
    light=((1-metal)*albedo*.26+f0*(.11+.13*np.maximum(normal[:,1:2],0)))*[.64,.81,1.]
    light+=(.045+f0)*(1-nv)**4*[.14,.37,.84]
    for direction,power in [((-.55,.81,.47),(3.1,2.77,2.42)),((.86,.41,-.71),(.68,1.14,1.88))]:
        l=unit(np.array(direction));h=unit(l+[0,0,1]);nl=(normal@l).clip(0,1)[:,None]
        nh=(normal@h).clip(0,1)[:,None];alpha=roughness**4
        d=alpha/(np.pi*(nh*nh*(alpha-1)+1)**2)
        f=f0+(1-f0)*(1-h[2])**5
        def visibility(cos):
            k=(roughness+1)**2/8
            return cos/(cos*(1-k)+k)
        spec=f*d*visibility(nv)*visibility(nl)/(4*nv*nl+.0001)
        lit=nl*((1-f)*(1-metal)*albedo/np.pi+spec)*power
        sun=frame(l);res=max(256,side)
        _,sz,_=raster(p@sun,res,.49*res)
        sample=point@sun
        sx,sy=np.rint(sample[:,:2]*[.49*res,-.49*res]+(res-1)*.5).astype(int).T
        lit[sz[sy,sx] > sample[:,2]+.006+1.5/res] *= .08
        light+=lit
    light*=1-.8*occ[:,None]
    linear=np.zeros((side,side,3))+[.0028,.0067,.013]
    linear[hit]=light+emission
    mask=Image.fromarray((np.clip((linear-.87)/3.,0,1)*255).astype('uint8'))
    linear+=np.asarray(mask.filter(ImageFilter.GaussianBlur(side*.008)))*(.28/255)
    return Image.fromarray(np.rint(finish(linear)*255).astype('uint8'))


def sheet(flight,unity,belt,report):
    """Hero views share one CPU lighting rig; the lower row shares one world scale."""
    OUT.mkdir(parents=True,exist_ok=True)
    mats=json.loads((OBJ/'surfaces.json').read_text())
    bg=(2,7,17); white='#e3edf2'; teal='#7fdcec'; amber='#ffc068';muted='#91a8bc';line='#243348'
    def font(size,mono=False):
        try:
            return ImageFont.truetype('consola.ttf' if mono else 'bahnschrift.ttf',size)
        except OSError:
            return ImageFont.load_default(size)
    def label(x,y,s,size,col=white,anchor='lm',mono=False):
        pen.text((x,y),s,fill=col,font=font(size,mono),anchor=anchor)
    def rule(y):
        pen.line((60,y,image.width-60,y),fill=line,width=2)
    def image_of(model,kind,angle,side,scale=1):
        render=shade(model,mats[kind],angle,int(side*1.5),scale)
        return render.resize((side,side),Image.Resampling.LANCZOS)
    image=Image.new('RGB',(1920,1320),bg)
    pen=ImageDraw.Draw(image)
    for k,(model,source,title,subtitle,angle,color) in enumerate([
        (flight[1],'FLIGHT   /   01','Iron','Blunt blades  ·  cold fissures',(.5,.12,1),teal),
        (unity[10],'C#   /   02','Gold','Tapered spires  ·  amber fissures',(-.8,-.25,1),amber)]):
        x=60+k*930
        image.paste(image_of(model,k,angle,710),(x+96,91))
        label(x+6,180,source,20,color,mono=True)
        label(x+3,232,title,56)
        label(x+6,773,subtitle,24,color)
    label(60,60,'SOLAR CUTTHROATS',26,white)
    label(345,60,'/   THE MINERAL BELT',23,muted,mono=True)
    label(1860,60,'CPU MESH STUDY   /   NORMALISED VIEWS',21,muted,'rm',True)
    rule(107);pen.line((960,153,960,785),fill=line,width=2);rule(824)
    label(60,866,'Deposit scale',32)
    label(1860,866,'FULL YIELD   /   CUT TIME   ·   TIP RADIUS',20,muted,'rm',True)
    deposits={}
    for n in belt:
        deposits.setdefault(n['duration'],n)
    for col,(duration,n) in enumerate(sorted(deposits.items())):
        radius=5+duration*.15;kind=int(n['gold']);key=8*kind+(n['id']&7)
        x=210+300*col
        image.paste(image_of(flight[key],kind,(.5,.12,1),278,radius/max(report['full_tip_radii_m'])),(x-139,894))
        label(x,1194,f'{duration} s  /  {radius:g} m',22,amber if kind else teal,'mm',True)
    rule(1238)
    label(60,1277,f"{report['triangles']:,} triangles    ·    {report['embedded_shards']} crystals    ·    3 opaque batches each",21,muted)
    label(1860,1277,'Software lighting on exported triangles  /  not an engine capture',20,muted,'rm')
    image.save(OUT/'Lodes.png')

    image=Image.new('RGB',(1980,1170),bg);pen=ImageDraw.Draw(image)
    label(60,58,'SILHOUETTE CHECK',31);label(1920,58,'IRON  /  GOLD      ·      SAME SEEDS, SAME ORTHOGRAPHIC SCALE',21,muted,'rm',True)
    rule(98)
    for i in range(8):
        x=167+i*220
        label(x+103,137,f'{i:02}',20,muted,'mm',True)
        for row in range(4):
            kind=row%2
            y=167+row*219+(30 if row>1 else 0)
            view=(.41,.17,1) if row<2 else (-.89,.25,-.52)
            model=(flight if row<2 else unity)[i+kind*8]
            visible=silhouette(model,view,412)
            colors=[[2,7,17]]+([[214,223,228]]*3 if row<2 else [[68,83,105],[98,202,222] if not kind else [231,156,55],[254,254,254]])
            crop=Image.fromarray(np.array(colors,dtype='uint8')[visible]).resize((206,206),Image.Resampling.LANCZOS)
            image.paste(crop,(x,y))
            if i==0:
                label(60,y+91,'Fe' if not kind else 'Au',38,teal if not kind else amber)
                label(60,y+128,'FLIGHT' if row<2 else 'C#',18,muted,mono=True)
    rule(612);rule(1081)
    label(60,1124,'White silhouettes: full mesh    /    Lower pair: second angle, ore in colour, seam in white',21,muted)
    label(1920,1124,f"{report['views']} sample views   ·   min. ore coverage {report['min_visible_ore_pct']:.1f}%",21,white,'rm')
    image.save(OUT/'Silhouettes.png')


if __name__=='__main__':
    sheet(load('flight'),load('unity'),json.loads((OBJ/'belt.json').read_text()),json.loads((OUT/'metrics.json').read_text()))
