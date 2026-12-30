"""Verify the recorded browser trials, then cut 1:1 comparisons. No rendering or retouching."""
from pathlib import Path
from zipfile import ZipFile
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from check import ROOT,OUT,sha

WEB=OUT/'WebGL'
ART=OUT/'Originals'
assets=json.loads((OUT/'assets.json').read_bytes())
data=json.loads((WEB/'render.json').read_bytes())
frames=data['frames']

def image(name,arm):return Image.open(WEB/f'{name}-{arm}.png').convert('RGB')

def validate():
    assert not data['errors'] and data['info']['level']==1 and data['info']['timer']
    assert sha(Path(__file__).with_name('GhostMark.patch').read_bytes())==assets['patch']
    assert sha((OUT/'04.4.png').read_bytes())==assets['near']['png']['sha256'][0]
    assert sha((OUT/'04.4-lod.png').read_bytes())==assets['far']['png']['sha256'][0]
    assert data['files']['A'].keys()==data['files']['B'].keys()
    assert {q for q in data['files']['A'] if data['files']['A'][q]!=data['files']['B'][q]}=={'hull/24.glb','hull/lod/24.glb'}
    with ZipFile(ROOT/'Evidence/Packages/Release044/SolarCutthroats-Flight.zip') as z:
        for q,h in data['files']['A'].items(): assert sha(z.read('Builds/Playtest/Flight/'+q))==h,q
    for tier,key,file in [('near','hull/24.glb','24_great.png'),('far','hull/lod/24.glb','24_great-lod.png')]:
        assert [data['files'][arm][key] for arm in 'AB']==assets[tier]['glb']['sha256']
        assert sha((ART/file).read_bytes())==assets[tier]['png']['sha256'][1]
    assert frames['cut']['pose']['hole'][3]>0 and frames['close']['pose']['hole'][3]==0
    # Two distinct poses restore the same camera to within the last double ULP.
    np.testing.assert_allclose(frames['cut']['pose']['camera'],frames['close']['pose']['camera'],rtol=0,atol=1e-12)
    assert frames['cut']['A']['depth']!=frames['close']['A']['depth']
    assert len(frames)==7 and frames['fleet']['pose']['tier']=='lod'
    out={}
    for name,item in frames.items():
        def get(arm,expected):
            assert sha((WEB/f'{name}-{arm}.png').read_bytes())==expected
            return np.asarray(image(name,arm),dtype=np.int16)
        a,b=[get(q,item[q]['sha256']) for q in 'AB']
        assert a.shape==b.shape==(1080,1920,3)
        for k in ('depth','budget'):assert item['AA'][k]==item['A'][k]==item['B'][k]
        repeats=[]
        for arm,ref in [('A',a),('B',b)]:
            if 'mixedHash' not in item[arm]:continue
            h=item[arm]['mixedHash']
            repeats.append(0 if h==item[arm]['sha256'] else int(abs(get(arm+'-mix',h)-ref).max()))
        aa=a if item['AA']['sha256']==item['A']['sha256'] else get('AA',item['AA']['sha256'])
        noise=np.max(abs(a-aa),axis=2);d=np.max(abs(a-b),axis=2)
        y,x=np.where(d>2);assert len(x)>100
        x0,y0,x1,y1=map(int,item['pose']['bounds']);d[y0-20:y1+21,x0-20:x1+21]=0
        assert max([noise.max(),d.max(),*repeats])<=2,('unexpected non-paint movement',name)
        out[name]=dict(changed_gt2=len(x),bounds_gt2=list(map(int,[x.min(),y.min(),x.max(),y.max()])),
                       outsidePixels=int(np.count_nonzero(d)),outsideMax=int(d.max()),aaPixels=int(np.count_nonzero(noise)),
                       aaMax=int(noise.max()),crosscheckMax=repeats)
    return out

