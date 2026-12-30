// Offline contract: unmodified FleetMesh and simulation, Shipyard's recording Unity types.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;

public static class AnchorCheck
{
    static V Vec(JsonElement item, string field = "center")
    {
        var x = item.GetProperty(field);
        return new V(x[0].GetSingle(), x[1].GetSingle(), x[2].GetSingle());
    }
    static V V3(Vector3 p) => new V(p.x, p.y, p.z);
    static void Check(bool valid, string text)
    {
        if (!valid) throw new InvalidDataException(text);
    }
    static void Close(V a, V b, string name) => Check(V.Distance(a, b) < .0001f, name);

    // A Shipyard cap is a fan of triangles sharing a hub. A vertex anywhere
    // on the same material is not sufficient evidence of a functioning port.
    static IEnumerable<(V hub, V axis, V[] rim)> Caps(Mesh m, int sides)
    {
        int[] ix = m.triangles;
        for (int i = 0, end; i < ix.Length; i = end)
        {
            end = i+3;
            while (end < ix.Length && ix[end] == ix[i]) end += 3;
            if (end-i != 3*sides) continue;
            var rim = new V[sides];
            for (int j = 0; j < sides; j++) rim[j] = V3(m.vertices[ix[i+3*j+1]]);
            yield return (V3(m.vertices[ix[i]]), V3(m.normals[ix[i]]), rim);
        }
    }

    static (V hub, V axis) CheckDisk(Mesh m, JsonElement a, int sides, string label)
    {
        var center = Vec(a);
        var cap = Caps(m, sides).SingleOrDefault(c => V.Distance(c.hub, center) < .00001f);
        Check(cap.rim != null, label + " missing cap");
        Close(cap.axis, Vec(a, "direction"), label + " cap normal");
        var size = a.GetProperty("size");
        float diameter = size[0].GetSingle();
        Check(size[1].GetSingle() == diameter && cap.rim.All(p => Math.Abs(V.Distance(p, cap.hub)*2 - diameter) < .00001f),
              label + " cap diameter");
        return (cap.hub, cap.axis.Unit());
    }

    // Silk Knife fires from a pentagonal light strip, not a hub. The midpoint
    // projected onto the outside skin must lie on an edge of its cross-section.
    static void CheckGallery(Mesh m, JsonElement gun, int side, string label)
    {
        var size = gun.GetProperty("size");
        var lamps = Caps(m, 5).Where(c => c.hub.x*side > 0 && Math.Abs(V.Distance(c.hub,c.rim[0])-.036f) < .00001f);
        foreach (var pair in lamps.Chunk(2))
        {
            Check(pair.Length == 2, label + " incomplete gallery");
            var (a, _, rim) = pair[0];
            V b = pair[1].hub, delta = Vec(gun) - (a+b)/2;
            if (delta.Length() > .037f) continue;
            var normal = new V(side,0,0).Plane((b-a).Unit()).Unit();
            Close(normal, Vec(gun,"direction"), label + " gallery axis");
            Close(delta.Unit(), normal, label + " gallery midpoint");
            Check(Math.Abs(size[0].GetSingle()-V.Distance(a,b)) < .00001f &&
                  Math.Abs(size[1].GetSingle()-(rim.Max(p => p.y)-rim.Min(p => p.y))) < .00001f, label + " gallery size");
            for (int i = 0; i < rim.Length; i++)
            {
                V edge = rim[(i+1)%rim.Length]-rim[i], offset = a+delta-rim[i];
                float t = Math.Clamp(V.Dot(offset,edge)/V.Dot(edge,edge),0,1);
                if ((offset-edge*t).Length() < .00001f) return;
            }
        }
        throw new InvalidDataException(label + " missing gallery skin");
    }

