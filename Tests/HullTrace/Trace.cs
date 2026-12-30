using Solar;
using System;
using System.Linq;
using System.Text;

// One controlled incoming round. Only the initial formation, crawlway and
// delayed enemy volleys are fixtures. The crew, wound, jobs and suit run on game ticks.
class Trace {
    GameSession g = new GameSession();
    Instruments panel;
    World W => g.State;
    Ship enemy => W.ships[1];
    Trace(int design, bool crawl=true) {
        g.Begin(new Passage{design=design, name="Rook", crew=4, raid=true},new Ledger{design=design,crawl=crawl,credits=250});
        panel=new Instruments(g,true);
        foreach (var s in W.ships.Skip(1)) s.awake=s.volley=10000;
        enemy.p=g.Vessel.At(130,-55,0);
        enemy.f=g.Vessel.f;
    }
    void Fire(float x,float y){
        var gunner=W.people.Single(p=>p.ship==enemy.id&&p.room==Room.Gun&&p.slot==0);
        if (!W.Act(gunner.id,new Order{op="fire",m=(int)Area.Keel,n=g.Vessel.id,k=0,x=x,y=y})) throw new Exception("shot rejected");
        while (W.shots.Count>0&&W.frame<90) g.Tick();
    }
    void Step(string cmd){
        if(cmd=="fire"){
            if(!g.Vessel.hold) throw new Exception("set the watch to standby");
            Fire(.038f,-.025f);
        }else if(cmd=="arrive"){
            if(g.Self.walk==0)throw new Exception("not walking");
            for(int i=0;i<200&&g.Self.walk!=0;i++)g.Tick();
            if(g.Self.job==0)throw new Exception("failed to reach socket");
        }else if(cmd.StartsWith("+")){
            for(int n=int.Parse(cmd.Substring(1));n>0;n--)g.Tick();
        }else panel.Press(cmd=="secondary"?panel.View().secondaryKey:cmd);
    }
    void Send(){
        Console.WriteLine(Codec.Print(new{ui=panel.View(),world=W,id=g.Id,online=false,host=g.Hosting,channels=g.Connections,
            notice=g.Notice,signal=g.NoticeId,paused=false}));
    }
    static void Main(){
        Console.OutputEncoding=new UTF8Encoding(false);
        Trace t=null;
        string line;
        while ((line=Console.ReadLine())!=null){
            if(line.StartsWith("start "))t=new Trace(int.Parse(line.Split(' ')[1]),!line.EndsWith(" bare"));
            else t.Step(line);
            t.Send();
        }
    }
}
