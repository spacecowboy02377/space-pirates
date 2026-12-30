"""Narrow Roslyn/Mono contracts. No Unity process, package build or writes to Assets."""
import json
import os
from pathlib import Path
import sys
import tempfile
from collections import Counter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/SkyGate'
CONTRACTS = HERE.parent / 'Rendering'
SKY_IMPORT = HERE.parent / 'SkyImport'
sys.path.insert(0, str(HERE.parent / 'StaticSea'))
import managed as cs


def between(text, start, end):
    i = text.index(start)
    return text[i:text.index(end, i)]


def linked(work):
    # Keep the real expressions and check order. Only replace native scene/texture/transform I/O.
    rig = (cs.SCRIPTS / 'Rendering/LightRig.cs').read_text(encoding='utf-8-sig')
    checks = (cs.EDITOR / 'RenderChecks.cs').read_text(encoding='utf-8-sig')
    boundary = (SKY_IMPORT / 'Rig.cs').read_text(encoding='utf-8-sig')
    header = rig[:rig.index('namespace Solar')]
    methods = [between(rig, 'const float DaylightEV', 'static int quality'),
               between(rig, 'static bool ConfigureSky(', 'static void ConfigureLighting('),
               between(rig, 'static void ConfigurePost(', '/// <summary>')]
    parts = [header, 'using UnityEditor.Build; using Q = UnityEngine.Quaternion;',
             'namespace Solar { static partial class Gate {',
             between(boundary, 'static class Quaternion', 'static void Pick('), *methods,
             between(rig, 'static void ConfigureLighting(', 'sun.EnableShadows('), '}',
             between(checks, 'static void Require(', 'internal static void Run('),
             between(checks, 'static void CheckSkyAndPost(', 'static void CheckTier('),
             'static void Validate(VolumeStack stack) {',
             between(checks, 'var baseline = Resources.Load<Cubemap>', 'var tint ='),
             between(checks, 'CheckSkyAndPost(stack, sun);', 'bool effects = tier > 0;'),
             '} } }']
    path = work / 'Linked.cs'
    path.write_text('\n'.join(parts), encoding='utf-8-sig')
    probe = work / 'ImportRig.cs'
    probe.write_text('\n'.join([header, 'namespace Solar { static partial class Probe {', *methods, '}}']),
                     encoding='utf-8-sig')
    return path, probe


def test(work):
    refs = [*sorted((cs.DATA / 'NetStandard').rglob('*.dll')), *sorted(cs.ENGINE.glob('Unity*.dll')),
            *sorted(cs.BUILT.glob('Unity*.dll'))]
    defines = '/define:UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_2022_3;UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_64;ENABLE_MONO'

    def compile(name, sources, dependencies=()):
        cs.compile_cs(work, name, sources, refs + [work / dll for dll in dependencies], defines,
                      '/target:library' if name.endswith('.dll') else '/target:exe')

    def execute(name):
        text = cs.run(work, cs.DATA / 'MonoBleedingEdge/bin/mono.exe', '--optimize=-inline', name, cs.UNITY,
                      MONO_PATH=os.pathsep.join(map(str, (cs.ENGINE, cs.BUILT))))
        print(text, end='', flush=True)
        return text.splitlines()

    # Keep the runtime/editor assembly boundary: LightAxes is internal to the runtime.
    runtime = ['Solar.Rendering.dll']
    editor = sorted(cs.EDITOR.rglob('*.cs'))
    compile(runtime[0], sorted((cs.SCRIPTS / 'Rendering').glob('*.cs')))
    compile('RuntimeContract.dll', [CONTRACTS / 'RuntimeContract.cs'], runtime)
    compile('Solar.Editor.dll', editor, runtime)
    compile('EditorContract.dll', [CONTRACTS / 'EditorContract.cs'], runtime + ['Solar.Editor.dll'])
    compile('ImportContract.exe', editor + [CONTRACTS / 'ImportContract.cs'], runtime)
    imports = execute('ImportContract.exe')
    gate, probe = linked(work)
    compile('Gate.exe', [HERE / 'Gate.cs', gate, cs.EDITOR / 'SurfaceImporter.cs',
                         cs.EDITOR / 'RenderAssets.cs'], runtime)
    rows = execute('Gate.exe')
    passed = [r for r in rows if r.startswith('PASS ')]
    rejected = [r for r in rows if r.startswith('REJECT ')]
    if len(passed) != 2 or not rejected or len(set(passed + rejected)) != len(rows):
        raise RuntimeError('Unexpected managed gate output')
    # The extra importer fixture tests a staged file. It is never part of the 23-file minimum.
    staged = None
    if (cs.RESOURCES / 'Surface/SkyFlight.hdr').is_file():
        compile('Staged.exe', [SKY_IMPORT / 'Import.cs', SKY_IMPORT / 'Rig.cs', probe,
                               cs.EDITOR / 'SurfaceImporter.cs'], runtime)
        staged = execute('Staged.exe')
    print(f'PASS {len(passed)} selections, {len(rejected)} rejected controls; Evidence/SkyGate/report.json')
    return dict(method='Isolated Roslyn and Mono, recorded native calls. No Unity import or rendering.',
                compiled=['RuntimeContract', 'EditorContract'], imports=imports, selections=passed,
                rejectionCounts=Counter(r.split()[1] for r in rejected), rejections=rejected, stagedImport=staged)


if __name__ == '__main__':
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as directory:
        result = test(Path(directory))
    (OUT / 'report.json').write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
