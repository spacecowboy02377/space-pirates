"""Recheck packed evidence without the installed SDK, Chrome, or mutable game tree."""
import difflib, gzip, json, re, statistics as stats, sys
from PIL import Image, ImageChops
from lab import OUT, CS, PATCH, sha, save
from guard import gates


def load(p):return json.loads(p.read_bytes())

def timings(raw):
    if 'reason' in raw:return raw
    values={'pass':raw['pass']}
    for name,reads in raw['samples'].items():
        assert len(reads)==64
        blocks=[]
        for i in range(0,len(reads),2):
            pairs=reads[i:i+2]
            assert {p['order'] for p in pairs}=={'AB','BA'}
            a,b=[stats.mean(p[arm]['ns'] for p in pairs)/1e6 for arm in ('A','B')]
            assert min(a,b)>0
            blocks.append(b-a)
        values[name]={'blocks':len(blocks),'medianDeltaMs':round(stats.median(blocks),6),
                      'medianAbsDeltaMs':round(stats.median(map(abs,blocks)),6),
                      'rangeMs':[round(f(blocks),6) for f in [min,max]]}
    return values


def report(d):
    gates(d)
    pair=load(d/'pair.json');manifest=load(d/'inputs-before.json');arms=['before','after']
    assert load(d/'inputs-after.json')==manifest and len(manifest)==pair['filesRehashed']
    assert pair['patch']==sha(PATCH)
    code=[(d/arm/CS).read_text(encoding='utf8').splitlines(keepends=True) for arm in arms]
    patch=''.join(difflib.unified_diff(*code,fromfile='a/'+CS,tofile='b/'+CS))
    assert patch.encode()==PATCH.read_bytes()
    for k in [CS,'export/deck.json']:
        assert [sha(d/arm/k) for arm in arms]==pair['changes'][k]
    assert manifest[CS]==sha(d/'before'/CS)
    assert manifest['Art/Fitout/deck.json']==sha(d/'before/export/deck.json')
    for ext in ['views.json','stations.ndjson']:
        assert sha(d/('before-'+ext))==sha(d/('after-'+ext))
    frames=d/'Frames';book=load(frames/'readings.json');a,b=[book['arms'][arm] for arm in arms]
    assert sha(d/'before-views.json')==book['world']
    assert set(a['files'])==set(b['files'])
    assert [k for k in a['files'] if a['files'][k]!=b['files'][k]]==['hull/deck.json']
    assert a['images'].keys()==b['images'].keys()
    data={}
    for arm,stats0 in book['arms'].items():
        deck=d/arm/'export/deck.json';assert stats0['files']['hull/deck.json']==sha(deck)
        m=stats0['metrics'];assert m['quality']==1 and m['size']==[1920,1080]
        data[arm]={k:m[k] for k in ['parts','triangles','vertices','bufferBytes','meshes']}
        data[arm].update(jsonBytes=deck.stat().st_size,gzip9Bytes=len(gzip.compress(deck.read_bytes(),compresslevel=9,mtime=0)))
    data['delta']={k:data['after'][k]-v for k,v in data['before'].items()}
    frameset={};unchanged=[];walk=[]
    for name,p in a['images'].items():
        trial=b['images'][name];paths=[frames/f'{name}-{arm}.png' for arm in arms]
        assert list(map(sha,paths))==[p['png'],trial['png']]
        for k in p.keys()-{'triangles','png','pins'}:assert p[k]==trial[k],(name,k)
        for k in p['pins'].keys()-{'sheet fairlead'}:assert p['pins'][k]==trial['pins'][k]
        with Image.open(paths[0]) as left,Image.open(paths[1]) as right:
            assert left.size==right.size==(1920,1080)
            diff=ImageChops.difference(left.convert('RGB'),right.convert('RGB'))
            r,g,b0=diff.split();levels=ImageChops.lighter(r,ImageChops.lighter(g,b0)).histogram()
        delta=trial['triangles']-p['triangles']
        if p['weather']:
            assert delta==2*data['delta']['triangles'] and sum(levels[16:])>1000,name
            walk.append(name)
        else:
            assert delta==0 and p['png']==trial['png'] and sum(levels[1:])==0
            unchanged.append(name)
        frameset[name]={'design':p['design'],'calls':p['calls'],'submittedTriangles':[p['triangles'],trial['triangles']],
                        'markerPixels':p['witness']['byKind'],'pixelsMaxRgbDeltaAtLeast16':sum(levels[16:])}
    assert len(walk)==10 and sorted(unchanged)==['Hull02','Hull05','Hull10','Hull24']
    assert {frameset[n]['design'] for n in walk}=={2,5,10,24}
    data.update(frames=frameset,identicalHelm=sorted(unchanged),deckViews=walk,filesServedPerArm=len(a['files']),
                timing=timings(load(frames/'timer.json')),patchBytes=PATCH.stat().st_size,headroom=10500-data['after']['triangles'])
    return data

if __name__=='__main__':
    label=sys.argv[1];assert re.fullmatch('[a-zA-Z0-9_-]+',label)
    d=OUT/label;result=report(d);dest=d/'measurements.json'
    if '--record' in sys.argv:
        assert not dest.exists();save(dest,result)
    else:assert load(dest)==result
    print('PASS: patch, private source and paired exports, matched worlds, placement records and all captures')
    print('Static delta:',result['delta'],'; free triangles:',result['headroom'])
    print('Matched deck views:',len(result['deckViews']),'unchanged exterior views:',result['identicalHelm'])
    print('Timer:',result['timing'])
