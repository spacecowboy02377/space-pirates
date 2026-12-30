using System;
using Solar;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
static class Trials {
    static void Require(bool ok,string rule){if(!ok)throw new Exception(rule);}
    static GameSession Start(int id,bool raid=true,int crew=4){var g=new GameSession();g.Begin(new Passage{name="Pilot",design=id,raid=raid,crew=crew});return g;}
    public static void Main(string[] args){
        int laps=0;
        foreach(int d in new[]{2,5,10,24}){
            var g=Start(d,false);var s=g.Vessel;
            for(int i=0;i<30*305;i++){
                if(i<39&&i%6==0)g.Input(new Order{op="move",z=1});g.Tick();
                if(i>30*105&&s.p.y>1220&&s.p.z>=0){Console.WriteLine($"Lap {s.name}: {g.State.Time():0.0}s, altitude {s.p.Length()-Orbit.Earth:0.0}");laps++;break;}
            }
        }
        Require(laps==4,"All designs must complete a full orbit");
        foreach(int d in new[]{2,5,10,24}){
            var g=Start(d);var w=g.State;var ui=new Instruments(g);var s=g.Vessel;var t=w.ships[1];
            ui.Press("area:4");ui.Press("primary");
            for(int i=0;i<39;i++)g.Tick();
            Console.Write($"Drive drill {s.name} vs {t.name}: {t.mode} • "+string.Join(", ",w.holes.Where(b=>b.ship==t.id).Select(b=>b.zone.ToString())));
            ui.Press("course");
            for(int i=0;i<30*16&&!w.CanBoard(s,t);i++)g.Tick();
            if(w.CanBoard(s,t)){
                ui.Press("board");
                ui.Press("pick:"+w.Captain(t.id).id);
                for(int i=0;i<30*7&&t.mode!=Mode.Surrendered;i++){if(i%22==0)ui.Press("sidearm");g.Tick();}
                if(t.mode==Mode.Surrendered){ui.Press("accept");ui.Press("pick:"+w.people.First(q=>q.ship==s.id&&q.rank==1).id);ui.Press("appoint");}
            }
            Require(t.leader==s.id&&t.mode==Mode.Sailing&&s.claims==1&&s.cargo==160,"full battle drill");
            Console.WriteLine($" → {t.mode}, range {V.Distance(t.p,s.p):0}, fleet {w.ships.Count(ship=>ship.Faction()==s.id)}, hold {s.cargo} / {g.Notice}");
        }
        if(args.Contains("short"))return;
        int levels=0,records=0,pack=0,worst=0;long peak=0;var sw=Stopwatch.StartNew();
        foreach(int design in new[]{2,5,10,24}){
            var g=Start(design,true,12);var w=g.State;var ui=new Instruments(g);var prng=new Random(732+design);var commands=new[]{"home","next","gun","cabin","volley","primary","round","helm","course","helm","next","look","flare","market","dock","helm","sector","volley","helm","course","mine","repair","ore","assist","brake","sector","primary","volley","helm","next","course","helm","repair","primary","volley","board"};
            for(int j=0;j<30*900;j++){
                if(j%44==0&&g.Vessel.Lost()){if(g.Vessel.wreck<=25)ui.Press("relaunch");}
                else if(j%31==0)ui.Press(commands[prng.Next(commands.Length)]);
                g.Tick();records++;
                if(j%30!=0)continue;
                foreach(var ship in w.ships){
                    Require(ship.p.Finite()&&ship.f.Finite()&&ship.v.Finite()&&ship.p.Length()>=Orbit.Floor-12&&ship.p.Length()<=Orbit.Ceiling+12,"bad orbit");
                    Require(ship.hull>=0&&ship.hull<=100&&ship.air>=0&&ship.air<=100&&ship.ammo>=0,"bad hull values");
                    Require(w.Count(ship.id)<=12,"berths");
                    Require(w.people.Count(x=>x.ship==ship.id&&x.rank==2)<=1,"two captains");
                    Require(w.people.Count(x=>x.ship==ship.id&&x.rank==1)<=2,"three officers");
                    if(ship.mode==Mode.Sailing)Require(w.Captain(ship.id)!=null,"no helm");
                }
                Require(w.people.Select(x=>x.id).Distinct().Count()==w.people.Count,"duplicate identity");
                Require(w.holes.All(x=>x.worker==0||w.Player(x.worker)?.job==x.id),"leaked worker");
                Require(w.people.All(x=>x.job==0||w.holes.Any(b=>b.id==x.job&&b.worker==x.id)),"stuck job");
                Require(w.people.All(x=>x.tank>=0&&x.tank<=x.TankSize()&&x.hp>=0&&x.hp<=x.MaxHealth()+.01),"bad stats");
                Require(w.ships.Count<=12&&w.events.Count<=24&&w.shots.Count<=96,"world bounds");
                var packet=Codec.Snapshot(w);pack+=packet.Length;worst=Math.Max(worst,packet.Length);peak=Math.Max(peak,w.holes.Count);levels++;
                Require(Codec.Decode(packet).frame==w.frame,"snapshot roundtrip");
            }
        }
        Console.WriteLine($"Soak: {records} ticks • {levels/60} game minutes • {peak} max simultaneous breaches • avg snapshot {pack/levels} B / worst {worst} B • wall {sw.Elapsed.TotalSeconds:F2}s");
    }
}