// Deterministic, offline command recording. No host process, transport, disk slot or fabricated hits.
using System;
using System.IO;
using System.Linq;
using Solar;

static class Emit {
    static void Need(bool ok,string message){ if(!ok)throw new InvalidOperationException(message); }
    public static void Main(string[] args){
        using var stream=new StreamWriter(args[0]);
        void Take(string key,int rank,bool gun,float x,float z,int design=2,int lag=1,bool night=false){
            bool board=key.StartsWith("board"), helm=key.StartsWith("helm"), watch=key.StartsWith("watch");
            var host=new GameSession(); host.Begin(new Passage{name="Gale",design=design,crew=5,raid=false});
            var w=host.State; w.automated=false; // freeze bot orders only; keep World.Step, damage, movement & recovery
            var home=host.Vessel;var captain=host.Self;var camera=host;
            var up=new V(-.41f,.84f,-.37f).Unit()*(night?-1:1);
            home.p=up*1160;home.f=new V(0,0,1).Plane(up).Unit();
            void Order(Hand h,string op,int n=0,int m=0){ Need(w.Act(h.id,new Order{op=op,n=n,m=m}),key+": "+op); }
            void Deck(Hand h,float across,float along){Order(h,"room",(int)Room.Deck);h.x=across;h.z=along;}
            Hand striker,victim,idle;
            if(board){
                var other=w.Launch(70,"Storm",design==5?10:5,4);other.p=home.At(49,0,0);other.f=home.f.Plane(other.Up()).Unit();
                Need(w.Hit(other,Area.Drive,40,home.id)!=null&&w.CanBoard(home,other),key+": no drift");
                Order(captain,"board",other.id);Need(captain.aboard==other.id&&captain.room==Room.Boarding,"not aboard");
                striker=captain;victim=w.Captain(other.id);Deck(victim,x,z);
                idle=w.people.First(p=>p.ship==other.id&&p.rank==1);Deck(idle,2.64f,5.25f);
            }else{
                if(watch){
                    camera=new GameSession();host.Send=(_,msg)=>camera.Receive(0,msg);camera.Send=(_,msg)=>host.Receive(9,msg);
                    camera.Request(new Passage{name="Rook",join=-1}); Need(camera.Self?.rank==1,"missing ranked berth");
                    var officer=w.Player(camera.Id);Order(officer,"room",(int)Room.Lookout,2);striker=officer;
                    victim=w.people.First(p=>p.rank==0); Deck(victim,x,z);Order(victim,"mutiny");
                }else{
                    if(!helm)Deck(captain,0,0);
                    var rebel=w.people.First(p=>p.rank==(rank==2?1:rank));Deck(rebel,x,z);Order(rebel,"mutiny");
                    striker=rank==2?captain:rebel;victim=rank==2?rebel:captain;
                }
                idle=w.people.First(p=>p.rank==0 && p!=striker && p!=victim);Deck(idle,-2.65f,helm?-7.9f:3.82f);
            }
            Need(w.Opposed(striker,victim)&&striker.rank==rank,"bad pairing");
            var ui=new Instruments(camera);int otherId=striker.id==camera.Id?victim.id:striker.id;
            for(int t=0;t<12;t++)host.Tick();
            ui.Press("pick:"+otherId);
            var action=gun?"bullet":"cutlass";float before=victim.hp;int fire=24-lag;
            for(int t=12;t<=42;t++){
                if(t!=12)host.Tick();
                if(t%3==0){
                    var view=ui.View(); Need(view.foe==otherId && view.defending==(helm||watch),key+": missing duel camera");
                    var packet=new {world=camera.State,ui=view,id=camera.Id,online=true,host=camera.Hosting,channels=host.Connections};
                    stream.WriteLine(Codec.Print(new {key,t,fire,action,rank,who=striker.id,target=victim.id,idle=idle.id,packet}));
                }
                if(t==fire){
                    if(striker.id==camera.Id)ui.Press(gun?"sidearm":"sword");
                    else Need(w.Act(striker.id,new Order{op="strike",n=victim.id,k=gun?1:0}),key+": strike denied");
                    var hit=w.events.Single(e=>e.kind==action && e.who==striker.id && e.victim==victim.id);
                    Need(hit.frame==fire&&hit.ship==World.On(victim)&&victim.hp<before&&victim.hp>0,key+": invalid result");
                    Need(!w.Act(striker.id,new Order{op="strike",n=victim.id,k=gun?1:0}),key+": no recovery");
                    Console.WriteLine($"{key}: {striker.id} > {victim.id} {action}, HP {before:F2}->{victim.hp:F2}, accepted {t}, first packet 24; retry denied");
                }
            }
            Need(w.events.Count(e=>e.kind==action && e.who==striker.id && e.victim==victim.id)==1,"duplicate strike");
        }
        if(args.Length==2&&args[1]=="axis"){
            Take("helm-bow-incoming",0,false,0,-7.1f,2,1);
            Take("helm-bow-incoming-shot",1,true,0,-6.4f,5,2);
            Take("helm-bow-close",2,false,0,-9.2f,2,3);
            Take("helm-bow-close-shot",2,true,0,-8.5f,10,2);
            return;
        }
        Take("board-captain",2,false,0,0,2,3);
        Take("board-close",2,false,1.36f,2.55f,5,1,true);
        Take("mutiny-crew",0,false,0,-2.65f,10,1);
        Take("mutiny-officer",1,false,-2.75f,.4f,24,2);
        Take("mutiny-captain-shot",2,true,1.5f,3.55f,5,2);
        Take("mutiny-officer-shot",1,true,-2.65f,1.84f,10,3,true);
        Take("helm-captain",2,false,.2f,-6.25f,2,2);
        Take("helm-crew",0,false,-2.1f,-7.13f,24,3);
        Take("helm-captain-shot",2,true,1.4f,-4.25f,5,1,true);
        Take("watch-officer-shot",1,true,-1.8f,2.25f,10,2);
    }
}
