"""Contact sheet from native readbacks. No pixel interpolation or retouching."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import hashlib
import json

base = Path(__file__).resolve().parents[2] / 'Evidence' / 'KeelHistory'
body = lambda size: ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', size)
strong = lambda size: ImageFont.truetype('C:/Windows/Fonts/seguisb.ttf', size)
rows = [
    ('crew-pair', '45', (574, 252), '01   Cabin   /   Keelwing, frame 45', 'CPU pose reference'),
    ('crew-pair', '82', (546, 263), '02   Open deck   /   Keelwing, frame 82', 'CPU pose reference'),
    ('paired', '02-High-136', (350, 166), '03   First split frame   /   Keelwing, frame 136', 'Remote colour response'),
    ('paired', '10-High-166', (345, 236), '04   Torn curtain + rigging   /   Shearwater, frame 166', 'Remote colour response'),
]
navy='#0b1420';gold='#efbe74';white='#edf4fa';grey='#a6bcd0';blue='#6edde2'
im=Image.new('RGB',(1280,1724),navy);d=ImageDraw.Draw(im)
def text(x,y,txt,fill=white,font=None):d.text((x,y),txt,fill,font=font or body(18))
text(27,16,'Flight 04.4    /    Motion on the player’s ship',white,strong(31))
text(28,65,'High     •     1280 × 720     •     60 Hz replay     •     3× nearest-neighbour crops of the WebGL layer',grey,body(19))
for i,(folder,prefix,(x,y),title,label) in enumerate(rows):
    top=106+i*374
    key='result' if folder=='crew-pair' else prefix.rsplit('-',1)[0]
    record=json.loads((base/folder/(key+'.json')).read_text())
    entry=next(r for r in record['rows'] if r['level']==1 and r['frame']==int(prefix.split('-')[-1]))
    if folder=='crew-pair':a,b,n=entry['A']['ge8'],entry['B']['ge8'],entry['A']['n']
    else:a,b,n=(sum(g[k] for g in entry['groups'][1:]) for k in ('leakA','leakB','eligible'))
    text(28,top,title,gold,strong(21));text(752,top+2,f'Full mask ≥8 DN:   {a:,}  →  {b:,}    /    {n:,} samples',grey,body(18))
    columns=[('stock','04.4 stock'),('trial','Combined patch'),('reference' if folder=='crew-pair' else 'leak',label)]
    for j,(suffix,head) in enumerate(columns):
        file=prefix+'-'+suffix+'.png'; path=base/folder/file;left=28+415*j
        assert hashlib.sha256(path.read_bytes()).hexdigest()==record['files'][file]
        tile=Image.open(path).convert('RGB').crop((x,y,x+132,y+96)).resize((396,288),Image.Resampling.NEAREST)
        im.paste(tile,(left,top+65));text(left,top+35,head,blue if j==1 else white,strong(17))
text(28,1605,'Top: counts compare only the motion vectors, using the original shutter and history. Centre images show both fixes live.',grey,body(18))
text(28,1636,'Bottom: change only distant colour. Response ×4: red = stock rigging / hull, magenta = stock curtain, green = patch.',grey,body(18))
text(28,1667,'Threshold: largest RGB channel difference ≥8 of 255. Counts are over the full visible mask, not just the crop.',grey,body(18))
im.save(base/'witness.png')
print(base/'witness.png')

# Threshold the existing per-pixel diagnostic directly (R = min(255, 5 × DN)).
pulse=json.loads((base/'pulse/result.json').read_text())
im=Image.new('RGB',(1420,792),navy);d=ImageDraw.Draw(im)
text(27,16,'How long does one frame of shutter bleed last?',white,strong(30))
text(28,64,'Keelwing   /   High   /   frame 136: remove the remote colour contribution on the ship once. All subsequent inputs match.',grey,body(19))
text(27,126,'04.4',gold,strong(22));text(27,157,'stock',gold,strong(22));text(27,412,'Private',blue,strong(22));text(27,443,'patch',blue,strong(22))
for t in range(5):
    entry=next(q for q in pulse['rows'] if q['level']==1 and q['origin']==136 and q['delay']==t);left=127+255*t
    for j,key in enumerate(['stock','trial']):
        f=f'136-{t}-{key}.png';path=base/'pulse'/f;assert hashlib.sha256(path.read_bytes()).hexdigest()==pulse['files'][f]
        red=Image.open(path).getchannel('R');mask=red.point(lambda x:255 if x>=40 else 0)
        assert mask.histogram()[255]==entry[key]['ge8']
        tile=Image.new('RGB',red.size,'#03080d');tile.paste(gold if j==0 else blue,(0,0,*red.size),mask)
        tile=tile.crop((325,155,446,264)).resize((242,218),Image.Resampling.NEAREST)
        y=145+j*281;im.paste(tile,(left,y));text(left,y+224,f"{entry[key]['ge8']:,} px   /   peak {entry[key]['peak']}",white,strong(17))
    text(left,108,('Impulse' if not t else f'+{t} frame'+('s' if t>1 else '')),grey,strong(18))
text(28,711,'Lit pixels: response ≥8/255 in any RGB channel. Fixed 2× crop of the forward mast; counts and peaks use the entire frame.',grey,body(18))
text(28,742,'History off: no next-frame signal. This is a motion trail during the split, not a failure to clear history at a cut.',grey,body(18))
im.save(base/'trail.png');print(base/'trail.png')