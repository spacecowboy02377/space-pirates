using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Solar;

static partial class Reach {
    static IEnumerable<Site> Landmarks(int design) {
        var model = Model(design);
        foreach (var gun in model.GetProperty("guns").EnumerateArray())
            yield return new Site(design,"gun-"+gun.GetProperty("slot"),Enum.Parse<Area>(gun.GetProperty("group").GetString()),Centre(gun));
        foreach (var drive in model.GetProperty("drives").EnumerateArray()) {
            var side = drive.GetProperty("side").GetInt32()<0 ? "port" : "starboard";
            yield return new Site(design,"drive-"+side,Area.Drive,Centre(drive));
            if (drive.TryGetProperty("slats",out var slats)) {
                int n=0;
                foreach (var slat in slats.EnumerateArray()) yield return new Site(design,$"louvre-{side}-{++n}",Area.Drive,Centre(slat));
            }
        }
        yield return new Site(design,"lance",Area.Bow,Centre(model.GetProperty("lance")));
        foreach (var sail in model.GetProperty("sails").EnumerateArray())
            yield return new Site(design,sail.GetProperty("mesh").GetString(),Enum.Parse<Area>(sail.GetProperty("group").GetString()),Centre(sail));
    }
    // The most distant visible prow may be well beyond the 20 m collision box.
    // Take extrema from the shipped mesh, never invent points at AABB corners.
    static IEnumerable<Site> Mesh(int design, bool sweep=false, [CallerFilePath] string source="") {
        string path = Path.Combine(Path.GetDirectoryName(source),"../../Unity/Assets/Resources/Fleet",$"{design:00}.bytes");
        using var r = new BinaryReader(File.OpenRead(path));
        Need(new string(r.ReadChars(4))=="SCF2" && r.ReadInt32()==design,"fleet asset header");
        int mats = r.ReadInt32(), blocks = r.ReadInt32();
        for (int i=0;i<mats;i++) { r.ReadString(); r.BaseStream.Seek(32,SeekOrigin.Current); r.BaseStream.Seek(r.ReadInt32(),SeekOrigin.Current); }
        var cloth = Model(design).GetProperty("sails").EnumerateArray().ToDictionary(
            a=>a.GetProperty("mesh").GetString(), a=>Enum.Parse<Area>(a.GetProperty("group").GetString()));
        var points = new Dictionary<(Area,string),List<V>>();
        for (int i=0;i<blocks;i++) {
            r.ReadUInt16(); string name = r.ReadString(); int count = r.ReadInt32(), indices = r.ReadInt32();
            string group = name.Split('_')[0];
            bool curtain = cloth.Remove(name,out Area zone);
            if (!curtain && !Enum.TryParse(group,out zone)) {
                Need(group == "Colours","unrecognised mesh: "+name);
                r.BaseStream.Seek(48L*count,SeekOrigin.Current);
            } else {
                var key = (zone,curtain?name:group);
                if (!points.TryGetValue(key,out var list)) points.Add(key,list=new List<V>());
                for (int j=0;j<count;j++) {
                    list.Add(new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle())); r.BaseStream.Seek(36,SeekOrigin.Current);
                }
                // Test each structural shell, keel, drive and curtain. Masts and
                // deck furniture contribute extrema in the fast pass.
                if (sweep && (curtain || name.EndsWith("_shell") || zone == Area.Keel || zone == Area.Drive)) {
                    var samples = new HashSet<(float,float,float)>();
                    bool New(V p) => samples.Add((p.x,p.y,p.z));
                    int first = list.Count-count;
                    for (int j=first;j<list.Count;j++) if (New(list[j])) yield return new Site(design,name,zone,list[j]);
                    int Index() => count<65536?r.ReadUInt16():r.ReadInt32();
                    for (int j=0;j<indices;j+=3) {
                        int a=Index(), b=Index(), c=Index();
                        // Sum in canonical order so opposite windings share one centroid.
                        if (a>b) (a,b)=(b,a);
                        if (b>c) (b,c)=(c,b);
                        if (a>b) (a,b)=(b,a);
                        var p = (list[first+a]+list[first+b]+list[first+c])/3;
                        if (New(p)) yield return new Site(design,name,zone,p);
                    }
                    continue;
                }
            }
            r.BaseStream.Seek((count<65536?2L:4L)*indices,SeekOrigin.Current);
        }
        Need(cloth.Count==0 && r.BaseStream.Position==r.BaseStream.Length,"incomplete mesh read");
        if (sweep) yield break;
        foreach (var entry in points) {
            var (zone,group) = entry.Key;
            foreach (int sign in new[]{-1,1}) {
                var side = entry.Value.Where(v => v.x*sign >= 0).ToList();
                if (side.Count == 0) continue;
                string tag = group + (sign < 0 ? "-P-" : "-S-");
                yield return new Site(design,tag+"fore",zone,side.MaxBy(v=>v.z));
                yield return new Site(design,tag+"aft",zone,side.MinBy(v=>v.z));
                yield return new Site(design,tag+"outboard",zone,side.MaxBy(v=>v.x*sign));
                yield return new Site(design,tag+"low",zone,side.MinBy(v=>v.y));
                yield return new Site(design,tag+"high",zone,side.MaxBy(v=>v.y));
            }
        }
    }
    static void MeshSweep() {
        int total=0, lower=0, h0=humans, a0=watches, i0=seals, e0=restorations;
        foreach (int design in Designs) {
            int h=humans, a=watches, i=seals, e=restorations, count=0;
            var groups = new Dictionary<string,int>();
            foreach (var site in Mesh(design,true)) {
                Matrix(site,false);
                groups[site.Name]=groups.GetValueOrDefault(site.Name)+1;
                count++;
            }
            Need(new[]{"Bow_shell","Hull_shell","Stern_shell","Drive_iron","Keel_iron"}.All(groups.ContainsKey),"missing structure");
            foreach (var sail in Model(design).GetProperty("sails").EnumerateArray()) {
                string name=sail.GetProperty("mesh").GetString();
                Need(groups[name]>0,"empty curtain");
                if (sail.GetProperty("layer").GetString()=="lower") {
                    lower+=groups[name]; Console.WriteLine($"  {design:00} {name}: {groups[name]} contacts");
                }
            }
            total+=count;
            Console.WriteLine($"PASS mesh {design:00}: {count} contacts / {groups.Count} meshes; human {humans-h}, bot {watches-a}, seals {seals-i}, exteriors {restorations-e}");
        }
        Need(humans-h0+watches-a0 == seals-i0+restorations-e0,"unaccounted robot");
        Console.WriteLine($"PASS mesh total: {total} contacts ({lower} lower), human {humans-h0}, bot {watches-a0}, seals {seals-i0}, exteriors {restorations-e0}");
    }
    static void Surfaces(bool report, [CallerFilePath] string source="") {
        string dir=Path.Combine(Path.GetDirectoryName(source),"../../Evidence/Reach");
        if (report) Directory.CreateDirectory(dir);
        using var table=report ? new StreamWriter(Path.Combine(dir,"sites.csv")) : null;
        table?.WriteLine("design,source,zone,hit_x,hit_y,hit_z,exterior,exterior_x,exterior_z,cabin_x,cabin_z,requires_crawl_for_seal,human_jobs,watch_jobs,interior_seals,exterior_restores");
        foreach (int design in Designs) {
            var sites = Landmarks(design).Concat(Mesh(design)).DistinctBy(p=>(p.Zone,p.At.x,p.At.y,p.At.z)).ToList();
            Need(sites.Select(p=>p.Zone).Distinct().Count()==Enum.GetValues<Area>().Length,"missing zone");
            foreach (var zone in new[]{Area.Bow,Area.Hull,Area.Stern,Area.Keel,Area.Drive})
                Need(sites.Any(p=>p.Zone==zone && p.At.x<0) && sites.Any(p=>p.Zone==zone && p.At.x>0),"missing side "+zone);
            if (design == 2) Need(sites.Where(p=>p.Name.StartsWith("Curtain_Wing")).All(p=>p.At.y<0) &&
                sites.Count(p=>p.Name.StartsWith("Curtain_Wing") && !p.Name.Contains('-'))==4,"missing lower curtain");
            int h=humans, a=watches, i=seals, e=restorations;
            foreach (var site in sites) {
                int oldH=humans, oldA=watches, oldS=seals, oldE=restorations;
                Matrix(site,true);
                var outer=Service(site.At,site.Exterior); var inner=Service(site.At,Room.Cabin);
                var cabin=site.Shell?$"{inner.x:F4},{inner.z:F4}":",";
                table?.WriteLine($"{design:00},{site.Name},{site.Zone},{site.At.x:F4},{site.At.y:F4},{site.At.z:F4},"+
                    $"{site.Exterior},{outer.x:F4},{outer.z:F4},{cabin},{site.Zone==Area.Keel},"+
                    $"{humans-oldH},{watches-oldA},{seals-oldS},{restorations-oldE}");
            }
            Console.WriteLine($"PASS {design:00} {sites.Count} sites, z={sites.Min(p=>p.At.z):F2}..{sites.Max(p=>p.At.z):F2}; human {humans-h}, bot {watches-a}, seals {seals-i}, exteriors {restorations-e}");
        }
    }
}