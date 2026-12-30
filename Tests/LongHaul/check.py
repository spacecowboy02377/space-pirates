"""Offline verification of the full, unmodified 04.5 LongHaul campaign and PNGs."""
import argparse
import gzip
import json
import math
from pathlib import Path
from statistics import median
import zipfile
from hashlib import sha256, file_digest
from PIL import Image, ImageStat

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'Evidence/LongHaul'
ZIP = ROOT/'Evidence/Packages/Release045/SolarCutthroats-Flight.zip'
MANIFEST = ROOT/'Evidence/Release045/Release.json'


def read(p):
    return json.loads(p.read_bytes())


def digest(p):
    with p.open('rb') as f:
        return file_digest(f, 'sha256').hexdigest()


def vec(p):
    return tuple(p[k] for k in 'xyz')


def dot(p,q):
    return sum(a*b for a,b in zip(p,q))


def unit(v):
    norm = math.hypot(*v)
    return tuple(x/norm for x in v)


def rig_factor(prev,cur):
    # Undo the 2.6/s velocity relaxation over one tick. Project away the climb
    # component before comparing with the stock wind-adjusted tangential cruise.
    old = prev['s']
    new = cur['s']
    u = unit(vec(old['p']))
    x,y,z = u
    t = cur['f']/30
    wind = unit((.65*(.28*z-.13*y)+.62*math.sin(.14*t+4*z),
                 .65*(.13*x-z)+.36*math.cos(.09*t),
                 .65*(y-.28*x)+.55*math.cos(5*x+.08*t)))
    desired = [a+(b-a)*30/2.6 for a,b in zip(vec(old['v']),vec(new['v']))]
    tangent = [a-b*dot(u,desired) for a,b in zip(desired,u)]
    assert dot(unit(tangent),vec(new['f'])) > .99
    return math.hypot(*tangent)/(44*new['throttle']*(1+.16*dot(wind,unit(tangent))))


def weave(frames,level):
    values=[]
    for prev,cur in zip(frames,frames[1:]):
        if cur['f']-prev['f']!=1 or prev['r']!=cur['r'] or cur['s']['throttle']<.85 or cur['paused']:
            continue
        if any(b['ship']==1 for b in prev['holes']+cur['holes']):
            continue
        assert cur['s']['rig']==level and cur['s']['mode']==0
        values.append(rig_factor(prev,cur))
    assert len(values)>=10 and max(abs(v-(1+.06*level)) for v in values)<.001, (len(values),values[:4])
    return dict(level=level,pairs=len(values),median=round(median(values),6),min=round(min(values),6),max=round(max(values),6))


def check_run(folder):
    r=read(folder/'release.json')
    assert r['scenario']=='full' and r['ok'] and r['cleaned'] and r['freshBank'] and not (folder/'work').exists()
    assert r['origin']=='http://127.0.0.1:39751'
    ref=read(MANIFEST)
    assert r['sha256']==digest(ZIP)==ref['archives'][0] and r['manifestSHA256']==digest(MANIFEST)
    assert ref['executables']['current']==r['members']['Builds/Playtest/SolarCutthroats.exe']
    with zipfile.ZipFile(ZIP) as archive:
        assert {n:sha256(archive.read(n)).hexdigest() for n in archive.namelist() if not n.endswith('/')}==r['members']
    assert [run['name'] for run in r['runs']]==['iron','gold','crew']
    data={}; pictures=[]; manifests={}
    for run in r['runs']:
        name=run['name']; path=folder/name
        assert run['browserExit']==0 and run['stoppedByHarness'] and run['leaseReleased'] and run['portReleased']
        assert run['args']==['--no-browser','--port','39751','--saves',str(folder/'work/bank')]
        assert set(run['served'])=={'index.html','flight.js','style.css','pcm.js','hull/02.glb'}
        for member,value in run['served'].items():
            assert value==r['members']['Builds/Playtest/Flight/'+member]
        play=read(path/'play.json')
        frames=json.loads(gzip.decompress((path/'frames.json.gz').read_bytes()))
        assert play['ok'] and not play['errors'] and play['sockets']==1 and len(frames)==play['frames']>0
        assert all(s['render']['live'] and s['raid'] and s['render']['tris']>0 for s in play['starts'])
        assert all(v==run['ledgers']['Captain-02.json'][k] for k,v in play['final'].items())
        if data:
            prev=next(reversed(data.values()))[0]['final']
            assert all(s['bank']==prev and s['progress']==s['cargo']==s['gold']==0 for s in play['starts'])
        data[name]=(play,frames)
        assert sorted(play['photos'])==sorted(p.name for p in path.glob('*.png'))
        for pic in play['photos']:
            with Image.open(path/pic) as image:
                image.load();assert image.size==(1600,900) and ImageStat.Stat(image.convert('L')).stddev[0]>8
            pictures.append(name+'/'+pic)
        for p in path.iterdir():
            if p.is_file():manifests[p.relative_to(folder).as_posix()]=digest(p)
    manifests['release.json']=digest(folder/'release.json')
    return data,pictures,manifests


