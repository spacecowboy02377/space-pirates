using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Solar;

// In-process message delivery only. GameSession still serializes commands and snapshots.
static partial class Muster {
    static readonly HashSet<string> defects = new HashSet<string>();
    static void Need(bool ok, string message) {
        if (!ok) throw new InvalidOperationException(message);
    }
    static void Expect(bool ok, string message) {
        if (!ok) defects.Add(message);
    }
    sealed class Match {
        public readonly GameSession host = new GameSession();
        readonly Dictionary<int,GameSession> clients = new Dictionary<int,GameSession>();
        int next = 100;
        public Order lastOrder;
        public Match(string name = "Driftwood", int crew = 3) {
            host.Begin(new Passage {name=name, design=2, crew=crew});
            host.Send=(peer,packet)=>clients[peer].Receive(0,packet);
        }
        public GameSession Join(string name, int ship = -1, string resume = null) {
            int peer=++next;
            var client = clients[peer] = new GameSession();
            client.Send=(_,packet)=>{
                if(packet[0]==Codec.Run) lastOrder=Codec.Unpack<Order>(packet);
                host.Receive(peer,packet);
            };
            client.Request(new Passage {name=name, join=ship, design=24, crew=4, resume=resume});
            Need(client.Self!=null && client.Id>1, "No berth: "+client.Notice);
            return client;
        }
        public void Drop(GameSession client) {
            int peer=clients.Single(k=>k.Value==client).Key;
            host.Disconnect(peer); clients.Remove(peer); client.Disconnect(0);
        }
        public void Sync() {
            do { host.Tick(); } while(host.State.frame%3!=0);
            Need(clients.Values.All(c=>c.State.frame==host.State.frame),"Snapshot lag");
        }
    }
    static Choice Row(Readout view,string key) => view.items.Single(i=>i.key==key||i.key.StartsWith(key+":",StringComparison.Ordinal));
    static Choice Pick(Readout view,int id) => Row(view,"pick:"+id);
    static Choice Give(Readout view) => view.items.Single(i=>i.key.Split(':')[0]=="appoint");
    static string Label(Choice i) => i.text+" | "+i.sub;
    static string Show(Choice i) => $"{i.key} [{Label(i)}] tone={i.tone}";
    static string ListRows(Readout view) => string.Join("; ",view.items.Where(i=>i.key.StartsWith("pick:")).Select(Show));
    static Readout Panel(Instruments ui,int tab) {
        if(ui.View().tab!=tab)ui.Press("tab:"+tab);
        var view=ui.View(); Need(view.tab==tab,"Panel not open: "+tab); return view;
    }
    static int Main() {
        Console.OutputEncoding=new UTF8Encoding(false);
        Console.WriteLine($"Muster | .NET {Environment.Version} | GameSession Hello/Run/Frame, in memory; no sockets");
        NameRange();
        ChangingCrew();
        foreach(string defect in defects) Console.WriteLine("FAIL "+defect);
        Console.WriteLine($"Distinct unmet player-facing expectations: {defects.Count}");
        return defects.Count==0?0:1;
    }
}
