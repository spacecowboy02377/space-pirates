"""Isolated Roslyn/Mono runs. No solution builds, restores, asset writes or native player."""
import json
import os
from pathlib import Path
import shutil
import subprocess
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
UNITY = ROOT/'Unity'
ASSETS = UNITY/'Assets'
EDITOR = ASSETS/'Editor'
SCRIPTS = ASSETS/'Scripts'
CLIENT = SCRIPTS/'Client'
RESOURCES = ASSETS/'Resources'
REFS = ROOT/'Tests/UnityCompile'
BUILT = REFS/'bin/Release/netstandard2.1'
DATA = Path(os.environ.get('UnityData') or ElementTree.parse(REFS/'References/Directory.Build.props').findtext('.//UnityData'))
CSC = DATA/'DotNetSdkRoslyn'
CORE = DATA/'NetCoreRuntime'
ENGINE = DATA/'Managed/UnityEngine'
PLAYER = DATA/'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Managed'


def run(work, *args, **env):
    settings = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_HOME=str(work),
                    DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_PROCESSOR_COUNT='2', DOTNET_EnableDiagnostics='0',
                    DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', **env)
    proc = subprocess.run(args, cwd=work, env=settings, timeout=90, capture_output=True, text=True, encoding='utf8', errors='replace')
    if proc.returncode or proc.stderr:
        raise RuntimeError(f'{args[0]}: {proc.returncode}\n{proc.stdout[:4500]}\n{proc.stderr[:2500]}')
    return proc.stdout


def compile_cs(work, name, sources, refs, *options):
    args = ['/nologo', '/nostdlib+', '/langversion:9', '/warnaserror+', '/optimize+', '/out:'+name, *options]
    rsp = work/'args.rsp'
    rsp.write_text('\n'.join(args + [f'/r:"{p}"' for p in refs] + [f'"{p}"' for p in sources]), encoding='utf-8-sig')
    run(work, CORE/'dotnet.exe', CSC/'csc.dll', '/noconfig', '@args.rsp')


def api_probe(work, editor):
    modules = ENGINE if editor else PLAYER
    refs = [*sorted((DATA/'NetStandard').rglob('*.dll')), *sorted(modules.glob('Unity*.dll')), *sorted(BUILT.glob('Unity*.dll'))]
    sources = [HERE/'Api.cs', HERE.parent/'Rendering/RuntimeContract.cs', SCRIPTS/'Rendering/LightRig.cs',
               SCRIPTS/'Rendering/Finish.cs', CLIENT/'GlobePose.cs', SCRIPTS/'Simulation/Space.cs']
    defines = 'UNITY_2022_3;UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_64;ENABLE_MONO'
    if editor:
        defines += ';UNITY_EDITOR;UNITY_EDITOR_WIN'
        sources += [EDITOR/'SurfaceImporter.cs', EDITOR/'RenderAssets.cs', HERE.parent/'Rendering/ImportContract.cs']
    compile_cs(work, 'api.exe', sources, refs, '/main:Api', '/define:'+defines)
    # The false branch calls native Euler. Keep it out of the Mono managed JIT path.
    lines = run(work, DATA/'MonoBleedingEdge/bin/mono.exe', '--optimize=-inline', 'api.exe', UNITY,
                MONO_PATH=os.pathsep.join(map(str,(modules,BUILT)))).splitlines()
    vectors, checks = {}, []
    for row in lines:
        if row.strip().startswith('OK '):
            checks.append(row.strip())
        else:
            key, x, y, z = row.split()
            vectors[key] = [float(x),float(y),float(z)]
    return vectors, checks


def session_sources():
    # Keep the real Readout writers, including readiness, watch-axis selection and local aim.
    return [p for p in sorted((SCRIPTS/'Session').glob('*.cs'))
            if p.name not in ('Direct.cs','SoloSlot.cs','VoyageFile.cs')]


def capture(work, panorama, pole_sweep=False):
    editor, policy = api_probe(work, True)
    player, _ = api_probe(work, False)
    if not editor or editor != player:
        raise ValueError('Editor and standalone managed axes disagree')
    # The linker selects methods structurally; only its output and the native call sinks use .NET Core.
    runtime, = (CORE/'shared/Microsoft.NETCore.App').glob('6.*')
    core_refs = sorted(runtime.glob('*.dll'))
    core_refs = [x for x in core_refs if not x.name.endswith('.Native.dll') and
                 x.name.startswith(('System.', 'Microsoft.CSharp', 'netstandard', 'mscorlib'))]
    roslyn = [CSC/f'Microsoft.CodeAnalysis{suffix}.dll' for suffix in ('','.CSharp')]
    for ref in roslyn:
        shutil.copyfile(ref, work/ref.name)
    compile_cs(work, 'Link.dll', [HERE/'Link.cs'], core_refs+roslyn)
    def execute(name,*args):
        return run(work,CORE/'dotnet.exe','exec','--runtimeconfig',CSC/'csc.runtimeconfig.json',name,*args)
    execute('Link.dll',SCRIPTS)
    engine = ENGINE/'UnityEngine.CoreModule.dll'
    shutil.copyfile(engine,work/engine.name)
    sources = [HERE/'Lap.cs', HERE/'Bindings.cs', HERE/'Boundary.cs', CLIENT/'GlobePose.cs',
               *sorted((SCRIPTS/'Simulation').glob('*.cs')), *session_sources(), *sorted(work.glob('*.cs'))]
    # Codec needs the JsonUtility reference to compile; no transport or native serialization runs.
    compile_cs(work,'Lap.dll',sources,core_refs+[engine,ENGINE/'UnityEngine.JSONSerializeModule.dll'],
               '/nowarn:0436','/define:UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN')
    # Recreate the three possible Resources sets in an isolated tree. Never rename real sky files.
    cubes = work/'cubes'
    (cubes/'Surface').mkdir(parents=True)
    def stage(*args):
        return json.loads(execute('Lap.dll',RESOURCES,cubes,*args))
    empty = stage()['rig']
    shutil.copyfile(RESOURCES/'Surface/Sky.hdr',cubes/'Surface/Sky.hdr')
    fallback = stage()['rig']
    shutil.copyfile(panorama,cubes/'Surface/SkyFlight.hdr')
    record = stage('pole-sweep' if pole_sweep else 'lap')
    record.update(fallback=fallback, empty=empty, managed={'editor':editor,'standalone':player,'checks':policy})
    return record
