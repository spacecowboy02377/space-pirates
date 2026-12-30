"""No editor, MSBuild, NuGet, server, or shared output. Stock API compile + CPU recorder."""
import json
import os
from pathlib import Path
import shutil
from subprocess import check_output, run
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT/'Unity/Assets/Scripts'
OUT = ROOT/'Evidence/PoseRig'
OUT.mkdir(parents=True, exist_ok=True)
UNITY = Path(os.environ.get('UNITY_MANAGED','C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))
CORE = UNITY/'UnityEngine/UnityEngine.CoreModule.dll'
HDRP = ROOT/'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1')
version, base = check_output(['dotnet', '--list-sdks'], text=True).strip().splitlines()[-1].split(' [')
sdk = Path(base.rstrip(']'))
compiler = sdk/version/'Roslyn/bincore/csc.dll'
packs = sdk.parent/'packs'
standard = packs/'NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll'
net = max((packs/'Microsoft.NETCore.App.Ref').glob('8.*'), key=lambda x:tuple(map(int,x.name.split('.'))))/'ref/net8.0'
config = {'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
common = [*sorted((SRC/'Simulation').glob('*.cs')), SRC/'Client/Fencing.cs']
art = [SRC/'Art/Harbor.cs', SRC/'Art/Livery.cs']
api = [SRC/'Art/Compartment.cs', SRC/'Rendering/Finish.cs', SRC/'Client/StageKit.cs']
with TemporaryDirectory(dir=OUT) as scratch:
    work=Path(scratch)
    os.environ.update(TEMP=scratch, TMP=scratch, TMPDIR=scratch)
    csc = ['dotnet',compiler,'-nologo','-nostdlib+','-warnaserror+',*common]
    real = ['-target:library','-langversion:9','-define:UNITY_2022_3;UNITY_5_3_OR_NEWER',
            *(f'-r:{x}' for x in [standard,CORE,*HDRP.glob('Unity.*.dll')]), *api]
    # Keep the existing standalone Fencing source list valid, including with no Harbor.cs.
    run([*csc,*real,'-out:Fencing.dll'],cwd=work,check=True)
    run([*csc,*real,*art,'-out:WithHarbor.dll'],cwd=work,check=True)
    print('PASS: standalone & Harbor/Livery C# 9 Unity/HDRP API compile, warnings as errors.',flush=True)
    run([*csc,*art,'-target:exe','-langversion:10',f'-r:engine={CORE}',*(f'-r:{x}' for x in net.glob('*.dll')),
         '-out:Record.dll',HERE/'Engine.cs',HERE/'Record.cs'],cwd=work,check=True)
    (work/'Record.runtimeconfig.json').write_text(json.dumps(config))
    shutil.copyfile(CORE,work/CORE.name)
    run(['dotnet',work/'Record.dll',work],cwd=ROOT,check=True)
    run(['node',HERE/'compare.mjs',work],cwd=ROOT,check=True)
    for path in work.glob('*.pose'):
        shutil.copyfile(path,OUT/path.name)
