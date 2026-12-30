"""Direct Roslyn/Mono check using existing managed references and isolated temporary files only."""
import importlib.util
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/SunMatch'
spec = importlib.util.spec_from_file_location('staticsea', HERE.parent/'StaticSea/check.py')
sea = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sea)
DATA = Path(sea.one(sea.read(sea.REFS/'References/Directory.Build.props'), r'>([^<>]+)</UnityData>'))
BUILT = sea.REFS / 'bin/Release/netstandard2.1'


def run(editor):
    managed = DATA / ('Managed/UnityEngine' if editor else
        'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Managed')
    for ref in (managed/'UnityEngine.CoreModule.dll', BUILT/'Unity.RenderPipelines.HighDefinition.Runtime.dll'):
        if not ref.exists():
            raise FileNotFoundError(f'Require existing managed reference: {ref}')
    refs = sorted((DATA/'NetStandard').rglob('*.dll')) + sorted(managed.glob('Unity*.dll')) + sorted(BUILT.glob('Unity*.dll'))
    sources = [HERE/'Probe.cs', HERE.parent/'Rendering/RuntimeContract.cs',
               sea.SCRIPTS/'Rendering/LightRig.cs', sea.SCRIPTS/'Rendering/Finish.cs']
    defines = 'UNITY_2022_3;UNITY_STANDALONE_WIN;UNITY_5_3_OR_NEWER;UNITY_STANDALONE;UNITY_64;ENABLE_MONO'
    if editor:
        defines += ';UNITY_EDITOR;UNITY_EDITOR_WIN'
        sources += [sea.EDITOR/'SurfaceImporter.cs', sea.EDITOR/'RenderAssets.cs']
    flags = ['/nologo','/nostdlib+','/target:exe','/langversion:9.0','/warnaserror+',f'/define:{defines}','/out:Probe.exe']
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work = Path(tmp)
        (work/'probe.rsp').write_text('\n'.join(flags + [f'/r:"{p}"' for p in refs] + [f'"{p}"' for p in sources]),
                                    encoding='utf-8-sig')
        env = dict(os.environ, TMP=tmp, TEMP=tmp, TMPDIR=tmp, DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_CLI_HOME=tmp, MONO_PATH=os.pathsep.join(map(str,(managed, BUILT))))
        subprocess.run([DATA/'NetCoreRuntime/dotnet.exe', DATA/'DotNetSdkRoslyn/csc.dll', '/noconfig', '@probe.rsp'],
                       cwd=work, env=env, check=True, timeout=45)
        # The unused legacy branch calls native Quaternion.Euler. Do not JIT-inline it into the managed branch.
        output = subprocess.check_output([DATA/'MonoBleedingEdge/bin/mono.exe','--optimize=-inline','Probe.exe'],
                                         cwd=work, env=env, text=True, timeout=15)
    values = {}
    for line in output.splitlines():
        if not line.startswith(('sun ', 'rim ', 'policy ')):
            raise RuntimeError('Unexpected Mono diagnostic: ' + output[:420])
        key, *fields = line.split()
        values[key] = fields[0] if key == 'policy' else list(map(float, fields))
    return values


if __name__ == '__main__':
    print(sea.api(DATA))
    print('Editor', run(True))
    print('Standalone', run(False))
