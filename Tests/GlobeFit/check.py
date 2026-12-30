"""CPU probes only. From the project root: python -B Tests/GlobeFit/check.py"""
import json
import os
from pathlib import Path
import subprocess
import tempfile
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/GlobeFit'
SCRIPTS = ROOT / 'Unity/Assets/Scripts'
CLIENT = SCRIPTS / 'Client'
PROPS = ROOT / 'Tests/UnityCompile/References/Directory.Build.props'


def managed(work, env):
    # Compile the actual Globe array loop, stopping before the native Mesh constructor.
    kit = (CLIENT / 'StageKit.cs').read_text(encoding='utf-8-sig')
    loop = kit.split('public Mesh Globe(int n,bool rough=false){', 1)[1].split('var m=Keep(', 1)[0]
    (work / 'MeshData.cs').write_text('''using UnityEngine;
static class MeshData {
    public static (Vector3[], Vector2[]) Arrays(int n) {
        const bool rough=false; // Compile out the unrelated native rock-noise branch.
''' + loop + '''return (vertices, uv);
    }
}''', encoding='utf-8')
    data = Path(os.environ.get('UnityData') or ElementTree.parse(PROPS).findtext('.//UnityData'))
    api = data / 'Managed/UnityEngine'
    refs = [*sorted((data / 'NetStandard').rglob('*.dll')), api / 'UnityEngine.CoreModule.dll']
    sources = [HERE / 'Probe.cs', work / 'MeshData.cs', SCRIPTS / 'Simulation/Space.cs', CLIENT / 'GlobePose.cs']
    args = ['/nologo', '/nostdlib+', '/target:exe', '/langversion:9.0', '/warnaserror+', '/out:Probe.exe']
    (work / 'probe.rsp').write_text('\n'.join(args + [f'/r:"{f}"' for f in refs] + [f'"{f}"' for f in sources]), encoding='utf-8-sig')
    env.update(MONO_PATH=str(api), DOTNET_CLI_HOME=str(work), DOTNET_CLI_TELEMETRY_OPTOUT='1')
    subprocess.run([data / 'NetCoreRuntime/dotnet.exe', data / 'DotNetSdkRoslyn/csc.dll', '/noconfig', '@probe.rsp'],
                   cwd=work, env=env, check=True, timeout=40)
    subprocess.run([data / 'MonoBleedingEdge/bin/mono.exe', 'Probe.exe'], cwd=work, env=env, check=True, timeout=20)


def main():
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as temp:
        work = Path(temp)
        env = dict(os.environ, TEMP=temp, TMP=temp, TMPDIR=temp)
        managed(work, env)
        subprocess.run(['node', HERE / 'fit.mjs', work], cwd=ROOT, env=env, check=True, timeout=45)
        report = json.loads((work / 'fit.json').read_text(encoding='utf-8'))
        (OUT / 'report.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
        print(json.dumps(report, indent=2))


if __name__ == '__main__':
    main()
