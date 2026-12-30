"""Compare matched single-action replays, then assemble unretouched 1:1 deck crops."""
from pathlib import Path
import hashlib, json, math, statistics
from PIL import Image, ImageDraw, ImageFont, ImageChops

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Evidence/Boardblade'
TAGS=['stock','trial']
TAPE=OUT/'takes.jsonl'
sha=lambda f: hashlib.sha256(f.read_bytes()).hexdigest()
rows={r['key']:r for r in map(json.loads,TAPE.read_text().splitlines()) if r['t']==24}
shots=[-1,0,3,6,9,12,15,18,24,30]
full=[-1,6,15,30]
result={'method':'10 independent accepted GameSession strikes. Flight WebGL, 60 Hz render, 10 Hz snapshots. Frame 0 is first observation, not command time. Pixels are projected mesh landmarks, not segmentation. Native geometry is managed CPU replay, not GPU imagery. Both renderers tested in each local placement basis.','patch':sha(OUT/'boardblade.diff'),'inputs':sha(TAPE),'cases':{},'parity':{},'checks':{},'pairedFrames':0,'unchangedBystanderFrames':0,'photos':0}
read=lambda f:json.loads(f.read_text(encoding='utf8'))
path=lambda tag,key,i: OUT/tag/'shots'/f'{key}-{i}.png'
def atrace(tag,key):
    d=read(OUT/tag/'shots'/(key+'.json'))
    assert not d['errors'] and d['inputs']==result['inputs'] and d['meta']['size']==[1600,900]
    for name,digest in d['files'].items(): assert sha(ROOT/name)==digest,name
    d['shared']={k:v for k,v in d['files'].items() if not k.startswith('Evidence/Boardblade/')}
    d['w']={x['i']:x for x in d['frames']};assert list(d['w'])==list(range(-1,34))
    return d

def profile(w,gun):
    visible=[r for r in w.values() if r['line']];fr=[r['i'] for r in visible]
    data={'traceFrames':fr,'peakDraws':max(r['calls'] for r in w.values()),'activeFrames':sum(r['active'] for r in w.values()),'releaseJumpPx':math.dist(w[27]['edge'],w[28]['edge'])}
    if gun:
        data.update(gripLateralM=abs(w[4]['gripLocal'][0]),muzzleLateralM=abs(w[4]['tipLocal'][0]),gripToSternumPx=math.dist(w[4]['hand'],w[4]['sternum']),muzzleToSternumPx=math.dist(w[4]['edge'],w[4]['sternum']),boreMinDot=min(w[i]['aim'] for i in range(11)))
    else:
        data.update(peakOriginGapPx=max((math.dist(r['edge'],r['line'][0]) for r in visible),default=None),peakOriginGapM=max((r['originGap'] for r in visible),default=None),guardHeightM=w[2]['tipLocal'][1],strikeReachM=w[6]['tipLocal'][2],recoveryLateralM=w[12]['tipLocal'][0],guardToLowM=w[2]['tipLocal'][1]-w[12]['tipLocal'][1],recoveryReachM=w[12]['tipLocal'][2],screenTravelPx=sum(math.dist(w[i]['edge'],w[i+1]['edge']) for i in range(2,11)))
    if fr:
        data.update(liveTipGapAtHitM=w[4 if gun else 6]['originGap'],chestGapAtHitM=w[4 if gun else 6]['terminalGap'])
    return data

for tag in TAGS:
    parity=read(OUT/tag/'parity.json');parity.pop('shots');result['parity'][tag]=parity
    summary=(OUT/tag/'tests.tap').read_text(encoding='utf8').splitlines()
    result['checks'][tag]={a.split()[1]:int(a.split()[2]) for a in summary if a.startswith(('# pass ','# fail ','# tests '))}
assert len(rows)==10
native=[[json.loads(x) for x in (OUT/t/'native.jsonl').read_text().splitlines()] for t in TAGS]
assert len(native[0])==len(native[1])==result['parity']['trial']['frames']
for a,b in zip(*native):
    assert all(a[k]==b[k] for k in ['key','i','reflect','idle'])
    if not rows[a['key']]['packet']['ui']['defending'] or a['i']>=28:assert a['from']==b['from'] and a['to']==b['to']
result['nativeIdleMatches']=len(native[0])
result['axisParity']={}
for tag in TAGS:
    p=read(OUT/tag/'axis-parity.json');p.pop('shots');result['axisParity'][tag]=p
