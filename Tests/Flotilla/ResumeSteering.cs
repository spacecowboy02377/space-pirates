using System;
using Solar;
using static Program;

// A real captain is the only human on the rival ship. Nothing edits the world:
// a closed TCP stream creates a caretaker, fixed simulation ticks wake it up.
static class ResumeSteering
{
    internal static void Run()
    {
        double control = Drift(true);
        double idle = Drift(false);
        Need(control < .2, "Neutral control did not keep heading");
        Need(Math.Abs(idle - control) < .2,
            $"Resuming with no input turned {idle:F3} degrees vs {control:F3} with neutral input; caretaker steering survived authority transfer");
    }

    static double Drift(bool neutral)
    {
        using var net = new Loopback();
        var rival = net.Join("Skipper", 0);
        int id = rival.Game.Id, ship = rival.Game.Self.ship;
        string resume = rival.Game.Resume;
        var host = net.Host;
        net.Close(rival);
        Need(host.State.Find(ship).ai && host.State.Captain(ship).bot, "No caretaker");
        for (int i = 0; i < 600; ++i) host.Tick(); // 20 simulated seconds, no peers connected
        var back = net.Join("Skipper", 0, resume);
        var game = back.Game;
        Need(game.Id == id && game.Self.ship == ship && game.Self.rank == 2 && game.Self.room == Room.Helm
            && !game.Vessel.ai && game.Vessel.nav == 0 && game.State.ships.Count == 2, "Did not reclaim manual helm");
        var captain = host.State.Player(id);
        int frame = game.State.frame, ticks = captain.until - frame;
        float yawInput = captain.axes.x;
        var before = game.Vessel.f;
        if (neutral)
        {
            int commands = 0;
            net.Server.Message += (_, p) => { if (p[0] == Codec.Run) commands++; };
            game.Input(new Order { op = "move" });
            net.Await(() => commands == 1, "neutral helm command");
        }
        for (int i = 0; i < 4; ++i) net.Sync();
        Need(game.State.frame == frame + 12 && game.Vessel.nav == 0 && !game.Vessel.ai, "Manual recovery window lost");
        var shipAfter = game.Vessel;
        var forward = before.Plane(shipAfter.Up()).Unit(); // subtract orbital tangent change
        double degrees = Math.Acos(Math.Clamp(V.Dot(forward, shipAfter.f), -1, 1)) * 180 / Math.PI;
        Console.WriteLine($"resume {(neutral ? "neutral" : "idle")} frames={frame}..{game.State.frame} id={id} ship={ship} inheritedYaw={yawInput:F3} ticksLeft={ticks} turnDeg={degrees:F3}");
        return degrees;
    }
}
