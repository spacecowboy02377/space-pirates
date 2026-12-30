using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Solar;

// Read the host state for decisions. All player actions enter via GameSession or World.Act.
sealed partial class Voyage
{
    static TextWriter trace;
    static int failures, tests, frames;
    readonly GameSession game = new GameSession();
    readonly string scenario;
    bool worldOnly;
    int tradePeak;
    World W => game.State;
    Ship S => game.Vessel;
    Hand H => game.Self;
    const int Hz = 30;
    int RivalCount
    {
        get
        {
            int count=0, faction=S.Faction();
            foreach(var t in W.ships) if(t.Faction()!=faction && !t.Lost() && !t.docked) count++;
            return count;
        }
    }
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static void Check(bool ok, string rule, string evidence)
    {
        tests++;
        if (!ok) failures++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {rule} | {evidence}");
    }
    void Log(string what) => Console.WriteLine($"  f={W.frame}: {what}");
    void Emit(int id, string kind, string data, bool ok = true) =>
        trace.WriteLine($"{scenario}\t{W.frame}\t{id}\t{kind}\t{data}\t{(ok ? 1 : 0)}");
    Voyage(string label, int design = 2, bool raid = true, int crew = 6)
    {
        scenario = label;
        var passage = new Passage { name = "Rook", design = design, raid = raid, crew = crew };
        game.Begin(passage);
        Emit(1, "begin", Codec.Print(passage));
        Console.WriteLine($"\n{label} | design={design:D2} crew={crew} raid={raid} hulls={W.ships.Count} rivals={RivalCount}");
    }
    void Advance(int ticks)
    {
        Require(ticks >= 0 && ticks <= 12*3600*Hz, "unbounded advance");
        for (int i = 0; i < ticks; i++)
        {
            if (worldOnly)
            {
                W.Step();
                tradePeak=Math.Max(tradePeak,RivalCount);
            }
            else game.Tick();
        }
        frames += ticks;
    }
    void Until(Func<bool> ready, int seconds, string goal)
    {
        int end = W.frame + Hz*seconds;
        while (!ready() && W.frame < end) Advance(1);
        Require(ready(), $"{scenario} frame {W.frame}: timed out waiting for {goal}");
    }
    bool Try(string op, int n = 0, int m = 0, int k = 0, int id = 1, float x = 0, float z = 0)
    {
        var order = new Order { op=op, n=n, m=m, k=k, x=x, z=z };
        bool ok = id == 1 ? game.Input(order) : W.Act(id, order);
        Emit(id, "input", Codec.Print(order), ok);
        return ok;
    }
    void Do(string op, int n = 0, int m = 0, int k = 0, int id = 1, float x = 0, float z = 0) =>
        Require(Try(op,n,m,k,id,x,z), $"{scenario} f={W.frame} actor {id} denied {op} {n} {m} {k} ({game.Notice})");
    Ship Vessel(int id) => W.Find(W.Player(id).ship);
    void Home(int id=1)
    {
        var ship=Vessel(id);
        if (ship.docked) return;
        Do("course", -1, id:id);
        Until(() => {
            if (W.frame % (15*Hz) == 0)
                Log($"home #{ship.id}: {ship.mode}, nav={ship.nav}, range={V.Distance(ship.p,Orbit.Port()):F1}, speed={ship.v.Length():F2}, hull={ship.hull:F1}, air={ship.air:F1}, combat={ship.combat:F1}, rivals={RivalCount}");
            return ship.combat == 0 && V.Distance(ship.p, Orbit.Port()) <= 99;
        }, 180, "free Anchorage");
        Do("dock",id:id);
    }
    void Factor(int id=1)
    {
        Require(Vessel(id).docked, "must be docked before going ashore");
        Do("room", (int)Room.Market,id:id);
        for (int i = 0; i < 4; i++) { Do("move", id:id, x:1, z:1); Advance(12); }
        Require(World.Vendor(W.Player(id)) == 2, "not at factor");
    }
    void Finish()
    {
        Emit(0, "end", StateDigest(W));
        Require(W.ships.Count<=12 && W.events.Count<=24 && W.shots.Count<=96 && W.people.Count<=144, "world limits");
        var view = Codec.Decode(Codec.Snapshot(W));
        Require(view != null && view.frame == W.frame && view.ships.Count==W.ships.Count &&
                view.Player(1).contract==H.contract && view.Player(1).progress==H.progress, "wrong client state");
    }
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = Encoding.UTF8;
        if (args[0]=="replay")
        {
            try { return Replay(args[1]); }
            catch (Exception ex) { Console.WriteLine("REPLAY ERROR: " + ex); return 2; }
        }
        using var orders = new StreamWriter(args[1], false, new UTF8Encoding(false));
        trace = orders;
        trace.WriteLine("scenario\tframe\tactor\tkind\tjson\taccepted");
        Console.WriteLine($"OpenWorld | .NET {Environment.Version}, C# 9 | {Hz} Hz | cold Begin, no ledger, offline");
        try
        {
            if (args[0] == "all" || args[0] == "raid") new Voyage("raid").Raid();
            if (args[0] == "all" || args[0] == "fleet") new Voyage("fleet").Fleet();
            if (args[0] == "all" || args[0] == "cap") new Voyage("cap").Cap();
            if (args[0] == "all" || args[0] == "free") new Voyage("free",raid:false).Free();
            if (args[0] == "all" || args[0] == "gold") new Voyage("gold",raid:false).GoldRush();
            if (args[0] == "all" || args[0] == "ore") new Voyage("ore").Trade();
            if (args[0] == "all" || args[0] == "ai")
                foreach (int n in new[]{6,12}) new Voyage("ai"+n).Watch(n);
            Require(tests>0, "unknown scenario");
        }
        catch (Exception ex)
        {
            Console.WriteLine("INVALID SETUP: " + ex);
            return 2;
        }
        Console.WriteLine($"\n{frames} ticks; {tests} checks; {failures} failed");
        Console.WriteLine("END");
        return failures == 0 ? 0 : 1;
    }
}
