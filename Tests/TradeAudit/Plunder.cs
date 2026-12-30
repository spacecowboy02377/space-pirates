using Solar;

static partial class Trade {
    static void Plunder() {
        foreach(string outcome in new[]{"accept","execute"}) Test("prize-"+outcome+"-banks-once",()=>{
            var w=new World(); var hunter=w.Launch(1,"Hunter",2); var h=w.Player(1);
            Sign(w,3); int initial=h.credits;
            var target=w.Launch(2,"Trader",10); target.p=hunter.p+hunter.f*50;
            target.cargo=91; target.gold=83;
            Check(!Try(w,1,"board",target.id) && !Try(w,1,outcome,target.id),"stole a sailing ship");
            Do(w,1,"special",target.id,(int)Area.Drive); Tick(w,15);
            Setup(target.mode==Mode.Drifting,"lance missed the drive");
            Check(!Try(w,1,outcome,target.id) && target.cargo==91 && target.gold==83,"stole before boarding");
            Do(w,1,"board",target.id);
            Check(!Try(w,1,outcome,target.id) && hunter.cargo==0,"stole before surrender");
            Do(w,2,"yield"); Do(w,1,outcome,target.id);
            int loot=91+83+105+(outcome=="execute"?45:0);
            Check(target.mode==Mode.Prize && target.gold+target.cargo==0 && hunter.gold==83 && hunter.cargo+hunter.gold==loot,
                $"wrong prize transfer: winner {hunter.cargo}+{hunter.gold}, victim {target.cargo}+{target.gold}");
            Check(!Try(w,1,"accept",target.id) && !Try(w,1,"execute",target.id) && h.progress==1 && h.credits==initial && !Try(w,1,"dock"),"replay, premature credit or no combat lock");
            Tick(w,33*30); Do(w,1,"dock");
            int share=outcome=="accept"?(loot+1)/2:loot;
            Check(h.credits==initial+share+175 && h.contract==0 && h.progress==0 && hunter.cargo+hunter.gold==0,
                $"dock paid {h.credits-initial} instead of {share}+175");
            Do(w,1,"dock"); Do(w,1,"dock");
            Check(h.credits==initial+share+175,"redocking repeated the reward");
        });
        Test("steal-actual-ore-not-bank-balance",()=>{
            var w=new World(); var miner=w.Launch(1,"Miner",10); w.SeedBelt(); Sign(w,1);
            var n=w.nodes.First(); miner.p=n.p; Do(w,1,"mine",n.id); Tick(w,n.duration*30);
            Setup(miner.cargo==n.worth && w.Player(1).progress==1,"no unbanked iron");
            var raider=w.Launch(2,"Raider",2); raider.p=miner.p-miner.f*50; raider.f=miner.f;
            Do(w,2,"special",miner.id,(int)Area.Drive); Tick(w,15);
            Setup(miner.mode==Mode.Drifting,"drive not disabled");
            Do(w,2,"board",miner.id); Do(w,1,"yield"); Do(w,2,"execute",miner.id);
            Check(miner.cargo==0 && raider.cargo==n.worth+105+45 && w.Player(1).credits==250 && w.Player(2).credits==250,"pirate transferred wallet funds, duplicated or lost ore");
            Tick(w,10*30); var rescued=w.Find(w.Player(1).ship);
            Check(rescued!=miner && rescued.cargo+rescued.gold==0 && w.Player(1).contract==1,"rescue restored stolen cargo or lost signed contract");
            Do(w,1,"course",-1); Do(w,2,"course",-1); Tick(w,45*30);
            int landed=rescued.cargo+rescued.gold;
            Do(w,1,"dock"); Do(w,2,"dock");
            Check(w.Player(2).credits==250+n.worth+105+45 && landed==0,"pirate failed to bank real stolen cargo or rescue returned the haul");
            Console.WriteLine($"  {n.worth} iron stolen, rescued hold before dock={landed}, pirate wallet={w.Player(2).credits}, rescued miner wallet={w.Player(1).credits}, quest={w.Player(1).contract}");
        });
        Test("split-transfers-quarter-of-each-hold",()=>{
            var w=new World(); var hunter=w.Launch(1,"Hunter",2); var target=w.Launch(2,"Trader",10);
            target.cargo=91; target.gold=83; int balance=w.Player(1).credits;
            w.Hit(target,Area.Hull,150,hunter.id);
            Check(hunter.cargo==(91+105)/4 && hunter.gold==83/4 && target.gold+target.cargo==0 && hunter.claims==1,
                $"wrong salvage: {hunter.cargo}+{hunter.gold}, target {target.cargo}+{target.gold}");
            Check(w.Hit(target,Area.Hull,150,hunter.id)==null && hunter.claims==1 && w.Player(1).credits==balance,"wreck paid twice or bypassed port");
        });
        Test("salvage-is-not-a-prize",()=>{
            var w=new World(); var hunter=w.Launch(1,"Hunter",2); var h=w.Player(1);
            Sign(w,3); int initial=h.credits;
            var target=w.Launch(2,"Trader",10); target.p=hunter.p+hunter.Right()*65;
            Do(w,1,"room",(int)Room.Gun,1);
            int fired=0;
            while(!target.Lost()&&fired<8) {
                Do(w,1,"fire",target.id,(int)Area.Hull); fired++; Tick(w,120);
            }
            Setup(target.mode==Mode.Split && hunter.cargo>0,"no actual split/salvage");
            int salvage=hunter.cargo,progress=h.progress;
            Do(w,1,"room",(int)Room.Helm); Tick(w,33*30); Do(w,1,"dock");
            Check(h.credits==initial+salvage && h.contract==3 && progress==0,
                $"{fired} shots, no boarders, {target.mode}: salvage={salvage}, prize progress={progress}, dock paid {h.credits-initial}, contract={h.contract}");
        });
    }
}
