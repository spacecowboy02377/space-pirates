using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

// dotnet run --project Tests/PrizeAudit -c Release [-- case-name ...]
static partial class Audit {
    sealed class Violation : Exception { public Violation(string message) : base(message) {} }
    static readonly Dictionary<string,Action> Cases = new Dictionary<string,Action>();
    static void Test(string name, Action run) => Cases.Add(name,run);
    static void Check(bool ok,string why) { if(!ok) throw new Violation(why); }
    static void Setup(bool ok,string why) { if(!ok) throw new InvalidOperationException(why); }
    static int Main(string[] args) {
        Boarding(); Loyalty(); Turnover(); Settlement(); Rescue(); Stress(); Safeguards();
        if(args.Contains("--list")) { foreach(var name in Cases.Keys) Console.WriteLine(name); return 0; }
        var names=args.Length==0?Cases.Keys.ToArray():args.Distinct().ToArray();
        int failed=0,errors=0;
        foreach(var name in names) {
            try { Cases[name](); Console.WriteLine("PASS "+name); }
            catch(Violation e) { failed++; Console.WriteLine($"FAIL {name}: {e.Message}"); }
            catch(Exception e) { errors++; Console.WriteLine($"ERROR {name}: {e}"); }
        }
        Console.WriteLine($"{names.Length} cases: {names.Length-failed-errors} passed, {failed} failed, {errors} errors");
        return errors>0 ? 2 : failed>0 ? 1 : 0;
    }
    static void Ticks(World w,int frames) { for(int i=0;i<frames;i++) w.Step(); }
    static bool Try(World w,int player,string op,int n=0,int m=0,int k=0) =>
        w.Act(player,new Order {op=op,n=n,m=m,k=k});
    static void Do(World w,int player,string op,int n=0,int m=0,int k=0) =>
        Setup(Try(w,player,op,n,m,k),$"frame {w.frame}: player {player} denied {op}({n},{m},{k})");
    static Ship Nearby(World w,Ship from,int captain,int crew=3,int design=10) {
        var target=w.Launch(captain,"Rival",design,crew);
        Setup(target!=null,"launch denied");
        target.p=from.p+from.Right()*38;
        return target;
    }
    static void Disable(World w,Ship target,Ship shooter) {
        w.Hit(target,Area.Drive,42,shooter.id);
        Setup(target.mode==Mode.Drifting,"drive hit failed to disable target");
    }
    static void Surrender(World w,Ship winner,Ship target) {
        Disable(w,target,winner);
        Do(w,w.Captain(winner.id).id,"board",target.id);
        Do(w,w.Captain(target.id).id,"yield");
    }
    static (World w, Ship flag, Ship prize) Squadron() {
        var w=new World(); var flag=w.Launch(1,"Flag",2,4); var prize=Nearby(w,flag,2);
        Setup(w.Enlist(3,"Mate",flag.id)!=null,"missing mate");
        Surrender(w,flag,prize);
        Do(w,1,"accept",prize.id); Do(w,1,"appoint",prize.id,3);
        Setup(prize.leader==flag.id && w.Captain(prize.id)?.id==3,"appointment");
        return (w,flag,prize);
    }
}
