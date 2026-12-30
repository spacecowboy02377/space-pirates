using System;
using System.Linq;
using Solar;

static partial class Probe {
    static void Separate(Match m,GameSession left,GameSession right){
        foreach(var p in new[]{left,right})new Instruments(p).Press("deck");
        m.Sync();
        left.Input(new Order{op="move",x=-1});right.Input(new Order{op="move",x=1});m.Sync(12);
        foreach(var p in new[]{left,right})p.Input(new Order{op="move",z=1});m.Sync(12);
        Need(left.Self.x<0&&right.Self.x>0,"Failed to walk to opposite sides");
    }
    static void Voyage(string name,int hull,bool late){
        var m=new Match(name,hull);
        var defender=m.host;int prey=defender.Vessel.id;
        var former=m.Join(name);int home=former.Vessel.id,oldId=former.Id;
        var acting=m.Join(name,home);var mate=m.Join(name,home);
        var left=m.Join(name,prey);var right=m.Join(name,prey);
        var decoy=m.Join(name);int other=decoy.Vessel.id;
        var ui=new Instruments(acting);var rival=new Instruments(defender);
        var port=new Instruments(left);var star=new Instruments(right);
        m.Sync();
        Need(acting.Self.rank==1&&former.Self.rank==2&&mate.Self.rank==1,"No equal officers");
        Console.WriteLine($"{name} / {acting.Vessel.name}: captain {oldId} on #{home}, two lockable hulls #{prey}, #{other}");
        Inspect(acting,Panel(ui,5),"initial");
        ui.Press("deck");Separate(m,former,mate);
        Inspect(acting,Panel(ui,0),"original watch",former.Id,mate.Id);
        port.Press("gun:0");star.Press("gun:1");m.Sync();
        var guns=Panel(rival,2);Inspect(defender,guns,"stations");
        Need(Row(Panel(port,2),"gun:0").sub=="YOU"&&Row(Panel(star,2),"gun:1").sub=="YOU","Own station");
        var leftGun=guns.items.Single(x=>x.text=="Port 1");var rightGun=guns.items.Single(x=>x.text=="Starboard 1");
        Need(leftGun.key==""&&rightGun.key=="","Occupied human guns must not offer takeover");
        Verify(Has(leftGun.sub,Token(left.Id))&&Has(rightGun.sub,Token(right.Id))&&leftGun.sub!=rightGun.sub,"twin stations",leftGun.sub+" vs "+rightGun.sub);
        var chart=Panel(ui,1);Inspect(acting,chart,"chart");
        ui.Press(Row(chart,"target:"+other).key);var falseLock=ui.View();
        ui.Press(Row(chart,"target:"+prey).key);var trueLock=ui.View();
        Need(falseLock.locked==other&&trueLock.locked==prey&&acting.State.Find(other).name==defender.Vessel.name,"Wrong lock setup");
        Verify(falseLock.target!=trueLock.target,"two locks",falseLock.target+" vs "+trueLock.target);
        var ticket=former.Resume;m.Drop(former);m.Sync();
        var stand=acting.State.people.Single(p=>p.relief);
        Need(acting.Id==acting.State.Captain(home).id&&acting.Self.room==Room.Helm&&stand.bot&&stand.id<0&&
            stand.rank==1&&acting.State.Player(oldId)==null&&ui.View().locked==prey,"No handoff");
        var watch=Panel(ui,5);Inspect(acting,watch,"relief");
        Need(!watch.items.Any(i=>i.key=="pick:"+oldId)&&Pick(watch,stand.id).text.Contains("Relief"),"Stale seat");
        Console.WriteLine($"  disconnect -> {Pick(watch,stand.id).text}, new captain {Pick(watch,acting.Id).text}");
        GameSession Resume(){
            var p=m.Join(late?"Renamed":name,home,ticket);m.Sync();
            Need(p.Id==oldId&&p.Self.rank==1&&p.Vessel.id==home&&!p.Self.bot&&!p.Self.relief&&
                 p.State.Player(stand.id)==null&&p.State.Captain(home).id==acting.Id,"Former stole command or lost identity");
            var roster=Panel(ui,5);Inspect(acting,roster,"resume");
            Need(!roster.items.Any(i=>i.key=="pick:"+stand.id),"Relief still visible");
            Console.WriteLine($"  resume at {p.State.frame}: {Pick(roster,oldId).text} / {Pick(roster,oldId).sub}");
            return p;
        }
        if(!late)former=Resume();
        new Instruments(mate).Press("cabin");Separate(m,left,right);
        Need(right.Self.hp==left.Self.hp,"Fighters not at equal HP");
        ui.Press("area:4");ui.Press("primary",hull==2?0:.16f);
        Need(m.last.op=="special"&&m.last.n==prey,"Wrong ship fired on");
        for(int i=0;i<15&&defender.Vessel.mode==Mode.Sailing;i++)m.Sync();
        Need(defender.Vessel.mode==Mode.Drifting&&acting.State.CanBoard(acting.Vessel,acting.State.Find(prey)),
             $"Lance: {acting.Notice}, {defender.Vessel.mode}, {ui.View().distance}m; {string.Join("; ",defender.State.events.Select(e=>e.text))}");
        var disabled=Panel(ui,5);Inspect(acting,disabled,"disabled");
        ui.Press(Row(disabled,"board").key);m.Sync();
        Need(acting.Self.aboard==prey&&acting.Self.ship==home,"Did not board");
        // A friendly highlighted entry need not be the actual attack target.
        ui.Press(Pick(Panel(ui,5),acting.Id).key);
        var automatic=Panel(ui,0);
        Need(automatic.pick==acting.Id&&automatic.foe!=acting.Id&&automatic.foe!=0,"No alternate hostile");
        Inspect(acting,automatic,"fallback",left.Id,right.Id);
        foreach(int id in new[]{left.Id,right.Id}){
            var roster=Panel(ui,5);Inspect(acting,roster,"boarding");
            ui.Press(Pick(roster,id).key);var selected=Panel(ui,0);
            Need(selected.pick==id&&selected.foe==id,"Rejected visible fighter selection");
            Inspect(acting,selected,"engage",left.Id,right.Id);
        }
        star.Press("cabin");m.Sync();
        var below=Panel(ui,5);
        Need(below.foe==right.Id&&below.duel.EndsWith("Lower deck"),"Off-deck foe silently replaced");
        Inspect(acting,below,"below");
        m.last=null;ui.Press("sidearm");
        Need(m.last==null&&acting.Notice.Contains("another deck"),"Fired through planks or hit a stand-in");
        Separate(m,left,right);Need(ui.View().foe==right.Id,"Lost selected fighter on return");
        var before=left.Self.hp;ui.Press("sidearm");m.Sync();
        Need(m.last.op=="strike"&&m.last.n==right.Id&&right.Self.hp<before&&left.Self.hp==before&&
             defender.State.events.Any(e=>e.kind=="bullet"&&e.who==acting.Id&&e.victim==right.Id),"Hit wrong namesake");
        Console.WriteLine($"  strike {m.last.n}: HP {before} -> {right.Self.hp}, other {left.Self.hp}");
        rival.Press(Row(Panel(rival,5),"yield").key);m.Sync();
        var terms=Panel(ui,5);Need(terms.foe==0&&terms.duel=="","Stale fighter during terms");
        ui.Press(Row(terms,"accept").key);m.Sync();
        var prize=ui.View();
        Need(prize.tab==5&&prize.foe==0&&prize.duel==""&&prize.friendly&&acting.State.Find(prey).mode==Mode.Prize&&
             defender.Self.ship==home&&right.Self.ship==home&&left.Self.ship==home&&left.Self.rank==0,"Crew not transferred");
        Need(Pick(prize,left.Id).sub==Pick(prize,right.Id).sub,"Equal fighters did not become equal-rank candidates");
        Inspect(acting,prize,"prize");
        if(late)former=Resume();
        var choices=Panel(ui,5);
        ui.Press(Pick(choices,mate.Id).key);var first=ui.View();Inspect(acting,first,"candidate");
        ui.Press(Pick(choices,former.Id).key);var second=ui.View();Inspect(acting,second,"candidate");
        Need(second.pick==oldId&&Pick(second,oldId).tone==1,"Wrong nominee selected");
        Verify(Promote(first).text!=Promote(second).text,"two nominees",Promote(first).text);
        Console.WriteLine($"  {Promote(first).text} -> {Promote(second).text}");
        ui.Press(Promote(second).key);m.Sync();
        Need(m.last.op=="appoint"&&m.last.n==prey&&m.last.m==oldId&&former.Self.rank==2&&former.Self.ship==prey&&
             former.Vessel.leader==home&&mate.Self.rank==1&&acting.State.Captain(prey).id==oldId,"Wrong appointment");
        var fleet=Panel(ui,5);Inspect(acting,fleet,"recall");
        ui.Press("next");fleet=ui.View();Inspect(acting,fleet,"orders");
        Need(fleet.locked==other&&!fleet.friendly,"T still targets ally");
        ui.Press(Row(fleet,"command:"+prey).key);m.Sync();
        Need(former.Vessel.order==other&&former.State.Find(other).name==former.Vessel.name,"Wrong escort destination");
        Console.WriteLine($"  captain {oldId} now on #{prey}, {Row(fleet,"command:"+prey).text} -> {Row(fleet,"command:"+prey).sub}");
        ui.Press(Row(fleet,"release:"+prey).key);m.Sync();
        Need(former.Vessel.order==0&&former.Vessel.leader==home&&m.last.op=="command"&&m.last.n==prey,"Released wrong helm");
        // These are now allies on the flagship, not red targets on the captured hull.
        ui.Press("deck");Separate(m,left,right);
        var allies=Panel(ui,0);
        Need(allies.foe==0&&allies.duel==""&&!acting.State.Opposed(acting.Self,left.Self),"Stale hostile");
        Inspect(acting,allies,"accepted crew",left.Id,right.Id);
        var crew=Panel(ui,5);
        Need(!crew.items.Any(c=>c.key=="pick:"+oldId),"Promoted captain still selectable on flagship");
        int returnedId=right.Id;string resume=right.Resume;m.Drop(right);m.Sync();
        var fresh=m.Join(name,home);m.Sync();
        var replacement=acting.State.people.Single(p=>p.relief);var held=Panel(ui,5);
        Need(fresh.Id!=returnedId&&acting.State.Player(returnedId)==null&&Pick(held,replacement.id).text.Contains("Relief"),"New player usurped a held ID");
        Inspect(acting,held,"replacement");
        var returned=m.Join(name,prey,resume);m.Sync();
        Need(returned.Id==returnedId&&returned.Self.ship==home&&returned.Self.rank==0&&
             returned.State.Player(replacement.id)==null&&returned.State.Player(fresh.Id)!=null,"Wrong captured berth resumed");
        var restored=Panel(ui,5);Inspect(acting,restored,"accepted resume");
        Verify(Pick(restored,fresh.Id).text!=Pick(restored,returnedId).text,"new vs returning",Pick(restored,fresh.Id).text);
        Console.WriteLine($"  accepted rejoin: {Pick(restored,returnedId).text} vs new {Pick(restored,fresh.Id).text}");
    }
}
