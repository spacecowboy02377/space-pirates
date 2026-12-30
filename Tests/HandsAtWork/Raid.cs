using System;
using System.Linq;
using Solar;
using static Check;

sealed partial class CrewRun {
    Ship NearestRival()=>W.ships.Where(s=>s.ai&&World.Enemy(Main,s)).OrderBy(s=>V.Distance(s.p,Main.p)).First();
    static void Zone(Seat p,Area area){
        p.Local(p.Row(3,"area:"+(int)area).key);p.Panel(0);
        Need(p.View.zone==(int)area,"zone selection");
    }
    public (int launch,int kind,float loss,string bolt) Defend(bool intercept){
        var rival=NearestRival();var rock=W.nodes.First(n=>n.duration==20);
        Watch.Lock(rival.id);Mate.Lock(rival.id);
        Plot(rock);
        Watch.Press("look");Mate.Press("gun");Tick();
        Need(Watch.H.room==Room.Lookout&&Mate.H.room==Room.Gun,"defence stations");
        // Leave the raider its first iron: head for the next deposit using Tab.
        Console.WriteLine($"  f{Now} arrival lock {Helm.View.locked}, #{rock.id} owner={rock.owner}, cut={rock.progress}, cool={rock.cool}, range={Mate.View.distance}, sight={Mate.View.sightNote}");
        Helm.Press("mine");int finish=Now+30*rock.duration;Tick(12);
        var gun=Mate.See("gun cover");var post=Watch.See("watch cover");
        Expect(Meter(gun,rock)&&Meter(post,rock),name+": no shared progress on hostile locks");
        Need(gun.advice.Contains("Wind")&&gun.advice.Contains("Lead")&&gun.sightNote==""&&post.secondaryKey=="spot"&&post.advice=="","defence advice or arc displaced");
        Mate.Lock(rock.id);Mate.Press("mine");Tick();Mate.Lock(rival.id);
        Need(Mate.H.room==Room.Gun&&Mate.H.mine==rock.id&&Mate.View.activity=="Extract gold"&&Mate.View.advice.Contains("Lead"),"gunner could not cover and reacquire the raider");
        Watch.Press("secondary");Tick();
        Need(rival.spot>13&&Main.combat>30&&Helm.H.mine==rock.id,"mark or extraction lost");
        Helm.Lock(rival.id);Zone(Helm,Area.Stern);Helm.Press("secondary");Tick();
        Need(Main.focus==rival.id&&Mate.View.tip.Contains("K match")&&Watch.View.tip.Contains("K match"),"crew volley not signalled");
        var match=Mate.Row(3,"match");Mate.Local(match.key);Mate.Panel(0);
        Need(Mate.View.zone==(int)Area.Stern&&Mate.View.tip.Contains("Matched")&&Watch.View.zone!=(int)Area.Stern,"matched order stole watch sight");
        Mate.Press("primary");
        var shot=W.shots.Single(x=>x.gunner==Mate.Id);
        Need(shot.target==rival.id&&shot.area==(int)Area.Stern&&Main.ammo==69&&W.Player(Helm.Id).mine==rock.id,"gunner or cut lost");
        Until(()=>!W.shots.Any(x=>x.id==shot.id),90,"officer gun flight");
        var receipt=W.events.Last(e=>e.who==Mate.Id);
        Console.WriteLine($"  f{Now} P{Mate.Id}: {receipt.kind} {receipt.text}; mark {rival.spot:F1}s, cut {rock.progress:F1}s");
        Need(receipt.kind=="impact"&&rival.lastHit==Main.id&&Mate.H.mine==rock.id,"gun did not damage the raider while backing up the cut");
        Until(()=>Watch.Game.State.shots.Any(x=>x.owner==rival.id&&x.target==Main.id),finish-Now,"incoming fire");
        int launch=Now;
        var incoming=Watch.Game.State.shots.Single(b=>b.owner==rival.id&&b.target==Main.id);
        Need(W.shots.Count==1&&Now<finish&&Main.shield==0,"ambiguous shot or not mining");
        float damage()=>W.holes.Where(h=>h.ship==Main.id).Sum(h=>h.loss);
        var old=damage();
        Need(Watch.Row(3,"flare").text.Contains("L"),"working lookout lacks L command");Watch.Panel(0);
        if(intercept){Watch.Press("flare");Need(Main.flares==5&&Main.shield==3.6f,"no field");}
        Until(()=>W.shots.All(x=>x.id!=incoming.id),90,"incoming resolution");
        float loss=damage()-old;
        var eventText=W.events.Last(e=>e.ship==rival.id&&(e.kind=="impact"||e.text=="Shot deflected"));
        Need((eventText.text=="Shot deflected")==intercept&&Main.flares==(intercept?5:6),"wrong interception");
        Console.WriteLine($"  f{launch} -> f{Now} {eventText.text} breach loss={loss:F2} flares={Main.flares} cut={rock.progress:F2}s");
        if(!intercept){
            Need(loss>0,"control did not take damage");
            var hole=W.holes.First(h=>h.ship==Main.id);Mate.Press("repair");Tick();
            Until(()=>Mate.H.job!=0,120,"officer routing");
            var fixing=Mate.See("repair takes priority");
            Need(Mate.H.job==hole.id&&Mate.H.mine==0&&fixing.activity=="Deploying tool"&&fixing.warning.Contains("hold still")&&fixing.advice.Contains("robot"),"crew meter displaced repair");
            Until(()=>hole.done>0,100,"tool handoff");
            Need(Mate.View.activity.Contains("hands free")&&Watch.View.activity.Contains("hands free"),"robot lost to cutter");
        }
        Tick(finish-Now-1);
        Need(rock.owner==Main.id&&W.Player(Helm.Id).mine==rock.id&&rock.progress==(rock.duration*30-1)/30f&&Hold(Main)==0,"under-fire duration or hold diverged");
        Tick(1);
        Need(Main.cargo==0&&Main.gold==185&&rock.cool==90&&crew.All(p=>p.H.credits==250&&p.H.mine==0&&!p.View.activity.StartsWith("Crew")),"under-fire yield or escrow");
        Console.WriteLine($"  f{Now} completed gold #{rock.id}, {Main.gold} in hold after {rock.duration*30} ticks; no sale.");
        return (launch,incoming.kind,loss,Codec.Print(incoming));
    }