    static void CheckTrim(Mesh ion, Mesh iron, JsonElement a, bool ghost, int slot, string label)
    {
        int side = slot%2 == 0 ? -1 : 1;
        string group = slot < 2 ? "Bow" : "Stern";
        Check(a.GetProperty("group").GetString() == group && a.GetProperty("mesh").GetString() == ion.name &&
              a.GetProperty("side").GetInt32() == side && a.GetProperty("kind").GetString() == (ghost ? "iris" : "gimbal"),
              label + " mount");
        var (hub, axis) = CheckDisk(ion, a, 12, label);
        Check(hub.x*side > 0 && axis.x*side > 0 && axis.y < -.45f && (!ghost || axis.z > 0), label + " axis");
        var torque = V.Cross(hub, axis * -1);
        Check(a.GetProperty("yaw").GetInt32() == Math.Sign(torque.y) &&
              a.GetProperty("pitch").GetInt32() == -Math.Sign(torque.x), label + " steering signs");

        float Along(V p) => V.Dot(p-hub, axis);
        float reach;
        if (ghost)
        {
            // Ghost has three transverse guards, not a projecting cone.
            var guards = Caps(iron, 6).Where(c => V.Distance(c.hub,hub) < .5f && V.Distance(c.rim[0],c.hub) < .04f).ToArray();
            Check(guards.Length == 6, label + " guard ends");
            reach = guards.SelectMany(c => c.rim).Max(Along);
            Check(reach > .03f && reach < .15f, label + " guard clearance");
        }
        else
        {
            var cone = ion.vertices.Select(V3).Where(p => p.x*side > 0).ToArray();
            reach = cone.Max(Along);
            var tip = cone.Where(p => reach-Along(p) < .00001f).ToArray();
            float radius = a.GetProperty("tipRadius").GetSingle();
            Check(tip.Length == 11 && Math.Abs(reach-.648f) < .00001f &&
                  tip.All(p => Math.Abs(V.Distance(p,hub+axis*reach)-radius) < .00001f), label + " cone tip");
        }
        Check(V.Distance(Vec(a,"exit"),hub+axis*reach) < .00001f, label + " exit");
    }

    static void CheckMesh(GameObject root, JsonElement ship, int design)
    {
        string key = design.ToString("00");
        var groups = root.transform.children.ToDictionary(g => g.name);
        Mesh Part(string group, string name) => groups[group].transform.children.Single(x => x.name == name).mf.sharedMesh;
        var guns = ship.GetProperty("guns");
        Check(guns.GetArrayLength() == 8, key + " expected eight ports");
        for (int k = 0; k < 8; k++)
        {
            var a = guns[k];
            int side = k%2 == 0 ? -1 : 1;
            string label = $"{key} gun {k}", group = k < 2 ? "Bow" : k < 6 ? "Hull" : "Stern";
            string name = group + (design == 2 || design == 5 ? "_lamp" : "_iron");
            string kind = design == 2 ? "litPort" : design == 5 ? "gallery" : "muzzle";
            Check(a.GetProperty("slot").GetInt32() == k && a.GetProperty("side").GetInt32() == side &&
                  Vec(a).x*side > 3.8f && Vec(a,"direction").x*side > .85f, label + " station");
            Check(a.GetProperty("group").GetString() == group && a.GetProperty("mesh").GetString() == name &&
                  a.GetProperty("kind").GetString() == kind, label + " wrong firing surface");
            if (design == 5) CheckGallery(Part(group,name), a, side, label);
            else CheckDisk(Part(group,name), a, 10, label);
        }
        var trim = ship.GetProperty("trim");
        Check(trim.GetArrayLength() == 4, key + " expected four trim jets");
        for (int k = 0; k < 4; k++)
        {
            string group = k < 2 ? "Bow" : "Stern";
            CheckTrim(Part(group,group+"_ion"), Part(group,group+"_iron"), trim[k], design == 24, k, $"{key} trim {k}");
        }
        foreach (string field in new[] {"drives", "driveExtras"})
        foreach (var a in ship.GetProperty(field).EnumerateArray())
        {
            var m = Part(a.GetProperty("group").GetString(), a.GetProperty("mesh").GetString());
            var center = Vec(a);
            if (a.GetProperty("kind").GetString() == "bell")
            {
                float radius = a.GetProperty("size")[0].GetSingle()/2;
                Check(m.vertices.Count(v => Math.Abs(v.z-center.z) < .0001f && Math.Abs(V.Distance(V3(v),center)-radius) < .0001f) == 21,
                      key + " " + m.name + " bell");
            }
            else Check(m.vertices.Any(v => V.Distance(V3(v), center) < .0001f), key + " " + m.name + " hub");
        }
    }

