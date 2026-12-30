#if NATIVE_LEDGER
using Solar;
using Time = UnityEngine.Time;

static partial class FlightLedger {
    static readonly List<Flight> Active = new();
    static int passed, failed;
    static string Bank(int id = 2) => Path.Combine(Application.Root, "Saves", $"Captain-{id:00}.json");
    static string Entry(Flight f) => Codec.Print(Ledger.Capture(f.Session.Self, f.Session.Vessel));
    static (string main, string bak) Pair(int id = 2) => (File.ReadAllText(Bank(id)), File.ReadAllText(Bank(id) + ".bak"));
    static void Need(bool condition, string reason) {
        if (!condition) throw new InvalidOperationException(reason);
    }
    static Flight Launch(int id = 2, int mode = 0, bool raid = false, bool refusal = false) {
        var f = new Flight { ShipIndex = Array.IndexOf(Flight.Designs, id), ModeIndex = mode, Raid = raid, Code = "ledger-fixture" };
        Active.Add(f);
        f.InvokeEvent("Awake");
        f.StartGame();
        if (refusal) Need(!f.Playing && f.Session == null && f.Error != "", "unexpected admission");
        else Need(f.Playing && f.Info != null && f.Online == (mode != 0), "launch: " + f.Error + Solar.Debug.Last);
        return f;
    }
    static void Shop(Flight f) {
        f.Press("dock");
        Need(f.Session.Vessel.docked, "dock refused: " + f.Session.Notice);
        f.Press("market");
        Need(f.Session.Input(new Order { op="move", z=1 }), "market walk refused");
        for (int i=0; i<12; i++) f.Session.Tick();
        Need(World.Vendor(f.Session.Self) == 1, "not at armourer");
    }
    static void Blocked(bool castOff) {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Requires Windows file sharing");
        var f = Launch();
        Shop(f);
        var stock = Pair();
        using (File.Open(Bank(), FileMode.Open, FileAccess.Read, FileShare.Read)) {
            f.Press("buy:4");
            Need(f.Session.Self.kit == 1 && f.Toast.Contains("not saved") && Pair() == stock, "blocked write did not preserve stock and warn");
        }
        string first = Entry(f);
        if (castOff) {
            f.Press("dock");
            Need(!f.Session.Vessel.docked, "cast-off failed");
        } else {
            f.Press("buy:5");
            Need(f.Session.Self.blade == 1, "second purchase refused");
        }
        string paid = Entry(f);
        Need(Pair().main == paid, $"released lock: disk {Pair().main}, paid {paid}");
        Need(Pair().bak == (castOff ? stock.main : first), "retry did not rotate previous distinct transaction");
        f.EndGame();
        Need(Entry(Launch()) == paid, "paid ledger lost on reopen");
    }
    static void Formatted(bool extended) {
        var f = Launch();
        Shop(f);
        f.Press("buy:4");
        string paid = Entry(f);
        f.EndGame();
        string styled = extended ? "{\r\n  \"version\":1, \"extra\":\"Café\", " +
            string.Join(", ", paid.Trim('{','}').Split(',').Reverse()) + "\r\n}" : paid + "\r\n";
        File.WriteAllText(Bank(), styled, new System.Text.UTF8Encoding(true));
        byte[] bytes = File.ReadAllBytes(Bank());
        var loaded = Launch(raid:true);
        Need(Entry(loaded) == paid && File.ReadAllBytes(Bank()).SequenceEqual(bytes),
             $"formatted paid primary replaced={File.ReadAllText(Bank()) != styled}, kit={loaded.Session.Self.kit}, notice={loaded.Session.Notice}");
        Receipt(loaded, "port save loaded");
        var previous = Pair();
        Shop(loaded);
        Need(Pair() == previous && File.ReadAllBytes(Bank()).SequenceEqual(bytes), "format-only dock rotated away fallback");
        loaded.Press("buy:5");
        Need(loaded.Session.Self.blade == 1 && Pair().main == Entry(loaded) && File.ReadAllBytes(Bank()+".bak").SequenceEqual(bytes),
             "next purchase did not retain original bytes in backup");
        loaded.EndGame();
        File.Delete(Bank());
        var recovered = Launch();
        Receipt(recovered, "from backup");
        Need(Entry(recovered) == paid && Pair() == (styled,styled), "formatted backup lost on recovery");
    }
    static void Case(string name, Action test) {
        Application.Root = Path.Combine(AppContext.BaseDirectory, "flight-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Application.Root);
        Application.Reads = PlayerPrefs.Reads = PlayerPrefs.Writes = 0;
        PlayerPrefs.Values.Clear(); Solar.Debug.Last = null; Wire.WaitForPoll = false;
        Time.realtimeSinceStartupAsDouble = 0; Time.unscaledDeltaTime = 0;
        try {
            test();
            Need(PlayerPrefs.Writes == 0, "wrote a legacy preference");
            Console.WriteLine("PASS " + name); passed++;
        } catch (Exception e) {
            Console.WriteLine("FAIL " + name + ": " + e.Message); failed++;
        } finally {
            foreach (var f in Active.AsEnumerable().Reverse()) f.InvokeEvent("OnDestroy");
            Active.Clear();
            Directory.Delete(Application.Root, true);
            Application.Root = null;
        }
    }
    static int Main(string[] args) {
        if (args.Length == 2 && args[0] == "--writer") return Writer(args[1]);
        Need(args.Length == 0, "unexpected argument");
        Case("four hulls: dock, save receipts, paid kit/contract, Raid and Free sail", Matrix);
        Case("failed and successful migration; disk beats stale prefs", Migration);
        Case("managed child kill after sale, live lease conflict, restart, repair, rotate", Crash);
        Case("private host and crew purchases, disconnect and same-controller switching", Private);
        Case("backup repairs, invalid pairs refused, orphan ignored, lease released", Damage);
        Case("externally restored paid record survives purchase and final save", Conflict);
        Case("locked primary: stale fallback must not overwrite accessible paid bank", LockedPrimary);
        Case("idle retries honour backoff and preserve prior bank", () => Retry(false));
        Case("OnDestroy retries while idle timer is pending", () => Retry(true));
        Case("release before immediate cast-off", () => Blocked(true));
        Case("release before next purchase", () => Blocked(false));
        Case("paid primary with BOM and trailing newline vs older stock backup", () => Formatted(false));
        Case("reordered fields and extension metadata; byte-stable dock, purchase, recovery", () => Formatted(true));
        Console.WriteLine($"{passed} passed; {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
#endif
