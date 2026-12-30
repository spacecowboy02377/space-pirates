using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Solar
{
    /// <summary>Static, metres, +Y up, +Z forward. Call on the main thread. Instances share GPU assets.</summary>
    public static class Harbor
    {
        private static readonly string[] Finishes = { "metal", "gold", "wood", "cloth", "glass" };
        private static readonly Dictionary<string, Model> Cache = new Dictionary<string, Model>(StringComparer.Ordinal);

        private sealed class Model
        {
            internal Mesh Mesh;
            internal Material[] Materials;

            internal bool Ready()
            {
                if (!Mesh) return false;
                foreach (var material in Materials) if (!material) return false;
                return true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (var model in Cache.Values) if (model.Mesh) UnityEngine.Object.Destroy(model.Mesh);
            Cache.Clear();
        }

        /// <summary>Returns an unparented instance of Captain, Officer, Crew, Port or Market. No scripts or colliders.</summary>
        public static GameObject Create(string model)
        {
            switch (model)
            {
                case "Captain": case "Officer": case "Crew": case "Port": case "Market": break;
                default: throw new ArgumentException("Unknown harbor model: " + model, "model");
            }
            Model data;
            if (!Cache.TryGetValue(model, out data) || !data.Ready())
            {
                var asset = Resources.Load<TextAsset>("Harbor/" + model);
                if (!asset) throw new FileNotFoundException("Missing Resources/Harbor/" + model + ".bytes");
                using (var stream = new MemoryStream(asset.bytes, false))
                using (var reader = new BinaryReader(stream))
                    data = Read(reader, model, data?.Mesh);
                Cache[model] = data;
            }
            var instance = new GameObject(model);
            instance.AddComponent<MeshFilter>().sharedMesh = data.Mesh;
            instance.AddComponent<MeshRenderer>().sharedMaterials = data.Materials;
            return instance;
        }

        private static Color ReadRgb(BinaryReader reader)
        {
            return new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        // HBR1: material batches have independent 16-bit index spaces, even for a large combined mesh.
        private static Model Read(BinaryReader reader, string name, Mesh existing)
        {
            Stream stream = reader.BaseStream;
            if (stream.Length < 8 || reader.ReadUInt32() != 0x31524248) throw new InvalidDataException("Expected HBR1: " + name);
            int count = reader.ReadInt32();
            if (count < 1 || count > 32) throw new InvalidDataException("Invalid harbor batch count");
            var materials = new Material[count];
            var indices = new int[count][];
            var baseVertex = new int[count];
            int capacity = (int)(stream.Length / 32);
            var positions = new List<Vector3>(capacity);
            var normals = new List<Vector3>(capacity);
            var uv = new List<Vector2>(capacity);
            for (int i = 0; i < count; i++)
            {
                if (stream.Length - stream.Position < 44) throw new InvalidDataException("Missing harbor material");
                int key = reader.ReadInt32();
                Color tint = ReadRgb(reader);
                float metal = reader.ReadSingle(), smoothness = reader.ReadSingle();
                Color emission = ReadRgb(reader);
                int points = reader.ReadInt32(), elements = reader.ReadInt32();
                if (key < 0 || key >= Finishes.Length || points < 3 || points > 65535 || elements < 3 ||
                    elements % 3 != 0 || 32L * points + 2L * elements > stream.Length - stream.Position)
                    throw new InvalidDataException("Invalid harbor batch: " + name);
                baseVertex[i] = positions.Count;
                for (int j = 0; j < points; j++)
                {
                    positions.Add(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                    normals.Add(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                    uv.Add(new Vector2(reader.ReadSingle(), reader.ReadSingle()));
                }
                int[] faces = indices[i] = new int[elements];
                for (int j = 0; j < elements; j++)
                {
                    int vertex = reader.ReadUInt16();
                    if (vertex >= points) throw new InvalidDataException("Harbor index out of bounds");
                    faces[j] = vertex;
                }
                materials[i] = Finish.Get(Finishes[key], tint, metal, smoothness, emission);
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing harbor data");
            // Refresh missing finishes without orphaning geometry shared by earlier instances.
            if (existing) return new Model { Mesh = existing, Materials = materials };
            var mesh = new Mesh();
            try
            {
                mesh.name = "Harbor / " + name;
                mesh.indexFormat = IndexFormat.UInt16;
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = count;
                for (int i = 0; i < count; i++) mesh.SetTriangles(indices[i], i, false, baseVertex[i]);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents(); // Finish uses tangent-space surface normals.
                mesh.UploadMeshData(true);
                return new Model { Mesh = mesh, Materials = materials };
            }
            catch { UnityEngine.Object.Destroy(mesh); throw; }
        }
    }
}
