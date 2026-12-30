// A real guest and host in one process. Only transport and test scenery are local.
using Solar;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

static class Pilot {
    static GameSession host, guest;
    static Instruments panel;
    static World W => host.State;
    static Ship home, rival, twin, prize;
    static readonly List<Order> sent = new List<Order>();
    static void Need(bool ok,string msg){ if(!ok)throw new Exception(msg); }
    static void Sync()=>guest.Receive(0,Codec.Snapshot(W));
    static void Act(int id,string op,int n=0,int m=0)=>Need(W.Act(id,new Order{op=op,n=n,m=m}),op+" refused: "+id);
    static void Hurt(Ship s,Area a)=>Need(W.Hit(s,a,a==Area.Drive?40:120)!=null,"damage refused");
    static void Setup(string mode){
        host=new GameSession();guest=new GameSession();
        var passage=new Passage{name="Twin",design=24,crew=6};
        host.Begin(passage);
        for(int i=0;i<10000;i++)Act(1,"assist");
        host.Send=(peer,b)=>guest.Receive(0,b);
        guest.Send=(peer,b)=>{if(b[0]==Codec.Run)sent.Add(Codec.Unpack<Order>(b));host.Receive(17,b);};
        guest.Request(passage);home=W.Find(guest.Vessel.id);
        rival=W.Launch(3,"Twin",24);twin=W.Launch(4,"Twin",24);prize=W.Launch(5,"Twin",24);
        // Same model and distance. Neither a name nor proximity identifies a vessel.
        home.p=Orbit.Port();rival.p=home.At(-45,0,0);twin.p=home.At(45,0,0);prize.p=home.At(0,0,45);
        Need(home.id>=10000&&W.Enlist(int.MaxValue,"Twin",home.id)!=null&&W.Enlist(int.MaxValue-1,"Twin",home.id)!=null,"twin officers");
        if(mode=="crew"){
            Hurt(prize,Area.Drive);Act(guest.Id,"board",prize.id);Act(5,"yield");Act(guest.Id,"accept",prize.id);
            Act(guest.Id,"appoint",prize.id,int.MaxValue);Act(guest.Id,"command",prize.id,0);
        }
        if(mode=="board"||mode=="prize"){Hurt(rival,Area.Drive);Hurt(twin,Area.Drive);}
        if(mode=="market"){
            // Independent captain, identical name, same design, same iron contract.
            Act(1,"dock");Act(1,"room",(int)Room.Market);Booth(host.Self);Act(1,"quest",1);Act(1,"dock");
            Act(guest.Id,"dock");Act(guest.Id,"room",(int)Room.Market);Booth(W.Player(guest.Id));
        }
        Sync();panel=new Instruments(guest);panel.View();
        panel.Press("target:"+rival.id);
        int tab=mode=="crew"||mode=="board"||mode=="prize"?5:mode=="trade"||mode=="market"?6:1;
        if(panel.Tab!=tab)panel.Press("tab:"+tab);
    }
    static void Booth(Hand h){h.x=7;h.z=4;}
    static void Main(){
        Console.OutputEncoding=new UTF8Encoding(false);
        for(string line;(line=Console.ReadLine())!=null;){
            sent.Clear();
            if(line.StartsWith("start "))Setup(line.Substring(6));
            else switch(line){
                case "lose":Hurt(rival,Area.Hull);break;
                case "dock":Act(3,"dock");break;
                case "stop":Act(guest.Id,"brake");break;
                case "yield":Act(3,"yield");break;
                case "ore":home.p=W.nodes[0].p;home.v=default;break;
                case "cut":for(int i=0;i<30*W.nodes[0].duration;i++)host.Tick();break;
                case "port":home.p=Orbit.Port();break;
                case "override":Need(!W.Act(int.MaxValue,new Order{op="course",n=-1}),"escort overrode order");break;
                case "released":Act(int.MaxValue,"course",-1);break;
                case "view":break;
                default:
                    var p=Codec.Read<PanelPress>(line);panel.Press(p.key,p.x,p.y);break;
            }
            Sync();
            // A host snapshot arriving before the next redraw must be safe too.
            bool skip=line=="lose"||line=="dock"||line=="stop";
            Console.WriteLine(Codec.Print(new {world=W,id=guest.Id,ui=skip?null:panel.View(),signal=guest.NoticeId,
                notice=guest.Notice,sent,home=home.id,rival=rival.id,twin=twin.id,prize=prize.id}));
        }
    }
}
