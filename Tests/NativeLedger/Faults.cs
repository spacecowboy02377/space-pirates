#if NATIVE_LEDGER
using Solar;
using Time = UnityEngine.Time;

static partial class FlightLedger {
    static void Damage() {
        var f = Launch();
        Shop(f); f.Press("buy:4");
        string suit = Entry(f);
        f.Press("buy:5");
        string paid = Entry(f);
        f.EndGame();
        Need(Pair() == (paid,suit) && paid != suit, "need two distinct paid records");
        string temp = Bank()+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp, paid);
        PlayerPrefs.Values["solar.flight.ledger.2"] = paid;
        int reads = PlayerPrefs.Reads;
        foreach (var bad in new string[] { null, "{", "{\"design\":2}", "null", paid.Replace("\"design\":2", "\"design\":5"),
                 paid.Replace("\"kit\":1", "\"kit\":4"), paid.Replace("\"kit\":1", "\"kit\":0,\"kit\":1"),
                 paid.Replace("\"crawl\":false", "\"crawl\":\"false\""), paid.Replace("\"blade\":1,", ""),
                 paid.Insert(1, "\"extra\":0,\"extra\":1,"), "invalid-utf8" }) {
            if (bad == null) File.Delete(Bank());
            else if (bad == "invalid-utf8") File.WriteAllBytes(Bank(), new byte[] { 0xff });
            else File.WriteAllText(Bank(), bad);
            var recovered = Launch();
            Receipt(recovered, "from backup");
            Need(Entry(recovered) == suit && Pair() == (suit,suit), "bad repair: " + bad);
            recovered.EndGame();
        }
        File.WriteAllText(Bank(), "broken"); File.WriteAllText(Bank()+".bak", "torn");
        var denied = Launch(refusal:true);
        denied.Press("dock");
        Need(denied.Error.Contains("recover") && Pair() == ("broken","torn") && File.ReadAllText(temp) == paid &&
             PlayerPrefs.Reads == reads, "unrecoverable pair changed or preference consulted");
        File.WriteAllText(Bank(), paid);
        var repaired = Launch();
        Receipt(repaired, "port save loaded");
        repaired.Press("dock");
        Need(Entry(repaired) == paid && Pair() == (paid,paid), "repair retry failed to rebuild backup");
    }
    static void Conflict() {
        var f = Launch();
        Shop(f); f.Press("buy:4");
        string backup = Pair().bak;
        string restored = Codec.Print(new Ledger { design=2, kit=3, credits=219, plates=2 });
        File.WriteAllText(Bank(), restored);
        f.Press("buy:5");
        Need(f.Session.Self.blade == 1 && f.Toast.Contains("not saved"), "restore conflict not reported");
        f.EndGame();
        Need(f.Error.Contains("not saved") && Pair() == (restored,backup), "final save overwrote other progress");
        Need(Entry(Launch()) == restored, "external progress not loaded");
    }
    static void LockedPrimary() {
        var owner = Launch();
        Shop(owner); owner.Press("buy:4"); owner.Press("buy:5");
        var paid = Pair();
        owner.EndGame();
        Flight fallback;
        using (File.Open(Bank(), FileMode.Open, FileAccess.Read, FileShare.None)) {
            fallback = Launch();
            Receipt(fallback, "from backup");
            Need(Entry(fallback) == paid.bak && fallback.Session.Self.blade == 0, "expected older paid backup");
        }
        Shop(fallback);
        fallback.Press("buy:4");
        Need(fallback.Session.Self.kit == 2 && fallback.Toast.Contains("not saved"), "stale write was not rejected");
        fallback.EndGame();
        Need(Pair() == paid && Entry(Launch()) == paid.main, "stale reader replaced the newer paid primary");
    }
    static void Retry(bool destroy) {
        var f = Launch();
        Receipt(f,"No port save");
        Shop(f);
        var stock = Pair();
        using (File.Open(Bank(), FileMode.Open, FileAccess.Read, FileShare.Read)) {
            f.Press("buy:4");
            Need(f.Toast.Contains("not saved") && Pair() == stock, "missing failure receipt");
        }
        string paid = Entry(f);
        Time.realtimeSinceStartupAsDouble = 2.99;
        f.InvokeEvent("Update");
        Need(Pair() == stock, "idle backoff bypassed");
        if (destroy) { f.InvokeEvent("OnDestroy"); Active.Remove(f); }
        else {
            Time.realtimeSinceStartupAsDouble = 3.01;
            f.InvokeEvent("Update");
            Need(f.Toast.Contains("saved at port"), "missing retry receipt");
            f.EndGame();
        }
        Need(Pair() == (paid,stock.main) && Entry(Launch()) == paid, "retry lost paid loadout");
    }
}
#endif
