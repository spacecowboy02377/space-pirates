using System;
using Solar;

static class PrizeFix {
    static void Check(bool condition,string message) {
        if(!condition) throw new InvalidOperationException(message);
    }
    static bool Act(World w,int hand,string command,int n=0,int m=0,int k=0) =>
        w.Act(hand,new Order {op=command,n=n,m=m,k=k});
    static void Do(World w,int hand,string command,int n=0,int m=0,int k=0) =>
        Check(Act(w,hand,command,n,m,k),$"#{hand} denied {command}({n},{m},{k}) at {w.frame}");
    static void Wait(World w,int seconds) {
        for(int i=0;i<30*seconds;i++) w.Step();
    }
    static void BoardingGrace() {
        var w=new World(); var a=w.Launch(1,"Home",2); var b=w.Launch(2,"Rival",5);
        b.p=a.p+a.f*45;
        var mate=w.Enlist(3,"Mate",a.id);
        Do(w,1,"dock"); Do(w,1,"dock");
        Check(!Act(w,mate.id,"board",b.id) && a.protection==6 && a.combat==0,"rejected boarding spent grace");
        w.Hit(b,Area.Drive,42);
        Do(w,mate.id,"board",b.id);
        Check(a.protection==0 && a.combat==32 && b.combat==32,$"officer boarded with {a.protection}s immunity");
    }
    static void DelayedTerms(bool full) {
        var w=new World(); var a=w.Launch(1,"Home",2); var b=w.Launch(2,"Rival",5);
        b.p=a.p+a.f*45;
        if(full) for(int id=3;id<=13;id++) Check(w.Enlist(id,"Crew",b.id)!=null,"could not fill rival");
        w.Hit(b,Area.Drive,42,a.id);
        Do(w,1,"board",b.id); Do(w,1,"room",(int)Room.Cabin); Wait(w,33);
        Do(w,2,"yield");
        Check(a.combat==0,"boarding clock did not expire");
        if(full) Check(!Act(w,1,"accept",b.id) && a.combat==0 && a.claims==0,"over-cap refusal counted as settlement");
        string action=full?"execute":"accept";
        Do(w,1,action,b.id);
        Check(a.combat==32 && !Act(w,1,"dock"),$"{action} lock={a.combat}s, expected 32");
        Wait(w,31); float remaining=a.combat;
        Check(remaining>0 && !Act(w,1,action,b.id) && a.combat==remaining && !Act(w,1,"dock"),"replay changed the lock");
        Wait(w,2); Do(w,1,"dock");
    }
    static void PrizeContract() {
        var w=new World(); var flag=w.Launch(1,"Flag",2); var victim=w.Launch(2,"Rival",5);
        var captain=w.Player(1); var mate=w.Enlist(3,"Boarder",flag.id);
        captain.contract=mate.contract=3;
        victim.p=flag.p+flag.f*45;
        w.Hit(victim,Area.Drive,42,flag.id); Do(w,3,"board",victim.id);
        // Having a party aboard is not a settled capture if the target splits.
        w.Hit(victim,Area.Hull,125,flag.id);
        Check(victim.mode==Mode.Split && flag.claims==1 && flag.cargo==26 && mate.aboard==0,"lost salvage or stranded party");
        Check(captain.progress==0 && mate.progress==0,"salvage counted toward a prize");
        var target=w.Launch(4,"Merchant",10); target.p=flag.p+flag.f*45;
        var captive=w.Player(4); captive.contract=3;
        w.Hit(target,Area.Drive,42,flag.id); Do(w,3,"board",target.id);
        Do(w,4,"yield"); Do(w,1,"accept",target.id);
        Check(captain.progress==1 && mate.progress==1 && captive.progress==0,"wrong crew credited for a capture");
    }
    static Ship Take(World w,Ship flag,int id) {
        var rival=w.Launch(id,"Rival",5,3);
        rival.p=flag.p+flag.f*40+flag.Right()*(id==2?0:32);
        w.Hit(rival,Area.Drive,42,flag.id);
        Do(w,1,"board",rival.id); Do(w,id,"yield"); Do(w,1,"accept",rival.id);
        return rival;
    }
    static void SecondVictory(string outcome) {
        var w=new World(); var flag=w.Launch(1,"Flag",2,3);
        var a=Take(w,flag,2); Do(w,1,"appoint",a.id,2);
        var b=Take(w,flag,3);
        Do(w,2,"break"); w.Player(2).contract=3;
        Check(a.deserter && a.Power()==.8f && w.Count(b.id)==0,"expected deserter and empty prize");
        if(outcome=="empty") {
            w.Hit(b,Area.Hull,125,a.id);
            Check(b.Lost() && a.deserter && a.claims==0 && a.cargo==0,"uncrewed prize restored power or paid");
            return;
        }
        Do(w,1,"appoint",b.id,3); b.cargo=19; b.gold=23;
        w.Hit(b,Area.Drive,42,a.id);
        Do(w,2,"board",b.id); Do(w,2,"room",(int)Room.Cabin); Wait(w,33);
        Do(w,3,"yield");
        Check(a.deserter && a.combat==0 && w.Count(b.id)==3,"yield alone counted as victory");
        Do(w,2,outcome,b.id);
        Check(a.claims==0 && a.cargo==19 && a.gold==23 && w.Player(2).progress==0,"duplicate bounty, contract progress or lost cargo");
        Check(!a.deserter && a.Power()==1 && a.combat==32,$"{outcome} re-crewed hull: power={a.Power()} lock={a.combat}");
    }
    static void Firearms() {
        var w=new World(); var home=w.Launch(1,"Home",2); var away=w.Launch(2,"Rival",5);
        away.p=home.p+home.f*45;
        var officer=w.Enlist(3,"Officer",home.id); var loyal=w.Enlist(4,"Loyal",home.id);
        var guard=w.Enlist(5,"Watch",home.id); var captain=w.Player(1); var raider=w.Player(2);
        Check(guard.rank==0 && officer.rank==1,"crew rank setup");
        Do(w,3,"mutiny"); Do(w,3,"room",(int)Room.Deck); Do(w,5,"room",(int)Room.Lookout);
        Check(!Act(w,5,"strike",3,k:1) && guard.delay==0 && officer.hp==160,"lookout fired on a mutineer");
        Check(!World.Armed(guard,officer) && !World.Armed(guard,raider),"lookout offered a gun against crew or distant rival");
        Check(World.Armed(captain,officer) && World.Armed(officer,captain),"ranked sidearms missing");
        Do(w,3,"strike",1,k:1); Do(w,1,"strike",3,k:1);
        w.Hit(home,Area.Drive,42,away.id); Do(w,2,"board",home.id);
        Do(w,2,"room",(int)Room.Cabin);
        Check(!World.Armed(guard,raider) && !Act(w,5,"strike",2,k:1),"lookout targeted the lower cabin");
        Do(w,2,"room",(int)Room.Deck); Do(w,5,"room",(int)Room.Deck);
        Check(!World.Armed(guard,raider) && !Act(w,5,"strike",2,k:1),"deckhand retained a lookout gun");
        Do(w,5,"room",(int)Room.Lookout);
        Check(World.Armed(guard,raider) && w.Opposed(guard,raider),"missing boarder defence");
        Do(w,5,"strike",2,k:1); Do(w,loyal.id,"room",(int)Room.Deck);
        Check(raider.hp==208 && !Act(w,loyal.id,"strike",captain.id,k:1),"wrong damage or friendly fire");
    }
    static int Main() {
        try {
            BoardingGrace(); Console.WriteLine("PASS officer boarding spends grace only on success");
            DelayedTerms(false); DelayedTerms(true); Console.WriteLine("PASS delayed accept, refused accept, execute, replay and dock");
            PrizeContract(); Console.WriteLine("PASS boarding party aboard a wreck earns salvage, not prize progress");
            SecondVictory("empty"); SecondVictory("accept"); SecondVictory("execute");
            Console.WriteLine("PASS empty prize excluded; re-crewed captures restore power without paying twice");
            Firearms(); Console.WriteLine("PASS ranked sidearms, mutiny and home-deck lookout defence");
            return 0;
        } catch(InvalidOperationException error) {
            Console.WriteLine("FAIL "+error.Message); return 1;
        }
    }
}
