"""Run the live surface gate or pair it with the proposed single-file Flight patch, offline."""
import argparse
from copy import deepcopy
import json
import subprocess
import sys
import tempfile
from pathlib import Path

sys.dont_write_bytecode=True
import numpy as np
import audit
import candidate
import evidence
import fold
import managed
import primitives
import weave
from managed import HERE,OUT,HDRP,DATA,call,env

NODE=['node','--no-warnings']
TRIAL=[*NODE,'--import',(HERE/'trial.mjs').as_uri()]


def flight(work,node):
    print(call([*node,HERE/'flight.mjs'],work).strip(),flush=True)
    return json.loads((work/'flight.json').read_bytes())


def existing(work):
    logs=[]
    for label,args in [('Rendering (Python)',[sys.executable,'-B','-m','unittest','discover','-v','-s',HERE.parent/'Rendering']),
                       ('FinishFix (live)',[*NODE,'--test',HERE.parent/'FinishFix/finish.test.mjs']),
                       ('FinishFix (trial)',[*TRIAL,'--test',HERE.parent/'FinishFix/finish.test.mjs'])]:
        p=subprocess.run(args,cwd=work,env=env(work),text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=120)
        if p.returncode:raise AssertionError(p.stdout)
        logs.append(label+'\n'+p.stdout);print('PASS '+label,flush=True)
    return '\n'.join(logs)


def invariant(live,trial):
    # Same geometry, samplers, scalar factors, colour and pose. Only the signed gain and Harbor's V change.
    assert live.keys()==trial.keys()
    for k in live.keys()-{'models'}:assert live[k]==trial[k],k
    assert live['models'].keys()==trial['models'].keys()
    for ident,batches in live['models'].items():
        other=trial['models'][ident]
        if ident in audit.INTERIOR:
            assert batches==other,ident
            continue
        for a,b in zip(batches,other,strict=True):
            assert a['mesh']==b['mesh']
            m=deepcopy(a['material']);m['normal'][1]*=-1
            if ident in audit.CREW|{'Port','Market'}:
                for t in m['maps'].values():t['transform'][4]*=-1
                for p,q in zip(a['points'],b['points'],strict=True):
                    for key in ('i','corners','st'):assert p[key]==q[key]
            else:assert a['points']==b['points'],(ident,a['mesh'])
            assert m==b['material'],(ident,a['mesh'])


def compare(pairs):
    result={}
    for group in sorted({a['group'] for a,b in pairs}):
        subset=[(a,b) for a,b in pairs if a['group']==group]
        for a,b in subset:
            for key in ['group','slot','triangle','id','mesh','family']:assert a[key]==b[key]
            if a['shader']['ship'] or group=='fittings':
                for key in ['flightMAS','flightLinear','flightNormalRGB']:assert np.array_equal(a[key],b[key])
            if group in ('station','crew'):assert a['wrongUV'] and not b['wrongUV']
        both=[(a,b) for a,b in subset if a['valid'] and b['valid']]
        assert both and all(a['wrongGreen']==(group!='fittings') and not b['wrongGreen'] for a,b in both)
        assert all(not a['wrongRed'] for a,b in both)
        result[group]=dict(commonAxes=len(both),reversedY=[sum(x[k]['wrongGreen'] for x in both) for k in range(2)],
            misregistered=[sum(x[k]['wrongUV'] for x in subset) for k in range(2)])
        if subset[0][0]['shader']['ship']:
            medians=[float(np.median([pair[k]['equalGainDegrees'] for pair in subset])) for k in range(2)]
            assert medians[1]<medians[0];result[group]['equalGainMedianDegrees']=medians
    return result


def witness_indices(pairs):
    eligible=[i for i,(a,b) in enumerate(pairs) if a['valid'] and b['valid']]
    def category(x):
        g=x['group']
        if g=='fittings':return x['id']+'-'+x['primitive']['kind']
        return x['id'] if g in ('crew','station') else g
    selected={}
    for key in sorted({category(pairs[i][0]) for i in eligible}):
        opts=[i for i in eligible if category(pairs[i][0])==key]
        selected[key]=max(opts,key=lambda i:min(abs(x['sourceGreen']) for x in pairs[i]))
    selected['max-gloss']=max(eligible,key=lambda i:pairs[i][1]['flightMAS'][2])
    iron=[i for i in eligible if pairs[i][0]['mesh']=='Hull_iron']
    selected['Hull_iron']=max(iron,key=lambda i:abs(pairs[i][0]['sourceGreen']))
    selected['max-metal']=max(eligible,key=lambda i:pairs[i][1]['nativeMAS'][0])
    selected['min-AO']=min(eligible,key=lambda i:pairs[i][1]['nativeMAS'][1])
    for sign in (-1,1):
        opt=[i for i in eligible if pairs[i][0]['signedW']==sign and i not in selected.values()]
        selected['w'+str(sign)]=max(opt,key=lambda i:abs(pairs[i][0]['sourceGreen']))
    assert len(set(selected.values()))==len(selected)
    return selected


