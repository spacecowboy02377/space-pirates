"""Windows, private 04.5 copies. No game launch, socket, package source or player state."""
import difflib, gzip, hashlib, json, os, shutil, subprocess, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BASE = ROOT / 'Evidence/Release045/Source/Build 04.5'
EV = ROOT / 'Evidence/Bulkhead'
WORK = HERE / '.work'
TARGETS = ['Playtest/src/breach-fx.js', 'Playtest/src/ships.js', 'Unity/Assets/Scripts/Client/BreachFX.cs', 'Unity/Assets/Scripts/Client/CombatArt.cs']
PATCH = HERE / 'bulkhead.patch'

def sha(path):
    with path.open('rb') as fp: return hashlib.file_digest(fp, 'sha256').hexdigest()

def write(path,data):
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(data)

def run(*args,cwd=HERE,log=None):
    p=subprocess.run([str(a) for a in args],cwd=cwd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    print(p.stdout.decode('utf8','replace'),end='')
    if log: write(EV/'data'/log,p.stdout)
    p.check_returncode()

def prepare():
    if (WORK/'trial').exists(): raise SystemExit('Existing private copy: clean before extracting again')
    sources={}
    files=[p for folder,ext in [('Playtest/src','*.js'),('Unity/Assets/Scripts','*.cs')] for p in sorted((BASE/folder).rglob(ext))]
    files+=[BASE/p for p in ('Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs')]
    for p in files:
        n=p.relative_to(BASE).as_posix();sources[n]=sha(p)
        for arm in ['stock','trial']: write(WORK/arm/n,p.read_bytes())
    for arm in ['stock','trial']:
        code=(ROOT/'Tests/BreachFX/flight.mjs').read_text('utf8').replace('../../Playtest/node_modules','../../../../Playtest/node_modules').replace('../../Playtest/src','./Playtest/src')
        write(WORK/arm/'legacy.mjs',code.encode())
    write(WORK/'sources.json',json.dumps(sources,indent=2).encode())
    print(f'Private source snapshot: {len(sources)} files')

def build(arm,full=False):
    output=WORK/('api' if full else 'bin')/arm
    run('dotnet','build','Probe.csproj','-c','Release','--disable-build-servers','-p:UseSharedCompilation=false',f'-p:Arm={arm}',f'-p:Full={str(full).lower()}','--artifacts-path',output,'--configfile',HERE/'NuGet.Config','-v:q',log=f'{arm}-{"api" if full else "build"}.log')
    if not full:
        run('dotnet',next((output/'bin').rglob('Probe.dll')),WORK/arm,arm,log=f'{arm}-managed.log')
        run('node','checks.mjs',arm,log=f'{arm}-legacy.log')

def record():
    out=[]
    for n in TARGETS:
        a,b=[(WORK/arm/n).read_text('utf8').splitlines(True) for arm in ('stock','trial')]
        out.extend(difflib.unified_diff(a,b,fromfile='a/'+n,tofile='b/'+n,n=3))
    write(PATCH,''.join(out).encode('utf8'))

def verify():
    run('git','apply','--no-index','--check','--whitespace=error',PATCH,cwd=WORK/'stock')
    run('git','apply','--no-index','--check','--reverse',PATCH,cwd=WORK/'trial')
    sources=json.loads((WORK/'sources.json').read_text())
    assert all(sha(BASE/n)==sha(WORK/'stock'/n)==h for n,h in sources.items())
    changes={n:sha(WORK/'trial'/n) for n,h in sources.items() if sha(WORK/'trial'/n)!=h}
    assert set(changes)==set(TARGETS),changes
    live={n:sha(ROOT/n)==sources[n] for n in TARGETS}
    write(EV/'data/sources.json',json.dumps(dict(base=str(BASE.relative_to(ROOT)),stock=sources,changes=changes,sourceSameAsLive=live,patch=sha(PATCH)),indent=2).encode())
    print('Verified source, patch, reverse and private scope:',live)

def main():
    jobs=sys.argv[1:] or ['prepare','apply','stock','trial','full','checks','render','plates','verify']
    tmp=WORK/'tmp';tmp.mkdir(exist_ok=True,parents=True)
    for key in ('TMPDIR','TMP','TEMP','DOTNET_CLI_HOME','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','NUGET_SCRATCH','XDG_CACHE_HOME'):os.environ[key]=str(tmp)
    os.environ.update(DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',DOTNET_CLI_UI_LANGUAGE='en-US',MSBUILDDISABLENODEREUSE='1',DOTNET_TieredCompilation='0',DOTNET_EnableDiagnostics='0')
    for job in jobs:
        if job=='clean':shutil.rmtree(WORK)
        elif job=='prepare':prepare()
        elif job=='record':record()
        elif job=='apply':
            run('git','apply','--no-index','--whitespace=error',PATCH,cwd=WORK/'trial');verify()
        elif job in ('stock','trial'):build(job)
        elif job=='full':
            for arm in ['stock','trial']:build(arm,True)
        elif job=='checks':
            run('node','checks.mjs',log='checks.log')
            for arm in ['stock','trial']:write(EV/f'data/{arm}.jsonl.gz',gzip.compress((WORK/arm/'tape.jsonl').read_bytes(),mtime=0))
        elif job in ('render','quick'):run('node','chrome.mjs',job,log=job+'.log')
        elif job=='plates':run(sys.executable,'-B','plates.py',log='plates.log')
        elif job=='verify':verify()
        else:raise SystemExit('Unknown job: '+job)

if __name__=='__main__': main()
