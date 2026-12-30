using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Solar;

// Run from the repository root. Only the test process started here exits without disposal.
static class DesignTransfer {
    const int Interrupted = 41;
    static readonly string Evidence = Path.GetFullPath("Evidence/DesignTransfer");
    static readonly int[] Designs = { 2, 5, 10, 24 };
    static int failures, risks;
    static void Check(bool ok, string reason) {
        if (!ok) throw new InvalidOperationException(reason);
    }
    static string Record(GameSession g) => Codec.Print(Ledger.Capture(g.Self, g.Vessel));
    static string FileName(string folder, int design) => Path.Combine(folder, $"Captain-{design:00}.json");
    static string Pair(string folder, int design) {
        var path = FileName(folder, design);
        return Convert.ToBase64String(File.ReadAllBytes(path)) + ":" + Convert.ToBase64String(File.ReadAllBytes(path + ".bak"));
    }
    static void Do(GameSession g, string op, int n=0, int m=0, int k=0, float x=0, float y=0, float z=0) {
        int before = g.NoticeId;
        bool sent = g.Input(new Order { op=op, n=n, m=m, k=k, x=x, y=y, z=z });
        Check(sent && before == g.NoticeId, $"frame={g.State.frame} #{g.Id} {op}({n},{m}): {g.Notice}");
    }
    static void Tick(GameSession g, int n) { while (n-- > 0) g.Tick(); }
    static void Until(GameSession g, Func<bool> done, int limit, string what) {
        while (!done() && limit-- > 0) g.Tick();
        Check(done(), $"frame={g.State.frame} timeout: {what}");
    }
    static GameSession Begin(int design, SoloSlot slot=null, bool raid=false, bool fresh=false) {
        var g = new GameSession();
        Ledger entry = null;
        if (slot != null) {
            entry = slot.Load(fresh, out bool recovered);
            Check(!recovered, "unexpected backup recovery");
        }
        g.Begin(new Passage { name="Tester", design=design, crew=3, raid=raid }, entry);
        return g;
    }
    static GameSession Restart(string folder, int design) {
        using var slot = new SoloSlot(folder, design);
        return Begin(design, slot);
    }
    static void Stall(GameSession host, GameSession buyer, int booth) {
        Do(buyer, "room", (int)Room.Market);
        Do(buyer, "move", z:1); Tick(host, 12);
        if (booth != 1) for (int i=0; i<3; i++) { Do(buyer, "move", x:booth-1); Tick(host, 12); }
        Check(World.Vendor(host.State.Player(buyer.Id)) == booth, "wrong stall");
    }
    static void Shop(GameSession host, GameSession buyer, SoloSlot slot, int hull, int gear, int quest) {
        var h = host.State.Player(buyer.Id); var s = host.State.Find(h.ship);
        int start = h.credits;
        Do(buyer, "dock"); Check(slot.SaveAtPort(h,s), "initial dock");
        Stall(host,buyer,0); Do(buyer,"buy",hull); Check(slot.SaveAtPort(h,s), "hull save");
        Stall(host,buyer,1); Do(buyer,"buy",gear); Check(slot.SaveAtPort(h,s), "gear save");
        Stall(host,buyer,2); Do(buyer,"quest",quest); Check(slot.SaveAtPort(h,s), "contract save");
        Check(h.credits == start-World.Prices[hull]-World.Prices[gear] && World.Level(h,s,hull)==1 &&
              World.Level(h,s,gear)==1 && h.contract==quest, "purchase or debit mismatch");
    }
    static (int hull, int gear) Items(int d) => d switch { 2=>(1,4), 5=>(2,5), 10=>(1,6), 24=>(0,4), _=>throw new ArgumentException() };
    static void CheckPaid(GameSession g, int d) {
        var (hull, gear) = Items(d); var h = g.Self; var s = g.Vessel;
        Check(s.design == d && h.contract==1 && h.credits==250-World.Prices[hull]-World.Prices[gear] &&
              h.tank==h.TankSize() && Enumerable.Range(0,7).All(i=>World.Level(h,s,i)==(i==gear || i==hull ? 1 : 0)),
              $"wrong paid record for {d:00}: {Record(g)}");
        Check(h.progress==0 && s.cargo==0 && s.gold==0 && !s.docked, "in-space state was checkpointed");
    }
    static void Mine(GameSession g) {
        var n = g.State.nodes.First();
        Do(g,"course",n.id); Until(g,()=>g.Vessel.nav==0 && g.Vessel.v.Length()<8,1200,"iron approach");
        Do(g,"mine",n.id); Tick(g,n.duration*30);
        Check(g.Vessel.cargo==n.worth && g.Self.progress==1, "missing unbanked ore and contract progress");
    }
    static void Interrupt(string folder, int design, string stage) {
        using var slot = new SoloSlot(folder, design);
        var g = Begin(design, slot, fresh:stage=="fresh");
        if (stage=="paid") {
            var (hull, gear) = Items(design);
            Shop(g,g,slot,hull,gear,1);
        } else {
            if (stage=="ore") { CheckPaid(g, design); Mine(g); }
            else Check(stage=="fresh" && g.Self.credits==250 && g.Self.contract==0, "fresh launch");
            Check(!slot.SaveAtPort(g.Self,g.Vessel), "banked outside port");
        }
        // Not a torn-write test: the port call already returned; skip both final save and Dispose.
        Environment.Exit(Interrupted);
    }
    static void CrashMatrix(string folder) {
        var records = new Dictionary<int,string>();
        foreach (string stage in new[]{"paid","ore","fresh"}) {
            foreach (int d in Designs) {
                var info = new ProcessStartInfo("dotnet") { UseShellExecute=false };
                foreach (string arg in new[]{typeof(DesignTransfer).Assembly.Location,"--interrupt",Path.GetFileName(folder),d.ToString(),stage})
                    info.ArgumentList.Add(arg);
                using var child = Process.Start(info);
                child.WaitForExit(); Check(child.ExitCode==Interrupted, $"child {stage}/{d:00} exited {child.ExitCode}");
                var g = Restart(folder,d); CheckPaid(g,d);
                if (stage=="paid") records.Add(d,Pair(folder,d));
                foreach (var prior in records) Check(prior.Value==Pair(folder,prior.Key), "changed design pair " + prior.Key);
                if (stage=="paid") Console.WriteLine("  banked " + Record(g));
            }
            Console.WriteLine($"  child exit without Dispose: {stage}, all {Designs.Length} designs reopened; primary + backup stable");
        }
    }
    static void Seed(string folder, int d) {
        using var slot = new SoloSlot(folder,d);
        var g = Begin(d,slot); var (hull,gear) = Items(d); Shop(g,g,slot,hull,gear,1);
    }
    static void SoloRaid(string folder, bool lose) {
        int d = 2; Seed(folder,d); Seed(folder,5); var other = Pair(folder,5);
        string final;
        using (var slot = new SoloSlot(folder,d)) {
            var g = Begin(d,slot,raid:true); CheckPaid(g,d);
            var w = g.State; var original = g.Vessel; var paid = Record(g); var t = w.ships[1];
            Check(g.Connections==0 && t.design!=d, "not a solo raid");
            if (lose) {
                Do(g,"assist"); Until(g,()=>original.Lost() && original.wreck<=25,9000,"solo AI wreck");
                Do(g,"relaunch"); Check(g.Vessel.id!=original.id && g.Vessel.design==d,"relaunch changed design");
                Console.WriteLine($"  {original.mode}: hull #{original.id} -> #{g.Vessel.id}, design {g.Vessel.design:00}");
            } else {
                Do(g,"special",t.id,(int)Area.Drive); Tick(g,39); Do(g,"course",t.id);
                Until(g,()=>w.CanBoard(original,t),480,"solo boarding");
                Do(g,"board",t.id); int opponent = w.Captain(t.id).id;
                for (int i=0; i<210 && t.mode!=Mode.Surrendered; i++) {
                    if (i%22==0 && g.Self.delay==0 && w.Player(opponent).hp>0 && World.Layer(w.Player(opponent))==World.Layer(g.Self))
                        Do(g,"strike",opponent,k:1);
                    g.Tick();
                }
                Check(t.mode==Mode.Surrendered,"AI did not yield"); Do(g,"accept",t.id);
                int mate = w.people.First(p=>p.ship==original.id && p.rank==1 && p.hp>0).id;
                Check(!g.Input(new Order {op="appoint",n=t.id,m=g.Id}), "captain appointed self");
                Do(g,"appoint",t.id,mate);
                Check(w.Captain(t.id).id==mate && g.Vessel==original && original.cargo==160,"prize swapped the captain");
                Console.WriteLine($"  flagship {d:00} retained, officer commands {t.design:00}; prize cargo={original.cargo}");
            }
            Check(Record(g)==paid && !slot.SaveAtPort(g.Self,g.Vessel),"loadout lost before port");
            Do(g,"course",-1); Until(g,()=>g.Vessel.combat==0 && V.Distance(g.Vessel.p,Orbit.Port())<=99,2000,"solo return");
            int expected = g.Self.credits + g.Vessel.cargo; Do(g,"dock");
            Check(g.Self.credits==expected && slot.SaveAtPort(g.Self,g.Vessel),"solo settlement");
            final = Record(g);
        }
        Check(Record(Restart(folder,d))==final && other==Pair(folder,5),"raid crossed save slots");
    }

