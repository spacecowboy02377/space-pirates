using Solar;
using static Assure;

static partial class Replay {
    // Each probe which might actually fire starts afresh: an illegal second launch cannot
    // poison the remainder of the timing oracle. Zero is the outgoing shot's frame.
    static Match.Result Take(string id,Match r,Display who,int start,int clock,int kind) {
        int age=r.W.frame-start, left=clock-age;
        Need(who.G.Self.room==r.Actor(who).room && who.G.Self.slot==r.Actor(who).slot,"unconfirmed probe: "+id);
        return r.Read(id,who,start,left>0?"reload":"ready",left,"primary",left>0?"deny":"shot",kind);
    }

    static void Guest(int age,int opening) {
        using var r=new Match();
        var a=r.Captain; var b=r.Join();
        int selected=opening==1?2:1;
        r.Arm(a,"gun:0",opening);
        // Align every independent terminal probe with an actual 10 Hz snapshot,
        // including a genuine +1 arrival, without forging a snapshot or an ACK.
        r.Tick((3-age%3)%3);
        int start=r.Open(a,opening);
        r.Press(a,"helm"); r.Arm(b,"gun:0",selected);
        string key=$"guest/{opening}-{selected}/{age}";
        if(age==3) {
            r.Read(key+"/in-flight",b,start,"pending");
            r.Tick(1);
            r.Read(key+"/still-old",b,start,"pending");
        }
        r.Tick(start+age-r.W.frame);
        Need(b.G.State.frame==r.W.frame && b.G.Vessel.ammo==r.S.ammo,"missed aligned frame");
        Take(key,r,b,start,Cadence[opening],selected);
    }

    static void Change(string name,string second,bool same,int first,int when) {
        using var r=new Match();
        var a=r.Captain;var b=same?a:r.Join();
        r.Arm(a,"gun:0",first); int start=r.Open(a,first);
        int selected=first==1?2:1;
        if(!same)r.Press(a,"helm");
        r.Arm(b,second,selected);r.Tick(when);
        int clock=(same || second=="gun:0") && second!="helm"?Cadence[first]:0;
        Take("switch/"+name,r,b,start,clock,second=="helm"?4:second.StartsWith("look")?2:selected);
    }

    // A cooling hand meets a different cooling gun. Whichever last launch takes
    // longer must set the stop time, independent of the next selected round.
    static void TwoClocks(int first,int other,int age) {
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(a,"gun:2",first);r.Arm(b,"gun:0",other);r.Tick(3);
        int start=r.Open(a,first);r.Open(b,other);
        r.Press(b,"cabin"); r.Arm(a,"gun:0",0);r.Tick(age);
        Take($"both/{first}-{other}/{age}",r,a,start,Math.Max(Cadence[first],Cadence[other]),0);
    }

    static void Lookout(bool samePost) {
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(a,"look:0",1); int start=r.Open(a,2);r.Press(a,"helm");
        r.Arm(b,samePost?"look:0":"look:1",1);r.Tick(3);
        Take("watch/"+(samePost?"same":"other"),r,b,start,samePost?Cadence[5]:0,2);
    }

    static void CutOff(bool back) {
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(b,"gun:0",1);r.Tick(3);int start=r.Open(b,1);
        r.Cut(b);
        r.Arm(a,"gun:0",2);
        if(!back){Take("cut/captain",r,a,start,Cadence[1],2);return;}
        r.Read("cut/relief",a,start,"reload",Cadence[1]);
        r.Tick(1);r.Press(a,"helm");
        var mate=r.Join(true,b);
        Need(mate.G.Id==b.G.Id && !mate.G.Self.bot && !mate.G.Self.relief,"resume lost original berth");
        r.Arm(mate,"gun:0",2);r.Tick(2);
        Take("cut/handback",r,mate,start,Cadence[1],2);
        r.Read("cut/notice",mate,start,"reload",Cadence[1]-3);
        r.Tick(3);r.Read("cut/confirmed",mate,start,"reload",Cadence[1]-6);
    }

