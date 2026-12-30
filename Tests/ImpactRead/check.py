"""Cross-client behavior contracts. Never infer a contact merely because a bolt is gone."""
from collections import Counter, defaultdict
import hashlib
import json
from math import dist

NAMES=['Cannon','Missile','Repeater','Solar laser','Storm lance']
SOUNDS=['cannon','missile','bullet','laser','laser']
PARTS=['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail']
BURST={'native':9,'flight':18}


def insist(ok,*context):
    if not ok:raise ValueError(context)


def close(a,b):
    return dist([a[k] for k in 'xyz'],[b[k] for k in 'xyz'])<.005


def effect_row(client,out,ended,started,fail,test,f):
    unit=BURST[client]
    sparks=out['sparks']
    hits=[e for e in ended if e['outcome']=='hit']
    # Use the exact C# terminal positions as a multiset. A hand-off creates
    # two separate projectiles at the very same time and point.
    impact=sum(any(close(p,e['p']) for e in hits) for p in sparks)
    muzzle=sum(any(close(p,s['p']) for s in started) for p in sparks)
    insist(impact+muzzle==len(sparks) and impact%unit==muzzle%unit==0,test,f,client,'unattributed sparks')
    if impact!=len(hits)*unit:fail['duplicate or missing contact'].append([test,f,client,len(hits),impact//unit])
    if muzzle:fail['generic sparks at launch'].append([test,f,client,muzzle//unit])
    for shot in hits:
        insist(any(close(p,shot['p']) for p in sparks),test,f,'missing contact',shot['id'])
    return [muzzle//unit,impact//unit]


def renders(test,r,j):
    f=r['w']['frame'];insist((test,f)==(j['test'],j['frame']),'tape ordering')
    for who in ('own','enemy'):
        a=r[who]['view'];b=j[who]['view']
        for k in ('columns','iris','contacts','vent','field','sounds'):
            insist(a[k]==b[k],test,f,who,k,a[k],b[k])
        for k in ('button','alarm'):
            insist(a['hud'][k]==b['hud'][k],test,f,who,k,a['hud'][k],b['hud'][k])
        # Both show four rows; native retains through 200 ticks, Flight through 169.
        vessel=r['u' if who=='own' else 'v']['ship']
        for output,window in [(a,200),(b,169)]:
            expected=[e['text'] for e in reversed(r['w']['events']) if e['ship']==vessel and f-e['frame']<=window][:4]
            insist(output['hud']['log']==expected,test,f,who,'receipt ordering',expected,output['hud']['log'])
        for client in (r,j):
            one=client[who]['view'];two=client[who]['repeat']
            insist(not two['sparks'] and not two['sounds'],test,f,who,'replayed one-shot')
            for k in ('columns','iris','contacts','vent','field','hud'):
                insist(one[k]==two[k],test,f,who,'repeat',k)
    return r['own']['view'],r['enemy']['view']


def audit(tape,flight):
    rgb=tape[0]['rgb'];insist(rgb==flight['rgb'] and len(set(map(tuple,rgb)))==5,'atlas samples',rgb)
    insist(all(c[3]>0 for c in rgb),'empty spectrum')
    rows=iter(flight['rows']);cases=defaultdict(list);fail=defaultdict(list);report={};total=Counter();signature=hashlib.sha256()
    for entry in tape[1:]:cases[entry['test']].append(entry)
    for test,records in cases.items():
        launches=[r for r in records if r['type']=='fire'];ends=[r for r in records if r['type']=='end']
        views=[r for r in records if r['type']=='view']
        insist(launches and len(launches)==len(ends) and len(views)>2,test,'missing trial')
        by_id={r['id']:r for r in launches};insist(len(by_id)==len(ends),test,'bolt ids')
        for e in ends:
            b=by_id[e['id']];insist(b['kind']==e['kind'] and b['frame']<e['frame'],test,'shot identity')
            deflected=any(x['text']=='Shot deflected' and close(x['at'],e['p']) for x in e['news'])
            hit=any(x['ship']==e['owner'] and x['kind']=='impact' and close(x['at'],e['p']) for x in e['news'])
            insist(int(hit)+int(deflected)+int(e['life']<=0)==1,test,e['id'],'ambiguous terminal event')
            e['outcome']='deflection' if deflected else 'hit' if hit else 'miss'
            total[e['outcome']]+=1
        alarm=[];first_hit=None;last=None;trace=[];rapid=False;seen=[]
        for r in views:
            w=r['w'];f=w['frame'];j=next(rows);a,b=renders(test,r,j);total['views']+=1
            insist(len(w['events'])<=24 and (last is None or f>last),test,'clock or ring')
            own=next(x for x in w['ships'] if x['id']==r['u']['ship'])
            other=next(x for x in w['ships'] if x['id']==r['v']['ship'])
            # Ignore opaque allocation IDs only. Compare all actual shot paths, wounds,
            # ship resources, hands and alarm dispatches across the isolated patch.
            sample=[test,f,w['ships'],w['people'],a['sounds'],b['sounds']]
            for k in ('shots','holes'):sample.append([{p:v for p,v in item.items() if p!='id'} for item in w[k]])
            signature.update(json.dumps(sample,sort_keys=True,separators=(',',':')).encode())
            started=[x for x in launches if last is not None and last<=x['frame']<f]
            ended=[e for e in ends if last is not None and last<e['frame']<=f]
            fresh=[e for e in w['events'] if e['id'] not in seen];seen=[e['id'] for e in w['events']]
            last=f
            active=[q['kind'] for q in w['shots']]
            for q in w['shots']:
                src=by_id[q['id']];insist(q['kind']==src['kind'] and q['area']==src['area'],test,'live round mutated')
            if set(active)=={2,3}:rapid=True
            insist(not any(a['iris']),test,f,'gunner got own muzzle flash')
            insist({i for i,n in enumerate(a['columns']) if n}==set(active),test,f,'scope round identity',active,a['columns'])
            insist(a['hud']['button']==r['u']['primary'] and a['hud']['alarm']==r['u']['warning'],test,'label mismatch')
            insist('alarm' not in a['sounds'],test,'shooter received rival alarm')
            if 'alarm' in b['sounds']:alarm.append(f)
            if first_hit is None and (r['v']['leaks'] or other['mode']==1):first_hit=f
            if r['v']['leaks'] or other['mode']==1:insist(b['hud']['alarm'],test,f,'no defender warning')
            shell=sum(h['open'] and h['ship']==other['id'] for h in w['holes'])
            insist((a['vent']>0)==bool(shell),test,f,'vents vs hull state',shell)
            for shot in started:
                k=shot['kind'];event=shot['fire']
                insist(event['kind']==SOUNDS[k] and event['who'] and shot['next']!=k,test,'switch')
                if test=='watch':
                    insist(shot['armed']==1 and k==2 and a['hud']['button']=='Point defence',test,'lookout identity')
                if test not in ('ring-edge','late-shield'):
                    insist(event['id'] in seen and event['kind'] in a['sounds'],test,f,'launch not dispatched')
                if f-shot['frame']<=4:
                    insist(b['iris'][k]==sum(x['kind']==k for x in started),test,f,'missing/double launch iris',k)
                if k!=4 and NAMES[k] not in event['text']:
                    fail['launch omits round'].append([test,f,k,event['text'],a['hud']['button']])
            if started and test=='mixed':insist(all(a['columns']) and b['iris']==[1]*5,test,'not simultaneous')
            for end in ended:
                k=end['kind'];result=end['outcome']
                if result=='deflection':
                    signal=next(x for x in fresh if x['text']=='Shot deflected')
                    expected=[signal['id']] if f-signal['frame']<=9 else []
                    insist(a['contacts']==expected and b['contacts']==expected and a['field'],test,'screen contact')
                    if test=='late-shield':
                        insist(not expected and not a['sounds'] and not b['sounds'],test,'stale burst or audio replay')
                    else:
                        insist(b['field'] and 'flare' in a['sounds'],test,'missing timely contact')
                    insist(signal['text'] in a['hud']['log'] and not w['holes'] and not a['vent'],test,'deflection HUD')
                elif result=='miss':
                    misses=[e for e in fresh if e['kind']=='miss' and e['ship']==end['owner']]
                    if not misses:fail['miss has no result'].append([test,f,k,a['hud']['log']])
                    else:
                        insist(len(misses)==1 and misses[0]['text'] in a['hud']['log'] and NAMES[k] in misses[0]['text'],test,'miss feedback')
                        insist(misses[0]['who']==by_id[end['id']]['fire']['who'] and not a['contacts'] and 'miss' not in a['sounds'],test,'false alarm')
                else:
                    confirms=[e for e in fresh if e['ship']==end['owner'] and e['kind']=='impact' and close(e['at'],end['p'])]
                    insist(len(confirms)==sum(x['outcome']=='hit' and close(x['p'],end['p']) for x in ended),test,'contact reports')
                    insist(any(e['text'] in a['hud']['log'] for e in confirms) and not a['contacts'],test,f,'hit not reported')
                    insist(other['name'] in confirms[0]['text'],test,'lost target name')
                    if not any(NAMES[k] in e['text'] and e['who']==by_id[end['id']]['fire']['who'] for e in confirms):
                        fail['hit lacks original gunner or round'].append([test,f,k,confirms[0]['text']])
            fx={}
            for client,output in [('native',r),('flight',j)]:
                v=output['own']['view'];z=output['enemy']['view']
                insist(v['sparks']==z['sparks'],test,f,'spark count differs by viewpoint')
                fx[client]=effect_row(client,v,ended,started,fail,test,f)
                total[client+'LaunchBursts']+=fx[client][0];total[client+'ContactBursts']+=fx[client][1]
            if started or ended or 'dock' in a['sounds']:
                trace.append(dict(frame=f,active=active,columns=a['columns'],observerIris=b['iris'],
                                  gunsight=a['hud']['button'],log=a['hud']['log'],defender=b['hud']['alarm'],
                                  contacts=a['contacts'],calls=a['sounds'],received=b['sounds'],
                                  genericBursts=fx,ammo=own['ammo'],flares=own['flares']))
            if own['docked']:
                insist(test=='service' and own['ammo']==70 and own['flares']==6 and a['sounds']==['dock'],test,'service')
                insist('70 RDS' in a['hud']['ready'] and '70 rounds' in j['own']['view']['hud']['ready'],test,'stale service')
                insist('serviced' in a['hud']['alarm'] and not any(a['columns']) and not a['contacts'],test,'ghost after dock')
                total['services']+=1
        insist(alarm==([] if first_hit is None else [first_hit]),test,'bell/lockout',alarm,first_hit)
        if test=='switch':insist(rapid and [e['kind'] for e in ends]==[3,2],test,'same gunner overlap')
        if test in ('relay','twin-drive'):insist(ends[0]['frame']==ends[1]['frame'] and ends[0]['p']==ends[1]['p'],test,'coincident impacts')
        if test.startswith('part-'):insist(ends[0]['zones']==[PARTS.index(test[5:])],test,'wrong part')
        if test=='near-laser':insist(not any(r['w']['shots'] for r in views),test,'packet contains projectile')
        if test=='ring-edge':insist(views[1]['w']['events'][0]['kind']=='impact' and len(views[1]['w']['events'])==24,'rollover')
        if test=='service':insist(views[-1]['w']['ships'][0]['ammo']==69 and any(x['ammo']==69 and x['flares']==5 for x in trace),'no post-dock shot')
        total['alarms']+=len(alarm);total['shots']+=len(launches)
        report[test]=dict(interval=views[0]['spacing'],alarms=alarm,terminal=[(e['frame'],e['kind'],e['outcome']) for e in ends],trace=trace)
    insist(next(rows,None) is None and total['services']==1,'incomplete tape')
    insist(all('part-'+part in report for part in PARTS) and all('round'+str(i) in report for i in range(5)),'coverage')
    return dict(summary=dict(cases=len(cases),**total,findings={k:len(v) for k,v in fail.items()}),
                spectra=rgb,mechanicsAndCuesSHA256=signature.hexdigest(),failures=fail,cases=report)


def compare(results):
    a,b=results['before'],results['after']
    insist(set(a['failures'])=={'duplicate or missing contact','generic sparks at launch','launch omits round',
                                 'hit lacks original gunner or round','miss has no result'},'baseline changed',a['summary'])
    insist(not b['failures'],'candidate failed',b['summary'])
    insist(a['mechanicsAndCuesSHA256']==b['mechanicsAndCuesSHA256'],'state or dispatch regression')
    for test,case in a['cases'].items():
        other=b['cases'][test];insist(case['terminal']==other['terminal'],test,'terminal changed')
        for x,y in zip(case['trace'],other['trace'],strict=True):
            insist(all(x[k]==y[k] for k in x if k not in {'genericBursts','log'}),test,'unrelated presentation changed')
