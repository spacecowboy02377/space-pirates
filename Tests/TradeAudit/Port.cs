using Solar;

static partial class Trade {
    static void Port() {
        Test("dock-permissions-and-neutrality",()=>{
            var w=new World(); var s=w.Launch(1,"Captain",24); var mate=w.Enlist(3,"Mate",s.id);
            var rival=w.Launch(2,"Opponent",5); rival.p=s.p+s.Right()*50;
            s.cargo=43; s.gold=38; int total=s.cargo+s.gold;
            Check(!Try(w,mate.id,"dock") && !Try(w,1,"room",(int)Room.Market),"officer dock or remote market");
            Do(w,1,"room",(int)Room.Deck); Check(!Try(w,1,"dock"),"off-helm dock"); Do(w,1,"room",(int)Room.Helm);
            s.p=Orbit.Port()+new V(100,0,0);
            Check(!Try(w,1,"dock") && s.cargo+s.gold==total,"outside port collected cargo");
            s.p=Orbit.Port()+new V(99,0,0); Do(w,1,"dock");
            Check(w.Player(1).credits==250+(total+1)/2 && mate.credits==250+total/2 && s.cargo+s.gold==0 && w.people.All(p=>!p.bot || p.credits==250),"rounding/crew payout");
            Check(w.Hit(s,Area.Hull,150,rival.id)==null && !Try(w,2,"special",s.id,1) && !Try(w,1,"special",rival.id,1) && !Try(w,1,"focus",rival.id),"port gunfire or damage");
            Check(!Try(w,3,"mutiny") && !Try(w,1,"course",-1) && !Try(w,3,"dock"),"hostility, steering or mate departure while docked");
            Visit(w,3,1); Do(w,1,"dock"); Check(mate.room!=Room.Market && !Try(w,3,"buy",4),"market access at sea");
            int before=w.people.Sum(p=>p.credits);
            for(int i=0;i<20;i++) { Do(w,1,"dock"); Do(w,1,"dock"); }
            Check(w.people.Sum(p=>p.credits)==before,"repeated docking minted credits");
        });
        Test("fire-refreshes-both-locks",()=>{
            var w=new World(); var a=w.Launch(1,"A",2); var b=w.Launch(2,"B",10);
            a.p=Orbit.Port()-a.Right()*35; b.p=Orbit.Port()+a.Right()*35;
            Do(w,1,"special",b.id,(int)Area.Hull);
            Check(!Try(w,1,"dock") && !Try(w,2,"dock"),"immediate flight after lance");
            Tick(w,30*30); Do(w,2,"special",a.id,(int)Area.Hull); Tick(w,31*30);
            Setup(a.mode==Mode.Sailing && b.mode==Mode.Sailing && a.hull<100 && b.hull<100,"need two damaged sailing ships");
            Check(!Try(w,1,"dock") && !Try(w,2,"dock") && a.combat>0 && b.combat>0,"latest reply failed to renew lock on both ships");
            Tick(w,2*30); Check(Try(w,1,"dock") && Try(w,2,"dock") && w.holes.Count==0 && a.hull==100 && b.air==100,"port remained locked or did not service both ships");
        });
        Test("no-dock-with-boarding-party",()=>{
            var w=new World(); var a=w.Launch(1,"Hunter",2); var b=w.Launch(2,"Trader",5); var officer=w.Enlist(3,"Boarder",a.id);
            a.p=Orbit.Port()-a.Right()*20; b.p=Orbit.Port()+a.Right()*20;
            w.Hit(b,Area.Drive,43,a.id); Do(w,3,"board",b.id); Do(w,3,"room",(int)Room.Cabin);
            var engineer=w.Enlist(4,"Engineer",b.id); Do(w,4,"room",(int)Room.Deck); Do(w,4,"patch",w.holes.Single().id);
            Tick(w,24*30); Do(w,4,"room",(int)Room.Cabin); Tick(w,10*30);
            Setup(a.combat==0 && b.combat==0 && b.mode==Mode.Sailing && officer.aboard==b.id && engineer.hp>0,"live boarding party after drive repair");
            Check(!Try(w,1,"dock") && !Try(w,2,"dock") && !Try(w,3,"room",(int)Room.Market),"active invader bypassed inbound/outbound check");
            Do(w,3,"return"); Check(Try(w,1,"dock") && Try(w,2,"dock"),"withdrawal did not restore access");
        });
        Test("dock-explains-missing-away-team",()=>{
            var m=new Match(); var hand=m.Join(10,-1); var w=m.host.State; var a=m.host.Vessel;
            var b=w.Launch(90,"Rival",10,3); b.p=a.p+a.f*50;
            // Fill defenders so no AI crew recalls or kills the away team.
            w.Enlist(91,"Crew",b.id); w.Enlist(92,"Crew",b.id);
            Do(w,1,"special",b.id,(int)Area.Drive); Tick(w,15);
            hand.Input(new Order{op="board",n=b.id}); hand.Input(new Order{op="room",n=(int)Room.Cabin}); Tick(w,33*30);
            Setup(w.Player(hand.Id).aboard==b.id && a.combat==0 && World.Helm(m.host.Self,a) && V.Distance(a.p,Orbit.Port())<=99,"no missing crew at a free berth");
            bool docked=m.host.Input(new Order{op="dock"}); string denial=m.host.Notice;
            Check(!docked && new[]{"board","away","crew","return","recall"}.Any(word=>denial.Contains(word,StringComparison.OrdinalIgnoreCase)),
                $"captain is at helm and {V.Distance(a.p,Orbit.Port()):F1}m away, officer aboard #{b.id}: '{denial}'");
        });
        Test("bounty-renews-port-lock",()=>{
            var w=new World(); var a=w.Launch(1,"Hunter",2); var b=w.Launch(2,"Trader",10,3);
            w.Enlist(3,"Defender",b.id); w.Enlist(4,"Defender",b.id); w.Populate(false);
            b.p=a.p+a.f*50; Do(w,1,"special",b.id,(int)Area.Drive); Tick(w,15);
            Do(w,1,"board",b.id); Do(w,1,"room",(int)Room.Cabin); Tick(w,33*30);
            Setup(a.combat==0 && b.mode==Mode.Drifting && w.Player(1).aboard==b.id,"waited out lock inside the target");
            Do(w,2,"yield"); Do(w,1,"execute",b.id);
            int bounty=a.cargo; float remaining=a.combat; bool docked=Try(w,1,"dock");
            Check(!docked && a.combat>31 && w.Player(1).credits==250,
                $"execution after waiting below deck: {bounty} cargo, lock={remaining:F2}s, docked same tick={docked}, wallet={w.Player(1).credits}");
        });
        Test("boarding-ends-port-immunity",()=>{
            var w=new World(); var a=w.Launch(1,"Boarder",2); var b=w.Launch(2,"Trader",10); var c=w.Launch(3,"Guard",2);
            c.p=a.p-a.Right()*32; b.p=c.p+c.f*50;
            Do(w,3,"special",b.id,(int)Area.Drive); Tick(w,15); Do(w,3,"room",(int)Room.Lookout);
            Setup(b.mode==Mode.Drifting && V.Distance(a.p,b.p)<64,"need a boardable target");
            Do(w,1,"dock"); Do(w,1,"dock");
            Setup(a.protection>0 && !Try(w,3,"fire",a.id,(int)Area.Hull),"need protected launch");
            if(!Try(w,1,"board",b.id)) return; // refusing offensive actions during grace is also safe
            bool retaliate=Try(w,3,"fire",a.id,(int)Area.Hull); float immunity=a.protection;
            if(!retaliate) { Tick(w,7*30); Setup(Try(w,3,"fire",a.id,(int)Area.Hull),"not a clear lookout shot after grace"); }
            Check(retaliate && immunity==0,$"hostile boarder on #{w.Player(1).aboard}, attacker hull still immune {immunity:F2}s, immediate return fire={retaliate}");
        });
        Test("spotter-cannot-instantly-dock",()=>{
            var w=new World(); var a=w.Launch(1,"Spotter",2); var b=w.Launch(2,"Trader",10); b.p=a.p+a.Right()*70;
            Do(w,1,"room",(int)Room.Lookout); Do(w,1,"spot",b.id); Do(w,1,"room",(int)Room.Helm);
            Setup(b.spot>0,"target was not marked"); bool docked=Try(w,1,"dock");
            Check(!docked && a.combat>0,$"rival marked for {b.spot:F0}s, marking ship lock={a.combat:F1}, docked same tick={docked}");
        });
    }
}
