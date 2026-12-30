"""Use the same orbit / reticle / rival scope samples as CrestSafety; never drive its writer."""
from safety import *
from fit import check_sights, check_pose, check_axes
from models import captain_model
from geometry import load


def hull_of(rows):
    return Surface([Mesh(t[0],t[1],t[3].astype(float),t[4],t[5],t[-1]) for t in rows])


def aim(key,old,new,data,far=False):
    # Discard superseded ropes first. Only unchanged surfaces may excuse a rear occlusion.
    kept=[]
    for a,b in zip(old,new,strict=True):
        if np.array_equal(a[3],b[3]) and np.array_equal(a[-1],b[-1]):kept.append(a);continue
        mask=np.isin(view(a[3][a[-1]]),view(b[3][b[-1]]))
        kept.append((*a[:-1],a[-1][mask]))
    delta=added(old,new); prev=hull_of(kept)
    cases=[r for r in data if r['design']==int(key)]
    readings={s:[] for s in ('sight_errors','sights_behind_base','scope_overlays','deck_contacts','geometry_errors')}
    check_sights(key,delta,prev,[r for r in cases if 'own' in r],readings)
    check_axes(key,ANCHORS[key],load(key),delta,readings)
    actors=captain_model(); walk=[r['point'] for r in cases if r['label']=='deck']; assert len(walk)==2
    for foot in walk:
        for _,mat,raw,faces in actors:
            for client,flip in (('Flight',1),('Unity',-1)):
                check_pose(raw*[flip,1,1],faces,foot,client,mat,delta,readings)
    print(key,'far' if far else 'near',[(k,len(v) if isinstance(v,list) else v) for k,v in readings.items() if k!='axis_gaps_m'],flush=True)
    if readings['sight_errors']: print(*[(r['crest'],r['point'],r['label']) for r in readings['sight_errors']],sep='\n')
    return readings


if __name__=='__main__':
    data=json.loads(gzip.decompress((OUT/'traces.json.gz').read_bytes()))
    results={}
    for k in [key for key in sys.argv[1:] if key in ANCHORS] or ANCHORS:
        results[k]={}
        for distant in (False,True):
            old,new=[parts_at(root,k,distant) for root in [ROOT,LAB]]
            results[k]['far' if distant else 'near']=aim(k,old,new,data,distant)
    if len(results)==4:
        (OUT/'sights.json').write_text(json.dumps(results,indent=1,allow_nan=False)+'\n')
    for k,panels in results.items():
        for tier,row in panels.items():
            assert not any(row[x] for x in ('geometry_errors','sight_errors','scope_overlays','deck_contacts')),(k,tier)
