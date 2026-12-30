"""Editorial graphics for Solar Cutthroats. Only the lettering, rules and mattes are drawn."""
from functools import lru_cache
import math

from PIL import Image, ImageDraw, ImageFont, ImageOps

from verify import SIZE

W,H = SIZE
GOLD, FOIL, MINT, PAPER = '#e3b979', '#f6d8a7', '#82e4da', '#fff1d9'
INK, LINE = '#050b16', '#735e46'
SERIF, SANS = 'constan.ttf', 'seguisb.ttf'
BICUBIC, LANCZOS = Image.Resampling.BICUBIC, Image.Resampling.LANCZOS


def ease(t):
    t = min(1, max(0, t))
    return t*t*(3-2*t)


def drift(t):
    return .45*t + .55*ease(t)


@lru_cache(maxsize=22)
def still(path):
    with Image.open(path) as im:
        return im.convert('RGBA' if im.mode == 'RGBA' else 'RGB')


def zoom(im, size, factor, centre=(.5,.5)):
    # Continuous crop boxes, not integer crop steps, keep the rostrum move smooth.
    scale = min(im.width/size[0], im.height/size[1])/factor
    # At 1x, e.g. 1600x900 to 1088x612, rounding must not extend a crop past the source.
    dx,dy = min(im.width, size[0]*scale), min(im.height, size[1]*scale)
    x,y = (im.width-dx)*centre[0], (im.height-dy)*centre[1]
    return im.resize(size, BICUBIC, box=(x,y,x+dx,y+dy))


@lru_cache(maxsize=2)
def matte():
    falloff = Image.radial_gradient('L').resize((W,H), BICUBIC)
    return ImageOps.colorize(falloff, '#132435', '#030710')


def paste(dst, item, x,y, opacity=1):
    if opacity <= 0:
        return
    a = item.getchannel('A')
    if opacity < 1:
        a = a.point(lambda v: v*opacity)
    dst.paste(item, (round(x-item.width/2), round(y-item.height/2)), a)


@lru_cache(maxsize=90)
def typeplate(text, points, colour, tracking=0, font=SERIF):
    # Compose at 3x so small caps and the hairlines in the Roman lettering survive 4:2:0.
    f = ImageFont.truetype(font, points*3)
    run = list(text) if tracking else [text]
    lengths = [f.getlength(c) + 3*tracking for c in run]
    m = Image.new('L',(math.ceil(sum(lengths)+points*2), points*6))
    pen = ImageDraw.Draw(m)
    x = points
    for c,advance in zip(run,lengths):
        pen.text((round(x),points*4), c, font=f, anchor='ls', fill=255)
        x += advance
    m = m.crop(m.getbbox())
    m = m.resize((round(m.width/3), round(m.height/3)), LANCZOS)
    result = Image.new('RGBA',m.size,colour)
    result.putalpha(m)
    return result


def caption(im, words, cx,cy, size, colour=PAPER, tracking=0, font=SERIF, opacity=1):
    paste(im, typeplate(words, size, colour, tracking, font), cx,cy,opacity)


def star(pen, x,y, radius, fill=GOLD):
    h = radius*.25
    pen.polygon([(x,y-radius),(x+h,y-h),(x+radius,y),(x+h,y+h),
                 (x,y+radius),(x-h,y+h),(x-radius,y),(x-h,y-h)], fill=fill)


def divider(im, cx,y, span):
    pen = ImageDraw.Draw(im)
    for s in (-1,1):
        pen.line((cx+15*s, y, cx+span*s, y), fill=LINE)
        pen.line((cx+15*s, y, cx+39*s, y), fill=FOIL)
    star(pen,cx,y,9)


@lru_cache(maxsize=1)
def seal():
    # The O is a bespoke sun crossed by a tilted orbit. The same four-point glint marks chapter changes.
    k = 4
    mask = Image.new('L',(560*k,234*k)); pen = ImageDraw.Draw(mask)
    for word,base,size,space in [('SOLAR',122,129,10),('CUTTHROATS',200,66,4)]:
        f = ImageFont.truetype('times.ttf',size*k)
        widths = [f.getlength(c) for c in word]
        x = (mask.width-sum(widths)-(len(word)-1)*k*space)/2
        for c, advance in zip(word,widths):
            if word == 'SOLAR' and c == 'O':
                u,v = x+advance/2, (base-43)*k
                pen.ellipse((u-44*k,v-45*k,u+44*k,v+45*k),fill=255)
                pen.ellipse((u-34*k,v-40*k,u+34*k,v+40*k),fill=0)
                points=[]
                for n in range(181):
                    t=math.radians(n*2)
                    points.append((u+(54*math.cos(t)+5*math.sin(t))*k, v+(12*math.sin(t)-29*math.cos(t))*k))
                pen.line(points,fill=255,width=6)
                star(pen,u,v,14*k,255)
                star(pen,u+51*k,v-31*k,5*k,255)
            else:
                pen.text((round(x),base*k),c,font=f,fill=255,anchor='ls')
            x+=advance+space*k
    tint = Image.new('RGB',mask.size); brush = ImageDraw.Draw(tint)
    for j in range(mask.height):
        q = min(1, max(0,(j/k-32)/95 if j/k < 136 else (j/k-154)/52))
        brush.line((0,j,tint.width,j), fill=tuple(round(a+(b-a)*q) for a,b in zip((255,251,228),(225,175,102))))
    tint.putalpha(mask)
    return tint.resize((560,234),LANCZOS)


def apply_seal(im, x,y, alpha):
    paste(im,seal(),x,y,alpha)
    caption(im, 'EARTH ORBIT    /    3000 AD', x,y+129,17,MINT,4,SANS,alpha)


