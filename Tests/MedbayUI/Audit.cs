using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Solar;

// Check the same player's live Instruments, not a fresh presenter after each transition.
sealed partial class Audit {
    readonly GameSession game = new(), mate = new();
    readonly Instruments ui, remote;
    readonly Hand[] roster;
    readonly Ship home, rival;
    readonly Dictionary<int, (string name, int credits, int kit, int blade, int gun, int contract)> identity;
    readonly Dictionary<string,string> issues = new();
    static int scenarios, failed, frames, attempts;
    World W => game.State;
    Hand Me => game.Self;
    Hand Mate => W.Player(mate.Id);
    Hand Rival => W.Captain(rival.id);

    Audit(int size) {
        game.Begin(new Passage { name="Dusk", design=new[]{2,5,10,24}[size%4], crew=size });
        W.automated=false;
        home=game.Vessel;
        // No socket or transport: feed real decoded snapshots to one officer's HUD.
        game.Send=(_,packet)=>mate.Receive(0,packet);
        mate.Send=(_,packet)=>game.Receive(9,packet);
        mate.Request(new Passage { name="Dawn", join=home.id });
        Need(Mate?.rank==1 && mate.Id!=game.Id,"officer admission");
        for(int i=2;i<size;i++) Need(W.Enlist(100+i,"Hand "+i,home.id)!=null,"enlist");
        roster=W.people.ToArray();
        Need(roster.Length==size && roster.All(h=>!h.bot) && roster[0]==Me,"full human crew");
        foreach(var h in roster) { h.credits+=h.id; h.kit=1; h.tank=h.TankSize(); h.contract=1; }
        identity=roster.ToDictionary(h=>h.id,Personal);
        rival=W.Launch(500,"Rival",5,3);
        rival.p=home.At(48,0,0);
        W.nodes[0].p=home.At(0,0,44);
        ui=new Instruments(game,true);
        remote=new Instruments(mate);
        Sync();
        ui.Press("target:"+rival.id);
        var initial=ui.View();
        Need(!Recovering(initial) && initial.canPilot && initial.primary=="Storm lance" && initial.secondaryKey=="volley","live helm control");
    }
    static (string,int,int,int,int,int) Personal(Hand h)=>(h.name,h.credits,h.kit,h.blade,h.gun,h.contract);
    static void Need(bool ok,string reason) { if(!ok) throw new InvalidOperationException(reason); }
    void Check(bool ok,string reason,string details="") {
        if(!ok) issues.TryAdd(reason,$"@{W.frame} {details}");
    }
    void Sync() {
        mate.Receive(0,Codec.Snapshot(W));
        Need(mate.Self!=Mate && mate.State.frame==W.frame && mate.Self.id==Mate.id,"officer snapshot");
    }
    void Until(Func<bool> ready,int budget) {
        while(!ready() && budget-->0) W.Step();
        Need(ready(),"transition timed out @"+W.frame);
    }
    void Act(Hand h,string op,int n=0,int m=0,int k=0) =>
        Need(W.Act(h.id,new Order{op=op,n=n,m=m,k=k}),$"{h.name} {op} {n} rejected @{W.frame}");
    static void Tab(Instruments hud,int tab) { if(hud.Tab!=tab) hud.Press("tab:"+tab); }
    void Returned(Ship ship,Hand captain) {
        Check(game.Self==roster[0] && game.Vessel==ship && W.Captain(ship.id)==captain,"wrong player or captain");
        Check(W.Count(ship.id)==roster.Length && W.people.Count(h=>h.ship==ship.id && h.rank==2)==1,"crew count or duplicate captain");
        foreach(var h in roster) {
            Check(W.Player(h.id)==h && identity.TryGetValue(h.id,out var saved) && Personal(h)==saved && !h.bot,"identity, wallet or gear changed",h.name);
            Check(h.ship==ship.id && !h.exiled && h.aboard==0 && h.hp==h.MaxHealth() && h.tank==h.TankSize() && h.respawn<=0,"crew not restored",h.name);
        }
        Sync();
        var r=ui.View();
        Check(!Recovering(r) && r.ship==ship.id && r.rank==Me.rank && r.hpMax==Me.MaxHealth() && r.tankMax==Me.TankSize() && !Recovery(r.warning),"stale host HUD");
        var p=remote.View();
        Check(!Recovering(p) && p.ship==ship.id && p.rank==Mate.rank && mate.Self.hp==Mate.hp && !Recovery(p.warning),"stale officer HUD");
    }

