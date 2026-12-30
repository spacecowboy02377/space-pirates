"""Run unchanged adjacent CPU suites under an exclusive temporary root. No MSBuild or restore."""
from pathlib import Path
import hashlib,json,shutil,sys,tempfile
OUT=Path(__file__).resolve().parent
ROOT=OUT.parents[1]
sys.path.insert(0,str(ROOT/'Tests/ImpactRead'))
import run as probe
overlay = '--compat' in sys.argv
if overlay: sys.argv.remove('--compat')

def run(work,task):
    cli=lambda *args:probe.run(work,*args)
    version,base=cli('dotnet','--list-sdks').strip().splitlines()[-1].split(' [')
    sdk=Path(base.rstrip(']'))
    compiler=sdk/version/'Roslyn/bincore/csc.dll'
    pack=max((sdk.parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda x:tuple(map(int,x.name.split('.'))))
    refs=sorted((pack/'ref/net8.0').glob('*.dll'))
    src=ROOT/'Unity/Assets/Scripts'; tests=ROOT/'Tests'/task
    local=work/'Tests'/task;(local/'obj').mkdir(exist_ok=True,parents=True)
    sources=[*sorted((src/'Simulation').glob('*.cs')),*sorted(tests.glob('*.cs'))]
    opts=['-nologo','-nostdlib+','-langversion:9','-warnaserror+','-optimize+','-target:exe','-out:Check.dll']
    if task in ('ShipLog','AlarmWatch'):
        sources.extend(f for f in (src/'Session').glob('*.cs') if f.name!='Direct.cs')
    else:
        sources.extend(src/file for file in ['Client/'+task+'.cs','Client/StageKit.cs','Art/Compartment.cs','Rendering/Finish.cs'])
        if task in ['Salvos','InterceptField']:sources.append(src/'Session/Codec.cs')
        if task=='Salvos':
            if overlay:
                old=tests/'Check.cs'; new=local/'Check.cs'
                shutil.copyfile(old,new)
                cli('git','-c','core.autocrlf=false','apply','--no-index','--whitespace=error',
                    '--include=Tests/Salvos/Check.cs',OUT/'compat.patch')
                sources[sources.index(old)]=new
            sources.append(src/'Session/GunDirector.cs')
            (work/'Art/Anchors').mkdir(parents=True)
            shutil.copyfile(ROOT/'Art/Anchors/fleet.json',work/'Art/Anchors/fleet.json')
        if task=='Wreckage':opts.append('-define:UNITY_2022_3;UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN')
        refs.extend(sorted(probe.CORE.parent.glob('Unity*.dll')))
        shutil.copyfile(probe.CORE,work/probe.CORE.name)
    (work/'args.rsp').write_text('\n'.join(opts+[f'-r:"{x}"' for x in refs]+[f'"{x}"' for x in sources]),encoding='utf-8')
    (work/'Check.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    cli('dotnet',compiler,'-noconfig','@args.rsp')
    args=[work/'trace'] if task=='InterceptField' else []
    managed=cli('dotnet','Check.dll',*args)
    flight=''
    if task not in ('ShipLog','AlarmWatch'):
        script=tests/({'Salvos':'check.mjs','Wreckage':'lifecycle.mjs'}.get(task,'flight.mjs'))
        if task in ('Salvos','Wreckage'):
            # Only redirect imports: original relative obj/ and Evidence/ resolve inside work.
            trial=local/script.name
            trial.write_text(script.read_text(encoding='utf8').replace('../../Playtest/',(ROOT/'Playtest').as_uri()+'/'),encoding='utf8')
            script=trial
        flight=cli('node',script,*args)
    return dict(managed=managed,flight=flight,source={p.relative_to(work if work in p.parents else ROOT).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sources})

for suite in sys.argv[1:] or ['Salvos','InterceptField','BreachFX','Wreckage','ShipLog']:
    with tempfile.TemporaryDirectory(dir=OUT) as temp:
        result=run(Path(temp),suite)
        print(suite, result['managed'][:400],result['flight'][:600],flush=True)
        if suite=='Salvos' and overlay: suite+='-private'
        (OUT/(suite+'.json')).write_text(json.dumps(result,indent=2)+'\n',encoding='utf8')
