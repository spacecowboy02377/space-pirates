#if NATIVE_LEDGER
using Solar;
using System.Diagnostics;

static partial class FlightLedger {
    // Only the just-created managed test child touches this disposable directory. No path argument.
    static int Writer(string nonce) {
        Application.Root = Path.Combine(AppContext.BaseDirectory, "flight-" + Guid.ParseExact(nonce,"N").ToString("N"));
        Need(Directory.Exists(Application.Root), "missing managed child sandbox");
        var f = Launch(24);
        Shop(f);
        f.Press("buy:4");
        string suit = Entry(f);
        f.Press("buy:5");
        Need(f.Session.Self.kit == 1 && f.Session.Self.blade == 1 &&
             f.Session.Self.credits == 250-World.Prices[4]-World.Prices[5], "paid transaction setup");
        Need(Pair(24) == (Entry(f),suit), "purchase not durable on return from Press");
        Console.WriteLine("paid"); Console.Out.Flush();
        Console.ReadLine(); // Parent kills this test process here, without EndGame or Dispose.
        return 3;
    }
    static void Crash() {
        string nonce = Path.GetFileName(Application.Root).Substring("flight-".Length);
        var launch = new ProcessStartInfo("dotnet") {
            UseShellExecute=false, RedirectStandardInput=true, RedirectStandardOutput=true,
            ArgumentList={ typeof(FlightLedger).Assembly.Location, "--writer", nonce }
        };
        using var child = Process.Start(launch);
        (string main,string bak) paid;
        try {
            string line = child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();
            Need(line == "paid" && !child.HasExited, "managed child not at paid barrier: " + line);
            paid = Pair(24);
            var denied = Launch(24, refusal:true);
            Need(denied.Error.Contains("already in use") && Pair(24) == paid, "parallel same-design access");
            var separate = Launch(10);
            separate.Press("dock"); separate.EndGame();
            Need(Pair(10).main == Pair(10).bak && Pair(24) == paid, "independent slot touched occupied bank");
        } finally {
            if (!child.HasExited) child.Kill();
            Need(child.WaitForExit(5000), "managed child failed to exit");
        }
        var resumed = Launch(24, raid:true);
        Receipt(resumed, "Port save loaded");
        Need(Entry(resumed) == paid.main && Pair(24) == paid && !resumed.Session.Vessel.docked, "paid crash recovery failed");
        resumed.EndGame();
        File.WriteAllText(Bank(24), "{\"credits\":");
        var repaired = Launch(24);
        Receipt(repaired, "from backup");
        Need(Entry(repaired) == paid.bak && Pair(24) == (paid.bak, paid.bak), "post-crash fallback not repaired");
        Shop(repaired); repaired.Press("buy:5");
        Need(Pair(24) == paid, "post-crash writer could not rotate");
    }
}
#endif
