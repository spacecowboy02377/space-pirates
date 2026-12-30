"""No animation synthesis: assemble unscaled crops of the captured WebGL frames."""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

scratch, out=map(Path,sys.argv[1:])
navy='#0a111a'
light='#f4ebd5'
cyan='#7ad5e6'
white='#d6e3eb'
font=lambda n:ImageFont.load_default(size=n)


def shot(name):
    with Image.open(scratch/(name+'.png')) as img:
        return img.convert('RGB')


def board(title,sub,rows,cols,close=False):
    width,height=(282,220) if close else (251,154)
    image=Image.new('RGB',(24+(width+5)*len(cols),101+(height+30)*len(rows)),navy)
    draw=ImageDraw.Draw(image)
    draw.text((13,8),title,font=font(23),fill=light)
    draw.text((14,38),sub,font=font(14),fill=white)
    for i,(key,label) in enumerate(cols):
        x=14+i*(width+5)
        draw.text((x,66),label,font=font(14),fill=cyan)
        for j,(mode,name) in enumerate(rows):
            y=94+j*(height+30)
            suffix='-inspect' if close else ''
            img=shot(f'{mode}-{name}-{key}{suffix}')
            cx,cy=(448,254) if close else (448+(26 if mode=='Managed' else -26),291)
            box=(cx-width//2,cy-height//2,cx-width//2+width,cy-height//2+height)
            crop=img.crop(box)
            if close:crop=img.crop((160,30,736,478)).resize((width,height),Image.Resampling.LANCZOS)
            image.paste(crop,(x,y))
            if i==0:
                text='Flight  /  GLB' if mode=='Flight' else 'C#  /  HBR1'
                draw.text((x,y+height+3),f'{text}     -     {name}',font=font(14),fill=white)
    return image


board('Harbor   /   cabin follow camera',
      '1:1 crops from 896 x 504. Flight 56 degrees; C# capture 58 degrees. Both shown with WebGL lighting, not HDRP.',
      [('Flight','Captain'),('Managed','Captain'),('Flight','Officer'),('Managed','Officer')],
      [('right-bind','Rigid control'),('right','Stride A'),('left','Stride B'),('ready','Windup'),('cut','Blade'),('shot','Sidearm')]).save(out/'gameplay.png')
board('Harbor   /   deckhand',
      '1:1 cabin crops from 896 x 504. The deckhand carries a blade but has no coil-lock. WebGL projection in both rows.',
      [('Flight','Crew'),('Managed','Crew')],
      [('right-bind','Rigid control'),('right','Stride A'),('left','Stride B'),('ready','Windup'),('cut','Blade'),('rest','Settled')]).save(out/'crew.png')
board('Harbor   /   joint inspection',
      'Flight, close camera. Trails hidden to inspect hands, cloth, shoulder fittings and weapons.',
      [('Flight',name) for name in ('Crew','Officer','Captain')],
      [('right','Stride A'),('left','Stride B'),('ready','Windup'),('cut','Contact')],True).save(out/'joints.png')
frames=[shot(p.stem) for p in sorted(scratch.glob('seq-*.png'))]
assert len(frames)==86 and all(f.size==(640,360) for f in frames)
frames[0].save(out/'flight.webp',save_all=True,append_images=frames[1:],duration=33,loop=0,quality=90,method=4)
with Image.open(out/'flight.webp') as clip:
    print('Flight motion:',clip.n_frames,'frames,',clip.size)
    assert clip.n_frames>=80
