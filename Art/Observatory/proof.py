"""CPU-only contact sheet: all samples are read back from delivered files, never from the generators."""
from pathlib import Path
from functools import lru_cache
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from checks import decode_sky
from common import HERE, OUT, N, KEYS, F, ease, sat, blur, pixels

INK = '#e5ecf3'
MUTED = '#99aebe'
GOLD = '#e8b975'
PAPER = '#0a1019'
LANCZOS = Image.Resampling.LANCZOS


@lru_cache(maxsize=None)
def font(size, strong):
    file = 'segoeuib.ttf' if strong else 'segoeui.ttf'
    path = Path('C:/Windows/Fonts')/file
    if path.exists():
        return ImageFont.truetype(str(path), size)
    return ImageFont.load_default(size)


def label(draw, x, y, text, size=23, color=INK, weight=False, right=False):
    draw.text((x,y), text, font=font(size,weight), fill=color, anchor='rt' if right else 'lt')


def texture(key):
    with Image.open(OUT / (key+'.png')) as img:
        return np.array(img)


def srgb(a):
    a = sat(a)
    return Image.fromarray(pixels(255*np.where(a < .0031308, a*12.92, 1.055*a**(1/2.4)-.055)))


def linear(a):
    return np.where(a < .04045, a/12.92, ((a+.055)/1.055)**2.4)


def filtered(img, x, y):
    # Spherical texture lookup, repeat U / clamp V.
    h,w = img.shape[:2]
    x,y = (x*w-.5)%w, np.clip(y*h-.5, 0, h-1.0001)
    i,j = x.astype('i')%w, y.astype('i')
    p,q = (x-np.floor(x))[:, :, None], (y-j).astype(F)[:, :, None]
    a = (1-p)*img[j,i] + p*img[j,(i+1)%w]
    b = (1-p)*img[j+1,i] + p*img[j+1,(i+1)%w]
    return (a*(1-q)+b*q)/255


def globe(dst, cx, cy, radius, maps, moon=False):
    size = radius+25
    back = dst[cy-size:cy+size, cx-size:cx+size]
    x = (np.arange(-size,size,dtype=F)[None,:]+.5)/radius
    y = -x.T
    r = np.sqrt(x*x+y*y)
    z = np.sqrt(sat(1.-r*r))
    lat,lon = np.radians((1., 0.) if moon else (24., 14.)).astype(F)
    u = .5 + (lon + np.arctan2(x,z*np.cos(lat)-y*np.sin(lat))) / (2*np.pi)
    v = .5 - np.arcsin(np.clip(y*np.cos(lat)+z*np.sin(lat),-1,1)) / np.pi
    dot = -.868*x + .352*y + .348*z
    day = sat(dot)**.77
    if moon:
        color = linear(filtered(maps['Moon'],u,v)) * (.011 + 1.28*day)[:, :, None]
    else:
        surf = linear(filtered(maps['Earth'],u,v))
        cities = linear(filtered(maps['Night'],u,v))
        c = filtered(maps['Clouds'],u,v)
        a = c[:, :, 3:]
        shadow = np.roll(a, (1,2), axis=(0,1))
        color = surf*(1.-a)*(1.-.34*shadow) + a*linear(c[:, :, :3])
        color *= (.0022 + day*1.24)[:, :, None]
        twilight = 1.-ease(-.23,.058,dot)
        color += (1.19*cities + blur(cities,1.35,True)*.42)*twilight[:, :, None]*(1.-.67*a)
        rim = (1.-z)**3 * ease(-.57,.34,dot)
        color += rim[:, :, None]*np.array([.115,.385,.82],F)
        color += (.27*np.exp(-((dot-.02)/.125)**2) * (1.-z)**2)[:, :, None]*np.array([.67,.24,.056],F)
        back += (np.exp(-np.maximum(0,r-1)*154) * ease(-.5,.42,dot))[:, :, None]*np.array([.15,.39,.79],F)
    cover = sat(.5+(1.-r)*radius)[:, :, None]
    back[:] = back*(1.-cover) + cover*color


def orbital_preview(sky, maps):
    # 1:1 angular crop with a mild display glow. The two illustrative spheres are not to scale.
    view = sky[585:1315, np.arange(2410,4730)%4096].copy()
    y,x = np.ogrid[:730,:2320]
    bloom = 1.28*np.exp(-np.hypot(x-303.1,y-228)/16.)
    view += bloom[:, :, None]*np.array([1.,.805,.568],F)
    globe(view,1105,365,337,maps)
    globe(view,1896,271,139,maps,True)
    return srgb(view)


FINISH = {
    'metal': ('Brushed alloy', [.72,.82,.97]),
    'gold': ('Planished gold', [1.,.617,.24]),
    'wood': ('Knotted timber', [.88,.395,.152]),
    'cloth': ('Twill canvas', [.085,.244,.414]),
    'glass': ('Polished glass', [.025,.104,.152]),
    'rock': ('Fractured stone', [.57,.58,.59])}


