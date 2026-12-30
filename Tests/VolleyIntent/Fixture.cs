using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Solar;

// Standalone, offline, managed rules. No hand-created bolts, damage, hull states or frame jumps.
sealed partial class Trial {
    readonly GameSession host = new GameSession();
    readonly GameSession captain;
    readonly Instruments ui;
    readonly Ship flag, rival;
    readonly List<object> trace = new List<object>();
    readonly List<string> failures = new List<string>();
    readonly List<Bolt> launches = new List<Bolt>();
    World W => host.State;
    int Now => W.frame;
    Hand Rival => W.Captain(rival.id);

    Trial(int hull, bool guest=false, bool raid=false) {
        host.Begin(new Passage {name="Host", design=hull, crew=5, raid=raid});
        captain=host;
        if(guest) {
            // Real serialized orders and 3-frame snapshots, routed only through method calls.
            captain=new GameSession();
            host.Send=(_,bytes)=>captain.Receive(0,bytes);
            captain.Send=(_,bytes)=>{
                if(bytes[0]==Codec.Run) {
                    var o=Codec.Unpack<Order>(bytes);
                    Note("submitted",new {o.op,o.n,o.m,o.k});
                }
                host.Receive(23,bytes);
            };
            captain.Request(new Passage {name="Guest",design=hull,crew=5});
        }
        flag=W.Find(captain.Vessel.id);
        ui=new Instruments(captain,raid);
        rival=guest ? host.Vessel : raid ? W.Find(ui.View().locked) : W.Launch(100,"Copper",hull,4);
        Need(World.Enemy(flag,rival) && !W.Captain(flag.id).bot,"human captain and hostile target");
        ui.Press("target:"+rival.id); ui.Press("tab:3");
    }
    void Need(bool ok,string reason) { if(!ok) throw new InvalidOperationException($"t={Now} {reason}"); }
    void Expect(bool ok,string reason) { if(!ok) failures.Add(reason); }
    void Note(string action,object data) => trace.Add(new { frame=Now,action,data });
    void Act(Hand h,string op,int n=0,int m=0,int k=0,float z=0) {
        Need(h!=null && !h.bot && W.Act(h.id,new Order {op=op,n=n,m=m,k=k,z=z}),$"{h?.id}: {op} {n} {m} {k}");
    }
    void Row(string key) {
        Need(ui.View().items.Any(r=>r.key==key),"missing action "+key);
        ui.Press(key);
    }
    Readout Show(string at) {
        var v=ui.View();
        if(v.tab==3) {
            // K pins the visible destination, while the hotkey is contextual. Require
            // the exact command for this frame (including source, offset or pilot mode).
            string expected = v.secondaryKey switch {
                "board" => $"board:{v.locked}:{captain.Vessel.id}:{captain.Self.aboard}",
                "course" => $"course:{v.locked}:{captain.Vessel.id}:{(captain.Vessel.nav==v.locked?1:0)}",
                _ => v.secondaryKey
            };
            var action=v.items.Single(i=>i.sub=="F");
            Need(action.key==expected && action.text==v.secondary,$"strip/K disagree: wanted {expected}, got {action.key}");
            Need(v.items.Single(i=>i.sub=="LOCKED").key=="area:"+v.zone,"K section");
        }
        Note(at,new { readFrame=captain.State.frame,v.locked,v.target,v.zoneName,v.secondary,v.secondaryKey,v.friendly,v.details,v.advice,
                      shownFocus=captain.Vessel.focus,actualFocus=flag.focus,actualAim=(Area)flag.aim+"",flag.ammo });
        return v;
    }
    void F(Readout shown) {
        int notices=captain.NoticeId;
        ui.Press(shown.secondaryKey);
        Note("press F",new {shown.secondary,shown.locked,ui.Target,flag.focus,flag.aim,notice=captain.NoticeId==notices?null:captain.Notice});
    }
    void F(string label) {
        var v=Show("F");Need(v.secondary==label,$"wanted {label}, got {v.secondary}");F(v);
    }
    void Tick(int count=1) {
        while(count-->0) {
            int ammo=flag.ammo;
            host.Tick();
            var fired=W.events.Where(e=>e.frame==Now && e.ship==flag.id && e.text.StartsWith("Battery ")).ToArray();
            Need(fired.Length==ammo-flag.ammo,"battery event/ammunition disagreement");
            foreach(var e in fired) {
                var b=W.shots.Single(q=>q.owner==flag.id && q.gunner==e.who && !launches.Contains(q));
                Need(W.Player(e.who)?.bot==true && W.Player(e.who).room==Room.Gun,"not a hired gunner");
                launches.Add(b);
                var t=W.Find(b.target);
                Note("launch",new {b.id,b.gunner,b.owner,b.target,b.kind,area=((Area)b.area).ToString(),flag.ammo,
                                    enemy=World.Enemy(flag,t),speed=t.v.Length(),range=V.Distance(flag.p,t.p),e.text});
                Expect(t.Faction()!=flag.Faction(),"new friendly shot");
            }
        }
    }
    void Until(Func<bool> done,int budget,string reason) {
        while(!done() && budget-->0) Tick();
        Need(done(),reason);
    }
    static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        if(args.Length==2 && args[0]=="--verify")return Results.Verify(args[1]);
        int total=0,failed=0,errors=0;
        foreach(int hull in new[]{2,5,10,24}) {
            void Run(string name,Action<Trial> test,bool guest=false,bool raid=false) {
                var a=new Trial(hull,guest,raid);
                string error=null;
                try {test(a);} catch(Exception e) {error=e.Message;errors++;}
                total++;
                if(a.failures.Count!=0) failed++;
                if(error!=null || a.failures.Count!=0) Console.Error.WriteLine($"{hull} {name}: {error}{string.Join(", ",a.failures)}");
                foreach(var item in a.trace) Console.WriteLine(JsonSerializer.Serialize(new {name,hull,item}));
                Console.WriteLine(JsonSerializer.Serialize(new {name,hull,frame=a.Now,status=error!=null?"error":a.failures.Count>0?"fail":"pass",error,a.failures}));
            }
            Run("lost-before-key",a=>a.DockRace(false));
            Run("lost-before-resolve",a=>a.DockRace(true));
            Run("explicit-after-loss",a=>a.ExplicitAfterLoss());
            Run("cached-hold",a=>a.CachedHold(),true);
            Run("two-advertised-holds",a=>a.DoubleHold(),true);
            Run("guest-old-hold",a=>a.OldHold(),true);
            Run("horizon-hold",a=>a.HorizonHold());
            Run("capture",a=>a.Capture(Fate.Accept));
            Run("bounty",a=>a.Capture(Fate.Bounty));
            Run("break-before-watch",a=>a.Capture(Fate.EarlyBreak));
            Run("break-after-watch",a=>a.Capture(Fate.LateBreak));
            Run("reciprocal",a=>a.Capture(Fate.Reciprocal));
            Run("preserve-switch",a=>a.Capture(Fate.Switch));
            Run("wreck-in-flight",a=>a.LostGuidance());
            Run("guest-double-tap",a=>a.DoubleTap(),true);
            Run("moving-zone",a=>a.MovingZone());
            Run("switch-live",a=>a.Switch());
            Run("before-watch",a=>a.Clear());
            Run("out-and-back",a=>a.Range());
            Run("wreck",a=>a.Wreck());
            Run("disabled",a=>a.Disabled(),raid:true);
        }
        Console.Error.WriteLine($"cases={total} errors={errors} failed={failed}");
        return errors>0?2:failed>0?1:0;
    }
}