assert result['axisParity']['trial']['worstMesh']<.00015
result['axisInputs']=sha(OUT/'axis.jsonl')
result['allCentrelineSamples']=sum(result[q]['trial']['sections'] for q in ('parity','axisParity'))
result['allNativeFrames']=sum(result[q]['trial']['frames'] for q in ('parity','axisParity'))
axes=[[json.loads(x) for x in (OUT/t/'axis-native.jsonl').read_text().splitlines()] for t in TAGS]
assert len(axes[0])==len(axes[1])==result['axisParity']['trial']['frames']
assert all(a['idle']==b['idle'] for a,b in zip(*axes))
result['nativeIdleMatches']+=len(axes[0])
extra=(OUT/'trial/axis-tests.tap').read_text(encoding='utf8').splitlines()
result['checks']['axisTrial']={a.split()[1]:int(a.split()[2]) for a in extra if a.startswith(('# pass ','# fail ','# tests '))}
assert result['checks']['axisTrial']['pass']==6 and result['checks']['axisTrial']['fail']==0
result['trialTestsPassed']=result['checks']['trial']['pass']+result['checks']['axisTrial']['pass']
for key,row in rows.items():
    gun=row['action']=='bullet';post=row['packet']['ui']['defending'];a,b=[atrace(tag,key) for tag in TAGS]
    assert a['meta']==b['meta'] and a['shared']==b['shared'] and a['bundle']!=b['bundle']
    result['webGL']=a['meta']
    case=result['cases'][key]={'defending':post,'rank':row['rank'],'kind':row['action'],'acceptedTick':row['fire'],'hp':[a['w'][-1]['hp'],a['w'][0]['hp']]}
    assert case['hp'][0]>case['hp'][1]>0
    for i,x in a['w'].items():
        y=b['w'][i]
        for field in ['clock','tick','hp','deck','defending','camera','hud','history','idle','idleRig','bystanders','range','base']:
            assert x[field]==y[field],(key,i,field)
        assert not y['idleRig'] and y['bystanders']
        result['pairedFrames']+=1;result['unchangedBystanderFrames']+=len(y['bystanders'])
        if not post or i<0 or i>=28:
            assert x['actor']==y['actor'] and x['victim']==y['victim'],(key,i,'root')
        if i<0 or i>=28:assert x['edgeM']==y['edgeM'] and not y['active'] and not y['line']
        if i<0 or i>=28:assert x['calls']==y['calls'] and x['tris']==y['tris']
        if i==28:case['lastTransformDrawDelta']=y['calls']-x['calls']
    for tag,d in zip(TAGS,(a,b)):
        case[tag]=profile(d['w'],gun)
        for i in shots:
            with Image.open(path(tag,key,i)) as im:
                assert im.size==((1600,900) if i in full else (640,440)); im.verify()
            result['photos']+=1
    x,y=case['stock'],case['trial']
    assert bool(x['traceFrames'])!=post and y['traceFrames']==list(range(11 if gun else 12))
    assert max(y['liveTipGapAtHitM'],y['chestGapAtHitM'])<.001
    if post:assert y['releaseJumpPx']<1
    if gun:
        assert y['boreMinDot']>.9995 and y['gripLateralM']>.43
        if not post:assert y['gripLateralM']>x['gripLateralM']+.1 and y['gripToSternumPx']>x['gripToSternumPx']+3
    else:
        assert y['peakOriginGapPx']<.01 and y['peakOriginGapM']<.001 and y['guardToLowM']>.75
        if not post:assert x['peakOriginGapPx']>30 and y['guardToLowM']>x['guardToLowM']+.1
    for i in (-1,30):
        images=[Image.open(path(t,key,i)).convert('RGB') for t in TAGS]
        diff=ImageChops.difference(*images);h=diff.histogram()
        case['pre' if i<0 else 'settled']={'over4Channels':sum(c for k,c in enumerate(h) if k%256>4),'meanAbsoluteRGB':sum((k%256)*c for k,c in enumerate(h))/sum(h)}
        assert sum((k%256)*c for k,c in enumerate(h))/sum(h)<.2

cases=list(result['cases'].values());paired=[v for v in cases if not v['defending']];blades=[v for v in paired if v['kind']=='cutlass'];guns=[v for v in paired if v['kind']=='bullet']
agg=result['comparison']={}
for tag in TAGS:
    agg[tag]={'postedVisible':sum(bool(v[tag]['traceFrames']) for v in cases if v['defending']),'walkingPeakBladeGapPx':max(v[tag]['peakOriginGapPx'] for v in blades),'walkingAvgBladeDropM':statistics.mean(v[tag]['guardToLowM'] for v in blades),'walkingAvgGripDistanceM':statistics.mean(v[tag]['gripLateralM'] for v in guns),'walkingAvgMuzzleToChestPx':statistics.mean(v[tag]['muzzleToSternumPx'] for v in guns),'walkingAvgCutTravelPx':statistics.mean(v[tag]['screenTravelPx'] for v in blades)}
    agg[tag]['walkingAvgGripToSternumPx']=statistics.mean(v[tag]['gripToSternumPx'] for v in guns)
