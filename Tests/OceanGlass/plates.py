"""Evidence plates from measured captures, not illustrations or recolourings."""
from pathlib import Path
import json
import sys
from PIL import Image, ImageDraw, ImageFont
from fixture import OUT, sha


def sheet(path,cols,rows,w,h,tile):
    plate=Image.new('RGB',((w+10)*len(cols)+10,42+(h+38)*len(rows)),'#0b1019')
    draw=ImageDraw.Draw(plate)
    for i,name in enumerate(cols):draw.text((13+(w+10)*i,10),name,fill='#90dce6',font=ImageFont.load_default(16))
    for j,label in enumerate(rows):
        y=42+(h+38)*j
        draw.text((13,y),label,fill='#ecdfba',font=ImageFont.load_default(14))
        for i in range(len(cols)):
            im=tile(i,j);assert im.size==(w,h)
            plate.paste(im,(10+i*(w+10),y+22))
    plate.save(path)


def crop(path,spot,w,h):
    with Image.open(path) as im:
        x=im.width//2;y=round(im.height*(1-spot)/2)
        return im.crop((x-w//2,y-h//2,x+w//2,y+h//2)).convert('RGB')


def trials():
    keys=['Pacific','Baja'];names=['First','Ribbon','Path','Silk'];evidence=[]
    for name in names:
        run=OUT/name;views=json.loads((run/'views.json').read_text());receipt=json.loads((run/'receipt.json').read_text())
        row={'name':name,'trial':receipt['trial'],'baseline':receipt['original']}
        for key in keys:
            v=views[key];digest=sha((run/(key+'-B.png')).read_bytes());assert digest==v['hashes']['B']
            row[key]={'hash':digest,'core':v['regions']['core']['B'],'spot':v['meta']['spot'][1]}
        evidence.append(row)
    def tile(i,j):return crop(OUT/names[i]/(keys[j]+'-B.png'),evidence[i][keys[j]]['spot'],302,172)
    sheet(OUT/'Iterations.png',['Round / too hot','Soft round','Narrow ridge','Selected roll-off'],keys,302,172,tile)
    (OUT/'iterations.json').write_text(json.dumps(evidence,indent=2)+'\n')


def direct(live,rim,haze):
    for run in (live,rim,haze):assert run.parent==OUT
    rows=['Pacific','Baja','Cities'];data=json.loads((live/'views.json').read_text())
    def tile(i,j):
        key=rows[j];path=[live/(key+'Lean-A.png'),live/(key+'Lean-B.png'),rim/(key+'Lean-B.png'),live/(key+'-B.png')][i]
        return crop(path,data[key]['meta']['spot'][1],364,204)
    sheet(rim/'Comparison.png',['Direct   /   stock','Direct   /   material only','Direct   /   material + rim','HDR   /   material only'],rows,364,204,tile)
    def ablate(i,j):return crop(haze/f'Pacific-Lean-{["Full","NoHaze"][j]}-{["A","B"][i]}.png',data['Pacific']['meta']['spot'][1],552,252)
    sheet(haze/'Ablation.png',['Direct   /   stock','Direct   /   material only'],['Actual frame','Attribution only   /   additive shell hidden on both sides'],552,252,ablate)


if __name__=='__main__':
    if len(sys.argv)==1:trials()
    else:direct(*[(OUT/label).resolve() for label in sys.argv[1:]])
