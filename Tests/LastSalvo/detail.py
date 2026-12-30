"""Two decisions in one real raid. Assemble lossless, native-resolution video crops."""
import argparse
from io import BytesIO
import json
from pathlib import Path

import av
from PIL import Image, ImageDraw, ImageFont
from film import BASE, digest


TAKE = BASE/'take-10-enbi0t0a'
VIDEO = TAKE/'Last-Salvo.mp4'
STILL = TAKE/'Damage.png'
VIDEO_SHA = 'd2417899548d710961b3ac6acc2c025df078410df169b7d702f0918afe5d92d5'
TRACE_SHA = '2a5a5a5509d8dfbb54d4620e299b8b72013147f4ea3b05f328b3135fedee5a23'
PALE, BRASS, LAGOON, LINE, NIGHT = '#f4efdf', '#e5bc75', '#79e2d1', '#2d5057', '#07131f'
# Same rectangle on each side of the cut. Times index this one recording, not a fresh run.
CUTS = [
    (10.24, 648, 254, '01    Before the hit', '58% hull   /   fore curtain intact'),
    (11.29, 648, 254, '02    Torn curtain', '58% hull   /   24 sail damage'),
    (22.38, 88, 78, '03    Disabled', '10% hull   /   missile in flight'),
    (26.21, 88, 78, '04    Broken apart', '0% hull   /   salvage only'),
]
WIDTH, HEIGHT = 704, 450


def frames():
    assert digest(VIDEO) == VIDEO_SHA and digest(TAKE/'take.json') == TRACE_SHA
    world = json.loads((TAKE/'take.json').read_bytes())['world']
    with av.open(str(VIDEO)) as movie:
        movie.streams.video[0].thread_type = 'AUTO'
        i = 0
        for n, frame in enumerate(movie.decode(video=0)):
            seconds, left, top, title, caption = CUTS[i]
            if frame.time < seconds:
                continue
            assert frame.width == 1920 and frame.height == 1080
            assert frame.time-seconds < .04
            row = min(world, key=lambda v:abs(v['ms']-frame.time*1000))
            assert abs(row['ms']-frame.time*1000) < 50
            assert row['rival'] == 24 and row['design'] == 10
            assert row['hull'] == [58,58,10,0][i] and row['mode'] == [0,0,1,3][i]
            if i <= 1:
                assert row['station'] == 'Starboard 1'
                assert any((area,loss)==(5,24) for _,area,loss in row['wounds']) == bool(i)
            elif i == 2:
                assert any((kind,target,area)==(1,row['enemy'],1) for _,kind,target,area in row['bolts'])
            pixels = frame.to_image().crop((left,top,left+WIDTH,top+HEIGHT))
            yield title,caption,n,frame.time,pixels
            i += 1
            if i == len(CUTS):
                return
    raise ValueError('missing decoded frames')


def compose():
    items=list(frames())
    image=Image.new('RGB',(1496,1280),NIGHT)
    draw=ImageDraw.Draw(image)

    def label(x,y,text,w,size,ink=PALE,right=False,font='bahnschrift'):
        face=ImageFont.truetype(f'C:/Windows/Fonts/{font}.ttf',size)
        assert draw.textlength(text,font=face) <= w, text
        draw.text((x,y),text,font=face,anchor='rm' if right else 'lm',fill=ink)

    label(32,34,'SOLAR CUTTHROATS    /    FLIGHT 04.2    /    SOLO RAID',860,20,BRASS,font='consola')
    label(32,83,'Secondhand Ghost   /   Damage log',992,44)
    label(1464,38,'SHEARWATER   10   →   24   GHOST',520,20,LAGOON,True,'consola')
    label(1464,84,'From the gun, then the helm',424,25,PALE,True)
    origins=[]
    for i,(title,caption,n,stamp,pixels) in enumerate(items):
        x=32+728*(i%2)
        y=125+546*(i//2)
        image.paste(pixels,(x,y))
        origins.append((x,y))
        draw.rectangle((x,y+HEIGHT,x+WIDTH-1,y+HEIGHT+3),fill=LINE)
        draw.rectangle((x,y+HEIGHT,x+46,y+HEIGHT+3),fill=BRASS if i%2 else LAGOON)
        label(x,y+HEIGHT+31,title,464,29)
        label(x+WIDTH,y+HEIGHT+31,f'00:{stamp:06.3f}',219,22,LAGOON,True,'consola')
        label(x,y+HEIGHT+65,caption,WIDTH,23,BRASS,font='consola')
        print(n,round(stamp,6),title)
    draw.line((32,1217,1464,1217),fill=LINE,width=2)
    label(32,1247,'To capture a ship, stop firing once it’s disabled. Get closer than 64 m and press B to board.',1428,26)
    out=BytesIO()
    image.save(out,'PNG',compress_level=8)
    with Image.open(BytesIO(out.getvalue())) as sheet:
        for (x,y),item in zip(origins,items):
            assert sheet.crop((x,y,x+WIDTH,y+HEIGHT)).tobytes()==item[-1].tobytes()
    return out.getvalue()


if __name__=='__main__':
    if not __debug__:
        raise SystemExit('Use normal Python with checks enabled')
    cli=argparse.ArgumentParser(description=__doc__)
    group=cli.add_mutually_exclusive_group(required=True)
    group.add_argument('--check',action='store_true')
    group.add_argument('--draft',type=Path)
    group.add_argument('--save',action='store_true')
    args=cli.parse_args()
    data=compose()
    if args.check:
        assert STILL.read_bytes()==data
    else:
        with (STILL if args.save else args.draft).open('xb') as output:
            output.write(data)
    print('PASS 4 matched 1:1 crops;',len(data),'bytes')
