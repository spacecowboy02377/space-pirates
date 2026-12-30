using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Solar;
using static Check;

static class Check {
    public static int Gaps;
    public static void Need(bool condition,string why){if(!condition)throw new InvalidOperationException(why);}
    public static void Expect(bool condition,string why){if(!condition){Gaps++;Console.WriteLine("GAP "+why);}}
    static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var cases=new[]{("iron",2,10), ("gold",5,20), ("ram",10,30), ("ghost",24,40), ("long-gold",2,50), ("long-iron",5,60)};
        var remaining=args.ToHashSet();
        try {
            foreach(var (name,design,duration) in cases){
                if(args.Length>0&&!remaining.Remove(name))continue;
                using var voyage=new CrewRun(name,design,duration%20!=0);
                voyage.Friendly(duration);voyage.Finish();
            }
            if(args.Length==0||remaining.Remove("reset")){
                using var reset=new CrewRun("reset",24,true);
                reset.ResetCut();reset.Finish();
            }
            if(args.Length==0||remaining.Remove("quiet")){
                using var quiet=new CrewRun("quiet",10,true);
                quiet.QuietPosts();quiet.Finish();
            }
            if(args.Length==0||remaining.Remove("defence")){
                using var plain=new CrewRun("exposed",2,true,true);
                var a=plain.Defend(false);plain.Finish();
                using var covered=new CrewRun("covered",2,true,true);
                var b=covered.Defend(true);covered.Finish();
                Need(a.launch==b.launch&&a.bolt==b.bolt&&a.loss>b.loss&&b.loss==0,"intercept did not spare damage from same shot");
                Console.WriteLine($"  DEFENCE f{a.launch} type={a.kind}, first shot loss {a.loss:F2} vs {b.loss:F2}");
            }
            if(args.Length==0||remaining.Remove("escort")){
                using var raid=new CrewRun("escort",2,false,true);
                raid.Escort(false);raid.Finish();
            }
            if(args.Length==0||remaining.Remove("fleet")){
                using var fleet=new CrewRun("fleet",2,true,true);
                fleet.Escort(true);fleet.Finish();
            }
            Need(remaining.Count==0,"unknown case: "+string.Join(',',remaining));
            Console.WriteLine($"Gameplay checks passed. HUD findings: {Gaps}");
            return Gaps==0?0:3;
        }catch(Exception e){Console.Error.WriteLine("FAILED "+e);return 1;}
    }
}

