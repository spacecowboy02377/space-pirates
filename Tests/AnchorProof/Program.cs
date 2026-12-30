// The unmodified delivery must pass before any negative control counts. Only JSON
// in memory is mutated; every call uses FleetMesh.Create and the real simulation.
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

static class AnchorProof
{
    static int Main()
    {
        var fleet = JsonNode.Parse(File.ReadAllBytes("Art/Anchors/fleet.json"));
        int rejected = 0, accepted = 0;
        foreach (int design in new[] { 2, 5, 10, 24 })
        {
            string key = $"{design:00}";
            var original = fleet[key];
            MeshParity.Check(design);
            AnchorCheck.Verify(design, JsonSerializer.SerializeToElement(original), TextWriter.Null);

            void Reject(string test, Action<JsonNode> corrupt)
            {
                var hull = original.DeepClone();
                corrupt(hull);
                try { AnchorCheck.Verify(design, JsonSerializer.SerializeToElement(hull), TextWriter.Null); }
                catch (InvalidDataException e) when (e.Message.StartsWith(key + " ", StringComparison.Ordinal))
                {
                    rejected++;
                    return;
                }
                Console.Error.WriteLine($"FAIL {key} accepted {test}");
                accepted++;
            }

            Reject("wrong gun slot", h => h["guns"][0]["slot"] = 1);
            Reject("wrong gun side", h => h["guns"][1]["side"] = -1);
            Reject("incorrect gun axis", h => h["guns"][0]["direction"] = new JsonArray(-1, 0, 0));
            Reject("incorrect gun width", h => h["guns"][3]["size"][0] = .1);
            Reject("incorrect gun station", h => h["guns"][7]["seat"][0] = 0);
            if (design == 5)
            {
                Reject("gallery on wrong skin", h => h["guns"][0]["mesh"] = "Bow_iron");
                Reject("0.2 mm gallery drift", h => h["guns"][0]["center"][0] = h["guns"][0]["center"][0].GetValue<double>() + .0002);
            }
            Reject("missing trim", h => h["trim"].AsArray().RemoveAt(3));
            Reject("duplicate trim", h => h["trim"][1] = h["trim"][0].DeepClone());
            Reject("reversed trim yaw", h => h["trim"][0]["yaw"] = -1);
            Reject("reversed trim pitch", h => h["trim"][2]["pitch"] = 1);
            Reject("wrong trim direction", h => h["trim"][2]["direction"][2] = 0);
            Reject("trim behind guard or tip", h => h["trim"][2]["exit"] = h["trim"][2]["center"].DeepClone());
            Reject("1 mm exit drift", h => h["trim"][3]["exit"][2] = h["trim"][3]["exit"][2].GetValue<double>() + .001);
            Reject("wrong trim diameter", h => h["trim"][1]["size"][0] = .7);
            if (design != 24) Reject("wrong cone tip", h => h["trim"][0]["tipRadius"] = .05);
            Reject("duplicate starboard mouth", h => h["drives"][0] = h["drives"][1].DeepClone());
            Reject("wrong exhaust axis", h => h["drives"][0]["direction"][2] = 1);
            if (design == 24) Reject("missing louvre", h => h["drives"][1]["slats"].AsArray().RemoveAt(0));
            Reject("legacy fore lock", h => h["sailHits"][0]["aim"] = new JsonArray(0, 11, 6));
            Reject("40 micron local drift", h => h["sailHits"][1]["aim"][0] = h["sailHits"][1]["aim"][0].GetValue<double>() + .00004);
            Reject("wrong triangle", h => h["sailHits"][1]["triangle"] = 0);
            Reject("wrong normal", h => h["sails"][0]["direction"][0] = 0);
            Reject("wrong center", h => h["sails"][0]["center"][0] = 0);
            Reject("legacy aft lock", h => h["sailHits"][1]["aim"] = new JsonArray(0, 11, -6));
            Reject("missing aft lock", h => h["sailHits"].AsArray().RemoveAt(1));
            Reject("duplicate fore lock", h => h["sailHits"][1] = h["sailHits"][0].DeepClone());
            Reject("wrong face UV", h => h["sailHits"][0]["uv"][0] = 0);
            Reject("incorrect one-sided area", h => h["sails"][0]["area"] = 121);
            Reject("wrong cloth bounds", h => h["sails"][0]["max"][1] = 40);
            Reject("duplicate curtain", h => h["sails"].AsArray().Add(h["sails"][0].DeepClone()));
            if (design == 2)
            {
                // Forescythe is one sheet of 912 faces per winding. Both JSON
                // records still point at a real triangle with identical centroid/UV.
                Reject("matched reverse winding", h =>
                {
                    foreach (var mark in new[] { h["sails"][0], h["sailHits"][0] })
                    {
                        mark["triangle"] = mark["triangle"].GetValue<int>() + 912;
                        for (int i = 0; i < 3; i++) mark["direction"][i] = -mark["direction"][i].GetValue<double>();
                    }
                });
                Reject("missing lower wing", h => h["sails"].AsArray().RemoveAt(1));
                Reject("mislabelled lower wing", h => h["sails"][1]["layer"] = "upper");
            }
        }
        Console.WriteLine($"AnchorProof: {rejected} rejected, {accepted} bad exports accepted");
        return accepted == 0 ? 0 : 1;
    }
}
