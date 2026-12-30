using Solar;

// Offline shots only. Flight's real commands, session clock, UI and serializer.
// Initial formation is controlled. No transport, saves, host or pre-authored bolts.
using var stream = new StreamWriter(args.Single());
foreach (string side in new[] {"day", "night"})
    for (int kind=0; kind<5; kind++) Take(side, kind, 1, true);
Take("day", 0, 1, false);
Take("day", 0, 3, false);
Take("day", 0, 2, true);
Take("day", 0, 3, true);
Take("curve", 1, 1, true);

void Take(string side, int kind, int lag, bool moving) {
    bool lance=kind==4, curve=side=="curve";
    var game = new GameSession();
    game.Begin(new Passage {name="Spar", design=curve?5:2, crew=4, raid=false});
    var w = game.State;
    var own = w.ships.Single();
    var other = w.Launch(2, "Crossing", curve?2:5, 4);
    var (s,t) = curve ? (other,own) : (own,other);
    var panel = new Instruments(game);
    var up = new V(-.41f,.84f,-.37f).Unit() * (side=="night" ? -1 : 1);
    s.p = up * 1160;
    s.f = new V(0,0,1).Plane(up).Unit();
    if (moving) { s.v=s.f*44; s.throttle=1; }
    t.p = s.At(lance ? 0 : curve ? -174 : -255, 0, lance ? 249 : moving ? 34 : 0);
    t.f = s.f.Plane(t.Up()).Unit();
    if (curve) { t.v=t.f*48; t.throttle=1; }
    int slot=lance ? -1 : 4;
    var hand=lance ? w.Captain(s.id) : w.people.First(h=>h.ship==s.id && h.room==Room.Gun);
    if (!lance && !w.Act(hand.id,new Order{op="room",n=(int)Room.Gun,m=slot})) throw new Exception("Post not manned");
    string key=$"{side}-{kind}-{lag}-{(moving ? "run" : "still")}";
    int fire=24-lag;
    for(int tick=0;tick<=(curve ? 127 : 33);tick++) {
        if (tick!=0) game.Tick();
        // A command immediately after a send is first seen three ticks later, not on the send itself.
        if (tick==fire && tick%3==0) Emit(null);
        if (tick==fire) {
            if(!w.Act(hand.id,new Order {op=lance?"special":"fire", n=t.id, m=(int)Area.Hull, k=kind,
                x=curve ? -.88f : 0, y=curve ? .45f : 0})) throw new Exception($"No launch: {key}");
        }
        if (tick<15) continue;
        var bolt=w.shots.SingleOrDefault(b=>b.owner==s.id);
        if (tick!=fire || tick%3!=0) Emit(bolt);
        void Emit(Bolt shot) {
            var packet = tick%3==0 ? new {world=w,ui=panel.View(),id=game.Id} : null;
            stream.WriteLine(Codec.Print(new {key, tick, fire, kind, slot, shooter=s.id,
                mount=World.Muzzle(s.design,slot), next=World.Muzzle(s.design,6),
                bolt=shot, packet}));
        }
        if (tick>=fire && bolt==null) break;
    }
}
