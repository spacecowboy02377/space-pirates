using System;
using System.Linq;
using Solar;

static partial class Muster {
    enum Timing { BeforeSnapshot, AfterSnapshot, Redrawn, PinnedOrder, Rejoined }
    static void ChangingCrew() {
        Console.WriteLine("--- Changing crew: actual emitted button key unless marked pinned control ---");
        Lost(Timing.BeforeSnapshot);
        Lost(Timing.AfterSnapshot);
        Lost(Timing.Redrawn);
        Lost(Timing.AfterSnapshot,"波の帆","Brûlé");
        Lost(Timing.PinnedOrder);
        Lost(Timing.Rejoined);
        // The host has no snapshot delay. The old key must still refer to the originally drawn hand.
        var local=new Voyage("潮風","潮風",true);
        local.Capture();
        var old=local.Select(local.b);
        local.m.Drop(local.right);
        local.ui.Press(old.key); local.m.Sync();
        var received=local.cap.State.Captain(local.target);
        Console.WriteLine($"Host same-frame drop: selected #{local.b}, clicked {Show(old)}, captain=#{received?.id}; notice='{local.cap.Notice}'");
        Expect(received==null,"Host can also award the other officer immediately after disconnect");
        // A delayed GUI release must never promote a replacement, even when both names match.
        var pending=new Voyage("Star","Star");
        pending.Capture();
        var stale=pending.Select(pending.b);
        var current=pending.Select(pending.a);
        pending.m.lastOrder=null;
        pending.ui.Press(stale.key);pending.m.Sync();
        bool stopped=pending.m.lastOrder==null && pending.cap.State.Find(pending.target).mode==Mode.Prize;
        Expect(stopped,"A delayed click survived an explicit change of nominee");
        if(stopped)pending.Confirm(current,pending.a);
        var solo=new Voyage("Foamwake",null);
        var order=solo.Capture();
        Expect(order.pick==solo.a,"A bot displaced a living human of equal rank in the default choice");
        Console.WriteLine($"One human officer #{solo.a}, default pick:{order.pick}: {Show(Give(order))}; order: {ListRows(order)}");
    }
    static string CurrentButton(Readout screen) => screen.items.Any(i=>i.key.Split(':')[0]=="appoint") ? Show(Give(screen)) : "hidden";
    static void Lost(Timing timing,string one="Rook",string two="Rook") {
        var v=new Voyage(one,two);
        var prize=v.Capture();
        var button=v.Select(v.b);
        if(timing==Timing.AfterSnapshot && one==two){
            Console.WriteLine("J captain selected: "+ListRows(v.roster));
            Console.WriteLine("J prize default: "+ListRows(prize));
            Console.WriteLine($"Click pick:{v.b} rather than pick:{v.a}: {Show(Give(prize))} -> {Show(button)}");
        }
        int selectedAt=v.cap.State.frame;
        v.m.Drop(v.right);
        if(timing!=Timing.BeforeSnapshot)v.m.Sync();
        if(timing==Timing.Redrawn || timing==Timing.Rejoined){
            var refreshed=v.ui.View();
            Console.WriteLine($"  After drop J picked #{refreshed.pick}; button {CurrentButton(refreshed)}; {ListRows(refreshed)}");
        }
        if(timing==Timing.Rejoined){
            var returned=v.m.Join(two,v.home,v.right.Resume); v.m.Sync();
            Need(returned.Id==v.b && returned.Self.rank==1,"Resume changed player");
            var again=v.ui.View();
            Console.WriteLine($"  Rejoined as #{returned.Id}; J picked #{again.pick}; {ListRows(again)}");
        }
        int pressedAt=v.cap.State.frame;
        v.m.lastOrder=null;
        if(timing==Timing.PinnedOrder) v.cap.Input(new Order{op="appoint",n=v.target,m=v.b});
        else v.ui.Press(button.key);
        v.m.Sync();
        var state=v.m.host.State; var result=state.Find(v.target); var awarded=state.Captain(v.target);
        string sent=v.m.lastOrder==null?"none":$"{v.m.lastOrder.op} n={v.m.lastOrder.n} m={v.m.lastOrder.m}";
        string recipient=awarded==null?"none":$"#{awarded.id} {awarded.name}";
        Console.WriteLine($"{timing} [{one}/{two}] cap frame {selectedAt}->{pressedAt}: chose #{v.b}; sent {sent}; {result.mode}; captain={recipient}; notice='{v.cap.Notice}'");
        if(timing==Timing.PinnedOrder || timing==Timing.BeforeSnapshot){
            Need(result.mode==Mode.Prize && awarded==null && v.m.lastOrder?.m==v.b && v.cap.Notice.Length>0,"Pinned control not declined");
        } else {
            Expect(awarded==null || awarded.id==v.b,"An existing Promote click can award the other officer after the selected player disconnects");
        }
    }
}
