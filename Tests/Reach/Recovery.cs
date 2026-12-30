using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Reach {
    // Real session messages delivered in process only. No sockets, saves, or direct
    // changing of bot identities, room, position, oxygen, upgrades or repair state.
    static void Relief() {
        var host = new GameSession(); host.Begin(new Passage {design=2,crew=3});
        var w=host.State; var s=host.Vessel;
        var peers = new Dictionary<int,GameSession>();
        host.Send=(id,data)=>peers[id].Receive(0,data);
        GameSession Join(int id, string ticket=null) {
            var p=peers[id]=new GameSession(); p.Send=(_,data)=>host.Receive(id,data);
            p.Request(new Passage {join=-1,name="Mate",resume=ticket});
            Need(p.Id>1 && p.Self!=null,"join failed"); return p;
        }
        var mate=Join(1); var spare=Join(2); var original=w.Player(mate.Id);
        Need(!w.people.Any(p=>p.bot),"fixture should have no spare bot");
        var b=w.Hit(s,Area.Bow,17,contact:Centre(Model(2).GetProperty("lance")));
        for (int i=0;i<3;i++) host.Tick();
        new Instruments(mate).Press("repair:"+b.id);
        Until(w,()=>b.worker==mate.Id,100,"mate not deploying");
        Step(w,Place-1); Denied(w,w.Player(spare.Id),b);
        host.Disconnect(1); Released(w,b);
        Need(original.bot && original.relief,"no relief watch");
        Until(w,()=>b.worker==original.id,100,"relief did not take job");
        Need(b.install==w.frame+Place && original.job==b.id,"bot did not start from zero");
        Step(w,Place-1); var back=Join(3,mate.Resume); Released(w,b);
        Need(back.Id==mate.Id && w.Player(back.Id)==original && !original.bot,"lost returning sailor");
        new Instruments(back).Press("use");
        Need(b.worker==back.Id && b.install==w.frame+Place,"returning sailor did not reacquire via E");
        Step(w,Place); int finish=w.frame+Fill;
        Need(b.done==finish && b.worker==0,"human handoff");
        host.Disconnect(3); Step(w,Fill-1);
        Need(b.done==finish && b.open,"disconnect disturbed deployed robot");
        w.Step(); Need(!b.open && b.inside && s.hull==83,"seal lost or plated early");
        Complete(w,s,b,Room.Deck,true,false);
        Console.WriteLine("PASS relief: human disconnect -> bot -> reconnect at 89/90 -> E -> autonomous seal across disconnect -> watch plating");
    }
    static void WalkUpHandoff() {
        var g=new GameSession(); g.Begin(new Passage {design=10,crew=3});
        var w=g.State; var s=g.Vessel; var mate=w.Enlist(2,"Mate",s.id); var ui=new Instruments(g);
        ui.Press("assist");
        var b=w.Hit(s,Area.Hull,9); var other=w.Hit(s,Area.Stern,12);
        Act(w,mate,"move",x:Math.Sign(b.at.x)); Step(w,12);
        Act(w,mate,"move",x:Math.Sign(b.at.x)); Step(w,6); Act(w,mate,"move");
        ui.Press("repair:"+b.id);
        Need(g.Self.walk==b.id && mate.job==0,"captain not approaching");
        var prompt=w.Nearby(mate,s); Need(prompt.type==Touch.Patch && prompt.slot==b.id,"mate missing E prompt");
        Act(w,mate,"use",(int)prompt.type,prompt.slot);
        Need(b.worker==mate.id && mate.job==b.id,"local mate failed to claim job");
        ui.Press("repair:"+other.id);
        Need(g.Self.walk==other.id,"stale route blocked same-frame redeployment after mate took over");
        int first=b.install;
        Until(w,()=>other.worker==g.Id,100,"captain did not reach other socket");
        int second=other.install;
        Step(w,first-w.frame); Need(b.done==first+Fill && other.worker==g.Id,"mate handoff disturbed captain");
        Step(w,second-w.frame); Need(other.done==second+Fill && b.done==first+Fill,"captain handoff disturbed mate");
        Step(w,Fill); Need(w.Leaks(s)==0 && s.hull==79,"two cabin seals");
        Console.WriteLine("PASS E claim releases competing walk immediately; both crew independently launch robots");
    }
    static void DockDuringWalk() {
        var w=new World(); var s=w.Launch(1,"Helm",5,3); var captain=w.Player(1);
        var mate=w.Enlist(2,"Mate",s.id); w.Populate(false); Act(w,captain,"assist");
        var b=w.Hit(s,Area.Bow,9);
        Until(w,()=>s.combat==0,980,"combat lock");
        Act(w,mate,"patch",b.id); Need(mate.walk==b.id,"crew not en route");
        Act(w,captain,"dock");
        Need(s.docked && !w.holes.Any(),"port did not service hull");
        Released(w,b); // A same-frame view must not route to a deleted wound.
        Console.WriteLine("PASS docking clears in-flight crew route before the next tick");
    }
    static void CancelAndCross() {
        var w=new World(); var s=w.Launch(1,"Reach",24,3); var h=w.Player(1); w.Populate(false); Act(w,h,"assist");
        var point=Landmarks(24).First(a=>a.Zone==Area.Stern);
        var b=w.Hit(s,point.Zone,17,contact:point.At);
        Acquire(w,s,b,Room.Cabin,false,false); Step(w,Place-1);
        RoomOrder(w,h,Room.Deck); Released(w,b);
        Need(b.open && s.hull==83,"cancelled seal applied");
        Complete(w,s,b,Room.Deck,false,false);
        Need(!b.inside && s.hull==100,"stale cabin flag blocked plating");
        var mouths=Landmarks(24).Where(a=>a.Name.StartsWith("louvre-port")).ToArray();
        var a=w.Hit(s,Area.Drive,42,contact:mouths[0].At);
        var c=w.Hit(s,Area.Drive,9,contact:mouths[2].At);
        Need(V.Distance(a.at,c.at)>.5f && V.Distance(a.outlet,c.outlet)==0,"expected coincident deck socket");
        Acquire(w,s,a,Room.Deck,false,true); Denied(w,h,c); Step(w,Place);
        int first=a.done;
        var next=w.Nearby(h,s); Need(next.type==Touch.Patch && next.slot==c.id,"first robot blocked neighbour");
        Act(w,h,"use",(int)next.type,next.slot); Step(w,Place);
        int second=c.done; Need(first>0 && second==first+Place,"shared outlet lost a robot");
        RoomOrder(w,h,Room.Cabin); Step(w,first-w.frame);
        Need(w.holes.Single()==c && s.mode==Mode.Sailing && w.Loss(s,Area.Drive)==9,"drive threshold or wound identity lost");
        Step(w,second-w.frame); Need(!w.holes.Any(),"second robot deadlocked");
        Console.WriteLine("PASS 24 cabin abort -> exterior re-acquisition; two separate drive wounds at one socket finish independently");
    }
    static void ThinAir() {
        var w=new World(); var s=w.Launch(1,"Reach",10,3); var h=w.Player(1); w.Populate(false); Act(w,h,"assist");
        var loc=Landmarks(10).First(v=>v.Zone==Area.Hull).At;
        var b=w.Hit(s,Area.Hull,17,contact:loc);
        Until(w,()=>s.air<30,2700,"reserve not draining");
        Need(s.pressure==0 && !s.Lost(),"flat pressure should not consume the ship");
        Complete(w,s,b,Room.Cabin,false,false);
        float gas=s.air; Need(gas>0 && gas<20,"low reserve setup");
        Step(w,600);
        Need(s.pressure==5*gas && s.air==gas && s.hull==83,"wrong reserve-limited pressure");
        Complete(w,s,b,Room.Deck,false,false);
        Need(s.air==gas && s.pressure==5*gas,"plating invented gas");
        RoomOrder(w,h,Room.Helm); Act(w,h,"dock"); Need(s.air==100 && s.pressure==100,"port did not refill");
        Console.WriteLine($"PASS 10 zero pressure -> seal -> capped pressure {5*gas:F3}, reserve {gas:F3} unchanged through plating; dock restores gas");
    }
    static void Exhaustion() {
        var w=new World(); var s=w.Launch(1,"Reach",2,3); var h=w.Player(1); w.Populate(false); Act(w,h,"assist");
        RoomOrder(w,h,Room.Deck); Until(w,()=>h.hp<60,1200,"empty suit not draining health");
        var b=w.Hit(s,Area.ForeSail,17,contact:Wing("ForeStarboard"));
        Act(w,h,"patch",b.id);
        Until(w,()=>h.job==b.id,60,"did not reach wing before running out of health");
        Until(w,()=>h.hp<=0,Place-1,"suit exhaustion did not interrupt placement"); Released(w,b);
        ActAfterRespawn(w,h);
        Complete(w,s,b,Room.Deck,false,true);
        Console.WriteLine("PASS 02 exhausted EVA worker released the task; fresh suit and successful repair after respawn");
    }
    static void ActAfterRespawn(World w,Hand h) {
        Until(w,()=>h.hp>0,340,"crew did not respawn");
        Need(h.hp==h.MaxHealth() && h.tank==h.TankSize(),"respawn under-equipped");
    }
    static void Pileup(bool crawl) {
        var w=new World(); var s=w.Launch(1,"Reach",2,3); w.Populate(false);
        if (crawl) BuyCrawl(w,s,w.Player(1));
        var sites=Landmarks(2).ToList();
        var keel=Mesh(2).First(v=>v.Zone==Area.Keel && v.At.z< -15);
        var list=new[]{sites.First(q=>q.Zone==Area.Bow && q.At.x>0), sites.First(q=>q.Zone==Area.Stern && q.At.x<0),keel,
            sites.First(q=>q.Zone==Area.Drive),sites.Last(q=>q.Zone==Area.Drive)}.Concat(sites.Where(q=>q.Name.StartsWith("Curtain_Wing")));
        foreach (var t in list) w.Hit(s,t.Zone,t.Zone==Area.Drive?24:9,contact:t.At);
        Need(w.holes.Count==9 && w.Leaks(s)==3 && s.mode==Mode.Drifting,"mixed damage fixture");
        float minAir=100;
        int done=0;
        for (int i=0;i<2700 && w.holes.Count>0;i++) {
            w.Step(); minAir=Math.Min(s.air,minAir);
            foreach (var b in w.holes) {
                Need(w.people.Count(p=>p.job==b.id || p.walk==b.id)<=1,"duplicate assignment");
                if (b.worker!=0) Need(w.Player(b.worker)?.job==b.id && w.Player(b.worker).bot,"orphan job");
                if (b.done==w.frame+Fill) done++;
            }
        }
        Need(!w.holes.Any() && w.Leaks(s)==0 && s.mode==Mode.Sailing && s.hull==100 && w.Rigging(s)==1,"mixed queue deadlocked");
        Need(done==(crawl?12:11) && w.people.All(p=>p.hp==p.MaxHealth() && p.job==0 && p.walk==0),"wrong robot count or unsafe crew");
        Step(w,600); Need(s.air==minAir && s.pressure==100,"mixed leak pressure did not recover");
        Console.WriteLine($"PASS 02 2 bots / 9 wounds (3 leaks, 2 drives, 4 lower wings), crawl={crawl}: {done} robots, reserve {minAir:F3}");
    }
}
