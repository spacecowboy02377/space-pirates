using System;
using System.IO;
using System.Linq;
using Solar;

static partial class ContractSwitch {
    static string PathFor(string folder,int design) => Path.Combine(folder,$"Captain-{design:00}.json");
    static string Primary(string folder,int design) => File.ReadAllText(PathFor(folder,design));
    static string Backup(string folder,int design) => File.ReadAllText(PathFor(folder,design)+".bak");

    static void Collect(Voyage v,int cargo,int reward) {
        int before=v.H.credits,job=v.H.contract;
        v.Press("home");
        v.Until(()=>v.S.nav==0 && v.S.combat==0 && V.Distance(v.S.p,Orbit.Port())<=99,Hz*70,"Anchorage");
        Check(v.H.credits==before && v.S.cargo+v.S.gold==cargo,"paid on approach");
        v.Dock();
        Check(v.H.credits==before+cargo+reward && v.H.contract==(reward==0?job:0) && v.H.progress==0 && v.S.cargo+v.S.gold==0,
              $"wrong dock settlement: {v.Entry}, expected {before}+{cargo}+{reward}");
        string settled=v.Entry;
        v.Dock(); v.Dock();
        Check(v.Entry==settled,"second dock paid again");
    }

    static int Extract(Voyage v,int ore) {
        var n=v.W.nodes.First(d=>d.gold==(ore==2));
        int before=v.H.credits;
        if (v.S.docked) v.Dock();
        v.Press("target:"+n.id); v.Press("course");
        v.Until(()=>v.S.nav==0 && World.MiningBlock(v.H,v.S,n)=="",45*Hz,"miner approach");
        v.Press("mine");
        Check(v.H.mine==n.id,"mine refused: "+v.G.Notice);
        v.Tick(Hz*n.duration-1);
        Check(v.H.progress==0 && v.S.gold+v.S.cargo==0,"credited an unfinished cut");
        v.Tick(1);
        Check(v.H.progress==(v.H.contract==ore?1:0) && v.S.gold+v.S.cargo==n.worth && v.H.credits==before,"wrong job or early payment");
        return n.worth;
    }

    static void OreTransition(string folder,int job) {
        string banked,settled;
        using (var v=new Voyage(folder,true)) {
            v.Buy(0); v.Buy(4); v.Sign(job); banked=v.Entry;
        }
        using (var v=new Voyage(folder,false)) {
            Check(v.Entry==banked,"lost pending ore job");
            v.Visit(2);
            Check(!v.Offers.Any() && !v.G.Input(new Order{op="quest",n=3}) && v.Entry==banked,"overwrote active ore job");
            Extract(v,job); v.AssertOffshore();
        }
        using (var v=new Voyage(folder,true)) {
            Check(v.Entry==banked,"earned-at-sea cargo/progress leaked to Raid");
            v.Dock(); Check(v.Entry==banked,"free payout after undelivered cut");
        }
        using (var v=new Voyage(folder,false)) {
            int cargo=Extract(v,job);
            Collect(v,cargo,175); settled=v.Entry;
            Console.WriteLine($"  {Instruments.Contracts[job]}: abandoned cut -> Raid dock {Codec.Read<Ledger>(banked).credits} cr; Free delivery +{cargo}+175 = {v.H.credits} cr");
            Check(Backup(folder,2)==banked && Primary(folder,2)==settled,"wrong ore settlement rotation");
        }
        using var raid=new Voyage(folder,true);
        raid.Visit(2);
        Check(raid.Entry==settled && raid.Offers.Contains(job),"ore settlement repeated or no new jobs");
    }

