"""Build only private Fitout projects; test stock vs one Compartment patch on 04.3."""
from pathlib import Path
import difflib, hashlib, json, os, re, shutil, subprocess, sys, zipfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=ROOT/'Evidence/QuarterdeckTrim'
CS='Unity/Assets/Scripts/Art/Compartment.cs'
PKG='Builds/Milestones/'
KIT=PKG+'Solar-Cutthroats-04-3-developer.zip'
FLT=PKG+'Flight-04-3.zip'
SITE='Builds/Playtest/Flight/'
FIXED={KIT:'08a6e7b675788c7f7b92e49673094ef5495f823cb2247af762210c0b6297232b',
       FLT:'24f68a8a809380a32a1a1386c321b6e1ccfe064f2f1e4af1f352508efe5d5cbe'}
PATCH=OUT/'Quarterdeck.patch'

def sha(path):
    with open(path,'rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()

def save(p,data):p.write_text(json.dumps(data,sort_keys=True,indent=2)+'\n',encoding='utf8')

def paths():
    lock=json.loads((ROOT/'Art/Locked/approved.json').read_bytes())
    assert {k:v['source'] for k,v in lock.items()}==dict.fromkeys(['02','05','10'],'Broadside-v2')|{'24':'Ghost-v3'}
    names=[*FIXED,CS,'Art/Locked/approved.json','Tools/Regression/global.json','Tools/Fitout/Export.cs','Tools/Fitout/Fitout.csproj',
           'Evidence/PortProof/voyages-uujh_bus/Frames/Deck.png','Evidence/Release043/Contact.jpg']
    for entry in lock.values():
        for rel,ref in entry['files'].items():
            names.append('Art/Locked/'+rel); assert sha(ROOT/names[-1])==ref,rel
    for pat in ['Art/Fitout/*.json','Tests/Fitout/*.cs*','Tests/Fitout/Unity/*.csproj','Tests/StationArt/*.cs*',
                'Tests/UnityCompile/bin/Release/netstandard2.1/Unity.RenderPipelines.*dll',
                'Art/FittedFleet/Renders/*_beauty.png','Art/FittedFleet/Renders/*_dial.png','Art/FittedFleet/Renders/*_scroll.png',
                'Art/FittedFleet/Renders/*_crown.png','Art/FittedFleet/Renders/*_transom.png']:
        names.extend(p.relative_to(ROOT).as_posix() for p in ROOT.glob(pat) if p.is_file())
    return {f:sha(ROOT/f) for f in names}

def copy(p,q):
    q.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(p,q)

def prep(d,apply):
    d.mkdir(); pins=paths(); assert all(pins[k]==v for k,v in FIXED.items());save(d/'inputs-before.json',pins)
    a=d/'before';b=d/'after';work=d/'lab';work.mkdir()
    copy(ROOT/'Tools/Regression/global.json',d/'global.json')
    (d/'offline.config').write_text('<configuration><packageSources><clear/></packageSources></configuration>',encoding='utf8')
    with zipfile.ZipFile(ROOT/KIT) as kit,zipfile.ZipFile(ROOT/FLT) as flt:
        for key in [CS,'Tools/Fitout/Export.cs','Tools/Fitout/Fitout.csproj']:
            assert kit.read(key)==(ROOT/key).read_bytes(),key
            copy(ROOT/key,a/key)
        for name in kit.namelist():
            if name.startswith(('Unity/Assets/Scripts/Session/','Unity/Assets/Scripts/Simulation/')) and name.endswith('.cs') or name in ['Unity/Assets/Scripts/Client/StageKit.cs','Unity/Assets/Scripts/Client/Stations.cs','Unity/Assets/Scripts/Rendering/Finish.cs']:
                kit.extract(name,a)
            if name.startswith('Playtest/src/') and name.endswith('.js') or name in ['Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs']:
                kit.extract(name,work)
        for name in flt.namelist():
            if not name.startswith(SITE):continue
            rel=name[len(SITE):]
            if rel.startswith(('surface/','hull/','fonts/')) or rel in ['mark.svg','index.html','style.css','cards/02.jpg']:
                flt.extract(name,a)
        for rel in pins:
            if rel.startswith(('Tests/Fitout/','Tests/StationArt/')):copy(ROOT/rel,a/rel)
    for f in ['cabin.json','deck.json','robot.json']:
        assert sha(a/SITE/'hull'/f)==pins['Art/Fitout/'+f]
    shutil.copytree(a,b)
    if apply:
        for flags in [['--check'],[]]:subprocess.run(['git','-c','core.autocrlf=false','apply','--no-index',*flags,str(PATCH)],check=True,cwd=b)
        assert (a/CS).read_bytes().count(b'\r')==(b/CS).read_bytes().count(b'\r'),'line endings changed'
    print('Isolated 04.3 sources, private asset trees,',len(pins),'pinned local files; copied real',CS)

def env_for(d,arm):
    scratch=d/'lab'/('tmp-'+arm); scratch.mkdir(exist_ok=True)
    return os.environ|dict(TMPDIR=str(scratch),TMP=str(scratch),TEMP=str(scratch),DOTNET_CLI_HOME=str(scratch),
        DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',NUGET_PACKAGES=str(scratch/'packages'),
        DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',MSBUILDDISABLENODEREUSE='1',DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER='1')

def compile_arm(d,arm,full):
    target=d/arm; env=env_for(d,arm);log=[]
    def call(*args,quiet=False):
        p=subprocess.run(args,cwd=target,env=env,text=True,encoding='utf8',stdout=subprocess.PIPE,stderr=subprocess.PIPE)
        if not quiet or p.returncode:print(p.stdout if not quiet else p.stdout[-1500:],end='')
        if p.stderr:print(p.stderr,end='')
        log.append(' '.join(str(a) for a in args)+'\n'+(p.stdout if not quiet else '')+p.stderr)
        p.check_returncode();return p.stdout
    def build(project,*extra):
        call('dotnet','build',project,'-c','Release','--disable-build-servers','-p:UseSharedCompilation=false','-p:NuGetAudit=false',
             '-p:RestoreConfigFile='+str(d/'offline.config'),'-p:RestoreSources='+str(target),'-v:q',*extra)
    build('Tools/Fitout');export=target/'export';export.mkdir(exist_ok=True)
    call('dotnet','Tools/Fitout/bin/Release/net8.0/Fitout.dll',str(export/'cabin.json'))
    for file in ['cabin.json','robot.json']+(['deck.json'] if arm=='before' else []):
        assert sha(export/file)==sha(target/SITE/'hull'/file),file
    copy(export/'deck.json',target/SITE/'hull/deck.json')
    build('Tests/Fitout')
    call('dotnet','Tests/Fitout/bin/Release/net8.0/FitoutChecks.dll',str(export))
    if full:
        refs=ROOT/'Tests/UnityCompile/bin/Release/netstandard2.1'
        build('Tests/Fitout/Unity','-p:Refs='+refs.as_posix())
        build('Tests/StationArt','-f','net8.0')
        # Stock 04.3 trips StationArt's final zero-allocation assertion after all E witnesses.
        # Record the actual nonzero status; a separate probe attributes it with real calls.
        st=subprocess.run(['dotnet','Tests/StationArt/bin/Release/net8.0/Check.dll'],cwd=target,env=env,text=True,encoding='utf8',capture_output=True)
        station=st.stdout.splitlines()
        assert json.loads(station[0])['deck']==json.loads((export/'deck.json').read_bytes())
        assert len(station)==60 and (not st.returncode or ('managed churn: 96000\n' in st.stderr and 'Check.cs:line 115' in st.stderr)),st.stderr
        log.append(f'StationArt: exit={st.returncode} after {len(station)-1} placement records. '+st.stderr)
        print(log[-1]);(d/(arm+'-stations.ndjson')).write_text('\n'.join(station[1:])+'\n',encoding='utf8')
        for src in HERE.glob('Probe.cs*'):copy(src,target/'Tests/QuarterdeckTrim'/src.name)
        build('Tests/QuarterdeckTrim')
        extra=call('dotnet','Tests/QuarterdeckTrim/bin/Release/net8.0/Probe.dll',quiet=True).splitlines()
        frames=call('dotnet','Tests/Fitout/bin/Release/net8.0/FitoutChecks.dll','--frames',quiet=True)
        data=[json.loads(row) for row in frames.splitlines() if json.loads(row)['ui']['room']==2]
        assert {p['name'] for p in data}=={'Deck','Aft','Bow','Rigging','Repair'}
        data.extend(json.loads(row) for row in extra)
        assert {p['name'] for p in data[5:]}=={'AtSocket','Robot'}|{k+s for k in ('Entry','Hull') for s in ('02','05','10','24')}
        save(d/(arm+'-views.json'),data)
    (d/(arm+'-managed.txt')).write_text('\n'.join(log),encoding='utf8')

def check(d):
    inp=json.loads((d/'inputs-before.json').read_bytes());out=paths();save(d/'inputs-after.json',out)
    assert inp==out,[f for f in inp if out.get(f)!=inp[f]]
    for ext in ['stations.ndjson','views.json']:assert sha(d/('before-'+ext))==sha(d/('after-'+ext)),ext
    records=[[r for r in (d/(arm+'-managed.txt')).read_text().splitlines() if r.startswith(('At ','StationArt:','PASS '))] for arm in ('before','after')]
    assert records[0]==records[1] and len(records[0])==5,records
    a=d/'before';b=d/'after'
    assert sha(a/CS)==inp[CS]
    diff={}
    for group in ['Unity/Assets/Scripts',SITE,'Tools/Fitout','Tests/Fitout','Tests/StationArt','export']:
        def tree(path):return {file.relative_to(path).as_posix():sha(file) for file in (path/group).rglob('*') if file.is_file() and not {'bin','obj'}.intersection(file.parts)}
        original,trial=tree(a),tree(b);assert original.keys()==trial.keys(),group
        diff.update({p:[f,trial[p]] for p,f in original.items() if f!=trial[p]})
    assert set(diff)=={CS,SITE+'hull/deck.json','export/deck.json'},diff
    assert diff['export/deck.json']==diff[SITE+'hull/deck.json']
    save(d/'pair.json',{'changes':diff,'patch':sha(PATCH),'filesRehashed':len(inp),'bothArms':records[0]})
    print('PASS: matched frames, E placements, released art, isolated scripts; only Compartment + paired deck differ')

if __name__=='__main__':
    label,op,*args=sys.argv[1:]; assert re.fullmatch('[A-Za-z0-9_-]+',label)
    d=OUT/label
    if op in ('init','apply'):prep(d,op=='apply')
    elif op in ('before','after'):compile_arm(d,op,'--full' in args)
    elif op=='diff':
        p=''.join(difflib.unified_diff(*[(d/arm/CS).read_text(encoding='utf8').splitlines(keepends=True) for arm in ['before','after']],fromfile='a/'+CS,tofile='b/'+CS))
        assert p and 'Compartment.cs' in p
        PATCH.write_bytes(p.encode());print(len(p.encode()),'patch bytes',sha(PATCH))
    elif op=='check':check(d)
    else:raise ValueError(op)
