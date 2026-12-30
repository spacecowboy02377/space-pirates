using System.Linq;
using Solar;

sealed partial class Battle {
    // Grey captures Blue while Red remains aboard. Its new escort then counterboards Red.
    // Taking Grey should end the now-friendly boarding in the other direction as well.
    void Allegiance(string settlement) {
        Board(red[0],G); Do(red[0],"room",(int)Room.Cabin); Board(blue[0],G);
        Repair(); Do(host,"special",B.id,(int)Area.Drive); Tick(15);
        Board(grey[1],B); Do(blue[0],"yield"); Do(host,"accept",B.id);
        Do(host,"appoint",B.id,blue[0].Id); Do(host,"command",B.id,0);
        Tick(546);
        Do(host,"special",R.id,(int)Area.Drive); Tick(15);
        Check(R.mode==Mode.Drifting,$"red disable: {R.mode} {R.hull} {W.Loss(R,Area.Drive)}");
        Do(blue[0],"course",R.id);
        for(int n=0;n<150&&!W.CanBoard(B,R);n++)Tick();
        Check(W.CanBoard(B,R),$"blue unable to approach {V.Distance(B.p,R.p)}");
        Board(blue[0],R); Do(blue[0],"room",(int)Room.Cabin);
        Repair(R,red[1]);
        Check(V.Distance(G.p,R.p)<64 && B.leader==G.id && W.Opposed(H(red[0]),H(blue[0])),"need hostile escort before takeover");
        Do(red[0],"room",(int)Room.Deck); Down(red[0],host); Do(red[0],settlement,G.id);
        Check(B.leader==R.id && !W.Opposed(H(red[0]),H(blue[0])),"blue not inherited");
        Do(red[0],"course",-1); Tick(1050);
        Check(R.combat==0 && V.Distance(R.p,Orbit.Port())<=99 && World.Helm(H(red[0]),R),"need an otherwise dockable flagship");
        var guest=H(blue[0]); var guard=H(red[2]);
        if(guest.aboard==R.id) {
            Check(guest.hp>0 && guest.room==Room.Cabin && guard.room==Room.Cabin && World.Armed(guard,guest) &&
                  W.people.Count(h=>h.aboard!=0)==1,"need one friendly in the cabin");
            Do(red[2],"strike",guest.id,k:1,deny:true);
        }
        int before=red[0].NoticeId; red[0].Input(new Order{op="dock"});
        if(!R.docked) {
            Check(guest.aboard==R.id && red[0].NoticeId>before,"unrelated docking failure");
            // Positive control: no new tick, change of range, repair or cooldown.
            Withdraw(blue[0],B); Do(red[0],"dock");
            Check(R.docked,"still blocked after return");
            Check(false,$"allied #{guest.id} pinned flagship #{R.id} after {settlement}; strike and dock denied, B return unblocked dock same frame");
        }
        Home(blue[0],B);
    }
}
