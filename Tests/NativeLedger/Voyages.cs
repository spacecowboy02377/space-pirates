#if NATIVE_LEDGER
using Solar;

static partial class FlightLedger {
    static void Receipt(Flight f, string message) {
        f.InvokeEvent("Update");
        Need(f.Toast == f.Session.Notice && f.Toast.Contains(message, StringComparison.OrdinalIgnoreCase),
             $"expected {message}; HUD={f.Toast}; notice={f.Session.Notice}");
    }
    static void Matrix() {
        var pairs = new Dictionary<int,(string main, string bak)>();
        foreach (int id in Flight.Designs) {
            var f = Launch(id);
            Receipt(f, "No port save");
            Need(!File.Exists(Bank(id)) && !File.Exists(Bank(id)+".bak"), "empty launch wrote a save");
            f.Press("cabin"); f.Press("dock");
            Need(!f.Session.Vessel.docked && !File.Exists(Bank(id)), "rejected dock saved");
            f.Press("helm");
            Shop(f);
            string stock = Entry(f);
            Need(Pair(id) == (stock, stock), "first docking did not seed both copies");
            f.EndGame();
            f = Launch(id, raid:true);
            Receipt(f, "port save loaded");
            Need(Entry(f) == stock, "default balance not loaded");
            Shop(f);
            f.Press("buy:4");
            var h = f.Session.Self;
            Need(h.kit == 1 && h.credits == 250-World.Prices[4], "missing paid fit");
            string suit = Entry(f);
            Need(Pair(id) == (suit, stock), "prior stock lost");
            for (int i=0; i<3; i++) {
                Need(f.Session.Input(new Order { op="move", x=1 }), "walk to factor");
                for (int j=0; j<12; j++) f.Session.Tick();
            }
            Need(World.Vendor(h) == 2, "not at factor");
            f.Press("quest:1");
            Need(h.contract == 1, "contract not signed");
            pairs[id] = (Entry(f), suit);
            f.InvokeEvent("Update"); f.Pause(); f.EndGame();
            var free = Launch(id);
            Receipt(free, "port save loaded");
            Need(!free.Session.Vessel.docked && Entry(free) == pairs[id].main, "Raid -> Free lost paid record");
            free.EndGame();
            foreach (var pair in pairs) Need(Pair(pair.Key) == pair.Value, $"design {pair.Key:00} save or backup changed");
        }
    }
    static void Migration() {
        const string key = "solar.flight.ledger.5";
        PlayerPrefs.Values[key] = "{\"design\":5}";
        var bad = Launch(5, refusal:true);
        Need(bad.Error.Contains("previous") && !File.Exists(Bank(5)) && !File.Exists(Bank(5)+".bak"), "bad import was destructive");
        string prior = Codec.Print(new Ledger { design=5, credits=734, kit=1, blade=2, gun=3, plates=2, rig=3, level=1, crawl=true, contract=3 });
        PlayerPrefs.Values[key] = prior;
        var f = Launch(5);
        Receipt(f, "port save loaded");
        Need(Entry(f) == prior && Pair(5) == (prior, prior) && PlayerPrefs.Values[key] == prior, "incomplete preferences import");
        Shop(f); f.Press("buy:4");
        string paid = Entry(f);
        Need(paid != prior && Pair(5) == (paid, prior), "upgrade lost legacy copy");
        f.EndGame();
        int reads = PlayerPrefs.Reads;
        var again = Launch(5, raid:true);
        Need(Entry(again) == paid && PlayerPrefs.Reads == reads, "legacy preferences overrode disk");
    }
    static void Private() {
        var owner = Launch();
        Shop(owner); owner.Press("buy:4");
        var prior = Pair();
        int paths = Application.Reads, reads = PlayerPrefs.Reads;
        var host = Launch(mode:1);
        var guest = Launch(mode:2);
        Need(host.Session.Hosting && !guest.Session.Hosting && guest.Session.Id > 1 &&
             guest.Session.Vessel.id == host.Session.Vessel.id, "in-memory crew not admitted");
        Need(host.Session.Self.kit == 0 && guest.Session.Self.kit == 0, "loaded solo gear in private");
        Shop(host); host.Press("buy:5");
        Need(host.Session.Self.blade == 1, "host purchase failed");
        guest.Press("market");
        Need(guest.Session.Input(new Order { op="move", z=1 }), "guest walk refused");
        for (int i=0; i<12; i++) host.Session.Tick();
        Need(World.Vendor(guest.Session.Self) == 1, "guest missed vendor");
        guest.Press("buy:5");
        for (int i=0; i<3; i++) host.Session.Tick();
        Need(guest.Session.Self.blade == 1 && guest.Session.Self.credits == 250-World.Prices[5], "guest sale not replicated");
        guest.InvokeEvent("Update"); host.InvokeEvent("Update");
        host.EndGame(); guest.InvokeEvent("Update");
        Need(!guest.Playing && Pair() == prior && Application.Reads == paths && PlayerPrefs.Reads == reads, "private accessed solo bank");
        var busy = Launch(refusal:true);
        Need(busy.Error.Contains("already in use"), "private released another owner's lease");
        owner.EndGame();
        owner.ModeIndex = 1; owner.StartGame();
        Need(owner.Online && owner.Session.Self.kit == 0, "switching reused solo save");
        Shop(owner); owner.Press("buy:5"); owner.EndGame();
        Need(Pair() == prior && Entry(Launch()) == prior.main, "solo-private-solo damaged paid bank");
    }
}
#endif
