using System;
using System.Linq;
using Solar;

sealed partial class Battle {
    string At(Hand h) => $"{h.room}({h.x:F2},{h.z:F2})";
    string Stations() => $"+{Age}t {string.Join(' ',theirs.Select((p,i)=>$"D{i}:{At(p)}"))}";
    string Chase() {
        Disable();
        var h=ours[0]; var hand=theirs[3];
        Board(h);
        int ammo=rival.ammo;
        Need(ammo==69 && Home.ammo==70 && W.events.Any(e=>e.who==theirs[1].id && e.text.StartsWith("Battery")), "real opening volley");
        var job=W.holes.Single(b=>b.ship==rival.id && b.zone==Area.Drive);
        string start=$"A0:{At(h)} {Stations()}";
        Tick(3);
        Need(theirs[1].walk==job.id && Cap.room==Room.Deck && hand.room==Room.Deck,"repair route vs defence");
        string spread=Stations();
        float z=hand.z;
        for (int i=0; i<5; i++) { Move(h,0,1); Tick(12); }
        Near(h.z,15.4f,"bow limit");
        Need(hand.z>z+9 && Range(hand,h)>4.8f && Range(Cap,h)>4.8f,"no pursuit or test failed to open range");
        Need(!Act(h,"strike",Cap.id),"long sword");
        string run=$"A0:{At(h)} {Stations()}";
        Tick(21);
        Need(hits.Any(e=>e.who==hand && e.weapon=="cutlass" && e.age>63) && Range(hand,h)<=4.8f,"guard never closed");
        Expect(hits.Any(e=>e.who==Cap && e.weapon=="bullet" && e.range>4.8f),"no ranged answer");
        Need(theirs[1].job==job.id && job.worker==theirs[1].id && rival.ammo==ammo,"lost deployment / spent battery ammo");
        int atWithdrawal=rival.ammo;
        float suit=Cap.tank;
        Need(suit<30 && suit>26,"no suit use on defence");
        string end=Summary();
        Do(h,"return"); Tick(6);
        Need(Cap.room==Room.Helm && Cap.z==-10 && (hand.room==Room.Cabin||hand.room==Room.Gun) && rival.mode==Mode.Drifting,"did not stand down: "+Stations());
        string released=Stations();
        int count=hits.Count;
        while (rival.mode==Mode.Drifting && Age<660) Tick();
        Need(hits.Count==count && rival.mode==Mode.Sailing && W.Loss(rival,Area.Drive)==0 && Cap.tank==30,"repair/air/stand down");
        return $"{start}; {spread}; {run}; {end} | {Hits()}; {released}; repair +{Age}t, ammo at landing/withdrawal/repair {ammo}/{atWithdrawal}/{rival.ammo}, skipper suit {suit:F2}->{Cap.tank:F2}s";
    }
    string Below(bool split) {
        Disable(); var lower=ours[0]; var upper=ours[1];
        Board(lower); Do(lower,"room",(int)Room.Cabin);
        if (split) Board(upper);
        Need(!Act(lower,"strike",Cap.id,k:1),"cross-deck shot");
        Tick(84);
        Need(theirs[2].room==Room.Cabin && theirs[3].room==Room.Cabin && GuardHits>=2,"below-deck guard");
        Need(hits.All(e=>e.who==Cap ? e.victim==upper : e.victim==lower),"wrong victim/deck");
        if (split) Expect(CaptainHits>0 && upper.hp<160,"below-deck decoy hid exposed officer");
        else Need(CaptainHits==0,"skipper fired through deck");
        string result=$"A0:{At(lower)}{(split?" A1:"+At(upper):"")}; {Stations()}; {Summary()} | {Hits()}";
        if (split) Do(upper,"return");
        Do(lower,"return"); Tick(6);
        Need(Cap.room==Room.Helm && rival.mode==Mode.Drifting,"crew stayed outside");
        Board(lower); int replies=hits.Count;
        Tick(40);
        Need(rival.mode==Mode.Drifting && hits.Count==replies,"stale surrender or instant reattack on return");
        Tick(12);
        Expect(hits.Count==replies+1 && hits.Last().who==Cap && hits.Last().victim==lower,"fresh response missing");
        return result+$"; reboard through +{Age}t: {hits.Count-replies} new hits";
    }
    string Control() {
        Disable(); var hand=ours[3]; var mate=ours[1];
        Board(hand); Board(mate);
        Need(!Act(hand,"strike",Cap.id,k:1) && !Act(Cap,"strike",hand.id),"rank / 14 m helm");
        // Move an actual human-controlled defender onto the bot's anchor. No stat or coordinate edits.
        Do(Cap,"room",(int)Room.Deck); Move(Cap,-1.55f/2.2f,1.35f/2.2f); Tick(11); Move(Cap,0,0);
        Near(Cap.x,-1.55f,"manual X"); Near(Cap.z,1.35f,"manual Z");
        float reach=Range(hand,Cap);
        Need(!Act(hand,"strike",Cap.id,k:1) && !Act(mate,"strike",hand.id,k:1),"unranked sidearm or friendly fire");
        Strike(Cap,hand,false); Strike(mate,Cap,true);
        Tick(20); Need(!Act(mate,"strike",Cap.id),"short pistol recovery");
        Tick(); Strike(mate,Cap,false);
        Tick(3); Need(!Act(Cap,"strike",hand.id,k:1),"short blade recovery");
        Tick(); Strike(Cap,hand,true);
        Near(hand.hp,3.75f,"captain weapon damage"); Near(Cap.hp,165,"officer weapon damage");
        Do(Cap,"yield"); Tick(27);
        Need(hits.Count==0 && !Act(hand,"strike",Cap.id) && !Act(Cap,"strike",hand.id),"violated ceasefire");
        Need(!Act(mate,"accept",rival.id),"mate accepted terms");
        Do(ours[0],"accept",rival.id);
        Need(Home.claims==1 && rival.mode==Mode.Prize,"human settlement");
        return $"same anchor {reach:F2}m: hand 120->3.75, captain 240->165; pistol/blade ready 21/25t; captain yielded, no late hits, +{Home.cargo}";
    }
    string Attack(int first, bool pair=false) {
        Disable();
        var party=ours.Skip(first).Take(pair?2:1).ToArray();
        foreach (var h in party) Board(h);
        if (pair) { Move(party[0],-1,0); Move(party[1],1,0); }
        Tick(6);
        foreach (var h in party) { Move(h,0,0); Need(Range(h,Cap)<4.8f,"spread"); }
        int swings=0;
        while (Age<240 && party.Any(h=>h.aboard!=0) && rival.mode==Mode.Drifting) {
            foreach (var h in party.Where(p=>p.hp>0 && p.delay==0)) {
                Strike(h,Cap,pair); swings++;
                if (rival.mode==Mode.Surrendered) break;
            }
            if (rival.mode==Mode.Drifting) Tick();
        }
        string result=$"{swings}x{(pair?"pistol":"blade")}; {Summary()} | {Hits()}";
        Expect(CaptainHits>0,"no captain strike");
        bool shaken=rival.design==5||rival.design==24;
        bool taken=rival.mode==Mode.Surrendered;
        Expect(taken==(pair || first==1 && shaken),"incorrect engagement outcome");
        if (taken) {
            Need(party.Any(h=>h.hp>0 && h.aboard==rival.id) && Home.claims==0, "invalid terms");
            Do(ours[0],"accept",rival.id);
            Need(Home.claims==1 && Home.cargo==105 && rival.mode==Mode.Prize,"prize");
        } else Need(party.All(h=>h.hp==0 && h.aboard==0) && Home.claims==0,"unresolved assault");
        return result;
    }
}
