using System;
using System.IO;
using System.Linq;
using Solar;

static partial class ContractSwitch {
    const int Hz = 30;
    static void Check(bool ok, string message) {
        if (!ok) throw new InvalidOperationException(message);
    }

    // Mirrors the solo entry, press, and close boundaries in Bridge and Flight.
    // Private hosts have no slot. No Direct, renderer, user path or mutation of World fields.
    sealed class Voyage : IDisposable {
        readonly SoloSlot slot;
        public readonly GameSession G = new GameSession();
        public readonly Instruments UI;
        public readonly bool recovered;
        public World W => G.State;
        public Hand H => G.Self;
        public Ship S => G.Vessel;
        public string Entry => Codec.Print(Ledger.Capture(H,S));
        public int[] Offers => UI.View().items.Where(i => i.key.StartsWith("quest:")).Select(i => int.Parse(i.key.Substring(6))).ToArray();

        public Voyage(string folder, bool raid, int design=2, int crew=4) {
            UI = new Instruments(G,folder!=null);
            if (folder!=null) slot = new SoloSlot(folder,design);
            try {
                var saved = slot?.Load(false,out recovered);
                G.Begin(new Passage {name="Rook",design=design,raid=raid,crew=crew},saved);
                Check(W.raiders==raid && S.design==design && !S.docked && H.progress==0 && S.claims==0 && S.cargo+S.gold==0, "invalid launch");
                UI.View();
            } catch { slot?.Dispose(); throw; }
        }
        void Save() {
            if (slot!=null && S.docked) Check(slot.SaveAtPort(H,S),"port save rejected");
        }
        public void AssertOffshore() => Check(!S.docked && !slot.SaveAtPort(H,S),"offshore save accepted");
        public void Dispose() {
            try { Save(); } finally { slot?.Dispose(); }
        }
        public void Press(string key) {
            UI.Press(key); Save();
        }
        public void Tick(int count) { while (count-->0) G.Tick(); }
        public void Until(Func<bool> done, int frames, string task) {
            while (!done() && frames-->0) G.Tick();
            Check(done(),$"{task} timed out at {W.frame} • {G.Notice} • {S.mode}, {H.room}, combat={S.combat}, nav={S.nav}");
        }
        public void Dock() {
            bool before = S.docked;
            Press("dock"); Check(S.docked!=before,"dock refused: "+G.Notice);
        }
        public void Visit(int vendor) {
            if (!S.docked) Dock();
            Press("market");
            Check(H.room==Room.Market && UI.Tab==6,"trade closed");
            for (int i=0;i<4;i++) {
                Check(G.Input(new Order{op="move",x=vendor-1,z=1}),"walk refused");
                Tick(12);
            }
            Check(World.Vendor(H)==vendor,"wrong vendor");
        }
        public void Buy(int item) {
            Visit(item<4?0:1);
            int level=World.Level(H,S,item), balance=H.credits;
            Check(UI.View().items.Any(i=>i.key=="buy:"+item),"not on sale: "+item);
            Press("buy:"+item);
            Check(World.Level(H,S,item)==level+1 && H.credits==balance-World.Prices[item],"wrong purchase: "+item);
        }
        public void Sign(int item) {
            Visit(2);
            Check(Offers.Contains(item),"missing job: "+item);
            int balance=H.credits;
            Press("quest:"+item);
            Check(H.contract==item && H.progress==0 && balance==H.credits,"signing failed or paid");
        }
    }
}
