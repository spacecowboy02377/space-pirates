"""Pixel and geometry accounting; use the actual rendered PNGs, not proxy boxes."""
from base import check,sha,JS,CS,NEW,PATCH
from silhouette import compare as outlines
from PIL import Image
import numpy as np
import json,sys,math

ids=['02','05','10','24']
ends=['bow','front','rear','stern']
views={'web':['clean','open','seal','quarter',*ends,'rake','wide','broad'],'pose':['quarter',*ends],'motion':['break','drift']}
load=lambda p:json.loads(p.read_bytes())
def frame(f):
    with Image.open(f) as im:
        assert im.size==(1440,810)
        return np.array(im.convert('RGB'),dtype=np.int16)
def compare(a,b):
    d=np.max(np.abs(b-a),axis=2)
    return {str(k):int(np.count_nonzero(d>=k)) for k in (1,12,24,48,96)}
def measure(out,audit):
    data={};hashes={};compositors={};sourceChanges=[]
    before=load(out/'inputs.json');fresh=load(audit/'inputs.json')
    for k,h in before.items():
        if h!=fresh[k]:sourceChanges.append(k)
    for k in [JS,CS,*NEW]:
        assert (out/'trial'/k).read_bytes().splitlines()==(audit/'trial'/k).read_bytes().splitlines(),k
    # The first pre-implementation failure predates the interior-vertex counter.
    pilot=load(out/'base-survey.json')
    for row in pilot:
        for cap in row['caps']:cap.setdefault('exposed',0)
    assert pilot==load(audit/'base-survey.json')
    for k in ['trial-frame.json','trial-survey.json','registration.json','hits.json']:
        assert sha(out/k)==sha(audit/k),k
    for branch in ('base','trial'):
        for d in (out,audit):
            settings=load(d/(branch+'-managed.json'))['rows']
            for i,r in enumerate(settings):
                assert r['pose']==load(audit/'base-managed.json')['rows'][i]['pose']
    b=load(audit/'base-survey.json');t=load(audit/'trial-survey.json');reg=load(audit/'registration.json')
    managed=load(audit/'trial-managed.json')
    for a,trial,r,c in zip(b,t,reg,managed['rows'],strict=True):
        assert a['design']==r['design']==c['design']==trial['design']
        assert a['pivots']==trial['pivots'] and a['live']==trial['live']
        assert r['inserts']==c['insertBytes'] and r['ironBytes']==c['privateBytes']
        assert c['handleCounts']==[8,8,0,0,8,0,8,0,8,0,8]
        assert all(x['seated']==18 and x['outer']<2e-5 for x in r['fits'])
        assert [cap['exposed'] for cap in trial['caps']]==c['exposed']
        assert all(x['deep']==0 for x in a['caps'])
        assert all(x['blocked']==x['samples']==170 for x in trial['caps'])
        k=str(a['design']).zfill(2);data[k]={'live':trial['live'],'deep':[x['deep'] for x in trial['caps']],
            'seamAreaM2':[x['m2'] for x in trial['caps']],'triangles':r['parity']['triangles'],
            'webGeometryBytes':r['inserts']+r['privateBytes'],'scfGeometryBytes':c['privateBytes']+c['insertBytes']}
    for kind,names in views.items():
        base=out/f'base-{kind}';trial=out/f'trial-{kind}'
        baseline=load(base/'render.json');candidate=load(trial/'render.json');assert not baseline['errors'] and not candidate['errors']
        assert baseline['env']==candidate['env'] and baseline['env']['hdr']
        for branch in (base,trial):
            for path in sorted(branch.iterdir()):hashes[path.relative_to(out).as_posix()]=sha(path)
            if kind!='motion':
                diff=compare(frame(branch/'24-quarter.png'),frame(branch/'compositor.png'));compositors[branch.name]=diff
        for report in (baseline,candidate):
            assert set(report['rows'])=={k+'-'+view for k in ids for view in names}
        for k in ids:
            row=data[k];row[kind]={}
            for view in names:
                key=k+'-'+view;a,b=[r['rows'][key] for r in (baseline,candidate)];p=key+'.png'
                assert all(a[m]==b[m] for m in ('eye','aim','fov','managedPose'))
                assert b['recorded']==(kind=='pose')
                change=compare(frame(base/p),frame(trial/p));live=view in ('clean','open','seal')
                assert b['insert']==b['geometry']-a['geometry']==(0 if live else row['triangles'])
                assert b['submits']-a['submits']==(0 if live else 3)
                if live:assert change['1']==0 and b['drawn']==a['drawn']
                else:assert change['24']>0,(key,kind)
                if view=='break':assert a['looseQuads']==b['looseQuads']>0
                if view=='drift':assert b['velocity']-a['velocity']==3
                row[kind][view]={'pixels':change,'metresToAim':math.dist(a['eye'],a['aim']),
                    'deltaGPUCalls':b['drawn']['calls']-a['drawn']['calls'],'deltaSubmittedTriangles':b['drawn']['triangles']-a['drawn']['triangles']}
                if view=='quarter' and kind=='web':row.update(baselineTriangles=a['geometry'],baselineSubmits=a['submits'])
                if view in ('open','seal'):row['live'][view+'VsIntact']=compare(frame(base/(k+'-clean.png')),frame(base/p))
            print(kind,k,'px24',[(v,r['pixels']['24']) for v,r in row[kind].items()],'delta calls',[r['deltaGPUCalls'] for r in row[kind].values()])
    print('Compositor vs canvas:',compositors)
    coverage=outlines(out/'masks')
    hashes['masks/render.json']=sha(out/'masks/render.json')
    obj={'patchSha256':sha(PATCH),'audit':audit.name,'inputsDifferingSincePilot':sourceChanges,'maskCoverage':coverage,
        'compositorVsCanvas':compositors,'data':data,'sha256':hashes}
    (out/'metrics.json').write_text(json.dumps(obj,indent=2)+'\n')
    allCaps=[c for a in t for c in a['caps']];par=[o['parity'] for o in reg];fits=[c for a in reg for c in a['fits']]
    print('Rays',sum(c['deep'] for c in allCaps),'deep of',sum(c['samples'] for c in allCaps), 'vertices',sum(p['vertices'] for p in par),'max error',max(p['maxMetres'] for p in par),'tested against 3D',sum(f['tested'] for f in fits),'root intersections',sum(f['seated'] for f in fits))
    print('Images:',sum(n.endswith('.png') for n in hashes),'source drift before fresh audit',sourceChanges)
if __name__=='__main__':measure(check(sys.argv[1]),check(sys.argv[-1]))
