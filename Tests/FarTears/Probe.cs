// The real rules, FleetMesh and SailDamage are compiled unchanged beside this file.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Solar;
using UnityEngine;

static class Probe {
    static readonly int[] Designs = { 2, 5, 10, 24 };
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    internal record Trial(string key, int design, int station, int frame, V shooter, V heading,
        V target, V bow, int slot, Order order, int impact, Breach hole);
    internal record Cut(float[] anchor, Dictionary<string,List<int>> removed);
    internal record Level(string[] names, object panels, Dictionary<string,Cut> cuts);

    // Fresh orbital station for every trigger. Horizontal / vertical *trim* is
    // a regular grid in metres, not an edited projectile or forced contact.
    static Trial Fire(int design, int station, int zone, int x, int y) {
        int side = station % 2 == 0 ? -1 : 1;
        int i = station / 2;
        float bearing = new[] { 0f, .72f, -1.21f, -.29f, 1.34f, -.95f }[i];
        float range = new[] { 82f, 135f, 230f, 110f, 180f, 290f }[i];
        float rise = new[] { 0f, 22f, -36f, -42f, 32f, 0f }[i];
        int frame = 223 + station * 331 + (x + 4) * 37 + (y + 4) * 13;
        var world = new World { frame = frame };
        var s = world.Launch(1, "Gunner", 2);
        var t = world.Launch(2, "Target", design);
        t.p = Orbit.Point(0); t.f = new V(0, 0, 1);
        s.p = t.At(side * range * MathF.Cos(bearing), rise, range * MathF.Sin(bearing));
        s.f = V.Cross((s.p - t.p) * side, s.Up()).Unit();
        int slot = side > 0 ? 4 : 5;
        if (!world.Act(1, new Order { op="room", n=(int)Room.Gun, m=slot })) throw new Exception("Gun seat denied");
        V gun = World.Muzzle(s.design, slot);
        float traverse = .22f * V.Distance(World.Aim(t,zone), s.At(gun.x,gun.y,gun.z));
        var order = new Order { op="fire", n=t.id, k=(17+station+3*x+y+zone)%4, m=zone,
                                x=x*2.85f/traverse, y=y*3.25f/traverse };
        if (MathF.Max(MathF.Abs(order.x),MathF.Abs(order.y)) > 1 || !world.Act(1,order)) throw new Exception("Trigger denied");
        V shooter=s.p, heading=s.f, target=t.p, bow=t.f;
        for (int step=0; step<180 && world.shots.Count>0; ++step) world.Step();
        if (world.shots.Count != 0) throw new Exception("Unresolved shot");
        var hit = world.holes.SingleOrDefault();
        if (hit == null || hit.zone < Area.ForeSail) return null;
        if (hit.ship!=t.id || t.lastHit!=s.id || !world.events.Any(e=>e.kind=="tear")) throw new Exception("Wrong victim");
        return new Trial($"{design:00}-{station:00}-{zone}-{x+4}{y+4}",design,station,frame,shooter,heading,target,bow,slot,order,world.frame,hit);
    }

    static List<Trial> Battery() {
        int triggers = 0;
        var tape = new List<Trial>();
        foreach (int design in Designs)
        for (int station=0; station<12; ++station)
        foreach (int zone in design==2 ? new[]{3,5,6} : new[]{5,6})
        for (int x=-4; x<=4; ++x)
        for (int y=-4; y<=4; ++y) {
            var hit=Fire(design,station,zone,x,y);
            triggers++;
            if (hit!=null) tape.Add(hit);
        }
        foreach (int design in Designs) foreach (var zone in new[]{Area.ForeSail,Area.AftSail}) {
            var hits=tape.Where(t=>t.design==design && t.hole.zone==zone).ToList();
            if (hits.Count<30 || hits.Select(t=>t.slot).Distinct().Count()!=2 || hits.Select(t=>t.order.k).Distinct().Count()!=4)
                throw new Exception($"Insufficient coverage: {design}/{zone} ({hits.Count})");
        }
        File.WriteAllText("hits.json",JsonSerializer.Serialize(new { triggers, tape },Json));
        Console.WriteLine($"{tape.Count} simulated sail hits / {triggers} triggers");
        return tape;
    }

    // Match retained triangles in original index order; no reconstructed radius or center.
    internal static List<int> Removed(int[] clean, int[] live) {
        var removed = new List<int>();
        int j=0;
        for (int i=0;i<clean.Length;i+=3) {
            if (j<live.Length && clean[i]==live[j] && clean[i+1]==live[j+1] && clean[i+2]==live[j+2]) j+=3;
            else removed.Add(i/3);
        }
        if (j!=live.Length) throw new Exception("Unexpected remeshing: update the static-mesh probe");
        return removed;
    }

