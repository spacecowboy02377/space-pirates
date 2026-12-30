using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Solar;

static partial class PopulationFinal {
    // Observe the exact OpenWorld command stream, without rewriting its original assertion.
    static HashSet<int> Cycle(GameSession g){
        var ui=new Instruments(g);var seen=new HashSet<int>();
        for(int i=0;i<g.State.ships.Count;i++){
            ui.Press("next");var t=g.State.Find(ui.Target);
            if(t==null||!seen.Add(t.id))break;
            Check(t.Faction()!=g.Vessel.Faction()&&!t.Lost()&&!t.docked,"T selected an invisible or friendly ship");
        }
        return seen;
    }
    static void ReplayCap(string path){
        var g=new GameSession();int deserter=0,retakes=0;bool ended=false;
        foreach(var row in File.ReadLines(path).Where(line=>line.StartsWith("cap\t"))){
            var fields=row.Split('\t');int frame=int.Parse(fields[1]),actor=int.Parse(fields[2]);
            var payload=fields[4];bool accepted=true;
            if(fields[3]=="begin"){g.Begin(Codec.Read<Passage>(payload));continue;}
            var w=g.State;Check(frame>=w.frame&&frame<=12*3600*Hz,"invalid frame");
            while(w.frame<frame){g.Tick();Check(w.ships.Count<=12,"oversubscribed at sea");}
            switch(fields[3]){
                case "join":accepted=Join(g,actor,request:Codec.Read<Passage>(payload)).Id!=0;break;
                case "leave":g.Disconnect(actor);break;
                case "input":
                    var cmd=Codec.Read<Order>(payload);
                    if(cmd.op=="break"){
                        var before=Cycle(g);deserter=w.Player(actor).ship;
                        var ally=w.Find(deserter);
                        Check(ally.Faction()==g.Vessel.Faction()&&!before.Contains(deserter)&&ally.settled,"not a paid ally");
                        accepted=w.Act(actor,cmd);
                        var after=Cycle(g);
                        Check(accepted&&ally.deserter&&after.SetEquals(before.Append(deserter)),"T did not add exactly the deserter");
                        Console.WriteLine($"PASS OpenWorld cap f={frame}: T [{string.Join(",",before)}] -> [{string.Join(",",after)}], added #{deserter}; {w.ships.Count} hulls");
                    }else{
                        accepted=actor==g.Id?g.Input(cmd):w.Act(actor,cmd);
                        if(deserter!=0&&cmd.op=="execute"){
                            Check(accepted&&w.Find(cmd.n).rescueHull&&g.Self.progress==retakes,"incorrect recapture or rescue reservation");
                            Check((cmd.n==deserter)==(retakes==0),"wrong hull retaken");retakes++;
                        }
                    }
                    break;
                case "end":ended=true;break;
                default:throw new InvalidDataException("unknown trace operation");
            }
            Check(accepted==(fields[5]=="1")&&w.ships.Count<=12,$"disposition or cap diverged at {frame}: {fields[3]} {payload}");
        }
        Check(ended&&retakes==2&&g.Self.contract==0&&g.Self.progress==0,"missing rescue payout");
        Console.WriteLine("PASS same paid hull gave zero progress; new rescue earned one, then settled at dock; all actions and 12-hull cap verified");
    }
}
