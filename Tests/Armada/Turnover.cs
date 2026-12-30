// The same genuinely open third-ship berth is targeted while full and after a leave.
// No resume token is used to admit the newcomer. The ex-captain's reservation stays separate.
sealed class Turnover(Fleet net)
{
    readonly Seat old = net.Slots[24], mate = net.Slots[25];
    readonly Hand original = net.World.Player(net.Slots[24].Id);
    Seat denied, fresh, blocked, resumed;
    int promotionFrame;
    public void Overflow() => denied = net.Open(-1, "Relief", net.Ships[2]);
    public void CloseOverflow() => Reject(denied);
    public void ReleaseCaptain() => net.Close(old);
    public void CheckPromotion()
    {
        var w = net.World;
        int c = net.Ships[2];
        Need(net.Host.Connections == 30 && w.Player(old.Id) == null && original.bot && original.relief &&
             original.reservedUntil == old.End + 2701 && w.Captain(c)?.id == mate.Id && mate.Game.Self.rank == 2 &&
             mate.Game.Self.room == Room.Helm && !w.Find(c).ai && !w.Find(c).caretaker, "lost captain reservation or live successor");
        Need(net.Remotes.All(s => s.Game.State.Captain(c)?.id == mate.Id && s.Game.State.Player(old.Id) == null),
             "live officer handover not replicated to every surviving peer");
        promotionFrame = w.frame;
        net.Order(mate, new Order { op = "assist" });
    }
    public void Replace()
    {
        Need(net.Remotes.All(s => s.Game.State.Find(net.Ships[2]).hold), "successor's captain-only order not replicated");
        fresh = net.Open(24, "Relief", net.Ships[2]);
    }
    public void CheckFresh()
    {
        Need(fresh.Game.Self?.rank == 0 && fresh.Id != old.Id && fresh.Peer != old.Peer && fresh.Peer != denied.Peer &&
             fresh.Game.Resume != old.Game.Resume && original.relief && original.bot && net.World.people.Contains(original) &&
             net.World.Captain(net.Ships[2]).id == mate.Id, "fresh admission reused identity, helm or held berth");
        net.Full(1);
    }
    public void ResumeAtCap() => blocked = net.Open(-1, old.Name, net.Ships[2], old.Game.Resume);
    public void CloseBlocked() => Reject(blocked);
    public void ReleaseFresh() => net.Close(fresh);
    public void Resume() => resumed = net.Open(24, old.Name, net.Ships[2], old.Game.Resume);
    public void CheckReturn()
    {
        Need(resumed.Game.Self?.rank == 1 && resumed.Id == old.Id && resumed.Peer != old.Peer &&
             resumed.Game.Resume != old.Game.Resume && !original.bot && !original.relief && ReferenceEquals(original, net.World.Player(old.Id)) &&
             net.World.Captain(net.Ships[2]).id == mate.Id, "old identity not restored on a fresh transport as an officer");
        net.Full(1);
        net.Order(resumed, new Order { op = "room", n = (int)Room.Helm });
        net.Order(mate, new Order { op = "assist" });
    }
    void Reject(Seat s)
    {
        Need(s.Peer > 0 && s.Game.Notice == "Too many connections" && s.Game.NoticeId == 1 && s.Game.Id == 0 &&
             s.Game.State == null && s.Game.Resume == "" && !s.Game.Input(new Order { op = "move", x = 1 }) &&
             s.Frames == 0 && s.Heard == 0 && net.Host.Connections == 31 && net.World.Count(net.Ships[2]) < 12,
             "seat 33 did not receive a specific capacity refusal without a game seat: " + s.Game.Notice);
        net.Close(s);
    }
    public void Receipt(Dictionary<string,object> result)
    {
        Need(resumed.Game.Notice == "Only the captain steers" && resumed.Game.Self.rank == 1 &&
             net.Remotes.All(s => s.Game.State.Captain(net.Ships[2]).id == mate.Id && !s.Game.State.Find(net.Ships[2]).hold) &&
             net.All.Sum(s => s.Game.NoticeId) == 3, "helm theft, unexpected rejection or lost authority after turnover");
        result["handover"] = new { old = old.Id, oldWire = old.Peer, left = old.End, successor = mate.Id,
            promotionChecked = promotionFrame, fresh = fresh.Id, freshWire = fresh.Peer, joined = fresh.Start,
            release = fresh.End, resumed = resumed.Id, resumedWire = resumed.Peer, returned = resumed.Start,
            officer = resumed.Game.Self.rank == 1, rotated = resumed.Game.Resume != old.Game.Resume,
            helmRefusal = resumed.Game.Notice, finalCaptain = mate.Id };
        result["rejections"] = new[] { denied, blocked }.Select(s => new { peer = s.Peer, id = s.Game.Id,
            notice = s.Game.Notice, frames = s.Frames, heard = s.Heard, at = s.RefusedAt, left = s.End });
    }

    // Short, unpaced isolation of admission and succession without combat, voice or simultaneous joins.
    public Dictionary<string,object> Control()
    {
        Overflow(); net.Until(() => denied.Game.NoticeId > 0 || denied.Game.Id != 0); net.Sync(); CloseOverflow();
        net.Until(() => denied.End > 0); ReleaseCaptain(); net.Until(() => old.End > 0); net.Sync(); CheckPromotion();
        net.Until(() => net.World.Find(net.Ships[2]).hold); net.Sync(); Replace(); net.WaitJoin(fresh); net.Sync(); CheckFresh();
        net.Order(fresh, new Order { op = "move", x = .7f }); net.Until(() => fresh.Moves == 1); net.Sync();
        Need(fresh.Game.Self.x > 0, "fresh replacement did not move");
        ResumeAtCap(); net.Until(() => blocked.Game.NoticeId > 0 || blocked.Game.Id != 0); net.Sync(); CloseBlocked();
        net.Until(() => blocked.End > 0); ReleaseFresh(); net.Until(() => fresh.End > 0); Resume(); net.WaitJoin(resumed);
        net.Sync(); CheckReturn(); net.Until(() => resumed.Game.NoticeId > 0 && !net.World.Find(net.Ships[2]).hold);
        net.Sync(); net.MatchWorld();
        return new() { ["summary"] = new { frame = net.World.frame, humans = net.Host.Connections + 1,
            denials = new[] { denied.Game.Notice, blocked.Game.Notice }, fresh = fresh.Id, successor = mate.Id } };
    }
}
