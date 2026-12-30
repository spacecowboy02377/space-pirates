"""Compile the private candidate against real HDRP APIs and run the managed recorder, no restore."""
from pathlib import Path
from shutil import copyfile, which
import json

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'Unity/Assets/Scripts'

def latest(base, child):
    return max((v for v in base.glob('8.*') if (v/child).exists()),key=lambda v:tuple(map(int,v.name.split('.'))))/child

def managed(w, out, invoke):
    def private(p):
        path=w/p.relative_to(ROOT)
        return path if path.exists() else p
    net=Path(which('dotnet')).parent
    compiler=latest(net/'sdk', 'Roslyn/bincore/csc.dll')
    refs=latest(net/'packs/Microsoft.NETCore.App.Ref','ref/net8.0')
    engine=Path('C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed/UnityEngine')
    hdrp=ROOT/'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
    netstd=net/'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1'
    def build(name, files, links, switches):
        rsp=w/(name+'.rsp')
        rsp.write_text('\n'.join(['-nostdlib+','-warnaserror+','-out:'+name+'.dll',*switches,
            *(f'-r:"{p}"' for p in links),*(f'"{private(p)}"' for p in files)]),'utf8')
        invoke('dotnet',compiler,'-nologo','-noconfig','@'+rsp.name)
    files=[p for area in ('Simulation','Session','Network','Client','Art','Rendering') for p in sorted((SRC/area).glob('*.cs'))]
    links=[*netstd.glob('*.dll'),*engine.glob('UnityEngine.*Module.dll'),*hdrp.glob('*.dll')]
    build('Assembly-CSharp',files,links,['-target:library','-langversion:9','-define:UNITY_2022_3;UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN;ENABLE_LEGACY_INPUT_MANAGER'])
    assert (w/'Assembly-CSharp.dll').stat().st_size>0
    model=[p for p in files if p.parent.name in ('Simulation','Session') and p.name!='Direct.cs']
    core=engine/'UnityEngine.CoreModule.dll'
    copyfile(core,w/core.name)
    build('Probe',[*model,SRC/'Art/Harbor.cs',SRC/'Art/Livery.cs',HERE.parent/'Binnacle/Party.cs',HERE.parent/'Livery/SceneRecorder.cs',HERE/'Probe.cs'],
        list(refs.glob('*.dll')),['-target:exe','-langversion:10','-main:Colours',f'-r:engine="{core}"'])
    (w/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    invoke('dotnet',w/'Probe.dll',w,cwd=ROOT)
    assert (w/'tape.json').read_bytes()==(ROOT/'Evidence/Binnacle/DayD.json').read_bytes(), 'recording mismatch'
    for name in ['action.json','swatches.json']:
        copyfile(w/name,out/name)
    (out/'managed.json').write_text(json.dumps(dict(sourceFiles=len(files),references=len(links),compiler=str(compiler),
        recorder='Tests/Livery/SceneRecorder.cs',tapeMatches=True,fullCompile=True),indent=2))