agg['leastActiveAimDot']=min(v['trial']['boreMinDot'] for v in cases if v['kind']=='bullet')
agg['peakPostReleaseJumpPx']=max(v['trial']['releaseJumpPx'] for v in cases if v['defending'])
agg['maxSettleMeanAbsoluteRGB']=max(v['settled']['meanAbsoluteRGB'] for v in cases)
agg['peakPreStrikeMeanAbsoluteRGB']=max(v['pre']['meanAbsoluteRGB'] for v in cases)
assert result['photos']==len(TAGS)*len(shots)*len(rows)
(OUT/'results.json').write_text(json.dumps(result,indent=2),encoding='utf8')
print(json.dumps({k:v for k,v in result.items() if k not in ['cases','parity']},indent=2))

# No retouching, resampling, synthetic arrows or pasted-in weapons. Labels are outside the crops.
ink='#fcf7e8';blue='#7ae3ed';gold='#fbcb88';back='#091321'
def font(px,bold=False):return ImageFont.truetype('arialbd.ttf' if bold else 'arial.ttf',px)
def sheet(name,title,items,cols,width,height):
    margin=20;gutter=6;header=84;row_h=height*2+gutter+46
    img=Image.new('RGB',(margin*2+len(cols)*(width+gutter)-gutter+62,header+len(items)*row_h+14),back);d=ImageDraw.Draw(img)
    d.text((margin,12),title,font=font(23,True),fill=ink)
    d.text((margin,44),'FLIGHT   /   1600 x 900   /   1:1 crops   /   elapsed from first received strike   /   unmodified HUD',font=font(14),fill=blue)
    for col,(i,label) in enumerate(cols):
        x=margin+62+col*(width+gutter);d.text((x,68),f'{label}    {round(i*1000/60)} ms',font=font(14,True),fill=gold)
    for row,(key,label,cx,cy) in enumerate(items):
        top=header+row*row_h;d.text((margin,top+8),label,font=font(16,True),fill=ink)
        for side,tag in enumerate(TAGS):
            y=top+32+side*(height+gutter);d.text((margin,y+height//2-8),['Stock','Trial'][side],font=font(15,True),fill=[gold,blue][side])
            for col,(i,_) in enumerate(cols):
                x=margin+62+col*(width+gutter);left=cx-width//2;upper=cy-height//2
                if i not in full:left-=480;upper-=190
                with Image.open(path(tag,key,i)) as src:
                    assert 0<=left<=src.width-width and 0<=upper<=src.height-height
                    img.paste(src.crop((left,upper,left+width,upper+height)),(x,y))
    img.save(OUT/(name+'.png'))
sheet('blade','BOARDING    /    Cutlass edge and return',[
 ('board-captain','Captain boarding   /   disabled vessel, 4 m separation',800,406),('board-close','Captain boarding   /   close range, dark side',795,400)],[(0,'Guard'),(3,'Sweep'),(6,'Strike'),(12,'Release')],312,358)
sheet('mutiny','MUTINY    /    Opposing blades',[
 ('mutiny-crew','Crew   /   incoming attack',800,452),('mutiny-officer','Officer   /   incoming attack',804,415)],[(0,'Guard'),(3,'Sweep'),(6,'Strike'),(12,'Release')],336,342)
sheet('sidearms','MUTINY    /    Ranked sidearms',[
 ('mutiny-captain-shot','Captain   /   outward brace and bore alignment',782,480),('mutiny-officer-shot','Officer   /   firing across deck in shadow',757,405)],[(0,'Raise'),(3,'Fire'),(9,'Extension'),(18,'Return')],292,274)
sheet('defend','DEFENCE    /    Accepted strikes from a station',[
 ('helm-captain','Helm   /   captain cuts',800,426),('helm-crew','Helm   /   incoming crew cut',804,421),('helm-captain-shot','Helm   /   captain shoots',800,432),('watch-officer-shot','Lookout   /   officer shoots',800,456)],[(3,'Opening'),(6,'Contact'),(24,'Return')],584,324)
