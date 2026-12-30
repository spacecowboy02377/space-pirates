using System;
using System.Linq;
using Solar;

static partial class Drill {
    static object Stations() {
        int walked = 0, blockedGun = 0, blockedLook = 0, botRelay = 0, humanRelay = 0, releases = 0;
        foreach (int design in Hulls) {
            var r = new Rig(design);
            var c = r.Captain;
            var keys = r.Keys;
            Need(c.room == Room.Helm && c.rank == 2, "captain did not spawn at helm");
            keys.Press("tab:2");
            for (int slot = 0; slot < 8; slot++) {
                var seat = Vector(Hull(design).GetProperty("guns")[slot].GetProperty("seat"));
                keys.Press("cabin");
                for (int step = 0; step < 60; step++) {
                    var d = seat-new V(c.x, 0, c.z);
                    if (d.Length() <= .15f) break;
                    var move = d.Unit();
                    r.Host.Input(new Order { op = "move", x = move.x, z = move.z });
                    r.Step();
                }
                string name = (slot%2 == 0 ? "Port " : "Starboard ")+(slot/2+1);
                Need(keys.View().useLabel == "Man "+name, "wrong walk-up prompt at "+name);
                keys.Press("use");
                var view = keys.View();
                Need(c.room == Room.Gun && c.slot == slot && view.roomName == name &&
                    view.items.Single(x => x.key == "gun:"+slot).sub == "YOU" &&
                    V.Distance(new V(c.x, 0, c.z), seat) <= .001f && V.Distance(view.mount, Mount(c, design, false)) <= .001f,
                    $"{design} operator or muzzle at {name}");
                keys.Press("use");
                Need(c.room == Room.Cabin && keys.View().useLabel == "Man "+name &&
                    keys.View().items.Single(x => x.key == "gun:"+slot).sub == "Free", "walk-up exit did not free "+name);
                walked++;
            }
            keys.Press("helm");
            keys.Press("target:"+r.Target(1).id);
            keys.Press("volley");
            r.Step(6);
            keys.Press("volley");
            var bot = r.W.Player(r.W.events.Last(e => e.who != 0).who);
            Need(bot.bot && bot.room == Room.Gun && bot.delay > 0 && r.S.ammo == 69 && r.S.focus == 0, "watch did not fire on order");
            int station = bot.slot;
            keys.Press("gun");
            Need(c.room == Room.Gun && c.slot == station && bot.room == Room.Cabin, "captain failed to displace watch");
            if (r.Fire(r.Host, r.Target(station), 0)) botRelay++;
            var mate = r.Join();
            var other = r.Join();
            r.Seat(mate, Room.Gun, (station+2)%8);
            r.Seat(other, Room.Lookout, 1);
            bool stuck = true;
            for (int i = 0; i < 4; i++) { keys.Press("gun"); stuck &= c.slot == station && c.room == Room.Gun; }
            int free = (station+4)%8;
            if (stuck && keys.View().items.Any(x => x.key == "gun:"+free && x.sub == "Free")) blockedGun++;
            Need(r.HandOf(mate).slot == (station+2)%8 && r.HandOf(mate).room == Room.Gun, "gun cycle displaced a human");
            keys.Press("gun:"+free);
            Need(c.room == Room.Gun && c.slot == free, "explicit gun selection failed");
            keys.Press("look:0");
            stuck = true;
            for (int i = 0; i < 4; i++) { keys.Press("look"); stuck &= c.slot == 0 && c.room == Room.Lookout; }
            if (stuck && keys.View().items.Any(x => x.key == "look:2" && x.sub == "Free")) blockedLook++;
            Need(r.HandOf(other).room == Room.Lookout && r.HandOf(other).slot == 1, "lookout cycle displaced a human");
            keys.Press("look:2");
            Need(c.room == Room.Lookout && c.slot == 2, "explicit lookout selection failed");
            keys.Press("helm");
            r.Leave(other);
            r.Seat(r.Host, Room.Lookout, 1);
            keys.Press("use");
            Need(c.room == Room.Deck && !r.Fire(r.Host, r.Target(1), 2), "released lookout retained fire");
            r.Leave(mate);
            r.Seat(r.Host, Room.Gun, (station+2)%8);
            Need(r.Host.Connections == r.Foes.Count, "crew did not leave");
            releases += 2;

            // Fire and yield a physical barrel without a tick. A fresh hand is not
            // the same as the captain changing to another, still-loaded weapon.
            var trial = new Rig(design);
            var gunner = trial.Join();
            for (int slot = 0; slot < 8; slot++) {
                var target = trial.Target(slot);
                trial.Seat(trial.Host, Room.Gun, slot);
                trial.ScreenTarget(slot);
                Need(trial.Fire(trial.Host, target, 1), $"{design}/{slot} first missile refused: {trial.Host.Notice}, target={target.mode}/{target.hull}");
                gunner.Input(new Order { op = "room", n = (int)Room.Gun, m = slot });
                Need(trial.HandOf(gunner).room == Room.Cabin && trial.Captain.room == Room.Gun, "occupied battery stolen");
                trial.Keys.Press("use");
                trial.Seat(gunner, Room.Gun, slot);
                if (trial.Fire(gunner, target, 1)) humanRelay++;
                trial.Seat(gunner, Room.Cabin);
                trial.Seat(trial.Host, Room.Gun, slot^1);
                Need(!trial.Fire(trial.Host, trial.Target(slot^1), 2), "station change cleared operator reload");
                trial.Seat(trial.Host, Room.Cabin);
                trial.Step(Reload[1]+1);
            }
        }
        if (humanRelay+botRelay > 0) Findings["barrelHandoff"] = "Different operators can discharge one physical mount twice in one frame; a single operator cannot bypass reload by changing mounts.";
        if (blockedGun+blockedLook > 0) Findings["cycle"] = "Repeated station shortcut sticks at an occupied human post despite later free posts; exact selection still works.";
        return new { walked, releases, blockedGun, blockedLook, sameFrameBotToCaptain = botRelay, sameFrameCaptainToCrew = humanRelay };
    }
}
