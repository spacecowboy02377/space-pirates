"""Take-specific pixel witnesses, all cropped from the delivered MP4 without contrast changes."""
from pathlib import Path
import json
import sys
import av
import numpy as np
from PIL import Image, ImageDraw, ImageFont

BASE = Path(__file__).resolve().parents[2] / 'Evidence/Underway'


def measure(root):
    regions=json.loads((root/'samples.json').read_text(encoding='utf-8'))
    moments=sorted({m for r in regions for m in r['times']})
    frames={}
    with av.open(str(root/'Underway.mp4')) as movie:
        movie.streams.video[0].thread_type='AUTO'
        for i,frame in enumerate(movie.decode(video=0)):
            t=moments[len(frames)]
            if frame.time<t:
                continue
            frames[t]=(i,round(frame.time,6),frame.to_image())
            if len(frames)==len(moments):
                break
    gap=16
    width=540
    sheet=Image.new('RGB',(3*width+4*gap,24+len(regions)*350),'#070e19')
    draw=ImageDraw.Draw(sheet)
    font=ImageFont.truetype('C:/Windows/Fonts/consola.ttf',19)
    heading=ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',23)
    report={'crops':[]}
    for row,r in enumerate(regions):
        y=row*350+15
        draw.text((gap,y),r['label'],font=heading,fill='#f5e3be')
        for k,t in enumerate(r['times']):
            i,sec,image=frames[t]
            x=gap+(gap+width)*k
            patch=image.crop(r['box'])
            assert patch.width==2*patch.height
            scale=width/patch.width
            sheet.paste(patch.resize((width,width//2),Image.Resampling.NEAREST if scale>1 else Image.Resampling.LANCZOS),(x,y+34))
            draw.text((x,y+311),f'00:{sec:06.3f}    /    {scale:g}×    /    FRAME {i:04d}',font=font,fill='#a9d9e1')
            red,green,blue=np.asarray(patch,dtype=np.int16).transpose(2,0,1)
            violet=(blue>=165)&(blue>green+34)&(red>=65)
            luma=np.asarray(patch.convert('L'))
            record={'label':r['label'],'frame':i,'seconds':sec,'box':r['box'],
                    'p99MaxChannel':int(np.quantile(np.maximum.reduce([red,green,blue]),.99)),
                    'totalPixels':int(luma.size),'p99Luma':int(np.quantile(luma,.99)),
                    'lumaAtLeast180':int((luma>=180).sum()),'violetPixels':int(violet.sum())}
            if 'signal' in r:
                for key in ['signal','star']:
                    left,top,right,bottom=r[key][k]
                    gray=np.array(image.crop((left,top,right,bottom)).convert('L'),dtype=float)
                    weights=np.maximum(0,gray-np.median(gray)-10)
                    assert np.count_nonzero(weights)>=5, 'not enough signal'
                    yy,xx=np.indices(gray.shape)
                    record[key]=[round(left+float(np.average(xx,weights=weights)),2),round(top+float(np.average(yy,weights=weights)),2)]
            report['crops'].append(record)
        if 'signal' in r:
            trio=report['crops'][-3:]
            def displacement(key):
                return np.subtract(trio[-1][key],trio[0][key])
            a,b=displacement('signal'),displacement('star')
            report['drift']={
                'seconds':round(trio[-1]['seconds']-trio[0]['seconds'],6),
                'streakPx':round(float(np.linalg.norm(a)),2),'starPx':round(float(np.linalg.norm(b)),2),
                'relativeXY':(a-b).round(2).tolist(),'relativePx':round(float(np.linalg.norm(a-b)),2)}
    sheet.save(root/'Details.png')
    (root/'measurements.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(*report['crops'],report.get('drift'),sep='\n')


if __name__=='__main__':
    root=(BASE/sys.argv[1] if len(sys.argv)>1 else BASE).resolve()
    assert root==BASE or root.parent==BASE
    measure(root)
