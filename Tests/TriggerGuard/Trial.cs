using Solar;

// The same player opens Gunnery and releases the original command after a real kill.
// No fabricated snapshots, damage or charges. The replacement must be a legal control shot.
static partial class Crew {
    static void Need(bool ok, string message) {
        if(!ok)throw new InvalidOperationException(message);
    }
    static string Trigger(Readout r)=>r.items.Single(i=>i.sub=="Space"&&i.text==r.primary).key;
    static bool Salvo(int design, bool fresh) {
        var m=new Battle(design,5,true);
        var skipper=m.Team[0];var ui=skipper.UI;
        skipper.Lock(m.East);ui.Press("tab:3");
        for(int i=1;i<5;i++)m.Team[i].Station(Room.Gun,i*2-1);
        m.Tick(3);m.CompareHull();
        for(int i=1;i<5;i++)m.Team[i].Shoot(m.East,1);
        var drawn=ui.View();
        Need(drawn.locked==m.East.id&&drawn.primary=="Storm lance"&&m.W.shots.Count==4,"bad initial lock");
        var old=Trigger(drawn);
        for(int i=0;i<20&&!m.East.Lost();i++)m.Tick(3);
        m.CompareHull();
        Need(m.East.mode==Mode.Split&&m.W.shots.Count==0,$"broadside did not split enemy: {m.East.mode} {m.East.hull} / {m.W.shots.Count}");
        var actual=ui.View();
        Need(actual.locked!=drawn.locked&&World.Enemy(m.Home,m.W.Find(actual.locked))&&actual.distance<World.GunRange,"need a second live rival");
        ui.Press(fresh?Trigger(actual):old);
        var b=m.W.shots.SingleOrDefault(x=>x.gunner==skipper.Hand.id);
        bool pass=fresh?b!=null&&b.target==actual.locked&&b.kind==4&&m.Home.special>0:b==null&&m.Home.special==0;
        Console.WriteLine($"{(pass?"PASS":"FAIL")} {design:00} {(fresh?"fresh":"stale")} key={old}, {drawn.target} -> {actual.target}, distance={actual.distance:0.0}, actual shot=#{b?.target??0} lance={m.Home.special:0.00}");
        return pass;
    }
    // A press is still usable after ordinary frame updates. A changed firing solution,
    // post, or identity must never inherit it, even if the caption is unchanged.
    static bool Gesture(int design,string edit) {
        var m=new Battle(design,4,true);
        bool host=edit.StartsWith("host");
        var peer=host?m.Host:m.Team[1].Peer;
        var ui=host?new Instruments(peer):m.Team[1].UI;
        var ship=host?m.East:m.Home;
        var target=host?m.Home:m.East;
        if(!host)m.Team[1].Station(edit=="watch"?Room.Lookout:Room.Gun,1);
        m.Tick(3);ui.Press("target:"+target.id);ui.Press("tab:3");
        var first=ui.View();var held=Trigger(first);
        Need(first.locked==target.id,"wrong initial target");
        switch(edit) {
            case "host lock":target=m.West;ui.Press("target:"+target.id);break;
            case "watch":target=m.West;ui.Press("target:"+target.id);break;
            case "host sector":case "gun sector":ui.Press("sector");break;
            case "round":ui.Press("kind:1");break;
            case "other mount":m.Team[1].Station(Room.Gun,3);break;
            case "return":m.Team[1].Station(Room.Gun,3);m.Tick(3);m.Team[1].Station(Room.Gun,1);break;
            case "pending":m.Team[1].Station(Room.Gun,3);break;
            default:throw new Exception(edit);
        }
        if(edit!="pending")m.Tick(3);
        int ammo=ship.ammo;
        // No View() after the change: dispatch must validate against current state itself.
        ui.Press(held);
        bool ok=m.W.shots.Count==0&&ship.special==0&&ship.ammo==ammo&&ship.postReady.All(v=>v==0);
        if(ok){
            m.Tick(3);var current=ui.View();var live=Trigger(current);
            Need(live!=held&&current.locked==target.id,"stale refused for the wrong reason");
            m.Tick(12);m.CompareHull();
            Need(Trigger(ui.View())==live,"normal snapshot expired an unchanged command");
            ui.Press(live);var b=m.W.shots.SingleOrDefault();
            int kind=host?4:edit=="watch"?2:edit=="round"?1:0;
            Need(b!=null&&b.owner==ship.id&&b.target==target.id&&b.gunner==peer.Id&&b.kind==kind&&b.area==current.zone,"bad fresh shot: "+peer.Notice);
            Need(host?ship.special>0&&ship.ammo==ammo:ship.ammo==ammo-1&&m.W.PostDelay(ship,m.Team[1].Hand)>0,"fresh debit");
        }
        Console.WriteLine($"{(ok?"PASS":"FAIL")} {design:00} {edit}: {(ok?"stale suppressed, stable fresh round accepted":"inherited the old command")}");
        return ok;
    }
    static int Main() {
        int failed=0;
        foreach(int id in new[]{2,5,10,24})foreach(bool fresh in new[]{true,false})if(!Salvo(id,fresh))failed++;
        foreach(int id in new[]{2,5,10,24})
            foreach(var edit in new[]{"host lock","host sector","watch","gun sector","round","other mount","return","pending"})
                if(!Gesture(id,edit))failed++;
        return failed==0?0:1;
    }
}
