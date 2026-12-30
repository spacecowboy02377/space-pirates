using System;
using System.Linq;
using Solar;

static partial class Checks {
    static int passed;
    static void Test(string name, Action run){run(); Console.WriteLine("PASS  "+name); passed++;}
    static void True(bool ok,string msg="assertion failed"){if(!ok)throw new Exception(msg);}
    static void Near(float a,float b,float tol=.001f)=>True(Math.Abs(a-b)<tol,$"{a} expected {b}");
    static void For(World w,float seconds){for(int i=0;i<(int)Math.Round(seconds/World.Dt);i++) w.Step();}
    static void Main(){
        Test("Four distinct fleets: 3-12 crew, 2 officers, 2:1 captain health & 3:2 officer ratio",()=>{
            foreach(int d in new[]{2,5,10,24}){
                var w=new World(); var s=w.Launch(3,"Kestrel",d,4);var c=w.Player(3);
                True(s.design==d && w.people.Count==4 && w.people.Count(x=>x.rank==1)==2 && c.rank==2);
                Near(c.hp,2*w.people.First(x=>x.rank==0).hp);Near(c.hp,1.5f*w.people.First(x=>x.rank==1).hp);
                for(int n=4;n<15;n++)True(w.Enlist(n,"A",s.id)!=null);
                True(w.people.Count==12 && w.Enlist(15,"B",s.id)==null);
            }
        });
        Damage();
        Flight();
        Gunnery();
        Salvage();
        Boarding();
        Squadron();
        FleetLife();
        LaunchClearance();
        AwayTeam();
        WeatherDeck();
        Console.WriteLine($"{passed} scenarios complete");
    }
}
