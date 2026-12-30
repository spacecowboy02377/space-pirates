using System;
using System.Linq;
using System.Text.Json;
using Solar;

// In-process browser test boundary: real Instruments and GameSessions, no server.
static partial class Bell {
    static bool pipe;
    static void Serve(GameSession host,Instruments pilot,Instruments visitor,GameSession[] raiders){
        var w=host.State;var rival=raiders[0];int at=w.frame,target=host.Self.ship;
        object Snapshot(GameSession g,Instruments u)=>new {world=g.State,ui=u.View(),id=g.Id,host=g.Hosting,online=true,channels=g.Connections,
            signal=g.NoticeId,notice=g.Notice,version=1,status="",paused=false};
        while(Console.ReadLine() is string line){
            using var doc=JsonDocument.Parse(line);var data=doc.RootElement;
            bool self=data.GetProperty("seat").GetInt32()==0;var g=self?host:rival;var ui=self?pilot:visitor;
            var op=data.GetProperty("op").GetString();
            if(op=="quit")break;
            switch(op){
                case "start":case "look":break;
                case "press":ui.Press(data.GetProperty("key").GetString());break;
                case "move":Need(g.Input(new Order{op="move",x=data.GetProperty("x").GetSingle(),y=data.GetProperty("y").GetSingle(),z=data.GetProperty("z").GetSingle()}),"motion");break;
                case "party":
                    Need(w.frame==at&&w.Player(rival.Id).aboard==target&&rival.Self.aboard==0,"B did not reach host first");
                    foreach(var mate in raiders.Skip(1))Need(mate.Input(new Order{op="board",n=target}),"party request");
                    Need(w.people.Count(h=>h.aboard==target)==12,"crew did not cross");break;
                case "tick":for(int i=0;i<3;i++)host.Tick();break;
                default:throw new InvalidOperationException("unknown bridge action "+op);
            }
            Console.WriteLine("RESULT "+Codec.Print(new[]{Snapshot(host,pilot),Snapshot(rival,visitor)}));
        }
    }
}