def gpu(name):
    measurements=data['timing'][name];batch=measurements['batch'];expected=frames[name]['A']['budget'];results={}
    for kind in ['AA','AB']:
        rows=measurements[kind]
        assert len(rows)==(24 if kind=='AA' else 48) and batch==8
        for i,p in enumerate(rows):
            assert p['order']==('AB' if i%2==0 else 'BA') and p['A']['step']==p['B']['step']
            for arm in 'AB':
                assert p[arm]['ns']>0
                for k in ('calls','triangles'):assert p[arm][k]==batch*expected[k]
        gpu=np.array([[p[q]['ns'] for p in rows] for q in 'AB'])/1e6/batch
        cpu=np.array([[p[q]['submit'] for p in rows] for q in 'AB'])/batch
        delta=gpu[1]-gpu[0]
        results[kind]={'pairs':len(rows),'batch':batch,'gpuMedian':np.median(gpu,axis=1).tolist(),
                       'gpuP95':np.percentile(gpu,95,axis=1).tolist(),'cpuSubmitMedian':np.median(cpu,axis=1).tolist(),
                       'pairedMedian':float(np.median(delta)),'pairedAbsP95':float(np.percentile(abs(delta),95))}
    return results

PAPER='#0c1120';INK='#fff1d6';SEA='#99cad4';GILT='#e5b26b'

def text(sheet,xy,words,size,colour=INK,face='consola'):
    font=ImageFont.truetype('C:/Windows/Fonts/'+face+'.ttf',size)
    ImageDraw.Draw(sheet).text(xy,words,font=font,fill=colour,anchor='lt')

def page(height,what):
    sheet=Image.new('RGB',(1840,height),PAPER)
    text(sheet,(40,28),'24   /   Secondhand Ghost',42,INK,'georgia')
    text(sheet,(938,40),what,21,SEA)
    for x,label in [(40,'04.4    /    Shipyard'),(938,'04.5    /    The Last Fix')]:
        text(sheet,(x,98),label,23,GILT)
    return sheet

def sheets():
    s=page(1260,'GREAT SAIL     /     NATIVE PAINT    +    DISTANT MAP')
    for x,path,lod in [(40,OUT/'04.4.png',OUT/'04.4-lod.png'),(938,ART/'24_great.png',ART/'24_great-lod.png')]:
        s.paste(Image.open(path).convert('RGB').crop((337,24,1199,984)),(x,135))
        s.paste(Image.open(lod).convert('RGB'),(x,1110))
        text(s,(x+224,1142),'1536 x 1024   /   centre crop above',19)
        text(s,(x+224,1181),'192 x 128     /   complete LOD at left',19,SEA)
    s.save(OUT/'Cloth.png')
    s=page(1928,'FLIGHT    /    HIGH    /    1920 x 1080    /    1:1 CROPS')
    for x,arm in [(40,'A'),(938,'B')]:
        def panel(name,xx,y,rect,label):
            text(s,(x+xx,y),label,18,SEA);s.paste(image(name,arm).crop(rect),(x+xx,y+29))
        panel('close',0,146,(632,107,1494,550),'32 m    /    Close helm      114° azimuth   +10° elevation')
        panel('helm',0,644,(525,140,1387,742),'72 m    /    Default helm     88° azimuth   +30° elevation')
        panel('cut',0,1296,(830,192,1256,522),'32 m    /    Aft puncture')
        panel('reverse',436,1296,(685,250,1111,580),'51 m    /    Reverse face')
        panel('side',0,1676,(829,362,1133,558),'72 m   /   Low broadside')
        panel('wide',314,1676,(838,409,1100,605),'152 m   /   Wide')
        panel('fleet',586,1676,(509,416,785,612),'360 m   /   Remote LOD')
    s.save(OUT/'Helm.png')

if __name__=='__main__':
    summary={'validatedStockFlightAssets':len(data['files']['A']),'matched':validate(),
             'timingsMs':{k:gpu(k) for k in ['helm','close']},
             'deltaBytes':{k:sum(assets[tier][k]['delta'] for tier in ['near','far']) for k in ['glb','scf']}}
    sheets();(OUT/'summary.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf8');print(json.dumps(summary,indent=2))