def contract(play,frames,ore,previous,bonus,price):
    cut,=play['cuts']; amount=cut['worth']; earnings=amount+bonus+175
    assert amount==price and cut['credits']==previous
    assert cut['ticks']==cut['seconds']*30==cut['paidToHoldAt']-cut['firstFrame']==(300 if ore=='iron' else 600)
    starts={f['f']-round(n['progress']*30) for f in frames for n in f['seams'] if n['id']==cut['id'] and n['owner']==1 and n['progress']>0}
    assert starts=={cut['firstFrame']}
    during=[f for f in frames if f['h']['mine']==cut['id']]
    assert len(during)>20 and all(f['h']['credits']==previous and f['h']['progress']==0 and f['ui']['distance']<=54 and f['ui']['speed']<9 for f in during)
    assert any('Extract '+ore in f['ui']['activity'] and .25<f['ui']['fraction']<.75 for f in during)
    paid=next(f for f in frames if f['h']['progress']==1)
    assert paid['s']['gold']+paid['s']['cargo']==cut['afterGold']+cut['afterOre'] and paid['h']['credits']==previous
    assert paid['h']['mine']==paid['s']['throttle']==paid['s']['nav']==0
    assert any(n['id']==cut['id'] and n['owner']==0 and n['cool']>=88 for n in paid['seams'])
    settle=play['settlement'];hold=price+bonus
    assert settle['before']['credits']==previous and settle['sale']==hold and settle['after']['credits']==previous+earnings
    assert f'Your share {hold} · Contract 175 cr' in settle['receipt'] and 'Contracts 1' in settle['receipt']
    assert sum(e['ship']==1 and 'Contract paid' in e['text'] for e in play['events'])==1
    balance=previous+earnings
    for b in play['purchases']:
        k=b['field']; cost={'level':165,'rig':135,'crawl':155,'plates':110}[k]
        assert b['before']['credits']==balance and b['cost']==cost and int(b['before'][k])+1==b['after'][k]
        balance-=cost
        assert b['after']['credits']==balance
    assert balance==play['final']['credits']
    return {'ticks':cut['ticks'],'wallMs':cut['elapsedMs'],'hold':hold,'credited':earnings,'afterDock':previous+earnings,'afterRefits':balance}


def audit(folder):
    data,pics,files=check_run(folder)
    iron,t=data['iron']; gold,g=data['gold']; crew,c=data['crew']
    assert iron['pause']['pauseMs']>=900 and iron['pause']['f']==iron['pause']['afterFrame'] and iron['pause']['progress']==iron['pause']['afterProgress']
    assert iron['contest']['gold'] and iron['contest']['progress']==0 and iron['contest']['who']==34
    assert any('claimed' in f['notice'].lower() and f['h']['mine']==0 and f['h']['credits']==250 for f in t)
    assert any(f['ui']['locked']==-1 and f['ui']['distance']<=99 and 'combat' in f['notice'].lower() and not f['s']['docked'] and f['h']['progress']==1 for f in t)
    assert any(b['owner']==34 and b['target']==1 for b in iron['shots'])
    assert any(e['ship']==1 and e['who']<0 and 'Deploying nanite' in e['text'] for e in iron['events'])
    assert any(e['ship']==1 and 'sealed' in e['text'] for e in iron['events'])
    assert any(e['ship']==1 and 'Salvaged' in e['text'] for e in iron['events'])
    combat=[f for f in t if f['s']['combat']>0]
    last=max(i for i,f in enumerate(combat) if i==0 or f['s']['combat']>combat[i-1]['s']['combat']+.01)
    reset=combat[last]; cleared=next(f for f in t if f['f']>combat[-1]['f'] and f['s']['combat']==0)
    assert abs((cleared['f']-reset['f'])-30*reset['s']['combat'])<4
    pay=contract(iron,t,'iron',250,40,84)
    pay2=contract(gold,g,'gold',pay['afterRefits'],160,185)
    capture=gold['capture'];prize=capture['id'];assert prize==34 and capture['hold']==160
    survivors={p['id'] for p in capture['before'] if p['ship']==prize}
    taken=survivors.intersection(p['id'] for p in capture['after'])
    assert len(survivors)==4 and not taken and 'Accept their crew' in capture['decision']
    assert any(p['id']==capture['who'] and p['ship']==prize and p['rank']==2 for p in capture['appointed'])
    escort=gold['escort'];assert escort['arrival']['range']<=54 and escort['home']['range']<=99 and escort['start']['range']>200
    assert any(e['ship']==prize and 'Clear of Anchorage' in e['text'] for e in gold['events'])
    assert any(f['h']['room']==0 and f['s']['nav']==escort['id'] and 'helm' in f['notice'] for f in g)
    assert all(abs(b['damage']-42)<.001 for b in iron['shots'] if b['kind']==4 and b['owner']==1)
    assert abs(capture['bolt']['damage']-42*1.16)<.001 and abs(capture['impact']['loss']-42*1.16)<.001
    counts=sorted(s['n'] for p,_ in data.values() for s in p['starts']);assert counts==list(range(3,13))
    for p,_ in data.values():
        for s in p['starts']:
            assert s['n']==len(s['roster']) and s['n']-1==sum(b['bot'] for b in s['roster'])
    assert all(row['persists']>.1 and row['braked']==0 and row['rounds']>=1 and len(row['seats'])==min(4,row['n']-1) for row in crew['rosters'])
    return dict(pngs=len(pics),crew=counts,iron=pay,gold=pay2,combatReset=reset['f'],firstClear=cleared['f'],seconds=round((cleared['f']-reset['f'])/30,3),weave=[weave(t,0),weave(g,1)],capturedHands=len(taken),escortMetres=[round(escort[n]['range'],1) for n in ['start','arrival','home']],files=files)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('name');parser.add_argument('--record',action='store_true');args=parser.parse_args()
    folder=OUT/args.name
    assert folder.parent==OUT and folder.name.startswith('full-')
    result=audit(folder);verified=folder/'verified.json'
    if args.record:
        with verified.open('x',encoding='utf-8') as dest:json.dump(result,dest,indent=2)
    if verified.exists():assert result==read(verified)
    print('PASS',json.dumps({k:v for k,v in result.items() if k!='files'},indent=2))
