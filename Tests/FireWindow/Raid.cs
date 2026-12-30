using System;
using System.Linq;
using Solar;

// Unmodified Raid start: no placement, timer, frame, weather or AI changes. No helm orders.
static class Raid {
    public static object First(int design,int delay) {
        var captain=new GameSession();var guest=new GameSession();
        captain.Begin(new Passage{name="Harbour",design=design,crew=4,raid=true});
        captain.Send=(_,b)=>guest.Receive(0,b);
        guest.Send=(_,b)=>captain.Receive(17,b);
        guest.Request(new Passage{name="Beacon",join=-1,design=design,crew=4});
        var watch=new Instruments(guest);watch.Press("look:2");
        var w=captain.State;var own=captain.Vessel;
        Bolt shot=null;
        while(w.frame<1200 && shot==null) {
            captain.Tick();shot=w.shots.FirstOrDefault(b=>b.target==own.id);
        }
        if(shot==null) throw new Exception("No Raid opening fire");
        var ui=watch.View();var s=guest.State;int start=w.frame;
        if(guest.Self.room!=Room.Lookout || s.frame!=start || !s.shots.Any(b=>b.id==shot.id) || ui.locked!=shot.owner)
            throw new Exception("Raid first packet did not track an incoming round");
        object cue1=Trial.Cue(guest,ui),cue2=null;
        byte[] key=null;
        guest.Send=(_,b)=>key=b;
        if(delay>=0)watch.Press("flare");
        var launch=s.events.Last(e=>e.ship==shot.owner && e.frame==start);
        int end=-1;
        while(w.frame-start<=Math.Max(0,delay) || w.shots.Contains(shot)) {
            if(w.frame-start==delay)captain.Receive(17,key);
            captain.Tick();
            if(w.frame==start+3)cue2=Trial.Cue(guest,watch.View());
            if(!w.shots.Contains(shot) && end<0)end=w.frame-start;
            if(w.frame-start>110)throw new Exception("Raid opening round not resolved");
        }
        if(own.flares!=(delay<0?6:5))throw new Exception("Unexpected Raid charge count");
        bool hit=w.holes.Any(h=>h.ship==own.id);
        bool screen=w.events.Any(e=>e.ship==shot.owner && e.kind=="flare" && e.who==shot.gunner);
        if(hit && screen)throw new Exception("Ambiguous Raid receipt");
        return new {design,attacker=w.Find(shot.owner).design,kind=shot.kind,start,launch.text,
            metres=MathF.Round(ui.distance,2),delay,own.flares,hit,screen,end,cue1,cue2};
    }
}
