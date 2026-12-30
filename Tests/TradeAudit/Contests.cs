using Solar;

static partial class Trade {
    static (World w,Ship miner,Ship raider,Deposit node) LiveBattery() {
        var w=new World(); var miner=w.Launch(1,"Miner",10); var raider=w.Launch(2,"Raider",2);
        w.SeedBelt(); var n=w.nodes.First(); miner.p=n.p; raider.p=miner.p-miner.Right()*65;
        Do(w,2,"room",(int)Room.Gun,1);
        for(int i=0;i<3;i++) { Do(w,2,"fire",miner.id,(int)Area.Hull); Tick(w,120); }
        Setup(miner.hull>18 && miner.hull<=42 && miner.mode==Mode.Sailing,"three gun hits must leave a sailing ship one lance from loss");
        Do(w,2,"room",(int)Room.Helm);
        return (w,miner,raider,n);
    }
    static void Contests() {
        Test("incoming-lance-on-extraction-tick",()=>{
            // Measure the real shot's flight first. Keep the firing frame (thus wind) constant;
            // vary the start of extraction by one tick on either side of the impact.
            var probe=LiveBattery(); int duration=probe.node.duration*30;
            Tick(probe.w,duration); Do(probe.w,2,"special",probe.miner.id,(int)Area.Hull);
            int flight=0; while(!probe.miner.Lost() && flight<60) { probe.w.Step(); flight++; }
            Setup(probe.miner.mode==Mode.Split,"lance missed");
            foreach(int lead in new[]{0,1}) {
                var (w,miner,raider,n)=LiveBattery(); Tick(w,flight-lead); Do(w,1,"mine",n.id);
                Tick(w,duration-flight+lead); Do(w,2,"special",miner.id,(int)Area.Hull); Tick(w,flight-1);
                Setup(!miner.Lost() && w.shots.Count==1,"shot did not remain in flight until final tick");
                Check(miner.cargo==(lead==0?0:n.worth),"extraction crossed the wrong tick"); w.Step();
                Setup(miner.mode==Mode.Split,"lance did not split the miner");
                Check(raider.cargo==(105+lead*n.worth)/4 && n.owner==0 && n.progress==0 && (n.cool>0)==(lead==1),
                    $"cut led impact by {lead} tick(s): salvage {raider.cargo}, node cool={n.cool:F2}");
                Console.WriteLine($"  lance flight={flight} ticks, extraction lead={lead}, salvage={raider.cargo}, cooldown={n.cool:F2}s");
            }
        });
        Test("contested-belt",()=>{
            int races=0;
            foreach(int left in Designs) foreach(int right in Designs) foreach(bool reverse in new[]{false,true}) foreach(int crew in new[]{3,12}) {
                var w=new World(); var a=w.Launch(1,"West",left,crew); var b=w.Launch(2,"East",right); w.Populate(false);
                var winner=reverse?b:a; var loser=reverse?a:b;
                int first=w.Captain(winner.id).id,other=w.Captain(loser.id).id;
                for(int j=1;j<crew;j++) Setup(w.Enlist(10+j,"Mate",winner.id)!=null,"missing miner");
                var n=w.nodes[reverse?1:0]; winner.p=n.p; loser.p=n.p+winner.Right()*37;
                Do(w,first,"mine",n.id);
                foreach(var h in w.people.Where(p=>p.ship==winner.id && p.id!=first)) Do(w,h.id,"mine",n.id);
                Check(!Try(w,other,"mine",n.id) && n.owner==winner.id,"rival poached the live claim");
                Tick(w,n.duration*30-1);
                Check(winner.cargo+winner.gold==0 && !Try(w,other,"mine",n.id),"crew stacking accelerated a cut or lost exclusivity");
                w.Step();
                Check(winner.cargo+winner.gold==n.worth && loser.cargo+loser.gold==0 && n.cool>0 && n.owner==0 && w.people.All(p=>p.mine==0 && p.credits==250),
                    $"{left} vs {right}, x{crew}: winner={winner.cargo+winner.gold}, loser={loser.cargo+loser.gold}, expected {n.worth}/0");
                Check(!Try(w,other,"mine",n.id),"cooldown did not block the challenger");
                Tick(w,91*30); Check(Try(w,other,"mine",n.id) && n.owner==loser.id && n.progress==0,"challenger could not claim a replenished node");
                races++;
            }
            Console.WriteLine($"  {races} races: every hull pairing, both arrival orders, 3 or 12 miners");
        });
        Test("interrupted-cut-restarts",()=>{
            foreach(string interruption in new[]{"cancel","leave","distance","speed","station","dead-miner","disable"}) {
                var w=new World(); var a=w.Launch(1,"Miner",10); var b=w.Launch(2,"Rival",5); w.SeedBelt();
                var n=w.nodes.First(); a.p=n.p; b.p=n.p+a.Right()*38;
                int miner=1;
                if(interruption=="leave" || interruption=="dead-miner") miner=w.Enlist(3,"Miner",a.id).id;
                if(interruption=="dead-miner") { Do(w,miner,"room",(int)Room.Deck); Tick(w,27*30); }
                Do(w,miner,"mine",n.id);
                if(interruption=="dead-miner") {
                    for(int j=0;j<299 && w.Player(miner).hp>26*World.Dt;j++) w.Step();
                } else Tick(w,299);
                Setup(n.progress>9 && n.owner==a.id,"no near-complete claim");
                switch(interruption) {
                    case "cancel": Do(w,1,"mine",n.id); break;
                    case "leave": w.Leave(miner); break;
                    case "distance": a.p=n.p-a.Right()*55; break;
                    case "speed": a.v=a.f*11; break;
                    case "station": Do(w,1,"room",(int)Room.Cabin); break;
                    case "dead-miner":
                        Setup(w.Player(miner).hp<=26*World.Dt,"EVA clock misaligned"); break;
                    case "disable": w.Hit(a,Area.Drive,42,b.id); break;
                }
                w.Step();
                if(interruption=="dead-miner") Setup(w.Player(miner).hp==0,"miner survived");
                Check(n.owner==0 && n.progress==0 && n.cool==0 && a.cargo==0 && w.people.All(h=>h.mine==0),
                    $"{interruption}: owner={n.owner}, progress={n.progress:F4}, cool={n.cool:F1}, cargo={a.cargo}");
                Check(Try(w,2,"mine",n.id),interruption+": rival cannot claim"); Tick(w,299);
                Check(b.cargo==0,interruption+": inherited old work"); w.Step(); Check(b.cargo==n.worth,interruption+": rival payout");
            }
        });
        foreach(bool split in new[]{true,false}) Test(split?"split-before-cut":"suffocate-on-final-tick",()=>{
            var w=new World(); var a=w.Launch(1,"Miner",2); var b=w.Launch(2,"Raider",10); w.SeedBelt();
            Sign(w,1); var n=w.nodes[0]; a.p=n.p; b.p=a.p+a.Right()*36;
            Do(w,1,"mine",n.id); Tick(w,n.duration*30-1);
            Setup(n.progress>9 && a.cargo==0 && a.protection==0,"no at-risk ore");
            w.Hit(a,Area.Hull,split?125:4,b.id);
            if(!split) a.air=.01f; // one real leak consumes the last reserve before Extract
            w.Step();
            Setup(a.mode==(split?Mode.Split:Mode.Suffocated),"expected actual ship loss");
            Check(a.cargo==0 && b.cargo==105/4 && n.cool==0 && n.owner==0 && n.progress==0 && w.Player(1).mine==0 && w.Player(1).progress==0,
                $"{a.mode}: cargo {a.cargo}/{b.cargo}, progress {n.progress}, owner {n.owner}");
            Do(w,2,"mine",n.id); Tick(w,6*30); Do(w,1,"relaunch"); var replacement=w.Find(w.Player(1).ship);
            Check(replacement!=a && !replacement.Lost() && replacement.cargo+replacement.gold==0 && w.Player(1).contract==1,"lost contract or restored unmined ore");
            Do(w,1,"dock"); Check(w.Player(1).credits==250 && w.Player(1).contract==1,"loss paid an unfinished contract");
            Tick(w,4*30); Check(b.cargo==105/4+n.worth && n.cool>0,"rival did not need/receive a new full cut");
        });
    }
}
