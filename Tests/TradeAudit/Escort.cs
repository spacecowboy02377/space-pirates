using Solar;

static partial class Trade {
    static (World w,Ship flag,Ship escort) Fleet(bool bot,int left=2,int right=10) {
        var w=new World(); var f=w.Launch(1,"Miner",left); var e=w.Launch(2,"Rival",right);
        e.p=f.p+f.Right()*38;
        var officer=bot?w.people.First(p=>p.ship==f.id && p.rank==1):w.Enlist(3,"Escort",f.id);
        w.Hit(e,Area.Drive,42,f.id); Do(w,1,"board",e.id); Do(w,2,"yield");
        Do(w,1,"accept",e.id); Do(w,1,"appoint",e.id,officer.id); w.Populate(false);
        Setup(e.leader==f.id && w.Captain(e.id)==officer && e.ai==bot,"actual prize commission");
        return (w,f,e);
    }
    static void Escort() {
        Test("two-ships-one-node",()=>{
            int pairs=0; float furthest=0;
            foreach(int left in Designs) foreach(int right in Designs) foreach(bool ai in new[]{false,true}) {
                var (w,f,e)=Fleet(ai,left,right); var n=w.nodes.First(); int captain=w.Captain(e.id).id;
                Do(w,1,"course",n.id); Do(w,1,"command",e.id,n.id);
                Check(!Try(w,captain,"course",-1) && !Try(w,captain,"brake"),"overrode live flagship order");
                Tick(w,30*30);
                float df=V.Distance(f.p,n.p),de=V.Distance(e.p,n.p); furthest=Math.Max(furthest,Math.Max(df,de));
                Check(df<=54 && de<=54 && e.leader==f.id && !World.Enemy(e,f) && !World.Enemy(f,e),
                    $"{left}/{right}, AI={ai}, ranges {df:F1}/{de:F1}, orders {f.nav}/{e.nav}");
                int start=f.cargo; Do(w,1,"mine",n.id);
                Check(!Try(w,captain,"mine",n.id) && !Try(w,captain,"special",f.id,(int)Area.Hull),"escort stole claim or fired on flagship");
                Tick(w,n.duration*30);
                Check(f.cargo==start+n.worth && e.cargo+e.gold==0 && n.cool>0 && V.Distance(e.p,n.p)<=54,
                    $"{left}/{right} AI={ai} claim, payout or guard position failed");
                Do(w,1,"command",e.id,f.id); Check(!Try(w,1,"command",e.id,e.id),"self-target accepted");
                Do(w,1,"command",e.id,0); Check(e.order==0 && e.leader==f.id && !e.deserter,"release broke allegiance");
                pairs++;
            }
            Console.WriteLine($"  {pairs} autonomous rendezvous, human/AI escort, largest settled range {furthest:F2} m");
        });
        Test("escort-defends-while-mining",()=>{
            var (w,f,e)=Fleet(true); var n=w.nodes[1]; f.p=n.p; e.p=f.p+f.Right()*36; Do(w,1,"command",e.id,n.id);
            var r=w.Launch(4,"Raider",5); r.p=f.p+f.Right()*140;
            Do(w,1,"mine",n.id); Do(w,1,"focus",r.id,(int)Area.Hull); int rounds=e.ammo;
            Tick(w,30); Check(e.ammo<rounds && e.focus==r.id && f.hull==100 && n.owner==f.id && n.progress>0,
                $"escort ammo {rounds}->{e.ammo}, focus={e.focus}, miner={n.owner}, progress={n.progress:F2}");
            Tick(w,n.duration*30-30); Check(f.gold==n.worth && n.cool>0 && e.gold==0,"defensive fire disrupted mining or duplicated ore");
        });
        Test("unallied-bot-rearms-only-after-combat",()=>{
            var w=new World(); var s=w.Launch(-100,"Independent",2,3,true); w.Populate(false);
            s.ammo=0; w.Hit(s,Area.Hull,3); Tick(w,31*30);
            Check(s.ammo==0 && s.combat>0 && !s.docked,"AI restocked under fire");
            Tick(w,3*30); Check(s.ammo==70 && !s.docked && s.combat==0 && s.hull==100,"AI could not service same empty magazine at port");
        });
        Test("empty-bot-escort-can-rearm-at-port",()=>{
            var (w,f,e)=Fleet(true); var n=w.nodes.First();
            Do(w,1,"course",n.id); Do(w,1,"command",e.id,n.id); Tick(w,30*30);
            var r=w.Launch(4,"Raider",5); r.p=e.p+e.Right()*120;
            e.ammo=1; // one round left; the production watch fires it, not the test
            Do(w,1,"focus",r.id,(int)Area.Hull); Tick(w,6);
            Setup(e.ammo==0 && e.combat>0 && V.Distance(e.p,Orbit.Port())>99,"last round not spent at the seam");
            Do(w,1,"focus",r.id); Do(w,1,"command",e.id,-1); Tick(w,90*30);
            float distance=V.Distance(e.p,Orbit.Port());
            Check(distance<=99 && e.combat==0 && e.ammo==70 && e.leader==f.id && !e.docked,
                $"90s after order home: range={distance:F1}m, lock={e.combat:F1}s, order={e.order}, docked={e.docked}, bot captain={w.Captain(e.id).bot}, ammo={e.ammo}/70");
        });
        Test("flagship-cannot-dock-behind-escort-fire",()=>{
            var (w,f,e)=Fleet(true); Do(w,1,"command",e.id,0); Tick(w,33*30);
            // No flagship AI gunners: only the escort can act on the captain's target.
            for(int i=100;w.people.Any(h=>h.ship==f.id && h.bot);i++) Setup(w.Enlist(i,"Sailor",f.id)!=null,"crew change");
            var r=w.Launch(4,"Rival",5); r.p=e.p+e.Right()*110;
            Do(w,1,"focus",r.id,(int)Area.Hull); Tick(w,6);
            Setup(e.ammo<70 && f.ammo==70 && r.combat>0 && V.Distance(f.p,Orbit.Port())<=99,"no escort-only volley in range of port");
            bool dock=Try(w,1,"dock");
            Check(!dock && f.combat>0,$"captain ordered fire: escort lock={e.combat:F1}, victim lock={r.combat:F1}, flagship lock={f.combat:F1}, docked={dock}");
        });
    }
}