    // The historical Stage-O assembly predates this field; its missing recovery flag must fail on downed views.
    static readonly System.Reflection.FieldInfo recoveryFlag=typeof(Readout).GetField("recovering");
    static bool Recovering(Readout r)=>recoveryFlag?.GetValue(r) is true;
    static bool Recovery(string text)=>Regex.IsMatch(text,@"medbay|rescue",RegexOptions.IgnoreCase);
    static readonly Regex falseHints=new(@"\b(helm only|throttle|steer|lance|volley|cannon|missile|repeater|laser|fire|sidearm|cutlass|point defence|take lookout|turn broadside|set course|switch guns|deploy tool)\b",RegexOptions.IgnoreCase);
    static readonly Regex forbiddenRow=new(@"^(helm|gun|look|cabin|deck|belly|course|home|brake|volley|flare|spot|sword|sidearm|board|mutiny|yield|accept|execute|appoint|command|release|break|assist|repair|mine|dock|market|buy|quest|relaunch)(:|$)");
    void Quiet(Readout r,Hand h,bool wreck=false) {
        frames++;
        Check(r!=null && r.primary!=null && r.secondary!=null && r.secondaryKey!=null && r.warning!=null && r.tip!=null && r.pilotHint!=null,"null HUD field");
        if(r==null) return;
        string hints=string.Join(" | ",r.primary,r.secondary,r.tip,r.advice,r.sightNote,r.pilotHint);
        Check(!falseHints.IsMatch(hints),"false helm or weapon hint",hints);
        Check(Recovering(r),"missing recovery flag");
        Check(r.primary=="" && r.secondary=="" && r.secondaryKey=="","active command strip",r.primary+" / "+r.secondaryKey);
        Check(r.tab==0 && r.items.Count==0,"recovery did not close live panel",r.heading);
        Check(r.ship==h.ship && r.room==(int)h.room && r.rank==h.rank && r.hpMax==h.MaxHealth() && r.tankMax==h.TankSize(),"stale player fields");
        Check(!r.canPilot && !r.defending && r.foe==0 && r.duel=="" && r.useLabel=="" && r.sightNote=="" && r.watchAxis.Length()==0,"active station or combat telemetry");
        Check(r.fraction==0 && r.activity=="","stale work meter",r.activity);
        if(wreck) Check(r.warning.Contains("lost"),"lost ship hidden by recovery",r.warning);
        else {
            string state=h.exiled?"rescue":"medbay";
            Check(r.warning.Contains(state,StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(r.warning,$@"\b{Math.Ceiling(Math.Max(0,h.respawn))} s\b"),"wrong "+state+" clock",r.warning);
            Check(!string.IsNullOrWhiteSpace(r.tip),"missing recovery guidance");
        }
        if(r.tab is >=1 and <=6) {
            var bad=r.items.Where(x=>forbiddenRow.IsMatch(x.key) || x.key=="primary" && falseHints.IsMatch(x.text)).Select(x=>x.key).ToArray();
            Check(bad.Length==0,"unavailable choices in "+r.heading,string.Join(",",bad));
        }
    }
    void WaitForService(int seconds,int elapsed=0) {
        int start=W.frame-elapsed;
        while(Me.hp<=0 && W.frame-start<=seconds*30+1) {
            Quiet(ui.View(),Me);
            W.Step();
        }
        int ticks=W.frame-start;
        Need(Me.hp>0 && ticks>=seconds*30 && ticks<=seconds*30+1,$"{seconds}s recovery took {ticks} ticks");
    }
    // Unlike Codec.Print, include public host-only fields such as axes, until and rescue group.
    static readonly JsonSerializerOptions AllFields=new(){IncludeFields=true};
    string Snapshot()=>JsonSerializer.Serialize(W,AllFields);
    void Restricted(Instruments hud,GameSession client,int wound=0,bool wreck=false) {
        var self=client.Self;
        Need(self.hp<=0 && self.id==client.Id,"player not down");
        var baseline=Snapshot();
        using(var state=JsonDocument.Parse(baseline)) {
            var player=state.RootElement.GetProperty("people")[0];
            Need(player.TryGetProperty("axes",out _) && player.TryGetProperty("until",out _) && player.TryGetProperty("rescue",out _),"host fields not audited");
        }
        var first=hud.View();
        var notices=client.NoticeId;
        Quiet(Codec.Read<Readout>(Codec.Print(first)),self,wreck);
        foreach(int tab in new[]{1,2,3,4,5,6,7,8,0}) {
            Tab(hud,tab);
            Quiet(hud.View(),self,wreck);
        }
        Need(Snapshot()==baseline,"viewing panels mutated world");
        foreach(string key in new[]{"primary","volley","secondary","sword","sidearm","brake","spot","flare","deck","belly","cabin","market","yield","break","appoint","command:"+rival.id,"release:"+rival.id,"buy:4","quest:2","helm","gun:1","look:0","use","repair:"+wound,"assist","mine","home","course","board","execute","accept","dock","mutiny","relaunch","next","ore","target:-1","round","kind:3","sector","area:5","pick:500"}) {
            hud.Press(key);
            attempts++;
            Need(Snapshot()==baseline,"HUD order mutated world: "+key);
            var after=hud.View();
            Quiet(after,self,wreck);
            Check((after.locked,after.pick,after.kind,after.zone)==(first.locked,first.pick,first.kind,first.zone),"restricted input changed selection",key);
            Check(client.NoticeId==notices,"restricted press leaked a refusal",key+": "+client.Notice);
        }
        var requests=new[]{
            new Order{op="move",x=1,y=1,z=1},new Order{op="room",n=(int)Room.Gun,m=1},new Order{op="room",n=(int)Room.Helm},
            new Order{op="use",n=(int)Touch.Up},new Order{op="patch",n=wound},new Order{op="assist"},
            new Order{op="course",n=-1},new Order{op="brake"},new Order{op="mine",n=W.nodes[0].id},new Order{op="dock"},
            new Order{op="focus",n=rival.id},new Order{op="special",n=rival.id},new Order{op="fire",n=rival.id},
            new Order{op="spot",n=rival.id},new Order{op="flare"},new Order{op="board",n=rival.id},new Order{op="strike",n=Mate.id,k=1},
            new Order{op="mutiny"},new Order{op="accept",n=rival.id},new Order{op="execute",n=rival.id},
            new Order{op="yield"},new Order{op="break"},new Order{op="command",n=rival.id,m=-1},new Order{op="return"},
            new Order{op="buy",n=4},new Order{op="quest",n=2},new Order{op="appoint",n=rival.id,m=Mate.id},new Order{op="relaunch"}
        };
        foreach(var order in requests) {
            attempts++;
            bool result=client.Input(order);
            if(client.Hosting) Check(!result,"accepted "+order.op);
            else Check(!W.Act(self.id,order),"accepted officer "+order.op);
            Need(Snapshot()==baseline,"raw order mutated world: "+order.op);
        }
    }

    static int Main(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        foreach(var blank in new[]{new Readout(),Codec.Read<Readout>("{}")})
            Need(!Recovering(blank) && !blank.canPilot && !blank.defending && blank.foe==0 && blank.fraction==0 && blank.items.Count==0 && blank.pilotHint=="" && blank.activity=="" && blank.sightNote=="" && blank.advice=="" && blank.duel=="" && blank.useLabel=="","unsafe Readout defaults");
        var cases=new Dictionary<string,Action<Audit>> {
            ["repair"]=a=>a.Repair(), ["mutiny"]=a=>a.Mutiny(), ["terms"]=a=>a.Board(false), ["last"]=a=>a.Board(true),
            ["skiff"]=a=>a.Rescue(false), ["capacity"]=a=>a.Rescue(true),
            ["prize"]=a=>a.Rescue(false,true), ["wreck"]=a=>a.Wreck()
        };
        foreach(int size in Enumerable.Range(3,10)) foreach(var (name,run) in cases) {
            if(args[0]!="0" && args[0]!=size.ToString() || args[1]!="all" && args[1]!=name) continue;
            scenarios++;
            try {
                var a=new Audit(size);
                run(a);
                foreach(var (issue,detail) in a.issues) Console.WriteLine($"  {issue}: {detail}");
                if(a.issues.Count==0) { Console.WriteLine($"PASS crew={size} {name}"); continue; }
            } catch(Exception e) { Console.WriteLine(e); }
            failed++;
            Console.WriteLine($"FAIL crew={size} {name}");
        }
        Console.WriteLine($"{scenarios} scenarios; {failed} failed; {frames} restricted HUD samples; {attempts} prohibited inputs");
        return scenarios>0 && failed==0 ? 0 : 1;
    }
}