    // Shearwater has extra stitched ribs; opposite windings are not always
    // half a buffer apart. Match by exact vertex sums before measuring one side.
    static (int face, V center, double area, bool upper) MeasureCloth(Mesh m, string label)
    {
        V Point(int i) => V3(m.vertices[m.triangles[i]]);
        var fronts = new Dictionary<(double x, double y, double z), int>();
        var samples = new List<(int face, V center)>();
        double area = 0, x = 0, y = 0, z = 0;
        for (int i = 0; i < m.triangles.Length; i += 3)
        {
            V p = Point(i), q = Point(i+1), r = Point(i+2);
            var sum = ((double)p.x+q.x+r.x, (double)p.y+q.y+r.y, (double)p.z+q.z+r.z);
            if (fronts.TryGetValue(sum, out int front))
            {
                Check(front >= 0 && V.Distance(p, Point(front)) == 0 && V.Distance(q, Point(front+2)) == 0 &&
                      V.Distance(r, Point(front+1)) == 0, label + " unmatched reverse face");
                fronts[sum] = -1;
                continue;
            }
            fronts.Add(sum, i);
            double weight = V.Cross(q-p, r-p).Length() * .5;
            Check(weight > 0, label + " degenerate face");
            V c = (p+q+r)/3;
            samples.Add((i/3, c));
            area += weight;
            x += weight*c.x; y += weight*c.y; z += weight*c.z;
        }
        Check(area > 0 && samples.Count*6 == m.triangles.Length, label + " unpaired sheet");
        V centroid = new V((float)(x/area), (float)(y/area), (float)(z/area));
        var closest = samples.MinBy(s => V.Distance(s.center, centroid));
        return (closest.face, closest.center, area, centroid.y >= 0);
    }

    static void CheckFace(JsonElement mark, Mesh m, int face, V center, string label)
    {
        Check(mark.GetProperty("mesh").GetString() == m.name && mark.GetProperty("triangle").GetInt32() == face,
              $"{label} expected {m.name} face {face}");
        int i = face*3, a = m.triangles[i], b = m.triangles[i+1], c = m.triangles[i+2];
        V p = V3(m.vertices[a]), q = V3(m.vertices[b]), r = V3(m.vertices[c]);
        Check(V.Distance(center, Vec(mark)) < .00001f, label + " triangle");
        Close(V.Cross(q-p, r-p).Unit(), Vec(mark, "direction"), label + " normal");
        var uv = mark.GetProperty("uv");
        Check(Math.Abs((m.uv[a].x+m.uv[b].x+m.uv[c].x)/3 - uv[0].GetSingle()) < .000001f &&
              Math.Abs((m.uv[a].y+m.uv[b].y+m.uv[c].y)/3 - uv[1].GetSingle()) < .000001f, label + " UV");
    }

