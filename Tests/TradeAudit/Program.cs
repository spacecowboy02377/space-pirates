using Solar;

// From Tests/TradeAudit (selects .NET 8): dotnet run -c Release [-- case-name ...]
static partial class Trade {
    sealed class Violation(string message) : Exception(message);
    static readonly Dictionary<string,Action> Cases = new();
    static void Test(string name,Action run) => Cases.Add(name,run);
    static void Check(bool ok,string why) { if(!ok) throw new Violation(why); }
    static void Setup(bool ok,string why) { if(!ok) throw new InvalidOperationException(why); }
    static int Main(string[] args) {
        Plunder(); Extraction(); Contests(); Port(); Escort(); Market(); Peers(); Persistence();
        if(args.Contains("--list")) { foreach(var key in Cases.Keys) Console.WriteLine(key); return 0; }
        var names=args.Length==0 ? Cases.Keys.ToArray() : args.Distinct().ToArray();
        int failures=0,errors=0;
        foreach(string name in names) {
            try { Cases[name](); Console.WriteLine("PASS "+name); }
            catch(Violation ex) { failures++; Console.WriteLine($"FAIL {name}: {ex.Message}"); }
            catch(Exception ex) { errors++; Console.WriteLine($"ERROR {name}: {ex}"); }
        }
        Console.WriteLine($"{names.Length} cases: {names.Length-failures-errors} passed, {failures} failed, {errors} errors");
        return errors!=0 ? 2 : failures!=0 ? 1 : 0;
    }
    static readonly int[] Designs={2,5,10,24};
    static void Tick(World w,int frames) { for(int i=0;i<frames;i++) w.Step(); }
    static bool Try(World w,int id,string op,int n=0,int m=0,int k=0) =>
        w.Act(id,new Order{op=op,n=n,m=m,k=k});
    static void Do(World w,int id,string op,int n=0,int m=0,int k=0) =>
        Setup(Try(w,id,op,n,m,k),$"at tick {w.frame}, hand {id} denied {op}({n},{m},{k})");
    static void Walk(World w,int id,int x,int z,int frames) {
        while(frames>0) {
            int count=Math.Min(frames,12);
            Setup(w.Act(id,new Order{op="move",x=x,z=z}),"movement denied");
            Tick(w,count); frames-=count;
        }
        Do(w,id,"move");
    }
    static void Visit(World w,int id,int booth) {
        Do(w,id,"room",(int)Room.Market);
        Walk(w,id,0,1,15);
        if(booth!=1) Walk(w,id,booth-1,0,35);
        Setup(World.Vendor(w.Player(id))==booth,$"hand {id} did not reach stall {booth}");
    }
    static void Sign(World w,int contract) {
        Do(w,1,"dock"); Visit(w,1,2); Do(w,1,"quest",contract); Do(w,1,"dock");
    }
}
