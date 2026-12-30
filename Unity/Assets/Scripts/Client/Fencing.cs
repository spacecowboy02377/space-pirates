using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Solar {
    // Presentation only. The caller owns the parent, positions and Harbor's shared assets.
    internal sealed class Fencing {
        readonly StageKit kit;
        readonly PoseRig.Bank bank = new PoseRig.Bank();
        readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        readonly List<int> removed = new List<int>();
        readonly Dictionary<int, int> seen = new Dictionary<int, int>();
        readonly List<Strike> live = new List<Strike>();
        Transform parent;
        Room room;
        int shipId, frame = -1;
        float time;

        internal Fencing(StageKit kit) { this.kit = kit; }
        static bool Walking(Room r) => r == Room.Cabin || r == Room.Market || r == Room.Deck || r == Room.Boarding || r == Room.Underbelly;
        static float Rest(Hand p) => p.room == Room.Gun ? (p.slot % 2 == 0 ? -1 : 1) * PI / 2 : p.aboard != 0 ? PI : 0;

        sealed class Strike {
            public Body from, to;
            public bool gun;
            public float age, contact, start;
            public int frame;
        }

        sealed class Body {
            public readonly Transform model;
            public readonly Room room;
            public Hand hand;
            int faction;
            public Strike attack, hit;
            public bool present;
            readonly Vector3 bind;
            readonly Quaternion original;
            readonly float seed;
            Quaternion applied;
            Vector3 last;
            float walk, stride, yaw, goal;
            float pitch, roll;
            bool checkedRig;
            PoseRig rig;

            public Body(Transform model, Hand p) {
                this.model = model; room = p.room; bind = model.localScale;
                original = applied = model.localRotation; last = model.localPosition;
                stride = seed = (p.id % 997) * 2.39996f;
                yaw = goal = Rest(p);
            }
            public void Release() {
                rig?.Release();
                if (!model) return;
                model.localScale = bind;
                if (model.localRotation == applied) model.localRotation = original;
            }
            public void Sample(Hand p, World world, float dt) {
                hand = p; present = true; attack = hit = null;
                faction = p.ship;
                foreach (var s in world.ships) if (s.id == p.ship) { faction = s.Faction(); break; }
                var pos = model.localPosition;
                var delta = pos - last; last = pos; delta.y = 0;
                float distance = delta.magnitude;
                float speed = Walking(room) && distance < 1.6f && dt > 0 ? distance / dt : 0;
                walk += (Clamp01((speed - .16f) / 4) - walk) * (1 - Exp(-dt * 14));
                stride = (stride + dt * (6 + 9 * walk)) % (2 * PI);
                if (speed > .25f) goal = Atan2(delta.x, delta.z);
                if (!Walking(room)) goal = Rest(p);
            }
            public void Face(Dictionary<int, Body> actors, float dt) {
                var target = attack?.to ?? hit?.from;
                if (target == null && walk < .1f && room != Room.Market) {
                    float best = 12 * 12;
                    foreach (var other in actors.Values) {
                        if (hand.ship == other.hand.ship ? hand.rebel == other.hand.rebel : faction == other.faction) continue;
                        float r = (other.last - last).sqrMagnitude;
                        if (r < best) { best = r; target = other; }
                    }
                }
                if (target != null) {
                    var dir = target.last - last;
                    if (dir.x * dir.x + dir.z * dir.z > .001f) goal = Atan2(dir.x, dir.z);
                }
                float turn = goal - yaw;
                yaw += Atan2(Sin(turn), Cos(turn)) * (1 - Exp(-dt * (attack != null || hit != null ? 48 : 15)));
            }
            public void Pose(float time, PoseRig.Bank bank) {
                float breath = Sin(time * 2.2f + seed) * (1 - walk);
                float t = attack?.age ?? 1;
                float kick = attack != null && attack.gun ? Pow(Clamp01(1 - t / .19f), 2) : 0;
                float swing = attack != null && !attack.gun ? Clamp01(1 - (t - .09f) / .22f) : 0;
                float twist = swing * (.32f - .9f * Clamp01(t / .105f));
                float contact = hit == null ? -1 : hit.age - hit.contact;
                float flinch = contact < 0 ? 0 : Pow(Clamp01(1 - contact / .26f), 2);
                float up = room == Room.Underbelly ? -1 : 1, heading = yaw + up * twist;
                pitch = .008f * breath + walk * (.123f + .018f * Cos(2 * stride))
                    + .16f * swing * Clamp01(t / .07f) - .17f * kick;
                roll = .004f * breath + .043f * Sin(stride) * walk + .09f * swing + .045f * kick;
                if (flinch > 0) {
                    var dir = hit.from.last - last;
                    float angle = Atan2(dir.x, dir.z) - heading;
                    pitch -= .23f * flinch * Cos(angle);
                    roll += (.23f * up * Sin(angle) - .046f) * flinch;
                }
                var scale = bind;
                scale.y *= 1 + .005f * breath + walk * (.016f * Cos(2 * stride) - .006f) - .045f * flinch;
                model.localScale = scale;
                applied = Quaternion.Euler(up * pitch * Rad2Deg, heading * Rad2Deg, (up < 0 ? PI + roll : roll) * Rad2Deg);
                model.localRotation = applied;
                if (!checkedRig && (walk > .008f || attack != null)) {
                    checkedRig = true; rig = bank.Fit(model, hand.rank);
                }
            }
            public Vector3 Socket(Vector3 point) => last + applied * Vector3.Scale(point, model.localScale);
            public Vector3 Weapon(bool gun) {
                var point = (gun ? PoseRig.Muzzles : PoseRig.Tips)[Clamp(hand.rank, 0, 2)];
                return Socket(rig == null ? point : rig.Weapon(point, gun));
            }
            public void Articulate() {
                if (rig == null) return;
                bool gun = attack != null && attack.gun;
                Vector3 aim = default;
                if (gun) {
                    var scale = model.localScale;
                    var local = Quaternion.Inverse(applied) * (attack.to.Socket(Chest) - last);
                    aim = new Vector3(local.x / scale.x, local.y / scale.y, local.z / scale.z);
                }
                rig.Pose(walk, stride, pitch, roll, attack?.age ?? 1, gun, aim);
            }
        }

        static readonly Vector3 Chest = new Vector3(0, 1.24f, .14f);
        sealed class Trails {
            const int Ice = 0, Ember = 1, Core = 2;
            readonly Mesh mesh = new Mesh { name = "Boarding / blade & coil" };
            readonly GameObject item;
            readonly List<Vector3> vertices = new List<Vector3>(1024);
            readonly List<int>[] faces = { new List<int>(512), new List<int>(512), new List<int>(1024) };
            readonly Vector3[] ringA = new Vector3[4], ringB = new Vector3[4];
            public Trails(StageKit kit, Transform parent) {
                mesh.MarkDynamic(); mesh.subMeshCount = 3;
                // Untextured, cached HDRP finishes. Only the dynamic mesh and object belong to us.
                var ice = StageKit.Surface("pulse", "26C8FF", 1.6f);
                item = kit.Part(mesh.name, parent, mesh, ice, Vector3.zero, Vector3.one);
                var renderer = item.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = new[] { ice, StageKit.Surface("pulse", "FF741D", 1.8f), StageKit.Surface("pulse", "FFF7D8", 2.1f) };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            public void Dispose() {
                if (item) { item.SetActive(false); Object.Destroy(item); }
                Object.Destroy(mesh);
            }
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tint) {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                var f = faces[tint];
                f.Add(i); f.Add(i + 1); f.Add(i + 2); f.Add(i); f.Add(i + 2); f.Add(i + 3);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tint) {
                // Back faces need separate normals: Finish's opaque Lit variant is single-sided.
                Face(a, b, c, d, tint); Face(d, c, b, a, tint);
            }
            void Flash(Vector3 at, float t, float size, float up, int tint) {
                if (t < 0 || t >= 1) return;
                for (int k = 0; k < 6; ++k) {
                    float angle = k * 2.4f, x = Cos(angle), z = Sin(angle), r = size * (1 - t);
                    var ray = new Vector3(x, up * (.2f + .5f * (k % 2)), z);
                    var a = at + ray * (size * t);
                    var mid = a + ray * (.32f * r);
                    var width = new Vector3(-z, 0, x) * (.1f * r);
                    Quad(a, mid + width, a + ray * (r * (.72f + .2f * (k % 3))), mid - width, k % 2 == 1 ? tint : Core);
                }
            }
            void Trace(Strike s) {
                float after = s.age - s.contact, span = s.gun ? .105f : .18f;
                if (after >= span) return;
                var a = s.from.Weapon(s.gun);
                var b = s.to.Socket(Chest);
                float up = s.from.room == Room.Underbelly ? -1 : 1;
                int tint = s.gun ? Ember : Ice, n = s.gun ? 6 : 12;
                var side = new Vector3(b.z - a.z, 0, a.x - b.x);
                side = (side.sqrMagnitude < .0001f ? Vector3.right : side.normalized) * up;
                float tail = Clamp01((after - .015f) / (span - .015f)), head = Min(1, .23f + .77f * s.age / s.contact);
                var prev = ringA; var next = ringB;
                for (int i = 0; i <= n; i++) {
                    float t = (float)i / n, u = Lerp(tail, head, t);
                    float arc = s.gun ? 0 : 4 * u * (1 - u);
                    var p = Vector3.Lerp(a, b, u) + side * (.68f * arc);
                    p.y += up * .42f * arc;
                    float width = (s.gun ? .067f : .175f) * (1 - tail) * Sqrt(4 * t * (1 - t));
                    next[0] = p + side * (.48f * width);
                    next[1] = p + Vector3.up * (up * .55f * width);
                    next[2] = p - side * width;
                    next[3] = p - Vector3.up * (up * .55f * width);
                    if (i != 0) for (int k = 0; k < 4; k++) {
                        int j = (k + 1) % 4;
                        Quad(prev[k], prev[j], next[j], next[k], k == 0 || k == 3 ? Core : tint);
                    }
                    var swap = prev; prev = next; next = swap;
                }
                if (s.gun) Flash(a, s.age / .085f, .32f, up, tint);
                Flash(b, after / span, .57f, up, tint);
            }
            public void Draw(List<Strike> hits) {
                vertices.Clear();
                foreach (var f in faces) f.Clear();
                foreach (var hit in hits) Trace(hit);
                bool visible = vertices.Count != 0;
                if (item.activeSelf != visible) item.SetActive(visible);
                if (!visible) return;
                mesh.Clear(); mesh.SetVertices(vertices); mesh.subMeshCount = faces.Length;
                for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
            }
        }

        Trails trails;
        internal void Reset() {
            seen.Clear(); frame = -1; time = 0; Leave(); bank.Dispose();
        }
        void Leave() {
            foreach (var b in bodies.Values) b.Release();
            bodies.Clear(); live.Clear(); parent = null;
            trails?.Dispose(); trails = null;
        }
        void Signals(List<Signal> events) {
            removed.Clear();
            foreach (var pair in seen) if (frame - pair.Value > 7) removed.Add(pair.Key);
            foreach (int id in removed) seen.Remove(id);
            foreach (var e in events) {
                if (e.victim == 0 || (e.kind != "bullet" && e.kind != "cutlass") || e.frame > frame ||
                    frame - e.frame > 7 || seen.ContainsKey(e.id)) continue;
                seen.Add(e.id, e.frame);
                if (!parent || e.ship != shipId || !bodies.TryGetValue(e.who, out var a) ||
                    !bodies.TryGetValue(e.victim, out var b) || a == b) continue;
                if (live.Count == 24) live.RemoveAt(0);
                bool gun = e.kind == "bullet";
                live.Add(new Strike { from = a, to = b, gun = gun, contact = gun ? .065f : .09f, start = time, frame = frame });
            }
            for (int i = live.Count - 1; i >= 0; --i) {
                var s = live[i];
                s.age = Max(time - s.start, (frame - s.frame) * World.Dt);
                if (s.age > .46f || !bodies.TryGetValue(s.from.hand.id, out var a) || a != s.from ||
                    !bodies.TryGetValue(s.to.hand.id, out var b) || b != s.to) { live.RemoveAt(i); continue; }
                s.from.attack ??= s; s.to.hit ??= s;
            }
        }
        internal void Draw(World world, Ship ship, Hand hand, Dictionary<int, GameObject> people, float dt) {
            if (world.frame < frame) Reset();
            frame = world.frame;
            people.TryGetValue(hand.id, out var anchor);
            if (!anchor) foreach (var item in people.Values) if (item) { anchor = item; break; }
            var pivot = anchor ? anchor.transform.parent : null;
            if (!Walking(hand.room) || !pivot || ship.Lost()) {
                if (parent || bodies.Count != 0 || trails != null) Leave();
                Signals(world.events);
                return;
            }
            if (parent != pivot || shipId != ship.id || room != hand.room) Leave();
            parent = pivot; shipId = ship.id; room = hand.room;
            time += Max(0, dt); dt = Clamp(dt, 0, .1f);
            foreach (var b in bodies.Values) b.present = false;
            foreach (var p in world.people) {
                if (p.hp <= 0 || World.Layer(p) != World.Layer(hand) || !people.TryGetValue(p.id, out var o) || !o || !o.activeSelf || o.transform.parent != parent) continue;
                if (!bodies.TryGetValue(p.id, out var b) || b.model != o.transform || b.room != p.room) {
                    b?.Release(); bodies[p.id] = b = new Body(o.transform, p);
                }
                b.Sample(p, world, dt);
            }
            removed.Clear();
            foreach (var pair in bodies) if (!pair.Value.present) { pair.Value.Release(); removed.Add(pair.Key); }
            foreach (int id in removed) bodies.Remove(id);
            Signals(world.events);
            foreach (var b in bodies.Values) { b.Face(bodies, dt); b.Pose(time, bank); }
            foreach (var b in bodies.Values) b.Articulate(); // both chest transforms are now current
            if (live.Count != 0 && trails == null) trails = new Trails(kit, parent);
            trails?.Draw(live);
        }
    }

    // Kept in this compilation unit: the standalone Fencing check has no Harbor
    // or Livery dependency. All art, including the shoulder shells, stays intact.
    internal sealed class PoseRig {
        const int Count = 16;
        static readonly string[] Names = { "Crew", "Officer", "Captain" };
        internal static readonly Vector3[] Tips = {
            new Vector3(1.067035f,.708783f,.724199f), new Vector3(1.014278f,.585547f,.724199f), new Vector3(1.092727f,.818759f,.724199f)
        };
        internal static readonly Vector3[] Muzzles = {
            new Vector3(-.353f,.87f,.144f), new Vector3(-.457165f,1.082422f,.565678f), new Vector3(-.449632f,.919924f,.563924f)
        };
        static readonly Vector3[] Bore = {
            Vector3.zero, new Vector3(-.245652f,-.226195f,.942598f), new Vector3(-.196155f,-.511853f,.836379f)
        };
        // Tools/PoseRig/bind.py: vertex count, topology check, (joint, triangle count)...
        // 0 torso; 1..6 legs; 7..12 arms with weapons; 13/14 coat halves; 15 sash.
        static readonly int[][][] Runs = {
          new int[][] { // Crew
            new[] { 1636, -1882320600, 1, 96, 2, 80, 4, 96, 5, 80, 0, 92, 7, 76, 8, 76, 10, 76, 11, 76 },
            new[] { 3060, -526231994, 1, 36, 3, 68, 2, 104, 4, 36, 6, 68, 5, 104, 0, 572, 8, 80, 0, 84, 9, 142, 11, 80, 0, 84, 12, 230 },
            new[] { 4068, -920683692, 1, 48, 3, 56, 2, 144, 4, 48, 6, 56, 5, 144, 0, 720, 15, 24, 0, 288, 7, 36, 8, 96, 0, 36, 10, 36, 11, 96, 0, 36, 12, 288 },
            new[] { 2058, 288651452, 1, 28, 3, 92, 2, 80, 4, 28, 6, 92, 5, 80, 0, 272, 8, 50, 9, 112, 11, 50, 12, 112 },
            new[] { 806, 1065110203, 3, 12, 6, 12, 0, 240, 8, 12, 0, 28, 11, 12, 0, 28, 12, 112 },
            new[] { 1534, -693145779, 2, 28, 5, 28, 0, 144, 15, 24, 0, 236, 8, 32, 0, 76, 11, 32, 0, 76 },
            new[] { 861, 649043442, 0, 356, 7, 56, 10, 56 },
            new[] { 144, 1241544529, 0, 80 },
            new[] { 235, 694734846, 0, 188 },
          },
          new int[][] { // Officer
            new[] { 1636, 1296416609, 1, 96, 2, 80, 4, 96, 5, 80, 0, 92, 7, 76, 8, 76, 10, 76, 11, 76 },
            new[] { 3730, 1249553680, 1, 36, 3, 124, 2, 104, 4, 36, 6, 124, 5, 104, 0, 656, 8, 80, 0, 84, 9, 262, 11, 80, 0, 84, 12, 230 },
            new[] { 5172, -1583624172, 1, 48, 2, 144, 4, 36, 5, 144, 13, 188, 14, 188, 0, 756, 15, 24, 0, 468, 7, 36, 8, 96, 0, 72, 9, 160, 10, 36, 11, 96, 0, 72, 12, 236 },
            new[] { 1871, -1226163373, 1, 28, 3, 92, 2, 36, 6, 92, 5, 36, 0, 388, 8, 50, 9, 140, 11, 50, 12, 112 },
            new[] { 1086, -1855631919, 3, 12, 6, 12, 0, 200, 8, 12, 0, 28, 9, 200, 11, 12, 0, 28, 12, 112 },
            new[] { 1640, 1104197362, 2, 44, 5, 44, 13, 10, 14, 10, 0, 280, 7, 56, 0, 76, 10, 56, 0, 76 },
            new[] { 276, 1498761235, 2, 28, 5, 28, 0, 24, 9, 24, 12, 52 },
            new[] { 1050, -810643316, 13, 110, 14, 110, 0, 120, 15, 24, 0, 80, 8, 32, 11, 32 },
            new[] { 144, 983888809, 0, 80 },
            new[] { 295, -175990034, 0, 188, 9, 36 },
          },
          new int[][] { // Captain
            new[] { 1636, -437722173, 1, 96, 2, 80, 4, 96, 5, 80, 0, 92, 7, 76, 8, 76, 10, 76, 11, 76 },
            new[] { 3798, -2011521645, 1, 36, 3, 124, 2, 104, 4, 36, 6, 124, 5, 104, 0, 680, 8, 80, 0, 84, 9, 262, 11, 80, 0, 84, 12, 230 },
            new[] { 6156, -1130124789, 1, 48, 2, 144, 4, 36, 5, 144, 13, 188, 14, 188, 0, 768, 15, 24, 0, 808, 7, 36, 8, 96, 0, 168, 9, 160, 10, 36, 11, 96, 0, 168, 12, 236 },
            new[] { 1872, 1734313421, 1, 28, 3, 92, 2, 36, 6, 92, 5, 36, 0, 388, 8, 50, 9, 140, 11, 50, 12, 112 },
            new[] { 1134, 714132327, 3, 12, 6, 12, 0, 228, 8, 12, 0, 28, 9, 200, 11, 12, 0, 28, 12, 112 },
            new[] { 1400, 229637113, 2, 44, 5, 44, 13, 10, 14, 10, 0, 188, 7, 56, 0, 76, 10, 56, 0, 76 },
            new[] { 276, -1104741890, 2, 28, 5, 28, 0, 24, 9, 24, 12, 52 },
            new[] { 1194, 47832265, 13, 110, 14, 110, 0, 120, 15, 24, 0, 152, 8, 32, 11, 32 },
            new[] { 504, 1462102280, 0, 272 },
            new[] { 292, 1663310623, 0, 188, 9, 36 },
            new[] { 216, 954298836, 0, 116 },
          },
        };

        // Harbor releases its CPU mesh. Re-read only the three small HBR1 bodies,
        // lazily, once per rank per stage. Never call .mesh or .materials on a clone.
        internal sealed class Bank {
            readonly Mesh[] skins = new Mesh[3];
            readonly bool[] attempted = new bool[3];
            internal PoseRig Fit(Transform model, int rank) {
                if ((uint)rank >= Names.Length) return null;
                var filter = model.GetComponent<MeshFilter>();
                var source = model.GetComponent<MeshRenderer>();
                if (!source || !source.enabled || !filter || !filter.sharedMesh || filter.sharedMesh.name != "Harbor / " + Names[rank]) return null;
                if (!attempted[rank]) {
                    attempted[rank] = true;
                    var asset = Resources.Load<TextAsset>("Harbor/" + Names[rank]);
                    if (asset) skins[rank] = Read(asset.bytes, rank);
                }
                var mesh = skins[rank];
                if (!mesh || mesh.vertexCount != filter.sharedMesh.vertexCount || mesh.subMeshCount != filter.sharedMesh.subMeshCount) return null;
                return new PoseRig(model, source, mesh, rank);
            }
            static Mesh Read(byte[] bytes, int rank) {
                var rows = Runs[rank];
                int count = 0;
                foreach (var row in rows) count += row[0];
                if (bytes.Length < 8 || count > 65535) return null;
                using var stream = new MemoryStream(bytes, false);
                using var reader = new BinaryReader(stream);
                if (reader.ReadUInt32() != 0x31524248 || reader.ReadInt32() != rows.Length) return null;
                var positions = new List<Vector3>(count); var normals = new List<Vector3>(count);
                var uv = new List<Vector2>(count); var weights = new BoneWeight[count];
                var faces = new int[rows.Length][];
                for (int i=0; i<rows.Length; i++) {
                    int start = positions.Count, size = 0;
                    var row = rows[i];
                    for (int j=3; j<row.Length; j+=2) size += 3*row[j];
                    if (stream.Length-stream.Position < 44+32*row[0]+2*size) return null;
                    stream.Position += 36; // keep Harbor's existing material slots
                    if (reader.ReadInt32() != row[0] || reader.ReadInt32() != size) return null;
                    for (int v=0; v<row[0]; v++) {
                        positions.Add(new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
                        normals.Add(new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
                        uv.Add(new Vector2(reader.ReadSingle(),reader.ReadSingle()));
                    }
                    var indices = faces[i] = new int[size];
                    uint check = 2166136261;
                    int at = 0;
                    for (int j=2; j<row.Length; j+=2) {
                        int end = at+3*row[j+1];
                        var weight = new BoneWeight { boneIndex0=row[j], weight0=1 };
                        for (; at<end; at++) {
                            var index = reader.ReadUInt16();
                            if (index >= row[0]) return null;
                            check = unchecked((check ^ index)*16777619u);
                            indices[at] = start+index; weights[start+index] = weight;
                        }
                    }
                    if (unchecked((int)check) != row[1]) return null;
                }
                if (stream.Position != stream.Length) return null;
                var mesh = new Mesh { name = "PoseRig / " + Names[rank] };
                mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0,uv);
                mesh.subMeshCount = faces.Length;
                for (int i=0; i<faces.Length; i++) mesh.SetTriangles(faces[i],i,false);
                var bind = new Matrix4x4[Count];
                for (int i=0; i<Count; i++) bind[i] = Matrix4x4.identity;
                mesh.bindposes = bind; mesh.boneWeights = weights;
                mesh.RecalculateBounds(); mesh.RecalculateTangents();
                return mesh;
            }
            internal void Dispose() {
                for (int i=0; i<skins.Length; i++) {
                    if (skins[i]) Object.Destroy(skins[i]);
                    skins[i] = null; attempted[i] = false;
                }
            }
        }

        readonly int rank;
        readonly MeshRenderer source;
        readonly GameObject item;
        readonly Transform[] bones = new Transform[Count];
        bool active;
        PoseRig(Transform model, MeshRenderer source, Mesh mesh, int rank) {
            this.source = source; this.rank = rank;
            item = new GameObject("PoseRig") { layer=model.gameObject.layer };
            item.SetActive(false); item.transform.SetParent(model,false);
            bones[0] = item.transform;
            for (int i=1; i<Count; i++) {
                bones[i] = new GameObject("Joint " + i).transform;
                bones[i].SetParent(item.transform,false);
            }
            var skin = item.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh; skin.sharedMaterials = source.sharedMaterials;
            skin.quality = SkinQuality.Bone1; skin.bones = bones; skin.rootBone = item.transform;
            skin.localBounds = new Bounds(new Vector3(0,1,0),Vector3.one*3.7f);
            skin.shadowCastingMode = source.shadowCastingMode; skin.receiveShadows = source.receiveShadows;
        }
        internal void Release() {
            if (active && source) source.enabled = true;
            if (!item) return;
            item.SetActive(false); item.transform.SetParent(null,false); Object.Destroy(item);
        }
        static Quaternion Turn(float x, float y=0, float z=0) => Quaternion.Euler(x*Rad2Deg,y*Rad2Deg,z*Rad2Deg);
        static float Ease(float t) { t=Clamp01(t); return t*t*(3-2*t); }
        // Identity bind matrices; each transform is a direct model-space map.
        void Place(int id, Vector3 pivot, Vector3 at, Quaternion q, float scale=1) {
            var bone = bones[id];
            bone.localPosition = at - q*pivot*scale; bone.localRotation = q; bone.localScale = Vector3.one*scale;
        }
        void Span(int id, Vector3 a, Vector3 b, Vector3 start, Vector3 end) {
            var u=b-a; var v=end-start;
            // Share residual reach between the overlapping cuffs; don't inflate armour.
            float reach=v.magnitude/u.magnitude, scale=Clamp(reach,.94f,1.06f);
            var seat=start+v*(.5f*(1-scale/reach));
            Place(id,a,seat,Quaternion.FromToRotation(u,v),scale);
        }
        void Leg(int s, float w, float lead, float lift, Quaternion level) {
            int i=s<0?1:4;
            float z=s*(rank==1 ? -.076f : .092f);
            var hip=new Vector3(.087f*s,.922f,-.024f); var knee=new Vector3(.148f*s,.536f,z+.024f);
            var ankle=new Vector3(s*(rank>0 ? .168f : .181f),.16f,z);
            var foot=level*new Vector3(ankle.x,.16f+.16f*lift,z*(1-w)+.35f*lead);
            var bent=knee+(foot-ankle)*.5f; bent.z+=.22f*lift;
            Span(i,hip,knee,hip,bent); Span(i+1,knee,ankle,bent,foot);
            Place(i+2,ankle,foot,level);
            var hem=new Vector3(.1f*s,.981f,0);
            if (rank>0) Place(s<0 ? 13 : 14,hem,hem,Turn(-.32f*lead-.12f*lift));
            if (s<0) {
                var sash=new Vector3(-.107f,.925f,.152f);
                Place(15,sash,sash,Turn(-.52f*Max(0,lead)-.46f*lift));
            }
        }
        void Arm(int s, float lead, float cut, float u, float gun, float kick, Vector3 aim) {
            int i=s<0?7:10;
            var upper=new Vector3(.238f*s,1.321f,-.003f); var elbow=new Vector3(.323f*s,1.078f,s>0 ? .016f : -.024f);
            var hand=s>0 ? new Vector3(.394f,.924f,.247f) : rank>0 ?
                new Vector3(-.368f,rank==2 ? .982f : 1.044f,.254f) : new Vector3(-.353f,.87f,.144f);
            float blade=s>0?cut:0, raise=s<0?gun:0;
            float reach=blade*(.22f+.94f*u)+raise*(.94f-.25f*kick);
            var shoulder=Turn(.53f*lead-reach+(s<0 ? .31f*cut : 0),0,.19f*blade);
            Place(i,upper,upper,shoulder);
            var pivot=upper+shoulder*(elbow-upper);
            var forearm=Turn(.34f*lead+blade*(-.95f+.48f*u)-raise*(.32f+.34f*kick),blade*(.44f-.86f*u)+.24f*raise);
            Place(i+1,elbow,pivot,forearm); pivot+=forearm*(hand-elbow);
            var q=Turn(.21f*lead-.52f*raise+blade*(-.31f+.3f*u),blade*(.45f-1.62f*u),blade*(.72f-.39f*u));
            var delta=aim-pivot;
            if (raise>0 && rank>0 && delta.sqrMagnitude>.12f) {
                // Aim from the 111 mm-high bore, not the grip.
                float run=Sqrt(delta.sqrMagnitude-.111f*.111f)-.307f;
                var ray=Muzzles[rank]-hand+Bore[rank]*run;
                q=Quaternion.Slerp(q,Quaternion.FromToRotation(ray,delta),raise);
            }
            Place(i+2,hand,pivot,q);
        }
        internal Vector3 Weapon(Vector3 point, bool gun) {
            if (!active) return point;
            var wrist=bones[gun ? 9 : 12];
            return wrist.localPosition+wrist.localRotation*point;
        }
        internal void Pose(float w, float stride, float pitch, float roll, float age, bool shot, Vector3 aim) {
            float u=Ease(age/.145f), cut=shot ? 0 : 1-Ease((age-.145f)/.2f);
            float gun=shot ? 1-Ease((age-.17f)/.17f) : 0;
            bool moving=w>.008f || cut+gun>0;
            if (moving != active) { active=moving; source.enabled=!active; item.SetActive(active); }
            if (!active) return;
            var level=Quaternion.Inverse(Turn(pitch,0,roll));
            float lead=w*Sin(stride), lift=Cos(stride);
            float lunge=lead+(1-w)*.51f*cut*u, swing=lead*(1-cut-gun);
            Leg(-1,w,-lunge,w*Pow(Max(0,-lift),2),level); Leg(1,w,lunge,w*Pow(Max(0,lift),2),level);
            Arm(-1,-swing,cut,u,gun,Pow(Max(0,1-age/.19f),2),aim); Arm(1,swing,cut,u,0,0,aim);
        }
    }
}
