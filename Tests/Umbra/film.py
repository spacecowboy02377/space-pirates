"""Assemble or validate four undisturbed 30 Hz Flight takes. Only the lower-third labels are added."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import subprocess

import av
import numpy as np
from PIL import Image, ImageDraw, ImageFont


SHIPS = {'02':'Keelwing', '24':'Secondhand Ghost', '05':'Silk Knife', '10':'Shearwater'}
CUTS = ['02-dusk','24-dawn','05-dusk','10-dawn']
DARK = '#07101d'
BRASS = '#f5d092'
CYAN = '#8cdeea'


def font(name, size):
    return ImageFont.truetype('C:/Windows/Fonts/'+name+'.ttf',size)


def label(name):
    ident,mode = name.split('-')
    width,h = 740,132
    item = Image.new('RGBA',(width,h))
    d = ImageDraw.Draw(item)
    for x in range(width):
        factor = max(0,min(1,(width-x)/220))
        d.line((x,0,x,h),fill=(4,12,24,int(206*factor)))
    d.rectangle((54,24,57,105),fill=BRASS)
    d.text((81,26),ident+'   /   '+SHIPS[ident],font=font('georgiab',39),fill='#fff5e4',anchor='lt')
    d.text((83,82),'ENTERING SHADOW' if mode=='dusk' else 'BACK INTO SUNLIGHT',font=font('consolab',24),fill=CYAN,anchor='lt')
    return item


def source(path):
    meta=json.loads((path/'frames.json').read_bytes())
    assert not meta['errors'] and (meta['width'],meta['height'],meta['quality'])==(1920,1080,2)
    items=meta['captures'];assert len(items)==480
    for i,row in enumerate(items):
        assert row['name']==CUTS[i//120] and row['filename']==f'{i:04}.jpg'
        if i%120:assert row['tick']==items[i-1]['tick']+1
        assert row['triangles']>10000 and row['calls']>10
    return items


def picture(path, row):
    with Image.open(path/row['filename']) as img:
        assert img.size==(1920,1080)
        return img.convert('RGB')


def encode(path, rows, target):
    if target.exists():raise FileExistsError(target)
    labels={k:label(k) for k in CUTS}
    settings=['ffmpeg','-nostdin','-hide_banner','-loglevel','error','-n','-f','rawvideo','-pix_fmt','rgb24','-s','1920x1080','-framerate','30','-i','pipe:0','-an',
              '-vf','scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p','-c:v','libx264','-preset','medium','-crf','15',
              '-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-movflags','+faststart','-metadata','title=Solar Cutthroats | Eclipse | Flight replay',str(target)]
    with subprocess.Popen(settings,stdin=subprocess.PIPE) as p:
        with p.stdin as stream:
            for row in rows:
                image=picture(path,row)
                tag=labels[row['name']]
                image.paste(tag,(0,902),tag)
                stream.write(image.tobytes())
        if p.wait()!=0:raise RuntimeError('FFmpeg failed')


def verify(path, rows, target, poster):
    cols,w,h,gap,base=3,544,306,6,90
    sheet=Image.new('RGB',((w+gap)*cols+gap,base+(h+gap)*4),DARK)
    draw=ImageDraw.Draw(sheet)
    draw.text((26,23),'SOLAR CUTTHROATS   /   ECLIPSE',font=font('bahnschrift',38),fill=BRASS,anchor='lt')
    draw.text((sheet.width-27,32),'LOW EARTH ORBIT     /     FLIGHT REPLAY',font=font('consola',24),fill=CYAN,anchor='rt')
    err=[];count=0;seen=set()
    with av.open(str(target)) as video:
        assert len(video.streams.video)==1 and not video.streams.audio
        stream=video.streams.video[0];stream.thread_type='AUTO'
        assert stream.average_rate==30 and stream.width==1920 and stream.height==1080
        for i,frame in enumerate(video.decode(video=0)):
            assert abs(frame.pts*float(frame.time_base)-i/30)<.0001
            sample=frame.to_image().convert('RGB')
            small=sample.resize((192,108));digest=sha256(small.tobytes()).hexdigest()
            assert digest not in seen, f'frozen frame {i}'
            seen.add(digest)
            j=i%120;count+=1
            if j in (5,61,113):
                col=(5,61,113).index(j)
                sheet.paste(sample.resize((w,h),Image.Resampling.LANCZOS),(gap+col*(w+gap),base+(i//120)*(h+gap)))
            if j%10==0 or j==119:
                rgb=np.asarray(sample,dtype=np.float32)[:900]
                original=np.asarray(picture(path,rows[i]),dtype=np.float32)[:900]
                err.append(float(np.abs(rgb-original).mean()))
    assert count==len(rows)==480 and max(err)<6,(count,max(err))
    sha=sha256(target.read_bytes()).hexdigest()
    print(f'PASS {count} distinct decoded frames, 16 seconds at 30 Hz, no audio; largest source RGB MAE {max(err):.3f} across {len(err)} probes')
    print(target.name,target.stat().st_size,sha)
    if not poster.exists():sheet.save(poster)
    else:
        with Image.open(poster) as saved:assert saved.tobytes()==sheet.tobytes()


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    parser.add_argument('take',type=Path);parser.add_argument('--check',action='store_true')
    args=parser.parse_args();rows=source(args.take);target=args.take/'Eclipse.mp4'
    if not args.check:encode(args.take,rows,target)
    verify(args.take,rows,target,args.take/'Transit.png')
