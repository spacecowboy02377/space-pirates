"""Offline type check against real Unity 2022.3 + HDRP package source. Never starts Unity."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PROJECT = ROOT / 'Unity'
ASSETS = PROJECT / 'Assets'
TESTS = ROOT / 'Tests/Rendering'
VERSION = '14.0.11'
HDRP = 'com.unity.render-pipelines.high-definition'
EDITOR = Path('C:/Program Files/Unity 2022.3.57f1/Editor')


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def check_package(editor):
    """Validate string-only asset references and ShaderLab properties that C# cannot type-check."""
    packages = editor / 'Data/Resources/PackageManager/BuiltInPackages'
    hd = packages / HDRP
    for pkg in (hd, packages / 'com.unity.render-pipelines.core', packages / (HDRP + '-config')):
        if read_json(pkg / 'package.json')['version'] != VERSION:
            raise ValueError(f'Expected {VERSION}: {pkg}')
    if read_json(PROJECT / 'Packages/manifest.json')['dependencies'].get(HDRP) != VERSION:
        raise ValueError(f'Expected {HDRP} {VERSION} in manifest.json')
    assets = (ASSETS / 'Editor/RenderAssets.cs').read_text(encoding='utf-8-sig')
    paths = set(re.findall(r'"((?:Runtime|Editor)/[^"\n]+\.(?:shader|asset))"', assets))
    for path in paths:
        if not (hd / path).is_file():
            raise ValueError(f'Unknown HDRP package asset: {path}')
    globals_source = (hd / 'Runtime/RenderPipeline/HDRenderPipelineGlobalSettings.cs').read_text(encoding='utf-8-sig')
    for name in set(re.findall(r'"(m_\w+)"', assets)):
        if not re.search(rf'\b{name}\s*;', globals_source):
            raise ValueError(f'Unknown HDRP global setting: {name}')
    lit = (hd / 'Runtime/Material/Lit/Lit.shader').read_text(encoding='utf-8-sig')
    unlit = (hd / 'Runtime/Material/Unlit/Unlit.shader').read_text(encoding='utf-8-sig')
    material = (ASSETS / 'Scripts/Rendering/Finish.cs').read_text(encoding='utf-8-sig')
    painted = (ASSETS / 'Scripts/Art/FleetMesh.cs').read_text(encoding='utf-8-sig')
    props = set(re.findall(r'\.Set(?:Color|Float|Texture)\("(_\w+)"', material + assets + painted))
    for shader, required in [(lit, props), (unlit, {'_SurfaceType', '_EmissiveColorMap'})]:
        for prop in required:
            if not re.search(rf'\b{prop}\s*\(', shader):
                raise ValueError(f'Unknown property {prop} in {shader.splitlines()[0]}')
    print(f'OK HDRP {VERSION}: {len(paths)} package assets and {len(props)} Lit properties', flush=True)


def dependency(name, cache):
    local = PROJECT / 'Library/PackageCache'
    version = read_json(PROJECT / 'Packages/manifest.json')['dependencies'][name]
    for directory in [local, cache]:
        for candidate in directory.glob(name + '@*'):
            manifest = candidate / 'package.json'
            if manifest.is_file() and read_json(manifest)['version'] == version:
                return candidate
    raise ValueError(f'Missing {name}@{version} in {local} and {cache}. Point --cache at the Unity package cache.')


