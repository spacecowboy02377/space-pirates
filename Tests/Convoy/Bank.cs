using System;
using System.Linq;
using Solar;

sealed partial class Convoy {
    void Bank(bool rotated) {
        int[] before=Wallets();
        int[] shares=rotated?new[]{193,119,193,119}:new[]{250,63,249,62};
        int[] jobs=rotated?new[]{175,175,175,175}:new[]{175,0,175,0};
        int[] expected=before.ToArray();
        Need(Hold(A.S)==shares[0]+shares[2] && Hold(B.S)==shares[1]+shares[3],"holds vs crew totals");
        Need(B.S.order==0 && B.S.leader==A.S.id,"order not retired on arrival/depletion");
        A.Press("home"); B.Press("home"); Tick();
        Need(A.S.nav==-1 && B.S.nav==-1,"P not available to both captains");
        Until(()=>Port(A.S)<=99 && Port(B.S)<=99,45,"both berths");
        Log($"At port: A/B {Port(A.S):F1}/{Port(B.S):F1}m; combat {A.S.combat:F1}/{B.S.combat:F1}s; O: {A.Denied("dock")}");
        Need(!A.S.docked && Wallets().SequenceEqual(before),"combat lock leaked pay");
        if(rotated) Need(B.S.combat==0,"miner inherited the guard's port timer");
        foreach(var captain in rotated?new[]{B,A}:new[]{A,B}) {
            int hull=captain.S.id;
            Until(()=>captain.S.combat==0,35,"combat lock #"+hull);
            Need(Port(captain.S)<=99 && !captain.S.docked,"left port before banking");
            Observe();
            captain.Press("dock"); Tick(); Sync(); Observe();
            for(int i=0;i<seats.Count;i++) if(seats[i].S.id==hull) {
                expected[i]+=shares[i]+jobs[i];
                var s=seats[i];
                Need(s.H.progress==0 && s.H.contract==(jobs[i]==0?2:0),"wrong contract settlement: "+s.H.name);
                var rows=s.Panel(8).items.Select(x=>x.text).ToArray();
                var row=rows.SingleOrDefault(x=>x.StartsWith("Your share "));
                Need(row==$"Your share {shares[i]} · Contract {jobs[i]} cr",s.H.name+" log: "+string.Join(" | ",rows));
                Log($"#{hull} {s.H.name}: {row}; wallet {before[i]} -> {s.H.credits} (+{s.H.credits-before[i]})");
            }
            Need(captain.S.docked && captain.S.ammo==70 && captain.S.flares==6 && captain.S.hull==100 && captain.S.air==100 && Hold(captain.S)==0,"service failed");
            Need(Wallets().SequenceEqual(expected),"paid the wrong human or other hull");
            Need(W.people.Where(p=>p.bot && p.ship==hull).All(p=>p.credits==250),"hired hands received pay");
            Log(W.events.Last(x=>x.ship==hull && x.kind=="dock").text);
        }
        A.Press("dock"); B.Press("dock"); Tick();
        Need(!A.S.docked && !B.S.docked,"cast off for replay");
        A.Press("dock"); B.Press("dock"); Tick(); Sync(); Observe();
        Need(A.S.docked && B.S.docked && Wallets().SequenceEqual(expected),"duplicate sale or contract on empty re-dock");
        Log("Empty redock, no additional pay: "+string.Join("/",Wallets()));
    }
    void Pending() {
        Market(1);
        foreach(var s in new[]{A,C}) Need(s.Panel(6).items.Any(x=>x.key=="quest:1"),"no job for paid miner");
        foreach(var s in new[]{B,D}) {
            var r=s.Panel(6);
            Need(s.H.contract==2 && s.H.progress==0 && !r.items.Any(x=>x.key.StartsWith("quest:")),"pure guard job incorrectly settled or replaced");
            Log(s.H.name+" at factor: "+string.Join(" | ",r.items.Where(x=>x.text.Contains("Gold run")).Select(x=>x.text+" "+x.sub))+"; no new quest");
        }
    }
    // Keep both crews, ships and contracts. The guard gets a turn at the cutter,
    // not a replacement job, a fresh character or an edit to the hold.
    void RecoverPending() {
        var before=Wallets();
        A.Press("dock"); B.Press("dock"); Tick();
        var n=W.nodes.Single(x=>x.id==30);
        Need(n.gold && n.cool==0 && n.owner==0,"recovery seam unavailable");
        A.Lock(n.id); B.Lock(n.id); D.Lock(n.id);
        A.Click(5,"command:"+B.S.id); A.Press("course"); C.Press("look"); Tick();
        Until(()=>D.View.distance<=54 && B.S.v.Length()<5,60,"former guard to free gold");
        D.Click(6,"mine"); Tick(n.duration*30); Sync();
        Need(n.cool>0 && B.S.gold==n.worth && B.H.progress==1 && D.H.progress==1 && Hold(A.S)==0
            && V.Distance(A.S.p,B.S.p)<64 && Wallets().SequenceEqual(before),"recovery extraction or escort");
        A.Press("home"); B.Press("home"); Tick();
        Until(()=>Port(A.S)<=99 && Port(B.S)<=99 && A.S.combat==0 && B.S.combat==0,90,"recovery home");
        A.Press("dock"); B.Press("dock"); Tick(); Sync();
        var pay=Wallets().Zip(before,(now,old)=>now-old).ToArray();
        Need(pay.SequenceEqual(new[]{0,332,0,332}) && seats.All(s=>s.H.contract==0 && s.S.docked),"former escort gold settlement");
        Log($"Recovery #{n.id}: Birch+Dune delivered {n.worth}, mining shares +157 and contract +175 each; Ash/Cedar +0; deltas {string.Join("/",pay)}");
        Market(1); Sign(1);
    }
    void Refit() {
        Market(-1);
        A.Click(6,"buy:1"); B.Click(6,"buy:3"); Tick(); Sync();
        Need(A.S.plates==1 && A.S.level==0 && B.S.plates==0 && B.S.level==1 && C.S.plates==1 && D.S.level==1,"refit crossed hulls");
        Need(Wallets().SequenceEqual(new[]{763,554,873,544}),"plating/coil buyer attribution");
        Walk(1,0,3);
        C.Click(6,"buy:4"); D.Click(6,"buy:4"); Tick(); Sync();
        Need(C.H.kit==1 && D.H.kit==1 && A.H.kit==0 && B.H.kit==0 && Wallets().SequenceEqual(new[]{763,554,788,459}),"suit attribution");
        Log("Plating -110 / coils -165 / suit -85 / suit -85; balances "+string.Join("/",Wallets()));
        Walk(1,0,3); Sign(1);
        A.Press("dock"); B.Press("dock"); Tick(); Sync();
        A.Press("ore");
        var n=W.nodes.Single(x=>x.id==A.ui.Target);
        Need(!n.gold && n.cool==0 && n.owner==0,"nearest lock was not fresh iron");
        A.Click(5,"command:"+B.S.id); A.Press("course"); Tick(); Sync();
        Need(A.S.nav==n.id && B.S.order==n.id && B.S.nav==n.id && seats.All(x=>x.H.contract==1 && !x.S.docked),"next job or route failed");
        Log($"Both hulls underway on fresh Iron run #{n.id}, four active contracts");
    }
}
