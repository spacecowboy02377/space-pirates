"""Offline current-source red/green replay. All tools run on independent file copies only."""
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/SurfaceProof'
PY = [sys.executable, '-B']
DIRS = '''Tests/SurfaceMatch Tests/Rendering Tests/UnityCompile/bin/Release/netstandard2.1
Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1 Tests/Livery Tests/StationRace
Tools/Rendering Playtest/src Playtest/node_modules/three Playtest/node_modules/playwright-core
Art/Locked Art/Shipyard/Web Art/ShipLOD/Web Art/Harbor/Web Art/Fitout Art/FittedFleet/Near
Art/FittedFleet/Far Tests/FittedFleet Unity/Assets/Scripts Unity/Assets/Editor
Unity/Assets/Resources/Fleet Unity/Assets/Resources/FleetLOD Unity/Assets/Resources/Harbor
Unity/Assets/Resources/Heraldry Unity/Assets/Resources/Surface Evidence/Builds/Stage-M/Flight/hull
Evidence/Builds/Stage-M/Flight/surface Tests/StationArt Tests/LodLoad Tests/ShipLOD Art/ShipLOD/Fleet
Tests/NativeLifetime Tests/Wreckage/bin/Release/net8.0 Tools/ShipLOD Tools/FittedFleet'''.split()
FILES = '''Art/ShipLOD/metrics.json Playtest/package.json Unity/Assets/Resources/OrbitalHaze.shader
Unity/Packages/manifest.json Art/Harbor/forge.py Art/Shipyard/exchange.py Art/Shipyard/forge.py
Art/Observatory/common.py Art/Observatory/materials.py Evidence/Builds/Stage-M/flight-build.json
Art/Anchors/fleet.json Tools/Heraldry/catalog.mjs Art/Shipyard/catalog.json
Art/Shipyard/Tests/LoaderContract.cs Tests/LifeFix/Owners.cs Tools/Heraldry/compile.py
Tests/SurfaceProof/observe.mjs'''.split() + [f'Art/Heraldry/{key}/{key}.glb' for key in ('02','05','10','24')]


def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def read(path): return json.loads(path.read_bytes())
def encode(x): return json.dumps(x, indent=2, sort_keys=True, allow_nan=False)+'\n'


def copy_inputs(work):
    for k in DIRS:
        shutil.copytree(ROOT/k,work/k,ignore=shutil.ignore_patterns('__pycache__','obj','bin') if k.startswith('Tests/') else None)
    for name in FILES:
        target = work/name
        target.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(ROOT/name,target)
    (work/'Evidence/SurfaceMatch').mkdir(parents=True)
    (work/'temp').mkdir()


def provenance(work):
    manifest = read(ROOT/'Evidence/Builds/Stage-Release043/flight-build.json')
    kit = ROOT/'Builds/Milestones/Flight-04-3/Builds/Playtest/Flight'
    stage = ROOT/'Evidence/Builds/Stage-Release043/Flight'
    assert all(sha(kit/k)==value==sha(stage/k) for k,value in manifest.items())
    paired = {}
    for key in manifest:
        if not key.startswith(('surface/','hull/')): continue
        name = Path(key).name
        if key.startswith('surface/'): base='Unity/Assets/Resources/Surface'
        elif key.startswith('hull/lod/'): base='Art/ShipLOD/Web'
        elif key.endswith('.json'): base='Art/Fitout'
        elif name[:2].isdigit(): base='Art/Shipyard/Web'
        else: base='Art/Harbor/Web'
        src = base+'/'+name
        assert sha(work/src)==manifest[key], src
        paired[src]=manifest[key]
    assert len(paired)==39
    current={}
    for pattern in ('Playtest/src/*.js','Unity/Assets/Scripts/*/*.cs','Unity/Assets/Editor/*.cs',
                    'Unity/Assets/Resources/*/*.bytes','Art/FittedFleet/*/*.glb','Tools/ShipLOD/*.py',
                    'Tools/FittedFleet/*.py','Art/Shipyard/*.py','Art/Observatory/*.py','Tests/SurfaceMatch/*.*'):
        for p in work.glob(pattern):
            if p.is_file(): current[p.relative_to(work).as_posix()] = sha(p)
    same,other,new=[],[],[]
    with zipfile.ZipFile(ROOT/'Builds/Milestones/Solar-Cutthroats-04-3-developer.zip') as z:
        for k,v in current.items():
            if k not in z.namelist(): new.append(k)
            elif hashlib.sha256(z.read(k)).hexdigest()==v: same.append(k)
            else: other.append(k)
    core=['Playtest/src/assets.js','Playtest/src/PoseRig.js','Unity/Assets/Scripts/Art/FleetMesh.cs',
          'Unity/Assets/Scripts/Art/Harbor.cs','Unity/Assets/Scripts/Client/StageKit.cs',
          'Unity/Assets/Scripts/Rendering/Finish.cs','Unity/Assets/Editor/SurfaceImporter.cs','Tools/ShipLOD/build.py']
    assert set(core)<=set(same),set(core)-set(same)
    return dict(shippedFilesMatched=len(manifest),shippedSurfaceAndHull=paired,currentSource=current,
                requiredMatches=core,developerArchiveDifferences=sorted(other),workingTreeOnly=sorted(new),
                matchCount=len(same),patchSHA256={f.name:sha(f) for f in HERE.glob('*.diff')})


