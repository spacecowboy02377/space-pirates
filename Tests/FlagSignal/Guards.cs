using System;
using System.Linq;
using Solar;

// Reuse the unmodified VolleyIntent fixture and real, in-memory v4 connection.
static class FlagSignal {
    public static int Main(string[] args)=>Trial.RunChecks(args);
}
sealed partial class Trial {
    static int checks,bad;
    public static int RunChecks(string[] args) {
        if(args.SequenceEqual(new[]{"--paint"})){
            var a=new Trial(2,true);a.F("Order volley");a.Tick(3);
            Console.WriteLine(Codec.Print(new{ui=a.ui.View(),world=a.captain.State,id=a.captain.Id,online=true,signal=0}));
            a.F("Hold fire");a.Tick(3);
            Console.WriteLine(Codec.Print(new{ui=a.ui.View(),world=a.captain.State,id=a.captain.Id,online=true,signal=0}));
            return 0;
        }
        bool worldOnly=args.SequenceEqual(new[]{"--world"});
        if(!worldOnly&&args.Length!=0)return Main(args);
        int rc=worldOnly?0:Main(args);
        foreach(int hull in new[]{2,5,10,24}) {
            void Guard(string name,Action<Trial> run,bool guest=false,bool raid=false) {
                checks++;
                try {
                    var a=new Trial(hull,guest,raid);run(a);
                    a.Need(a.failures.Count==0,string.Join(", ",a.failures));
                    Console.Error.WriteLine($"PASS {hull} {name}");
                }catch(Exception ex){bad++;Console.Error.WriteLine($"FAIL {hull} {name}: {ex.Message}");}
            }
            Guard("hold-authority",a=>a.HoldAuthority(),true);
            Guard("protection",a=>a.Protection(),true);
            Guard("arc-reload",a=>a.ArcReload(),true);
            Guard("inherited-orders",a=>a.Inherit());
            Guard("disabled-authority",a=>a.DisabledAuthority(),raid:true);
            if(worldOnly){
                Guard("accept",a=>a.Capture(Fate.Accept));
                Guard("bounty",a=>a.Capture(Fate.Bounty));
                Guard("reciprocal",a=>a.Capture(Fate.Reciprocal));
                Guard("early-break",a=>a.Capture(Fate.EarlyBreak));
                Guard("wreck",a=>a.LostGuidance());
                continue;
            }
            Guard("hold-wire",a=>a.HoldWire(),true);
            Guard("stale-row",a=>a.StaleRow(),true);
            Guard("confirm-only",a=>a.ConfirmOnly());
            Guard("pending-lookout",a=>a.PendingLookout(),true);
            Guard("first-watch",a=>a.Advice(),raid:true);
            Guard("native-ack",a=>a.NativeAck(),true);
            Guard("hidden-helm",a=>a.HiddenHelm(),true);
        }
        Console.Error.WriteLine($"FlagSignal: {checks-bad}/{checks} guards passed");
        return Math.Max(rc,bad==0?0:1);
    }
    void HoldAuthority() {
        var enemy=W.Launch(101,"Other",flag.design,4);
        var me=W.Player(captain.Id);var mate=W.Enlist(102,"Mate",flag.id);
        bool Send(Hand h,int id,int zone=1,int k=1)=>W.Act(h.id,new Order{op="focus",n=id,m=zone,k=k});
        Need(Send(me,rival.id,4,0)&&flag.focus==rival.id&&flag.aim==4,"standing order");
        Need(!Send(mate,rival.id)&&!Send(me,rival.id,-1)&&!Send(me,rival.id,7)&&!Send(me,0),"bad hold accepted");
        Need(!Send(me,enemy.id)&&flag.focus==rival.id&&flag.aim==4,"hold retasked a newer order");
        Need(Send(me,rival.id,2)&&flag.focus==0,"hold rejected");
        int previous=flag.aim;
        Need(Send(me,rival.id,3)&&flag.focus==0&&flag.aim==previous,"repeat restarted or re-aimed fire");
        Need(!Send(me,enemy.id,1,2)&&flag.focus==0,"unknown focus action");
        Need(flag.protection>0 && flag.combat==0 && flag.postReady.All(n=>n==0),"selection cost grace or post");
        Tick(12);Need(flag.ammo==70&&launches.Count==0,"post-hold launch");
    }
    void HoldWire() {
        var send=captain.Send;Order packet=null;
        captain.Send=(peer,bytes)=>{if(bytes[0]==Codec.Run)packet=Codec.Unpack<Order>(bytes);send(peer,bytes);};
        F("Order volley"); Tick(6);
        Need(launches.Count==1&&flag.protection==0&&flag.combat>0,"real engagement");
        var ready=flag.postReady.ToArray();var me=W.Player(captain.Id);
        Need(ready.Any(n=>n>Now),"battery not cooling");
        F("Hold fire");
        Need(Codec.Protocol==4&&packet?.op=="focus"&&packet.k==1&&packet.n==rival.id&&packet.at?.Matches(me,flag,Now)==true,"no bound v4 Hold");
        Need(W.Act(me.id,packet)&&flag.focus==0&&flag.postReady.SequenceEqual(ready)&&flag.combat>0,"repeat changed combat or post");
        Act(me,"focus",rival.id,4);Act(me,"room",(int)Room.Lookout);Act(me,"room",(int)Room.Helm);
        Need(!W.Act(me.id,packet)&&flag.focus==rival.id&&flag.aim==4,"old occupancy disarmed new order");
        packet.at.revision=me.stationRevision;Tick(10);
        Need(!W.Act(me.id,packet)&&flag.focus==rival.id&&flag.postReady.SequenceEqual(ready),"expired Hold accepted");
    }
    void StaleRow() {
        var spare=W.Launch(101,"Spare",flag.design,4);
        F("Order volley"); Tick(3);
        var row=Show("shown Hold").items.Single(i=>i.sub=="F");
        Need(row.text=="Hold fire","not Hold");
        ui.Press(row.key);Tick(3);Show("fresh paint");
        ui.Press(row.key);ui.Press(row.key);ui.Press(row.key);
        Need(flag.focus==0,"cached Hold became a toggle after paint");
        ui.Press("next");F("Order volley");Tick(3);Show("new lock");
        Need(flag.focus==spare.id,"no new order");
        ui.Press(row.key);Tick(6);
        Need(captain.Notice.Contains("Fire order changed"),"missing stale Hold denial");
        Need(flag.focus==spare.id&&launches.All(b=>b.target==spare.id),"old row affected new target");
    }
    void ConfirmOnly() {
        var other=W.Launch(101,"Other",flag.design,4);
        Act(Rival,"course",-1);Until(()=>V.Distance(rival.p,Orbit.Port())<99,240,"port");
        F("Order volley");Act(Rival,"dock");
        var changed=Show("auto-selected");
        Need(changed.locked==other.id&&changed.secondary=="Confirm target","automatic lock needs confirmation");
        F(changed);Tick(6);F(changed);Need(flag.focus==0&&launches.Count==0,"cached confirmation launched");
        F("Order volley");Tick(6);Need(flag.focus==other.id&&launches.Single().target==other.id,"explicit F blocked");
    }
    void PendingLookout() {
        var idle=Show("helm volley");
        F("Order volley");Tick(3);var held=Show("helm");
        ui.Press("look");F(held);
        Need(flag.focus==rival.id&&rival.spot==0,"old helm press crossed pending station");
        F("Mark target");Need(rival.spot==14&&flag.focus==rival.id&&flag.protection==0,"pending F not a mark");
        Tick(3);F("Mark target");Need(rival.spot==14&&flag.focus==rival.id,"confirmed F not a mark");
        F(held);Need(flag.focus==rival.id,"cached Hold crossed confirmed station");
        F(idle);Need(flag.focus==rival.id,"stale volley crossed confirmed station");
    }
    void HiddenHelm() {
        var input=new FlightDispatch(captain,ui);
        input.Press("secondary");Tick(3);Need(input.Paint(),"no painted Hold");
        input.Hidden=true;input.Press("secondary");Tick(3);
        Need(flag.focus==0&&input.Info.secondary=="Order volley","hidden Hold was lost");
        input.Press("secondary");Need(flag.focus==rival.id,"hidden strip pinned previous Hold");
    }
    void NativeAck() {
        var spare=W.Launch(101,"Spare",flag.design,4);
        var input=new FlightDispatch(captain,ui);
        Need(!input.Paint(),"idle highlighted");
        input.Press("secondary");Tick(3);Need(input.Paint(),"no highlighted Hold");
        input.Press("secondary");Need(input.Paint()&&flag.focus==0,"missing pre-ack Hold");
        Tick(3);Need(input.Info.secondary=="Order volley","native Info not refreshed");
        input.Press("secondary");Need(flag.focus==0,"native F rearmed before repaint");
        input.Press(input.Info.items.Single(i=>i.sub=="F").key);
        Need(flag.focus==0,"native K row rearmed before repaint");
        Need(!input.Paint(),"Hold stayed highlighted");
        input.Press("secondary");Tick(3);Need(input.Paint(),"fresh F ignored");
        input.Press("next");input.Press("secondary");Need(flag.focus==spare.id,"native T+F blocked");
        Tick(3);Need(input.Paint(),"switch not acknowledged");
        input.Press("look");input.Press("secondary");
        Need(spare.spot==14&&flag.focus==spare.id,"native 5+F not a mark");
    }
    void Protection() {
        var other=W.Launch(100,"Other",flag.design,4);
        Act(Rival,"focus",other.id,3);
        Need(flag.protection>0&&!W.Act(Rival.id,new Order{op="focus",n=flag.id,m=2})&&rival.focus==other.id&&rival.aim==3,"protected target displaced valid order");
        Need(W.Act(Rival.id,new Order{op="focus",n=other.id,m=3})&&rival.focus==0,"plain focus stopped toggling");
    }
    void ArcReload() {
        // Leave room for the missile to reach its guidance window before impact.
        for(int i=0;i<4;i++){Act(Rival,"move",z:1);Tick(12);}
        Until(()=>V.Distance(flag.p,rival.p)>75,90,"open missile range");
        var me=W.Player(captain.Id);int side=V.Dot(rival.p-flag.p,flag.Right())>0?1:0;
        var missile=new Order{op="fire",n=rival.id,m=1,k=1};
        Act(me,"room",(int)Room.Gun,side^1);
        Need(!W.Act(me.id,missile)&&flag.protection>0&&flag.ammo==70&&flag.postReady.All(p=>p==0),"wrong side launched or cost grace");
        Act(me,"room",(int)Room.Gun,side);Need(W.Act(me.id,missile),"valid missile refused");
        int cooldown=flag.postReady[side];var shot=W.shots.Single();
        Act(me,"room",(int)Room.Helm);Act(me,"focus",rival.id,4);Act(me,"focus",rival.id,4,1);
        var relief=W.Enlist(205,"Relief",flag.id);Act(relief,"room",(int)Room.Gun,side);
        Need(cooldown>Now&&flag.postReady[side]==cooldown&&!W.Act(relief.id,missile)&&flag.ammo==69&&flag.protection==0,"hold reset mount");
        Need(shot.target==rival.id&&shot.area==1&&shot.kind==1,"hold redirected manual missile");
        Guidance(shot,true);
    }
    void DisabledAuthority() {
        var other=W.Launch(101,"Other",flag.design,4);
        Act(host.Self,"special",rival.id,(int)Area.Drive);
        Until(()=>rival.mode==Mode.Drifting,45,"drive remained active");
        Act(host.Self,"focus",other.id,6);
        Need(!W.Act(host.Id,new Order{op="focus",n=rival.id,m=2})&&flag.focus==other.id&&flag.aim==6,"disabled contact took over valid order");
    }
    void Advice() {
        F("Order volley");var view=Show("first watch");
        Need(view.secondary=="Hold fire"&&view.advice.Contains("F to hold fire"),"lost helm advice: "+view.advice);
        F(view);Need(flag.focus==0,"first watch Hold");
    }
    void Inherit() {
        var outsider=W.Launch(101,"Neutral",flag.design,3);
        var escort=W.Launch(102,"Escort",flag.design,3);
        var aboard=W.Captain(escort.id);var former=Rival;
        // The opponent secures their own prize first, via the same real lance and surrender path.
        void Take(Hand captain,Ship victim) {
            var lost=W.Captain(victim.id);
            Need(W.Act(captain.id,new Order{op="special",n=victim.id,m=(int)Area.Drive,x=-.065f,y=-.02f}),"lance refused");
            Until(()=>victim.mode==Mode.Drifting,20,"missed drive");
            Act(captain,"board",victim.id);Act(lost,"yield");Act(captain,"accept",victim.id);
        }
        Take(former,escort);Act(former,"appoint",escort.id,aboard.id);
        Need(escort.leader==rival.id&&W.Captain(escort.id)==aboard,"first commission");
        Act(host.Self,"focus",escort.id,2);Act(aboard,"focus",flag.id,3);Act(W.Captain(outsider.id),"focus",escort.id,5);
        Take(host.Self,rival);
        Need(escort.leader==flag.id&&flag.focus==0&&escort.focus==0,"allied reciprocal focus survived inheritance");
        Need(outsider.focus==escort.id&&outsider.aim==5,"capture removed third party order");
        Act(aboard,"break");Tick(42);
        Need(flag.focus==0&&escort.focus==0,"old order came back on break");
    }
}