    static void Bot(bool guest) {
        using var r=new Match(6);var a=r.Captain;var b=guest?r.Join():a;
        r.Press(a,"target:"+r.Enemy.id);r.Press(a,"volley");
        int limit=r.W.frame+90;
        while(r.S.ammo==70 && r.W.frame<limit) r.Tick(1);
        int start=r.W.frame;
        var launches=r.W.events.Where(e=>e.frame==start && e.ship==r.S.id && e.who<0).ToArray();
        var bolts=r.W.shots.Where(s=>s.owner==r.S.id).ToArray();
        Need(launches.Length>0 && launches.Length==bolts.Length && r.S.ammo==70-bolts.Length,"expected identifiable hired gunfire");
        // Pair the first bot's launch signal with the actual bolt at that muzzle.
        var launch=launches.First(e=>r.W.Player(e.who).room==Room.Gun);
        var gunner=r.W.Player(launch.who);int slot=gunner.slot;
        // A watch command is made inside Tick; by the observation it may already have flown one step.
        var matching=bolts.Where(s=>Math.Min(V.Distance(s.p,launch.at),V.Distance(s.p-s.v*(1f/30),launch.at))<.01f).ToArray();
        Need(gunner.bot && matching.Length==1 && matching[0].target==r.Enemy.id,"ambiguous bot muzzle: "+Codec.Print(new{launch,bolts,gunner.bot}));
        var bolt=matching[0];
        r.History.Add(new{frame=start,who=gunner.id,post="Gun",slot,bolt.kind,signal=launch.id,r.S.ammo});
        r.Press(a,"volley");Need(r.S.focus==0,"bot volley not stopped");
        r.Arm(b,"gun:"+slot,1);
        Need(gunner.room!=Room.Gun || gunner.slot!=slot,"bot not displaced");
        int age=guest?3-start%3:0; r.Tick(age);
        Take("watch/bot-"+(guest?"guest":"captain"),r,b,start,Cadence[bolt.kind],1);
    }

    // Two matched shots, identical shooter/target, ammo and receiving station. Only the
    // previous launch station changes. Compare entire serialized Readouts, not source text.
    static void Twin(bool hot,int first,bool late,bool deckhand=false) {
        using var r=new Match(deckhand?4:3);var a=r.Captain;
        if(deckhand){r.Join();r.Join();}
        var b=late?null:r.Join();
        string family=deckhand?"deckhand":late?"late":"twin";
        r.Arm(a,hot?"gun:0":"gun:2",first);int start=r.Open(a,first);
        r.Press(a,"helm");
        if(late){r.Tick(6);b=r.Join();}
        int selected=first==1?2:1;
        r.Arm(b,"gun:0",selected);r.Tick(3);
        Need(r.Actor(b).rank==(deckhand?0:1) && r.S.ammo==69 && b.G.Vessel.ammo==r.S.ammo,"unmatched twin");
        string label=$"{family}/{first}/"+(hot?"hot":"cold");
        var result=Take(label,r,b,start,hot?Cadence[first]:0,selected);
        if(family!="twin" || first!=1)return;
        // Distinguish whether the launch was *legal* (scored above) from whether the
        // following displays correctly reflect what happened, even after a bad launch.
        int trigger=r.W.frame;
        foreach(int dt in new[]{0,1,3,6}) {
            r.Tick(trigger+dt-r.W.frame);
            int left=result.kind>=0?Cadence[selected]-dt:Cadence[first]-(r.W.frame-start);
            r.Read(label+"/echo-"+dt,b,trigger,result.kind>=0 && dt<3?"pending":"reload",left,kind:selected);
        }
    }

    static void Transfers() {
        foreach(var pair in new[]{(1,2),(2,1),(0,0),(3,0)}) {
            int edge=Cadence[pair.Item1];
            foreach(int t in new[]{0,1,3,6,edge-1,edge}) Relay(pair.Item1,pair.Item2,t);
            if(pair.Item1==1 || pair.Item1==2)
                foreach(int t in new[]{1,3,6,edge-1,edge})Guest(t,pair.Item1);
        }
        Change("fresh-other","gun:2",false,1,3);
        Change("personal-other","gun:2",true,1,3);
        Change("personal-round","gun:0",true,2,3);
        Change("personal-to-watch","look:0",true,1,3);
        Change("free-watch-same-index","look:0",false,1,3);
        Change("ready-lance","helm",true,1,0);
        foreach(int t in new[]{3,Cadence[2]+3,Cadence[1]}) {TwoClocks(2,1,t);TwoClocks(1,2,t);}
        foreach(bool flag in new[]{false,true}){
            Lookout(flag);CutOff(flag);Bot(flag);
            Twin(flag,1,false);Twin(flag,2,false);Twin(flag,1,true);Twin(flag,1,false,true);
        }
    }
}
