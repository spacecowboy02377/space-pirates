using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static System.MathF;

static partial class Checks {
    // Unity TRS: scale, bank around local Z, then yaw around Y. Flight reflects X.
    static V Half(Fitting p) {
        float b = p.bank*PI/180, a = p.yaw*PI/180;
        float Along(float x, float y, float z) {
            float u = (x*Cos(b) + y*Sin(b))*p.w, v = (-x*Sin(b) + y*Cos(b))*p.h, w = z*p.d;
            return .5f * (Abs(v) + (p.pipe ? Sqrt(u*u+w*w) : Abs(u)+Abs(w)));
        }
        return new V(Along(Cos(a),0,Sin(a)), Along(0,1,0), Along(-Sin(a),0,Cos(a)));
    }
    static float Top(Fitting p) => p.y + Half(p).y;
    static bool Over(Fitting p, float x, float z, float radius = 0) {
        var e = Half(p);
        return Abs(x-p.x) <= e.x + radius && Abs(z-p.z) <= e.z + radius;
    }
    static void Hatches(List<Fitting> cabin, List<Fitting> deck) {
        var world = new World(); var ship = world.Launch(1,"Rook",2); var hand = world.Player(1);
        foreach (var room in new [] { Room.Cabin, Room.Deck }) {
            bool below = room == Room.Cabin;
            Require(world.Station(hand,ship,(int)room,0), "cannot reach " + room);
            var point = world.Nearby(hand,ship);
            var parts = below ? cabin : deck;
            Require(point.type == (below ? Touch.Up : Touch.Down), "incorrect prompt at hatch");
            var plate = parts.Single(p => p.tag == (below ? "grille" : "airlock"));
            Require(plate.x == point.at.x && plate.z == point.at.z, room + " hatch displaced");
            var local = parts.Where(p => Over(p,0,0,1.42f)).ToList();
            Require(local.All(p => Top(p) <= (below ? .12f : 2.12f)), room + " hatch exceeds boot / repair overlay clearance");
            foreach (int side in new[]{ -1, 1 }) {
                Require(local.Any(p => p.glow >= 1 && side*p.x > .56 && Convert.ToInt32(p.hex.Substring(4),16) - Convert.ToInt32(p.hex.Substring(0,2),16) > 90), room + " lacks luminous edge visible past avatar");
            }
        }
        var rungs = cabin.Where(p => p.tag == "ladder rung" && p.w >= .8f && p.d >= .1f && p.x == 0).ToList();
        Require(rungs.Count >= 5 && rungs.Select(p => p.z).Distinct().Count() == rungs.Count, "companionway needs spaced, boot-width cross treads");
        Require(cabin.Count(p => p.tag == "ladder rail" && p.d >= 2 && p.surface == "gold") == 2, "companionway continuous rails");
        Require(deck.Count(p => p.tag == "rose spoke" && p.surface == "gold") == 16, "paired compass points");
        Require(deck.Count(p => p.tag == "hatch dog" && Abs(p.x)+Abs(p.z) > 1) >= 4, "no visible hatch fastenings");
    }
}
