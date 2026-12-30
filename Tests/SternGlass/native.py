"""Direct offline Roslyn probes. Only write temporary compiler products into private evidence."""
import hashlib, json, os, shutil, subprocess, sys, tempfile
from pathlib import Path
from copy import deepcopy
ROOT=Path(__file__).resolve().parents[2]
HERE=ROOT/'Tests/SternGlass';OUT=ROOT/'Evidence/SternGlass';BASE=OUT/'base'
RES=ROOT/'Unity/Assets/Resources';LIB=ROOT/'Tests/Wakes/bin/Release/net8.0'
NAME=sys.argv[1];assert NAME.isidentifier();RUN=OUT/NAME
TARGET={f'{d}/Stern_window' for d in ('02','05','10')}

def compile_probe(work):
    env=dict(os.environ,TEMP=str(work),TMP=str(work),TMPDIR=str(work),DOTNET_CLI_HOME=str(work),
             DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
             DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_EnableDiagnostics='0')
    def call(args,cwd=work):
        p=subprocess.run(args,cwd=cwd,env=env,capture_output=True,text=True,timeout=90)
        if p.returncode:raise RuntimeError(p.stdout+p.stderr)
        return p.stdout.strip()
    sdk,home=call(['dotnet','--list-sdks']).splitlines()[-1].rstrip(']').split(' [')
    csc=Path(home)/sdk/'Roslyn/bincore/csc.dll'
    ref=max((Path(home).parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.'))))/'ref/net8.0'
    core=LIB/'UnityEngine.CoreModule.dll';assert core.exists()
    src=(ROOT/'Tests/SurfaceMatch/Record.cs').read_text(encoding='utf-8-sig');assert src.count('static class Program {')==1
    source=src.partition('static class Program {')[0];reader='File.ReadAllBytes(Path.Combine(root,key+".bytes"))'
    assert source.count(reader)==1
    (work/'Boundary.cs').write_text(source.replace(reader,'Probe.ReadData(root,key)'),encoding='utf-8')
    shutil.copyfile(core,work/core.name)
    def build(name,refs,files,*args):
        lines=['/nologo','/nostdlib+','/warnaserror+','/optimize+',*args,'/out:'+name]+[f'/r:"{p}"' for p in refs]+[f'"{p}"' for p in files]
        rsp=work/'compile.rsp';rsp.write_text('\n'.join(lines),encoding='utf-8-sig')
        call(['dotnet',csc,'/noconfig','@compile.rsp'])
    records={};dark_ref=None
    for arm in ('before','after'):
        cs=RUN/'FleetMesh.cs' if arm=='after' and (RUN/'FleetMesh.cs').exists() else BASE/'FleetMesh.cs'
        actual=[cs,BASE/'Finish.cs']
        runtime=list(ref.glob('*.dll'))
        build('Api.dll',runtime+list(LIB.glob('UnityEngine*.dll'))+list(LIB.glob('Unity.*.dll')),actual,'/langversion:9','/target:library')
        build('Probe.dll',runtime+[core],actual+[work/'Boundary.cs',HERE/'Probe.cs'],'/langversion:12','/target:exe','/nowarn:0436')
        (work/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
        call(['dotnet','Probe.dll',RES]);records[arm]=json.loads((work/'probe.json').read_bytes())
        records[arm]['source']=hashlib.sha256(cs.read_bytes()).hexdigest()
        print(arm,'C# 9 API and recorded material writes',records[arm]['budget'])
        call(['dotnet','Probe.dll',RES,'dark']);dark=json.loads((work/'probe.json').read_bytes())
        if dark_ref is not None:assert dark==dark_ref,'Native revived an unlit pane'
        dark_ref=dark
        assert all(dark['batches'][k]['data']['emissionModel']==[0,0,0] for k in TARGET)
        assert {k for k,v in dark['batches'].items() if records[arm]['batches'][k]!=v}==TARGET
    records['nativeDarkUnchanged']=len(dark_ref['batches'])
    # Existing geometry + tier/cache contracts, unmodified. Read their resources from root.
    fw=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    for entry in ['Solar.LoaderContract','LodLoad']:
        build('Check.exe',[fw/(lib+'.dll') for lib in ('mscorlib','System','System.Core')],
              [ROOT/'Art/Shipyard/Tests/LoaderContract.cs',ROOT/'Tests/LodLoad/Contract.cs',cs],'/langversion:9','/target:exe','/main:'+entry)
        result=call([work/'Check.exe'],ROOT).splitlines();print(entry,result);assert len(result)==4
        records[entry]=result
    records['inputs']={str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in [*RES.glob('Fleet*/*.bytes'),BASE/'Finish.cs',core,LIB/'Unity.RenderPipelines.HighDefinition.Runtime.dll']}
    return records

def verify(records):
    native=[records[arm] for arm in ('before','after')]
    flight=[json.loads((RUN/(arm+'.json')).read_bytes()) for arm in ('before','after')]
    assert all(q['completed'] for q in flight)
    if NAME not in ('Red','Metal','Reflection'):
        dark=[json.loads((RUN/(arm+'-dark.json')).read_bytes()) for arm in ('before','after')]
        for reg,off in zip(flight,dark):
            assert reg['provenance']['bundle']==off['provenance']['bundle'] and off['completed']
            assert {k for k,v in off['inventory'].items() if reg['inventory'][k]!=v}==TARGET
            assert all(off['inventory'][k]['power']*max(off['inventory'][k]['e'])==0 for k in TARGET)
        assert dark[0]['inventory']==dark[1]['inventory'],'Flight revived an unlit pane'
        records['flightDarkUnchanged']=len(dark[0]['inventory'])
        print('No relighting in disabled controls: Flight',records['flightDarkUnchanged'],'Native',records['nativeDarkUnchanged'])
    assert flight[0]['provenance']['cap']==flight[1]['provenance']['cap']
    assert native[0]['budget']==native[1]['budget']
    levels=[];diffs={};maxerr=0
    for group,a,b in [('Flight',*[t['inventory'] for t in flight]),('Native',*[t['batches'] for t in native])]:
        assert a.keys()==b.keys();changed={k for k in a if a[k]!=b[k]};diffs[group]=sorted(changed)
        print(group,len(a),'draw batches, changed',sorted(changed))
        assert changed<=TARGET,(group,changed-TARGET)
        for k in changed:
            x=deepcopy(a[k]);y=deepcopy(b[k]);
            if group=='Flight':
                assert x['name']=='window' and x['family']=='glass' and x['power']>0
                field={'Metal':'metal','Reflection':'rough'}.get(NAME,'e')
                x.pop(field);y.pop(field)
            else:
                assert x['data']['maps']['_BaseColorMap']=='Surface/glass.png'
                if NAME in ('Metal','Reflection'):
                    for f in (['_Metallic','_MetallicRemapMax'] if NAME=='Metal' else ['_Smoothness','_SmoothnessRemapMin','_SmoothnessRemapMax']):
                        x['data']['floats'].pop(f);y['data']['floats'].pop(f)
                else:x['data'].pop('emissionModel');y['data'].pop('emissionModel')
            assert x==y,(group,k,'changed non-emissive fields')
    for k in sorted(TARGET|{'24/Stern_window'}):
        for code,f,n in zip(['before','after'],flight,native):
            t=f['inventory'][k];u=n['batches'][k];assert u['vertices']==t['vertices'] and u['triangles']*3==t['indices']
            assert u['data']['floats']['_EmissiveExposureWeight']==0
            assert abs(t['metal']-u['data']['floats']['_Metallic'])<1e-6
            assert abs(t['rough']-(1-u['data']['floats']['_Smoothness'])*1.4)<1e-6
            a=t['e'];b=u['data']['emissionModel'];err=max(abs(x-y) for x,y in zip(a,b));maxerr=max(maxerr,err)
            assert err<2e-6 and 0<max(a)<.4,(code,k,a,b,err)
            levels.append(dict(arm=code,mesh=k,flightLinear=a,nativeModeledLinear=b,error=err))
    print('Max linear channel error',maxerr)
    records['comparison']=dict(levels=levels,changed=diffs,maxError=maxerr)
    assert all(set(values)==TARGET for values in diffs.values()),'expected three individually lit Stern_window finishes to change'

with tempfile.TemporaryDirectory(dir=OUT,prefix='roslyn-') as tmp:
    rec=compile_probe(Path(tmp))
try:
    verify(rec);rec['passed']=True
finally:
    (RUN/'managed.json').write_text(json.dumps(rec,indent=1)+'\n')
