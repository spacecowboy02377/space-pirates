// Compile alongside the original Shipyard recording doubles, not a second scene API.
using System;
using System.Linq;
using Solar;
using UnityEngine;

class LodLoad
{
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    static GameObject[] Parts(GameObject ship) => ship.transform.children.SelectMany(p => p.transform.children).ToArray();

    static void Main()
    {
        string[] groups = { "Bow", "Hull", "Stern", "Keel", "Drive", "ForeSail", "AftSail" };
        foreach (int design in new[] { 2, 5, 10, 24 })
        {
            bool firstFar = design == 2 || design == 10;
            int before = Resources.reads;
            var first = FleetMesh.Create(design, firstFar);
            Check(Resources.reads == before + 1, "loaded unused tier");
            var near = FleetMesh.Create(design);
            var far = FleetMesh.Create(design, true);
            var repeat = FleetMesh.Create(design, true);
            var legacy = FleetMesh.Create(design, false);
            Check(near.name == far.name && Resources.reads == before + 2, "one load per design and tier");
            Check(Parts(first)[0].mf.sharedMesh == Parts(firstFar ? far : near)[0].mf.sharedMesh, "cold cache");
            Check(Parts(near)[0].mf.sharedMesh == Parts(legacy)[0].mf.sharedMesh, "default is near");
            Check(far.transform.children.Select(p => p.name).SequenceEqual(groups), "damage roots");
            var parts = Parts(far);
            Check(!parts.Select(p => p.mf.sharedMesh).Intersect(Parts(near).Select(p => p.mf.sharedMesh)).Any(), "mixed tiers");
            foreach (var root in far.transform.children)
            {
                var sibling = repeat.transform.children.Single(p => p.name == root.name);
                Check(root != sibling && root.transform.children.Count > 0, "independent pivot");
                foreach (var part in root.transform.children)
                {
                    var other = sibling.transform.children.Single(p => p.name == part.name);
                    var mat = part.mr.sharedMaterial;
                    Check(part != other && part.mf.sharedMesh == other.mf.sharedMesh && mat == other.mr.sharedMaterial, "asset sharing");
                    Check(mat.glowFollowsPaint == part.name.StartsWith("Curtain_"), "distant sail emission");
                    if (part.name.StartsWith("Curtain_") || part.name.StartsWith("Colours_") || part.name.EndsWith("_laminate"))
                    {
                        Check(mat.key == (part.name.EndsWith("_laminate") ? "metal" : "cloth"), "finish");
                        Check(mat.copied && mat.maps.Count == 3 && mat.maps["_BaseColorMap"].name.StartsWith($"FleetLOD/{design:00}_"), "embedded albedo");
                    }
                }
            }
            Console.WriteLine("{0:00} {1} {2} {3}", design, parts.Length,
                parts.Sum(p => p.mf.sharedMesh.triangles.Length / 3), parts.Sum(p => p.mf.sharedMesh.vertices.Length));
        }
        try { FleetMesh.Create(3, true); throw new Exception("invalid design accepted"); }
        catch (ArgumentOutOfRangeException) { Check(Resources.reads == 8, "invalid design read a resource"); }
    }
}