    static void CheckSailLocks(string key, Ship ship, GameObject model, JsonElement item, TextWriter log)
    {
        var sails = item.GetProperty("sails").EnumerateArray().ToArray();
        var hits = item.GetProperty("sailHits").EnumerateArray().ToArray();
        Check(hits.Length == 2, key + " expected one fore and one aft cloth lock");
        int count = 0;
        foreach (var zone in new[] { Area.ForeSail, Area.AftSail })
        {
            string group = zone.ToString(), label = key + " " + group;
            var matches = hits.Where(h => h.GetProperty("group").GetString() == group).ToArray();
            Check(matches.Length == 1, label + " expected exactly one cloth lock");
            var hit = matches[0];
            var rig = model.transform.children.Single(g => g.name == group);
            // Iterate actual panels so the export cannot silently omit a wing or
            // choose its own primary by falsifying a layer, area, or sample face.
            var measured = rig.transform.children.Where(c => c.name.StartsWith("Curtain_", StringComparison.Ordinal))
                .Select(c => c.mf.sharedMesh).Select(m => (mesh: m, sample: MeasureCloth(m, label + " " + m.name))).ToArray();
            foreach (var (mesh, sample) in measured)
            {
                string name = label + " " + mesh.name;
                var marks = sails.Where(s => s.GetProperty("group").GetString() == group &&
                                             s.GetProperty("mesh").GetString() == mesh.name).ToArray();
                Check(marks.Length == 1, name + " expected exactly one curtain");
                var mark = marks[0];
                CheckFace(mark, mesh, sample.face, sample.center, name);
                var v = mesh.vertices;
                var min = new V(v.Min(p => p.x), v.Min(p => p.y), v.Min(p => p.z));
                var max = new V(v.Max(p => p.x), v.Max(p => p.y), v.Max(p => p.z));
                Check(V.Distance(min, Vec(mark,"min")) < .00001f && V.Distance(max, Vec(mark,"max")) < .00001f, name + " bounds");
                Check(Math.Abs(mark.GetProperty("area").GetDouble() - sample.area) < .00001, name + " area");
                Check(mark.GetProperty("layer").GetString() == (sample.upper ? "upper" : "lower"), name + " layer");
                count++;
            }
            var primary = measured.Where(x => x.sample.upper).DefaultIfEmpty().MaxBy(x => Math.Round(x.sample.area, 6));
            Check(primary.mesh != null, label + " missing upper curtain");
            var (face, center, _, _) = primary.sample;
            CheckFace(hit, primary.mesh, face, center, label + " largest upper curtain");
            V aim = Vec(hit, "aim");
            Close(aim, Vec(hit), label + " exported aim off hit triangle");
            Check(V.Distance(aim, center) < .00001f, label + " exported aim off primary curtain");
            V actual = World.Aim(ship, (int)zone);
            Close(ship.At(aim.x, aim.y, aim.z), actual, label + " exported aim mismatch");
            Close(ship.At(center.x, center.y, center.z), actual, $"{label} lock off {primary.mesh.name} face {face}");
            // Rotate all three axes: +X is forward, +Z up, +Y starboard.
            var turned = new Ship { design = ship.design, p = new V(0,0,Orbit.Radius), f = new V(1,0,0) };
            Close(new V(aim.z, aim.x, Orbit.Radius+aim.y), World.Aim(turned, (int)zone), label + " rotated lock");
            log.WriteLine($"{label}: {primary.mesh.name} face {face} OK");
        }
        Check(count == sails.Length, key + " surplus curtain anchors");
    }

    static void Fire(int design, JsonElement a, Room room, int slot)
    {
        var w = new World();
        string label = $"{design:00} {room} {slot}";
        var s = w.Launch(1, "Crew", design);
        var t = w.Launch(2, "Target", design);
        int side = room == Room.Gun && slot % 2 == 0 ? -1 : 1;
        t.p = s.At(side*70, 0, 0);
        if (room != Room.Helm)
        {
            Check(w.Act(1, new Order { op="room", n=(int)room, m=slot }), label + " take station");
            Close(World.Seat(room, slot), Vec(a, "seat"), label + " seat changed");
        }
        Check(w.Act(1, new Order { op=room == Room.Helm ? "special" : "fire", n=t.id, m=(int)Area.Drive }), label + " fire");
        var bolt = w.shots.Single();
        V At(V p) => s.At(p.x,p.y,p.z);
        Close(w.events.Last().at, bolt.p, label + " shot/signal divergence");
        if (room != Room.Lookout)
        {
            var muzzle = World.Muzzle(design, room == Room.Helm ? -1 : slot);
            Check(V.Distance(muzzle, Vec(a)) < .00001f, label + " local muzzle");
            Check(V.Distance(At(Vec(a,"seat")), bolt.p) >= .001f, label + " fired at seat");
        }
        Close(At(Vec(a, room == Room.Lookout ? "seat" : "center")), bolt.p, label + " launch origin");
    }

