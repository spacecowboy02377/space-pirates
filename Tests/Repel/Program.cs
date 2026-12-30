using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;

sealed partial class Battle {
    readonly GameSession game = new();
    World W => game.State;
    Ship Home => game.Vessel;
    readonly Ship rival;
    readonly Hand[] ours, theirs;
    Hand Cap => theirs[0];
    int landed;
    int Age => W.frame-landed;
    readonly List<string> failures = new();
    readonly List<(int age, Hand who, Hand victim, string weapon, float range)> hits = new();
    int CaptainHits => hits.Count(e => e.who==Cap);
    int GuardHits => hits.Count-CaptainHits;
    string Summary() => $"{rival.mode} +{Age}t, cap={Cap.hp:F2} HP, party={string.Join('/',ours.Select(p=>p.hp.ToString("F2")))}, skipper/watch={CaptainHits}/{GuardHits}";
    string Hits() => string.Join(' ', hits.Select(e=>$"+{e.age}:D{Array.IndexOf(theirs,e.who)}>{Array.IndexOf(ours,e.victim)} {e.weapon}@{e.range:F2}"));

    Battle(int design, int crew=4, bool solo=false, bool human=false, int flagship=2) {
        game.Begin(new Passage { name="Flag", design=solo?design:flagship, crew=4, raid=solo });
        if (solo) rival = W.ships[1];
        else {
            for (int i=1; i<4; i++) Need(W.Enlist(10+i, "Mate"+i, Home.id)!=null, "enlist");
            rival = W.Launch(human?20:-100, "Watch", design, crew, !human);
            Near(V.Distance(Home.p,rival.p), 52.496f, "launch distance");
        }
        ours = Roster(Home, 4, solo);
        theirs = Roster(rival, crew, true);
        Need(!Act(ours[0],"board",rival.id), "board before disable");
    }
    Hand[] Roster(Ship ship, int size, bool hires) {
        var crew = W.people.Where(h=>h.ship==ship.id).OrderByDescending(h=>h.rank).ToArray();
        Need(crew.Length==size && crew[0].bot==ship.ai && crew.Skip(1).All(h=>h.bot==hires), "roster");
        for (int i=0; i<size; i++) {
            Need(crew[i].rank==(i==0?2:i<3?1:0), "rank");
            Near(crew[i].hp,i==0?240:i<3?160:120,"rank HP");
        }
        return crew;
    }
    void Need(bool ok, string why) {
        if (!ok) throw new InvalidOperationException($"f{W.frame}: {why}");
    }
    void Expect(bool ok, string why) { if (!ok) failures.Add(why); }
    void Near(float got, float expected, string what) => Need(MathF.Abs(got-expected)<.002f,$"{what} {got} != {expected}");
    float Range(Hand h, Hand v) => V.Distance(W.Position(h), W.Position(v));
    bool Act(Hand h,string op,int n=0,int m=0,int k=0) {
        Need(!h.bot,"test attempted to steer a bot");
        return W.Act(h.id,new Order{op=op,n=n,m=m,k=k});
    }
    void Do(Hand h,string op,int n=0,int m=0,int k=0) => Need(Act(h,op,n,m,k),$"#{h.id} {op} {n} rejected");
    void Move(Hand h,float x,float z) => Need(!h.bot && W.Act(h.id,new Order{op="move",x=x,z=z}),"move");
    void Tick(int n=1) {
        for (int i=0; i<n; i++) {
            // Watches strike before motion; a downed boarder immediately returns home.
            // Sample the true impact point/HP just before each possible AI tick.
            bool armed = ours.Any(h=>h.aboard==rival.id) && W.frame%6==5;
            var pre = armed ? ours.ToDictionary(h=>h.id,h=>(h.hp,at:W.Position(h),layer:World.Layer(h))) : null;
            var from = armed ? theirs.ToDictionary(h=>h.id,h=>(at:W.Position(h),layer:World.Layer(h),h.delay)) : null;
            game.Tick();
            foreach (var e in W.events.Where(e=>e.frame==W.frame && e.victim!=0)) {
                var who = W.Player(e.who); var victim = W.Player(e.victim);
                Need(armed && theirs.Contains(who) && who.bot && ours.Contains(victim) && W.Opposed(who,victim), "unexpected AI victim");
                var before = pre[victim.id];
                bool gun = e.kind=="bullet";
                var shooter = from[who.id];
                Need((gun?who.rank>0:e.kind=="cutlass") && before.layer==shooter.layer && e.ship==rival.id && shooter.delay==0, "rank/layer/recovery violation");
                Near(V.Distance(before.at,e.at),0,"impact point");
                float range = V.Distance(shooter.at,e.at);
                Need(range<=(gun?35:4.8f)+.002f,"hit beyond reach");
                float amount = who.rank==2?(gun?49.6f:66.65f):gun?32:43;
                pre[victim.id] = (MathF.Max(0,before.hp-amount),before.at,before.layer);
                hits.Add((Age,who,victim,e.kind,range));
            }
            if (armed) foreach (var h in ours) Near(h.hp,pre[h.id].hp,"watch damage");
        }
    }
    void Disable() {
        // Preserve the historical 02 shot; use the same small left trim on all other launchers.
        float trim=Home.design==2?0:-.08f;
        Need(game.Input(new Order{op="special",n=rival.id,m=(int)Area.Drive,x=trim}),"fire lance");
        Need(W.shots.Single().owner==Home.id,"no lance");
        Tick(15);
        Near(W.Loss(rival,Area.Drive),42,"drive loss: "+string.Join(",",W.holes.Where(x=>x.ship==rival.id).Select(b=>$"{b.zone}@{b.at.x:F2}/{b.at.y:F2}/{b.at.z:F2}")));
        Need(W.CanBoard(Home,rival) && rival.mode==Mode.Drifting && W.Leaks(rival)==0,"clean disable");
    }
    void Board(Hand h) {
        Do(h,"board",rival.id);
        Need(h.aboard==rival.id && h.room==Room.Boarding,"boarding");
        Near(V.Distance(W.Position(h),rival.At(0,2.1f,4)),0,"boarder position");
        landed=W.frame;
    }
    void Strike(Hand h, Hand target, bool gun) {
        float hp=target.hp;
        var at=W.Position(target);
        float damage=h.rank==2?(gun?49.6f:66.65f):gun?32:43;
        Do(h,"strike",target.id,k:gun?1:0);
        Near(target.hp,MathF.Max(0,hp-damage),"command damage");
        var e=W.events.Last(e=>e.victim!=0);
        Need(e.frame==W.frame && e.who==h.id && e.victim==target.id && e.kind==(gun?"bullet":"cutlass"),"strike signal");
        Near(V.Distance(at,e.at),0,"command impact");
    }
    string Passive(int slot, int shots=0, int wait=0) {
        Disable();
        Tick(wait);
        var h=ours[slot];
        Board(h);
        Near(Range(h,Cap),14,"initial reach");
        int fired=0;
        while (h.hp>0 && Age<270 && rival.mode==Mode.Drifting) {
            if (Age==6) {
                Near(Cap.x,-1.55f,"skipper x"); Near(Cap.z,1.35f,"skipper z");
                Need(Range(h,Cap)<=4.8f && Cap.room==Room.Deck && Cap.delay==0,"captain not ready");
            }
            if (fired<shots && h.delay==0) { Strike(h,Cap,true); fired++; }
            Tick();
        }
        Need(fired==shots && rival.hull==100 && rival.air==100,"unexpected disable/return fire");
        string text=$"{Summary()} | {Hits()}";
        bool terms=(rival.design==5||rival.design==24) && shots>=3;
        if (rival.mode==Mode.Surrendered) {
            Need(rival.termsUntil==W.frame+900 && h.hp>0,"unusable terms");
            if (h.rank!=2) Need(!Act(h,"accept",rival.id),"hand awarded prize");
            Do(ours[0],"accept",rival.id);
            Need(Home.claims==1 && Home.cargo==105 && ours.All(p=>p.kills==0),"claim");
            text+=$"; captured for {Home.cargo} with {fired} strikes";
        } else {
            Need(!Act(ours[0],"accept",rival.id) && Home.claims==0,"illicit prize");
        }
        Expect(CaptainHits>0,"no captain strike");
        if (CaptainHits>0) {
            var reply=hits.First(e=>e.who==Cap);
            Need(reply.victim==h && reply.weapon=="cutlass" && reply.age>=43 && reply.age<=48,"unexpected skipper response");
        }
        Expect(terms?Home.claims==1 && Age==87:h.hp==0 && h.aboard==0 && rival.mode==Mode.Drifting,"unearned/wrong terms");
        return text;
    }
    static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int errors=0, failed=0, total=0;
        foreach (int d in new[]{2,5,10,24}) {
            void Run(string label, Func<Battle,string> body, int crew=4, bool solo=false, bool human=false, int flagship=2) {
                if (args.Length>0 && !args.Contains(label)) return;
                total++;
                string key=$"{d:00} {label}";
                try {
                    var b=new Battle(d,crew,solo,human,flagship);
                    string text=body(b);
                    if (b.failures.Count==0) Console.WriteLine($"PASS {key}: {text}");
                    else { failed++; Console.WriteLine($"FAIL {key}: {text} [{string.Join("; ",b.failures)}]"); }
                } catch(Exception e) { errors++; Console.WriteLine($"ERROR {key}: {e.Message}"); }
            }
            Run("hand", b=>b.Passive(3));
            foreach (int flag in new[]{5,10,24}) Run($"from-{flag:00}",b=>b.Passive(3),flagship:flag);
            Run("officer", b=>b.Passive(1));
            Run("captain", b=>b.Passive(0));
            Run("graze", b=>b.Passive(0,1));
            Run("two", b=>b.Passive(0,2));
            Run("three", b=>b.Passive(0,3));
            Run("anchor", b=>b.Control(),human:true);
            Run("chase", b=>b.Chase());
            Run("below", b=>b.Below(false));
            Run("decoy", b=>b.Below(true));
            Run("active-hand", b=>b.Attack(3,false));
            Run("active-officer", b=>b.Attack(1,false));
            Run("active-pair", b=>b.Attack(1,true));
            Run("hull", b=>b.Crippled(false));
            Run("reserve", b=>b.Crippled(true),human:true);
            Run("empty", b=>b.EmptyMagazine(),human:true);
            Run("solo65", b=>b.Solo(true,0,22,false),solo:true);
            Run("solo-raid", b=>b.Solo(false,13,23,true),solo:true);
            Run("tempo", b=>b.Tempo(),solo:true);
            for (int size=3;size<=12;size++) {
                if (size!=4) Run($"crew-{size}",b=>b.Passive(3),size);
            }
            for (int wait=1;wait<=5;wait++) Run($"phase-{wait}",b=>b.Passive(3,wait:wait));
        }
        Console.WriteLine($"{total-failed-errors}/{total} passed, {failed} policy failures, {errors} setup/invariant errors");
        return errors!=0||total==0?2:failed==0?0:1;
    }
}
