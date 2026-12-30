using Solar;

static partial class SeaDelay {
    // Sweep rapid 4 -> Space on a captain's client: either a conditional cannon or no shot.
    // If the pending post has already been published, the press naturally uses its new stamp.
    sealed record Gesture(int gap,bool published,int roomAge,int fireAge,bool refused,string notice,
                          int response,int early,int postAfterPress,int retryAge,int retryOnUpdateAge,string afterRetry);
    static Gesture Chord(Sea sea, int phase, int gap){
        var p=sea.Request(0,"Quick");
        sea.Wait(()=>p.View!=null,"quick join");
        p.Log();
        sea.To(3*(600+phase));int start=sea.Now;
        p.Press("gun");
        Need(p.View.primary=="Cannon" && p.View.readiness=="Pending" && p.Game.Self.room==Room.Helm,"no post preview");
        if(gap<0)sea.Wait(()=>p.View.roomName=="Starboard 1" && p.View.readiness=="Ready","fresh station cue");
        else sea.To(start+3*gap);
        bool published=p.Game.Self.room==Room.Gun;
        int press=sea.Now;p.Press("primary");
        Need(p.Score(0,0),"premature credit");
        int post=published?-1:0, ready=-1;
        void Sample(){
            if(post==0 && p.Game.Self.room==Room.Gun)post=sea.Now;
            if(ready<0 && p.View.readiness=="Ready" && p.Denied==0 && !p.Score(1,0))ready=sea.Now;
        }
        sea.Wait(()=>p.Score(1,0) || p.Denied>0,"conditional shot or refusal",sample:Sample);
        int response=sea.Now-press;
        var mount=p.Orders.Single(x=>x.Order.op=="room");var fire=p.Orders.Single(x=>x.Order.op=="fire");
        Need(p.Orders.Count==2 && mount.Order.at.room==Room.Helm && mount.Order.n==(int)Room.Gun && mount.Order.m==1 &&
             fire.Order.at.room==Room.Gun && fire.Order.at.slot==1 && fire.Order.at.revision==mount.Order.at.revision+1 &&
             fire.Order.n==sea.Host.Vessel.id && fire.Order.k==0 && fire.Order.m==1,"wrong post, revision or target");
        Need(published || mount.Order.at.frame==fire.Order.at.frame,"renewed conditional stamp");
        bool refused=p.Denied>0;string notice=p.Game.Notice;
        Need(mount.Age<=StationCheck.MaxAge && p.Actor.room==Room.Gun && p.Actor.slot==1 && (refused==(fire.Age>StationCheck.MaxAge)),"unexpected guard disposition");
        var answer=sea.Now;
        sea.To(answer+3*500);
        Need(p.Ship.special==0 && sea.W.events.All(e=>e.kind!="laser") && p.Score(refused?0:1,0) && p.Ship.ammo==(refused?70:69),"helm fallback, hidden debit or replay");
        Need(sea.W.events.Count(e=>e.who==p.Game.Id && e.kind=="cannon")== (refused?0:1),"missing or duplicate cannon");
        int retryAge=-1, retryOnUpdateAge=-1;
        if(refused){
            Need(p.View.readiness=="Ready" && p.Ship.postReady.All(t=>t==0),"denial blocked rearm");
            p.Press("primary");
            sea.Wait(()=>p.Score(1,0) || p.Denied>1,"intentional retry");
            retryAge=p.Orders.Last().Age;
            if(p.Denied>1){
                Need(retryAge>StationCheck.MaxAge && p.Ship.ammo==70,"retry refused for other reason");
                int stale=p.LastFrame;
                sea.Wait(()=>p.LastFrame>stale,"next published post");
                p.Press("primary");
                sea.Wait(()=>p.Score(1,0),"fresh-frame retry");
                retryOnUpdateAge=p.Orders.Last().Age;
            }
            Need(p.Ship.ammo==69 && p.Denied==(retryOnUpdateAge<0?1:2),"retry credit or debit wrong");
        }
        return new Gesture(gap,published,mount.Age,fire.Age,refused,notice,response,ready<0?0:answer-ready,
                           post>0?post-press:-1,retryAge,retryOnUpdateAge,p.Game.Notice);
    }
}
