using System;
using System.Linq;
using Solar;

sealed partial class Battle {
    void Dense() {
        foreach(var p in red.Concat(blue))Board(p,G);
        Do(blue[1],"room",(int)Room.Cabin);
        Do(red[1],"strike",blue[1].Id,k:1,deny:true);
        Do(red[1],"room",(int)Room.Cabin); Do(red[1],"strike",blue[1].Id,k:1);
        Check(H(blue[1]).hp<H(blue[1]).MaxHealth(),"no cabin hit");
        Tick(); Withdraw(blue[1],B); Board(blue[1],G);
        Check(W.people.Count(p=>p.aboard==G.id)==19,"not all invaders on deck");
        Do(host,"yield"); Tick();
        Do(blue[0],"strike",red[0].Id,k:1,deny:true);
        Do(blue[0],"accept",G.id,deny:true); // too many humans, terms must stay live
        Check(B.claims==0 && G.mode==Mode.Surrendered && W.people.Count(p=>p.aboard==G.id)==19,"refused transfer mutated boarding");
        Do(red[0],"accept",G.id);
        Do(blue[0],"execute",G.id,deny:true); // same frame, stale offer
        Check(R.claims==1 && B.claims==0 && G.grantor==R.id && G.mode==Mode.Prize && W.Count(R.id)==12,"wrong settlement");
        foreach(var p in red.Concat(grey))Home(p,R);
        foreach(var p in blue)Home(p,B);
        Do(red[0],"appoint",G.id,blue[0].Id,deny:true);
        Do(red[0],"appoint",G.id,host.Id); Home(host,G);
        Do(host,"brake",deny:true); Do(blue[0],"brake");
        Do(red[0],"command",G.id,0); Do(host,"brake"); Tick();
        Check(peers.Values.All(p=>p.Self.ship==H(p).ship&&p.Self.aboard==0&&p.Self.rank==H(p).rank),"client transfer mismatch");
    }
    void FullDeck() {
        foreach(var p in red.Concat(blue))Board(p,G);
        Check(host.Connections==31 && W.people.Count(p=>p.aboard==G.id)==24,"need 32 active players");
        Do(host,"yield"); Tick();
        foreach(var p in new[]{red[0],blue[0]}) {
            var ui=new Instruments(p); ui.Press("terms"); var choices=ui.View().items;
            Check(choices.Any(x=>x.key=="execute")&&!choices.Any(x=>x.key=="accept"),"wrong over-cap choice");
        }
        foreach(var p in red.Concat(blue)) { Withdraw(p,W.Find(H(p).ship)); Board(p,G); }
        Do(blue[0],"execute",G.id); Do(red[0],"execute",G.id,deny:true);
        foreach(var p in blue)Home(p,B);
        foreach(var p in red)Home(p,R);
        Check(B.claims==1 && R.claims==0 && grey.All(p=>H(p).exiled && H(p).hp==0),"wrong bounty or defeated crew");
        Do(blue[0],"appoint",G.id,blue[1].Id); Tick(246);
        var rescue=host.Vessel;
        Check(rescue!=G && rescue!=R && rescue!=B && W.Captain(rescue.id)==host.Self,"wrong rescue ship or captain");
        foreach(var p in grey)Home(p,rescue);
        Home(blue[1],G); Do(host,"brake"); Do(red[0],"brake");
    }
    void Succession() {
        foreach(var p in red.Concat(blue))Board(p,G);
        Do(host,"yield"); Tick();
        var prior=blue[0]; int peer=peers.Single(pair=>pair.Value==prior).Key;
        host.Disconnect(peer); Tick();
        Home(blue[1],B);
        Check(W.Captain(B.id)==H(blue[1]) && H(blue[2]).aboard==G.id && G.mode==Mode.Surrendered,"wrong boarding succession");
        var resumed=Join(resume:prior.Resume);
        Check(resumed.Id==prior.Id && H(resumed).rank==1,"returning captain stole back helm");
        Do(resumed,"accept",G.id,deny:true); Do(blue[1],"accept",G.id);
        foreach(var p in red)Home(p,R);
        Home(resumed,B); Do(blue[1],"brake");
    }
    void OutOfRange() {
        Board(blue[1],G); Board(blue[2],G); Board(red[1],G);
        Do(blue[0],"course",W.nodes[9].id); Do(host,"yield"); Tick(180);
        Check(V.Distance(B.p,G.p)>64 && G.mode==Mode.Surrendered,"did not separate while red held terms");
        Do(blue[0],"execute",G.id,deny:true); Withdraw(blue[1],B);
        Withdraw(red[1],R); Tick(); Home(blue[2],B);
        Check(G.mode==Mode.Drifting && G.termsUntil==0,"out-of-range party pinned surrender");
    }
    void Crossfire() {
        foreach(var p in red.Concat(blue))Board(p,G);
        Down(red[0],blue[0]);
        Check(B.mode==Mode.Sailing&&R.mode==Mode.Sailing&&G.mode==Mode.Drifting,"away death surrendered wrong ship");
        Down(blue[1],host);
        Check(G.mode==Mode.Surrendered && B.mode==Mode.Sailing,"defending captain death did not strike grey colours");
        Do(blue[0],"accept",G.id,deny:true); Do(red[0],"accept",G.id);
        foreach(var p in blue.Skip(1))Home(p,B);
        Tick(360); Home(blue[0],B); Do(blue[0],"brake");
    }
    void Withdrawals() {
        Board(red[1],G); Board(blue[1],G); Do(blue[1],"room",(int)Room.Cabin);
        Do(host,"yield"); Tick(); Withdraw(red[1],R); Tick();
        Check(G.mode==Mode.Surrendered,"first withdrawal cancelled other side's terms");
        Do(red[0],"execute",G.id,deny:true);
        Withdraw(blue[1],B); Tick();
        Check(G.mode==Mode.Drifting && G.termsUntil==0,"deserted terms stuck");
        Do(blue[0],"accept",G.id,deny:true); Repair(); Do(host,"brake");
    }
    void Deadline() {
        Board(blue[0],G); Do(blue[0],"room",(int)Room.Cabin); Do(host,"yield");
        Tick(300); Board(red[1],G); Do(red[1],"room",(int)Room.Cabin);
        Tick(599);
        Check(G.mode==Mode.Surrendered && H(blue[0]).aboard==G.id && H(red[1]).aboard==G.id,"terms ended early");
        Tick(1); Home(blue[0],B); Home(red[1],R);
        Check(G.mode==Mode.Drifting && G.termsUntil==0,"late boarder extended deadline");
        Do(blue[0],"brake");
    }
    void Mutiny() {
        Do(red[1],"mutiny"); foreach(var p in red.Concat(blue))Board(p,G);
        Down(red[1],red[0]); Home(red[1],R);
        Check(W.Captain(R.id)==H(red[1])&&G.mode==Mode.Drifting&&B.mode==Mode.Sailing,"mutiny changed wrong captain/flag");
        Do(host,"yield"); Do(red[1],"accept",G.id); // third red still physically aboard
        foreach(var p in blue)Home(p,B);
        Tick(345); Home(red[0],R); Do(red[0],"brake",deny:true); Do(red[1],"brake");
    }
    void HomeLoss() {
        foreach(var p in blue.Concat(red))Board(p,G);
        for(int i=0;i<4;i++) {
            Do(grey[i+1],"room",(int)Room.Gun,i*2);
            Do(grey[i+1],"fire",B.id,(int)Area.Hull,1);
        }
        Tick(30);
        Check(B.Lost() && G.mode==Mode.Drifting && red.All(p=>H(p).aboard==G.id),$"wrong home lost ({B.mode}, hull={B.hull})");
        foreach(var p in blue)Home(p,B);
        Do(blue[1],"relaunch",deny:true); Do(host,"yield"); Do(red[0],"accept",G.id);
        Tick(153); Do(blue[1],"relaunch"); Tick();
        var next=blue[0].Vessel;
        Check(next.id!=B.id && !next.Lost() && next.mode==Mode.Sailing,"no new hull");
        foreach(var p in blue)Home(p,next); Do(blue[0],"brake");
    }
    void Counterboard() {
        foreach(var p in red.Concat(blue)) {Board(p,G);Do(p,"room",(int)Room.Cabin);}
        Repair(); Do(host,"special",B.id,(int)Area.Drive); Tick(15);
        Check(W.CanBoard(G,B),$"countershot: {B.mode}, hull={B.hull}, drive={W.Loss(B,Area.Drive)}");
        Board(grey[1],B); Do(blue[0],"yield"); Tick();
        Withdraw(blue[1],B); // away sailor's own captain has just surrendered
        Do(host,"accept",B.id); foreach(var p in blue)Home(p,G);
        Home(grey[1],G); Check(red.All(p=>H(p).aboard==G.id),"capture pulled uninvolved boarders");
        Do(host,"appoint",B.id,blue[0].Id); Home(blue[0],B);
        Do(red[0],"room",(int)Room.Deck); Down(red[0],host);
        Do(red[0],"accept",G.id);
        Check(B.leader==R.id && G.grantor==R.id && R.leader==0,"captured fleet not transferred");
        Do(host,"command",B.id,0,deny:true); Do(red[0],"command",B.id,0); Do(blue[0],"brake");
        foreach(var p in grey.Concat(blue.Skip(1)))Home(p,R);
    }
    void Docking() {
        Board(blue[1],G); Board(red[1],G);
        foreach(var p in new[]{blue[1],red[1]})Do(p,"room",(int)Room.Cabin);
        Do(blue[0],"course",-1); Repair(); Tick(390);
        int frame=W.frame;
        const string repel="Repel the boarders before docking";
        void Blocked(GameSession captain,Ship ship,string reason) {
            Check(World.Helm(H(captain),ship) && H(captain).aboard==0 && ship.combat==0 && V.Distance(ship.p,Orbit.Port())<=99,
                  $"#{ship.id} not otherwise dockable: {ship.mode}, lock={ship.combat}, range={V.Distance(ship.p,Orbit.Port())}");
            Do(captain,"dock",deny:true);
            Check(!ship.docked && captain.Notice==reason,$"#{ship.id} expected '{reason}', got '{captain.Notice}', docked={ship.docked}");
        }
        Check(new[]{blue[1],red[1]}.All(p=>H(p).aboard==G.id && H(p).room==Room.Cabin),"need both parties below decks");
        Blocked(host,G,repel);
        Blocked(blue[0],B,"Recall your away team before docking");
        int awayNotice=blue[0].NoticeId;

        // No tick between releases: Blue can dock with Red still aboard Grey, Grey cannot.
        Withdraw(blue[1],B); Do(blue[0],"dock");
        Check(B.docked && H(red[1]).aboard==G.id && W.people.Count(p=>p.aboard==G.id)==1,"Blue return did not release only Blue");
        Blocked(host,G,repel);
        int repelNotice=host.NoticeId;
        Withdraw(red[1],R); Do(host,"dock");
        Check(W.frame==frame && B.docked && G.docked && !R.docked,"wrong dock state on the frame of the last return");
        Check(host.NoticeId>repelNotice && host.Notice=="","host retry did not clear the boarding refusal");
        Tick(); // The peer learns of successful service from the next snapshot.
        Check(blue[0].Vessel.docked && blue[0].NoticeId>awayNotice && blue[0].Notice=="","Blue did not confirm docking and clear the away-team refusal");
    }
    static int Main(string[] args) {
        (string name,Action run)[] tests={
            (nameof(Allegiance),()=>new Battle().Allegiance("accept")),("BountyAllegiance",()=>new Battle().Allegiance("execute")),
            (nameof(FullDeck),()=>new Battle(12,12,8).FullDeck()),(nameof(Succession),()=>new Battle().Succession()),
            (nameof(OutOfRange),()=>new Battle().OutOfRange()),
            (nameof(Dense),()=>new Battle(7,12,5).Dense()),(nameof(Crossfire),()=>new Battle().Crossfire()),
            (nameof(Withdrawals),()=>new Battle().Withdrawals()),(nameof(Deadline),()=>new Battle().Deadline()),
            (nameof(Mutiny),()=>new Battle().Mutiny()),(nameof(HomeLoss),()=>new Battle(g:5).HomeLoss()),
            (nameof(Counterboard),()=>new Battle().Counterboard()),(nameof(Docking),()=>new Battle().Docking())
        };
        int fail=0,count=0;
        foreach(var test in tests.Where(t=>args.Length==0||args.Contains(t.name))){
            count++;
            try{test.run();Console.WriteLine("PASS "+test.name);}
            catch(Exception e){fail++;Console.WriteLine("FAIL "+test.name+": "+e.Message);}
        }
        Console.WriteLine($"{count-fail}/{count} passed");
        return count==0 || args.Except(tests.Select(t=>t.name)).Any()?2:fail==0?0:1;
    }
}
