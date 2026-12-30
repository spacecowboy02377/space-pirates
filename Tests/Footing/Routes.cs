using System;
using System.Linq;
using Solar;
using static Solar.Room;
using static System.MathF;

static partial class Footing {
    static void WalkTo(World w,Hand p,V point,Hand[] group,string route="path") {
        for(int i=0;i<180 && V.Distance(Feet(p),point)>.01f;i++) {
            V delta=point-Feet(p), d=delta.Length()>.2f?delta.Unit():delta/.2f;
            Move(w,p,d.x,d.z); Tick(w); Probe(route,w,group,moving:true,mover:p);
        }
        Need(V.Distance(Feet(p),point)<.01f,"walk failed");
        Move(w,p); Tick(w);
    }
    static void MarketDay() {
        var w=new World();var a=Crew(w);var b=Crew(w,101,5);
        Do(w,a[0],"dock"); Do(w,b[0],"course",-1);
        for(int i=0;i<600 && !w.Find(b[0].ship).docked;i++){Tick(w); Act(w,b[0],"dock");}
        Need(w.Find(b[0].ship).docked,"second hull did not dock");
        Everybody(w,a,Market); Probe("market 12",w,a);
        Everybody(w,b,Market); var all=a.Concat(b).ToArray(); Probe("market shared hall 24",w,all,trace:true);
        Need(all.All(h=>World.Vendor(h)==-1),"spawned inside vendor");
        Need(!Act(w,a[0],"buy",0) && !Act(w,a[1],"quest",1),"remote trade");
        for(int i=0;i<3;i++) {
            var h=a[i]; WalkTo(w,h,new V((i-1)*7,0,4),all);
            Need(World.Vendor(h)==i,"missed vendor");
            Do(w,h,i==2?"quest":"buy",i==0?0:i==1?4:1);
        }
        Need(w.Find(a[0].ship).crawl && a[1].kit==1 && a[2].contract==1,"trade effect");
        Do(w,a[0],"dock"); Do(w,b[0],"dock"); Tick(w);
        Need(all.All(h=>h.room==(h.rank==2?Helm:Cabin)),"market exit");
        Probe("cast off x2",w,all);
    }
    static void Lanes() {
        var w=new World(); var group=Crew(w); Everybody(w,group,Cabin);
        var p=group[11];var anchor=group[0];var at=Feet(anchor);
        WalkTo(w,p,new V(0,0,-14),group); WalkTo(w,p,at,group);
        Probe("stop on grating occupant",w,group);
        Need(V.Distance(at,Feet(anchor))<.0001f,"moved bystander");
        foreach(Room room in new[]{Cabin,Deck,Underbelly}) {
            Everybody(w,group,room);
            foreach(float sign in new[]{1f,-1f}) {
                for(int j=0;j<170;j++) {
                    if(j%10==0) Move(w,p,sign,sign);
                    var start=Feet(p); Tick(w);
                    bool deck=room==Deck;
                    float z=Math.Clamp(start.z+sign*.2f/Sqrt(2),deck?-9.2f:-16,deck?15.4f:16);
                    float beam=deck?3.35f-Max(0,z-7)*.161f:4;
                    float x=Math.Clamp(start.x+sign*.2f/Sqrt(2),-beam,beam);
                    Need(Abs(p.x-x)<.00001f && Abs(p.z-z)<.00001f,"lane changed");
                    Probe("cross",w,group,moving:true,mover:p);
                }
                Move(w,p); Tick(w); Probe($"{room} edge {sign}",w,group);
            }
        }
        Everybody(w,group,Deck);
        for(int j=0;j<100;j++) {
            if(j%10==0)foreach(var h in group) Move(w,h,0,1);
            Tick(w); Probe("bow",w,group,moving:true);
        }
        foreach(var h in group)Move(w,h);Tick(w,3);Probe("12 stopped at bow",w,group,trace:true);
    }
    static void Arrival() {
        var w=new World();var crew=Crew(w);Everybody(w,crew,Deck);
        var first=crew[0]; var last=crew[11];
        // Either an earlier OR later joiner may be the one walking. The one at rest must not be pushed.
        WalkTo(w,last,new V(0,0,8),crew);
        var at=Feet(last);WalkTo(w,first,at,crew);
        Need(Feet(last).Equals(at),"new arrival pushed an idle sailor");
        Probe("earlier ID stops on later",w,crew);
        var positions=crew.Select(Feet).ToArray();Tick(w,15);
        Need(positions.SequenceEqual(crew.Select(Feet)),"position churn after stop");
    }
    static void Stations() {
        var w=new World(); var crew=Crew(w);
        foreach(Room r in new[]{Gun,Lookout}) for(int k=0;k<(r==Gun?8:4);k++) {
            var p=crew[1];var q=crew[2]; Post(w,p,r,k);Use(w,p,Touch.Unmount);Tick(w);
            Post(w,q,r,k);Tick(w);
            Need(!Act(w,p,"room",(int)r,k),"stole a human post");
            Probe($"{r} occupied {k}",w,new[]{p,q});
            Use(w,q,Touch.Unmount);Tick(w);Probe($"{r} E exit {k}",w,new[]{p,q});
            Need(new[]{p,q}.All(h=>w.Nearby(h,w.Find(h.ship)).slot==k && w.Nearby(h,w.Find(h.ship)).type==(r==Gun?Touch.Battery:Touch.Watch)),"lost post prompt");
        }
    }
    static void Repairs() {
        var (w,_,b)=Disable(); var t=w.Find(b[0].ship); var hole=w.holes.Single();
        Everybody(w,b,Deck);var worker=b[0];var mate=b[1]; var end=hole.outlet;end.y=0;
        Do(w,worker,"patch",hole.id);int count=0;
        while(worker.job==0 && count++<160){
            float gap=V.Distance(Feet(worker),end);Tick(w); Probe("route",w,b,moving:true,mover:worker);
            if(worker.job==0)Need(Abs(gap-V.Distance(Feet(worker),end)-.2f)<.0001f,"routed step changed");
        }
        var at=Feet(worker); float radius=V.Distance(at,end);
        Need(radius<1.1f && worker.job==hole.id && hole.worker==worker.id && hole.install==w.frame+90,"repair claim or range");
        Need(!Act(w,mate,"patch",hole.id),"stolen claim");
        WalkTo(w,mate,at,b); Probe("crew at deploying worker",w,b);
        Need(w.frame<hole.install && V.Distance(at,Feet(worker))==0,"worker displaced");
        int finish=hole.install+450; Tick(w,hole.install-w.frame-1);
        Need(worker.job==hole.id && V.Distance(at,Feet(worker))==0,"early release");
        Tick(w); Need(hole.done==finish && worker.job==0,"bad robot handoff");
        Probe("hand-off",w,b); Tick(w,449); Need(w.holes.Contains(hole),"early finish"); Tick(w);
        Need(!w.holes.Any() && t.mode==Mode.Sailing,"failed restoration");
        Console.WriteLine($"PASS drive dispatch {count} ticks, radius {radius:F4}m, 90 + 450 ticks, restoration frame {w.frame}");
    }
    // One real in-process session, including the join snapshot delivered before the first tick.
    static void Session() {
        var host=new GameSession(); host.Begin(new Passage{name="Gale",design=2,crew=4});
        var clients=new GameSession[12];clients[0]=host;host.Send=(id,data)=>clients[id].Receive(0,data);
        for(int i=1;i<12;i++) {
            int j=i;var peer=clients[i]=new GameSession();peer.Send=(_,data)=>host.Receive(j,data);
            peer.Request(new Passage{name="Seat"+i,join=-1});
            Need(peer.Self!=null && peer.Self.ship==host.Vessel.id,"peer join");
        }
        Probe("join packet 11 below",clients[11].State,clients[11].State.people.Where(h=>h.room==Cabin).ToArray());
        foreach(var peer in clients)new Instruments(peer).Press("deck");
        for(int i=0;i<3;i++)host.Tick();
        var reference=host.State.people.Select(Feet).ToArray();
        Need(host.State.people.All(h=>h.room==Deck),"deck key");
        Need(clients.All(g=>g.State.frame==host.State.frame && g.State.people.Select(Feet).SequenceEqual(reference)),"peer positions");
        Probe("12 decoded / host",host.State,host.State.people.ToArray());
    }
}
