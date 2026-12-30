"""Compile legacy CPU tests privately; no writes to their sources or baseline captures."""
import difflib
import json
import os
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
import zipfile
from check import ROOT, OUT, SRC, native, save, wiring, check_baseline

FAR = ROOT / 'Evidence/FarTearsFinal/final'
TEST = ROOT / 'Tests'
INIT = '''    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {}
    }
'''
# These geometry-only recorders never reset the subsystem. A release of a
# template during a successful load is an error, never a silent no-op.
DESTROY = 'public static void Destroy(Object item) => throw new InvalidOperationException("Unexpected template release");'
CHANGES = {
    'Art/Harbor/Testing/LoaderCheck.cs': ('    public class Asset {',
        '    public static class Object { '+DESTROY.replace('Object item','Asset item')+' }\n    public class Asset {'),
    'Tests/StallSigns/Contract.cs': ('public class Object { public string name;',
        'public class Object { '+DESTROY+' public string name;'),
    'Tests/FarTears/StaticScene.cs': ('    public class Object {',
        INIT + '    public class Object {\n        '+DESTROY),
}


def run(work):
    check_baseline()
    sdk, home = native.run(['--list-sdks'],work).splitlines()[-1].rstrip(']').split(' [')
    csc = Path(home) / sdk / 'Roslyn/bincore/csc.dll'
    packs = Path(home).parent / 'packs/Microsoft.NETCore.App.Ref'
    refs = max(packs.glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.')))) / 'ref/net8.0'
    config = {'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
    receipts = {}
    def trial(name, sources, args=(), extra=(), cwd=work):
        exe = work / (name+'.dll')
        native.run([csc, '-nologo', '-noconfig', '-nostdlib+', '-langversion:12', '-warnaserror+',
                    '-optimize+', '-out:'+str(exe), *['-r:'+str(r) for r in refs.glob('*.dll')], *extra, *sources],work)
        exe.with_suffix('.runtimeconfig.json').write_text(json.dumps(config))
        receipts[name] = native.run([exe,*args],cwd).strip().splitlines()
        print(name, receipts[name],flush=True)

    delta = []
    for file,(a,b) in CHANGES.items():
        old = (ROOT/file).read_text(encoding='utf-8-sig')
        assert old.count(a)==1, file
        modified = old.replace(a,b)
        delta.extend(difflib.unified_diff(old.splitlines(True),modified.splitlines(True),'a/'+file,'b/'+file,n=2))
        (work / Path(file).name).write_text(modified,encoding='utf-8')
    (OUT/'test-boundaries.diff').write_bytes(''.join(delta).encode())
    fleet = SRC / 'Art/FleetMesh.cs'
    harbor = SRC / 'Art/Harbor.cs'
    # The shipyard double now implements the reset boundary itself.
    shipyard = [fleet,ROOT/'Art/Shipyard/Tests/LoaderContract.cs']
    trial('Shipyard',shipyard,cwd=ROOT)
    trial('LOD',[*shipyard,TEST/'LodLoad/Contract.cs'],extra=['-main:LodLoad'],cwd=ROOT)
    data = ROOT/'Unity/Assets/Resources/Harbor'
    dest = work / data.relative_to(ROOT)
    dest.mkdir(parents=True)
    for f in data.glob('*.bytes'): shutil.copyfile(f,dest/f.name)
    sub = work/'Art/Harbor'
    sub.mkdir(parents=True)
    trial('Harbor',[harbor,work/'LoaderCheck.cs'],['Captain','Crew','Officer','Port','Market'],cwd=sub)
    trial('Signs',[SRC/'Art/StallSigns.cs',work/'Contract.cs'],['signs.bin'])
    receipts['signsSha256'] = native.sha(work/'signs.bin')
    shutil.copyfile(native.CORE,work/native.CORE.name)
    with zipfile.ZipFile(OUT/'before.zip') as z:
        sim = sorted(work/Path(k).name for k in z.namelist() if k.startswith('Simulation/'))
        for dest in sim: dest.write_bytes(z.read('Simulation/'+dest.name))
        (work/'Codec.cs').write_bytes(z.read('Session/Codec.cs'))
    trial('Livery',[*sim,harbor,SRC/'Art/Livery.cs',TEST/'Livery/SceneRecorder.cs',TEST/'Livery/Lifecycle.cs'],
          extra=['-r:engine='+str(native.CORE)])
    trial('Berth',[*sim,work/'Codec.cs',SRC/'Rendering/Finish.cs',SRC/'Client/Berth.cs',TEST/'Berth/Trial.cs'],
          [work],extra=['-r:'+str(d) for d in native.LIBS.glob('Unity*.dll')])
    receipts['berthSha256'] = native.sha(work/'geometry.bin')
    # Use the original FarTears simulation to replay the exact same commands.
    # Compile both updated production loaders and the integrated nested Craft.
    old = json.loads((FAR/'sha256.json').read_bytes())
    sim = sorted((FAR/'source/Unity/Assets/Scripts/Simulation').glob('*.cs'))
    for path in sim: assert native.sha(path)==old[path.relative_to(ROOT).as_posix()]
    path = 'Client/CombatArt.cs'
    with zipfile.ZipFile(OUT/'pre-wiring.zip') as z:
        craft = wiring(path, z.read(path).decode('utf-8-sig').replace('\r\n','\n'),OUT/'integration.diff')
    half, split, _ = craft.partition('        GameObject droneTemplate;')
    assert split and half.count('sealed class Craft : IDisposable')==1
    (work/'Craft.cs').write_text(half+'    }\n}\n',encoding='utf-8')
    os.environ['FAR_RESOURCES'] = str(ROOT/'Unity/Assets/Resources')
    trial('FarTears',[*sim,fleet,SRC/'Client/SailDamage.cs',SRC/'Client/CanvasWind.cs',work/'Craft.cs',
                      TEST/'FarTears/Handoff.cs',TEST/'FarTears/Probe.cs',work/'StaticScene.cs'])
    same = [work/'hits.json', work/'native-handoff.json', *sorted(work.glob('*-scf.json'))]
    assert len(same)==10
    for path in same:
        expected = FAR/path.name
        assert native.sha(path)==native.sha(expected)==old[expected.relative_to(ROOT).as_posix()], path.name
    receipts['byteIdentical'] = {f.name:native.sha(f) for f in same}
    receipts['handoff'] = json.loads((work/'native-handoff.json').read_bytes())
    receipts['sources'] = {k:native.sha(ROOT/k) for k in [*CHANGES,'Art/Shipyard/Tests/LoaderContract.cs']}
    save(OUT/'legacy.json',receipts)
    print('Byte-identical FarTears tape, eight near/far cut streams and native handoff:',receipts['handoff'])


if __name__ == '__main__':
    with TemporaryDirectory(dir=OUT) as tmp: run(Path(tmp))
