using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Solar;

static partial class ContractSwitch {
    static void TwoSlots(string folder) {
        string first,other;
        using (var free=new Voyage(folder,false,2)) {
            free.Buy(1); free.Buy(4); free.Sign(3); first=free.Entry;
            var backup=Backup(folder,2);
            string reason="";
            try { using var duplicate=new Voyage(folder,true,2); }
            catch (InvalidOperationException e) { reason=e.Message; }
            Check(reason.Contains("already in use"),"second solo writer was not refused: "+reason);
            Console.WriteLine("  Duplicate: "+reason);
            using var distinct=new Voyage(folder,true,5);
            Check(distinct.H.contract==0 && distinct.H.credits==250 && distinct.S.plates==0,"other design inherited first");
            distinct.Buy(2); distinct.Sign(1); other=distinct.Entry;
            Check(first==Primary(folder,2) && backup==Backup(folder,2),"second selection touched first slot");
        }
        using var replay=new Voyage(folder,true,2,crew:12);
        using var second=new Voyage(folder,false,5,crew:3);
        replay.Dock(); second.Dock();
        Check(replay.Entry==first && second.Entry==other,"designs or starting purses mixed on relaunch");
        Console.WriteLine($"  Independent relaunch: #02 ({replay.H.credits} cr, job {replay.H.contract}), #05 ({second.H.credits} cr, job {second.H.contract})");
    }

    static void PrivateCrew(string folder) {
        string solo;
        using (var v=new Voyage(folder,true)) {
            v.Buy(1); v.Buy(4); v.Sign(3); solo=v.Entry;
        }
        var path=PathFor(folder,2);
        byte[] original=File.ReadAllBytes(path),backup=File.ReadAllBytes(path+".bak");
        using (var host=new Voyage(null,false)) {
            // Only GameSession's in-process hello, orders and compressed snapshots are used here.
            var clients=new Dictionary<int,GameSession>();
            host.G.Send=(id,packet)=>clients[id].Receive(0,packet);
            GameSession Join(int peer,int berth,string resume=null) {
                var guest=new GameSession(); clients.Add(peer,guest);
                guest.Send=(_,packet)=>host.G.Receive(peer,packet);
                guest.Request(new Passage{name="Rook",join=berth,crew=4,design=2,raid=true,resume=resume});
                Check(guest.Self!=null && !guest.Hosting && !guest.State.raiders,"private join: "+guest.Notice);
                return guest;
            }
            void Walk(GameSession guest,Instruments panel,int stall) {
                panel.Press("market");
                for (int i=0;i<4;i++) {
                    guest.Input(new Order{op="move",x=stall-1,z=1}); host.Tick(12);
                }
                Check(World.Vendor(guest.Self)==stall,"guest at wrong stall");
            }
            Check(host.H.credits==250 && host.H.contract==0 && host.S.plates==0 && host.H.kit==0,"private host inherited solo");
            host.Buy(2); host.Sign(1);
            var mate=Join(7,-1);
            Check(mate.Self.credits==250 && mate.Self.contract==0 && mate.Vessel.id==host.S.id && mate.Vessel.rig==1,"private berth mixed solo and shared refits");
            var panel=new Instruments(mate);
            Walk(mate,panel,1); panel.Press("buy:5"); host.Tick(3);
            Walk(mate,panel,2); panel.Press("quest:2"); host.Tick(3);
            Check(mate.Self.blade==1 && mate.Self.credits==150 && mate.Self.contract==2 && host.H.contract==1 && host.H.blade==0,"crew jobs/gear merged");
            host.G.Disconnect(7);
            var again=Join(8,-1,mate.Resume);
            Check(again.Id==mate.Id && again.Self.contract==2 && again.Self.credits==150 && again.Self.blade==1,"private rejoin reset gear or job");
            host.Dock();
            int ore=Extract(host,1);
            host.Press("home");
            host.Until(()=>host.S.nav==0 && V.Distance(host.S.p,Orbit.Port())<=99,Hz*45,"private return");
            host.Dock(); host.Tick(3);
            Check(host.H.credits==250-World.Prices[2]+ore/2+175 && host.H.contract==0 && again.Self.credits==150+ore/2 &&
                again.Self.contract==2 && again.Self.progress==0,"shared cargo was confused with a personal reward");
            var rival=Join(9,0);
            Check(rival.Vessel.design==host.S.design && rival.Vessel.id!=host.S.id && rival.Vessel.rig==0 && rival.Self.credits==250 &&
                rival.Self.contract==0 && host.W.HasPrizeOpponent(host.S),"second private #02 inherited host refits or contract");
            Console.WriteLine($"  Private #02 host: {host.H.credits} cr, guest: {again.Self.credits} cr job={again.Self.contract}, rival #02: {rival.Self.credits} cr");
        }
        Check(original.SequenceEqual(File.ReadAllBytes(path)) && backup.SequenceEqual(File.ReadAllBytes(path+".bak")),"private play touched solo files");
        using var back=new Voyage(folder,false);
        back.Dock(); Check(back.Entry==solo,"private progress applied to solo");
        Console.WriteLine("  Restored solo, both files unchanged: "+back.Entry);
    }
}
