"""Isolated checks. Python -B Tests/Manometer/check.py [--render]."""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=ROOT/'Evidence/Manometer'
SOURCE=ROOT/'Unity/Assets/Scripts'
RECORD=HERE.parent/'NativeLifetime'
DOTNET=Path(shutil.which('dotnet')).parent
ENGINE=Path(os.environ.get('UNITY_DATA','C:/Program Files/Unity 2022.3.57f1/Editor/Data'))/'Managed/UnityEngine'
HDRP=HERE.parent/'UnityCompile/bin/Release/netstandard2.1'


def one(s,marker,replacement):
    if s.count(marker)!=1:raise ValueError('Check changed test adapter site: '+marker)
    return s.replace(marker,replacement)


def stage(source):
    if 'new Manometer(' in source:return source
    source=one(source,'readonly StageKit kit=', 'readonly Manometer manometer;\n        readonly StageKit kit=')
    source=one(source,'cabin=kit.Fittings();','cabin=kit.Fittings();manometer=new Manometer(kit,cabin);')
    source=one(source,'cabin.SetActive(indoors);','cabin.SetActive(indoors);manometer.Draw(s,self);')
    return one(source,'kit.Dispose();','manometer.Dispose();kit.Dispose();')


def latest(parent):
    return max(parent.glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.'))))


def checks(tmp,render):
    env=dict(os.environ,TMP=str(tmp),TEMP=str(tmp),TMPDIR=str(tmp),DOTNET_CLI_HOME=str(tmp),DOTNET_NOLOGO='1',
             DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_EnableDiagnostics='0',
             DOTNET_PROCESSOR_COUNT='2')
    def run(*cmd):subprocess.run(cmd,cwd=tmp,env=env,check=True)
    def compile_cs(sources,api):
        flags=['-nologo','-nostdlib+','-optimize+','-warnaserror+','-deterministic+']
        if api:
            refs=[DOTNET/'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll',
                  *ENGINE.glob('UnityEngine.*Module.dll'),*HDRP.glob('Unity.*.dll')]
            flags+=['-langversion:9','-target:library','-define:UNITY_5_3_OR_NEWER;UNITY_2022_3;UNITY_STANDALONE_WIN','-out:Api.dll']
        else:
            refs=[*(latest(DOTNET/'packs/Microsoft.NETCore.App.Ref')/'ref/net8.0').glob('*.dll'),ENGINE/'UnityEngine.CoreModule.dll']
            flags+=['-langversion:12','-nowarn:0436','-out:Probe.dll']
        lines=flags+[f'-r:"{p}"' for p in refs]+[f'"{p}"' for p in sources]
        (tmp/'compiler.rsp').write_text('\n'.join(lines),encoding='utf8')
        run('dotnet',latest(DOTNET/'sdk')/'Roslyn/bincore/csc.dll','-noconfig','@compiler.rsp')
    src=sorted(SOURCE.glob('*/*.cs'))
    assert SOURCE/'Client/Manometer.cs' in src,'missing Unity cabin manometer'
    staged=tmp/'OrbitalStage.cs'
    staged.write_text(stage((SOURCE/'Client/OrbitalStage.cs').read_text('utf-8-sig')),encoding='utf8')
    src=[staged if p.name=='OrbitalStage.cs' else p for p in src]
    compile_cs(src,True)
    print('Isolated C# 9 compile with StageKit, staged OrbitalStage, Unity 2022.3 and cached HDRP references passed.',flush=True)
    # Reuse the project ledger, capturing actual texture bytes as well as their lifetime.
    assets=(RECORD/'Assets.cs').read_text('utf-8-sig')
    assets=one(assets,'public void SetPixels32(Color32[] p)=>Check();','public Color32[] pixels;public void SetPixels32(Color32[] p){Check();pixels=p;}')
    (tmp/'Assets.cs').write_text(assets,encoding='utf8')
    templates=re.findall(r'SaveMaterial\("(\w+)",',(ROOT/'Unity/Assets/Editor/RenderAssets.cs').read_text('utf-8-sig'))
    (tmp/'templates.txt').write_text('\n'.join(templates),encoding='utf8')
    tactical=(SOURCE/'Client/TacticalDisplay.cs').read_text('utf-8-sig').split('    public sealed partial class CanvasHud {')[0]
    (tmp/'Tracked.cs').write_text(tactical+'}\n',encoding='utf8')
    omitted={'Direct.cs','SoloSlot.cs','CanvasHud.cs','TacticalDisplay.cs','Placards.cs','FrameProbe.cs','Soundings.cs','LightRig.cs'}
    probe=[p for p in src if p.name not in omitted and p.parent.name!='Network']
    # NativeLifetime creates a diagnostic string even on a successful SetActive.
    # Keep its dead-handle test, but format the error only on failure in our private copy.
    scene=(RECORD/'Scene.cs').read_text('utf-8-sig')
    scene=one(scene,'void Check()=>Require(!dead,"Use after release "+tagged);',
              'void Check(){if(dead)throw new InvalidOperationException("Use after release "+tagged);}')
    (tmp/'Scene.cs').write_text(scene,encoding='utf8')
    compile_cs([*probe,tmp/'Scene.cs',RECORD/'Boundary.cs',tmp/'Assets.cs',tmp/'Tracked.cs',HERE/'Probe.cs'],False)
    shutil.copyfile(ENGINE/'UnityEngine.CoreModule.dll',tmp/'UnityEngine.CoreModule.dll')
    (tmp/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    run('dotnet','Probe.dll',ROOT,'render' if render else 'cpu')
    run('node',HERE/'readout.mjs')
    run('node',HERE/'parity.mjs')
    if render:
        run('node',ROOT/'Tools/Manometer/render.mjs')
        run(sys.executable,'-B',ROOT/'Tools/Manometer/proof.py','--sequence')


def art():
    folder=ROOT/'Art/Locked';approved=json.loads((folder/'approved.json').read_text('utf-8-sig'))
    assert set(approved)=={'02','05','10','24'}
    for record in approved.values():
        for rel,digest in record['files'].items():
            assert hashlib.sha256((folder/rel).read_bytes()).hexdigest()==digest,rel
    print('Art/Locked: all approved 02, 05, 10 and 24 inputs match.')


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--render',action='store_true')
    options=parser.parse_args()
    OUT.mkdir(exist_ok=True)
    with TemporaryDirectory(prefix='probe-',dir=OUT) as name:checks(Path(name),options.render)
    art()