def witnesses(pairs,chunks,maps):
    result={};errors=[]
    for label,i in witness_indices(pairs).items():
        a,b=pairs[i];s=a['shader']
        target=np.array([a['uv'][0],1-a['uv'][1]])
        textures=s['web']['maps']
        raw={k:maps.footprint(t['file'],target,t['wrap']) for k,t in textures.items()}
        data=dict(row=evidence.paired_row(a,b),params=s['params'],native=s['native'],
                  nativeInputs=s['nativeInputs'],nativeTaps=raw,nativeTBN=s['nativeFrames'],
                  nativeFrameKind='explicit' if s['ship'] else 'face reference')
        for key,r in [('live',a),('trial',b)]:
            shader=r['shader'];values=fold.check(r,chunks,raw['base']);errors.append(values['maxAbsError'])
            taps={k:maps.footprint(t['file'],r['fileUV'][k],t['wrap']) for k,t in textures.items()}
            data[key]=dict(uniforms=shader['web'],mapInputs=shader['webInputs'],sourceTaps=taps,flightTBN=shader['webFrames'],fxc=values)
        result[label]=data
    return result,dict(pairs=len(result),maxAbsError=max(errors),tolerance=5e-6)


def run(work,live_only,stage=None):
    if not __debug__:raise RuntimeError('Do not run with -O; audit assertions must remain enabled.')
    snapshot=(stage or 'GalleryB') if live_only else 'M'
    start=evidence.inputs(snapshot)
    print('Asset binding:',snapshot,start['identicalFiles'],'matching source, manifest and served assets.',flush=True)
    policy=managed.probe(work);native=json.loads((work/'native.json').read_bytes())
    print(f'Player and Editor type checks passed; {len(policy)} managed policies.',flush=True)
    live=flight(work,NODE);maps=audit.Maps(work,policy,live['packing']);original=audit.run(maps,native,live)
    physical,chart=primitives.physical(maps,original)
    if live_only:
        audit.reject(original)
        weave.check(original,live['chunks'])
        witnesses(list(zip(original,original)),live['chunks'],maps)
        assert start==evidence.inputs(snapshot);print('PASS live surface gate');return
    try:audit.reject(original)
    except AssertionError as exc:
        reason=str(exc)
        if not reason:raise
        print('RED live: '+reason,flush=True)
    else:raise AssertionError('No live failure; do not apply the historical patch. Run --live.')
    proposed=candidate.apply(work)
    trial=flight(work,TRIAL);invariant(live,trial)
    corrected=audit.run(maps,native,trial);audit.reject(corrected)
    pairs=list(zip(original,corrected,strict=True));paired=compare(pairs)
    chosen,fxc=witnesses(pairs,live['chunks'],maps);print('FXC:',fxc,flush=True)
    regression=existing(work)
    assert start==evidence.inputs(),'Inputs changed while running.'
    totals=dict(samples=len(pairs),batches=sum(map(len,native.values())),
        lockedApproved=start['lockedApproved'],stageMIdenticalFiles=start['identicalFiles'],
        maskPixels=sum(v['pixels'] for v in live['packing'].values()),
        commonGLBAxes=sum(v['commonAxes'] for k,v in paired.items() if k!='fittings'),
        reversedGLBY=[sum(v['reversedY'][i] for k,v in paired.items() if k!='fittings') for i in range(2)],
        missedUV=[sum(v['misregistered'][i] for v in paired.values()) for i in range(2)])
    report=dict(totals=totals,liveFailure=reason,live=audit.summarize(original),trial=audit.summarize(corrected),
        paired=paired,fxc=fxc,primitiveControl=chart,policy=policy,defaults=maps.defaults,
        pose=live['pose'],heightCorrelation=maps.height,packing=live['packing'],inputs=start,
        fittings={ident:sum(a['count'] for a in native[ident]) for ident in audit.INTERIOR},
        candidateSHA256=evidence.digest(proposed),three=live['revision'],editor=DATA.parents[1].name,
        hdrp=json.loads((HDRP/'package.json').read_bytes())['version'],
        angles='Degrees: explicit fleet only. Fittings in live/trial share chart UVs; see primitiveControl for separate geometry.',
        comparisonOrder=['live','trial'])
    evidence.save(work,report,chosen,pairs,physical,regression)
    print('GREEN trial:',json.dumps(totals))


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--live',action='store_true',help='Current production only. Fail on a reversed axis or wrong row; write no report.')
    parser.add_argument('--stage',help='Live only: stage suffix under Evidence/Builds, default GalleryB.')
    args=parser.parse_args()
    if args.stage is not None and (not args.live or not args.stage.replace('-', '').isalnum()):
        parser.error('--stage requires --live and a stage suffix')
    with tempfile.TemporaryDirectory(prefix='probe-',dir=OUT) as d:run(Path(d),args.live,args.stage)
