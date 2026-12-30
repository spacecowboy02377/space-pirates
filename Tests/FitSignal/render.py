"""Render paired measured glyph masks, not simulated game screenshots."""
import argparse
from PIL import Image, ImageDraw, ImageFont

from record import OUT, load, need
from verify import raster


def render(root, file):
    stock, stress=[{r['text']:r for r in load(root/(n+'.json'))} for n in ('layout','matrix')]
    rows=[('01    Starboard watch', stock['#1   /   Captain   /   Starboard watch']),
          ('02    Boarding notice', stock['Quartermaster Rook boarded Secondhand Ghost']),
          ('03    Longest public ship ID + Windscreen watch',stress['#2147483647   /   Deckhand   /   Windscreen watch']),
          ('04    Wide 18-character callsign',stress['W'*18+' boarded Secondhand Ghost']),
          ('05    Capture receipt',stress['Secondhand Ghost captured • appoint within 90 s to keep it at capacity'])]
    dark='#081322';steel='#1b3246';cream='#fff6e4';dim='#b3cbd6';mint='#79e6cd';gold='#ffcd7e';coral='#ff876f'
    image=Image.new('RGB',(1400,1062),dark);pen=ImageDraw.Draw(image)
    def label(x,y,text,size,color=cream,font='segoeui.ttf'):
        f=ImageFont.truetype(font,size)
        pen.text((x,y),text,fill=color,font=f,anchor='lt')
    label(45,32,'Solar Cutthroats    /    HUD text fit',35,cream,'georgia.ttf')
    label(46,85,'Managed Paint calls   •   Windows fonts via Pillow   •   2× logical pixels   •   Not a Unity capture',19,dim)
    label(49,131,'ORIGINAL',19,coral,'segoeuib.ttf');label(735,131,'PRIVATE PATCH',19,mint,'segoeuib.ttf')
    pen.line((700,132,700,960),fill=steel,width=2)
    for i,(title,r) in enumerate(rows):
        y=170+160*i
        pen.line((40,y-5,1360,y-5),fill=steel,width=1)
        label(48,y+7,title,18,gold,'segoeuib.ttf');label(735,y+9,r['id'],16,dim,'consola.ttf')
        for k,x in [('before',50),('after',735)]:
            v=r[k];w,h=v['width'],v['height']
            mask,box=raster(v['font'],v['size'],w,h,v['lines'],v['anchor'])
            # Keep escaped ink visible in red instead of hiding the symptom by cropping it.
            margin=11;l,t,right,bottom=box
            outer=mask.crop((l-margin,t-margin,right+margin,bottom+margin))
            fg=tuple(round(255*c) for c in r['rgba'][:3])
            tile=Image.new('RGB',outer.size,dark);tile.paste(coral,(0,0,*outer.size),outer)
            inner=Image.new('RGB',(w,h),'#102636');inner.paste(fg,(0,0,w,h),mask.crop(box))
            tile.paste(inner,(margin,margin));wide=tile.resize((tile.width*2,tile.height*2),Image.Resampling.NEAREST)
            yy=y+59+(28-h)
            image.paste(wide,(x-margin*2,yy-margin*2))
            pen.rectangle((x-1,yy-1,x+2*w,yy+2*h),outline='#547c8a',width=1)
            label(x,y+128,f"{v['font']} {v['size']}    W {v['advance']:g}/{w}    H {v['heightUsed']}/{h}    outside {v['inkOutside']} px",16,coral if not v['fits'] else mint,'consola.ttf')
    pen.line((40,972,1360,972),fill=steel,width=1)
    label(48,988,'W = single-line advance / text width.    H = wrapped lines × nominal pitch / text height.',18,cream)
    label(48,1020,'Red ink lies outside the measured box. Windows fallback, line spacing and native scaling can differ.',17,dim)
    need(not file.exists(),'choose a new output filename')
    image.save(file)
    with Image.open(file) as check:need(check.size==image.size and check.tobytes()==image.tobytes(),'PNG round trip')
    print(file)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('report');p.add_argument('name');a=p.parse_args()
    need(a.report.isalnum() and a.name.isalnum(),'alphanumeric labels required')
    render(OUT/a.report,OUT/a.report/(a.name+'.png'))
