using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Solar
{
    /// <summary>One static renderer per damage root; shared assets never reference a vessel.</summary>
    public static class Heraldry
    {
        const string Mount = "Heraldry";
        static readonly string[] Sides = { "Bow", "Stern" };
        static readonly Dictionary<int, Part[]> Cache = new Dictionary<int, Part[]>();

        sealed class Part
        {
            public Mesh Mesh;
            public Material[] Materials;
        }

        /// <summary>Call on a FleetMesh instance on the main thread, before or after posing it.</summary>
        public static void Attach(GameObject vessel, int design)
        {
            if (!Cache.TryGetValue(design, out var kit))
            {
                var file = Resources.Load<TextAsset>("Heraldry/" + design.ToString("00", CultureInfo.InvariantCulture));
                if (file == null) return; // Unbaked development checkout.
                Cache[design] = kit = Read(file.bytes, design);
            }
            for (int i = 0; i < Sides.Length; i++)
            {
                var root = vessel.transform.Find(Sides[i]);
                if (root == null) continue;
                var existing = root.Find(Mount);
                var part = kit[i];
                if (part == null) { Remove(existing); continue; }
                if (existing != null && existing.gameObject.GetComponent<MeshFilter>().sharedMesh == part.Mesh) continue;
                Remove(existing);
                var node = new GameObject(Mount);
                node.transform.SetParent(root, false);
                node.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                node.AddComponent<MeshRenderer>().sharedMaterials = part.Materials;
            }
        }

        public static void Detach(GameObject vessel)
        {
            foreach (string side in Sides)
            {
                var root = vessel.transform.Find(side);
                if (root != null) Remove(root.Find(Mount));
            }
        }

        static void Remove(Transform node)
        {
            if (node == null) return;
            node.gameObject.SetActive(false);
            node.SetParent(null, false); // Destroy is deferred; permit a re-fit this frame.
            Object.Destroy(node.gameObject);
        }

        /// <summary>Only at teardown, after all vessels are gone. Finish owns its materials.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearCache()
        {
            foreach (var kit in Cache.Values)
                foreach (var part in kit)
                    if (part != null && part.Mesh != null) Object.Destroy(part.Mesh);
            Cache.Clear();
        }

        static Part[] Read(byte[] data, int design)
        {
            using var stream = new MemoryStream(data, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x31524348 || reader.ReadInt32() != design)
                throw new InvalidDataException("Wrong HCR1 crest: " + design);
            var kit = new Part[Sides.Length];
            try
            {
                for (int i = 0; i < kit.Length; i++) kit[i] = ReadPart(reader, design + " / " + Sides[i]);
                if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected HCR1 length");
                return kit;
            }
            catch
            {
                foreach (var part in kit) if (part != null) Object.Destroy(part.Mesh);
                throw;
            }
        }

        static Part ReadPart(BinaryReader reader, string name)
        {
            Stream stream = reader.BaseStream;
            int count = reader.ReadInt32(), groups = reader.ReadInt32();
            if (count == 0 && groups == 0) return null;
            if (count <= 0 || groups <= 0 || count * 18L + groups * 24L > stream.Length - stream.Position)
                throw new InvalidDataException("Invalid crest layout: " + name);
            var materials = new Material[groups];
            var sizes = new int[groups];
            long indices = 0;
            for (int i = 0; i < groups; i++)
            {
                var rgb = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                float metallic = reader.ReadSingle(), roughness = reader.ReadSingle();
                sizes[i] = reader.ReadInt32();
                if (sizes[i] <= 0 || sizes[i] % 3 != 0) throw new InvalidDataException("Invalid crest triangles: " + name);
                indices += sizes[i];
                // glTF factors are linear. An untextured Finish avoids binding UV-dependent maps.
                materials[i] = Finish.Get("heraldry", rgb.gamma, metallic, 1f - roughness, Color.black);
            }
            bool wide = count >= 65536;
            if (count * 18L + indices * (wide ? 4L : 2L) > stream.Length - stream.Position)
                throw new InvalidDataException("Truncated crest: " + name);
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            // The web GLB mirrors Shipyard's X axis. Undo it once, including triangle order.
            for (int i = 0; i < count; i++)
                vertices[i] = new Vector3(-reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++)
                normals[i] = new Vector3(-reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f);
            stream.Position = (stream.Position + 3) & ~3L;
            var faces = new int[groups][];
            int Index()
            {
                int index = wide ? reader.ReadInt32() : reader.ReadUInt16();
                if ((uint)index >= count) throw new InvalidDataException("Invalid crest index: " + name);
                return index;
            }
            for (int i = 0; i < groups; i++)
            {
                var triangles = faces[i] = new int[sizes[i]];
                for (int j = 0; j < triangles.Length; j += 3)
                {
                    triangles[j] = Index();
                    triangles[j + 2] = Index();
                    triangles[j + 1] = Index();
                }
            }
            stream.Position = (stream.Position + 3) & ~3L;
            var mesh = new Mesh { name = Mount + " / " + name, indexFormat = wide ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.subMeshCount = groups;
            for (int i = 0; i < groups; i++) mesh.SetTriangles(faces[i], i, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return new Part { Mesh = mesh, Materials = materials };
        }
    }
}
