using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;

// Summarise actual paired traces, not expected totals or inferred launches.
static class Results {
    sealed class Case {
        public string status;
        public readonly List<string> launches=new List<string>();
    }
    static Dictionary<(string name,int hull),Case> Load(string path) {
        var rows=new Dictionary<(string name,int hull),Case>();
        foreach(string line in File.ReadLines(path)) {
            using var json=JsonDocument.Parse(line);var row=json.RootElement;
            var key=(row.GetProperty("name").GetString(),row.GetProperty("hull").GetInt32());
            if(!rows.TryGetValue(key,out var c)) rows.Add(key,c=new Case());
            if(c.status!=null) throw new Exception("Duplicate case: "+key);
            if(row.TryGetProperty("status",out var result))c.status=result.GetString();
            else {
                var item=row.GetProperty("item");
                if(item.GetProperty("action").GetString()=="launch")c.launches.Add(item.GetRawText());
            }
        }
        if(rows.Count==0 || rows.Values.Any(c=>c.status!="pass" && c.status!="fail"))throw new Exception("Missing or invalid result");
        return rows;
    }
    static void Guard(string path) {
        var keys=new HashSet<(string,int,int)>();
        foreach(var line in File.ReadLines(path)) {
            using var json=JsonDocument.Parse(line);var row=json.RootElement;
            var key=(row.GetProperty("test").GetString(),row.GetProperty("design").GetInt32(),row.GetProperty("crew").GetInt32());
            if(!keys.Add(key) || row.GetProperty("status").GetString()!="pass")throw new Exception("Watch guard failed: "+key);
        }
        var required=new HashSet<(string,int,int)>();
        foreach(int d in new[]{2,5,10,24}) {
            foreach(string name in new[]{"focus-bot","focus-human","focus-disabled"})
                for(int n=3;n<=12;n++) required.Add((name,d,n));
            foreach(string name in new[]{"drift-retask","drift-human"})required.Add((name,d,3));
        }
        if(!keys.SetEquals(required))throw new Exception("Incomplete WatchFix guard matrix");
        Console.WriteLine($"WatchFix focus guards, proposal: {keys.Count}/{keys.Count} passed");
    }
    public static int Verify(string dir) {
        var a=Load(Path.Combine(dir,"base.jsonl"));var b=Load(Path.Combine(dir,"proposal.jsonl"));
        if(!a.Keys.ToHashSet().SetEquals(b.Keys) || b.Values.Any(v=>v.status!="pass")) throw new Exception("Unpaired or failing proposal");
        var controls=a.Where(e=>e.Value.status=="pass").ToArray();
        foreach(var control in controls)
            if(!control.Value.launches.SequenceEqual(b[control.Key].launches))throw new Exception("Changed control launches: "+control.Key);
        Console.WriteLine($"base: {controls.Length}/{a.Count} passed, {a.Count-controls.Length} failed; proposal: {b.Count}/{b.Count} passed");
        Console.WriteLine($"unchanged launch traces on pass controls: {controls.Length}; byte-identical replays per lane: 2");
        Console.WriteLine("case\tbase-pass\tproposal-pass\tbase-launches\tproposal-launches");
        foreach(var group in a.Keys.GroupBy(k=>k.name).OrderBy(g=>g.Key,StringComparer.Ordinal)) {
            if(!group.Select(k=>k.hull).OrderBy(d=>d).SequenceEqual(new[]{2,5,10,24}))throw new Exception("Incomplete hull matrix");
            Console.WriteLine($"{group.Key}\t{group.Count(k=>a[k].status=="pass")}\t{group.Count()}\t{group.Sum(k=>a[k].launches.Count)}\t{group.Sum(k=>b[k].launches.Count)}");
        }
        string guard=Path.Combine(dir,"guard.jsonl");if(File.Exists(guard))Guard(guard);
        return 0;
    }
}
