"""Compile for Unity's API, then run the pure managed geometry/roster contract.
No NuGet, build servers, Unity Editor or shared output. Pass -B when running Python.
"""
import json
import os
from pathlib import Path
from subprocess import check_output, run
from tempfile import TemporaryDirectory

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
SRC=ROOT/'Unity/Assets/Scripts'
UNITY=Path(os.environ.get('UNITY_MANAGED','C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))
HDRP=ROOT/'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
VERSION,base=check_output(['dotnet','--list-sdks'],text=True).strip().splitlines()[-1].split(' [')
SDK=Path(base.rstrip(']'))
CSC=SDK/VERSION/'Roslyn/bincore/csc.dll'
SOURCES=[*sorted((SRC/'Simulation').glob('*.cs')), SRC/'Rendering/Finish.cs', SRC/'Art/Harbor.cs', SRC/'Art/Livery.cs']
assert SOURCES[-1].is_file(), 'Unity Harbor actors need Livery.Fit'
LIBS=[UNITY/'UnityEngine/UnityEngine.CoreModule.dll',*HDRP.glob('Unity.*.dll')]


def compile_cs(target,refs,execute=False):
    run(['dotnet',CSC,'-nologo','-nostdlib+','-langversion:9','-warnaserror+',
         '-target:exe' if execute else '-target:library', '-define:UNITY_2022_3;UNITY_5_3_OR_NEWER',
         f'-out:{target}',*(f'-r:{x}' for x in [*refs,*LIBS]), *SOURCES,
         *([HERE/'UnityCheck.cs'] if execute else [])],check=True,cwd=ROOT)


def lifecycle(work,refs,config):
    # Alias Unity's real blittable structs; substitute recording objects only at
    # engine boundaries that require a native player. No source rewriting.
    run(['dotnet',CSC,'-nologo','-nostdlib+','-langversion:10','-warnaserror+',
         '-target:exe','-out:Lifecycle.dll',f'-r:engine={LIBS[0]}',*(f'-r:{x}' for x in refs.glob('*.dll')),
         *(src for src in SOURCES if src.name!='Finish.cs'),HERE/'SceneRecorder.cs',HERE/'Lifecycle.cs'],
        check=True,cwd=work)
    (work/'Lifecycle.runtimeconfig.json').write_text(json.dumps(config))
    run(['dotnet',work/'Lifecycle.dll'],check=True,cwd=ROOT)


with TemporaryDirectory(dir=HERE) as tmp:
    work=Path(tmp)
    compile_cs(work/'Livery.dll',[SDK.parent/'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll'])
    print('PASS: C# 9 + netstandard2.1, real UnityEngine and cached HDRP references, warnings as errors.',flush=True)
    packs=SDK.parent/'packs/Microsoft.NETCore.App.Ref'
    refs=max((x for x in packs.glob('8.*')), key=lambda x:tuple(int(i) for i in x.name.split('.')))/'ref/net8.0'
    compile_cs(work/'UnityCheck.dll',refs.glob('*.dll'),True)
    config={'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
    (work/'UnityCheck.runtimeconfig.json').write_text(json.dumps(config))
    for src in LIBS: (work/src.name).write_bytes(src.read_bytes())
    lifecycle(work,refs,config)
    data=check_output(['dotnet','UnityCheck.dll'],cwd=work)
    samples=json.loads(data)
    print(f'PASS: World.Launch, 11 successive enlistments, {len(samples["samples"])} managed mesh samples.',flush=True)
    (work/'managed.json').write_bytes(data)
    run(['node',HERE/'flight.mjs',work/'managed.json'],check=True,cwd=ROOT)
    proof=ROOT/'Evidence/Livery'; proof.mkdir(parents=True,exist_ok=True)
    (proof/'roster.json').write_text(json.dumps(samples['roster'],indent=2)+'\n',encoding='utf8')
    # Keep only this watch's actual C# buffers for the independent HBR1 projection.
    ordered=[next(x for x in samples['samples'] if x['id']==h['id'] and x['rank']==h['rank']) for h in samples['roster']]
    (proof/'managed.json').write_text(json.dumps({'bodies':ordered,'rows':samples['swatches'][0]},separators=(',',':'))+'\n',encoding='utf8')
