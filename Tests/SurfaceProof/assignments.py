"""Attach an observer to NativeLifetime's disposable Renderer double. No editor or live files."""
import json
from pathlib import Path
import shutil
import sys
import tempfile

root = Path.cwd().resolve()
if not __debug__ or root.parent != Path(__file__).resolve().parents[2] / 'Evidence/SurfaceProof' or not root.name.startswith('private-'):
    raise RuntimeError('Run via run.py')
sys.path.insert(0, str(root/'Tests/NativeLifetime'))
import production
from production import native

# Track assignments, not creation: a mapped template can be cloned and its base replaced.
OBSERVER = '''Material[] slots=Array.Empty<Material>();
        static readonly HashSet<string> seen=new();
        public Material[] sharedMaterials {
            get=>slots;
            set {
                slots=value;
                foreach(var mat in value) if(mat) {
                    string PathFor(string prop)=>mat.maps.TryGetValue(prop,out var t)&&t ? t.name.Length==0 ? "dynamic" : t.name : "";
                    var row=System.Text.Json.JsonSerializer.Serialize(new {renderer=name, material=mat.name,
                        origin=mat.key, shader=mat.shader.name, albedo=PathFor("_BaseColorMap"),
                        emission=PathFor("_EmissiveColorMap"), normal=PathFor("_NormalMap"), mask=PathFor("_MaskMap")});
                    if(seen.Add(row))File.AppendAllText("assigned.jsonl", row+"\\n");
                }
            }
        }'''


def collect():
    with tempfile.TemporaryDirectory(prefix='observe-',dir=root) as folder:
        work = Path(folder)
        scripts = []
        for src in sorted(native.SRC.glob('*/*.cs')):
            dest = work/src.relative_to(native.SRC)
            dest.parent.mkdir(exist_ok=True)
            shutil.copyfile(src,dest)
            scripts.append(dest)
        old = native.probe
        def observe(d, files):
            production.replace(native.HERE/'Scene.cs', ('public Material[] sharedMaterials=Array.Empty<Material>();', OBSERVER))
            old(d,files)
        native.probe = observe
        production.recorder(work,scripts)
        records = {}
        for scenario in ('yard','normal','raid'):
            out = native.run(['Probe.dll',root,scenario,'1'],work,gate=True)
            assert out['clean'], scenario
            for line in (work/'assigned.jsonl').read_text(encoding='utf8').splitlines():
                records.setdefault(line,[]).append(scenario)
            (work/'assigned.jsonl').unlink()
        result = []
        for line, scenarios in sorted(records.items()):
            row = json.loads(line)
            assert bool(row['normal']) == bool(row['mask']), row
            if row['normal']:
                assert row['normal'].replace('_N','_M') == row['mask'],row
                state = 'mapped'
            elif row['shader'] == 'HDRP/Lit': state = 'plain-lit'
            elif row['shader'] == 'HDRP/Unlit': state = 'unlit'
            else: state = 'other'
            result.append(dict(**row, state=state, cases=scenarios))
        for key in ('mapped','plain-lit','unlit','other'):
            selected = [r for r in result if r['state']==key]
            print(key, len(selected), sorted(set(x['normal'] or x['origin'] for x in selected)))
        assert {'Surface/'+k+'_N' for k in ('metal','gold','wood','cloth','glass','rock')} == {r['normal'] for r in result if r['normal']}
        (root/'bindings.json').write_text(json.dumps(result,indent=2)+'\n')


if __name__ == '__main__': collect()
