using System;
using System.Linq;
using Solar;
using static AuthorityShift;

// Keep the original authority and seat-transfer contracts in the same isolated assembly.
static partial class AuthorityShift {internal static int Original()=>Main();}
static class Boundary {
    static void Caller(int sign){
        var m=new Match();var g=m.Host;var h=g.Self;
        m.Act("room",(int)Room.Underbelly);
        var raw=new Order{op="move",x=.5f,y=-.25f,z=.125f,n=61,m=27,k=15};
        var text=Codec.Print(raw);
        for(int i=0;i<3;i++){
            Need(g.Input(raw)&&Codec.Print(raw)==text,"mutated or refused reusable order");
            Need(h.axes.x==sign*.5f&&h.axes.y==raw.y&&h.axes.z==raw.z,"changed axes or reflected twice");
        }
        var stale=new Order{op="move",x=1,at=new StationCheck{ship=h.ship,room=Room.Cabin}};
        Need(!g.Input(stale)&&h.axes.x==sign*.5f,"lost station precondition");
        Need(g.Input(new Order{op="move",x=2,z=-2})&&h.axes.x==sign&&h.axes.z==-1,"lost clamp");
        Need(g.Input(new Order{op="move"})&&h.axes.Length()==0,"lost release");
        Need(m.World.Act(g.Id,raw)&&h.axes.x==.5f,"raw simulation command reflected");
        float x=h.x,z=h.z;
        m.Step(1);Need(Math.Abs(h.x-x-.1f)<.00001f&&Math.Abs(h.z-z-.025f)<.00001f,"raw simulation walk changed");
        m.Act("room",(int)Room.Cabin);Need(g.Input(raw)&&h.axes.x==.5f,"reflected cabin");
        Console.WriteLine($"PASS caller-owned orders and station precondition; manual keel sign {sign}, World.Act remains ship-local");
    }
    static void Guest(int sign){
        var m=new Match();var guest=m.Join(-1);guest.RoomAt(Room.Underbelly);
        Need(guest.Game.Self.room==Room.Cabin&&guest.Hand.room==Room.Underbelly,"missing delayed view");
        var raw=new Order{op="move",x=-.25f,y=.5f,z=.75f};var saved=Codec.Print(raw);
        guest.Send(raw);Need(guest.Hand.axes.x==-.25f*sign&&guest.Hand.axes.z==.75f,"early guest input");
        m.Sync();guest.Send(raw);Need(guest.Hand.axes.x==-.25f*sign&&Codec.Print(raw)==saved,"late guest input");
        guest.RoomAt(Room.Cabin);guest.Send(raw);Need(guest.Hand.axes.x==-.25f,"late keel view leaked into cabin");
        Console.WriteLine("PASS same remote order object across station acknowledgements");
    }
    static void Bot(int side){
        var m=new Match();var w=m.World;var s=m.Host.Vessel;
        var hit=w.Hit(s,Area.Keel,6,0,new V(3.2f*side,-4,0));
        m.Step(6);var p=w.people.Single(a=>a.walk==hit.id);
        Need(p.bot&&p.room==Room.Underbelly&&side*p.x>0,"bot did not approach ship-local site");
        while(hit.worker==0&&w.frame<40)m.Step(1);
        Need(hit.worker==p.id&&p.job==hit.id&&p.x*side>2.1f,"bot failed to claim");
        Console.WriteLine($"PASS watch {p.id} x={p.x:F2} claim={w.frame} install={hit.install}");
        m.Step(540);Need(!w.holes.Contains(hit)&&s.hull==100,"bot failed to restore");
    }
    static int Main(string[] args){
        if(Original()!=0)return 1;
        int sign=int.Parse(args[0]);Caller(sign);Guest(sign);Bot(1);Bot(-1);return 0;
    }
}
