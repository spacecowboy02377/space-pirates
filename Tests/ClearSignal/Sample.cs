using System;
using System.Linq;
using Solar;

// Policy probe only, not wired into either HUD. Capture at the refusal source:
// host for a denied order, local Instruments for wrong deck. The current Denied
// packet is text only; don't pretend its receipt time is the host's signal cursor.
readonly struct Pending {
    readonly int version, actor, hull, after, target;
    readonly string action;
    public Pending(Seat viewer, World origin, string action, int target = 0) {
        version = viewer.G.NoticeId; actor = viewer.Id;
        hull = World.On(origin.Player(actor)); after = origin.events.LastOrDefault()?.id ?? 0;
        this.action = action; this.target = target;
    }
    public bool CanDismiss(Seat viewer, World confirmed) =>
        viewer.G.NoticeId == version && viewer.Id == actor && Matches(confirmed);
    public bool Matches(World confirmed) {
        var hand = confirmed.Player(actor);
        if (hand == null || World.On(hand) != hull) return false;
        foreach (var e in confirmed.events) {
            if (e.id <= after || e.ship != hull) continue;
            if (action == "dock" && e.kind == "dock" && e.text.StartsWith(Service, StringComparison.Ordinal)) return true;
            if (e.who != actor) continue;
            if (action == "wrong deck" && e.victim == target && (e.kind is "bullet" or "cutlass")) return true;
            if (e.kind != "buy") continue;
            if (action == "buy" && e.text == World.Goods[target] + " fitted") return true;
            if (action == "quest" && (e.text == "Contract signed" || e.text.StartsWith("Prize exchanged for ", StringComparison.Ordinal))) return true;
        }
        return false;
    }
    const string Service = "Anchorage • repairs and supplies • +";
    static string Tag(int id) => id < 0 ? "B" + -(long)id : "P" + id;
    // Replace the existing rail text, never append a second success or edit ShipLog's input.
    public static string Rail(Signal e) {
        if (e.who != 0 && e.victim != 0 && (e.kind is "bullet" or "cutlass"))
            return $"{Tag(e.who)} hit {Tag(e.victim)}";
        if (e.kind == "buy" && e.who > 0) return $"P{e.who} · {e.text}";
        if (e.kind == "dock" && e.text.StartsWith(Service, StringComparison.Ordinal))
            return "Base " + e.text.Substring(Service.Length) + " · see Voyage log";
        return e.text;
    }
}
