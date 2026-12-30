"""Read 04.4; extract only named scripts and artwork to disposable, private scratch."""
import hashlib, json, os, shutil, subprocess, sys
from pathlib import Path
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
WORK = HERE/'.work'
EV = ROOT/'Evidence/VentPlume'
PAIR = ['Playtest/src/breach-fx.js', 'Unity/Assets/Scripts/Client/BreachFX.cs']
SOURCE = ROOT/'Evidence/Release044/Source/Solar-Cutthroats-developer.zip'
PKG = ROOT/'Evidence/Packages/Release044'
FLIGHT = PKG/'SolarCutthroats-Flight.zip'
UNITY = PKG/'SolarCutthroats-Unity.zip'
PATCH = EV/'VentPlume.patch'

def digest(data): return hashlib.sha256(data).hexdigest()
def sha(path):
    with path.open('rb') as stream: return hashlib.file_digest(stream,'sha256').hexdigest()
def write(path, data):
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(data)
def run(*args, cwd=HERE, expect=0, log=None):
    p=subprocess.run([str(a) for a in args],cwd=cwd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    text=p.stdout.decode('utf8','replace')
    print(text,end='')
    if log: write(log,p.stdout)
    if p.returncode!=expect: raise RuntimeError(f'{args} exit {p.returncode} (expected {expect})')
    return text

def prepare():
    manifest={'archives':{str(p.relative_to(ROOT).as_posix()):sha(p) for p in (SOURCE,FLIGHT,UNITY)},'sources':{},'art':{}}
    with ZipFile(SOURCE) as src, ZipFile(UNITY) as native:
        for n in src.namelist():
            if not ((n.startswith('Playtest/src/') and n.endswith('.js')) or (n.startswith('Unity/Assets/Scripts/') and n.endswith('.cs')) or n in ('Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs')): continue
            assert '..' not in Path(n).parts and '\\' not in n
            data=src.read(n)
            if n.startswith('Unity/'): assert data==native.read(n), n
            manifest['sources'][n]=digest(data)
            for arm in ('stock','trial'): write(WORK/arm/n,data)
    with ZipFile(FLIGHT) as archive:
        for n in archive.namelist():
            name=n.removeprefix('Builds/Playtest/Flight/')
            if not name.startswith(('hull/','surface/')) or name.endswith('/'):continue
            assert '..' not in Path(name).parts and '\\' not in name
            data=archive.read(n); manifest['art'][name]=digest(data);write(WORK/'art'/name,data)
    manifest['matches_worktree']={n:sha(ROOT/n)==h for n,h in manifest['sources'].items() if (ROOT/n).is_file()}
    assert all(manifest['matches_worktree'][n] for n in PAIR)
    print('04.4',len(manifest['sources']),'modules;',len(manifest['art']),'art files; both patch targets match live')
    write(WORK/'sources.json',json.dumps(manifest,indent=2).encode())
    for arm in ('stock','trial'):
        code=(ROOT/'Tests/BreachFX/flight.mjs').read_text().replace('../../Playtest/node_modules','../../../../Playtest/node_modules').replace('../../Playtest/src','./Playtest/src')
        write(WORK/arm/'legacy.mjs',code.encode())

def dotnet(arm,full=False):
    base=WORK/('full' if full else 'bin')/arm
    log=WORK/(arm+('-native.log' if full else '-managed.log'))
    run('dotnet','build','Probe.csproj','-c','Release','--disable-build-servers','-p:UseSharedCompilation=false','-p:Arm='+arm,'-p:Full='+str(full).lower(),'--artifacts-path',base,'--configfile',HERE/'NuGet.Config','-v:q',log=log)
    if not full:
        dll=next((base/'bin').rglob('Probe.dll'))
        # Use one JIT tier for both standalone managed-geometry probes; no Editor runtime is present.
        os.environ['DOTNET_TieredCompilation']='0'
        return run('dotnet',dll,WORK/arm,arm,log=WORK/(arm+'-test.log'))

def apply():
    run('git','apply','--no-index','--check',PATCH,cwd=WORK/'stock')
    run('git','apply','--no-index','--check',PATCH,cwd=ROOT)
    run('git','apply','--no-index',PATCH,cwd=WORK/'trial')
    run('git','apply','--no-index','--reverse','--check',PATCH,cwd=WORK/'trial')
    manifest=json.loads((WORK/'sources.json').read_text())
    diff=[n for n,h in manifest['sources'].items() if sha(WORK/'trial'/n)!=h]
    assert set(diff)==set(PAIR),diff
    print('Verified private application, reverse and live --check:',diff)

def compatibility():
    # A separate, read-only integration snapshot. Never replace the release controls.
    manifest=json.loads((WORK/'sources.json').read_text())
    files=[p for folder,suffix in [('Playtest/src','*.js'),('Unity/Assets/Scripts','*.cs')] for p in sorted((ROOT/folder).rglob(suffix))]
    files += [ROOT/n for n in ('Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs')]
    hashes={}
    for arm in ('currentBefore','currentAfter'):
        if (WORK/arm).exists():shutil.rmtree(WORK/arm)
    for p in files:
        n=p.relative_to(ROOT).as_posix();data=p.read_bytes();hashes[n]=digest(data)
        for arm in ('currentBefore','currentAfter'):write(WORK/arm/n,data)
    assert all(hashes[n]==manifest['sources'][n] for n in PAIR)
    assert all(hashes[n]==h for n,h in manifest['sources'].items() if n.startswith(('Unity/Assets/Scripts/Simulation/','Unity/Assets/Scripts/Session/')))
    run('git','apply','--no-index','--check',PATCH,cwd=WORK/'currentBefore')
    run('git','apply','--no-index',PATCH,cwd=WORK/'currentAfter')
    run('git','apply','--no-index','--reverse','--check',PATCH,cwd=WORK/'currentAfter')
    assert {n for n,h in hashes.items() if sha(WORK/'currentAfter'/n)!=h}==set(PAIR)
    assert all(sha(WORK/'currentAfter'/n)==sha(WORK/'trial'/n) for n in PAIR)
    for arm in ('currentBefore','currentAfter'):dotnet(arm,True)
    run('node','chrome.mjs','--full','--current',log=WORK/'current.log')
    d=json.loads((WORK/'current-web/webgl.json').read_text());d['snapshot']=hashes
    assert not d['errors'] and len(d['samples'])==26 and d['lifecycle']['swaps']>=16
    names=('quarter02','bow05','keel10','stern24','face24','earth02','steep10')
    shots=[v for v in d['samples'] if v['name'] in names]
    assert len(shots)==14 and all(v['changed'][2]['clear']>v['changed'][1]['clear']>0 for v in shots)
    d['different']=[n for n,h in hashes.items() if manifest['sources'].get(n)!=h]
    d['verification']={'patch':sha(PATCH),'shotWins':len(shots),'artMatchesRelease':d['inputs']['art']==manifest['art']}
    write(WORK/'compat.json',json.dumps(d,indent=2).encode('utf8'))
    print('Current copy passed;',len(d['different']),'additional or changed inputs versus 04.4')

def record():
    import difflib
    chunks=[]
    for n in PAIR:
        a,b=[(WORK/arm/n).read_text(encoding='utf8').splitlines(True) for arm in ('stock','trial')]
        chunks.extend(difflib.unified_diff(a,b,fromfile='a/'+n,tofile='b/'+n,n=3))
    write(PATCH,''.join(chunks).encode('utf8'))
    run('git','apply','--no-index','--check',PATCH,cwd=ROOT)
    run('git','apply','--no-index','--reverse','--check',PATCH,cwd=WORK/'trial')
    print('Patch',sha(PATCH))

if __name__=='__main__':
    EV.mkdir(exist_ok=True)
    scratch=WORK/'tmp';scratch.mkdir(exist_ok=True,parents=True)
    for k in ('TMPDIR','TMP','TEMP','DOTNET_CLI_HOME','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH'):os.environ[k]=str(scratch)
    os.environ.update(DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',DOTNET_CLI_UI_LANGUAGE='en-US',MSBUILDDISABLENODEREUSE='1')
    for job in sys.argv[1:]:
        if job=='clean':shutil.rmtree(WORK)
        elif job=='prepare':prepare()
        elif job=='record':record()
        elif job=='apply':apply()
        elif job in ('stock','trial'): dotnet(job)
        elif job=='full':
            for arm in ('stock','trial'):dotnet(arm,True)
        elif job=='checks':run('node','checks.mjs',log=WORK/'node.log')
        elif job=='lab':run('node','chrome.mjs','--full','--lab')
        elif job=='chrome':run('node','chrome.mjs')
        elif job=='render':run('node','chrome.mjs','--full',log=WORK/'browser.log')
        elif job=='ranges':run('node','chrome.mjs','--ranges',log=WORK/'ranges.log')
        elif job=='compat':compatibility()
        elif job=='plates':run(sys.executable,'-B','plates.py')
        else: raise ValueError(job)
