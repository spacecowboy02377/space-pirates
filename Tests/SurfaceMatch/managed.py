"""Private direct-compiler jobs. No restore, editor, shared intermediate dirs or saves."""
import json
import os
from pathlib import Path
import shutil
import subprocess as sp
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/SurfaceMatch'
sys.path.insert(0, str(ROOT/'Tools/Rendering'))
import verify

DATA = verify.EDITOR / 'Data'
PACKAGES = DATA / 'Resources/PackageManager/BuiltInPackages'
HDRP = PACKAGES/verify.HDRP
ASSETS = ROOT/'Unity/Assets'
RES = ASSETS/'Resources'
BUILT = ROOT/'Tests/UnityCompile/bin/Release/netstandard2.1'
SOURCES = [ASSETS/'Scripts'/name for name in ('Simulation/Space.cs', 'Art/FleetMesh.cs', 'Art/Harbor.cs',
           'Art/Compartment.cs', 'Client/StageKit.cs', 'Rendering/Finish.cs')]
EDITOR = [ASSETS/'Editor'/name for name in ('SurfaceImporter.cs', 'RenderAssets.cs')]


def env(work):
    return dict(os.environ,TEMP=str(work),TMP=str(work),TMPDIR=str(work),DOTNET_CLI_HOME=str(work),
                DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_EnableDiagnostics='0')


def call(args, work, **extra):
    p=sp.run(args,cwd=work,env={**env(work),**extra},capture_output=True,text=True,timeout=120)
    if p.returncode: raise RuntimeError(p.stdout+'\n'+p.stderr)
    return p.stdout


def compile_cs(work,compiler,flags,refs,sources):
    lines=['/nologo','/nostdlib+','/warnaserror+','/optimize+',*flags]
    lines += [f'/r:"{f}"' for f in refs] + [f'"{p}"' for p in sources]
    (work/'check.rsp').write_text('\n'.join(lines),encoding='utf-8-sig')
    call([*compiler,'/noconfig','@check.rsp'],work)


def probe(work):
    assert verify.read_json(HDRP/'package.json')['version']==verify.read_json(ROOT/'Unity/Packages/manifest.json')['dependencies'][verify.HDRP]
    editor=DATA/'Managed/UnityEngine'
    player=DATA/'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Managed'
    unity=[DATA/'NetCoreRuntime/dotnet.exe',DATA/'DotNetSdkRoslyn/csc.dll']
    for mode,refs in [('Player',player),('Editor',editor)]:
        defines='UNITY_2022_3;UNITY_STANDALONE_WIN;UNITY_5_3_OR_NEWER;UNITY_64;UNITY_STANDALONE;ENABLE_MONO'
        files=SOURCES.copy()
        if mode=='Editor':
            defines+=';UNITY_EDITOR;UNITY_EDITOR_WIN'
            files += EDITOR+[HERE/'Settings.cs']
            flags=['/target:exe','/out:Settings.exe']
        else: flags=['/target:library','/out:SurfacePlayer.dll']
        libs=sorted((DATA/'NetStandard').rglob('*.dll'))+sorted(refs.glob('Unity*.dll'))+sorted(BUILT.glob('Unity*.dll'))
        compile_cs(work,unity,['/langversion:9','/define:'+defines,*flags],libs,files)
    lines=call([DATA/'MonoBleedingEdge/bin/mono.exe','--optimize=-inline','Settings.exe'],work,
               MONO_PATH=os.pathsep.join(map(str,(editor,BUILT))))
    policy={}
    keys='srgb wrapU wrapV alpha flipGreen type format transparency convert preserve'.split()
    for line in lines.splitlines():
        file,*values=line.split('\t')
        policy['Surface/'+file]=dict(zip(keys,({'True':True,'False':False}.get(x,x) for x in values),strict=True))
    assert len(policy)==18
    version,home=call(['dotnet','--list-sdks'],work).strip().splitlines()[-1].split(' [')
    sdk=Path(home.rstrip(']'))
    pack=max((sdk.parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.'))))
    compiler=['dotnet',sdk/version/'Roslyn/bincore/csc.dll']
    core=player/'UnityEngine.CoreModule.dll'
    compile_cs(work,compiler,['/langversion:12','/nowarn:0436','/target:exe','/out:Record.dll'],
               [*sorted((pack/'ref/net8.0').glob('*.dll')),core],SOURCES+[HERE/'Record.cs'])
    shutil.copyfile(core,work/core.name)
    (work/'Record.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
        'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    call(['dotnet','Record.dll',RES],work)
    return policy
