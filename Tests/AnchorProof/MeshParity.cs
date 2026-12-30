// Check the shipped, packed Shipyard GLBs against what FleetMesh actually loaded.
// This is a geometry contract, not a glTF renderer or a second SCF2 decoder.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Solar;

static class MeshParity
{
    public static void Check(int design)
    {
        var ship = FleetMesh.Create(design);
        var parts = ship.transform.children.SelectMany(g => g.transform.children.Select(p =>
            (group: g.name, mesh: p.mf.sharedMesh))).ToDictionary(p => p.mesh.name);
        string label = $"{design:00}";
        void Need(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException($"{label} GLB/SCF2 {detail}");
        }
        using var file = new BinaryReader(File.OpenRead($"Art/Shipyard/Web/{design:00}.glb"));
        Need(file.ReadUInt32() == 0x46546c67 && file.ReadInt32() == 2 && file.ReadInt32() == file.BaseStream.Length, "header");
        int length = file.ReadInt32();
        Need(file.ReadUInt32() == 0x4e4f534a, "JSON header");
        using var doc = JsonDocument.Parse(file.ReadBytes(length));
        var root = doc.RootElement;
        var scene = root.GetProperty("scenes")[root.GetProperty("scene").GetInt32()];
        var nodes = root.GetProperty("nodes");
        var meshes = root.GetProperty("meshes");
        Need(scene.GetProperty("name").GetString() == ship.name && meshes.GetArrayLength() == parts.Count, "scene");
        foreach (var node in nodes.EnumerateArray())
            Need(!node.EnumerateObject().Any(p => p.Name is "matrix" or "scale" or "translation" or "rotation"), "node transform");
        int size = file.ReadInt32();
        Need(file.ReadUInt32() == 0x004e4942 && file.BaseStream.Length-file.BaseStream.Position == size, "BIN header");
        var bytes = file.ReadBytes(size);

        ReadOnlySpan<byte> Packed(JsonElement index, string type, int component, int count, int stride)
        {
            var a = root.GetProperty("accessors")[index.GetInt32()];
            var view = root.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            Need(a.GetProperty("type").GetString() == type && a.GetProperty("componentType").GetInt32() == component &&
                 a.GetProperty("count").GetInt32() == count && !a.TryGetProperty("sparse", out _) &&
                 (!a.TryGetProperty("byteOffset", out var offset) || offset.GetInt32() == 0) &&
                 view.GetProperty("buffer").GetInt32() == 0 && !view.TryGetProperty("byteStride", out _) &&
                 view.GetProperty("byteLength").GetInt32() == count*stride, "accessor " + index);
            return bytes.AsSpan(view.GetProperty("byteOffset").GetInt32(), count*stride);
        }

        int vertices = 0, triangles = 0;
        foreach (var id in scene.GetProperty("nodes").EnumerateArray())
        {
            var group = nodes[id.GetInt32()];
            foreach (var child in group.GetProperty("children").EnumerateArray())
            {
                var node = nodes[child.GetInt32()];
                var entry = meshes[node.GetProperty("mesh").GetInt32()];
                string name = node.GetProperty("name").GetString();
                label = $"{design:00} {name}";
                Need(parts.Remove(name, out var part) && part.group == group.GetProperty("name").GetString() &&
                     entry.GetProperty("name").GetString() == name, "hierarchy");
                var m = part.mesh;
                var primitive = entry.GetProperty("primitives").EnumerateArray().Single();
                Need(!primitive.TryGetProperty("mode", out var mode) || mode.GetInt32() == 4, "not triangles");
                var attrs = primitive.GetProperty("attributes");
                int count = m.vertices.Length;
                ReadOnlySpan<float> Read(string field, int width) => MemoryMarshal.Cast<byte,float>(
                    Packed(attrs.GetProperty(field), "VEC"+width, 5126, count, width*4));
                var p = Read("POSITION",3); var n = Read("NORMAL",3);
                var t = Read("TANGENT",4); var uv = Read("TEXCOORD_0",2);
                for (int i = 0; i < count; i++)
                {
                    var v = m.vertices[i]; var normal = m.normals[i]; var tan = m.tangents[i];
                    Need(p[3*i] == -v.x && p[3*i+1] == v.y && p[3*i+2] == v.z, "position");
                    Need(n[3*i] == -normal.x && n[3*i+1] == normal.y && n[3*i+2] == normal.z, "normal");
                    Need(t[4*i] == -tan.x && t[4*i+1] == tan.y && t[4*i+2] == tan.z && t[4*i+3] == tan.w, "tangent");
                    Need(uv[2*i] == m.uv[i].x && uv[2*i+1] == 1-m.uv[i].y, "UV");
                }
                bool wide = count >= 65536;
                var ix = Packed(primitive.GetProperty("indices"), "SCALAR", wide ? 5125 : 5123, m.triangles.Length, wide ? 4 : 2);
                for (int i = 0; i < m.triangles.Length; i++)
                {
                    int reflected = i%3 == 0 ? i : i%3 == 1 ? i+1 : i-1;
                    int actual = wide ? BitConverter.ToInt32(ix[(4*i)..]) : BitConverter.ToUInt16(ix[(2*i)..]);
                    Need(actual == m.triangles[reflected], "winding");
                }
                vertices += count;
                triangles += m.triangles.Length/3;
            }
        }
        Need(parts.Count == 0, "missing batches");
        Console.WriteLine($"{design:00} SCF2/GLB: {meshes.GetArrayLength()} batches, {vertices} vertices, {triangles} triangles matched");
    }
}
