// Exercises production geometry and real simulation data. Never boots an editor or a player.
using System;
using Solar;
class Check {
    static void Require(bool condition,string reason){if(!condition)throw new Exception(reason);}
    public static void Main(string[] args){
        var w=new World();var s=w.Launch(7,"Pilot",2);var h=w.Player(7);
        var b=w.Hit(s,Area.Hull,12,contact:new V(5,0,1));
        var batch=new BreachFX.Batch();
        float Reach(){
            batch.Compose(w,s,h,0);
            float x=5;
            for(int i=0;i<batch.count;i++){
                var p=batch.vertices[i].point;Require(float.IsFinite(p.x+p.y+p.z)&&p.x>=5,"invalid starboard jet");x=Math.Max(x,p.x);
            }
            return x-5;
        }
        float full=Reach();Require(full>5&&batch.count>40,"pressure jet");
        for(int j=0;j<12;j++){
            batch.Compose(w,s,h,.05f);int facets=0;
            for(int i=0;i<batch.count;i+=4){
                var p=batch.vertices[i].point;
                if(p.x>6&&Math.Abs(batch.vertices[i+2].point.x-p.x)<.01f)facets++;
            }
            Require(facets>4,"head-on frost splinters while tumbling");
        }
        s.pressure=9;Require(Reach()<full-2,"falling pressure");
        s.pressure=0;Require(Reach()<.5f,"no outflow in vacuum");
        Console.WriteLine("PASS Unity managed starboard jet, pressure and vacuum");
        s.pressure=100;
        void Sample(){batch.Compose(w,s,h,World.Dt);}
        void Run(int frames){for(int i=0;i<frames;i++){w.Step();Sample();}}
        bool RoomOrder(Room room)=>w.Act(7,new Order{op="room",n=(int)room});
        bool Patch()=>w.Act(7,new Order{op="patch",n=b.id});
        Require(RoomOrder(Room.Cabin),"go below");Sample();int open=batch.count;
        Require(Patch(),"approach leak");Run(30);Require(b.worker!=0&&batch.count>open,"deployment traces");
        Run(90);Require(b.done>0,"robot working");int initial=batch.count;
        Run(b.done-w.frame-5);Require(b.open&&batch.count>initial,"progressive lattice");
        Run(5);Require(!b.open&&b.skin&&b.inside&&batch.count>0,"membrane");int film=batch.count;
        Require(batch.vertices[2].point.x-batch.vertices[0].point.x>.75f,"pressure gauge must face the overhead camera");
        var before=s.pressure;Run(45);Require(s.pressure>before,"cabin pressure recovering");Require(batch.count<film,"closure sweep settles");
        Require(RoomOrder(Room.Helm),"return to helm");Sample();Require(batch.count>0&&batch.count!=film,"exterior scar");
        Require(RoomOrder(Room.Deck)&&Patch(),"exterior repair");Run(135);Require(b.done>w.frame,"robot launched");
        Run(b.done-w.frame);Require(batch.count==0&&w.holes.Count==0,"restoration cleanup");
        Console.WriteLine("PASS World.Act/Step deployment, lattice, cabin seal, recovery, scar and structural restoration");
        var target=w.Launch(23,"Other",24);w.Hit(target,Area.Bow,1);Sample();Require(batch.count>0,"visible enemy breach");
        var local=w.Hit(s,Area.Hull,.1f);var prevRoom=h.room;
        foreach(var room in new[]{Room.Gun,Room.Lookout}){
            h.room=room;Sample();int seen=batch.count;
            w.holes.Remove(local);Sample();Require(seen==batch.count&&seen>0,"only enemy jets in sight view");w.holes.Add(local);
        }
        w.holes.Remove(local);h.room=prevRoom;
        target.p=new V(502,1250,0);Sample();Require(batch.count==0,"range limit");
        target.p=new V(32,1250,0);Require(RoomOrder(Room.Cabin),"inside");Sample();Require(batch.count==0,"no remote in cabin");
        var keel=w.Hit(s,Area.Keel,3);Require(RoomOrder(Room.Underbelly),"keel");w.holes.RemoveAt(0);Sample();
        for(int i=0;i<batch.count;i++)Require(batch.vertices[i].point.y<1246,"underside jet direction");
        Require(RoomOrder(Room.Cabin),"return below");Sample();
        for(int i=0;i<batch.count;i++)Require(batch.vertices[i].point.y>1250,"grille jet direction");
        Require(RoomOrder(Room.Helm),"outside");s.pressure=18;
        for(int i=0;i<55;i++)w.Hit(s,Area.Hull,.1f).done=w.frame+1;
        for(int i=0;i<75;i++)Sample();
        long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<600;i++)Sample();
        long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(allocated==0,"managed geometry allocated: "+allocated);Require(batch.count<=12*96*4,"slot budget");
        Console.WriteLine($"PASS range, cutaways, {batch.count} vertices under load; {allocated} B allocated over 600 managed samples");
        if(args.Length>0)Study.Write(args[0]);
    }
}
