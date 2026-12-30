"""Create a labeled contact sheet of existing stills. Original captures remain untouched."""
from PIL import Image, ImageDraw, ImageFont, ImageOps
from pathlib import Path
from math import ceil
import argparse

def compose(paths, dest, columns, width):
    if not paths:raise SystemExit('No matching images')
    rows=ceil(len(paths)/columns)
    im=Image.new('RGB',(columns*width,rows*(width*9//16+26)),'#071223');d=ImageDraw.Draw(im)
    font=ImageFont.truetype('consola.ttf',16)
    for n,src in enumerate(paths):
        with Image.open(src) as frame:
            v=ImageOps.contain(frame,(width-4,width*9//16),method=Image.Resampling.LANCZOS)
            x=(n%columns)*width;y=(n//columns)*(width*9//16+26)
            im.paste(v,(x,y));d.text((x+6,y+width*9//16+2),src.stem,fill='#fbddab',font=font)
    dest.parent.mkdir(exist_ok=True,parents=True);im.save(dest,quality=93)
    print('Composed',len(paths),'captures:',dest)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('folder',type=Path);p.add_argument('dest',type=Path);p.add_argument('patterns',nargs='+');p.add_argument('-w',type=int,default=478);p.add_argument('-c',type=int,default=2);a=p.parse_args()
    files=[image for k in a.patterns for image in sorted(a.folder.glob(k)) if image.is_file() and image!=a.dest];compose(files,a.dest,a.c,a.w)
