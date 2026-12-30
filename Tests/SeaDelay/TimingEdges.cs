using Solar;
using System.Text.Json;

static partial class SeaDelay {
    // Keep existing rearm behaviour on genuine refusals and at the edge of a prior reload.
    static bool Edges(TextWriter log){
        bool pass=true;
        foreach(int rtt in new[]{60,120,200}){
            var sea=new Sea(rtt,0,177);
            var p=sea.Request(0,"Edge");
            sea.Wait(()=>p.View!=null,"admission");p.Log();
            p.Press("gun:0");sea.Wait(()=>p.Game.Self.room==Room.Gun,"port battery");
            Need(p.View.sightNote.Contains("Starboard"),"need genuine opposite arc");
            p.Press("primary");sea.Wait(()=>p.Denied==1,"wrong arc");
            Need(p.Game.Notice.Contains("gun port") && p.Ship.ammo==70,"actual arc denial must not become an expiry");
            int frame=p.LastFrame;
            sea.Wait(()=>p.LastFrame!=frame,"post-denial frame");
            bool arc=p.View.readiness=="Ready";
            sea.Record("WrongArc",new {p.View.readiness,p.Game.Notice});
            p.Press("gun:1");sea.Wait(()=>p.Game.Self.slot==1,"starboard battery");
            Need(p.View.readiness=="Ready","changed post inherited a pending shot");
            // Arrange a real launch at a multiple of 3, and a retry 1 tick shy of release.
            // The very next broadcast carries a genuinely ready post, not a stale packet.
            sea.To(3*(1301-rtt/2));p.Press("primary");
            sea.To(sea.Now+3*50);p.Press("primary");
            sea.Wait(()=>p.Score(1,0) && p.Denied==2,"double-tap shot and refusal");
            Need(p.Ship.ammo==69 && p.Game.Notice=="Reloading" && p.View.readiness.EndsWith(" s"),"double tap bypassed reload");
            int release=p.Ship.postReady[1];
            int when=(release-1)*100+1-rtt*3/2;
            sea.To(when);
            Need(p.View.readiness.EndsWith(" s"),"no remaining timer before final tick");
            p.Press("primary");
            sea.Wait(()=>p.Denied==3,"last-closed refusal");
            Need(p.Orders.Last().Frame==release-1 && p.Game.Notice=="Reloading","did not sample last closed tick");
            sea.Wait(()=>p.LastFrame>=release,"first open frame");
            bool opens=p.LastFrame==release && p.View.readiness=="Ready" && p.Game.Notice=="";
            sea.Record("FirstOpen",new {release,p.LastFrame,p.View.readiness,p.Game.Notice});
            p.Press("primary");sea.Wait(()=>p.Score(2,0),"fresh shot after rejection");
            Need(p.Ship.ammo==68 && p.Denied==3 && p.Game.Vessel.ammo==68,"incorrect debit after rearm");
            // Two Space presses 50 ms apart straddle the next cooldown edge. A refusal
            // for the closed tick must not release the other press in flight on this post.
            int boundary=p.Ship.postReady[1];
            sea.To((boundary-1)*100+1-rtt*3/2);p.Press("primary");
            sea.To(sea.Now+3*50);p.Press("primary");
            bool crossed=false;
            sea.Wait(()=>p.Score(3,0),"straddle reload",sample:()=>{
                if(p.View.readiness=="Ready" && !p.Score(3,0))crossed=true;
            });
            Need(p.Denied==4 && p.Ship.ammo==67 && p.Orders.TakeLast(2).First().Frame==boundary-1 && p.Orders.Last().Frame==boundary,"straddle result");
            Console.WriteLine($"{(crossed?"FAIL":"PASS")} {rtt}ms last-tick refusal and same-post next-tick launch, early Ready={crossed}");
            pass&=!crossed;
            Console.WriteLine($"{(arc&&opens?"PASS":"FAIL")} {rtt}ms genuine wrong arc rearmed={arc}, double tap single debit, first open tick rearmed={opens}");
            log.WriteLine(JsonSerializer.Serialize(new {rtt,edge=true,sea.Trace},Json));
            pass&=arc&&opens;
            // At 60ms the first refusal is already visible before the 110ms second trigger;
            // the station guard intentionally blocks a hotkey on that refused frame.
            // An older wrong-port denial may precede a different revision's in-flight trigger.
            var swap=new Sea(rtt,0,203);
            var q=swap.Request(0,"Swap");swap.Wait(()=>q.View!=null,"swap admission");q.Log();
            q.Press("gun:0");swap.Wait(()=>q.Game.Self.room==Room.Gun,"opposite port");
            swap.To(3*(1101-rtt/2));q.Press("primary");
            swap.To(swap.Now+3*35);q.Press("gun:1");
            swap.To(swap.Now+3*75);q.Press("primary");
            if(rtt==60){
                Need(q.Denied==1 && q.Game.Self.slot==0,"missing early port refusal");
                swap.Wait(()=>q.Game.Self.slot==1,"confirmed right port");
                Need(q.Orders.Count(o=>o.Order.op=="fire")==1 && q.Ship.ammo==70,"refused-frame input leaked");
                q.Press("primary");
            }
            bool flashed=false;
            swap.Wait(()=>q.Score(1,0),"fresh trigger across denial",sample:()=>{
                if(q.View.readiness=="Ready" && !q.Score(1,0))flashed=true;
            });
            Need(q.Denied==1 && q.Actor.slot==1 && q.Ship.ammo==69,"wrong delivery across revision change");
            Console.WriteLine($"{(!flashed?"PASS":"FAIL")} {rtt}ms older denial / new station did not advertise an early shot={!flashed}");
            log.WriteLine(JsonSerializer.Serialize(new {rtt,swap=true,swap.Trace},Json));
            pass&=!flashed;
        }
        return pass;
    }
}