def raking_light(key, a, n, mask):
    # Native texel crop across the centre of four tiles. Curved sample with a pair of analytic
    # strip lights: no high-frequency shading other than from the delivered normal and masks.
    yy,xx = np.ogrid[-165:165,-321:321]
    iy,ix = yy%N,xx%N
    rgb = linear(a[iy,ix].astype(F)/255)*np.array(FINISH[key][1],F)
    tx,ty,tz = (n[iy,ix].astype(F)/127.5-1).transpose(2,0,1)
    met,ao,_,gl = (mask[iy,ix].astype(F)/255).transpose(2,0,1)
    angle = xx.astype(F)/506.
    nx = np.cos(angle)*tx + np.sin(angle)*tz
    nz = np.cos(angle)*tz - np.sin(angle)*tx
    ny = ty - .14*yy.astype(F)/165
    q = 1/np.sqrt(nx**2+ny**2+nz**2)
    nx, ny, nz = nx*q, ny*q, nz*q
    diffuse = .19 + .84*sat(-nx*.45+ny*.79+nz*.425) + .15*sat(nx)
    rx,ry = 2*nx*nz, 2*ny*nz
    spread = (1.-gl)**2
    bright = np.exp(-.5*((rx+.51-.25*ry)/(.123+.38*spread))**2)
    bright *= (.123/(.123+.38*spread))*np.exp(-.68*(ry-.04)**2)
    cool = np.exp(-.5*((rx-.75+.32*ry)/(.043+.31*spread))**2)
    cool *= .043/(.043+.31*spread)
    warm = np.array([1.,.938,.81],F)
    blue = np.array([.46,.69,1.],F)
    light = bright[:, :, None]*warm + .7*cool[:, :, None]*blue
    if key == 'glass':
        return srgb(rgb*.42 + .69*light + ((1-nz)**2)[:, :, None]*blue*.58)
    base = rgb*((1-met)*diffuse*ao)[:, :, None]
    conductor = rgb*(light*1.45 + (.135+.19*sat(ny+.46))[:, :, None])
    return srgb(base + conductor*(met*ao)[:, :, None] + light*((1-met)*.135)[:, :, None])


def strip(sheet, draw, key, i):
    y = 1286+i*350
    a, n, m = (texture(key+s) for s in ('','_N','_M'))
    label(draw,80,y+32,f'0{i+1}   /   {key.upper()}',22,GOLD,True)
    label(draw,80,y+83,FINISH[key][0],26,INK,True)
    label(draw,80,y+140,'Metallic',22,MUTED)
    label(draw,309,y+140,str(int(m[0,0,0]/255)),22,INK,True,True)
    label(draw,80,y+184,'Smoothness',22,MUTED)
    label(draw,309,y+184,f'{m[:,:,3].mean()/255:.2f}',22,INK,True,True)
    draw.line((80,y+248,311,y+248),fill='#253748',width=2)
    thumb = raking_light(key,a,n,m)
    sheet.paste(thumb, (358,y))
    for j, layer in enumerate([a,n,m[:,:,:3],m[:,:,3]]):
        sheet.paste(Image.fromarray(layer).resize((330,330),LANCZOS),(1020+j*350,y))


def build():
    sheet = Image.new('RGB',(2480,3480),PAPER)
    d = ImageDraw.Draw(sheet)
    label(d,80,39,'SPACE PIRATES     /     OBSERVATORY',21,GOLD,True)
    label(d,78,76,'Orbital light & surfaces',46,INK,True)
    label(d,2400,47,'CPU LOOK DEVELOPMENT     /     NOT TO SCALE',21,MUTED,True,True)
    label(d,2400,95,'Equirectangular   4096 × 2048     /     North up',23,INK,False,True)
    sky = decode_sky()
    maps = {name:texture(name) for name in ('Earth','Night','Clouds','Moon')}
    sheet.paste(orbital_preview(sky,maps), (80,142))
    labels = ['Earth   /   day','Night   /   emission','Clouds   /   alpha','Moon   /   colour','Sky   /   RGBE']
    maps['Clouds'] = maps['Clouds'][:,:,3]
    for i,(name,layer) in enumerate([*maps.items(),('Sky',None)]):
        x = 80+i*468
        preview = srgb(sky) if name=='Sky' else Image.fromarray(layer)
        sheet.paste(preview.resize((448,224),LANCZOS),(x,907))
        label(d,x,1144,labels[i],23,INK,True)
    d.line((80,1199,2400,1199),fill='#253748',width=2)
    for x,text in zip([80,358,1020,1370,1720,2070],['1024 × 1024','TINTED   /   WRAP CROSSING AT 1:1','ALBEDO','NORMAL   +Y','M  /  AO  /  DETAIL','SMOOTHNESS   A']):
        label(d,x,1237,text,21,MUTED,True)
    for index,key in enumerate(KEYS):
        strip(sheet,d,key,index)
    label(d,80,3409,'Earth & Moon imagery: NASA Earth Observatory and NASA Scientific Visualization Studio.   /   Full credits in README.md',21,MUTED)
    label(d,2400,3409,'23 FILES      /      RGBE + PNG',21,GOLD,True,True)
    sheet.save(HERE/'Proof.png', compress_level=6)
    print('Proof.png:',sheet.size,flush=True)


if __name__ == '__main__':
    build()
