using System;
using System.Linq;
using Solar;

sealed partial class Chain {
    // Enlist into an ordinary injured hired watch, not a disconnected human's reserved berth.
    void NewWatch(bool fatal) {
        var watch = Crew.Single(h => h.bot && h.rank==1);
        var hand = Crew.Single(h => h.bot && h.rank==0);
        Order(Cap, "assist"); // retain manual repairs while the two hired hands repel
        Drive(foe, Home);
        Order(foe,"board",Home.id);
        Wait(() => watch.room==Room.Deck && hand.room==Room.Deck, 12, "watch defence");
        Hit(foe, watch);
        int former=watch.id;
        var officer=Add("Quill");
        Require(officer.rank==1 && officer.hp==watch.hp && Math.Abs(officer.hp-110.4f)<.001f &&
                W.Player(former)==null && officer.room==Room.Cabin, "injured officer berth reset or wrong recruit");
        Tick(24);
        Hit(foe, hand);
        if (fatal) {
            Tick(24); Hit(foe,hand);
            Tick(24); Hit(foe,hand);
            Require(hand.hp==0 && hand.respawn==11, "hired hand should be recovering");
            Tick(36);
        }
        float before=hand.hp, remaining=hand.respawn;
        int past=hand.id;
        var recruit=Add("Fern");
        Require(W.Player(past)==null && recruit.rank==0 && recruit.hp==before && recruit.respawn==remaining &&
                recruit.delay==hand.delay && recruit.credits==250 && recruit.kills==0, "new hand healed or lost berth state");
        Ranks(4);
        Note($"signed into injured berths: officer={officer.hp:F1}/160, hand={recruit.hp:F1}/120, remaining medbay={remaining:F2}s");
        if (fatal) {
            Order(recruit,"room",(int)Room.Deck,allow:false);
            Order(recruit,"mutiny",allow:false);
        }
        Order(foe,"return");
        var drive=W.holes.Single(b=>b.ship==Home.id);
        Station(officer,Room.Deck); Order(officer,"patch",drive.id);
        Wait(() => drive.done!=0, 200, "injured new officer launch");
        Station(officer,Room.Cabin);
        if (fatal) {
            Require(recruit.hp==0, "early medbay exit");
            Wait(() => recruit.hp>0, 330, "new recruit recovery");
            Require(recruit.hp==120 && recruit.room==Room.Cabin, "new hand recovered at wrong rank or post");
        }
        Station(recruit,Room.Lookout,2);
        Order(recruit,"spot",rival.id);
        Require(rival.spot>0 && recruit.hp>0, "lookout did not function");
        Wait(() => Home.mode==Mode.Sailing && Home.combat==0, 1010, "damaged watch service");
        NoCommand(officer); NoCommand(recruit);
        Require(officer.hp==watch.hp && recruit.hp==(fatal?120:before) && officer.tank==officer.TankSize(),
                "repair, oxygen refill or waiting healed non-fatal injuries");
        Order(Cap,"dock"); Ranks(4);
        Require(officer.hp==160 && recruit.hp==120 && Crew.All(h=>h.credits==250), "port recovery or unearned pay");
        Note($"officer repaired, hand marked rival, dock restored wounds to {officer.hp}/{recruit.hp} HP");
    }
}
