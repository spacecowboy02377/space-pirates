using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

sealed partial class Convoy {
    enum Defence { Active, Hold, Field }
    readonly HashSet<string> prompts=new HashSet<string>();
    // Diagnostic only. A run can finish even when the Trade instructions are misleading.
    void CheckCourseHint(Seat s,int node) {
        var trade=s.Panel(6);
        Need(!trade.canPilot && !trade.items.Any(x=>x.key.StartsWith("course:")),"helm override offered under orders");
        var text=trade.items.FirstOrDefault(x=>x.text.Contains("Enter to set course"))?.text;
        int order=s.S.order;
        string denial=s.Denied("course");
        var actual=W.Find(s.S.id);
        Need(actual.order==order && actual.nav==node,"blocked Enter changed the route");
        bool desert=s.Panel(5).items.Any(x=>x.key=="break");
        if(text==null && !(denial.Contains("desert") && !desert)) return;
        string detail=$"{s.H.name} ({trade.rankName}, {trade.pilotHint}) U: '{text}'; Enter: '{denial}'; J offers desert: {desert}";
        if(prompts.Add(detail)) Log("PROMPT "+detail);
    }
    void Depart() {
        Market(1); Sign(2);
        A.Press("dock"); B.Press("dock"); Tick();
        Need(seats.All(s=>!s.S.docked && s.H.contract==2) && B.S.leader==A.S.id,"cast off both crews");
    }
    void Plot(Deposit n,Seat miner,Seat captain,Seat watch,Ship npc) {
        A.Lock(n.id); B.Lock(n.id); miner.Lock(n.id);
        A.Click(5,"command:"+B.S.id); A.Press("course"); Tick();
        Need(A.S.nav==n.id && B.S.nav==n.id && B.S.order==n.id && !B.S.deserter,"shared destination missing");
        CheckCourseHint(B,n.id); CheckCourseHint(miner,n.id);
        Log($"{miner.H.name} on #{miner.S.id}: {miner.Panel(6).route}; {captain.H.name}+{watch.H.name} defend vs #{npc.id} {npc.name}");
        captain.Lock(npc.id); captain.Click(3,"area:"+(int)Area.Hull); watch.Lock(npc.id);
        if(watch.H.room!=Room.Lookout) watch.Press("look");
        Tick();
        Need(watch.H.room==Room.Lookout && captain.S.id==watch.S.id && miner.S.id!=watch.S.id,"wrong watch");
    }
    void AlliedLock(Seat watch,Seat miner,Ship npc,Deposit n) {
        int ammo=watch.S.ammo; int shots=W.shots.Count;
        watch.Lock(miner.S.id);
        var friendly=watch.View;
        Need(friendly.friendly && friendly.distance<64 && !watch.Panel(5).items.Any(x=>x.key.StartsWith("board:")),"allied hull not identified");
        watch.Denied("primary"); watch.Denied("board");
        Need(W.Find(watch.S.id).ammo==ammo && W.shots.Count==shots && W.Player(watch.H.id).aboard==0,"friendly attack or boarding");
        watch.Lock(n.id);
        var trade=watch.Panel(6);
        Need(trade.distance<=54 && watch.S.v.Length()<=8 && trade.details.Contains("Claimed") && !trade.items.Any(r=>r.key=="mine"),"misleading allied claim");
        string denial=watch.Denied("mine");
        Need(denial.Contains("claimed") && n.owner==miner.S.id && miner.View.fraction>0 && W.Player(watch.H.id).mine==0,"interrupted or joined allied cutter");
        Log($"{friendly.distance:F1}m separation: '{friendly.sightNote}', fire/board refused. M on ally's #{n.id}: '{denial}'");
        watch.Lock(npc.id);
    }

