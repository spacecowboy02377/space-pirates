using System;
using Solar;

static class FirstWatchChecks {
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    sealed class Voyage {
        public readonly GameSession game=new GameSession();
        public readonly Instruments ui;
        public readonly FirstWatch mentor=new FirstWatch();
        public World W=>game.State;
        public Ship S=>game.Vessel;
        public Hand H=>game.Self;
        public Voyage(int design=2,bool raid=false,Ledger saved=null){
            game.Begin(new Passage{design=design,crew=4,name="Wake",raid=raid},saved);
            ui=new Instruments(game);
        }
        public string See(params string[] words){
            Readout r=ui.View();
            string cue=mentor.Hint(W,S,H,r);
            Check(cue!=null&&cue.Length<=68&&!cue.Contains('\n'),"Invalid HUD line: "+cue);
            foreach(string word in words){
                bool match=word.EndsWith(" ")?cue.StartsWith(word,StringComparison.Ordinal):cue.Contains(word,StringComparison.OrdinalIgnoreCase);
                Check(match,$"Expected {word} in '{cue}' at {W.frame}");
            }
            return cue;
        }
        public void Until(Func<bool> done,int ticks=1200){
            while(!done()&&ticks-->0)game.Tick();
            if(!done())throw new Exception("No transition: "+See());
        }
        public void Walk(float x,float z,int ticks){
            Check(game.Input(new Order{op="move",x=x,z=z}),"Walk accepted");
            for(int i=0;i<ticks;i++)game.Tick();
        }
    }
    static Voyage Sign(int design){
        var v=new Voyage(design);
        v.See("O ","dock");v.ui.Press("dock");
        v.See("G ","market");v.ui.Press("market");
        v.See("W ","factor");v.ui.Press("quest:1");
        Check(v.H.contract==0,"Remote contract refused");
        v.See("W ");v.Walk(0,1,12);
        v.See("D ");v.Walk(1,0,12);v.Walk(1,0,12);
        Check(World.Vendor(v.H)==2,"Walked to factor");
        v.ui.Press("tab:6");v.See("E ","Trade");v.ui.Press("use");
        v.See("Iron run");v.ui.Press("quest:1");
        Check(v.H.contract==1&&v.H.progress==0,"Actual pending iron run");
        v.See("O ","cast off");
        return v;
    }
    static void Shipment(int design){
        var v=Sign(design);int balance=v.H.credits;
        v.ui.Press("dock");
        v.ui.Press("target:-1");v.See("N ","iron");v.ui.Press("ore");
        var node=v.W.nodes.Find(n=>n.id==v.ui.Target);
        Check(node!=null&&!node.gold,"Nearest is iron");
        v.See("Enter","iron");v.ui.Press("course");
        v.See("pilot","54");v.Until(()=>v.S.nav==0&&v.S.v.Length()<=8);
        v.See("M ","mine");v.ui.Press("mine");
        Check(v.H.mine==node.id,"Miner started");
        v.See("cancel");v.ui.Press("mine");v.game.Tick();
        Check(v.H.progress==0,"Interruption is not completion");
        v.See("M ","mine");v.ui.Press("mine");
        v.Until(()=>v.H.mine==0);Check(v.H.progress==1&&v.S.cargo==node.worth,"Actual extraction");
        v.See("P ","Anchorage");v.ui.Press("home");
        v.See("pilot","99");v.Until(()=>v.S.nav==0);
        v.See("O ","dock");v.ui.Press("dock");
        Check(v.S.docked&&v.H.credits==balance+node.worth+175&&v.H.contract==0,"Dock settled cargo and contract");
        v.See("Iron run","paid");v.ui.Press("dock");
        Check(v.See()=="","First run ends without a loop");
        v.mentor.Reset();v.See("O ","dock");
        Console.WriteLine($"PASS {v.S.name}: factor, pilot, interrupted cut, iron run, paid {v.H.credits-balance} cr");
    }
    static void Recovery(){
        var v=new Voyage(saved:new Ledger{design=2,contract=1,credits=710});
        v.See("Enter");
        v.ui.Press("assist"); // Stay on manual repairs, instead of racing the watch.
        v.W.Hit(v.S,Area.Hull,10);
        Check(v.See()=="","Leave leak warning to Instruments");
        v.ui.Press("repair");Check(v.H.walk!=0,"Approaching breach");
        Check(v.See()=="","Do not interrupt walk");
        v.Until(()=>v.H.job!=0);Check(v.See()=="","Do not interrupt deployment");
        v.Until(()=>v.W.Leaks(v.S)==0);v.See("1 ","helm");v.ui.Press("helm");
        v.See("Enter");
        var drive=v.W.Hit(v.S,Area.Drive,42);Check(v.See()=="","No course while disabled");
        v.ui.Press("repair:"+drive.id);v.Until(()=>v.S.mode==Mode.Sailing);
        Check(v.H.Outside()&&v.See()=="","Leave suit warning alone");
        v.ui.Press("cabin");v.See("1 ");v.ui.Press("helm");v.See("Enter");
        v.W.Hit(v.S,Area.Hull,120);Check(v.S.Lost()&&v.See()=="","No stale course on a wreck");
        v.Until(()=>v.S.wreck<=25);v.ui.Press("relaunch");v.See("Enter");
        Console.WriteLine("PASS restored ledger, leak, deployment, drive loss, EVA, relaunch and resume");
    }
    static void Detours(){
        var v=new Voyage(saved:new Ledger{design=2,contract=1});
        var iron=v.W.nodes.Find(n=>n.id==v.ui.View().locked);
        var gold=v.W.nodes.Find(n=>n.gold);
        v.S.p=gold.p;v.ui.Press("ore");
        v.See("Tab ","iron");v.ui.Press("tab:1");v.See("Iron",iron.id.ToString());
        v.ui.Press("target:"+iron.id);v.See("Enter");
        iron.owner=999;v.See("Iron");Check(!v.See().Contains("Enter"),"Do not steer to claimed iron");
        iron.owner=0;iron.cool=1;v.See("Iron");Check(!v.See().Contains("Enter"),"Do not steer to depleted iron");
        iron.cool=0;v.S.p=iron.p;v.S.v=new V(9,0,0);v.See("C ","brake");
        v.S.v=default;v.S.throttle=1;v.See("C ");v.ui.Press("brake");
        v.S.cargo=209;v.S.gold=48;v.See("M ","mine");
        Check(v.H.progress==0,"Unrelated loot is not quest progress");
        var fresh=new Voyage();fresh.S.combat=5;fresh.See("combat");
        fresh.S.combat=0;fresh.S.p=iron.p;fresh.See("P ");
        var other=new Voyage(saved:new Ledger{design=2,contract=2});other.ui.Press("dock");
        Check(other.See()=="","Do not push Iron run over an existing gold contract");
        var stall=new Voyage();stall.ui.Press("dock");stall.ui.Press("market");
        stall.H.z=4;stall.H.x=10;stall.See("A ","left");
        Console.WriteLine("PASS wrong ore, claim, cooldown, braking, unrelated loot, port lock and stall overshoot");
    }
    static void RaidDrills(){
        foreach(int design in new[]{2,5,10,24}){
            var v=new Voyage(design,true);var t=v.W.Find(v.ui.View().locked);
            v.ui.Press("ore");v.See("T ","rival");v.ui.Press("next");
            Check(v.ui.Target==t.id,"Recovered nearest rival");
            v.See("K ","Ion drive");v.ui.Press("tab:3");v.See("Ion drive");v.ui.Press("area:4");
            v.See("Space ","lance");v.ui.Press("primary");
            Check(v.S.special>0,"Lance launched");v.See("hold fire");
            v.Until(()=>t.mode==Mode.Drifting,60);
            v.See("Enter ","64");v.ui.Press("course");v.See("pilot","64");
            v.Until(()=>v.W.CanBoard(v.S,t),480);
            v.See("B ","board");v.ui.Press("board");
            Check(v.H.aboard==t.id,"Boarded a disabled opponent");
            v.See("F ","captain");v.ui.Press("sidearm");
            Check(v.W.Captain(t.id).hp<240,"Strike landed");
            for(int i=0;i<210&&t.mode!=Mode.Surrendered;i++){
                if(v.H.delay<=0)v.ui.Press("sidearm");
                v.game.Tick();
            }
            Check(t.mode==Mode.Surrendered&&v.See()=="","Defer to terms warning");
            v.ui.Press("accept");Check(t.mode==Mode.Prize&&v.See()=="","Defer to prize controls");
            v.ui.Press("appoint");v.ui.Press("next");Check(v.See()=="","No second tutorial after a successful raid");
            Console.WriteLine($"PASS {v.S.name} raid: target, lance hit, disable, close, board, captain, terms, prize");
        }
    }
    static void Solo(){
        var v=new Voyage();var view=v.ui.View();
        string before=Codec.Print(v.W),readout=Codec.Print(view);
        var first=v.See("O ");
        for(int i=0;i<60;i++)Check(first==v.mentor.Hint(v.W,v.S,v.H,view),"No change on repeated draws");
        Check(before==Codec.Print(v.W)&&readout==Codec.Print(view),"Rendering never edits gameplay or HUD");
        v.W.frame+=9000;Check(v.See()==first,"No advancement from elapsed time alone");
        v.H.hp=0;Check(v.See()=="","Medbay takes priority");v.H.hp=v.H.MaxHealth();
        v.H.exiled=true;Check(v.See()=="","Rescue takes priority");v.H.exiled=false;
        v.H.Promote(1);Check(v.See()=="","Officers cannot steer");v.H.Promote(2);
        Check(v.mentor.Hint(null,null,null,null)=="","No snapshot");
        view.warning="Priority alert";Check(v.mentor.Hint(v.W,v.S,v.H,view)=="","Do not compete with alerts");
        var guest=v.W.Enlist(12,"Finch",v.S.id);
        Check(guest!=null&&v.See()=="","No coaching in a shared game");
        Check(v.mentor.Hint(v.W,v.S,guest,v.ui.View())=="","No captain orders for a crew member");
        Console.WriteLine("PASS solo-only, observer purity, clock independence and warning precedence");
    }
    static void RaidDetours(){
        var v=new Voyage(2,true);var t=v.W.Find(v.ui.View().locked);
        v.ui.Press("dock");v.See("O ","cast off");v.ui.Press("dock");
        v.ui.Press("area:4");v.ui.Press("gun");v.See("1 ","helm");v.ui.Press("helm");
        v.ui.Press("volley");v.See("F ","hold fire");v.ui.Press("volley");
        t.p=Orbit.Point(.81f);v.See("Enter ");v.ui.Press("course");v.See("pilot");
        v.ui.Press("brake");t.p=v.S.p+v.S.Right()*100;v.See("Space ");
        t.shield=2;Check(!v.See().Contains("Space"),"Do not waste lance into shield");t.shield=0;
        v.Until(()=>v.S.protection==0);t.awake=v.W.frame+1800;
        v.ui.Press("assist");var breach=v.W.Hit(v.S,Area.Drive,40);
        Check(v.See()=="","No shooting while disabled");
        v.ui.Press("repair:"+breach.id);v.Until(()=>v.S.mode==Mode.Sailing);
        v.ui.Press("cabin");v.See("1 ","helm");v.ui.Press("helm");
        v.See("Space ");v.W.Hit(t,Area.Drive,43,v.S.id);t.p=v.S.p+v.S.Right()*64;
        Check(!v.W.CanBoard(v.S,t),"Strict 64 m limit");v.See("Enter ");
        t.p=v.S.p+v.S.Right()*55;v.See("B ");
        v.Until(()=>t.mode==Mode.Sailing);v.See("Space ");
        v.W.Hit(t,Area.Drive,43,v.S.id);v.ui.Press("board");v.See("F ");
        v.ui.Press("cabin");v.See("3 ","captain");v.ui.Press("deck");
        v.H.tank=1;v.See("2 ","refill");v.ui.Press("cabin");v.See("refill");v.ui.Press("board");
        v.See("refill");v.Until(()=>v.H.tank==v.H.TankSize());v.See("B ");v.ui.Press("board");
        var deckhand=v.W.people.Find(p=>p.ship==t.id&&p.rank==0);
        v.ui.Press("pick:"+deckhand.id);v.See("J ","captain");
        v.ui.Press("tab:5");v.See("Hostiles","captain");
        Console.WriteLine("PASS raid readiness, approach, both repairs, strict boarding range, deck and suit");
    }
    static void CourseCorrections(){
        var v=new Voyage(saved:new Ledger{design=2,contract=1,credits=400});
        var gold=v.W.nodes.Find(n=>n.gold);v.S.p=gold.p;v.ui.Press("ore");v.ui.Press("mine");
        Check(v.H.mine==gold.id,"Gold cut started");v.See("gold","iron");
        v.ui.Press("mine");v.game.Tick();v.See("Tab ");
        var iron=v.W.nodes.Find(n=>!n.gold);v.S.p=iron.p;v.ui.Press("ore");v.ui.Press("mine");
        v.Until(()=>v.H.progress>0);v.See("P ");
        v.ui.Press("assist");v.W.Hit(v.S,Area.Hull,7);v.ui.Press("repair");
        Check(v.See()=="","Do not send an occupied captain home");
        v.Until(()=>v.W.Leaks(v.S)==0);v.See("1 ");v.ui.Press("helm");v.See("P ");
        v.ui.Press("home");v.Until(()=>v.S.nav==0);v.Until(()=>v.S.combat==0);
        v.See("O ");v.ui.Press("dock");v.See("paid");
        v.ui.Press("market");v.H.z=4;v.H.x=7;v.ui.Press("quest:1");
        Check(v.H.contract==1&&v.See()=="","A second contract is not a new tutorial");
        v.mentor.Reset();v.See("O ","cast off");
        Console.WriteLine("PASS wrong cut, repair with iron aboard, second contract and reset");
    }
    static void TargetChanges(){
        var v=new Voyage(2,true);
        v.ui.Press("area:4");v.ui.Press("primary");v.See("Hold fire");
        v.ui.Press("next");var other=v.W.Find(v.ui.Target);other.p=v.S.p+v.S.Right()*120;
        v.See("recharg");
        other.leader=v.S.id;v.See("T ");
        foreach(var ship in v.W.ships)if(ship!=v.S)ship.leader=v.S.id;
        Check(v.See()=="","No firing orders or T loop without rivals");
        Console.WriteLine("PASS target switch in flight, lance recharge, allied targets and no rivals");
    }
    public static void Main(){
        foreach(int design in new[]{2,5,10,24})Shipment(design);
        Recovery();
        Detours();
        RaidDrills();
        Solo();
        RaidDetours();
        CourseCorrections();
        TargetChanges();
    }
}