using System;
using System.Linq;
using Solar;

static partial class AlarmWatch {
    static void EvaJob() {
        var v = new Voyage();
        v.Ui.Press("belly");
        v.Tick(860);
        var keel = v.W.Hit(v.Ship,Area.Keel,7);
        v.Ui.Press("repair:"+keel.id);
        v.Tick(42);
        var r = v.See("empty during deployment");
        Need(v.Me.job==keel.id && v.Me.tank==0 && v.Me.hp<v.Me.MaxHealth(), "actual suffocation while installing");
        Check(Refill(r) && !r.warning.Contains("hold still") && r.activity=="Deploying tool", "critical job: escape overrides instruction, not meter");
        Check(Alerts(r).Contains(Reserve(v)), "reserve clock remains live");
        v.Ui.Press("cabin");
        v.Tick(3);
        Check(v.Me.tank>0 && v.Me.job==0 && keel.worker==0 && !v.Ui.View().warning.Contains("EVA"), "actual refill interrupts deployment and clears suit alarm");
    }

    static void MedbayTerms() {
        var v = new Voyage();
        var target = v.Rival();
        var mate = v.W.Enlist(17,"First",v.Ship.id);
        v.Ui.Press("deck");
        v.Until(()=>v.Me.hp<4);
        v.W.Hit(v.Ship,Area.Hull,5,target.id);
        v.Offer(target,mate);
        v.Ui.Press("target:"+target.id);
        v.Until(()=>v.Me.hp==0,12);
        v.Ui.Press("primary");
        var r=v.See("down while mate holds terms");
        Need(target.mode==Mode.Surrendered && mate.aboard==target.id, "mate still aboard");
        Check(r.warning.StartsWith("Medbay") && r.advice.Contains(Clock(v,target)) && r.advice.Contains(Reserve(v)), "recovery, terms and reserve clocks must coexist");
        Check(r.tab==5 && !r.items.Any(x=>x.key=="execute" || x.key=="accept"), "no unusable authority while down");
        v.Until(()=>v.Me.hp>0,350);
        var back=v.See("recovered before terms lapse");
        Check(Deadline(back,Clock(v,target)) && back.items.Any(x=>x.key=="accept") && back.items.Any(x=>x.key=="execute"), "live choices return with authority");
    }

    static void Capacity() {
        var v = new Voyage();
        var peer = new GameSession();
        v.Game.Send = (_,data)=>peer.Receive(0,data);
        peer.Send = (_,data)=>v.Game.Receive(12,data);
        peer.Request(new Passage {name="Boarder",design=24,crew=3});
        var attacker = v.W.Find(peer.Vessel.id);
        attacker.p = v.Ship.p+v.Ship.Right()*46;
        for (int i=0; i<11; i++) Need(v.W.Enlist(60+i,"Crew",v.Ship.id)!=null,"human berth");
        v.Tick(183);
        var remote = new Instruments(peer);
        v.W.Hit(v.Ship,Area.Drive,43,attacker.id);
        remote.Press("target:"+v.Ship.id);
        remote.Press("board");
        v.Ui.Press("yield");
        Need(v.Ship.mode==Mode.Surrendered && v.W.RequiredBerths(attacker,v.Ship)==13,"live remote over-capacity terms");
        v.Tick(3);
        remote.Press("primary");
        var start = remote.View();
        Check(start.tab==5 && start.items.Select(x=>x.key).SequenceEqual(new[]{"","","execute","board:"+v.Ship.id+":"+attacker.id+":"+v.Ship.id}) && start.items[1].text.Contains("13 / 12"), "no false accept; bounty and withdrawal remain");
        // The client only receives authoritative snapshots every three simulation frames.
        v.Tick(v.Ship.termsUntil-v.W.frame-3);
        remote.Press("sector");
        var end = remote.View();
        Console.WriteLine($"  remote @{peer.State.frame} | {end.warning} | {end.advice} | {string.Join(',',end.items.Select(x=>x.key))}");
        Need(peer.Self.Outside() && peer.Self.tank<1 && peer.Self.aboard==v.Ship.id, "low suit on last snapshot");
        Check(Deadline(end,"1 s") && end.items.First().text.Contains("1 s") && Refill(end), "both independent clocks and a refill path under terms");
        remote.Press("board");
        v.Tick(3);
        Check(peer.Self.aboard==0 && v.Ship.mode==Mode.Drifting && attacker.cargo==0 && remote.View().items.All(x=>x.key!="execute"), "remote withdrawal before expiry, no bounty");
    }

    static void Expiry() {
        var v = new Voyage();
        var second = v.Rival(42,-46);
        var first = v.Rival(41,46);
        var enemy = v.Rival(43,140);
        var mate = v.W.Enlist(17,"First",v.Ship.id);
        var hand = v.W.Enlist(18,"Second",v.Ship.id);
        v.Ui.Press("target:"+enemy.id);
        v.Ui.Press("gun:1");
        v.Offer(first,mate);
        v.Tick(60);
        v.Offer(second,hand);
        v.Ui.Press("tab:5");
        var both = v.See("competing deadlines");
        Check(both.items.Take(2).Select(x=>x.key).SequenceEqual(new[]{"target:"+first.id,"target:"+second.id}), "earliest first, not ship insertion order");
        Check(Deadline(both,"28 s") && both.primary=="Cannon" && both.locked==enemy.id, "do not hijack a live gun lock");
        bool intact=true;
        while (v.W.frame < first.termsUntil-1) {
            v.Ui.Press("round");
            var frame=v.Ui.View();
            intact &= Deadline(frame,Clock(v,first)) && frame.locked==enemy.id && frame.items[0].key=="target:"+first.id;
            v.Tick();
        }
        var last=v.See("one frame left");
        Check(intact && Deadline(last,"1 s"), "deadline survives every weapon change to the last tick");
        v.Tick();
        var next = v.See("first lapsed");
        Check(first.mode==Mode.Drifting && mate.aboard==0 && next.items[0].key=="target:"+second.id && Deadline(next,"2 s"), "next still-live offer replaces expired one without stale actions");
        v.Ui.Press("target:"+second.id);
        v.Ui.Press("primary");
        v.Tick(59);
        Check(v.Ui.View().items[0].text.Contains("1 s"), "selected decision on final frame");
        v.Tick();
        var ended=v.See("all lapsed");
        v.Ui.Press("execute");
        Check(second.mode==Mode.Drifting && v.Ship.cargo==0 && ended.items.All(x=>x.key!="execute" && x.key!="accept") && !ended.warning.Contains("terms"), "late input cannot claim a bounty");
    }
}
