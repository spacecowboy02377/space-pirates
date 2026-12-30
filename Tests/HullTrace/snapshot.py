"""One-off 04.5 A/B replay. Only private sources and build output are writable."""
import hashlib, json, os, shutil, subprocess, sys
from pathlib import Path

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
BASE=ROOT/'Evidence/Release045/Source/Build 04.5'
OUT=ROOT/'Evidence/HullTrace'
PATCH=OUT/'skin.patch'
WORK=HERE/'.work'
TARGETS=['Playtest/src/ships.js',*['Unity/Assets/Scripts/'+f for f in ('Client/OrbitalStage.cs','Client/CombatArt.cs','Session/Instruments.cs','Session/Triage.cs')]]

def run(*args,cwd=HERE):
    subprocess.run(args,check=True,cwd=cwd)

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def prepare():
    sources=[k.relative_to(BASE) for d,x in [('Playtest/src','*.js'),('Unity/Assets/Scripts','*.cs'),('Unity/Assets/Resources/HullPortraits','*.png')] for k in sorted((BASE/d).rglob(x))]
    sources.extend([Path('Art/Anchors/fleet.json'),Path('Tools/Heraldry/catalog.mjs')])
    assert not (WORK/'trial/Playtest').exists(), 'use a clean .work first'
    for path in sources:
        assert sha(ROOT/path)==sha(BASE/path),path
        for arm in ('stock','trial'):
            dest=WORK/arm/path;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(BASE/path,dest)
    print('Matched 04.5/live inputs:',len(sources),flush=True)
    (WORK/'inputs.json').write_text(json.dumps({k.as_posix():sha(BASE/k) for k in sources},indent=2))

def verify():
    for folder in [WORK/'stock',ROOT]:
        run('git','apply','--no-index','--check','--whitespace=error',PATCH,cwd=folder)
    run('git','apply','--no-index','--check','--reverse',PATCH,cwd=WORK/'trial')
    inputs=json.loads((WORK/'inputs.json').read_text());edits={}
    for file,digest in inputs.items():
        assert sha(BASE/file)==sha(WORK/'stock'/file)==sha(ROOT/file)==digest,file
        new=sha(WORK/'trial'/file)
        if new!=digest:edits[file]=new
    assert sorted(edits)==sorted(TARGETS),edits
    (OUT/'sources.json').write_text(json.dumps(dict(release=BASE.relative_to(ROOT).as_posix(),inputs=inputs,trial=edits,patch=sha(PATCH)),indent=2)+'\n')
    print('Patch checked forward on release/live and reverse on trial. Only changes:',list(edits),flush=True)

def build(arm):
    run('dotnet','build','Trace.csproj','--disable-build-servers','--artifacts-path',WORK/arm,'-c','Release','-o',WORK/arm/'app','-p:UseSharedCompilation=false','-p:Game=.work/'+arm+'/Unity/Assets/Scripts','--configfile',HERE/'NuGet.Config','-v:q')

def main():
    WORK.mkdir(exist_ok=True);OUT.mkdir(exist_ok=True)
    for key in ('DOTNET_CLI_HOME','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','NUGET_SCRATCH','TMPDIR','TMP','TEMP','XDG_CACHE_HOME'):os.environ[key]=str(WORK)
    os.environ.update(DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',MSBUILDDISABLENODEREUSE='1',DOTNET_EnableDiagnostics='0')
    for job in sys.argv[1:] or ('prepare','apply','stock','trial','replay-stock','replay-trial','verify'):
        if job=='prepare':prepare()
        elif job=='apply':run('git','apply','--no-index','--whitespace=error',PATCH,cwd=WORK/'trial');verify()
        elif job=='verify':verify()
        elif job in ('stock','trial'):build(job)
        elif job in ('replay-stock','replay-trial'):run('node','replay.mjs',job.split('-')[1])
        else:raise SystemExit(job)

if __name__=='__main__':main()
