"""LeadLights: paired Flight captures of the real Raid watch and remote gunner; never start a listener."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import tempfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
GLOW=ROOT/'Tests/BallisticGlow'
OLD=ROOT/'Evidence/Release041/Source/Build 04.1/Playtest/src/berth.js'
KEYS=('raid-02','raid-05','raid-10','raid-24')

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def compare(a,b):
    results=[]
    for key in KEYS:
        def active(data):
            return [s for s in data if s['key']==key and s['flight']]
        stock,trial=active(a),active(b)
        assert len(stock)==len(trial)==15
        for x,y in zip(stock,trial,strict=True):
            for field in ('tick','frame','range','eye','visible','covered','err','projected','vertices','hud','sight','first','hit'):
                assert x[field]==y[field], (key,x['tick'],field)
            assert y['gateMetres'] is None and y['draws']<=x['draws'] and y['triangles']<=x['triangles']
        visible=lambda s:s['visible'] and not s['covered']
        blocked=lambda rows:sum(bool(s['gateMetres']) for s in rows)
        values=lambda rows:[s['view']['pixels60'] for s in rows if visible(s)]
        assert blocked(stock)>0 and len(values(trial))==13 and min(values(trial))>=4
        results.append(dict(hull=key[-2:],before=blocked(stock),after=blocked(trial),
            visible=len(values(trial)),strongBefore=sum(v>=4 for v in values(stock)),
            strongAfter=sum(v>=4 for v in values(trial)),weakest=min(values(trial))))
    return results

def run(temp,out,software):
    env=dict(os.environ,TMPDIR=str(temp),TMP=str(temp),TEMP=str(temp),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1')
    def call(*args):
        subprocess.run(args,cwd=ROOT,env=env,check=True,timeout=180)
    # Isolated builds and output paths. Only the renderer routine switches, not the C# packets.
    for project,name in ((HERE,'outgoing'),(GLOW,'incoming')):
        call('dotnet','build',project,'-c','Release','--disable-build-servers','--artifacts-path',temp/'art','-v:q')
        call('dotnet',temp/'art/bin'/project.name/'release'/(project.name+'.dll'),temp/(name+'.jsonl'))
    call('node',HERE/'gunner.mjs',out/'Sight',temp/'outgoing.jsonl')
    # Reuse the incoming exposure study unchanged. Supply current art to its expected private layout.
    play=temp/'Playtest'
    play.mkdir()
    for f in ('package-lock.json','package.json'):
        shutil.copyfile(ROOT/'Playtest'/f,play/f)
    runpy.run_path(str(ROOT/'Tests/FittedFleet/clean.py'))['dependencies'](temp)
    driver=temp/'Tests/BallisticGlow';driver.mkdir(parents=True)
    for n in ('view.js','run.mjs'):
        shutil.copyfile(GLOW/n,driver/n)
    site=ROOT/'Evidence/Release041/Staging/Flight/Builds/Playtest/Flight'
    for part in ('hull','surface','fonts','cards'):
        shutil.copytree(site/part,temp/'Evidence/Builds/Stage-P/Flight'/part)
    assert sha(OLD)=='986b0c3a3399d045203793b9e9363da93ea0b14be02edfd017a1944887cbfa48'
    shutil.copytree(ROOT/'Playtest/src',play/'src')
    for leaf in ('Tools/Heraldry/catalog.mjs','Art/Anchors/fleet.json'):
        (temp/leaf).parent.mkdir(parents=True)
        shutil.copyfile(ROOT/leaf,temp/leaf)
    records=[];data=[]
    for label,source in (('before',OLD),('after',ROOT/'Playtest/src/berth.js')):
        shutil.copyfile(source,play/'src/berth.js')
        call('node',driver/'run.mjs',label,*(() if software else ('--native',)),*KEYS)
        call('python','-B',GLOW/'measure.py',label)
        d=temp/label
        records.append(json.loads((d/'records.json').read_bytes()))
        data.append(json.loads((d/'measurements.json').read_bytes()))
        for f in ('records.json','measurements.json','raid-02-672-on.png','raid-02-660-on.png'):
            shutil.copyfile(d/f,out/(label+'-'+f))
    a,b=records
    for field in ('driver','files','tape','meta'):
        assert a[field]==b[field],field
    assert a['inputs'].keys()==b['inputs'].keys()
    assert [k for k in a['inputs'] if a['inputs'][k]!=b['inputs'][k]]==['src/berth.js']
    summary=compare(*data)
    print(summary)
    (out/'result.json').write_text(json.dumps(summary,indent=2)+'\n')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--software',action='store_true',help='SwiftShader on watch captures instead of Direct3D')
    p.add_argument('--scratch',type=Path,default=HERE)
    args=p.parse_args()
    dst=ROOT/'Evidence/LeadLights';dst.mkdir(exist_ok=True,parents=True)
    out=Path(tempfile.mkdtemp(prefix='sight-',dir=dst));print(out,flush=True)
    with tempfile.TemporaryDirectory(dir=args.scratch.resolve(),prefix='BallisticGlow-') as d:
        run(Path(d),out,args.software)
