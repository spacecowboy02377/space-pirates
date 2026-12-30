"""Run the existing Roslyn camera linker and math recorder on local .NET 8, no SDK restore."""
import json
import os
from pathlib import Path
import shutil
from xml.etree import ElementTree


def latest(base, suffix):
    return max((p for p in base.glob('8.*') if (p/suffix).is_file()),
               key=lambda p: tuple(map(int,p.name.split('.'))))


def capture(root, run):
    scripts = root/'Unity/Assets/Scripts'
    sea = root/'Tests/StaticSea'
    net = Path(shutil.which('dotnet')).parent
    sdk = latest(net/'sdk', 'Roslyn/bincore/csc.dll')
    roslyn = sdk/'Roslyn/bincore'
    refs = latest(net/'packs/Microsoft.NETCore.App.Ref', 'ref/net8.0/mscorlib.dll')/'ref/net8.0'
    data = Path(os.getenv('UnityData') or ElementTree.parse(
        root/'Tests/UnityCompile/References/Directory.Build.props').findtext('.//UnityData'))
    work = root/'cpu'
    work.mkdir()
    def compile_cs(name, sources, more, *opts):
        lines = ['/nologo','/nostdlib+','/warnaserror+','/optimize+','/langversion:9','/out:'+name+'.dll',*opts]
        lines += [f'/r:"{p}"' for p in sorted(refs.glob('*.dll'))+more] + [f'"{p}"' for p in sources]
        (work/'args.rsp').write_text('\n'.join(lines),encoding='utf-8-sig')
        run(work, 'dotnet', roslyn/'csc.dll', '/noconfig', '@args.rsp')
        config = {'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
        (work/(name+'.runtimeconfig.json')).write_text(json.dumps(config),encoding='utf8')
    tools = [roslyn/('Microsoft.CodeAnalysis'+part+'.dll') for part in ['', '.CSharp']]
    engine = data/'Managed/UnityEngine/UnityEngine.CoreModule.dll'
    for path in [*tools, engine]:
        shutil.copyfile(path, work/path.name)
    compile_cs('Link', [sea/'Link.cs'], tools)
    run(work, 'dotnet', 'Link.dll', scripts)
    paths = [*sorted(work.glob('*.cs')), *sorted((scripts/'Simulation').glob('*.cs')),
             *(p for p in sorted((scripts/'Session').glob('*.cs')) if p.name not in ('Direct.cs','SoloSlot.cs','VoyageFile.cs','Telemetry.cs')),
             scripts/'Client/GlobePose.cs', sea/'Boundary.cs', sea/'Bindings.cs', sea/'Lap.cs', root/'Tests/PolarWatch/Polar.cs']
    telemetry = scripts/'Session/Telemetry.cs'
    legacy = work/'NoSharedReference.cs'
    code = telemetry.read_text('utf-8-sig')
    assert code.count('r.rollReady=true;') == 1
    legacy.write_text(code.replace('r.rollReady=true;', 'r.rollReady=false;'), encoding='utf8')
    for source, name in [(legacy,'Negative'), (telemetry,'Current')]:
        compile_cs(name, paths+[source], [engine], '/nowarn:0436', '/main:Polar')
        extra = ['negative'] if name == 'Negative' else []
        samples = run(work, 'dotnet', name+'.dll', root/'Unity/Assets/Resources', *extra).stdout
        (work/'sights.json').rename(work/(name+'.json'))
    result = run(work, 'node', '--disable-warning=ExperimentalWarning', '--import', (sea/'offline.mjs').as_uri(),
                 root/'Tests/PolarWatch/measure.mjs', data=samples)
    report = json.loads(result.stdout)
    report['compiler'] = sdk.name
    report['runtime'] = (work/'runtime.txt').read_text(encoding='utf8')
    assert report['runtime'].startswith('8.') and report['three']=='174'
    report['managed'] = str(engine)
    return report
