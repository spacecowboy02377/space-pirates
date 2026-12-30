"""Direct Roslyn and Node tests. No Editor, graphics, MSBuild, package restore or shared output."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SCRIPTS = ROOT / 'Unity/Assets/Scripts'
UNITY = Path(os.environ.get('UNITY_MANAGED', 'C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))
CORE = UNITY / 'UnityEngine/UnityEngine.CoreModule.dll'
HDRP = ROOT / 'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
version, sdks = subprocess.check_output(['dotnet','--list-sdks'],text=True).splitlines()[-1].split(' [')
sdks = Path(sdks.rstrip(']'))
compiler = sdks / version / 'Roslyn/bincore/csc.dll'
packs = sdks.parent / 'packs'
standard = packs / 'NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll'
net8 = max((packs / 'Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda p: tuple(map(int,p.name.split('.')))) / 'ref/net8.0'
sources = [*sorted((SCRIPTS/'Simulation').glob('*.cs')),SCRIPTS/'Art/Compartment.cs',SCRIPTS/'Rendering/Finish.cs',
           SCRIPTS/'Art/Lodes.cs',SCRIPTS/'Client/StageKit.cs',SCRIPTS/'Client/Cutter.cs']
refs = [CORE,*sorted(HDRP.glob('Unity.*.dll'))]

def compile_cs(tmp,library):
    target = 'library' if library else 'exe'
    out = tmp / ('Cutter.API.dll' if library else 'Check.dll')
    libraries = [standard] if library else sorted(net8.glob('*.dll'))
    args = ['-nologo','-langversion:9','-nostdlib+','-optimize+','-warnaserror+',f'-target:{target}',f'-out:"{out}"',
            *(f'-r:"{ref}"' for ref in refs+libraries),*(f'"{file}"' for file in sources)]
    if not library:args.append(f'"{HERE/"Check.cs"}"')
    rsp = tmp/'args.rsp';rsp.write_text('\n'.join(args),encoding='utf-8')
    subprocess.run(['dotnet',compiler,'@'+str(rsp)],cwd=tmp,check=True)
    return out

with tempfile.TemporaryDirectory(dir=HERE) as folder:
    tmp = Path(folder)
    compile_cs(tmp,True)
    print('Unity C# 9 API: current Simulation, StageKit, Unity Core and cached HDRP references passed',flush=True)
    exe = compile_cs(tmp,False)
    shutil.copyfile(CORE,tmp/CORE.name)
    (tmp/'Check.runtimeconfig.json').write_text('{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}')
    subprocess.run(['dotnet',exe],cwd=tmp,check=True)
    samples=tmp/'samples.json'
    subprocess.run(['node','--test',HERE/'flight.test.mjs'],cwd=tmp,env={**os.environ,'CUTTER_SAMPLES':str(samples)},check=True)
    subprocess.run(['node',HERE/'sweep.mjs'],cwd=tmp,check=True)
    if '--evidence' in sys.argv:
        evidence=ROOT/'Evidence/Cutter'
        evidence.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(samples,evidence/samples.name)
