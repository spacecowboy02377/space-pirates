"""Offline native delivery audit. Only write to this probe's private Evidence directory."""
import argparse
from collections import defaultdict
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/NativeOptics'
OPTICS = HERE.parent / 'OpticsPolicy'
sys.path[:0] = [str(HERE.parent / 'StaticSea'), str(ROOT / 'Tools/Rendering')]
import managed as cs
import verify

DATA = cs.DATA
BUILT = ROOT / 'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
ASSET = cs.EDITOR / 'RenderAssets.cs'
TEMPLATE = DATA / 'Resources/PackageManager/ProjectTemplates/com.unity.template.3d-8.1.3.tgz'
DIFF = OUT / 'required-materials.diff'


def presets():
    with tarfile.open(TEMPLATE, 'r:gz') as f:
        text = f.extractfile('package/ProjectData~/ProjectSettings/QualitySettings.asset').read().decode('utf-8-sig')
    rows = []
    for block in re.split(r'^    name: ', text, flags=re.M)[1:]:
        values = [re.search(r'^    '+key+r': (\d+)$', block, re.M)[1]
                  for key in ('antiAliasing','shadows','shadowmaskMode')]
        rows.append([block.splitlines()[0], *values])
    if len(rows) != 6 or len(set(r[0] for r in rows)) != len(rows):
        raise ValueError('unexpected installed Unity 3D fixture')
    return rows


def catalog():
    # Discover the complete generated set and the direct Resources dependencies independently.
    generated = re.findall(r'\bSaveMaterial\("(\w+)"', ASSET.read_text(encoding='utf-8-sig'))
    consumers = defaultdict(list)
    for f in sorted(cs.SCRIPTS.rglob('*.cs')):
        for n, row in enumerate(f.read_text(encoding='utf-8-sig').splitlines(), 1):
            for key in re.findall(r'Resources\.Load<Material>\("(SolarRendering/\w+)"\)', row):
                consumers[key].append(f'{f.relative_to(cs.SCRIPTS).as_posix()}:{n}')
    if not consumers or len(generated) != len(set(generated)):
        raise ValueError('missing consumer or duplicate catalog entries')
    return generated, dict(consumers)


def private_env(work, *modules):
    return dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_HOME=str(work),
                DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_PROCESSOR_COUNT='2', DOTNET_EnableDiagnostics='0',
                DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', MONO_PATH=os.pathsep.join(map(str,modules)))


def installation(work, source, built=BUILT):
    levels=presets()
    templates, consumers=catalog()
    (work/'levels.csv').write_text(''.join(','.join(row)+'\n' for row in levels),encoding='utf-8')
    (work/'templates').write_text('\n'.join(templates),encoding='utf-8')
    (work/'consumer-keys').write_text('\n'.join(sorted(consumers)),encoding='utf-8')
    sources=[HERE/'Installation.cs', OPTICS/'Managed.cs',source,cs.EDITOR/'SurfaceImporter.cs',cs.SCRIPTS/'Rendering/Finish.cs']
    refs=[*sorted((DATA/'NetStandard').rglob('*.dll')),*sorted(cs.ENGINE.glob('Unity*.dll')),*sorted(built.glob('Unity*.dll'))]
    cs.compile_cs(work,'Installation.exe',sources,refs,'/target:exe','/define:UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_2022_3;UNITY_STANDALONE_WIN;UNITY_5_3_OR_NEWER')
    result=subprocess.run([DATA/'MonoBleedingEdge/bin/mono-sgen.exe','--optimize=-inline','Installation.exe','levels.csv','templates','consumer-keys'],
                          cwd=work,env=private_env(work,cs.ENGINE,built),capture_output=True,text=True,timeout=45)
    print(result.stdout,end='',flush=True)
    if result.returncode not in (0,1) or result.stderr or 'cant resolve internal call' in result.stdout:
        raise RuntimeError(f'Installation.exe: {result.returncode}\n{result.stderr}')
    if result.stdout.count('LEVEL,')!=len(levels) or result.stdout.count(' -> Installed=')!=len(consumers):
        raise RuntimeError('incomplete readiness probe')
    return result.returncode,dict(rows=result.stdout.splitlines(),templates=templates,directLoads=consumers)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--candidate',action='store_true')
    args=parser.parse_args()
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='run-',dir=OUT) as tmp:
        work=Path(tmp)
        source=ASSET
        if args.candidate:
            source=work/ASSET.relative_to(ROOT)
            source.parent.mkdir(parents=True)
            shutil.copyfile(ASSET,source)
            subprocess.run(['git','apply','--check',DIFF],cwd=work,check=True)
            subprocess.run(['git','apply',DIFF],cwd=work,check=True)
        code, report=installation(work,source)
        report.update(sourceSHA256=hashlib.sha256(ASSET.read_bytes()).hexdigest(),testedSHA256=hashlib.sha256(source.read_bytes()).hexdigest(),
                      scope='Standalone Mono readiness predicate; template quality fixture, synthetic AssetDatabase and registration. No native Editor or player.')
        dest=OUT/('green.json' if args.candidate else 'red.json')
        dest.write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
        return code


if __name__=='__main__':
    sys.exit(main())
