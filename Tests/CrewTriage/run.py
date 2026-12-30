"""Direct SDK compiler like RepairRoute. Copy inputs, including shared QA; never run in their trees."""
import hashlib, json, os, re, runpy, subprocess, sys, tempfile, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'Evidence/CrewTriage'
OUT.mkdir(exist_ok=True)
HERE = Path('Tests/CrewTriage')
SRC = Path('Unity/Assets/Scripts')
PATCH = ROOT/HERE/'crew.patch'
GAME = sorted(f.relative_to(ROOT) for folder in ('Simulation', 'Session') for f in (ROOT/SRC/folder).glob('*.cs'))
RULES = [f for f in GAME if f.name not in ('Direct.cs','SoloSlot.cs','VoyageFile.cs')]

def digest(paths, base):
    return hashlib.sha256(b''.join((base/p).read_bytes() for p in paths)).hexdigest()

def run(work, mode, flags):
    os.environ.update({k: str(work) for k in ('TEMP','TMP','TMPDIR','DOTNET_CLI_HOME','NUGET_PACKAGES')})
    os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_EnableDiagnostics='0',
                      DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    sdk, path = re.findall(r'^(8\.\d+\.\d+) \[([^\]]+)\]',subprocess.check_output(['dotnet','--list-sdks'],text=True,cwd=work),re.M)[-1]
    compiler=Path(path)/sdk/'Roslyn/bincore/csc.dll'
    refs=max((Path(path).parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.'))))/'ref/net8.0'
    suites={'Crew': [HERE/'Probe.cs',HERE/'Voyage.cs',HERE/'Boundary.cs',Path('Tests/BroadsideCrew/Battle.cs')]}
    extra=[]
    if '--shared' in flags:
        suites['RepairRoute']=list(map(Path,('Tests/RepairRoute/Checks.cs','Tests/Triage/Checks.cs','Tests/Session/DeckChecks.cs')))
        suites['Reach']=sorted(p.relative_to(ROOT) for p in (ROOT/'Tests/Reach').glob('*.cs'))
        suites['Checks']=sorted(p.relative_to(ROOT) for p in (ROOT/'Tests/Simulation').glob('*.cs'))
        suites['Race']=sorted(p.relative_to(ROOT) for p in (ROOT/'Tests/StationRace').glob('*.cs'))
        extra=[Path('Art/Anchors/fleet.json')]+[Path(f'Unity/Assets/Resources/Fleet/{d:02}.bytes') for d in (2,5,10,24)]
        extra.append(Path('Tests/StationRace/run.py'))
    live='--live' in flags
    local=[]
    with zipfile.ZipFile(ROOT/'Builds/Milestones/Solar-Cutthroats-04-3-developer.zip') as archive:
        game=GAME if live else sorted(Path(n) for n in archive.namelist() if n.startswith(('Unity/Assets/Scripts/Simulation/','Unity/Assets/Scripts/Session/')) and n.endswith('.cs'))
        if game!=GAME: raise RuntimeError('Review changed source inventory')
        files=game+sum(suites.values(),[])+extra
        for p in files:
            if not live and p.as_posix() in archive.namelist(): data=archive.read(p.as_posix())
            else:
                local.append(p)
                data=(ROOT/p).read_bytes()
            (work/p).parent.mkdir(parents=True, exist_ok=True)
            (work/p).write_bytes(data)
    inputs=digest(local,work)
    print('SDK',sdk,'live workspace' if live else '04.3 developer ZIP',len(game),'SHA256',digest(game,work),'mode',mode,'all inputs',digest(files,work),flush=True)
    if mode=='candidate':
        data=PATCH.read_bytes()
        print('Private patch SHA256',hashlib.sha256(data).hexdigest(),flush=True)
        subprocess.run(['git','apply','--whitespace=error','-'],input=data,cwd=work,check=True)
    print('Compiled game source SHA256',digest(RULES,work),flush=True)
    ret=0
    for main,tests in suites.items():
        options=[f'-r:"{p}"' for p in sorted(refs.glob('*.dll'))]+[str(p) for p in RULES+tests]
        if main=='Reach': options.append('-resource:Art/Anchors/fleet.json,fleet.json')
        (work/'input.rsp').write_bytes(('\n'.join(options)+'\n').encode())
        cmd=['dotnet',compiler,'-noconfig','-nostdlib+','-nologo','-optimize+','-langversion:'+('12' if main in ('Crew','Race') else '9'),
             '-target:exe','-warnaserror+','-main:'+main,'-out:'+main+'.dll','@input.rsp']
        subprocess.run(cmd,cwd=work,check=True)
        (work/(main+'.runtimeconfig.json')).write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
        args=[x for x in flags if not x.startswith('--')] if main=='Crew' else ['--mesh'] if main=='Reach' and '--mesh' in flags else []
        if main=='Race':
            runpy.run_path(str(work/'Tests/StationRace/run.py'))['pin_cpu']()
            os.environ['DOTNET_PROCESSOR_COUNT']='1'
            args=['mixed-fight','late-repair']
        r=subprocess.run(['dotnet',main+'.dll',*args],cwd=work,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        print(r.stdout.decode('utf-8').rstrip(),flush=True)
        print(main,'exit',r.returncode,flush=True)
        ret=ret or r.returncode
    if digest(local,ROOT)!=inputs: raise RuntimeError('Shared inputs changed mid-run')
    print('Original inputs unchanged.',flush=True)
    return ret

if __name__=='__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    mode=sys.argv[1]
    if mode not in ('baseline','candidate'): raise SystemExit('baseline|candidate [--shared [--mesh]]')
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        raise SystemExit(run(Path(tmp),mode,sys.argv[2:]))