    // Counterfactual only: real in-process peers can capture a player. Neither client
    // opens SoloSlot in a private match. Explicitly feed the resulting hands to the shared API.
    sealed class Fleet {
        public readonly GameSession Host = Begin(2);
        readonly Dictionary<int,GameSession> peers = new Dictionary<int,GameSession>();
        public Fleet() { Host.Send = (id,packet)=>peers[id].Receive(0,packet); }
        public GameSession Join(int design) {
            int id = peers.Count+1; var peer = new GameSession(); peers[id]=peer;
            peer.Send = (_,packet)=>Host.Receive(id,packet);
            peer.Request(new Passage { name="Guest"+id, design=design, crew=3 });
            Check(peer.Self!=null && peer.Vessel.design==design,"join: "+peer.Notice); return peer;
        }
        public Ship Take(GameSession defender, bool bounty, float trim=0) {
            var s = Host.Vessel; var w = Host.State; var victim = w.Find(w.Player(defender.Id).ship);
            Until(Host,()=>victim.protection<=0 && s.special<=0,700,"lance cooldown");
            Do(Host,"special",victim.id,(int)Area.Drive,x:trim);
            Until(Host,()=>w.shots.Count==0,80,"lance transit");
            Check(victim.mode==Mode.Drifting,$"drive miss d={victim.design} frame={w.frame} hits={string.Join(',',w.holes.Where(b=>b.ship==victim.id).Select(b=>b.zone))}");
            if (!w.CanBoard(s,victim)) {
                Do(Host,"course",victim.id); Until(Host,()=>w.CanBoard(s,victim),480,"close to board");
            }
            Do(Host,"board",victim.id); Do(defender,"yield"); Do(Host,bounty?"execute":"accept",victim.id);
            Check(victim.mode==Mode.Prize && victim.grantor==s.id,"capture failed"); return victim;
        }
    }
    static void Port(GameSession host, GameSession pilot, Ship s) {
        Do(pilot,"course",-1);
        Until(host,()=>s.combat==0 && V.Distance(s.p,Orbit.Port())<=99,1800,"port approach");
        Do(pilot,"dock"); Check(s.docked,"not docked");
    }
    static void Transfer(string folder, bool rescue, int destination) {
        const int origin=10;
        Seed(folder,5); string guard=Pair(folder,5);
        string paid, after; bool saved;
        using (var slot = new SoloSlot(folder,origin)) {
            Check(slot.Load(false,out _)==null,"not a disposable test slot");
            var f=new Fleet(); var host=f.Host; var w=host.State; var owner=f.Join(origin);
            var h=w.Player(owner.Id); var old=w.Find(h.ship);
            // The left spawn starts just outside port. Ascend under helm orders, no pose edits.
            for (int i=0; i<5 && V.Distance(old.p,Orbit.Port())>99; i++) { Do(owner,"move",y:1); Tick(host,12); }
            Shop(host,owner,slot,1,4,2); paid=Codec.Print(Ledger.Capture(h,old));
            string pair=Pair(folder,origin); Do(owner,"dock");
            Ship prize=null;
            if (destination!=0) prize=f.Take(f.Join(destination),false,.16f);
            Check(f.Take(owner,rescue)==old && old.plates==1,"old hull stripped");
            if (rescue) {
                Check(h.exiled && h.hp==0,"bounty did not exile owner");
                Until(host,()=>!h.exiled,245,"rescue");
                var skiff=w.Find(h.ship);
                Check(skiff!=old && skiff.design==origin && h.rank==2 && skiff.plates==0 && old.plates==1,"rescue hull ownership");
                Console.WriteLine($"  rescue #{old.id} -> #{skiff.id}, design {skiff.design:00}, plates original/new={old.plates}/{skiff.plates}");
                if (prize!=null) f.Take(owner,false);
            }
            if (prize!=null) {
                Check(h.ship==host.Vessel.id && h.rank==0 && h.kit==1 && h.contract==2 && h.credits==55,"demotion lost personal gear");
                Port(host,host,host.Vessel);
                Check(!slot.SaveAtPort(h,host.Vessel) && Pair(folder,origin)==pair,"foreign deckhand overwrote origin");
                Do(host,"dock"); Do(host,"appoint",prize.id,h.id); Do(host,"command",prize.id,0);
                Check(h.ship==prize.id && h.rank==2 && h.kit==1 && h.contract==2 && w.Captain(prize.id)==h,"appointment lost identity");
            }
            Ship current=w.Find(h.ship); Port(host,owner,current);
            Check(current!=old && current.plates==0 && old.plates==1 && h.kit==1 && h.contract==2,"transfer merged ships or reset hand");
            Check(Pair(folder,origin)==pair,"private orders changed a solo file");
            if (prize!=null) {
                int prior=h.credits; Stall(host,owner,1); Do(owner,"buy",5);
                Check(h.blade==1 && h.credits==prior-World.Prices[5],"post-promotion payment");
            }
            after=Codec.Print(Ledger.Capture(h,current)); saved=slot.SaveAtPort(h,current);
            Console.WriteLine($"  forced slot {origin:00} on #{current.id}, SaveAtPort={saved}; paid={paid}; now={after}");
            if (current.design!=origin) Check(!saved && !slot.Commit(Ledger.Capture(h,current)),"wrong design committed");
            if (!saved) Check(Pair(folder,origin)==pair,"refusal changed banked bytes");
        }
        var restart = Restart(folder,origin);
        Check(Record(restart)==(saved?after:paid) && Pair(folder,5)==guard,"restart did not match result or 05 changed");
        CheckPaid(Restart(folder,5),5);
        if (saved && restart.Vessel.plates==0) {
            risks++; Console.WriteLine("  CONDITIONAL: attaching solo storage to private play replaced the paid plate on disk; original still fitted in-world");
        } else Console.WriteLine("  rejected transfer: both design records and backups intact; new private purchase not banked");
    }
    static void Case(string label, Action<string> run) {
        string folder=Path.Combine(Evidence,Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try { run(folder); Console.WriteLine("PASS "+label); }
        catch (Exception e) { failures++; Console.WriteLine("FAIL "+label+": "+e); }
        finally { Directory.Delete(folder,true); }
    }
    static int Main(string[] args) {
        Check(File.Exists("Tests/DesignTransfer/DesignTransfer.csproj"),"run from repository root");
        if (args.Length==4 && args[0]=="--interrupt") {
            string folder=Path.Combine(Evidence,Guid.ParseExact(args[1],"N").ToString("N"));
            Check(Directory.Exists(folder),"missing child sandbox"); Interrupt(folder,int.Parse(args[2]),args[3]); return 1;
        }
        Case("solo / abrupt exit",CrashMatrix);
        Case("solo / captured AI and appointed officer",dir=>SoloRaid(dir,false));
        Case("solo / AI wreck and relaunch",dir=>SoloRaid(dir,true));
        Case("private probe / executed, rescued, docked",dir=>Transfer(dir,true,0));
        Case("private probe / rescued, recaptured, appointed 10 -> 05",dir=>Transfer(dir,true,5));
        Case("private probe / accepted, appointed to a different 10",dir=>Transfer(dir,false,10));
        Console.WriteLine($"failures={failures}; conditional origin overwrites={risks}");
        return failures>0 ? 1 : args.Contains("--require-origin") && risks>0 ? 2 : 0;
    }
}
