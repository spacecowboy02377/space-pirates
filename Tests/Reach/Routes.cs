using System;
using System.Linq;
using Solar;
using static System.MathF;

static partial class Reach {
    sealed record Site(int Design, string Name, Area Zone, V At) {
        public bool Shell => Zone <= Area.Keel;
        public Room Exterior => Zone == Area.Keel ? Room.Underbelly : Room.Deck;
        public float Damage => Zone == Area.Drive ? 42 : 17;
        public override string ToString() => $"{Design:00} {Name} {Zone} {Pos(At)}";
    }
    static int humans, watches, seals, restorations, longestWalk;
    static float widestGap;
    static V Feet(Hand p) => new V(p.x,0,p.z);
    static V Service(V hit, Room room) {
        // Inside and underneath use a clamped service point, not the deck winch.
        if (room != Room.Deck) return new V(Math.Clamp(hit.x,-3.6f,3.6f),0,Math.Clamp(hit.z,-15,15));
        float z = Math.Clamp(hit.z,-8.4f,14.8f);
        float margin = 3.35f-Max(0,z-7)*.161f-.27f;
        return new V(Math.Clamp(hit.x,-margin,margin),0,z);
    }
    static void CheckSocket(Site site, Breach b) {
        Need(b != null && b.zone == site.Zone && V.Distance(b.at,site.At) < .0001f,"actual contact not preserved");
        Need(b.open == site.Shell && b.skin == site.Shell && !b.inside,"bad initial wound classification");
        if (site.Exterior != Room.Deck) return;
        var socket = Service(site.At, Room.Deck); socket.y = 2.12f;
        Need(V.Distance(socket,b.outlet) < .0001f,"wrong deck outlet " + Pos(b.outlet));
    }
    static void BuyCrawl(World w, Ship s, Hand h) {
        int wallet = h.credits;
        Act(w,h,"dock"); RoomOrder(w,h,Room.Market);
        Need(!w.Act(h.id,new Order {op="buy",n=0}),"crawlway sold away from vendor");
        for (int i=0; i<4 && World.Vendor(h)!=0; ++i) { Act(w,h,"move",x:-1,z:1); Step(w,12); }
        Act(w,h,"move"); Need(w.Nearby(h,s).type == Touch.Vendor && World.Vendor(h) == 0,"shipwright unreachable");
        Act(w,h,"buy",0);
        Need(s.crawl && h.credits == wallet-World.Prices[0],"crawlway not fitted/charged");
        Act(w,h,"dock"); Until(w,()=>s.protection == 0,190,"undock immunity did not expire");
    }
    static void WalkUse(World w, Ship s, Hand h, Breach b, V site) {
        // Approach via real movement and operate the advertised prompt, not Patch().
        for (int i=0; i<100 && V.Distance(Feet(h),site) >= 1.65f; i++) {
            V d = (site-Feet(h)).Unit(); Act(w,h,"move",x:d.x,z:d.z); w.Step();
        }
        Act(w,h,"move"); var prompt = w.Nearby(h,s);
        Need(prompt.type == Touch.Patch && prompt.slot == b.id && V.Distance(prompt.at,site)<.0001f,"walk-up endpoint mismatch");
        Need(!w.Act(h.id,new Order {op="use",n=(int)Touch.Patch,m=b.id+1}),"stale E target accepted");
        Act(w,h,"use",(int)prompt.type,prompt.slot);
    }
    static Hand Acquire(World w, Ship s, Breach b, Room room, bool bot, bool use) {
        V site = Service(b.at,room); var captain = w.Captain(s.id);
        int start = w.frame;
        if (!bot) {
            RoomOrder(w,captain,room);
            if (use) WalkUse(w,s,captain,b,site);
            else Act(w,captain,"patch",b.id);
        }
        int limit = bot && b.skin && !b.open ? 1060 : 174;
        Until(w,()=>b.worker != 0,limit,$"no {(bot?"bot":"human")} worker in {room}");
        var p = w.Player(b.worker);
        Need(p != null && p.bot == bot && p.job == b.id && p.walk == 0 && p.room == room,"worker/room mismatch");
        Need(b.inside == (room == Room.Cabin) && b.install == w.frame+Place && b.done == 0,"wrong robot phase");
        float gap = V.Distance(Feet(p),site);
        Need(gap<1.1001f,"deployed out of service range");
        Need(p.tank > 0 && p.hp == p.MaxHealth(),"arrived without suit reserve or health");
        widestGap = Max(widestGap,gap);
        if (b.open || !b.skin || !bot) longestWalk = Math.Max(longestWalk,w.frame-start);
        if (bot) watches++; else humans++;
        return p;
    }
    static void Complete(World w, Ship s, Breach b, Room room, bool bot, bool use) {
        bool cabin = room == Room.Cabin, leak = b.open;
        float reserve = s.air, pressure = s.pressure, hull = s.hull;
        int start = w.frame;
        var p = Acquire(w,s,b,room,bot,use);
        V at = Feet(p);
        Step(w,Place-1);
        Need(p.job == b.id && b.worker == p.id && b.done == 0 && b.install == w.frame+1 && V.Distance(at,Feet(p))<.001f,
            "deployment lost, moved or released early");
        w.Step(); int finish = w.frame+Fill;
        Need(p.job == 0 && b.worker == 0 && b.done == finish && p.tank > 0 && p.hp == p.MaxHealth(),"handoff or suit budget failed");
        if (!bot) { Denied(w,p,b); RoomOrder(w,p,Room.Cabin); }
        Step(w,Fill-1);
        Need(w.holes.Contains(b) && b.done == finish && b.open == leak && s.hull == hull,"robot finished too soon or restarted");
        w.Step();
        Need(!b.open && b.done == 0 && b.install == 0 && w.Leaks(s) == 0 && !s.Lost(),"repair did not finish on schedule");
        Need(p.hp == p.MaxHealth() && p.tank == p.TankSize(),"worker did not return safely");
        if (leak) {
            float seconds = (w.frame-start)*World.Dt;
            Need(Abs(s.air-(reserve-.83f*seconds)) < .01f && Abs(s.pressure-Max(0,pressure-1.55f*seconds)) < .01f,
                "unexpected pressure or reserve gas drain");
        } else Need(s.air == reserve && s.pressure >= pressure,"sealed plate or machinery spent gas");
        if (cabin) {
            seals++;
            Need(w.holes.Contains(b) && b.skin && b.inside && s.hull == hull && w.Loss(s,b.zone) == b.loss,"cabin repaired the outer skin");
            var gas = s.air; var low = s.pressure; w.Step();
            Need(s.air == gas && s.pressure > low,"compressor failed or created reserve");
        } else {
            restorations++;
            Need(!w.holes.Any() && s.hull == 100 && s.mode == Mode.Sailing && w.Rigging(s) == 1 && w.Loss(s,b.zone)==0,
                "exterior did not fully restore ship");
        }
    }
    static void Route(Site site, bool bot, bool crawl=false, bool direct=false, bool use=false) {
        var w = new World(); var s = w.Launch(1,"Reach",site.Design,3); var h = w.Player(1);
        w.Populate(false);
        if (!bot) Act(w,h,"assist");
        if (crawl) BuyCrawl(w,s,h);
        var b = w.Hit(s,site.Zone,site.Damage,contact:site.At);
        CheckSocket(site,b);
        Need(s.hull == (site.Shell ? 100-site.Damage : 100) && w.Leaks(s) == (site.Shell?1:0),"leak or plate accounting");
        Need((site.Zone == Area.Drive) == (s.mode == Mode.Drifting),"drive disable mismatch");
        Need((site.Zone >= Area.ForeSail) == (w.Rigging(s) < 1),"rigging loss mismatch");
        bool inside = site.Shell && (site.Zone != Area.Keel || crawl);
        if (!bot) {
            Denied(w,h,b); // helm
            RoomOrder(w,h,site.Exterior == Room.Deck ? Room.Underbelly : Room.Deck); Denied(w,h,b);
            if (!inside) { RoomOrder(w,h,Room.Cabin); Denied(w,h,b); }
        }
        if (inside && !direct) {
            Complete(w,s,b,Room.Cabin,bot,use);
            if (!bot) Denied(w,h,b); // even a fitted crawlway cannot plate it
        }
        Complete(w,s,b,site.Exterior,bot,use);
        float gas = s.air;
        if (s.pressure < 100) Step(w,240);
        Need(s.pressure == 100 && s.air == gas && w.people.All(q=>q.job == 0 && q.walk == 0),"pressure or crew did not recover");
    }
    static void Matrix(Site site, bool walkUp) {
        try {
            Route(site,false,use:walkUp); Route(site,true);
            if (site.Zone == Area.Keel) {
                Route(site,false,crawl:true,use:walkUp); Route(site,true,crawl:true);
            } else if (site.Shell) Route(site,false,direct:true);
        } catch (Exception e) { throw new Exception(site.ToString(),e); }
    }
}