def compare(work,live,trial,axes,after,bindings):
    assert axes.keys()==after.keys()
    for key,old in axes.items():
        new=after[key]
        for field in ('id','mesh','slot','triangle','sourceGreen','uvErrorPx'): assert old[field]==new[field]
    fixed=[]
    for d in live['dense']['failures']:
        new=after[f"{d['id']}/{d['slot']}/{d['triangle']}"]
        assert new['valid'] and min(*new['flightAxisCos'],*new['unityAxisCos'])>0
        fixed.append(new)
    assert len(fixed)==5 and live['totals']['wrongFaces']==717 and not trial['totals']['wrongFaces']
    for key,m in live['fleet'].items():
        assert m['geometryPaint']==trial['fleet'][key]['geometryPaint'], key
        if key not in ('lod/05','lod/24'): assert m==trial['fleet'][key]
    old24,new24=[r['dense']['offcentreBow24'] for r in (live,trial)]
    assert old24['normalSignal']==new24['normalSignal'] and old24['fileUV']==new24['fileUV']
    assert old24['dots'][0]<-.5 and old24['dots'][2]<-.5 and min(new24['dots'])>.5
    assert live['otherFaces']['totals']['strongInverted']==1 and not trial['otherFaces']['totals']['strongInverted']
    assert live['otherFaces']['fittedNormalGains']==trial['otherFaces']['fittedNormalGains']
    assert len(live['effectControls'])==8
    for key in ('mappedSlots','policy','heightCorrelation','packing','pose','primitiveControl','harbor','effectControls'):
        assert live[key]==trial[key]
    assert not trial['materials']['modeFailures'] and live['materials']['paintedFailures']>0
    assert all(n==live['standard']['batches'] for n in live['mappedSlots'].values())
    def identity(items): return sorted(encode({k:v for k,v in it.items() if k!='origin'}) for it in items)
    assert identity(bindings)==identity(read(work/'bindings.json'))
    def change(k): return [live['totals'][k],trial['totals'][k]]
    def total(r,field):return sum(x[field] for x in r['harbor'].values())
    def glow(r): return sum(r['materials']['modeFailures'].values())
    assert not trial['dense']['failures'] and not trial['fleet']['lod/05']['totals']['negativeDot']
    return dict(order=['current','private'],geometryPaintMatched=len(live['fleet']),
                currentSlots=live['mappedSlots'],harborTriangles=total(live,'triangles'),
                harborVertices=total(live,'vertices'),harborPrimitives=total(live,'primitives'),
                maskPixels=sum(m['pixels'] for m in live['packing'].values()),
                grid=[arm['fleet']['lod/05']['grid']['counts'] for arm in (live,trial)],
                mixedW=change('mixed'),wrongFaces=change('wrongFaces'),wrongCorners=change('wrongCorners'),
                vertexCount=change('vertices'),negativeDotAtProbe=change('negativeDot'),
                sameFaceRetest=fixed,offcentreBow24=[old24,new24],
                otherFaces=[r['otherFaces']['totals'] for r in (live,trial)],
                lostValidityCases=[[axes[k],after[k]] for k in axes if axes[k]['valid'] and not after[k]['valid']],
                untestedOrWeak=[v for v in after.values() if min(*v['flightAxisCos'],*v['unityAxisCos'])<0],
                validBoth=sum(axes[k]['valid'] and after[k]['valid'] for k in axes),
                lostValidity=sum(axes[k]['valid'] and not after[k]['valid'] for k in axes),
                gainedValidity=sum(not axes[k]['valid'] and after[k]['valid'] for k in axes),
                modeledEmissiveFailures=[glow(live),glow(trial)],
                measuredAssignmentSignatures=Counter(x['state'] for x in bindings),
                peakTrialEmissionError=max(v[1] for v in trial['materials']['peakModeledDelta'].values()))


