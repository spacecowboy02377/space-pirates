"""A silent, quarter-speed comparison of photographed phases. Never interpolates a frame."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from hashlib import sha256
import json

folder=Path(__file__).resolve().parents[2]/'Evidence/Boardblade'
proof=json.loads((folder/'results.json').read_text())
assert proof['patch']==sha256((folder/'boardblade.diff').read_bytes()).hexdigest()
clips=[('board-captain','BOARDING   /   Captain',800,408),('helm-crew','HELM   /   Crew attack',790,430),('mutiny-captain-shot','CAPTAIN   /   Sidearm',790,452),('mutiny-officer-shot','OFFICER   /   Sidearm',774,406)]
fields=[-1,0,3,6,9,12,15,18,24,30]
width=322;height=354;frames=[]
book=ImageFont.truetype('arialbd.ttf',15);small=ImageFont.truetype('arial.ttf',14);title=ImageFont.truetype('arialbd.ttf',20)
for phase in fields:
    image=Image.new('RGB',(94+(width+6)*len(clips),106+2*height),'#091321')
    d=ImageDraw.Draw(image);gold='#fbcb88';blue='#7ae3ed';white='#fcf7e8'
    d.text((18,10),'BOARDBLADE   /   DECK REPLAY',font=title,fill=white)
    d.text((380,14),'Flight 1600 x 900   /   1:1 crops   /   1/4 speed   /   captured samples only   /   holds at ends',font=small,fill=blue)
    d.text((image.width-18,10),'BEFORE' if phase<0 else f'+{round(phase*1000/60):03d} ms',font=title,fill=gold,anchor='ra')
    for col,(name,label,cx,cy) in enumerate(clips):
        x=88+(width+6)*col;d.text((x,48),label,font=book,fill=white)
        for row,tag in enumerate(['stock','trial']):
            top=74+(height+6)*row;left=cx-width//2;upper=cy-height//2
            if col==0:d.text((15,top+height//2),tag.upper(),font=book,fill=[gold,blue][row])
            with Image.open(folder/tag/'shots'/f'{name}-{phase}.png') as im:
                if im.width==640:left-=480;upper-=190
                assert 0<=left<=im.width-width and 0<=upper<=im.height-height
                image.paste(im.crop((left,upper,left+width,upper+height)),(x,top))
    frames.append(image)
duration=[650]+[round((b-a)*4000/60) for a,b in zip(fields[1:],fields[2:])]+[720]
file=folder/'replay.webp'
frames[0].save(file,format='WEBP',append_images=frames[1:],save_all=True,duration=duration,loop=0,lossless=True,method=2)
with Image.open(file) as im:
    assert im.n_frames==len(frames)
    for i,picture in enumerate(frames):
        im.seek(i);im.load();assert im.convert('RGB').tobytes()==picture.tobytes()
        assert im.info['duration']==duration[i]
    print('Verified lossless playback:',im.n_frames,'phases,',sum(duration),'ms with holds,',im.size,'px,',file.stat().st_size,'bytes.')
