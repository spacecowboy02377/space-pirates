using Solar;
using static Supply;

sealed partial class Voyage {
    public void Retreat(bool localChallenger) {
        var runner=localChallenger?Raiders:Miners;
        var challenger=localChallenger?Miners:Raiders;
        var captain=runner[0];var other=challenger[0];var cutter=runner[2];
        int[] haul={2,1,2},chase={1,3,2};
        Start(localChallenger?chase:haul,localChallenger?haul:chase);
        var gold=Node(20);var seam=Node(10);
        Plot(captain,gold);Arrive(gold,captain);Cut(runner[1],gold,185);
        Plot(captain,seam);Plot(other,seam);Arrive(seam,captain,other);
        cutter.Lock(seam.id);cutter.Press("mine");Tick(165);
        other.Lock(captain.S.id);other.Press("primary");
        var victim=W.Find(captain.S.id);
        Until(()=>W.shots.Count==0,30,"lance did not impact");Sync();
        Need(victim.hull<100&&victim.mode==Mode.Sailing&&seam.owner==victim.id&&seam.progress>5,"lance did not contest an actual cut");
        var bystander=challenger[2];
        foreach(var p in new[]{other,bystander}) {p.Lock(seam.id);p.Press("mine",Claimed);}
        int denied=W.frame,notice=other.G.NoticeId;
        const string unrelated="Only the captain can dock";
        bystander.Press("dock",unrelated);
        captain.Press("home");
        Until(()=>seam.owner==0,100,"retreat did not release the partial cut");Sync();
        Need(seam.progress==0&&seam.cool==0&&cutter.H.mine==0&&victim.cargo==0&&victim.gold==185&&runner[1].H.progress==0,"retreat stole or paid an unfinished cut");
        Need(other.Panel(6).items.Any(r=>r.key=="mine"),"Trade did not restore mining");
        int start=W.frame;other.Press("mine");
        if(!other.G.Hosting)Need(other.G.Notice==Claimed&&other.H.mine==0,"guest predicted retry success before authority");
        Need(seam.owner==other.S.id&&seam.progress==0,"challenger inherited work");Sync();
        var view=other.UI.View();
        Need(view.activity=="Extract iron"&&view.details=="Our crew cutting"&&other.H.mine==seam.id&&other.H.ship==seam.owner&&view.fraction>0,"retry did not extract");
        Need(W.frame-denied<90&&bystander.H.mine==0&&bystander.G.Notice==unrelated,"unrelated refusal lost, or retry was too late");
        bool cleared=other.G.Notice==""&&other.G.NoticeId>notice;
        Console.WriteLine($"  {other.Tag} refusal f{denied}; {view.activity}, {view.details} at f{W.frame}; notice '{other.G.Notice}', signal {notice}->{other.G.NoticeId}");
        Tick(start+299-W.frame);
        Need(other.S.cargo==0&&seam.owner==other.S.id&&seam.cool==0,"inherited partial cut");Tick(1);
        Need(other.S.cargo==84&&other.S.gold==0&&seam.cool==90&&seam.owner==0,"wrong challenger haul");
        Work(runner,0,1);Work(challenger,1,0);
        foreach(var p in runner)p.Require(8,"Mined: Iron 0 · Gold 185 cr","Crew claims 0 · Salvage 0");
        foreach(var p in challenger)p.Require(8,"Mined: Iron 84 · Gold 0 cr","Crew claims 0 · Salvage 0");
        ReturnLocked(captain,denied);Sale(captain,runner,0,185,captain,cutter);Redock(captain);
        other.Press("home");var ship=W.Find(other.S.id);
        Until(()=>ship.nav==0&&V.Distance(ship.p,Orbit.Port())<=99&&ship.combat==0,600,"challenger did not return");Sync();
        Sale(other,challenger,84,0,other);Redock(other);Finish(269,3);
        Need(cleared,"successful retry still reports a rival claim while the new cutter is working");
    }
}
