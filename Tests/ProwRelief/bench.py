"""Apply the one-hook source patch in a NEW private 24 yard; never touch the game."""
import argparse, difflib, json, os, re, subprocess, sys
from pathlib import Path
from freeze import INPUT, YARD, NEAR, FAR, OUT, emit, sha

HERE=Path(__file__).resolve().parent
HOOK='                a=c+X*(i-2)*.207-.483*Y+Z*.604; rod(bronze,a,a-Y*.554,.1,6,.057)'
INSERT='            from prow_relief import chase\n            chase(y)'
NAME='Art/Shipyard/carving.py'
LODS=('build','fleet','raster','atlas','canvas','reduce')

def fresh(label):
    if not re.fullmatch('[A-Za-z][A-Za-z0-9_-]{0,38}',label): raise ValueError('use a short fresh run label')
    return OUT/label

def invoke(folder,*cmd):
    env=dict(os.environ,TEMP=str(folder),TMP=str(folder),TMPDIR=str(folder),PYTHONDONTWRITEBYTECODE='1',OPENBLAS_NUM_THREADS='1',OMP_NUM_THREADS='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    subprocess.run(cmd,cwd=folder,check=True,env=env)

def build(label,control=False,lod=False):
    target=fresh(label);target.mkdir(parents=True)
    source=(INPUT/NAME).read_bytes().decode();assert source.count(HOOK)==1
    if not control:
        after=source.replace(HOOK,HOOK+'\n'+INSERT)
        emit(target/'Art/Shipyard/prow_relief.py',(HERE/'prow_relief.py').read_bytes())
        diff=difflib.unified_diff(source.splitlines(True),after.splitlines(True),fromfile='a/'+NAME,tofile='b/'+NAME,n=1)
        emit(target/'carving.diff',''.join(diff).encode());source=after
    for stem in YARD:
        p=f'Art/Shipyard/{stem}.py';emit(target/p,source.encode() if p==NAME else (INPUT/p).read_bytes())
    invoke(target,sys.executable,'-B','Art/Shipyard/build.py','24')
    if lod:
        for stem in LODS:
            p=f'Tools/ShipLOD/{stem}.py';emit(target/p,(INPUT/p).read_bytes())
        invoke(target,sys.executable,'-B','Tools/ShipLOD/build.py','24')
    outputs=[*NEAR]+(['Art/ShipLOD/Web/24.glb','Art/ShipLOD/Fleet/24.bytes'] if lod else [])
    record={}
    for path,ref in zip(outputs,[*NEAR,*FAR]):
        old=(INPUT/ref).read_bytes(); new=(target/path).read_bytes()
        record[path]={'bytes':len(new),'delta':len(new)-len(old),'sha256':sha(new),'identical':new==old}
        if control: assert new==old, 'Stock rebuild did not match archive: '+path
    print(record);emit(target/'build.json',json.dumps(record,indent=2).encode())
    return target
if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('label');ap.add_argument('--stock',action='store_true');ap.add_argument('--lod',action='store_true')
    a=ap.parse_args();build(a.label,a.stock,a.lod)
