using System;
using System.Linq;
using Solar;

sealed partial class Audit {
    Hand Fired(Area zone) {
        var shot=W.shots.Single(x=>x.owner==S.id && x.target==rival.id && x.area==(int)zone);
        var report=W.events.Single(x=>x.frame==Now && x.ship==S.id && x.who!=0 && x.text.StartsWith("Battery "));
        var p=W.Player(report.who);
        Need(p!=null && p.room==Room.Gun && p.bot && p.delay>0,"not an AI gunner");
        Mark("fired",new { p.id,p.slot,shot.kind,area=zone.ToString(),S.ammo });
        return p;
    }
    void Duel() {
        // J selects a named hand; it is not itself a repair or gunnery order.
        CrewPanel(); var picked=Crew.Last(h=>h.bot);
        Panel("pick:"+picked.id); var crewView=ui.View();
        Need(crewView.pick==picked.id && picked.job==0 && picked.walk==0 && S.focus==0,"crew pick");
        ui.Press("tab:4");
        Mark("watch controls",new { picked=picked.id,
            crewKeys=crewView.items.Where(v=>v.key!="").Select(v=>v.key.Split(':')[0]).Distinct().ToArray(),
            repairKeys=ui.View().items.Where(v=>v.key!="").Select(v=>v.key).ToArray() });
        Volley(Area.ForeSail,true); Step(Watch);
        var g=Fired(Area.ForeSail);
        var seats=Crew.Where(p=>p.room==Room.Gun).Select(p=>p.slot).ToArray();
        Need(seats.Length==Math.Min(4,Crew.Count()-1) && seats.Distinct().Count()==seats.Length,"battery occupancy");
        var leak=Impact(Area.Hull); int hit=Now;
        Step(NextDecision());
        Need(Assigned(leak)!=picked,"selection changed automatic dispatch");
        Mark("dispatch",new { hit,wait=Now-hit,g.id,g.walk,room=g.room.ToString(),S.focus,seats });
        Need(S.focus==rival.id && g==Assigned(leak) && g.room==Room.Cabin,"firing gunner did not leave for leak");
        Until(()=>leak.worker==g.id,30,"gunner did not start deployment");
        Need(leak.install==Now+Place,"gunner installation clock");
        Until(()=>S.ammo==68,36,"other gunners abandoned volley");
        Need(Fired(Area.ForeSail)!=g && leak.worker==g.id,"no concurrent fire and repair");
        Volley(Area.ForeSail,false);
        Complete(leak,g);
        Need(S.ammo==68 && rival.lastHit==S.id && W.Leaks(S)==1,"hold or outgoing impact");
        int due=leak.done;
        Mark("handoff",new { g.id,leak.install,due });
        Volley(Area.Drive,true); Step(NextDecision());
        var resumed=Fired(Area.Drive);
        bool full=Crew.Count()-1>seats.Length;
        Need((resumed==g)==!full && leak.done==due && g.job==0,"return to gun or replacement on a full side");
        Volley(Area.Drive,false);
        var next=Impact(Area.Hull);
        Step(NextDecision());
        Need(Assigned(next)==g && leak.done==due && W.Leaks(S)==2,"installer could not take second leak");
        Until(()=>next.worker==g.id,90,"second assignment never arrived");
        Complete(next,g);
        Need(next.done>due && leak.done==due,"staggered robots interfered");
        Mark("overlap",new { g.id,first=due,second=next.done });
        Seal(leak); Need(next.open,"second seal early"); Seal(next);
        float gas=S.air, low=S.pressure;
        Need(gas<100 && low<100 && S.hull==66 && S.combat>0,"cabin seal repaired structure");
        Until(()=>S.combat==0,700,"combat never cleared");
        Need(Free(leak) && Free(next) && S.ammo==67 && S.hull==66 && S.air==gas && S.pressure==100,"skin during combat, hold ignored, or reserve invented");
        Step(NextDecision());
        var plater=Assigned(leak);
        Need(plater!=null && plater.bot && plater.room==Room.Deck,"skin not resumed after combat");
        Until(()=>!Ours.Any(),700,"unrestored skin");
        Need(S.hull==100 && S.air==gas && S.pressure==100 && Crew.All(h=>h.hp==h.MaxHealth()),"post-combat recovery");
        Mark("restored",new { S.hull,S.air,low,S.pressure,S.ammo });
    }
    void Battery() {
        var mate=W.Enlist(2,"Helmsmate",S.id);
        Need(mate!=null && !mate.bot,"mate berth");
        Need(!W.Act(mate.id,new Order {op="assist"}) && !W.Act(mate.id,new Order {op="focus",n=rival.id}),"officer commanded watch");
        Volley(Area.Hull,true); Step(Watch);
        var gunner=Fired(Area.Hull); int port=gunner.slot;
        Act(mate,"room",(int)Room.Gun,port);
        Need(gunner.room==Room.Cabin && mate.slot==port,"human failed to take a bot station");
        Need(!game.Input(new Order {op="room",n=(int)Room.Gun,m=port}),"human bumped another human");
        Step(36);
        Need(Crew.Single(h=>h.room==Room.Gun && h.slot==port)==mate && mate.delay==0,"AI reclaimed or fired the human seat");
        Volley(Area.Hull,false); int before=S.ammo;
        Act(mate,"fire",rival.id,(int)Area.Hull,3);
        Step(120);
        Need(S.ammo==before-1 && mate.room==Room.Gun && mate.slot==port && rival.lastHit==S.id,"human shot/AI hold failed");
        Mark("human held seat",new { mate.id,port,before,S.ammo,rival.hull });
    }
    void Mixed() {
        // Occupy all but one hired berth with humans. The oldest wounds are NOT the most urgent.
        for (int id=2;Crew.Count(h=>h.bot)>1;id++) Need(W.Enlist(id,"Sailor",S.id)!=null,"mixed crew");
        var spare=W.Enlist(101,"Fore",rival.id); var aft=W.Enlist(102,"Aft",rival.id); var port=W.Enlist(103,"Flank",rival.id);
        Assist(true); Volley(Area.Hull,true); Step(Watch);
        var g=Fired(Area.Hull);
        var sail=Impact(Area.ForeSail);
        Fire(aft,Area.Drive,7); Fire(port,Area.Drive,5,0);
        Until(()=>Ours.Count()==3,35,"two drive rounds");
        Fire(spare,Area.Hull,3);
        Until(()=>Ours.Count()==4,30,"last hull round");
        Mark("damage",new { mode=S.mode.ToString(),S.hull,drive=W.Loss(S,Area.Drive),zones=Ours.Select(b=>b.zone.ToString()).ToArray() });
        Need(Ours.All(Free) && Ours.Last().open && S.mode==Mode.Drifting && W.Loss(S,Area.Drive)>=38,"impact set did not disable");
        Assist(false);
        foreach(var b in Ours.OrderByDescending(x=>x.open).ThenByDescending(x=>x.zone==Area.Drive).ToArray()) {
            Step(NextDecision());
            Need(Assigned(b)==g && g.room!=Room.Gun,"wrong watch priority: expected "+b.zone);
            if (b.open) Volley(Area.Hull,false);
            Until(()=>b.worker==g.id,140,"unreached wound");
            Need(b.install==Now+Place && b.inside==b.open,"wrong placement");
            Complete(b,g);
            Mark("handoff",new { b.id,zone=b.zone.ToString(),b.done,worker=g.id });
        }
        Need(Ours.All(b=>b.done>Now) && sail.done==Ours.Max(b=>b.done),"one hand could not run independent robots");
        int unstall=Ours.Where(b=>b.zone==Area.Drive).Min(b=>b.done);
        Step(unstall-Now-1); Need(S.mode==Mode.Drifting && W.Leaks(S)==0,"early restart or late seal");
        Step(); Need(S.mode==Mode.Sailing && W.Loss(S,Area.Drive)<38,"drive did not restart");
        Until(()=>!Ours.Any(),1800,"mixed queue stalled");
        Need(S.hull==100 && W.Rigging(S)==1 && W.Loss(S,Area.Drive)==0 && Crew.All(h=>h.hp==h.MaxHealth()),"incomplete recovery");
        Mark("restored",new { unstall,S.hull,S.air });
    }
    void Critical() {
        var mate=W.Enlist(101,"Mate",rival.id); var gun=W.Enlist(102,"Gun",rival.id);
        Fire(Enemy,Area.Hull,1,1); Fire(mate,Area.Hull,3,1); Fire(gun,Area.Hull,5,0);
        Until(()=>Ours.Count()==3,40,"critical hits");
        Need(S.hull==14 && W.Leaks(S)==3 && S.mode==Mode.Drifting,"disablement");
        Until(()=>W.Leaks(S)==0,850,"critical leak repair");
        Need(S.hull==14 && S.mode==Mode.Drifting && S.combat>0,"sealing alone unstranded hull");
        Mark("sealed",new { S.hull,S.air,S.pressure,S.combat });
        Until(()=>Ours.Any(b=>b.done>0 && !b.inside),170,"critical skin was deferred");
        Need(S.combat>0,"critical skin waited for peace");
        Mark("critical plate launched",new { S.combat,S.hull });
        Until(()=>S.mode==Mode.Sailing,Fill,"no structural recovery");
        Need(S.hull>=18,"restart below threshold");
        Until(()=>!Ours.Any(),1100,"partial critical recovery");
        Need(S.hull==100 && S.pressure==100,"not fully restored");
        Mark("restored",new { S.hull,S.air,S.pressure });
    }
}