sealed partial class CrewRun {
    void Contract(Deposit n){
        int job=n.gold?2:1;
        Helm.Press("dock");Tick();
        Need(crew.All(p=>p.S.docked),"opening dock");
        Mate.Press("dock","Only the captain can cast off");Tick();
        Need(Main.docked,"guest cast off");
        var pier=Mate.See("first dock");
        Expect(pier.tip.Contains("G ")&&pier.tip.Contains("market")&&!pier.tip.Contains("O "),name+": docked officer lacks market entry cue");
        Mate.Press("market");Tick();
        for(int i=0;i<4;i++){Mate.Move(i==0?0:1,i==0?1:0);Tick(12);}
        Mate.Move(0,0);Tick();
        Need(World.Vendor(Mate.H)==2&&Mate.Row(6,"quest:"+job).sub=="+175 cr","factor inaccessible");
        Mate.Click(6,"quest:"+job);Tick();
        Need(Mate.H.contract==job&&Mate.H.progress==0&&Mate.H.credits==250&&Watch.H.contract==0,"job not personal");
        Helm.Press("dock");Tick();
        Need(!Main.docked&&Mate.H.room==Room.Cabin&&Helm.H.room==Room.Helm,"cast off failed");
    }
    void Stations(){
        var open=Mate.Panel(2);
        Need(!open.items.Any(i=>i.key=="helm")&&open.items.Count(i=>i.key.StartsWith("gun:"))==8&&open.items.Count(i=>i.key.StartsWith("look:"))==4,"officer station set");
        string requested=Mate.Row(2,"look:0").key;
        Watch.Click(2,"look:0");
        Need(Watch.View.readiness=="Pending"&&Watch.H.room==Room.Cabin&&W.Player(Watch.Id).room==Room.Lookout,"predicted station");
        Mate.Press(requested,"occupied");Tick();
        var taken=Mate.Panel(2).items.Single(i=>i.text=="Bow");
        Need(taken.key==""&&taken.sub.StartsWith("P"+Watch.Id+" ")&&Watch.Row(2,"look:0").sub=="YOU"&&Mate.H.room==Room.Cabin,"station theft");
        Mate.Press("look");Tick();
        Need(Mate.H.slot==1&&Watch.H.slot==0&&Mate.H.room==Room.Lookout,"5 did not skip occupied");
        Mate.Press("gun");Tick();
        Need(Mate.H.room==Room.Gun&&Watch.H.room==Room.Lookout,"separate watch and battery");
        var entries=Watch.See("muster",2);
        Need(entries.items.Any(i=>i.key==""&&i.sub.StartsWith("P"+Mate.Id+" ")),"no gunner identity");
        Mate.Press("cabin");Tick();
        Mate.Panel(0);Watch.Panel(0);
    }
    void Plot(Deposit rock){
        if(rock.duration==10){Helm.Local("ore");Need(Helm.View.locked==rock.id,"N missed first seam");}
        else Helm.Lock(rock.id);
        Helm.Panel(0);Helm.Press("course");Tick();
        Need(Main.nav==rock.id,"captain failed to plot");
        if(!W.raiders){
            var underway=Mate.See("underway");
            Expect(underway.advice.Contains("#"+rock.id)&&underway.advice.Contains(rock.gold?"Gold":"Iron"),name+": no crew destination during approach");
            Need(!underway.advice.StartsWith("M ")&&!underway.canPilot,"premature cutter or pilot advice");
        }
        Until(()=>Main.nav==0&&V.Distance(Main.p,rock.p)<=54&&Main.v.Length()<1,3800,"braked in tether");
        Need(Helm.View.canPilot&&Main.throttle==0,"pilot failed to release");
    }
    static bool Meter(Readout r,Deposit n)=>r.activity.Contains("crew",StringComparison.OrdinalIgnoreCase)&&
        r.activity.Contains(n.gold?"gold":"iron",StringComparison.OrdinalIgnoreCase)&&r.activity.Contains("#"+n.id)&&
        r.fraction==n.progress/n.duration&&r.fraction>0&&r.fraction<1;
    public void Friendly(int time){
        var rock=W.nodes.First(n=>n.duration==time);
        foreach(var p in new[]{Mate,Watch}){
            var joined=p.See("joined");
            Expect(joined.advice.Contains("4")&&joined.advice.Contains("5")&&joined.advice.Contains("I ")&&joined.advice.Contains("captain",StringComparison.OrdinalIgnoreCase),name+": no station or helm orientation for P"+p.Id);
            Need(!joined.canPilot&&joined.secondaryKey!="dock"&&joined.advice.Length<=68,"guest given helm action");
        }
        Contract(rock);Stations();
        Mate.Press("helm","Only the captain steers");Tick();
        Watch.Press("course","Only the captain");Mate.Press("home","Only the captain",true);
        Need(Main.nav==0&&Main.throttle==0,"officer steered");
        Watch.Lock(-1);Mate.Lock(rock.id);Plot(rock);
        var ready=Mate.See("cutter ready");
        Expect(ready.advice.Contains("M ")&&ready.advice.Contains("#"+rock.id),name+": no personal start cue on a ready lock");
        Need(!Watch.View.advice.StartsWith("M "),"M suggested against port lock");
        Helm.Press("mine");
        int start=Now;
        Need(rock.owner==Main.id&&rock.progress==0&&W.Player(Helm.Id).mine==rock.id&&Watch.View.activity=="","no fresh cut");
        Tick(30);
        var far=Watch.See("on watch, lock on port");
        var same=Mate.See("on seam",6);
        Need(far.locked==-1&&same.locked==rock.id&&same.details=="Our crew cutting"&&Helm.View.activity==(rock.gold?"Extract gold":"Extract iron"),"wrong lock or personal cut");
        Expect(Meter(far,rock),name+": lookout lacks crew ore, deposit and progress behind port lock");
        Expect(Meter(same,rock),name+": officer on seam lacks a shared meter before joining");
        var assist=Mate.Row(6,"mine");
        Expect(assist.text.Contains("back",StringComparison.OrdinalIgnoreCase)&&assist.sub=="M"&&same.items.Any(i=>i.text.Contains("speed")),name+": Trade does not identify backup or unchanged speed");
        Need(!same.items.Any(i=>i.key=="dock"||i.key=="home"||i.key.StartsWith("course")),"invalid guest Trade action");
        var guide=time==10?Watch.See("officer guide",7):Watch.Panel(7);
        Expect(guide.items.Any(i=>i.text.Contains("captain",StringComparison.OrdinalIgnoreCase)&&i.text.Contains("dock")&&i.text.Contains("M ")&&i.text.Contains("speed")),name+": Guide has no support contract");
        Expect(guide.items.Any(i=>i.text.StartsWith("CREW")&&i.text.Contains("4")&&i.text.Contains("5"))&&
            !guide.items.Any(i=>i.text.Contains("Enter sets")||i.text.Contains("F orders a volley")||i.text.Contains("Promote a crew member")),name+": officer guide advertises captain actions");
        Need(Helm.Panel(7).items.Any(i=>i.text.Contains("Enter sets course"))&&Helm.View.items.Any(i=>i.text.StartsWith("PILOT")),"captain guide lost helm actions");
        Helm.Panel(0);
        Watch.Panel(0);
        Mate.Click(6,"mine");
        Need(Mate.H.mine==0&&W.Player(Mate.Id).mine==rock.id,"predicted support contribution");
        Tick(30);
        Need(rock.progress==2&&Mate.H.mine==rock.id&&Helm.H.mine==rock.id,"two cutters accelerated or lost progress");
        var overlap=Mate.See("overlap",6);
        Expect(overlap.items.Any(i=>i.key=="mine"&&i.text.Contains("leave",StringComparison.OrdinalIgnoreCase))&&overlap.items.Any(i=>i.text.Contains("2 ")&&i.text.Contains("speed")),name+": overlapping hand cannot see coverage or personal leave action");
        Helm.Press("mine");Tick();
        var sole=Mate.See("helm stepped off");
        Expect(sole.advice.Contains("only",StringComparison.OrdinalIgnoreCase)&&sole.advice.Contains("mov",StringComparison.OrdinalIgnoreCase)&&sole.advice.Contains("post"),name+": sole cutter unaware moving or changing post loses cut");
        Need(Helm.H.mine==0&&Mate.H.mine==rock.id&&sole.activity==(rock.gold?"Extract gold":"Extract iron")&&rock.progress==(Now-start)/30f,"handoff discarded work");
        Tick(start+time*15-Now);
        Need(rock.progress==time*.5f&&Mate.View.fraction==.5f&&Hold(Main)==0,"half-cut lost or accelerated");
        var half=Watch.See("half cut");
        Expect(Meter(half,rock),name+": no halfway signal during officer-only cut");
        Watch.Lock(rock.id);Watch.Press("mine");Tick();
        Need(Watch.H.room==Room.Lookout&&Watch.H.mine==rock.id&&Mate.H.mine==rock.id,"lookout unable to back up");
        Mate.Press("gun");Tick();
        Need(Mate.H.mine==0&&Watch.H.mine==rock.id&&Mate.H.room==Room.Gun&&rock.progress==(Now-start)/30f,"station change did not release just the moving hand");
        Tick(start+time*30-Now-1);
        Need(Hold(Main)==0&&rock.owner==Main.id&&rock.progress==(time*30-1)/30f&&W.Player(Mate.Id).progress==0,"early pay or altered duration");
        Tick(1);
        Need(crew.All(p=>p.H.mine==0&&Hold(p.S)==rock.worth&&p.H.credits==250&&p.View.activity==""&&p.View.fraction==0)&&rock.owner==0&&rock.cool==90&&rock.progress==0,"wrong tick, meter or escrow");
        Need(Mate.H.progress==1&&Watch.H.progress==0&&Helm.H.progress==0,"wrong job credited");
        Console.WriteLine($"  CUT #{rock.id} {time}s, f{start}->{Now}, {Now-start} ticks; iron={Main.cargo} gold={Main.gold}, wallets unchanged");
        Mate.Press("cabin");Tick();
        var loaded=Mate.See("loaded");var off=Watch.See("loaded",6);
        Expect(new[]{loaded,off}.All(r=>r.advice.Contains("captain",StringComparison.OrdinalIgnoreCase)&&r.advice.Contains("dock")&&r.advice.Contains("share")),name+": no role-correct pay or delivery cue");
        Need(!off.items.Any(i=>i.key=="mine"||i.key=="dock")&&!off.canPilot,"spent lock still offers an order");
        Helm.Press("home");Tick();
        Until(()=>Main.nav==0&&V.Distance(Main.p,Orbit.Port())<=99,3900,"return to Anchorage");
        Watch.Press("dock","Only the captain can dock");Tick();
        Need(!Main.docked&&Hold(Main)==rock.worth&&crew.All(p=>p.H.credits==250),"officer settled cargo");
        Helm.Press("dock");Tick();
        Need(Main.docked&&Hold(Main)==0&&crew.All(p=>p.H.progress==0&&p.H.contract==0),"sale or contract lost");
        var berth=Watch.See("at berth");
        Expect(berth.tip.Contains("G ")&&berth.tip.Contains("J ")&&!berth.tip.Contains("intercept"),name+": docked lookout still prompted to intercept, no receipt path");
        Need(Watch.Panel(3).items.All(i=>i.key!="flare"),"advertised docked field");
        Watch.Panel(0);Watch.Press("flare","Intercept recharging");Tick();
        Need(Main.flares==6&&Main.shield==0,"dock allowed flare");
        for(int i=0;i<crew.Length;i++){
            var p=crew[i];int share=rock.worth/3+(i<rock.worth%3?1:0),bonus=p==Mate?175:0;
            Need(p.H.credits==250+share+bonus,"wrong split");
            p.Local(p.Row(5,"tab:8").key);
            Need(p.UI.Tab==8,"Crew > Voyage log failed");
            var log=p.See("bank",8);
            Need(log.items.Any(r=>r.text==$"Your share {share} · Contract {bonus} cr"),"missing personal receipt");
        }
        var balances=crew.Select(p=>p.H.credits).ToArray();
        Helm.Press("dock");Tick();Helm.Press("dock");Tick();
        Need(Main.docked&&crew.Select(p=>p.H.credits).SequenceEqual(balances),"double sale");
    }
}
