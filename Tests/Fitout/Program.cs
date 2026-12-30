using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;

static partial class Checks {
    static int failures;
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };
    static void Require(bool ok, string reason) {
        if (ok) return;
        failures++;
        Console.WriteLine("FAIL: " + reason);
    }

    static void VerifyExport(string directory, string layer, List<Fitting> parts, int limit) {
        var data = File.ReadAllText(Path.Combine(directory, layer + ".json"));
        Require(JsonSerializer.Serialize(parts, Json) == data, layer + " does not match Unity's fittings");
        var groups = parts.GroupBy(p => (p.surface, p.hex, p.glow)).ToList();
        int runs = 1 + parts.Zip(parts.Skip(1), (a,b) => (a.surface,a.hex,a.glow) != (b.surface,b.hex,b.glow)).Count(diff => diff);
        // Three: CylinderGeometry(16) with caps, BoxGeometry; Unity singleton mesh uses 16-bit indices.
        int triangles = parts.Sum(p => p.pipe ? 64 : 12);
        Console.WriteLine($"{layer}: {parts.Count} fittings, {groups.Count} materials, {runs} runs, {triangles} Flight triangles");
        Require(runs == groups.Count, layer + " has fragmented material keys");
        Require(groups.Count <= limit, layer + " exceeds " + limit + " material draws");
        Require(groups.All(g => g.Sum(p => p.pipe ? 128 : 24) < 65535), layer + " exceeds Unity's combined vertex budget");
    }

    static int Main(string[] args) {
        if (args.Contains("--frames")) { Frames(); return 0; }
        string output = args.Length == 0 ? "Evidence/Fitout/Export" : args[0];
        var cabin = Compartment.Layout(); var deck = Compartment.Deck();
        VerifyExport(output, "cabin", cabin, 12);
        VerifyExport(output, "deck", deck, 7);
        VerifyExport(output, "robot", Compartment.Drone(), 7);
        Hatches(cabin, deck);
        Weather(deck);
        Broadside(cabin);
        Cabin(cabin);
        Console.WriteLine(failures == 0 ? "Fitout PASS" : $"Fitout FAIL ({failures})");
        return failures == 0 ? 0 : 1;
    }
}
