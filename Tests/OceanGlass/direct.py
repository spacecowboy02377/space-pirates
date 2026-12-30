"""Check direct path captures against the independent HDR run and a projected sphere."""
import json
import math
import sys
from PIL import Image
import numpy as np
from fixture import OUT, TEST, sha


def load(path,key):
    return json.loads((path/(key+'.json')).read_text())


def pixels(path):
    with Image.open(path) as im:return np.asarray(im.convert('RGB'),dtype=np.int16)


def projected(meta):
    # Sphere at the origin; project a camera ray, not a colour or brightness threshold.
    p=np.array(meta['eye']);x,y,z,w=meta['quaternion']
    # Inverse rotate vector from lens to centre to get camera-space centre.
    v=-np.array([x,y,z]);q=-p+2*np.cross(v,np.cross(v,-p)-w*p)
    u,t=np.meshgrid(np.arange(1280)+.5-640,360-.5-np.arange(720))
    f=360/math.tan(math.radians(meta['fov']/2))
    a=(q[0]*u+q[1]*t-q[2]*f)/np.sqrt(u*u+t*t+f*f)
    closest=np.sqrt(np.maximum(0,p@p-np.maximum(0,a)**2))
    return closest<961,closest>969


def check(main,rim):
    assert main.parent==rim.parent==OUT
    rr=load(rim,'receipt');ref=load(main,'receipt')
    assert rr['materialOnly']==ref['trial'] and rr['patch']==ref['patch']
    assert sha((TEST/'LeanRim.diff').read_bytes())==rr['rim']
    for k in ('art','gpu','original','tape'):assert rr[k]==ref[k]
    assert not rr.get('warnings') and rr['fulfilled']==len(rr['art'])
    for k in ('orrery','globe-pose','stage','optics','firmament','earthshine'):
        file='src/'+k+'.js';assert ref['modules'][file]==rr['modules'][file]
    base=load(main,'views');allviews=load(rim,'views');result={}
    keys=[k for k in base if not k.endswith('Lean')]
    assert len(keys)==12 and set(allviews)==set(keys)|{k+'Lean' for k in keys}
    for k in keys:
        for arm in 'AB':assert allviews[k]['hashes'][arm]==base[k]['hashes'][arm],k
        item=allviews[k+'Lean'];paths=[rim/f'{k}Lean-{arm}.png' for arm in 'AB']
        for arm,p in zip('AB',paths):assert sha(p.read_bytes())==item['hashes'][arm]
        a,b=map(pixels,paths);m=item['meta'];inside,sky=projected(m)
        abs_diff=np.abs(b-a);outliers=np.max(abs_diff,axis=2)[sky]
        row=result[k]={'outsidePixels':int(sky.sum()),'outsideChanges':int((outliers>0).sum()),'outsideOver4':int((outliers>4).sum())}
        assert (outliers>4).sum()<50,(k,row)
        if k=='Launch':continue
        c=item['counts'];assert c['glint']==c['waterGlint'] and c['landLeak']==0
        q=item['regions']['globe'];row.update(stock=q['clipA'],both=q['clipB'],glint=c['glint'])
        assert q['clipB']<=q['clipA']+.0001
        if k=='Cities':assert item['mismatch']['raw']<300 and item['max']<24
        else:assert q['clipB']<.35*q['clipA']
        if k in ('Pacific','Baja'):
            target=pixels(main/f'{k}-B.png');mat=pixels(main/f'{k}Lean-B.png')
            row['fullRGB_MAE_to_HDR']=[float(np.mean(np.abs(img-target)[inside])) for img in (a,mat,b)]
            row['directCoreClip']=item['regions']['core']['clipB']
            assert row['directCoreClip']==0 and row['fullRGB_MAE_to_HDR'][2]<row['fullRGB_MAE_to_HDR'][1]
    motion={}
    for key,s in load(rim,'motion').items():
        for no,h in s['hashes'].items():assert sha((rim/f'{key}-{no}.png').read_bytes())==h
        r=s['roll'];assert len(r)==48
        row=motion[key]={'n':len(r),'peak':max(a['peak'] for a in r),'worstP99':max(a['p99'] or 0 for a in r)}
        if key=='inland':assert row['peak']<5 and all(x['mass']==0 for x in r)
        else:
            row['travel']=math.dist(r[0]['center'],r[-1]['center']);row['predicted']=math.dist(r[0]['goal'],r[-1]['goal'])
            row['maxStep']=max(math.dist(a['center'],b['center']) for a,b in zip(r,r[1:]));assert row['maxStep']<2
            if key=='pan':assert abs(row['travel']-row['predicted'])<2
    assert set(motion)=={'pan','coast','inland'}
    gpu={};windows=load(rim,'timing');assert len(windows)==9
    for control in (False,True):
        samples=[p for q in windows if q['control']==control for p in q['samples']];assert len(samples)==(144 if control else 288)
        assert all(p['A']['calls']==p['B']['calls'] and p['A']['triangles']==p['B']['triangles'] and p['A']['ns']>0 and p['B']['ns']>0 for p in samples)
        times=np.array([[p['A']['ns'],p['B']['ns'],p['B']['ns']-p['A']['ns']] for p in samples])/1e6
        gpu['AA' if control else 'AB']={'pairs':len(samples),'p50_A_B_paired':np.median(times,axis=0).tolist(),'p95_A_B_paired':np.quantile(times,.95,axis=0,method='inverted_cdf').tolist()}
        assert np.median(times[:,2])<.03
    evidence={'rim':rr['rim'],'patched':rr['trial'],'highUnchanged':len(keys),'lean':result,'motion':motion,'gpu':gpu}
    (rim/'verified.json').write_text(json.dumps(evidence,indent=2)+'\n');print(json.dumps(evidence,indent=2))


if __name__=='__main__':check(*[(OUT/name).resolve() for name in sys.argv[1:]])