    static void WrongCargo(string folder) {
        string pending;
        using (var v=new Voyage(folder,false)) {
            v.Buy(1); v.Buy(4); v.Sign(3);
            int cargo=Extract(v,1);
            Collect(v,cargo,0); pending=v.Entry;
            Console.WriteLine($"  Take a prize: unrelated iron +{cargo} cr; saved {pending}");
        }
        foreach (bool raid in new[]{true,false,true,false}) {
            using var v=new Voyage(folder,raid);
            v.Visit(2);
            Check(v.Entry==pending && Primary(folder,2)==pending && v.H.progress==0,"difficulty change paid a wrong-cargo bounty");
            if (raid) {
                Check(v.W.HasPrizeOpponent(v.S) && !v.Offers.Any(),"Raid abandoned an available prize");
                Check(!v.G.Input(new Order{op="quest",n=1}) && v.Entry==pending,"stale ore offer accepted in Raid");
            }
        }
    }

    static int Capture(Voyage v,string terms) {
        var t=v.W.Find(v.UI.View().locked);
        Check(t!=null && t.Faction()!=v.S.Faction(),"no rival at launch");
        int before=v.H.credits;
        v.Press("area:4"); v.Press("primary");
        v.Until(()=>t.mode==Mode.Drifting,2*Hz,"drive disable");
        v.Press("course");
        v.Until(()=>v.W.CanBoard(v.S,t),16*Hz,"boarding range");
        v.Press("board");
        Check(v.H.aboard==t.id,"boarding refused");
        v.Press("pick:"+v.W.Captain(t.id).id);
        for (int i=0;i<7*Hz && t.mode!=Mode.Surrendered;i++) {
            if (v.H.delay<=0) v.Press("sidearm");
            v.Tick(1);
        }
        Check(t.mode==Mode.Surrendered && v.H.progress==0 && v.H.credits==before,"surrender failed or paid a prize");
        v.Press("terms");
        Check(v.UI.View().items.Any(i=>i.key==terms),"missing prize decision");
        v.Press(terms);
        int loot=terms=="accept"?160:205;
        Check(t.mode==Mode.Prize && v.S.cargo==loot && v.S.claims==1 && v.H.progress==1 && v.H.credits==before,"capture reward before dock or bad loot");
        return loot;
    }

    static void RaidReturn(string folder,int design,string terms) {
        string pending,settled;
        using (var v=new Voyage(folder,false,design)) {
            v.Buy(1); v.Buy(4); v.Sign(3); pending=v.Entry;
        }
        using (var v=new Voyage(folder,true,design)) {
            Check(v.Entry==pending && v.H.tank==v.H.TankSize(),"lost refits on Raid launch");
            Capture(v,terms); v.AssertOffshore();
            Check(Primary(folder,design)==pending,"at-sea capture wrote solo slot");
        }
        using (var v=new Voyage(folder,false,design)) {
            v.Dock();
            Check(v.Entry==pending,"Free dock cashed unbanked Raid capture");
        }
        using (var v=new Voyage(folder,true,design)) {
            int cargo=Capture(v,terms);
            Collect(v,cargo,175); settled=v.Entry;
            Check(Primary(folder,design)==settled && Backup(folder,design)==pending,"wrong pre/post-prize rotation");
            Console.WriteLine($"  #{design:00} {terms}: at sea -> Free dock {Codec.Read<Ledger>(pending).credits} cr; recapture +{cargo}+175 = {v.H.credits} cr");
        }
        using (var v=new Voyage(folder,false,design)) {
            v.Visit(2);
            Check(v.Entry==settled && v.Offers.Contains(1),"Free did not restore settled bank and reopen jobs");
        }
        // Explicit failure injection on our own disposable primary, not part of the normal mode change.
        File.WriteAllText(PathFor(folder,design),"{");
        using (var v=new Voyage(folder,false,design)) {
            Check(v.recovered && v.Entry==pending && Primary(folder,design)==pending,"backup combined old quest and new money");
            v.Visit(2); Check(v.Entry==pending,"backup recovery paid a bounty");
            Console.WriteLine($"  #{design:00} explicit primary damage: recovered={v.recovered}, credits={v.H.credits}, job={v.H.contract}, offered=[{string.Join(",",v.Offers)}]");
        }
        using var check=new Voyage(folder,true,design);
        Check(!check.recovered && check.Entry==pending,"repaired primary was not reusable");
    }
}
