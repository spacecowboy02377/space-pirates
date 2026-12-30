using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Solar
{
    /// <summary>Shared immutable render assets; each call creates independent damage roots.</summary>
    public static class FleetMesh
    {
        static readonly string[] Groups = { "Bow", "Hull", "Stern", "Keel", "Drive", "ForeSail", "AftSail" };
        static readonly string[] Maps = { "_BaseColorMap", "_BaseMap", "_MainTex" };
        static readonly Dictionary<(int design, bool distant), Tier> Cache = new();

        struct Batch
        {
            public int Group, Slot;
            public Mesh Mesh;
        }

        struct Surface
        {
            public Material Material;
            public Texture2D Canvas;
            // An unloaded canvas compares equal to null but its paint is still ours.
            public bool Painted => !ReferenceEquals(Canvas, null);
            public bool Ready => Material != null && (!Painted || Canvas != null);
        }

        // One mesh per batch and at most one private paint/map pair per slot.
        // A Finish can be shared by many tiers and is never ours to release.
        sealed class Tier : IDisposable
        {
            public readonly Batch[] Batches;
            public readonly Surface[] Surfaces;

            public Tier(int batches, int materials)
            {
                Batches = new Batch[batches];
                Surfaces = new Surface[materials];
            }

            public bool Ready()
            {
                foreach (var batch in Batches) if (batch.Mesh == null) return false;
                foreach (var surface in Surfaces) if (!surface.Ready) return false;
                return true;
            }

            // SCF2 slots are fixed per design/tier. Transfer only after a complete
            // reload so failure cannot retire the geometry of an existing twin.
            public void KeepLive(Tier prior)
            {
                if (prior.Batches.Length != Batches.Length || prior.Surfaces.Length != Surfaces.Length) return;
                for (int i = 0; i < Batches.Length; ++i)
                    if (prior.Batches[i].Mesh != null)
                        (Batches[i].Mesh, prior.Batches[i].Mesh) = (prior.Batches[i].Mesh, Batches[i].Mesh);
                for (int i = 0; i < Surfaces.Length; ++i)
                    if (prior.Surfaces[i].Ready)
                        (Surfaces[i], prior.Surfaces[i]) = (prior.Surfaces[i], Surfaces[i]);
            }

            public void Dispose()
            {
                foreach (var batch in Batches) if (batch.Mesh != null) Object.Destroy(batch.Mesh);
                foreach (var surface in Surfaces)
                {
                    if (!surface.Painted) continue;
                    if (surface.Material != null) Object.Destroy(surface.Material);
                    if (surface.Canvas != null) Object.Destroy(surface.Canvas);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach (var tier in Cache.Values) tier.Dispose();
            Cache.Clear();
        }

        /// <summary>Design 2, 5, 10 or 24. Unity metres; +Z bow, +Y up, deck at y=2.</summary>
        public static GameObject Create(int design) => Create(design, false);

        /// <summary>Load only the requested tier; both use the same origin and damage pivots.</summary>
        public static GameObject Create(int design, bool distant)
        {
            string name;
            switch (design)
            {
                case 2: name = "Keelwing"; break;
                case 5: name = "Silk Knife"; break;
                case 10: name = "Shearwater"; break;
                case 24: name = "Secondhand Ghost"; break;
                default: throw new ArgumentOutOfRangeException(nameof(design), design, "Expected 2, 5, 10 or 24.");
            }

            var key = (design, distant);
            if (!Cache.TryGetValue(key, out var tier) || !tier.Ready())
            {
                var next = Load(design, distant);
                if (tier != null) next.KeepLive(tier);
                tier?.Dispose();
                Cache[key] = tier = next;
            }
            var ship = new GameObject(name);
            var roots = new Transform[Groups.Length];
            for (int i = 0; i < Groups.Length; ++i)
            {
                roots[i] = new GameObject(Groups[i]).transform;
                roots[i].SetParent(ship.transform, false);
            }
            foreach (var b in tier.Batches)
            {
                var part = new GameObject(b.Mesh.name);
                part.transform.SetParent(roots[b.Group], false);
                part.AddComponent<MeshFilter>().sharedMesh = b.Mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = tier.Surfaces[b.Slot].Material;
            }
            return ship;
        }

        static Tier Load(int design, bool distant)
        {
            string path = (distant ? "FleetLOD/" : "Fleet/") + design.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            TextAsset file = Resources.Load<TextAsset>(path);
            if (file == null) throw new FileNotFoundException("Missing ship mesh in Resources/" + path + ".bytes");
            using (var reader = new BinaryReader(new MemoryStream(file.bytes, false)))
            {
                // SCF2: little endian. Short ASCII identifiers use BinaryReader's length prefix.
                if (reader.ReadUInt32() != 0x32464353 || reader.ReadInt32() != design)
                    throw new InvalidDataException("Wrong fleet format or ship number: " + path);
                int materialCount = Count(reader, 255);
                int batchCount = Count(reader, 256);
                var tier = new Tier(batchCount, materialCount);
                try
                {
                    for (int i = 0; i < materialCount; ++i) ReadMaterial(reader, path, i, ref tier.Surfaces[i]);
                    for (int i = 0; i < batchCount; ++i)
                    {
                        int group = reader.ReadByte(), material = reader.ReadByte();
                        if (group >= Groups.Length || material >= materialCount) throw new InvalidDataException("Invalid fleet batch.");
                        tier.Batches[i] = new Batch { Group = group, Slot = material };
                        ReadMesh(reader, out tier.Batches[i].Mesh);
                    }
                    if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Unexpected trailing fleet data.");
                    return tier;
                }
                catch { tier.Dispose(); throw; }
            }
        }

        static int Count(BinaryReader reader, int limit)
        {
            int value = reader.ReadInt32();
            if (value <= 0 || value > limit) throw new InvalidDataException("Invalid fleet record size.");
            return value;
        }

        static Color ReadColor(BinaryReader reader)
        {
            return new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), 1f);
        }

        static void ReadMaterial(BinaryReader reader, string path, int slot, ref Surface surface)
        {
            string key = reader.ReadString();
            Color tint = ReadColor(reader);
            float metallic = reader.ReadSingle(), smoothness = reader.ReadSingle();
            Color emission = ReadColor(reader);
            var finish = Solar.Finish.Get(key, tint, metallic, smoothness, emission);
            int size = reader.ReadInt32();
            if (size == 0) { surface.Material = finish; return; }
            if (size < 0 || size > 16777216) throw new InvalidDataException("Invalid canvas bitmap size.");
            var map = surface.Canvas = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
            if (!map.LoadImage(reader.ReadBytes(size), true)) throw new InvalidDataException("Invalid canvas PNG: " + path);
            map.name = path + "_Canvas_" + slot;
            map.wrapMode = TextureWrapMode.Clamp;
            map.filterMode = FilterMode.Trilinear;
            map.anisoLevel = 4;
            var painted = surface.Material = new Material(finish);
            painted.name = map.name;
            foreach (string property in Maps)
                if (painted.HasProperty(property)) painted.SetTexture(property, map);
            // The GLB uses the same dye for colour and glow. Reuse HDRP's sampled
            // albedo so the dark threads stay dark without a second texture fetch.
            if (key == "cloth" && (emission.r > 0f || emission.g > 0f || emission.b > 0f))
                painted.SetFloat("_AlbedoAffectEmissive", 1f);
        }

        static void ReadMesh(BinaryReader reader, out Mesh mesh)
        {
            string name = reader.ReadString();
            int count = Count(reader, 1000000), indexCount = Count(reader, 6000000);
            if (indexCount % 3 != 0) throw new InvalidDataException("Fleet triangle count is not integral.");
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var tangents = new Vector4[count];
            var uv = new Vector2[count];
            // A bulk read avoids twelve virtual stream reads per vertex on the main thread.
            var data = new float[count * 12];
            int length = data.Length * sizeof(float);
            Buffer.BlockCopy(reader.ReadBytes(length), 0, data, 0, length);
            for (int i = 0, a = 0; i < count; ++i, a += 12)
            {
                vertices[i] = new Vector3(data[a], data[a+1], data[a+2]);
                normals[i] = new Vector3(data[a+3], data[a+4], data[a+5]);
                tangents[i] = new Vector4(data[a+6], data[a+7], data[a+8], data[a+9]);
                uv[i] = new Vector2(data[a+10], data[a+11]);
            }
            bool wide = count >= 65536;
            var triangles = new int[indexCount];
            for (int i = 0; i < indexCount; ++i)
            {
                int index = wide ? reader.ReadInt32() : reader.ReadUInt16();
                if (index < 0 || index >= count) throw new InvalidDataException("Invalid fleet vertex index.");
                triangles[i] = index;
            }
            mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = wide ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }
    }
}