@lru_cache(maxsize=2)
def ramp(size, start, end, horizontal=False):
    n = size[0 if horizontal else 1]
    r = Image.new('L',(n,1) if horizontal else (1,n))
    r.putdata([round(255*ease((i-start)/(end-start))) for i in range(n)])
    return r.resize(size)


def opening(paths,t):
    im = Image.new('RGB',SIZE,'#040711')
    tile = zoom(still(paths[0]),(720,720),1+.035*drift(t),(.67,.15))
    im.paste(tile,(560,0),ramp(tile.size,0,96,True))
    entry = ease(t*6)
    apply_seal(im,323,308+9*(1-entry),.25+.75*entry)
    divider(im,323,546,135)
    caption(im,'ORIGINAL CONCEPT',323,584,15,GOLD,3.5,SANS)
    caption(im,'Secondhand Ghost',323,627,36)
    return im


@lru_cache(maxsize=8)
def cutout(path):
    image=still(path)
    return image.crop(image.getbbox())


def fleet(paths,t):
    im=matte().copy()
    pen=ImageDraw.Draw(im)
    switch=ease((t-.44)/.12)
    title='Original concepts' if t < .5 else '3D hulls'
    caption(im,title,640,71,46,PAPER,1,SERIF,abs(1-2*switch))
    for x in (224,1056):
        divider(im,x,70,153)
    for i,(name,num) in enumerate([('Keelwing','02'), ('Silk Knife','05'), ('Shearwater','10')]):
        x,y=44+402*i,135
        w=388
        q=ease((t-.395-.045*i)/.12)
        cut=round(w*q)
        if cut<w:
            art=zoom(still(paths[i]),(w,w),1+.03*drift(t*1.9))
            im.paste(art,(x,y))
        if cut:
            field=Image.new('RGB',(w,w),'#08131f')
            hull=cutout(paths[i+3]); width=round(347+15*drift(max(0,t-.45)*1.8))
            ship=hull.resize((width,round(hull.height*width/hull.width)),LANCZOS)
            paste(field,ship,w/2,w/2)
            im.paste(field.crop((0,0,w,cut)),(x,y))
            if cut<w:
                pen.line((x,y+cut,x+w-1,y+cut),fill=FOIL,width=2)
        pen.line((x,y+w,x+w-1,y+w),fill=LINE)
        caption(im,'HULL  '+num,x+w/2,570,16,MINT,3,SANS)
        caption(im,name,x+w/2,623,39)
    return im


def ghost(paths,t):
    im=matte().copy()
    pen=ImageDraw.Draw(im)
    a=drift(t)
    width=round(704+44*a)
    hull=cutout(paths[0]); item=hull.resize((width,round(width*hull.height/hull.width)), LANCZOS)
    paste(im,item,416-14*a,359)
    pen.line((808,76,808,644),fill=LINE)
    star(pen,808,360,11)
    caption(im,'3D HULL   /   24',1031,119,17,MINT,4,SANS)
    caption(im,'Secondhand Ghost',1031,182,43)
    divider(im,1031,232,155)
    for p,x,label in zip(paths[1:],(929,1131),('BOW','STERN')):
        view=cutout(p); h=294
        paste(im,view.resize((round(view.width*h/view.height),h),LANCZOS), x,425)
        caption(im,label,x,607,15,GOLD,3,SANS)
    return im


def strap(im,label,text,t):
    colour=MINT if label=='Flight Test still' else GOLD
    tag=typeplate(label.upper(),16,colour,3,SANS)
    line=typeplate(text,35,PAPER)
    x=(W-tag.width-line.width-74)/2
    paste(im,tag,x+tag.width/2,670)
    star(ImageDraw.Draw(im),x+tag.width+37,669,9,FOIL)
    a=ease(t*9)
    paste(im,line,x+tag.width+74+line.width/2,668+6*(1-a),.38+.62*a)


def flight(path,text,t):
    im=matte().copy()
    # The outside gutters keep the editorial caption off the real HUD. The entire action bar stays visible.
    box=(1088,612)
    picture=zoom(still(path),box,1+.018*drift(t))
    im.paste(picture,(96,12))
    pen=ImageDraw.Draw(im)
    for x,side in ((95,-1),(1184,1)):
        pen.line((x,12,x,623),fill='#3b4450')
        for y in (12,623):
            pen.line((x,y,x+side*15,y),fill=GOLD)
        for n in range(-13,14):
            y=318+n*20
            pen.line((x+side*13,y,x+side*(26 if n%4==0 else 18),y),fill=LINE)
        star(pen,x+side*42,318,9,FOIL)
    strap(im,'Flight Test still',text,t)
    return im


def effects(picture,text,t):
    picture.paste(INK,(0,0,W,H),ramp(SIZE,503,701))
    strap(picture,'Effects test',text,t)
    return picture


def duel(picture,t):
    im=matte().copy()
    x=212
    caption(im,'ANIMATION TEST',x,235,16,GOLD,3,SANS)
    divider(im,x,281,134)
    caption(im,'Cutlass',x,345,54)
    caption(im,'& sidearm',x,405,51)
    im.paste(picture.resize((832,468),LANCZOS),(408,126))
    pen=ImageDraw.Draw(im)
    for y in (125,594):
        pen.line((408,y,1239,y),fill=LINE)
    return im


def ending(path,t):
    im=zoom(still(path),SIZE,1.08-.08*drift(t),(.5,.35))
    im.paste(INK,(0,0,W,H),ramp(SIZE,300,579))
    a=ease(t*5)
    paste(im,seal(),640,565+7*(1-a),a)
    return im