    // This records observations, never a reference to a mutable snapshot. A single
    // missile in flight and only the escort field up let us attribute a deflection.
    sealed class Result {
        public int finish,missileFrame,resolveFrame,deflected,rounds,fields,incoming,lances;
        public V missilePosition,missileVelocity;
        public float hull,air,escortHull,escortAir;
        public string resolution;
    }
    void Intercept(Seat miner,Seat watch,Ship npc,Result result,int tail) {
        if(result.missileFrame==0 || result.resolveFrame!=0) return;
        var resolution=W.events.FirstOrDefault(e=>e.id>tail && e.ship==npc.id &&
            (e.text=="Shot deflected" || e.kind=="impact" && e.text.StartsWith("Missile · ")));
        if(resolution==null) return;
        result.resolveFrame=resolution.frame; result.resolution=resolution.text;
        if(resolution.text=="Shot deflected") {
            Need(watch.S.shield>0 && miner.S.shield==0 && W.ships.Count(x=>x.shield>0)==1,"ambiguous field");
        }
        Log($"Missile on #{miner.S.id} f{result.missileFrame} -> f{resolution.frame}: {result.resolution}; fields escort/target {watch.S.shield:F1}/{miner.S.shield:F1}s");
    }
    void Watch(Seat miner,Seat captain,Seat watch,Ship npc,Defence defence,Result result,ref bool marked) {
        float gap=V.Distance(watch.S.p,npc.p);
        if(!npc.Lost() && defence==Defence.Active) {
            if(!marked && gap<390) { watch.Secondary("spot"); marked=true; }
            if(gap<300) {
                Need(captain.ui.Target==npc.id,"lost hostile lock");
                if(captain.S.special==0) { captain.Press("primary"); result.lances++; }
                if(captain.S.focus==0 && npc.mode==Mode.Sailing) captain.Secondary("volley");
            }
        }
        if(defence==Defence.Active && watch.game.State.shots.Any(x=>x.owner==npc.id) && watch.S.flares>0 && watch.S.rearm==0) watch.Press("flare");
        // Both comparison runs hold their guns. Only one adds L at 11 s of cutting.
        if(defence==Defence.Field && miner.H.mine!=0 && miner.View.fraction==.55f) {
            Need(watch.S.shield==0 && miner.S.shield==0,"pre-existing field");
            watch.Click(3,"flare");
            Log($"{watch.H.name} L only, cutter at {100*miner.View.fraction:F0}%, gap {V.Distance(watch.S.p,miner.S.p):F1}m");
        }
    }
    Result Cut(int node,bool swap,Defence defence) {
        var n=W.nodes.Single(x=>x.id==node);
        var miner=swap?D:C; var captain=swap?A:B; var watch=swap?C:D;
        var npc=W.ships.Where(x=>x.ai && !x.Lost()).OrderBy(x=>V.Distance(n.p,x.p)).First();
        Need(n.gold && n.cool==0 && n.owner==0 && npc.leader==0 && W.Captain(npc.id).bot,"Raid opponent or seam missing");
        if(node!=6) { if(miner.H.room==Room.Lookout) miner.Press("cabin"); Tick(); }
        Plot(n,miner,captain,watch,npc);
        var wallet=Wallets(); int ore=miner.S.gold,other=miner.S.cargo,guard=Hold(watch.S),ammo=watch.S.ammo,charges=watch.S.flares;
        var jobs=seats.Select(x=>x.H.progress).ToArray();
        int minerAmmo=miner.S.ammo;
        int start=0,deadline=Frame+100*30;
        bool marked=false,checkedLock=false;
        var result=new Result();
        var incoming=new HashSet<int>();
        while(Frame<deadline && n.cool==0) {
            if(start==0 && miner.View.distance<=54 && miner.S.v.Length()<5) {
                miner.Click(6,"mine"); start=Frame;
                Need(n.owner==miner.S.id,"M rejected");
                Log($"{miner.H.name} started #{n.id}: {n.duration}s / {n.worth} cr");
            }
            if(start!=0 && Frame>start) {
                Need(miner.H.mine==node && n.owner==miner.S.id && miner.View.activity=="Extract gold","cut interrupted");
                if(!checkedLock && Frame>=start+45) { AlliedLock(watch,miner,npc,n); checkedLock=true; }
            }
            int tail=W.events.Last().id;
            foreach(var bolt in W.shots.Where(x=>x.owner==npc.id && incoming.Add(x.id))) {
                if(defence==Defence.Active || bolt.kind!=1 || bolt.target!=miner.S.id || result.missileFrame!=0) continue;
                Need(W.shots.Count(x=>x.owner==npc.id)==1,"ambiguous missile");
                result.missileFrame=Frame; result.missilePosition=bolt.p; result.missileVelocity=bolt.v;
            }
            Watch(miner,captain,watch,npc,defence,result,ref marked);
            int cargo=npc.cargo,gold=npc.gold;
            Tick();
            Need(!A.S.Lost() && !B.S.Lost() && B.S.leader==A.S.id && !B.S.deserter,"alliance or crew lost");
            Intercept(miner,watch,npc,result,tail);
            foreach(var e in W.events.Where(x=>x.id>tail)) {
                if(e.ship==npc.id && e.text=="Shot deflected") result.deflected++;
                if(e.ship==watch.S.id && e.text.StartsWith("Salvaged ")) {
                    Need(npc.Lost() && n.owner==miner.S.id && miner.S.gold==ore && miner.S.cargo==other,"not an isolated escort kill during extraction");
                    int gained=Hold(watch.S)-guard;
                    Need(gained==(cargo+105)/4+gold/4 && Hold(npc)==0 && gained==(node==6?53:72),"wrong NPC salvage");
                    Log($"{e.text} during cut: NPC cargo/gold {cargo}/{gold} -> #{watch.S.id} +{gained} salvage, #{miner.S.id} +0");
                }
            }
        }
        Sync();
        Need(start>0 && checkedLock && Frame-start==n.duration*30 && n.cool>0 && n.owner==0 && miner.H.mine==0,"no uninterrupted full cut");
        Need(miner.S.gold==ore+n.worth && miner.S.cargo==other && Wallets().SequenceEqual(wallet),"payout crossed hulls or banked early");
        Need(seats.All(s=>s.H.contract==2) && seats.Select((s,i)=>s.H.progress==jobs[i]+(s.S.id==miner.S.id?1:0)).All(ok=>ok),"job not local to extracting hull");
        result.finish=Frame; result.incoming=incoming.Count;
        result.hull=miner.S.hull; result.air=miner.S.air; result.escortHull=watch.S.hull; result.escortAir=watch.S.air;
        result.rounds=ammo-watch.S.ammo; result.fields=charges-watch.S.flares;
        Need(result.incoming>0 && miner.S.ammo==minerAmmo,"unexpected opposition or miner gunfire");
        if(defence==Defence.Active) {
            Need(marked && result.lances>0 && result.rounds>0 && result.deflected>0 && npc.Lost() && Hold(watch.S)-guard==(node==6?53:72),"escort did not engage and salvage");
        } else Need(result.lances==0 && result.rounds==0 && Hold(watch.S)==guard && !npc.Lost(),"comparison changed guns or rewards");
        Log($"#{node} {defence}: miner hull/air {result.hull:F2}/{result.air:F2}; escort {result.escortHull:F2}/{result.escortAir:F2}; incoming {result.incoming}, escort lance/round/field/deflections {result.lances}/{result.rounds}/{result.fields}/{result.deflected}");
        Log($"Holds Ash/Birch {Hold(A.S)}/{Hold(B.S)}; Gold progress Ash/Birch/Cedar/Dune {string.Join("/",seats.Select(s=>s.H.progress))}; wallets unchanged");
        return result;
    }
    void InspectTransfer() {
        foreach(var s in seats) {
            s.Lock(s.S.id==A.S.id?B.S.id:A.S.id);
            Need(s.View.friendly && s.View.distance<64,"not alongside an ally");
            string Actions(int tab)=>string.Join(",",s.Panel(tab).items.Where(x=>x.key!="")
                .Select(x=>x.key.Split(':')[0]).Distinct());
            Log($"{s.H.name} alongside with {Hold(s.S)} in hold. J: {Actions(5)}; U: {Actions(6)}");
        }
    }
}
