using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;

// Re-use ImpactRead's transform sink, including its full staged Effects method.
namespace Solar {
    partial class Particles {
        internal int Active => sparks.Count(p => p.part.activeSelf);
    }
}

static class Swap {
    // A real breach should still spark if there's no gunner receipt. Let the
    // leak drain a full reserve; neither that loss nor relaunch is an impact.
    static void AirLoss() {
        using var trace = new StreamWriter("air.jsonl");
        foreach (int design in new[]{2, 5, 10, 24}) {
            var w = new World { automated=false };
            var s = w.Launch(7, "Helm", design);
            var sparks = new Particles();
            void Capture(string stage, int bursts) {
                var ship = w.Find(w.Player(7).ship);
                int emitted = sparks.Play(w, ship, 0).Length;
                if (emitted!=9*bursts || sparks.Play(w, ship, 1).Length!=0 || sparks.Active!=0)
                    throw new Exception($"{design}/{stage}: {emitted} sparks");
                trace.WriteLine(Codec.Print(new{design, stage, w, emitted}));
            }
            for (int i=0;i<183;i++) w.Step();
            w.Hit(s,Area.ForeSail,1); w.Hit(s,Area.Drive,1); w.Hit(s,Area.Hull,1);
            Capture("unpaired",3);
            while (!s.Lost() && w.frame<4200) w.Step();
            if (s.mode!=Mode.Suffocated || w.events.Any(e=>e.kind=="explosion")) throw new Exception("loss cause");
            Capture("air",0);
            for (int i=0;i<155;i++) w.Step();
            if (!w.Act(7,new Order{op="relaunch"}) || s.id==w.Player(7).ship) throw new Exception("relaunch");
            Capture("relaunch",0);
        }
    }

    static void Main() {
        AirLoss();
        string name = null;
        Particles sparks = null;
        var rounds = new Salvos.Batch();
        foreach (var line in File.ReadLines("tape.jsonl")) {
            using var doc = JsonDocument.Parse(line);
            var row = doc.RootElement;
            if (row.GetProperty("type").GetString() != "view") continue;
            var test = row.GetProperty("test").GetString();
            if (name != test) { name = test; sparks = new Particles(); rounds.Clear(); }
            var w = Codec.Read<World>(row.GetProperty("w").GetRawText());
            string before = Codec.Print(w);
            int[] Draw(string viewer, float dt) {
                var hand = w.Player(row.GetProperty(viewer).GetInt32());
                var ship = w.Find(hand.ship);
                int emitted = sparks.Play(w, ship, dt).Length;
                rounds.Compose(w, ship, hand, dt);
                return new[]{emitted, sparks.Active, rounds.count};
            }
            var steps = new[]{Draw("gun",0), Draw("foe",0), Draw("gun",0), Draw("gun",1), Draw("foe",0)};
            var cold = new Particles().Play(w, w.Find(w.Player(row.GetProperty("gun").GetInt32()).ship), 0);
            if (before != Codec.Print(w)) throw new Exception("View switch changed world");
            Console.WriteLine(Codec.Print(new{test, w.frame, steps, cold=cold.Length}));
        }
    }
}
