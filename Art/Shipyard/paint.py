"""Hand-authored sail graphics: gradients, embroidery, cell faults, scars and heraldry."""
from math import sin,cos,pi,tau
from io import BytesIO
import random
from PIL import Image,ImageDraw,ImageFilter
import numpy as np

SKULL=(
'       XXXXXXX       ',
'    XXXXXXXXXXXXX    ',
'   XXXXXXXXXXXXXXX   ',
'  XXXXXXXXXXXXXXXXX  ',
' XXXXXXXXXXXXXXXXXXX ',
' XXXXXXXXXXXXXXXXXXX ',
' XXX    XXXXX    XXX ',
' XX      XXX      XX ',
' XX      XXX      XX ',
' XX      XXX      XX ',
' XXX    XXXXX    XXX ',
' XXXXXXXX   XXXXXXXX ',
'  XXXXXX     XXXXXX  ',
'     XXX  X  XXX     ',
'     XXXXXXXXXXX     ',
'     XX XX XX XX     ',
'     XX XX XX XX     ',
'     XX XX XX XX     ')

def skull(im,rng):
    w,h=im.size; pw=w/46; ph=h/22.; a=Image.new('L',im.size); d=ImageDraw.Draw(a)
    for j,row in enumerate(SKULL):
        for i,ch in enumerate(row):
            if ch!='X': continue
            x=round(w*.5+pw*(i-10.5)); y=round(h*.5+ph*(j-9))
            d.rectangle((x,y,x+round(pw)+1,y+round(ph)+1),rng.randint(242,255))
    for i in range(40):
        y=rng.randrange(int(h*.17),int(h*.76)); x=w*.5+rng.choice((-1,1))*pw*rng.uniform(10,12)
        d.rectangle((x,y,x+pw*rng.uniform(.2,.8),y+rng.randint(2,15)),rng.randint(115,255))
    im.paste((246,170,255),(0,0,w,h),a.filter(ImageFilter.GaussianBlur(19)).point(lambda v:v*.63))
    im.paste((255,253,241),(0,0,w,h),a)

def roger(im):
    # Incised ivory Jolly Roger on the black pilot flag.
    d=ImageDraw.Draw(im); w,h=im.size; ivory=(255,241,212); dark=(19,17,33)
    def p(x,y): return (int(x*w),int(y*h))
    def ellipse(x,y,r,s,color): d.ellipse((p(x-r,y-s),p(x+r,y+s)),color)
    for side in (-1,1):
        d.line([p(.22,.74+.13*side),p(.78,.74-.13*side)],ivory,int(w*.033))
        for e in (-1,1):
            for t in (-1,1): ellipse(.5+e*.28+.008*t*side,.74-.13*side*e+t*.027,.022,.026,ivory)
    ellipse(.5,.355,.164,.236,ivory)
    for i in range(4):
        x=.422+i*.041; d.rounded_rectangle((p(x,.506),p(x+.032,.633-abs(i-1.5)*.015)),5,ivory)
    for s in (-1,1):
        ellipse(.5+s*.076,.385,.052,.058,dark)
        d.polygon([p(.5+s*.032,.394),p(.5+s*.121,.31),p(.5+s*.112,.407)],dark)
    d.polygon([p(.50,.435),p(.473,.512),p(.50,.50),p(.529,.512)],dark)