    // A second wound must not shuffle the fringe of the first. In particular,
    // repairing one should reveal exactly the standalone cut of the survivor.
    static void Pair(Transform root, MeshFilter sheet, Breach first, Breach second) {
        var clean=sheet.sharedMesh;
        var w=new World();
        using var damage=new SailDamage(root);
        var a=new Breach{id=1,ship=first.ship,at=first.at,zone=first.zone,loss=first.loss};
        var b=new Breach{id=2,ship=second.ship,at=second.at,zone=second.zone,loss=second.loss};
        int[] Read(params Breach[] hits){
            w.holes.Clear();w.holes.AddRange(hits);damage.Apply(w,a.ship);
            var m=sheet.sharedMesh;damage.Apply(w,a.ship);
            if(sheet.sharedMesh!=m||!m.uv.SequenceEqual(clean.uv)||!m.vertices.SequenceEqual(clean.vertices))
                throw new Exception("Held revision rebuilt or moved the cloth");
            return Removed(clean.triangles,m.triangles).ToArray();
        }
        var left=Read(a);var right=Read(b);var both=Read(a,b);
        if(!left.Union(right).OrderBy(i=>i).SequenceEqual(both)||!Read(b,a).SequenceEqual(both))
            throw new Exception(sheet.name+": concurrent tears did not form a stable union");
        if(!Read(b).SequenceEqual(right)||Read().Length!=0||sheet.sharedMesh!=clean)
            throw new Exception("Repair disturbed the surviving cut or did not restore the template");
    }

    static Level Sample(int design, bool far, IEnumerable<Trial> trials) {
        var root=FleetMesh.Create(design,far).transform;
        var names=root.children.Select(c=>c.name).ToArray();
        var all=root.GetComponentsInChildren<MeshFilter>(true);
        var sheets=all.Where(m=>m.name.StartsWith("Curtain_")).ToArray();
        var clean=all.ToDictionary(m=>m,m=>m.sharedMesh);
        var panels=sheets.Select(m=>new { name=m.name, root=m.transform.parent.name,
            p=m.sharedMesh.vertices.Select(v=>new[]{v.x,v.y,v.z}), uv=m.sharedMesh.uv.Select(v=>new[]{v.x,v.y}), f=m.sharedMesh.triangles }).ToList();
        var cuts = new Dictionary<string,Cut>();
        var contacts = sheets.ToDictionary(m=>m,m=>new List<Breach>());
        foreach (var t in trials) {
            var w = new World { frame=t.impact }; w.holes.Add(t.hole);
            using (var damage = new SailDamage(root)) {
                damage.Apply(w,t.hole.ship);
                var at=damage.Point(t.hole);
                var removed=new Dictionary<string,List<int>>();
                foreach (var m in all.Where(m=>m.sharedMesh!=clean[m])) {
                    if (!sheets.Contains(m) || m.transform.parent.name!=t.hole.zone.ToString()) throw new Exception("Wrong root cut");
                    if(!m.sharedMesh.vertices.SequenceEqual(clean[m].vertices)||!m.sharedMesh.uv.SequenceEqual(clean[m].uv))
                        throw new Exception("Cut changed the clean vertex or UV streams");
                    removed.Add(m.name,Removed(clean[m].triangles,m.sharedMesh.triangles));
                    contacts[m].Add(t.hole);
                }
                cuts.Add(t.key,new Cut(new[]{at.x,at.y,at.z}, removed));
            }
            if (all.Any(m=>m.sharedMesh!=clean[m])) throw new Exception("Dirty tier between trials");
        }
        foreach(var sheet in sheets){
            var a=contacts[sheet].First();
            var b=contacts[sheet].Skip(1).OrderBy(h=>Math.Abs(V.Distance(a.at,h.at)-1.8f)).First();
            Pair(root,sheet,a,b);
        }
        return new Level(names,panels,cuts);
    }

    static void Main() {
        var tape=Battery();
        var tested=new Dictionary<string,int>();
        int[] ranges={290,291,226,225};
        foreach(int design in Designs) {
            var trials=tape.Where(t=>t.design==design).ToArray();
            var near=Sample(design,false,trials);var far=Sample(design,true,trials);
            File.WriteAllText($"{design:00}-near-scf.json",JsonSerializer.Serialize(near,Json));
            File.WriteAllText($"{design:00}-far-scf.json",JsonSerializer.Serialize(far,Json));
            tested[design.ToString("00")]=OrbitalStage.Handoff(trials,ranges,near,far);
        }
        File.WriteAllText("native-handoff.json",JsonSerializer.Serialize(new {ranges,tested},Json));
    }
}