    void CheckOrder(Ship escort,string destination){
        foreach(var p in new[]{Mate,Watch}){
            var view=p.Panel(5);
            Need(view.locked==escort.id&&view.friendly&&p.S.id==Main.id&&p.H.rank==1&&
                view.items.All(i=>!i.key.StartsWith("command:")&&!i.key.StartsWith("release:")&&!i.key.StartsWith("appoint:")),"watch gained an order or changed allegiance");
            var row=view.items.SingleOrDefault(i=>i.key==""&&i.text.StartsWith("Escort #"+escort.id+" "));
            Expect(row!=null&&row.text.Contains(destination),$"{name}: P{p.Id} cannot see {destination} for locked escort #{escort.id} in Crew");
            Console.WriteLine($"  f{Now} P{p.Id} J · escort #{escort.id}, order {escort.order}: {row?.text??"(not shown)"}");
            p.Panel(0);
        }
    }

    void KeepCrew(Ship rival,Hand opponent){
        // The accepted raider's actual captain, not a spare human or an injected ally.
        Need(opponent.bot&&opponent.ship==Main.id&&opponent.rank==0&&opponent.hp>0,"former rival not among crew");
        var nominee=Helm.Row(5,"pick:"+opponent.id);
        Need(nominee.text.Contains("AI")&&nominee.text.Contains(opponent.name),"cannot identify captured skipper");
        Helm.Local(nominee.key);Helm.Click(5,$"appoint:{opponent.id}:{rival.id}");Tick();
        Need(rival.ai&&rival.leader==Main.id&&rival.order==Main.id&&W.Captain(rival.id)==opponent,"wrong escort skipper");
        Need(crew.All(p=>p.S.id==Main.id)&&Mate.H.rank==1&&Watch.H.rank==1,"human reassigned");
        Mate.Lock(rival.id);Watch.Lock(rival.id);
        Mate.Click(2,"gun:1");Watch.Click(2,"look:0");Tick();
        var rock=W.nodes.First(n=>n.duration==10);
        Helm.Lock(rock.id);var order=Helm.Row(5,"command:"+rival.id);
        Helm.Press(order.key);Tick();
        Need(rival.order==rock.id&&rival.nav==rock.id,"AI did not take order");
        CheckOrder(rival,"Iron #"+rock.id);
        float distance=V.Distance(rival.p,rock.p);
        Until(()=>V.Distance(rival.p,rock.p)<distance-12,210,"AI closing on ordered deposit");
        Console.WriteLine($"  f{Now} {nominee.text} commands #{rival.id}; {order.text} to {order.sub}, range {distance:F1} -> {V.Distance(rival.p,rock.p):F1} m.");
        Helm.Lock(rival.id);Helm.Click(5,"command:"+rival.id);Tick();
        Need(rival.order==Main.id&&rival.nav==Main.id,"AI ignored recall");
        CheckOrder(rival,"Follow");
        Plot(rock);Helm.Press("mine");Tick(150);
        var eyes=new[]{Mate.See("gunner tracks escort"),Watch.See("watch tracks escort")};
        Need(eyes.All(r=>r.friendly&&r.locked==rival.id&&!r.canPilot)&&Mate.H.room==Room.Gun&&Watch.H.room==Room.Lookout,"officer station or friendly lock changed");
        Expect(eyes.All(r=>Meter(r,rock)),"fleet: both officers tracking their escort need the miner's half-cut meter");
        Need(rock.progress==5&&Main.cargo==160&&Hold(rival)==0&&Helm.H.mine==rock.id,"unearned cargo or wrong miner");
        Tick(150);
        Need(Main.cargo==244&&Hold(rival)==0&&rival.order==Main.id&&crew.All(p=>p.H.credits==250),"AI got ore or early pay");
        Console.WriteLine($"  LOADED #{Main.id}: {Main.cargo} (55 loot + 105 capture + 84 ore), #{rival.id} {rival.name} {opponent.name}: {Hold(rival)} following #{rival.order}; both officers still assigned to #{Main.id}.");
        Helm.Lock(-1);Helm.Click(5,"command:"+rival.id);Helm.Press("home");Tick();
        Need(rival.order==-1&&Main.nav==-1,"port order rejected");
        CheckOrder(rival,"Anchorage");
        Until(()=>rival.order==0&&V.Distance(Main.p,Orbit.Port())<=99&&Main.combat==0,1600,"escort return and automatic service");
        Need(W.events.Any(e=>e.ship==rival.id&&e.kind=="dock"&&e.text=="Clear of Anchorage")&&rival.leader==Main.id&&Main.cargo==244&&crew.All(p=>p.H.credits==250),"AI service altered miner escrow");
        CheckOrder(rival,"No order");
        Helm.Press("dock");Tick();
        Need(Main.docked&&Hold(Main)==0&&crew.All(p=>p.Denials==0&&p.S.id==Main.id),"not a clean fleet delivery");
        for(int i=0;i<crew.Length;i++){
            int share=244/3+(i<244%3?1:0);var p=crew[i];
            Need(p.H.credits==250+share&&p.Panel(8).items.Any(r=>r.text==$"Your share {share} · Contract 0 cr"),"AI diluted human shares");
        }
        Watch.See("both officers paid",8);
    }

