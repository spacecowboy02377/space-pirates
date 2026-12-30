"""Offline reproduction. No game install, restore, servers, editor, save path or mutable builds."""
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile
from hashlib import sha256
import argparse
import json
import os
import re
import subprocess as sp
import sys
from freeze import capture, OUT
from oracle import audit, require
from report import digest, manifest, publish, trace, verify

HERE = Path(__file__).resolve().parent
SCRIPTS = 'Unity/Assets/Scripts/'


def frozen(stem):
    with ZipFile(OUT / (stem + '.zip')) as z:
        manifest = json.loads(z.read('manifest.json'))
        data = {p: z.read(p) for p in manifest}
        if any(sha256(v).hexdigest() != manifest[p] for p, v in data.items()):
            raise RuntimeError('Archive hash mismatch')
    return data


def section(s, a, b, inclusive=False):
    i = s.index(a)
    return s[i:s.index(b, i + len(a)) + (len(b) if inclusive else 0)]


def once(s, old, new):
    if s.count(old) != 1:
        raise RuntimeError(f'Instrumentation seam changed: {old}')
    return s.replace(old, new)


def compile_game(inputs, tmp, env):
    def local(name, text):
        path = tmp / name
        path.write_text(text, encoding='utf-8')
        return path

    def text(p):
        return inputs[p].decode('utf-8-sig').replace('\r\n', '\n')

    listing = sp.check_output(['dotnet', '--list-sdks'], cwd=tmp, env=env, text=True)
    versions = re.findall(r'^(8\.\d+\.\d+) \[(.+?)\]', listing, re.M)
    if not versions:
        raise RuntimeError('Installed .NET 8 SDK required; no restore attempted')
    ver, root = versions[-1]
    sdk = Path(root) / ver
    packs = Path(root).parent / 'packs' / 'Microsoft.NETCore.App.Ref'
    ref = max(packs.glob('8.*'), key=lambda v: tuple(map(int, v.name.split('.')))) / 'ref' / 'net8.0'
    src = [local(Path(p).name, text(p)) for p in sorted(inputs) if p.startswith((SCRIPTS+'Session/', SCRIPTS+'Simulation/', SCRIPTS+'Network/')) or p in (SCRIPTS+'Client/Flight.cs','Playtest/Host/Bridge.cs')]
    # Reuse offline Unity/transport fixtures, retaining actual Flight.Update and HUD Sail/Tray.
    lab = text('Tests/RadioWatch/Lab.cs')
    src.append(local('Lab.cs', lab[:lab.index('    public class CanvasHud')] + lab[lab.index('    public class Soundings'):]))
    keys = section(text('Tests/HelmPause/Program.cs'), 'namespace Solar {', 'static class CheckHelm')
    src.append(local('Input.cs', 'using UnityEngine;\n'+keys))
    fixture = text('Tests/KeyParity/Surface.cs')
    fixture = 'using UnityEngine; namespace Solar {\n'+fixture[fixture.index('    public partial class CanvasHud'):]
    fixture = once(fixture, 'static void Text(params object[] args){}', '''public static readonly List<string> Lines=new();
        static void Text(params object[] args){ Lines.Add((string)args[0]); }''')
    fixture = once(fixture, 'Titles.Clear();', 'Titles.Clear();Lines.Clear();')
    src.append(local('Screen.cs', fixture))
    hud, tactical = [text(SCRIPTS+'Client/'+f+'.cs') for f in ('CanvasHud','TacticalDisplay')]
    src.append(local('Sail.cs','using UnityEngine; using static System.MathF; namespace Solar {partial class CanvasHud {\n'+
                     (section(hud,'readonly Signal[] lastSignals','        readonly Texture2D[] cards') if 'readonly Signal[] lastSignals' in hud else '')+
                     section(tactical,'static readonly string[] postKeys','        void Radar(')+
                     section(hud,'void Sail(){','        void Tag(')+
                     section(hud,'void Tray(Readout u){','GUI.EndScrollView();',True)+'\n}}}'))
    src.append(local('Usings.cs','\n'.join('global using System'+s+';' for s in ('','.Collections.Generic','.Linq','.Threading','.Threading.Tasks','.IO'))))
    src += sorted(HERE.glob('*.cs'))
    dll = tmp/'Light.dll'
    args = ['-nologo','-nostdlib+','-optimize+','-warnaserror+','-define:ENABLE_LEGACY_INPUT_MANAGER;DIRECT',f'-out:"{dll}"']
    args += [f'-r:"{p}"' for p in sorted(ref.glob('*.dll'))] + [f'"{p}"' for p in src]
    rsp = local('build.rsp', '\n'.join(args))
    local('Light.runtimeconfig.json',json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    local('hud.mjs',text('Playtest/src/hud.js'))
    sp.run(['dotnet', sdk/'Roslyn/bincore/csc.dll', '-noconfig', '@'+str(rsp)], cwd=tmp, env=env, check=True)
    return ver, dll


def replay(data):
    with TemporaryDirectory(prefix='private-',dir=OUT) as folder:
        tmp=Path(folder)
        env=dict(os.environ, TMP=folder,TEMP=folder,TMPDIR=folder,DOTNET_CLI_HOME=folder,DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_CLI_USE_MSBUILD_SERVER='0',DOTNET_PROCESSOR_COUNT='2')
        sdk,dll=compile_game(data,tmp,env)
        with (tmp/'frames.ndjson').open('wb') as stream:
            sp.run(['dotnet',dll],stdout=stream,env=env,cwd=tmp,check=True)
        result=sp.check_output(['node',HERE/'screen.mjs'],env=env,cwd=tmp)
        return dict(sdk=sdk,**json.loads(result))


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--current',action='store_true',help='freeze current workspace inputs in memory, never replace baseline')
    ap.add_argument('--verify',action='store_true',help='check stored evidence and verdicts only (not a passing-game assertion)')
    args=ap.parse_args()
    stem='current' if args.current else 'baseline'
    data=capture() if args.current else frozen('baseline')
    OUT.mkdir(exist_ok=True,parents=True)
    if not args.verify:
        files=manifest(data)
        hashes=[]
        for _ in range(2):
            result=audit(replay(data))
            result['files']=files
            hashes.append(digest(trace(result)))
        require(files==manifest(data),'harness changed during replay')
        publish(result,stem,hashes)
    result=verify(stem,data)
    print('Evidence verified:',stem,'| repeat ticks:',result['cadence'])
    print(json.dumps(result['summary']))
    print('Full trace and sample table:',OUT/(stem+'.tsv'))
    return int(not args.verify and result['summary']['failedChecks']>0)


if __name__=='__main__':
    try:
        sys.exit(main())
    except (ValueError, RuntimeError, sp.CalledProcessError, OSError, KeyError) as error:
        print('Harness error:',error,file=sys.stderr)
        sys.exit(2)
