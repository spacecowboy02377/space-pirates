"""Offline Unity selection art contract. Run with python -B Tests/HullImport/check.py."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PROJECT = ROOT / 'Unity'
ASSETS = PROJECT / 'Assets'
OUT = ROOT / 'Evidence/HullImport'
HULLS = ('02', '05', '10', '24')


def portraits():
    folder = ASSETS / 'Resources/HullPortraits'
    expected = {f'{code}.png' for code in HULLS}
    found = {p.name for p in folder.glob('*') if p.suffix != '.meta'}
    assert found == expected, f'HullPortraits missing/extra: {sorted(found ^ expected)}'
    # Unity merges all Resources directories and resolves extensionless keys case-insensitively.
    candidates = [p for p in ASSETS.rglob('*') if p.stem in HULLS and p.suffix.lower() != '.meta'
                  and p.parent.as_posix().casefold().endswith('/resources/hullportraits') and p.is_file()]
    result = {}
    for code in HULLS:
        path = folder / f'{code}.png'
        matches = [p for p in candidates if p.stem == code]
        assert matches == [path], f'Ambiguous HullPortraits/{code}: {matches}'
        source = ROOT / f'Art/HullPortraits/{code}-broadside.png'
        raw = path.read_bytes()
        assert raw == source.read_bytes(), f'Not a byte-for-byte copy of {source}'
        assert raw[24:26] == bytes([8, 6]), f'Not 8-bit RGBA: {path}'
        with Image.open(path) as im:
            assert im.format == 'PNG' and im.mode == 'RGBA' and im.size == (392, 284), path
            assert im.info.get('srgb') == 0, f'Missing sRGB chunk: {path}'
            counts = im.getchannel('A').histogram()
            partial = sum(counts[1:-1])
            assert counts[0] and partial and counts[-1], f'Lost transparency or antialiasing: {path}'
            bounds = im.getbbox()
            assert 0 < bounds[0] < bounds[2] < im.width and 0 < bounds[1] < bounds[3] < im.height, path
        hero = ASSETS / f'Resources/Cards/{code}.jpg'
        with Image.open(hero) as im:
            assert im.format == 'JPEG' and im.size == (850, 850), hero
            im.verify()
        result[f'HullPortraits/{code}'] = dict(
            source=source.relative_to(ROOT).as_posix(), bytes=len(raw), sha256=hashlib.sha256(raw).hexdigest(),
            transparent=counts[0], partial=partial, opaque=counts[-1], alphaBounds=bounds,
            heroSha256=hashlib.sha256(hero.read_bytes()).hexdigest())
    return result


def managed(work):
    # Installed APIs plus read-only package DLLs used by Finish/RenderAssets. No SDK build or restore.
    data = Path(os.environ.get('UnityData', 'C:/Program Files/Unity 2022.3.57f1/Editor/Data'))
    editor = data / 'Managed/UnityEngine'
    packages = ROOT / 'Tests/UnityCompile/bin/Release/netstandard2.1'
    importer = ASSETS / 'Editor/HullPortraitImporter.cs'
    assert importer.is_file(), f'Missing selection texture policy: {importer}'
    refs = sorted((data / 'NetStandard').rglob('*.dll')) + sorted(editor.glob('Unity*.dll')) + sorted(packages.glob('Unity*.dll'))
    sources = [HERE / 'Policy.cs', importer, ASSETS / 'Editor/SurfaceImporter.cs',
               ASSETS / 'Editor/RenderAssets.cs', ASSETS / 'Scripts/Rendering/Finish.cs']
    flags = ['/nologo', '/nostdlib+', '/target:exe', '/langversion:9.0', '/warnaserror+', '/out:Policy.exe',
             '/define:UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_2022_3;UNITY_STANDALONE_WIN;NET_STANDARD_2_1']
    (work / 'policy.rsp').write_text('\n'.join(flags + [f'/r:"{p}"' for p in refs] + [f'"{p}"' for p in sources]),
                                     encoding='utf-8-sig')
    env = dict(os.environ, TEMP=str(work), TMP=str(work), TMPDIR=str(work), DOTNET_CLI_HOME=str(work),
               DOTNET_CLI_TELEMETRY_OPTOUT='1', MONO_PATH=os.pathsep.join(map(str, (editor, packages))))
    subprocess.run([data / 'NetCoreRuntime/dotnet.exe', data / 'DotNetSdkRoslyn/csc.dll', '/noconfig', '@policy.rsp'],
                   cwd=work, env=env, check=True, timeout=60)
    return subprocess.check_output([data / 'MonoBleedingEdge/bin/mono.exe', '--optimize=-inline', 'Policy.exe', PROJECT],
                                   cwd=work, env=env, text=True, timeout=30).splitlines()


if __name__ == '__main__':
    files = portraits()
    print(f'OK {len(files)} exact 392x284 sRGB RGBA8 broadsides and intact JPEG heroes', flush=True)
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as directory:
        lines = managed(Path(directory))
    print(*lines, sep='\n')
    report = dict(scope='Offline PNG checks and Unity managed API/settings only; no Editor import or runtime load.',
                  textures=files, managed=lines)
    (OUT / 'report.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