def run(work):
    copy_inputs(work)
    initial=provenance(work)
    scratch=work/'temp'
    env=dict(os.environ,TEMP=str(scratch),TMP=str(scratch),TMPDIR=str(scratch),DOTNET_CLI_HOME=str(scratch),
             DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
             DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
             NUGET_PACKAGES=str(Path.home()/'.nuget/packages'),PYTHONDONTWRITEBYTECODE='1')
    log=[]
    def call(cmd,expected=0,contains=()):
        pretty=' '.join(map(str,cmd)).replace(sys.executable,'python').replace(str(HERE),'Tests/SurfaceProof')
        print(pretty,flush=True)
        p=subprocess.run(cmd,cwd=work,capture_output=True,text=True,env=env,timeout=240)
        output=(p.stdout+'\n'+p.stderr).strip().replace(str(work),'<private>')
        ok=p.returncode==expected and all(x in output for x in contains)
        log.append('$ '+pretty+'\n'+output+'\nexit '+str(p.returncode)+'\n')
        if not ok: raise RuntimeError(pretty+'\n'+output[-3600:])
        print(output[-200:],flush=True)
        return output
    def apply(name):
        path=HERE/(name+'.diff')
        call(['git','apply','--no-index','--check',path]); call(['git','apply','--no-index',path])
    def standard():
        for group in ('ShipLOD','LodLoad'):
            call([*PY,'-m','unittest','discover','-s','Tests/'+group,'-v'])
        call([*PY,'Tests/FittedFleet/check.py'])
        call(['node','--no-warnings','Tests/FittedFleet/replay.mjs'])
    def managed():
        call([*PY,'Tests/NativeLifetime/production.py','yard','livery','lode','stations','berth','manometer','finish','stale','uploads'])
        call([*PY,HERE/'assignments.py'])
    def measurement(label,expected):
        call([*PY,HERE/'measure.py',label],expected)
        return read(work/'measured.json'),read(work/'axes.json')
    def assets():
        return {str(p.relative_to(work).as_posix()):sha(p) for pattern in ('Art/ShipLOD/Web/*.glb',
                'Art/ShipLOD/Fleet/*.bytes','Unity/Assets/Resources/FleetLOD/*.bytes','Art/FittedFleet/*/*.glb') for p in work.glob(pattern)}
    call([*PY,'Tests/SurfaceMatch/check.py','--live'])
    call([*PY,'-m','unittest','discover','-s','Tests/Rendering','-v'])
    call([*PY,'Tests/Livery/check.py'])
    standard();managed()
    bindings=read(work/'bindings.json');before=assets()
    live,axes=measurement('current',3)
    assert live['dense']['failures'] and live['materials']['modeFailures']
    call(['node','Tests/StationArt/check.mjs'],1,('managed churn: 96000',))
    apply('station-allocation')
    call(['node','Tests/StationArt/check.mjs'])
    call([*PY,'Tests/StationRace/run.py'])
    call([*PY,'Tools/ShipLOD/build.py','5','24'])
    assert before==assets(), 'Current offline 05,24 rebuild not byte-identical'
    apply('seam')
    call([*PY,'Tools/ShipLOD/build.py','2','5','10','24'])
    for key in ['05','24']:
        shutil.copyfile(work/f'Art/ShipLOD/Fleet/{key}.bytes',work/f'Unity/Assets/Resources/FleetLOD/{key}.bytes')
    call([*PY,'Tests/ShipLOD/proof.py'])
    call([*PY,'Tools/FittedFleet/build.py'])
    after=assets(); changed={k:[before[k],v] for k,v in after.items() if before[k]!=v}
    assert set(changed)=={f'{folder}/{key}.{ext}' for key in ('05','24') for folder,ext in (
        ('Art/ShipLOD/Web','glb'),('Art/ShipLOD/Fleet','bytes'),('Unity/Assets/Resources/FleetLOD','bytes'),('Art/FittedFleet/Far','glb'))}, changed
    standard()
    apply('emission')
    managed()
    trial,green=measurement('private',0)
    summary=compare(work,live,trial,axes,green,bindings)
    summary['changedPrivateArtifacts']=changed
    summary['releaseMaterialScriptDrift']=[k for k in initial['requiredMatches'] if sha(ROOT/k)!=initial['currentSource'][k]]
    assert not summary['releaseMaterialScriptDrift']
    # Keep the real legacy failure visible: this stand-in has no HDRP API. Never touch the old test.
    call([*PY,'-m','unittest','discover','-s','Tests/LodLoad','-v'],1,('CS0117','GetLinear','CS1061','SetFloat'))
    summary['legacyDouble']='Optional emission patch requires GetLinear and SetFloat in geometry-only doubles; unmodified gate passes for current + seam-only.'
    for k,data in [('current',live),('trial',trial),('summary',summary),('provenance',initial),('assignments',bindings)]:
        (OUT/(k+'.json')).write_text(encode(data),encoding='utf8')
    (OUT/'bounds.json').write_text(encode({'current':live['otherFaces'],'private':trial['otherFaces']}),encoding='utf8')
    (OUT/'commands.log').write_text('\n'.join(log),encoding='utf8')
    print('PASS paired surface proof. See summary.json for the separate legacy-double incompatibility.')


if __name__=='__main__':
    if not __debug__:raise SystemExit('Assertions required')
    OUT.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='private-',dir=OUT) as temp: run(Path(temp))
