using System;
using Solar;

static partial class Checks {
    // Real offline session, including use prompts, hands and dynamic repair geometry. No host or save I/O.
    static void Frames() {
        void Frame(string name, int hull, Room room, int steps = 0, bool damage = false) {
            var game = new GameSession();
            game.Begin(new Passage { design=hull, name="Rook", crew=4 });
            var ui = new Instruments(game);
            if (!game.Input(new Order { op="room", n=(int)room })) throw new Exception(name);
            for (int n=0; n<Math.Abs(steps); n++) {
                if (n%10 == 0) game.Input(new Order { op="move", z=Math.Sign(steps) });
                game.Tick();
            }
            if (damage) {
                var w = game.State;
                var ship = game.Vessel;
                var hole = w.Hit(ship,Area.Hull,6,contact:new V(4.6f,0,.1f));
                w.Hit(ship,Area.Hull,6,contact:new V(-4.6f,0,3.1f));
                if (!game.Input(new Order { op="patch", n=hole.id })) throw new Exception("cannot dispatch repair");
                for (int step=0; step<14; step++) game.Tick();
            }
            Console.WriteLine(Codec.Print(new {name, id=game.Id, world=game.State, ui=ui.View()}));
        }
        Frame("Below",2,Room.Cabin);
        Frame("Gundeck",5,Room.Cabin,-22);
        Frame("Forward",10,Room.Cabin,49);
        Frame("Pressure",24,Room.Cabin,damage:true);
        Frame("Deck",2,Room.Deck);
        Frame("Aft",5,Room.Deck,-36);
        Frame("Bow",10,Room.Deck,40);
        Frame("Rigging",24,Room.Deck,-18);
        Frame("Repair",24,Room.Deck,damage:true);
    }
}