    public void Escort(bool keepCrew){
        var rival=NearestRival();var opponent=W.Captain(rival.id);
        Helm.Lock(rival.id);Zone(Helm,Area.Drive);Watch.Lock(rival.id);Mate.Lock(rival.id);
        Watch.Press("look");Tick();Watch.Press("secondary");Tick();
        Helm.Press("course");Until(()=>Helm.View.distance<110,210,"opening approach");
        Helm.Press("primary");Until(()=>W.CanBoard(Main,rival),360,"board disabled rival");
        // Both officers can board. The captain retains the ship and the decision.
        foreach(var p in new[]{Mate,Watch})p.Press("board");
        Tick();
        Need(Mate.H.aboard==rival.id&&Watch.H.aboard==rival.id&&Helm.H.aboard==0,"officer boarding");
        foreach(var p in new[]{Mate,Watch}){
            p.Local(p.Row(5,"pick:"+opponent.id).key);p.Panel(0);
        }
        for(int i=0;i<70&&rival.mode!=Mode.Surrendered;i++){
            foreach(var p in new[]{Mate,Watch}){
                if(p.H.hp<=0||p.H.delay>0||opponent.hp<=0)continue;
                Need(p.View.foe==opponent.id&&p.View.secondaryKey=="sidearm","not fighting rival captain");
                p.Press("secondary");
            }
            Tick();
        }
        Need(rival.mode==Mode.Surrendered&&rival.cargo==55,"rival would not surrender");
        Need(new[]{Mate,Watch}.All(p=>p.Panel(5).items.All(i=>i.key!="accept"&&i.key!="execute")),"officer deciding terms");
        Helm.Click(5,"accept");Tick();
        Need(rival.mode==Mode.Prize&&rival.settled&&rival.grantor==Main.id&&Main.cargo==160&&Hold(rival)==0,"capture settlement");
        var choice=Mate.See("before promotion",5);
        Expect(choice.items.Any(i=>i.key==""&&i.text.Contains("escort",StringComparison.OrdinalIgnoreCase)&&i.text.Contains("share")),name+": Crew does not warn that changing hull forfeits flagship share");
        if(keepCrew){KeepCrew(rival,opponent);return;}
        Helm.Local(Helm.Row(5,"pick:"+Mate.Id).key);
        Helm.Click(5,$"appoint:{Mate.Id}:{rival.id}");Tick();
        Need(Mate.S.id==rival.id&&Mate.H.rank==2&&Mate.H.room==Room.Helm&&rival.order==Main.id&&Watch.H.rank==1&&Watch.S.id==Main.id,"wrong public ID promoted");
        Need(!Watch.Panel(5).items.Any(i=>i.key.StartsWith("command:")||i.key.StartsWith("release:")),"subordinate got fleet controls");
        var rock=W.nodes.First(n=>n.duration==10);
        Mate.Lock(rock.id);Helm.Lock(rock.id);
        Helm.Click(5,"command:"+rival.id);Tick();
        var ordered=Mate.See("former officer at escort helm");
        Need(ordered.warning.Contains("flagship")&&!ordered.canPilot&&rival.nav==rock.id&&rival.order==rock.id,"no actual order");
        Need(Mate.Panel(7).items.Any(i=>i.text.StartsWith("PILOT"))&&!Watch.Panel(5).items.Any(i=>i.text.Contains("escort",StringComparison.OrdinalIgnoreCase)&&i.text.Contains("share")),"stale advice on role or prize change");
        Mate.Panel(0);Watch.Panel(0);
        Mate.Press("course","Flagship course");Tick();
        Need(rival.order==rock.id&&rival.nav==rock.id,"escort countermanded order");
        float first=V.Distance(rival.p,rock.p);
        Until(()=>V.Distance(rival.p,rock.p)<first-12,210,"escort moving under orders");
        Helm.Click(5,"release:"+rival.id);Tick();
        Need(rival.order==0&&rival.leader==Main.id&&Mate.View.canPilot,"release broke allegiance");
        // Recall to the ship instead of ramming the mining berth.
        Helm.Lock(rival.id);Helm.Click(5,"command:"+rival.id);Tick();
        Need(rival.order==Main.id&&rival.nav==Main.id,"recall failed");
        Watch.Lock(rival.id);Watch.Press("look");Tick();
        Need(Watch.View.friendly&&Watch.View.distance<World.WatchRange&&Watch.View.sightNote.Contains("Friendly")&&Watch.View.secondaryKey!="spot","in-range friendly hull not identified");
        Console.WriteLine($"  f{Now} {Watch.View.sightNote}, {Watch.View.distance:F1} m. Escort relinquished course and accepted recall.");
        Watch.Press("primary","Lookout guns");Tick();
        Need(Main.ammo==70&&Main.cargo==160&&Hold(rival)==0,"friendly fire or transfer");
        Plot(rock);Helm.Press("mine");Tick(150);
        var support=Watch.See("watching the escort");
        Need(support.friendly&&support.locked==rival.id&&Mate.View.activity==""&&Mate.S.id==rival.id&&rival.order==Main.id,"escort showed a different hull's work");
        Expect(Meter(support,rock),"escort: same-hull observer cannot follow mining with friendly lock");
        Tick(150);
        Need(Main.cargo==244&&Hold(rival)==0&&crew.All(p=>p.H.credits==250)&&rival.order==Main.id&&Main.combat>0,"loaded miner not distinct from empty escort");
        var cargo=Watch.See("return under combat lock",6);
        Expect(cargo.items.Any(i=>i.key==""&&i.text.Contains("captain",StringComparison.OrdinalIgnoreCase)&&i.text.Contains("share")),"escort: loaded watch has no Trade payout explanation while combat blocks docking");
        Console.WriteLine($"  LOADED #{Main.id}: {Main.cargo} (55 loot + 105 capture + 84 ore), #{rival.id} {rival.name} P{Mate.Id}: {Hold(rival)} following #{rival.order}");
        Helm.Lock(-1);Helm.Click(5,"command:"+rival.id);Helm.Press("home");Tick();
        Need(rival.order==-1&&Main.nav==-1,"escort port order");
        Until(()=>V.Distance(rival.p,Orbit.Port())<=99&&V.Distance(Main.p,Orbit.Port())<=99&&rival.combat==0&&Main.combat==0,1600,"both ships clear at port");
        Mate.Press("dock");Tick();
        Need(rival.docked&&rival.order==0&&Mate.H.credits==250&&Hold(Main)==244,"escort cashed another crew's hold");
        Helm.Press("dock");Tick();
        Need(Helm.H.credits==372&&Watch.H.credits==372&&Mate.H.credits==250&&Main.docked&&Hold(Main)==0&&rival.leader==Main.id,"wrong post-transfer pay");
        var sale=Watch.See("miner receipt",8);var empty=Mate.See("escort receipt",8);
        Need(sale.items.Any(i=>i.text=="Your share 122 · Contract 0 cr")&&empty.items.Any(i=>i.text=="Deliveries 0 · Pay 0 cr"),"escort log promises pay");
    }
}