def fabric(design,kind):
    flag=kind=='flag'; w,h=(640,432) if flag else (1536,1024) if kind=='great' else (1024,768)
    rng=random.Random(708+design+sum(map(ord,kind))); seed=np.random.default_rng(design)
    def col(hx): return tuple(bytes.fromhex(hx))
    def noise(nx,ny):
        a=seed.standard_normal((ny,nx)).astype('f')
        return np.array(Image.fromarray(a).resize((w,h),Image.Resampling.BICUBIC))
    palettes={2:('74fbfe','0edeea','00cadf','019ec6','3bfff6'),
              5:('ffc4e0','ff4793','df117c','932073','4f339e','64d6ef'),
              10:('ffcf67','ff9a1c','fc670b','ee4311','a32513'),
              24:('ec8cf7','d854f9','9836e2','681abe','321280','7420db')}
    ramp=palettes[design] if not flag else (('ffdb53','ff5a28') if design==10 else ('312335','100e1c','1e1727'))
    x=np.arange(w,dtype='f')[None,:]/w; y=np.arange(h,dtype='f')[:,None]/h
    wave=noise(7,7); f=(y+.075*np.sin(x*5+y*1.8)+.025*wave).clip(0,1)
    base=np.array(list(map(col,ramp)),dtype='f')
    arr=np.stack([np.interp(f,np.linspace(0,1,len(base)),v) for v in base.T],axis=-1).astype('f')
    freq=10 if design==24 else 8; u=x*freq
    shading=(wave*4+noise(68,60)*3+noise(160,9)*3+noise(w,h)*2+2*np.sin(x*w*2.5)+1.7*np.cos(y*h*2.03)
             +6*np.cos((u+.09*np.sin(6*y+4*x))*tau)-10*np.exp(-((u%1)/.11)**2))
    if design==10: shading+=noise(25,20)*6+noise(95,180)*4
    if design==5: shading+=44*np.exp(-((x-.05)/.085)**2)+5*noise(53,20)
    if flag: shading*=.4
    im=Image.fromarray(np.clip(arr+shading[:,:,None],0,255).astype('uint8')); d=ImageDraw.Draw(im,'RGBA')
    def pt(a,b): return (round(w*a),round(h*b))
    def line(path,color,r): d.line([pt(a,b) for a,b in path],color,r,joint='curve')
    # Woven photovoltaic lozenges and tiny irregular repairs.
    if not flag:
        nx,ny=(40,24) if design==24 else (32,18)
        for j in range(ny):
            for i in range(nx):
                a,b=i/nx,j/ny; c,e=(i+1)/nx,(j+1)/ny
                d.rectangle([pt(a,b),pt(c,e)],rng.choice([(255,241,219,rng.randrange(4,24)),(17,6,53,rng.randrange(3,20))]))
                if design==24:
                    line([(a,e),(a,b),(c,b)],(255,204,255,105),2)
                    if rng.random()<.12 or (min(i,nx-1-i)<3 and rng.random()<.5):
                        d.rectangle([pt(a,b),pt(rng.uniform(a,c),rng.uniform(b,e))],(255,211,255,rng.randrange(72,226)))
                elif design!=10: line([(a,b),(c,b),(c,e)],(204,249,255,68),1)
        for i in range(1,freq):
            a=i/freq; line([(a,0),(a,1)],(19,9,45,110),4); line([(a+.002,0),(a+.002,1)],(255,241,183,172),2)
            for y0 in np.arange(.009,1,.022): line([(a-.004,y0),(a-.004,y0+.011)],(252,240,184,145),2)
        if design==5:
            # Branches travel on the bias, like ionised cracks in stained glass.
            for i in range(25):
                a=i/24.; b=rng.uniform(.8,1.12)
                for j in range(rng.randint(6,17)):
                    s=rng.choice((-1,1)); k=rng.uniform(.025,.075); c=a+s*rng.uniform(.009,.036)
                    path=[(a,b),(a,b-k*.48),(c,b-k)]
                    line(path,(91,213,255,81),11); line(path,(198,253,255,rng.randrange(154,253)),3 if b<.66 else 5)
                    if rng.random()<.25:
                        line([(a,b),(a-.023*s,b-.04),(a-.023*s,b-.092)],(255,229,240,192),2)
                        d.ellipse([pt(a-.0025,b-.004),pt(a+.0025,b+.004)],(230,255,255,255))
                    a,b=c,b-k
        if design==2:
            for s in (-1,1):
                for j in range(3):
                    path=[(.5+s*(.044+.43*t),.56+j*.044-(.43-.05*j)*t**1.7) for t in np.linspace(0,1,90)]
                    line(path,(252,251,203,160),3 if j!=1 else 6)
            for r in (.073,.057):
                line([(.5+r*cos(a),.57+1.4*r*sin(a)) for a in np.linspace(0,tau,82)],(241,255,223,209),3)
            for i in range(8):
                a=tau*i/8; r=.16 if i%2==0 else .087
                d.polygon([pt(.5+r*cos(a),.57+1.4*r*sin(a)),pt(.5+.022*cos(a+1.55),.57+.031*sin(a+1.55)),pt(.5-.022*cos(a+1.55),.57-.031*sin(a+1.55))],(247,253,214,178))
        if design==10:
            for i in range(230):
                a,b=rng.random(),rng.random()**.55; e=rng.uniform(.003,.043)
                line([(a,b),(a+.004,b-e*.72),(a+.006,b-e)],(78,31,19,rng.randrange(25,122)),rng.randrange(1,5))
            for j in range(3):
                path=[(.02+.97*t,.44+.27*t+.062*j-.24*sin(t*3.2)) for t in np.linspace(0,1,50)]
                line(path,(100,30,12,97),8); line(path,(255,219,123,144),3)
    if flag and design!=10: roger(im)
    if design==24 and kind=='great': skull(im,rng)
    d=ImageDraw.Draw(im,'RGBA')
    for off,ink,stroke in [(.005,(34,12,42,178),7),(.013,(255,218,156,230),3),(.021,(255,228,181,170),1)]:
        d.rectangle([pt(off,off),pt(1-off,1-off)],outline=ink,width=stroke)
    buffer=BytesIO(); im.quantize(256,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE).save(buffer,format='PNG',compress_level=6)
    return buffer.getvalue()
