"""Apply the experiment only to an isolated snapshot; export its exact review diff."""
import difflib
from pathlib import Path


def apply(work):
    work = work.resolve()
    evidence = (Path(__file__).resolve().parents[2] / 'Evidence/NativeLifetime').resolve()
    if work.parent != evidence or not work.name.startswith('tmp'):
        raise RuntimeError('Expected a private probe snapshot')
    diff = []

    def edit(path, *changes):
        target = work / path
        if target.resolve().parent.parent != work or target.is_symlink():
            raise RuntimeError('Not a private copy')
        old = new = target.read_text(encoding='utf-8-sig')
        for match, replacement in changes:
            if new.count(match) != 1:
                raise ValueError(f'Expected one {match!r} in {path} (source changed)')
            new = new.replace(match, replacement)
        target.write_text(new, encoding='utf-8')
        label = 'Unity/Assets/Scripts/' + path
        diff.extend(difflib.unified_diff(old.splitlines(True),new.splitlines(True),'a/'+label,'b/'+label,n=2))

    # Keep the ordinary cache, but collect just our own allocations before any
    # fallible upload or validation. Never destroy Finish/Resources from an entry.
    edit('Art/FleetMesh.cs',
        ('Batch[]> Cache = new();','''Entry> Cache = new();

        sealed class Entry : IDisposable
        {
            public Batch[] Batches;
            readonly List<UnityEngine.Object> owned = new();
            public T Own<T>(T item) where T : UnityEngine.Object { owned.Add(item); return item; }
            public void Dispose()
            {
                foreach (var item in owned) if (item) UnityEngine.Object.Destroy(item);
                owned.Clear();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach (var entry in Cache.Values) entry.Dispose();
            Cache.Clear();
        }'''),
        ('''if (!Cache.TryGetValue(key, out var batches) || batches[0].Mesh == null || batches[0].Material == null)
            {
                batches = Load(design, distant);
                Cache[key] = batches;
            }''','''if (!Cache.TryGetValue(key, out var entry) || !entry.Batches[0].Mesh || !entry.Batches[0].Material)
            {
                var next = new Entry();
                try { next.Batches = Load(design, distant, next); }
                catch { next.Dispose(); throw; }
                entry?.Dispose();
                Cache[key] = entry = next;
            }
            var batches = entry.Batches;'''),
        ('Batch[] Load(int design, bool distant)', 'Batch[] Load(int design, bool distant, Entry entry)'),
        ('ReadMaterial(reader, path, i);','ReadMaterial(reader, path, i, entry);'),
        ('ReadMaterial(BinaryReader reader, string path, int slot)', 'ReadMaterial(BinaryReader reader, string path, int slot, Entry entry)'),
        ('var map = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);','var map = entry.Own(new Texture2D(2, 2, TextureFormat.RGBA32, true, false));'),
        ('var painted = new Material(finish) { name = map.name };','var painted = entry.Own(new Material(finish) { name = map.name });'),
        ('Mesh = ReadMesh(reader)', 'Mesh = ReadMesh(reader, entry)'),
        ('Mesh ReadMesh(BinaryReader reader)', 'Mesh ReadMesh(BinaryReader reader, Entry entry)'),
        ('var mesh = new Mesh { name = name, indexFormat = wide ? IndexFormat.UInt32 : IndexFormat.UInt16 };',
         'var mesh = entry.Own(new Mesh { name = name, indexFormat = wide ? IndexFormat.UInt32 : IndexFormat.UInt16 });'))

    edit('Art/Harbor.cs',('private static void Reset() { Cache.Clear(); }','''private static void Reset()
        {
            foreach (var m in Cache.Values) if (m.Mesh) UnityEngine.Object.Destroy(m.Mesh);
            Cache.Clear();
        }'''))
    edit('Art/StallSigns.cs',('static void Reset() { mesh = null;', 'static void Reset() { if (mesh) UnityEngine.Object.Destroy(mesh); mesh = null;'))
    edit('Rendering/Finish.cs',('            Cache.Clear();','''            foreach (var m in Cache.Values) if (m) UnityEngine.Object.Destroy(m);
            Cache.Clear();'''),
        ('            HDMaterial.ValidateMaterial(material);','''            try { HDMaterial.ValidateMaterial(material); }
            catch { UnityEngine.Object.Destroy(material); throw; }'''))

    # Crystal borrows its map from Lodes. The two enamel rows, by contrast,
    # are owned solely by the clone that points at them.
    edit('Art/Lodes.cs',
        ('UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);',
         'try { UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat); }\n            catch { UnityEngine.Object.Destroy(mat); throw; }'),
        ('''            var rock = new GameObject(gold ? "Gold lode" : "Iron lode");
            rock.AddComponent<MeshFilter>().sharedMesh = Meshes[key];
''',''),
        ('rock.AddComponent<MeshRenderer>().sharedMaterials = new[] {','var appearance = new[] {'),
        ('            return rock;', '''            var rock = new GameObject(gold ? "Gold lode" : "Iron lode");
            rock.AddComponent<MeshFilter>().sharedMesh = Meshes[key];
            rock.AddComponent<MeshRenderer>().sharedMaterials = appearance;
            return rock;'''))
    edit('Art/Livery.cs',
        ('''            mat.SetTexture("_BaseColorMap",Row(house,false));
            mat.SetTexture("_EmissiveColorMap",Row(house,true));
            HDMaterial.SetEmissiveColor(mat,Color.white*1.45f);
            HDMaterial.ValidateMaterial(mat);
            return mat;''','''            Texture2D paint = null, glow = null;
            try {
                mat.SetTexture("_BaseColorMap",paint = Row(house,false));
                mat.SetTexture("_EmissiveColorMap",glow = Row(house,true));
                HDMaterial.SetEmissiveColor(mat,Color.white*1.45f);
                HDMaterial.ValidateMaterial(mat);
                return mat;
            } catch {
                Object.Destroy(glow); Object.Destroy(paint); Object.Destroy(mat); throw;
            }'''))

    # StageKit owns setup assets except berth; it does not own wakes, private
    # cloth, skins or trails. Never invoke visibility-only reset on dead nodes.
    stage=(work/'Client/OrbitalStage.cs').read_text(encoding='utf-8-sig')
    dispose=stage.split('public void Dispose(){')[1].split('foreach(var c in fleet.Values)')[0].strip()
    if not all(s in dispose for s in ('berth.Dispose();','fencing.Reset();','field.Reset();','slipstream.Dispose();')):
        raise ValueError('Review stage disposal before testing this patch')
    scene_only=dispose.replace('berth.Dispose();','').replace('fencing.Reset();','').replace('\n            ',' ')
    edit('Client/OrbitalStage.cs',
        ('public OrbitalStage(Camera camera){', 'public OrbitalStage(Camera camera){\n            try {'),
        ('\n        }\n        Transform FleetRoot(int id)', '\n            } catch { berth?.Dispose();kit.Dispose();throw; }\n        }\n        Transform FleetRoot(int id)'),
        (dispose,'berth.Dispose();fencing.Reset();\n            if(kit.root){'+scene_only+'}'),
        ('craft?.Dispose();fleet[a.id]=craft=new Craft(kit,a,eye>290);',
         'var next=new Craft(kit,a,eye>290);craft?.Dispose();fleet[a.id]=craft=next;'),
        ('                Livery.Fit(item,p,w.Find(p.ship));\n',''),
        ('if(changed)actor.SetParent(parent,false);','if(changed)actor.SetParent(parent,false);\n                Livery.Fit(item,p,w.Find(p.ship));'))
    edit('Client/Berth.cs',
        ('readonly List<Mesh> meshes=new List<Mesh>();','readonly HashSet<Mesh> meshes=new HashSet<Mesh>();'),
        ('internal Berth(Transform port) {','internal Berth(Transform port) {\n            meshes.Add(run.mesh);meshes.Add(stop.mesh);\n            try {'),
        ('run.mesh,glow);meshes.Add(stop.mesh);Reset();','run.mesh,glow);Reset();\n            } catch { Dispose();throw; }'))
    edit('Client/CombatArt.cs',
        ('Rig(far);wake=new IonWake(kit,model,s);','try { Rig(far);wake=new IonWake(kit,model,s); }\n                catch { Obj.Destroy(root.gameObject);throw; }'),
        ('if(!far)Heraldry.Attach(vessel,design);','try { if(!far)Heraldry.Attach(vessel,design); }\n                catch { Obj.Destroy(vessel);throw; }'),
        ('tears.Dispose();root.gameObject.SetActive(false);Obj.Destroy(root.gameObject);','tears.Dispose();if(root){root.gameObject.SetActive(false);Obj.Destroy(root.gameObject);}'))
    edit('Client/IonWake.cs',
        ('            int palette=ship.design==24?1:0;', '            try {\n            int palette=ship.design==24?1:0;'),
        ('\n        }\n\n        internal void Rebind(Transform model)', '\n            } catch { Dispose();throw; }\n        }\n\n        internal void Rebind(Transform model)'))
    edit('Client/SailDamage.cs',('a.filter.sharedMesh=a.clean;Obj.Destroy(a.torn);','if(a.filter)a.filter.sharedMesh=a.clean;Obj.Destroy(a.torn);'))
    return ''.join(diff)
