using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using static Check;

// Reuse LongWire's complete command-driven duels, including early retry, counter-fire and repair.
static class Gunnery
{
    static Reacquire filter;
    static int samples;
    public static void CheckFrame(Link link)
    {
        var peer=link.Peer; var w=peer.State; var h=peer.Self; var s=peer.Vessel;
        var info=link.Ui.View();
        bool permit=Reacquire.Permit(!peer.Hosting,w,h,s,info);
        var offset=filter.Step(link.Now/3d,w.frame,h,s,permit,false,s.p,1,.3f);
        That(!permit && !filter.Active && offset.root.Length()==0 && offset.eye.Length()==0,"tactical view moved");
        samples++;
    }
    public static object Replay(bool quick)
    {
        using var past=JsonDocument.Parse(File.ReadAllBytes("../../Evidence/LongWire/results.json"));
        int duels=0,shots=0;var held=new List<object>();
        foreach(var row in past.RootElement.EnumerateArray().Where(x=>x.GetProperty("seed").GetInt32()==34))
        {
            int rtt=row.GetProperty("rtt").GetInt32();
            if(quick && rtt!=300) continue;
            foreach(var (key,gap) in new[]{("battle",-1),("salvo",6000),("inFlight",rtt==300 ? 6600 : 6500)})
            {
                filter=new Reacquire();
                var trial=JsonSerializer.SerializeToElement(Battle.Run(new Profile(rtt,34,gap)));
                var current=trial.GetProperty("shots"); var original=row.GetProperty(key).GetProperty("shots");
                That(current.GetArrayLength()==8 && original.GetArrayLength()==8,"incomplete battery");
                for(int i=0;i<8;i++)
                {
                    foreach(string prop in new[]{"pressMs","hostMs","visibleAckMs","ammo","boltVisible","visibleImpactMs","cooldownVisible"})
                        That(current[i].GetProperty(prop).GetRawText()==original[i].GetProperty(prop).GetRawText(),
                             $"{rtt} {key} shot {i+1} {prop} differs");
                    shots++;
                }
                duels++;
                if(gap>=0) held.Add(new {rtt,key,ms=current[3].GetProperty("visibleAckMs")});
            }
        }
        That(duels==(quick ? 3 : 12),"duel matrix incomplete");
        return new {duels,shots,samples,held};
    }
}
