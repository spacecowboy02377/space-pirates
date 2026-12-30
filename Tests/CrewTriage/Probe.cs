global using System;
global using System.Collections.Generic;
global using System.Linq;
using System.Globalization;
using Solar;

// Use the unmodified BroadsideCrew in-memory host, captain and separately seated guests.
static partial class Crew {
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

    static void LateWalk(int hull, int size) {
        var m = new Battle(hull, size); var w = m.W; var s = m.Home;
        var worker = m.Team[1]; var observer = m.Team[^1];
        var hole = w.Hit(s, Area.Bow, 17);
        int deadline = w.frame + Triage.ReserveTicks(w,s);
        m.Tick((deadline-w.frame-570)/3*3);
        observer.UI.Press("deck");
        m.Tick(3);
        worker.UI.Press("repair:" + hole.id);
        m.Tick(3);
        int seen=w.frame;
        Need(worker.Hand.walk==hole.id && observer.Hand.room==Room.Deck && observer.Peer.State.frame==seen,
            "expected named guest approaching while observed from deck");
        var mine = worker.UI.View(); var deck = observer.UI.View(); var helm=m.Team[0].UI.View();
        observer.UI.Press("tab:4"); var repairs=observer.UI.View();
        Need(mine.advice.Contains("too late") && !s.Lost(), "fixture not in walk-only deadline window");
        int eta=Triage.ReserveTicks(w,s);
        m.Tick(180);
        int due=hole.done;
        Need(due>deadline && hole.open && hole.inside,"autonomous repair would not actually miss");
        m.Tick(deadline-1-w.frame);
        Need(!s.Lost() && hole.open && Triage.ReserveTicks(w,s)==1,"lost before forecast");
        m.Tick(1);
        Console.WriteLine($"walk {hull:00}/{size} #B{hole.id} t={seen} lossIn={eta}t actualWalkLeft={due-540-seen}t due={due}t loss={w.frame}t mode={s.mode} | worker={mine.advice} | deck={deck.advice} | H={repairs.triage} | helm={helm.advice}");
        Need(s.mode==Mode.Suffocated && w.frame==deadline,"forecast vs loss");
        Need(deck.advice.Contains("too late") && repairs.items.Any(row=>row.text.Contains("too late")) && helm.advice.Contains("too late"),
            "crew sees no missed deadline until placement: approach omitted from observer estimate");
    }
    static void DryWorker(int hull,int size) {
        var m=new Battle(hull,size); var worker=m.Team[^1]; var h=worker.Hand;
        worker.UI.Press("belly");
        m.Tick(864);
        var hole=m.W.Hit(m.Home,Area.Keel,17);
        m.Tick(3);
        worker.UI.Press("repair:"+hole.id);
        m.Tick(32);Need(h.tank==World.Dt && h.hp==h.MaxHealth(),"wrong last protected tick");
        m.Tick(1);Need(h.tank==0 && h.hp==h.MaxHealth() && worker.Peer.Self.tank==0,"900th tick not protected");
        m.Tick(1);float first=h.hp;Need(Math.Abs(first-(h.MaxHealth()-26*World.Dt))<.0001f,"wrong first dry tick");
        m.Tick(2);
        var view=worker.UI.View();
        Need(h.tank==0 && h.hp<h.MaxHealth() && h.job==hole.id && view.activity=="Deploying tool", "dry placement not observed");
        Console.WriteLine($"dry {hull:00}/{size} empty=900t firstHit=901t:{first:F4} hp903={h.hp:F4}/{h.MaxHealth()} tank={h.tank} | warning={view.warning} | advice={view.advice} | meter={view.activity}");
        worker.UI.Press("cabin");
        float hp=h.hp;
        Need(h.job==0 && hole.worker==0 && hole.install==0 && hole.done==0 && hole.open,"aborted deployment claimed or closed");
        m.Tick(89);Need(h.tank<30 && h.hp==hp,"early refill or healing");m.Tick(1);
        Need(h.hp==hp && h.tank==30 && h.room==Room.Cabin,"refill healed injury or did not complete");
        Need(!view.warning.Contains("hold still") && view.warning.Contains("refill") && view.advice.Contains("cancels"),
             "dry installer told to hold still while losing HP despite immediate refill advice");
    }
    static void Authority(int hull,int size) {
        var m=new Battle(hull,size); var w=m.W; var s=m.Home;
        var a=m.Team[1]; var b=m.Team[^1];
        var wound=w.Hit(s,Area.Bow,17);
        m.Tick(3);
        var rejected=new List<int>(); var send=m.Host.Send;
        m.Host.Send=(id,data)=>{if(data[0]==Codec.Denied)rejected.Add(id);send(id,data);};
        string key="repair:"+wound.id;
        foreach(var p in new[]{a,b}) {
            p.UI.Press("tab:4");
            Need(p.UI.View().items.Any(r=>r.key==key) && w.Nearby(p.Hand,s).type!=Touch.Patch,"expected distant routes");
        }
        a.UI.Press(key); b.UI.Press(key);
        Need(rejected.Count==1 && b.Peer.Notice.Contains("already claimed") && b.Hand.walk==0 && a.Hand.walk==wound.id,
             "second simultaneous H claimant not denied");
        var start=w.Position(a.Hand); var second=w.Position(b.Hand); var frame=w.frame;
        var request=new Order{op="patch",n=wound.id};
        Need(b.Peer.Input(request) && a.Peer.Input(request),"guest input not sent");
        float deltaA=V.Distance(start,w.Position(a.Hand)); float deltaB=V.Distance(second,w.Position(b.Hand));
        int walkers=w.people.Count(p=>p.walk==wound.id);
        Console.WriteLine($"authority {hull:00}/{size} elapsed={w.frame-frame}t H=1 grant+1 denial guest-bare-patch denials={rejected.Count-1}/2 walkers={walkers} extraStepA={deltaA:F3}m extraStepB={deltaB:F3}m");
        Need(w.frame==frame && deltaA==0 && deltaB==0 && walkers==1 && rejected.Count==3,
            "bare guest repair bypasses claim and advances a repeated route before next tick");
    }
    static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        var cases = new Dictionary<string,Action<int,int>> {
            ["walk"]=LateWalk,["dry"]=DryWorker,["authority"]=Authority,["moving"]=Underway,
            ["stock"]=(h,n)=>Keel(h,n,false),["crawl"]=(h,n)=>Keel(h,n,true),["solo"]=Solo,
            ["early"]=(h,n)=>Deadline(h,n,1),["tie"]=(h,n)=>Deadline(h,n,0),["split"]=Split,["onsite"]=OnSite
        };
        int count=0, failed=0;
        foreach(var (name,run) in cases) {
            if(args.Length!=0 && !args.Contains(name) && !args.Contains("all"))continue;
            foreach(int hull in args.Contains("one")?new[]{2}:new[]{2,5,10,24})
            foreach(int size in args.Contains("one")?new[]{3}:new[]{3,12}) {
                count++;
                try {run(hull,size);}
                catch(Exception ex) {failed++; Console.WriteLine($"FAIL {name} {hull:00}/{size} {ex.Message}");}
            }
        }
        Console.WriteLine($"CrewTriage cases={count} passed={count-failed} failed={failed}");
        return count>0 && failed==0 ? 0:1;
    }
}