    // Probe the live swept hull classifier through World.Step, not a copy of the box math.
    static Area SternZone(int design, V center)
    {
        var w = new World();
        var s = w.Launch(1, "Crew", design);
        w.shots.Add(new Bolt { owner=0, target=s.id, damage=1, life=1,
            p=s.At(center.x,center.y,center.z-1), v=s.f*151 });
        w.Step();
        return w.holes.Single().zone;
    }

    public static void Verify(int design, JsonElement item, TextWriter log)
    {
        string key = design.ToString("00");
        var ship = new World().Launch(1,"Crew",design);
        var model = FleetMesh.Create(design);
        CheckMesh(model,item,design);
        var guns = item.GetProperty("guns").EnumerateArray().ToArray();
        for (int k = 0; k < guns.Length; k++) Fire(design,guns[k],Room.Gun,k);
        var delta = guns.Select(a => V.Distance(Vec(a,"seat"), Vec(a))).ToArray();
        var deck = item.GetProperty("deck");
        Close(World.Seat(Room.Helm,0), Vec(deck.GetProperty("helm"),"seat"), key + " helm");
        var lookouts = deck.GetProperty("lookouts");
        Check(lookouts.GetArrayLength() == 4, key + " lookout count");
        for (int i = 0; i < 4; i++) Fire(design,lookouts[i],Room.Lookout,i);
        Fire(design,item.GetProperty("lance"),Room.Helm,0);
        CheckSailLocks(key, ship, model, item, log);
        var drives = item.GetProperty("drives");
        Check(drives.GetArrayLength() == 2, key + " primary drive pair");
        for (int i = 0; i < 2; i++)
        {
            var mouth = drives[i];
            int side = i == 0 ? -1 : 1;
            Check(mouth.GetProperty("side").GetInt32() == side && Vec(mouth).x*side > 0 &&
                  mouth.GetProperty("kind").GetString() == (design == 24 ? "louvres" : "bell"), key + " drive pair order");
            Close(Vec(mouth,"direction"), new V(0,0,-1), key + " exhaust axis");
            Check(SternZone(design, Vec(mouth)) == Area.Drive, key + " aft impact missed a drive");
            if (design == 24)
            {
                var slats = mouth.GetProperty("slats");
                Check(slats.GetArrayLength() == 3, key + " louvre count");
                Close(Vec(slats[1]), Vec(mouth), key + " central louvre");
            }
        }
        var drive = Vec(drives[1]);
        Close(ship.At(drive.x,drive.y,drive.z), World.Aim(ship,(int)Area.Drive), key + " drive lock");
        log.WriteLine($"{key} {model.name}: SCF2 OK; 8 guns (mesh), 4 lookouts, lance OK; " +
            $"seat to port {delta.Min():F3}-{delta.Max():F3} m; fore and aft cloth locks, 4 trim jets, both drive impacts OK");
    }

    static int Main(string[] args)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(args.Length > 0 ? args[0] : "Art/Anchors/fleet.json"));
        try
        {
            foreach (int design in new[] { 2, 5, 10, 24 })
                Verify(design, doc.RootElement.GetProperty(design.ToString("00")), Console.Out);
            return 0;
        }
        catch (InvalidDataException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
