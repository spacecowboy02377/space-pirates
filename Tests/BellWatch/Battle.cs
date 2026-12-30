using System;
using System.Linq;
using System.Collections.Generic;
using Solar;

static partial class Party {
    public static Order Lance(World live,int actor,Ship target)=>Aim(live,actor,target);
}

static partial class Bell {
    // A separate legal 12-v-12 crossing: make a real air leak after disabling the drive.
    static void Battle(){
        var host=new GameSession();host.Begin(new Passage{name="Cinder",design=24,crew=12});
        var w=host.State;var target=host.Vessel;
        var peers=new Dictionary<int,GameSession>();int denials=0;
        host.Send=(i,p)=>{if(p[0]==Codec.Denied)denials++;peers[i].Receive(0,p);};
        GameSession Join(string name,int ship){
            int i=peers.Count+1;var g=new GameSession();peers.Add(i,g);
            g.Send=(_,p)=>host.Receive(i,p);
            g.Request(new Passage{name=name,design=2,crew=12,join=ship});
            Need(g.Id>0&&g.Self!=null,"no berth: "+name);return g;
        }
        var guards=Enumerable.Range(1,11).Select(i=>Join("Guard"+i,-1)).ToArray();
        var rival=Join("Rook boarded Lee",0);var origin=rival.Vessel.id;
        var raiders=new[]{rival}.Concat(Enumerable.Range(1,11).Select(i=>Join(i==11?new string('W',18):"Raider"+i,origin))).ToArray();
        var pilot=new Instruments(host);var visitor=new Instruments(rival);var guard=new Instruments(guards[^1]);
        void Advance(int n){for(int i=0;i<n;i++)host.Tick();}
        void Order(GameSession g,string op,int n=0,int m=0)=>Need(g.Input(new Order{op=op,n=n,m=m}),"submit "+op);
        Order(raiders[1],"room",(int)Room.Lookout,2);
        Order(guards[^1],"room",(int)Room.Lookout,1);
        Advance(3);
        Need(host.Connections==23&&w.people.Count==24&&w.people.All(p=>!p.bot),"incomplete roster");
        Need(guards[^1].Self.rank==0&&guards[^1].Self.room==Room.Lookout,"wrong deckhand");
        pilot.View();visitor.View();guard.View();
        Need(rival.Input(Party.Lance(w,rival.Id,target)),"lance");Advance(15);
        Need(target.mode==Mode.Drifting&&w.CanBoard(w.Find(origin),target),"not disabled");
        Order(raiders[1],"fire",target.id,(int)Area.Hull);Advance(12);
        var breach=w.holes.Single(b=>b.ship==target.id&&b.open);
        var warning=w.events.Single(e=>e.kind=="breach"&&e.ship==target.id).text;
        Need(denials==0&&target.air<100,"no real leak");
        if(pipe){Serve(host,pilot,visitor,raiders);return;}
        Capture("leak",host,pilot.View());Capture("guest-before",rival,visitor.View());
        int at=w.frame;
        Order(rival,"board",target.id);
        var one=Capture("one",host,pilot.View());
        Need(one[0]==rival.Self.name+" boarded "+target.name,"changed single arrival");
        Need(rival.Self.aboard==0&&w.Player(rival.Id).aboard==target.id,"predicted guest crossing");
        foreach(var g in raiders.Skip(1))Order(g,"board",target.id);
        var all=w.events.Where(e=>e.ship==target.id&&e.frame==at&&e.kind=="alarm").ToArray();
        Need(all.Length==12&&all.Select(e=>e.text).SequenceEqual(raiders.Select(g=>g.Self.name+" boarded "+target.name)),"missing names or extra signals");
        var instant=Capture("twelve",host,pilot.View());
        Need(w.frame==at&&denials==0,"board required time or was refused");
        if(!before)Need(instant.SequenceEqual(new[]{$"12 boarded #{target.id} from #{origin}",warning,"Drive damaged","Disabled • boarding possible"}),"late or masked air leak: "+string.Join(" / ",instant));
        Advance(3);
        Need(peers.Values.All(g=>g.State.frame==w.frame)&&raiders.All(g=>g.Self.aboard==target.id),"snapshot divergence");
        Need(Codec.Print(w)==Codec.Print(rival.State),"different authoritative world");
        Capture("captain",host,pilot.View());Capture("intruder",rival,visitor.View());Capture("lookout",guards[^1],guard.View());
        Order(guards[^1],"room",(int)Room.Helm);
        Need(denials==1&&guards[^1].Notice!=""&&w.Player(guards[^1].Id).room==Room.Lookout,"denied takeover or warning lost");
        var refusal=guard.View();Need(refusal.rankName=="Deckhand"&&refusal.defending&&!refusal.canPilot,"rank altered by paint");
        Capture("refusal",guards[^1],refusal);
        void Log(string name,GameSession g,Instruments ui){
            ui.Press("tab:5");var crew=ui.View();Need(crew.items.Any(i=>i.key=="tab:8"),"no crew route to log");
            Capture("crew-"+name,g,crew);
            ui.Press("tab:8");var view=ui.View();Need(view.tab==8,"log not open");Capture(name,g,view);
            var rows=view.items.Select(i=>i.text).ToArray();
            if(!before){
                foreach(string original in all.Select(e=>e.text).Append(warning).Append("Disabled • boarding possible"))
                    Need(rows.Count(t=>t.Contains(original,StringComparison.Ordinal))==1,"missing or duplicated log: "+original);
            }
            Need(view.items.All(i=>i.key==""||i.key=="tab:7"),"log acquired a command");ui.Press("tab:0");
        }
        Log("log-captain",host,pilot);Log("log-intruder",rival,visitor);
        foreach(var g in raiders)Order(g,"return");Advance(3);
        Need(w.people.All(q=>q.aboard==0),"withdrawal");
        Capture("withdrawn",rival,visitor.View());Capture("withdrawn-home",host,pilot.View());
        foreach(int age in new[]{169,170,200,201}){
            Advance(at+age-w.frame);var text=Capture("age-"+age,host,pilot.View());
            if(!before)Need(text.Length==(age<200?4:age==200?1:0)&&(age>200||text[0]==instant[0]),"managed TTL at "+age);
        }
        // Deploy as an ordinary deckhand. Require both exact timers and the actual handoff.
        var worker=guards[3];Order(worker,"patch",breach.id,1);
        for(int i=0;i<180&&breach.worker==0;i++)Advance(1);
        Need(breach.worker==worker.Id&&breach.install-w.frame==90,"placement timer");
        int started=w.frame;Advance(89);Need(breach.worker==worker.Id&&breach.done==0,"early handoff");
        Advance(1);Need(breach.worker==0&&breach.done-w.frame==450&&breach.open,"robot timer");
        Advance(449);Need(breach.open,"early seal");Advance(1);Need(!breach.open&&denials==1,"repair failed");
        Log("log-after-timeout",host,pilot);
        Console.WriteLine($"PASS orders, air leak, {all.Length} arrivals #{origin} -> #{target.id}, host same tick / peers +3; denied helm; repair {started}/{started+90}/{w.frame}");
    }
}
