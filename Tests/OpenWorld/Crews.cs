using System;
using System.Linq;
using Solar;

sealed partial class Voyage
{
    // Run the real join protocol. Only the handshake needs a client-side snapshot here;
    // do not retain the stream of 10 Hz frames for a discarded/observer client.
    int nextPeer=100;
    int Join(int join, int design=5, int crew=4)
    {
        int peer=++nextPeer;
        var client = new GameSession();
        var request = new Passage { name="Peer"+peer, join=join, design=design, crew=crew };
        game.Send=(to,b)=>{ if (to==peer) client.Receive(0,b); };
        client.Send=(_,b)=>game.Receive(peer,b);
        client.Request(request);
        game.Send=(_,__)=>{};
        Emit(peer,"join",Codec.Print(request),client.Id!=0);
        Require(client.Id==0 ? client.Notice.Length>0 : client.Self!=null && client.State.frame==W.frame, "bad join handshake");
        return client.Id;
    }
    void Leave(int peer)
    {
        game.Disconnect(peer);
        Emit(peer,"leave","{}");
    }
    void Duel(int captain, string outcome)
    {
        var enemy=W.Player(captain);
        var t=W.Find(enemy.ship);
        int old=W.ships.Count;
        Require(t!=null && !t.Lost() && enemy.rank==2 && !enemy.exiled, "no human opponent");
        Do("course",t.id);
        Until(()=>V.Distance(S.p,t.p)<135 && S.special==0 && World.Enemy(S,t), 90, "lance range");
        for (int shot=0; shot<6 && !t.Lost(); shot++)
        {
            if (outcome!="split" && t.mode==Mode.Drifting) break;
            Until(()=>S.special==0 || t.Lost(), 20, "lance reload");
            if (t.Lost()) break;
            Do("special",t.id,(int)Area.Hull,4);
            Advance(Hz);
        }
        if (outcome=="split")
        {
            Require(t.Lost(), "no human loss");
            Until(()=>t.wreck<=25, 6, "relaunch grace");
            Do("relaunch",id:captain);
            Require(enemy.ship!=t.id && W.ships.Count==old && W.Find(enemy.ship).mode==Mode.Sailing, "broken relaunch");
        }
        else
        {
            Require(t.mode==Mode.Drifting, $"{t.id} not drifting: {t.mode} {t.hull} hull");
            Until(()=>W.CanBoard(S,t), 15, "boarding range");
            Do("board",t.id);
            Advance(12);
            Do("yield",id:captain);
            Advance(12);
            Do(outcome,t.id);
            if (outcome=="execute")
            {
                Until(()=>!enemy.exiled, 10, "rescue");
                Require(enemy.rank==2 && enemy.ship!=t.id && W.ships.Count==Math.Min(12,old+1), "broken rescue");
            }
            else Require(enemy.ship==S.id && enemy.rank<2,"failed to merge crews");
        }
        Log($"human #{captain} {outcome} hull {t.id} -> {enemy.ship}; hulls={W.ships.Count} prizes={W.ships.Count(a=>a.mode==Mode.Prize)} rivals={RivalCount}");
    }
    void Cap()
    {
        TakeRaiders();
        Home();
        Factor();
        Do("quest",3);
        Do("dock");
        int other=Join(0);
        Require(other>0, "first rival join");
        int peer=nextPeer;
        Duel(other,"split");
        Duel(other,"split");
        for (int round=0; round<8; round++) Duel(other,"execute");
        Duel(other,"accept");
        Require(W.ships.Count==12 && W.ships.Count(t=>t.mode==Mode.Prize)==11, "failed to fill world");
        Home();
        Check(H.contract==0 && H.progress==0, "Fresh human prizes settle", $"wallet={H.credits}, claims={S.claims}");
        Leave(peer);
        Advance(Hz*95);
        bool own=Join(0)>0;
        Log($"after 95s: fresh captain launch={own}, online={game.Connections+1}");
        EmptyContract(7200);
        int launch=Join(0);
        int crew=Join(-1);
        Check(launch>0,"Fresh captain can launch after raids",$"hulls={W.ships.Count}, 11 empty prizes, own helm={launch>0}, host crew={crew>0}");
        for (int i=0; i<10; i++) Require(Join(-1)>0, "crew fill failed");
        bool ownAtFull=Join(0)>0;
        int host=Join(-1);
        int any=W.ships.Where(t=>t.mode==Mode.Prize).Count(t=>Join(t.id)>0);
        Check(ownAtFull || host>0 || any>0,"Late join route at crew limit", $"own helm accepted={ownAtFull}, host crew accepted={host>0}, prizes accepted={any}, connections={game.Connections}");
        Do("dock");
        var prize=W.ships.First(t=>t.mode==Mode.Prize);
        Do("appoint",prize.id,crew);
        Do("command",prize.id,0);
        Check(Join(-1)>0, "Human appointment restores a berth", $"new captain={crew}, ally={prize.Faction()==S.id}");
        Home(crew);
        Do("dock",id:crew);
        // Earlier accepted joins and new patrols survive into this phase. Require
        // exactly the former ally to be added, not one opponent in the world.
        int[] Rivals()=>W.ships.Where(t=>t.Faction()!=S.Faction()&&!t.Lost()&&!t.docked)
                             .Select(t=>t.id).OrderBy(id=>id).ToArray();
        var prior=Rivals();
        Require(prize==Vessel(crew)&&prize.Faction()==S.Faction()&&!prior.Contains(prize.id),
                "named prize not allied immediately before desertion");
        Do("break",id:crew);
        var after=Rivals();
        var helm=new Instruments(game);
        helm.Press("tab:1");
        bool visible=helm.View().items.Any(row=>row.key=="target:"+prize.id);
        bool canCycle=false;
        for(int n=0;n<after.Length;n++){helm.Press("next");if(helm.View().locked==prize.id)canCycle=true;}
        Check(RivalCount==prior.Length+1&&after.SequenceEqual(prior.Append(prize.id).OrderBy(id=>id))&&
              prize==Vessel(crew)&&prize.deserter&&visible&&canCycle,
              "Human desertion restores a visible opponent",
              $"opponents={prior.Length}->{after.Length}, hull={prize.id}, chart={visible}, cycle={canCycle}");
        Duel(crew,"execute");
        Log($"retook the deserter's previously claimed ship: contract={H.contract}, progress={H.progress}");
        Duel(crew,"execute");
        int progress=H.progress;
        Home();
        Check(progress>0 && H.contract==0, "Fresh rescue hull can clear the blocked contract with player help", $"progress before dock={progress}, contract after={H.contract}");
        Finish();
    }
}
