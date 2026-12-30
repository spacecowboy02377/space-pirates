"""Run FarTears on current Flight and managed sources without rewriting its fixtures."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Aftermath'
FAR = ROOT/'Tests/FarTears'
sys.path.insert(0,str(FAR))
import capture
import test_placement


# New FleetMesh owns its templates. Geometry tests should never release one.
BOUNDARY = '''    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {}
    }
    public class Object {
        public static void Destroy(Object item) => throw new InvalidOperationException("Unexpected template release");'''


def run(frozen=False):
    OUT.mkdir(exist_ok=True,parents=True)
    previous = ROOT/'Evidence/FarTearsFinal/final'
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work = Path(tmp)
        capture.freeze(work)
        if frozen:
            # The archive predates gameplay changes. Hold its commands and
            # flight rules fixed, then exercise today's renderers and assets.
            folder = Path('source')/capture.SCRIPTS/'Simulation'
            original = json.loads((previous/'sha256.json').read_bytes())
            assert {p.name for p in (work/folder).glob('*.cs')}=={p.name for p in (previous/folder).glob('*.cs')}
            for src in (previous/folder).glob('*.cs'):
                assert capture.digest(src)==original[src.relative_to(ROOT).as_posix()]
                shutil.copyfile(src,work/folder/src.name)
        env = dict(os.environ, TMP=tmp,TEMP=tmp,TMPDIR=tmp, DOTNET_CLI_HOME=tmp, DOTNET_CLI_TELEMETRY_OPTOUT='1',FAR_TEARS_RUN=tmp)
        os.environ.update(env)
        dest = work/'source'/capture.SCRIPTS/'Client/Wreckage.cs'
        shutil.copyfile(ROOT/capture.SCRIPTS/'Client/Wreckage.cs',dest)
        # Preserve the complete production release rule + section clock. Leave
        # HDRP plate buffers out of this test's intentionally tiny scene API.
        body = dest.read_text(encoding='utf-8-sig')
        start = body.index('        static int Release(')
        end = body.index('        // Linear lookup:',start)
        cohort = ('\nnamespace Solar { using static System.MathF; using static Solar.StageKit;\n'
                  '    internal sealed class Wreckage {\n'+body[start:end]+'    }\n}\n')
        scene = (FAR/'StaticScene.cs').read_text(encoding='utf-8-sig')
        if 'RuntimeInitializeLoadType' not in scene:
            assert scene.count('    public class Object {')==1
            scene = scene.replace('    public class Object {',BOUNDARY)
        (work/'StaticScene.cs').write_text(scene+cohort,encoding='utf-8')
        for name in ('Probe.cs','Handoff.cs'):
            shutil.copyfile(FAR/name,work/name)
        capture.HERE = work
        capture.managed(work)
        glbs = [ROOT/'Art/Shipyard/Web',ROOT/'Art/ShipLOD/Web']
        subprocess.run(['node', FAR/'web.mjs',work,*glbs],cwd=work,check=True,env=env)
        records = json.loads((work/'handoff.json').read_bytes())
        assert records==json.loads((work/'native-handoff.json').read_bytes())
        tape = json.loads((work/'hits.json').read_bytes())['tape']
        assert records['tested']=={k:sum(t['design']==int(k) for t in tape) for k in capture.DESIGNS}
        assert records['ranges']==[290,291,226,225]
        placement = test_placement.Placement
        placement.setUpClass()
        for test in ('test_live_swap_and_return_both_clients','test_no_one_sided_fringe_on_either_tier',
                     'test_two_clients_project_the_same_hit_including_wings'):
            getattr(placement(test),test)()
        if frozen:placement('test_same_command_hits_and_cloth_as_checked').test_same_command_hits_and_cloth_as_checked()
        old = {v['key']:v for v in json.loads((previous/'hits.json').read_bytes())['tape']}
        # Changes to Order (e.g. a new nullable field) do not affect a cut.
        # Compare the actual contacts consumed by both renderers instead.
        def contact(v):
            return tuple(v['hole'][k] for k in ('zone','loss','at')) if v else None
        changed = [v for v in tape if contact(old.get(v['key']))!=contact(v)]
        for (code,level),pair in placement.levels.items():
            for kind,current in zip(('scf','glb'),pair):
                baseline = json.loads((previous/f'{code}-{level}-{kind}.json').read_bytes())
                assert current['panels']==baseline['panels']
                for v in tape:
                    if int(code)!=v['design'] or contact(old.get(v['key']))!=contact(v):continue
                    key=v['key']
                    assert current['cuts'][key]==baseline['cuts'][key],(kind,key)
        files = [*sorted(work.glob('*-scf.json')),*sorted(work.glob('*-glb.json')),work/'hits.json',work/'native-handoff.json',work/'handoff.json']
        assert len(files)==19
        same = {f.name:capture.digest(f)==capture.digest(previous/f.name) for f in files}
        data = {**records,'trials':len(tape),'matchedFinal':same,'sha256':{f.name:capture.digest(f) for f in files},
                'changedContacts':len(changed),'example':{'then':old.get(changed[0]['key']),'now':changed[0]} if changed else None}
        (OUT/('tiers-archive.json' if frozen else 'tiers.json')).write_text(json.dumps(data,indent=2)+'\n')
        print('Archived' if frozen else 'Current','tier handoff:',records,'static cuts and repairs:',len(tape),'per renderer;',
              len(changed),'changed inputs;',sum(same.values()),'unchanged receipts of',len(same),flush=True)
        if frozen:assert all(same.values())


if __name__=='__main__':
    run()
    run(frozen=True)
