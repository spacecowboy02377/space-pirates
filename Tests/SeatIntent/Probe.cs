using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

// Every control sent by the panel crosses both codecs. Only geometry and the test
// berth are arranged directly; no fabricated action, return code, grant or denial.
static partial class Probe {
    static int tests, failures, checks;
    static void Need(bool ok,string reason) { ++checks; if(!ok)throw new InvalidOperationException(reason); }
    static void Case(string label,Action run) {
        ++tests;
        try { run(); Console.WriteLine("PASS "+label); }
        catch(Exception e) { ++failures; Console.WriteLine("FAIL "+label+": "+e.Message); }
    }
    sealed class Pair {
        public readonly GameSession Host=new GameSession(), Guest=new GameSession();
        public readonly Instruments Panel;
        public readonly List<byte[]> Uplink=new List<byte[]>(), Downlink=new List<byte[]>();
        public readonly List<Order> Sent=new List<Order>();
        public readonly Ship Rival,Other;
        public bool holdUp,holdDown;
        public int peer=6, frames;
        public World W=>Host.State;
        public Hand H=>W.Player(Guest.Id);
        public Ship S=>W.Find(H.ship);
        public Readout UI=>Panel.View();
        public int Shots=>W.shots.Count(b=>b.owner==S.id);
        public Pair(int rank=2,int hull=2) {
            Host.Begin(new Passage{name="Skipper",crew=6,design=2});
            W.automated=false;
            if(rank==0){Need(W.Enlist(101,"First",Host.Vessel.id)!=null,"officer one");Need(W.Enlist(102,"Second",Host.Vessel.id)!=null,"officer two");}
            Host.Send=(id,bytes)=>{
                Need(id==peer,"recipient");
                if(bytes[0]==Codec.Frame)frames++;
                if(holdDown)Downlink.Add(bytes);else Guest.Receive(0,bytes);
            };
            Guest.Send=(id,bytes)=>{
                Need(id==0,"destination");
                if(bytes[0]==Codec.Run){
                    Need(bytes.Length<1024,"wire size");Sent.Add(Codec.Unpack<Order>(bytes));
                    if(holdUp){Uplink.Add(bytes);return;}
                }
                Host.Receive(peer,bytes);
            };
            Guest.Request(new Passage{name="Gunner",design=hull,crew=6,join=rank==2?0:-1});
            Need(H.rank==rank&&!Guest.Hosting,"admitted rank");
            Rival=W.Launch(301,"Red",5,3); Rival.p=S.At(79,0,0);Rival.f=S.f;
            Other=W.Launch(302,"Gold",10,3);Other.p=S.At(119,0,0);Other.f=S.f;
            Sync(); Panel=new Instruments(Guest);Panel.Press("target:"+Rival.id);
            Need(UI.locked==Rival.id&&!ReferenceEquals(Guest.State,W),"initial lock/snapshot");
        }
        public void Press(string key,float x=0,float y=0)=>Panel.Press(key=="F"?UI.secondaryKey:key,x,y);
        public void Step(int ticks){while(ticks-->0)Host.Tick();}
        public void Sync(){Step(3-W.frame%3);Need(Guest.State.frame==W.frame,"10 Hz frame");}
        public void Up(){Need(Uplink.Count>0,"missing queued order");var bytes=Uplink[0];Uplink.RemoveAt(0);Host.Receive(peer,bytes);}
        public void Down(){Need(Downlink.Count>0,"missing queued response");var bytes=Downlink[0];Downlink.RemoveAt(0);Guest.Receive(0,bytes);}
        public void Act(string op,int n=0,int m=0)=>Need(W.Act(H.id,new Order{op=op,n=n,m=m}),"host fixture: "+op);
        public Hand Fill(Room room,int slot,int id=201){
            var other=W.Enlist(id,"Other",S.id);
            Need(other!=null&&W.Act(other.id,new Order{op="room",n=(int)room,m=slot}),"occupy post");return other;
        }
        public void NoCombat(){Need(Shots==0&&S.focus==0&&S.special==0&&S.ammo==70&&Rival.spot==0&&Other.spot==0,"unwanted combat effect");}
        public void FireAt(int slot,int kind,int area=1){
            Need(H.room==Room.Gun&&H.slot==slot,"not the requested battery");
            var bolt=W.shots.SingleOrDefault(b=>b.owner==S.id);var p=World.Muzzle(S.design,slot);
            Need(bolt!=null&&bolt.target==Rival.id&&bolt.kind==kind&&bolt.area==area,"no real round on exact lock/zone");
            Need(V.Distance(bolt.p,S.At(p.x,p.y,p.z))<.001f&&S.ammo==69&&S.special==0&&S.focus==0&&H.delay>0,"wrong muzzle, cooldown or cost");
        }
    }
    static void MainGestures(){
        foreach(var rank in new[]{2,1})Case("gun F Space / rank "+rank,()=>{
            var p=new Pair(rank);var old=p.Guest.Self.room;int frames=p.frames;
            p.Press("gun");p.Step(2);Need(p.frames==frames&&p.H.room==Room.Gun&&p.Guest.Self.room==old&&p.UI.room==(int)old,"no genuine ack gap");
            p.Press("F");p.NoCombat();Need(p.UI.kind==1&&p.H.room==Room.Gun,"F did not change ammunition");
            p.Press("area:4");p.Press("primary",.26f,-.18f);p.FireAt(1,1,4);
            var order=p.Sent.Last();Need(order.op=="fire"&&order.x==.26f&&order.y==-.18f,"aim not preserved");
            p.Sync();Need(p.UI.kind==1&&p.Guest.Vessel.ammo==69&&p.Guest.State.shots.Single().kind==1,"confirmation did not preserve action");
        });
        Case("in-flight old snapshot must not cancel a newer request",()=>{
            var p=new Pair{holdDown=true,holdUp=true};p.Step(3);p.Press("gun");p.Up();
            p.Down();Need(p.Guest.Self.room==Room.Helm&&p.H.room==Room.Gun,"old frame was not in flight");
            p.Press("F");p.Press("primary");Need(p.Uplink.Count==1,"extra action or missed fire");p.Up();p.FireAt(1,1);
            p.Step(3);p.Down();Need(p.UI.kind==1&&p.Guest.Self.room==Room.Gun,"wrong confirmation");
        });
        Case("deckhand lookout F",()=>{
            var p=new Pair(0);p.Press("look");p.Press("F");
            Need(p.H.room==Room.Lookout&&p.Rival.spot==14&&p.Other.spot==0&&p.S.focus==0&&p.Shots==0,"wrong mark/room");
            Need(p.Sent.Last().op=="spot"&&p.Sent.Last().n==p.Rival.id,"missing real spot order");
        });
        Case("gun Space",()=>{var p=new Pair();p.Press("gun");p.Press("primary");p.FireAt(1,0);});
        Case("cycle while pending",()=>{
            var p=new Pair();foreach(var k in new[]{1,3,5,7,1}){p.Press("gun");Need(p.H.slot==k,"expected battery "+k);}
            foreach(var k in new[]{0,1,2,3,0}){p.Press("look");Need(p.H.room==Room.Lookout&&p.H.slot==k,"expected lookout "+k);}
            p.Press("primary");Need(p.S.ammo==69&&p.W.shots.Single().kind==2&&p.S.special==0,"point defence is real");
        });
        Case("2 E hatch",()=>{
            var p=new Pair();p.Press("cabin");p.Press("use");
            Need(p.H.room==Room.Deck&&p.H.axes.y==0&&p.Sent.Last().op=="use"&&p.Sent.Last().n==(int)Touch.Up,"no climb order");
            p.Sync();Need(p.UI.room==(int)Room.Deck,"hatch not acknowledged");
        });
    }
    static int Main(){
        MainGestures();
        Negatives();
        Console.WriteLine($"{tests-failures}/{tests} cases passed, {checks} checks, {failures} failures");
        return failures==0?0:1;
    }
    static partial void Negatives();
}
