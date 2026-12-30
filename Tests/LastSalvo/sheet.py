"""Select real decoded presentation frames; all text goes in the sheet gutters only."""
import argparse
from pathlib import Path
import json
import av
from PIL import Image, ImageDraw, ImageFont

BASE = Path(__file__).resolve().parents[2] / 'Evidence/LastSalvo'


def contact(root, seconds, preview):
    data = json.loads((root / 'take.json').read_text(encoding='utf-8'))
    with av.open(str(root / 'Last-Salvo.mp4')) as movie:
        stream = movie.streams.video[0]
        stream.thread_type = 'AUTO'
        duration = movie.duration / av.time_base
        if not seconds:
            count = 24 if preview else 12
            seconds = [(i+.36)*duration/count for i in range(count)]
        assert all(0 <= t < duration for t in seconds) and seconds == sorted(set(seconds))
        cols, width = (4, 416) if preview else (3, 672)
        rows = (len(seconds)+cols-1)//cols
        height = width*9//16
        gap, caption, top = (6, 24, 4) if preview else (15, 38, 100)
        sheet = Image.new('RGB',(width*cols + (cols+1)*gap,top+(height+caption)*rows+gap),(7,14,25))
        draw = ImageDraw.Draw(sheet)
        def font(name,size):
            return ImageFont.truetype('C:/Windows/Fonts/'+name+'.ttf',size)
        mono = font('consola',16 if preview else 20)
        if not preview:
            draw.text((gap+4,16),'SOLAR CUTTHROATS    /    THE LAST SALVO',font=font('bahnschrift',35),fill='#f5e3be')
            draw.text((gap+6,61),f"{data['hud'][0]['ownName']}  /  {data['hud'][0]['target']}      ·      SOLO RAID   +   FLIGHT 04.2".upper(),font=mono,fill='#8cdddf')
            draw.text((sheet.width-gap-6,41),f'1920 × 1080    /    {duration:.2f} s    /    ONE TAKE',anchor='rm',font=mono,fill='#acc0d8')
        stamps = []
        for i,frame in enumerate(movie.decode(video=0)):
            t=float(frame.time)
            if t < seconds[len(stamps)]:
                continue
            k=len(stamps)
            x=gap+(width+gap)*(k%cols)
            y=top+(height+caption)*(k//cols)
            still=frame.to_image().resize((width,height),Image.Resampling.LANCZOS)
            sheet.paste(still,(x,y))
            draw.text((x+3,y+height+3),f'00:{t:06.3f}',fill='#d0e2ef',font=mono)
            if not preview:
                draw.text((x+width-4,y+height+3),f'FRAME  {i:04d}',fill='#80bdbf',font=mono,anchor='ra')
            stamps.append({'frame':i,'time':round(t,6)})
            if len(stamps)==len(seconds):
                break
        assert len(stamps)==len(seconds)
        target = root / ('Preview.jpg' if preview else 'Contact.jpg')
        with target.open('xb') as dst:
            sheet.save(dst, 'JPEG', quality=95, subsampling=0)
        print(stamps)


if __name__ == '__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--take', required=True)
    p.add_argument('--preview', action='store_true')
    p.add_argument('seconds', type=float, nargs='*')
    args=p.parse_args()
    root = (BASE / args.take).resolve()
    assert root.parent==BASE and root.name.startswith('take-')
    contact(root,args.seconds,args.preview)