def compile_check(editor, cache, work, editor_mode, full_project):
    data = editor / 'Data'
    packages = data / 'Resources/PackageManager/BuiltInPackages'
    hd = packages / HDRP
    core = packages / 'com.unity.render-pipelines.core'
    burst = dependency('com.unity.burst', cache)
    math = dependency('com.unity.mathematics', cache)
    managed = data / ('Managed/UnityEngine' if editor_mode else
        'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Managed')
    if not (managed / 'UnityEngine.CoreModule.dll').is_file():
        raise FileNotFoundError(f'Unity managed reference assemblies missing: {managed}')
    refs = sorted((data / 'NetStandard').rglob('*.dll')) + sorted(managed.glob('UnityEngine*.dll'))
    flags = ['UNITY_2022_3', 'UNITY_STANDALONE_WIN', 'UNITY_STANDALONE', 'UNITY_64', 'ENABLE_MONO',
             'ENABLE_UNITY_COLLECTIONS_CHECKS', 'UNITY_2022_3_OR_NEWER', 'UNITY_2022_2_OR_NEWER',
             'UNITY_2022_1_OR_NEWER', 'UNITY_2021_3_OR_NEWER', 'UNITY_2021_2_OR_NEWER',
             'UNITY_2021_1_OR_NEWER', 'UNITY_2020_3_OR_NEWER', 'UNITY_2020_2_OR_NEWER',
             'UNITY_2020_1_OR_NEWER', 'UNITY_2019_4_OR_NEWER', 'UNITY_2019_3_OR_NEWER',
             'UNITY_2019_2_OR_NEWER', 'UNITY_2019_1_OR_NEWER', 'UNITY_2018_3_OR_NEWER',
             'UNITY_2018_2_OR_NEWER', 'UNITY_2018_1_OR_NEWER', 'UNITY_2017_2_OR_NEWER',
             'UNITY_2017_1_OR_NEWER', 'UNITY_5_3_OR_NEWER', 'NET_STANDARD_2_1']
    if editor_mode:
        refs.extend(sorted(managed.glob('UnityEditor*.dll')))
        flags += ['UNITY_EDITOR_WIN', 'UNITY_EDITOR']
    refs.append(burst / 'Unity.Burst.Unsafe.dll')
    print(f"{work.name}: HDRP {VERSION}, {burst.name}, {math.name}", flush=True)
    work.mkdir()

    def compile_assembly(name, files, defines=(), package=False, run=False):
        files = sorted(files)
        if not files:
            raise ValueError(f'No sources for {name}')
        result = work / (name + ('.exe' if run else '.dll'))
        args = ['/nologo', '/target:exe' if run else '/target:library', '/nostdlib+', '/langversion:9.0',
                '/define:' + ';'.join(flags + list(defines)), f'/out:"{result}"']
        args += ['/unsafe+', '/warn:0'] if package else ['/warnaserror+']
        args += [f'/reference:"{f}"' for f in refs]
        args += [f'"{f}"' for f in files]
        rsp = work / (name + '.rsp')
        rsp.write_text('\n'.join(args), encoding='utf-8-sig')
        cmd = [data / 'NetCoreRuntime/dotnet.exe', data / 'DotNetSdkRoslyn/csc.dll', '/noconfig', '@' + str(rsp)]
        env = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_TELEMETRY_OPTOUT='1')
        subprocess.run(cmd, cwd=work, env=env, check=True)
        if run:
            # Run only the pure managed settings contract. No editor process, native engine
            # objects, asset imports or user profiles are involved.
            env['MONO_PATH'] = str(managed)
            subprocess.run([data / 'MonoBleedingEdge/bin/mono.exe', result, PROJECT], cwd=work, env=env, check=True)
        else:
            refs.append(result)
        print(f'  OK {name} ({len(files)} sources)', flush=True)

    def package_dll(folder, defines=()):
        definition = next(folder.glob('*.asmdef'))
        compile_assembly(read_json(definition)['name'], folder.rglob('*.cs'), defines, package=True)

    package_dll(math / 'Unity.Mathematics')
    package_dll(burst / 'Runtime')
    package_dll(packages / 'com.unity.ugui/Runtime', ['PACKAGE_PHYSICS', 'PACKAGE_ANIMATION', 'PACKAGE_UITOOLKIT'])
    package_dll(core / 'Runtime')
    package_dll(packages / (HDRP + '-config') / 'Runtime')
    vfx = packages / 'com.unity.visualeffectgraph'
    compile_assembly('Unity.VisualEffectGraph.Runtime', (vfx / 'Runtime').rglob('*.cs'),
                ['VFX_HAS_UI', 'VFX_HAS_PHYSICS', 'VFX_HAS_TERRAINMODULE', 'VFX_HAS_AUDIO'], package=True)
    package_dll(hd / 'Runtime', ['HDRP_1_OR_NEWER', 'ENABLE_MATHEMATICS_1_2_1', 'ENABLE_BURST_1_5_0_OR_NEWER',
                                 'REFLECTION_PROBE_UPDATE_CACHED_DATA_AVAILABLE'])
    sources = ASSETS / ('Scripts' if full_project else 'Scripts/Rendering')
    compile_assembly('Assembly-CSharp' if full_project else 'Solar.Rendering', sources.rglob('*.cs'))
    compile_assembly('RuntimeContract', [TESTS / 'RuntimeContract.cs'])
    if editor_mode:
        editor_files = list((ASSETS / 'Editor').rglob('*.cs'))
        if editor_files:
            compile_assembly('ImportContract', editor_files + [TESTS / 'ImportContract.cs'], run=True)
            compile_assembly('Solar.Editor', editor_files)
        compile_assembly('EditorContract', [TESTS / 'EditorContract.cs'])
    if full_project:
        compile_assembly('FlightContract', [TESTS / 'FlightContract.cs'])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--editor', type=Path, default=EDITOR, help='Unity Editor directory (not the executable)')
    parser.add_argument('--cache', type=Path, default=Path(os.environ.get('LOCALAPPDATA', '')) / 'Unity/cache/packages/packages.unity.com')
    parser.add_argument('--mode', choices=['editor', 'player', 'both'], default='both')
    parser.add_argument('--project', action='store_true', help='Also type check all current client scripts and the Flight component')
    args = parser.parse_args()
    check_package(args.editor.resolve())
    with tempfile.TemporaryDirectory(prefix='.verify-', dir=HERE) as temp:
        for mode in ('player', 'editor'):
            if args.mode in (mode, 'both'):
                compile_check(args.editor.resolve(), args.cache.resolve(), Path(temp) / mode, mode == 'editor', args.project)


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(f'FAILED: {error}')
