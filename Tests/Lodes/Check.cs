// Compile the GameObject adapter, execute only its managed mesh generation and the actual belt rules.
using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using Solar;

class Check {
    static void Main(string[] args) {
        var w = new World();
        w.SeedBelt();
        foreach (var n in w.nodes) {
            var model = Lodes.Build(n.gold,n.id);
            if (model.Parts.Length != 3 || model.Parts.Any(part => part.Count == 0 || part.Count%3 != 0))
                throw new Exception("Need three triangle batches");
            var radius = model.Parts.SelectMany(p => p).Max(p => p.magnitude);
            if (Math.Abs(radius-1)>1e-6) throw new Exception($"Unexpected tip radius {radius}");
        }
        Console.WriteLine($"Managed lodes: {w.nodes.Count} real deposits.");
        if (args.Length == 0) return;
        File.WriteAllText(Path.Combine(args[0],"belt.json"),JsonSerializer.Serialize(w.nodes.Select(n => new { n.id, n.gold, n.duration })));
        using (var tex = new BinaryWriter(File.Create(Path.Combine(args[0],"crystal.bin")))) {
            foreach(var pixel in Lodes.Cleavage()) {
                tex.Write(pixel.r);tex.Write(pixel.g);tex.Write(pixel.b);tex.Write(pixel.a);
            }
        }
        using var dump = new BinaryWriter(File.Create(Path.Combine(args[0],"unity.bin")));
        for (int key=0;key<16;key++) {
            var shape=Lodes.Build(key>=8,key%8);
            var repeated=Lodes.Build(key>=8,key%8-2048);
            int i=0;
            foreach(var part in shape.Parts) dump.Write(part.Count);
            for(int slot=0;slot<3;slot++) {
                if (!shape.Parts[slot].SequenceEqual(repeated.Parts[slot])) throw new Exception("Seed drift");
                foreach (var v in shape.Parts[slot]) {
                    dump.Write(v.x);dump.Write(v.y);dump.Write(v.z);
                    var uv=shape.UV[i++];dump.Write(uv.x);dump.Write(uv.y);
                }
            }
        }
    }
}
