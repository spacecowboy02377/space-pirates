"""Freeze game sources and run only isolated, CPU-side probes. No MSBuild/restore/site."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence/FarTearsFinal'
BASELINE = ROOT / 'Evidence/FarTears/checked'
SCRIPTS = Path('Unity/Assets/Scripts')
RES = ROOT / 'Unity/Assets/Resources'
DESIGNS = ('02', '05', '10', '24')


def inputs():
    yield from (ROOT / SCRIPTS / 'Simulation').glob('*.cs')
    for path in ['Art/FleetMesh.cs', 'Client/SailDamage.cs', 'Client/CanvasWind.cs', 'Client/CombatArt.cs', 'Client/Wreckage.cs']:
        yield ROOT / SCRIPTS / path
    yield from (ROOT / 'Playtest/src').glob('*.js')
    yield ROOT / 'Art/Anchors/fleet.json'
    yield ROOT / 'Tools/Heraldry/catalog.mjs'


def freeze(out):
    src = out / 'source'
    src.mkdir(parents=True, exist_ok=False)
    for f in inputs():
        dest = src / f.relative_to(ROOT)
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(f, dest)
    for f in inputs():
        if (src / f.relative_to(ROOT)).read_bytes() != f.read_bytes():
            raise RuntimeError(f'{f} changed mid-snapshot: retry with a fresh name')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def hashes(out, glbs):
    files = [p for p in (out / 'source').rglob('*') if p.is_file()]
    files.extend(p for p in HERE.iterdir() if p.suffix in {'.py', '.mjs', '.cs'})
    for code in DESIGNS:
        files.extend([RES / tier / (code + '.bytes') for tier in ('Fleet', 'FleetLOD')])
        files.extend([folder / (code + '.glb') for folder in glbs])
    return {f.relative_to(ROOT).as_posix(): digest(f) for f in sorted(files)}


def managed(out):
    # Direct Roslyn + installed .NET 8 targeting pack, never a shared build or restore.
    newest = subprocess.check_output(['dotnet', '--list-sdks'], text=True).splitlines()[-1]
    sdk, sdk_home = newest.rstrip(']').split(' [')
    csc = Path(sdk_home) / sdk / 'Roslyn/bincore/csc.dll'
    packs = Path(sdk_home).parent / 'packs/Microsoft.NETCore.App.Ref'
    assemblies = sorted(packs.glob('8.*/ref/net8.0'))[-1]
    config = {'runtimeOptions': {'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'},
                                 'tfm': 'net8.0'}}
    (out / 'Probe.runtimeconfig.json').write_text(json.dumps(config))
    source = out / 'source' / SCRIPTS
    # Compile the complete, unedited nested Craft class, not the unrelated
    # particle and deck presentation methods which follow it in CombatArt.
    combat = (source/'Client/CombatArt.cs').read_text(encoding='utf-8-sig')
    craft, boundary, _ = combat.partition('        GameObject droneTemplate;')
    if not boundary or craft.count('sealed class Craft : IDisposable') != 1:
        raise RuntimeError('Review the Craft source boundary before running this probe')
    (out/'Craft.cs').write_text(craft + '    }\n}\n', encoding='utf-8')
    # Witness retains the real cut history through changes of detail. No debris renderer needed.
    wreck = (source/'Client/Wreckage.cs').read_text(encoding='utf-8-sig')
    witness, boundary, _ = wreck.partition('        // Linear lookup:')
    if not boundary or witness.count('sealed class Witness {') != 1:
        raise RuntimeError('Review the Wreckage source boundary before running this probe')
    (out/'Witness.cs').write_text(witness + '    }\n}\n', encoding='utf-8')
    args = ['-nologo', '-noconfig', '-nostdlib', '-optimize+', '-deterministic+', '-out:Probe.dll',
            *['-r:' + str(p) for p in sorted(assemblies.glob('*.dll')) if p.name.startswith(('System.', 'netstandard.'))],
            *sorted((source / 'Simulation').glob('*.cs')), source / 'Art/FleetMesh.cs', source / 'Client/SailDamage.cs',
            source / 'Client/CanvasWind.cs', out / 'Craft.cs', out / 'Witness.cs', HERE / 'Handoff.cs',
            HERE / 'StaticScene.cs', HERE / 'Probe.cs']
    env = dict(os.environ, TMP=str(out), TEMP=str(out), TMPDIR=str(out), DOTNET_CLI_TELEMETRY_OPTOUT='1', FAR_RESOURCES=str(RES))
    subprocess.run(['dotnet', csc, *args], env=env, check=True, cwd=out)
    subprocess.run(['dotnet', 'Probe.dll'], env=env, check=True, cwd=out)


def capture(out, glbs):
    original = hashes(out, glbs)
    managed(out)
    subprocess.run(['node', HERE / 'web.mjs', out, *glbs], cwd=out, check=True)
    if original != hashes(out, glbs):
        raise RuntimeError('Source or mesh changed during capture')
    receipts = json.loads((out/'handoff.json').read_bytes())
    expected = json.loads((out/'hits.json').read_bytes())['tape']
    assert receipts['tested'] == {k:sum(t['design']==int(k) for t in expected) for k in DESIGNS}
    assert receipts == json.loads((out/'native-handoff.json').read_bytes())
    for p in (out/'Craft.cs',out/'Witness.cs',out/'Probe.dll'):
        original[p.relative_to(ROOT).as_posix()] = digest(p)
    original.update({p.relative_to(ROOT).as_posix():digest(p) for p in sorted(out.glob('*.json'))})
    (out / 'sha256.json').write_text(json.dumps(original, indent=2))
