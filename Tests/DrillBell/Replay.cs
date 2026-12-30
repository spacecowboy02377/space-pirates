using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Solar;

// Dispatch is the real Flight host's local JSON ingress. Never start Serve, Direct or a socket.
sealed class Replay {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    readonly Bridge bridge=new Bridge(null,null);
    readonly Action<byte[]> dispatch;
    GameSession Game=>Field<GameSession>("game");
    Instruments UI=>Field<Instruments>("panel");
    World W=>Game.State;
    Ship S=>Game.Vessel;
    Hand H=>Game.Self;
    Readout View=>UI.View();
    T Field<T>(string name)=>(T)typeof(Bridge).GetField(name,Private).GetValue(bridge);
    static void Need(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    static readonly List<object> traces=new List<object>();
    readonly List<object> log=new List<object>();
    void Send(object message){
        log.Add(new {tick=Game?.State?.frame??0,input=message});
        dispatch(Encoding.UTF8.GetBytes(Codec.Print(message)));
    }
    void Press(string key)=>Send(new {op="press",key});
    void Advance(int n){while(n-->0)Game.Tick();}
    void Until(Func<bool> ready,int ticks=150){
        while(!ready()&&ticks-->0)Game.Tick();
        Need(ready(),$"transition timed out at {W.frame}: {View.warning} / {View.advice}");
    }
    Readout See(string label,params string[] words){
        var r=View;var hole=W.holes.SingleOrDefault();
        Need(r.advice.Length<=68&&!r.advice.Contains('\n'),"oversized drill HUD: "+r.advice);
        foreach(var word in words)Need(r.advice.Contains(word,StringComparison.OrdinalIgnoreCase),label+": expected "+word+", got "+r.advice);
        log.Add(new {tick=W.frame,label,ship=S.id,S.hull,S.air,S.pressure,S.protection,S.wreck,mode=S.mode.ToString(),room=H.room.ToString(),
                     H.hp,H.tank,H.walk,H.job,H.credits,H.contract,H.progress,H.kit,S.cargo,S.hold,
                     breach=hole==null?null:new {hole.id,hole.open,hole.skin,hole.inside,hole.worker,hole.install,hole.done},
                     r.warning,r.advice,r.activity,r.fraction,r.tip,r.tab,r.recovering,lamps=r.lamps?.Select(l=>l.tint.ToString("X6")).ToArray(),
                     rows=r.items.Select(i=>new {i.key,i.text,i.sub}).ToArray()});
        return r;
    }
    void SaveRun(string route){
        traces.Add(new {route,S.design,crew=W.Count(S.id),steps=log,signals=W.events.ToArray()});
        Console.WriteLine($"PASS {route} · {S.design:00} / {W.Count(S.id)} · {W.frame} ticks · hull {S.hull}% reserve {S.air:F2}% cabin {S.pressure:F2} kPa suit {H.tank:F2}s");
    }
    Replay(int design,int crew=4){
        dispatch=typeof(Bridge).GetMethod("Dispatch",Private).CreateDelegate<Action<byte[]>>(bridge);
        Send(new {op="start",mode="drill",name="Pilot",design,crew,raid=true});
        Need(Game?.Vessel!=null,"Drill unavailable: "+Field<string>("status"));
        Need(Field<bool>("solo")&&Game.Hosting&&W.ships.Count==1&&!W.raiders&&W.automated,"not an isolated solo launch");
        Need(S.design==design&&W.Count(S.id)==crew&&H.rank==2&&H.room==Room.Helm,"wrong captain or hull");
        Need(S.hold&&H.kit==0&&H.tank==30&&S.hull<100&&W.Leaks(S)==1,"stock suit, manual breach required");
        Need(View.advice.Contains("2")&&View.advice.Contains("cabin"),"missing cabin lesson: "+View.advice);
        Console.WriteLine($"PASS Drill {design:00} · {crew} hands · {View.advice}");
    }
    void Isolation(){
        Need(View.primary=="Repairs"&&View.secondaryKey=="cabin","inaccessible helm strip");
        Press(View.primaryKey);Need(UI.Tab==4,"helm strip failed to open H");Press("primary");
        Press("tab:7");Need(!View.items.Any(i=>i.key=="mentor"),"Drill offers First Watch");Press("tab:7");
        Press("tab:4");var rows=See("standby").items;
        Need(!rows.Any(i=>i.key=="assist")&&rows.Any(i=>i.text.Contains("watch")&&i.sub.Contains("Standby")),"auto repairs advertised");
        Press("assist");Need(S.hold&&Game.Notice.Contains("Drill"),"watch toggle bypass");
        foreach(string op in new[]{"assist","dock","mine","buy","quest"}){
            Send(new {op,n=1});Need(S.hold&&!S.docked&&H.mine==0&&Game.Notice.Contains("Drill"),"raw "+op+" bypass");
        }
        Press("tab:6");Need(View.items.All(i=>i.key==""),"port actions offered");Press("tab:6");
        var guest=new GameSession();guest.Send=(_,data)=>Game.Receive(2,data);Game.Send=(_,data)=>guest.Receive(0,data);
        guest.Request(new Passage{design=24,name="Spare",crew=3,join=-1});
        Need(guest.Self==null&&guest.Notice.Contains("solo")&&Game.Connections==0&&W.ships.Count==1,"admission to solo Drill");
        Send(new {op="pause"});Press("repair");Need(Field<bool>("paused")&&H.room==Room.Helm&&H.walk==0,"pause leaked input");Send(new {op="pause"});
        Advance(1000);Press("dock");Need(!S.docked&&S.hull<100&&S.combat==0&&Game.Notice.Contains("Drill"),"late port service");
        Need(W.Leaks(S)==1&&S.hold&&W.people.All(p=>p.walk==0&&p.job==0)&&W.holes.Single().done==0,"bot repair");
        See("manual only");SaveRun("isolation");
    }
    void Place(Breach b,bool cabin,bool cancel){
        string part=cabin?"seal":"skin";
        Need(H.walk==b.id,"R must route, not place at the hatch");See(part+" walk");
        Until(()=>H.job==b.id);
        Need(b.inside==cabin&&b.worker==Game.Id&&b.install==W.frame+90,"deployment starts at the socket");
        if(cancel){
            Advance(89);See(part+" interrupted at 89");
            if(cabin){Send(new {op="move",x=1});Send(new {op="move",x=0});}
            else Press("cabin");
            Need(H.job==0&&b.worker==0&&b.install==0&&b.done==0&&b.open==cabin,"interruption credited");
            if(cabin){Need(View.useLabel.StartsWith("Seal"),"no local retry");Press("use");}
            else{Press("deck");Press("repair");}
            Until(()=>H.job==b.id);
            Need(b.install-W.frame==90,"interruption did not restart 3 s");
        }
        var r=See(part+" placing");Need(r.activity=="Deploying tool"&&r.fraction==0&&r.warning.Contains("hold still"),"placement HUD");
        if(cabin)Need(r.lamps.Any(l=>l.tint==0xff3b24),"no red lamp during placement");
        Advance(89);See(part+" last placement tick");Need(b.done==0&&H.job==b.id&&b.open==cabin,"early handoff");
        Advance(1);Need(b.done-W.frame==450&&b.worker==0&&H.job==0&&b.open==cabin,"wrong robot handoff");
        r=cabin?See("seal handoff","blue","15","vent"):See("skin handoff","2","below");
        Need(r.activity.Contains("hands free")&&r.fraction==0,"hands-free meter");
        if(cabin)Need(r.lamps.Any(l=>l.tint==0x42ddff),"missing blue lamp");
    }
    void Success(bool interrupt=false,string route="clean"){
        var b=W.holes.Single();int wallet=H.credits;float hull=S.hull;
        See("breach","2","cabin");Press("cabin");
        var r=See("below","R","red");Need(r.lamps.Any(l=>l.tint==0xff3b24),"no leak marker");
        Press("repair");Place(b,true,interrupt);
        float gas=S.air,pressure=S.pressure;
        Press("helm");Advance(449);
        Need(H.room==Room.Helm&&b.open&&b.done==W.frame+1&&S.hull==hull&&S.air<gas&&S.pressure<pressure,"seal given early or gas restored");
        See("last venting tick");Advance(1);
        Need(!b.open&&b.skin&&b.inside&&b.done==0&&W.holes.Contains(b)&&S.hull==hull,"cabin seal did not leave skin");
        See("sealed, structure still down","skin","3","R");gas=S.air;pressure=S.pressure;
        Press("deck");Advance(5);Need(S.pressure>pressure&&S.air==gas&&H.tank<30,"pressure / reserve / suit conflated");
        See("outside","30","R");Press("tab:4");var row=View.items.Single(i=>i.key=="repair:"+b.id);
        Need(row.sub.Contains("Outer skin"),"H has wrong residual job");Press(row.key);Press("tab:4");
        Place(b,false,interrupt);int due=b.done;
        Press("cabin");Need(H.room==Room.Cabin&&b.done==due&&H.tank<30,"no real return");
        See("below during outside weld","refill");Until(()=>H.tank==H.TankSize());
        Press("helm");See("back on watch during weld","full","robot");Advance(due-W.frame-1);
        Need(W.holes.Contains(b)&&H.tank==30&&S.hull==hull&&S.air==gas,"early finish or refilled ship reserve");
        Need(!See("last robot tick").advice.Contains("complete"),"early credit");Advance(1);
        Need(W.holes.Count==0&&S.hull==100&&S.pressure==100&&S.air==gas&&H.tank==30&&H.hp==240,"skin/refill outcome");
        See("earned","Drill complete","Esc");Need(H.credits==wallet&&H.contract==0&&H.progress==0&&H.kit==0&&S.cargo==0,"reward or unlock");
        SaveRun(interrupt?"interrupted":route);
    }
    void Restart(){
        var prior=Game;int design=S.design;int crew=W.Count(S.id);
        Send(new {op="stop"});Need(Game==null&&UI==null,"stop did not clear sortie");
        Send(new {op="start",mode="drill",design,crew,name="Pilot"});
        Need(Game!=prior&&W.frame==0&&S.hold&&W.Leaks(S)==1&&S.air==100&&H.tank==30&&H.hp==240&&UI.Tab==0,"dirty new drill");
        See("fresh drill","cabin");
    }
    void Shortcut(){
        Press("deck");Press("repair");var b=W.holes.Single();Until(()=>b.done>0,150);
        Need(!b.inside&&H.job==0&&b.open,"deck-first must remain legal");See("skips cabin","skip");
        Press("cabin");Advance(450);Need(S.hull==100&&W.holes.Count==0&&H.tank==30,"direct exterior repair should work");
        See("no cabin credit","skipped","Esc");Restart();SaveRun("outside-first");
    }
    void Loss(){
        Press("tab:4");var b=W.holes.Single();var stale=View.items.Single(i=>i.key=="repair:"+b.id).key;
        int old=S.id,deadline = Triage.ReserveTicks(W,S);
        Advance(deadline-280);var late=See("late before placement","reserve");
        Need(late.items.All(i=>!i.text.Contains("try docking")),"offered impossible dock");
        Press("repair");Until(()=>b.done!=0,150);
        Need(b.open&&b.done>deadline&&H.job==0,"must miss reserve deadline");See("committed too late","too late","reserve");
        Advance(deadline-W.frame-1);Need(!S.Lost()&&S.air>0&&W.Leaks(S)==1,"loss one tick early");See("last breath");
        Advance(1);var r=See("ship lost");
        Need(W.frame==deadline&&S.mode==Mode.Suffocated&&S.air==0&&S.hull>0&&r.recovering&&r.warning.Contains("lost")&&r.advice==""&&UI.Tab==0,"genuine ship loss hidden");
        Press("relaunch");Press("repair");Need(S.id==old&&S.Lost()&&H.job==0&&H.walk==0,"early relaunch");
        Until(()=>S.wreck<=25,160);int wait=W.frame-deadline;Need(wait>=149&&wait<=151,"wrong rescue wait");
        Press("relaunch");Need(S.id!=old&&!S.Lost()&&S.protection>0&&S.hold&&S.hull==100&&S.air==100&&W.holes.Count==0,"normal grace skipped");
        See("relaunched","grace");int frame=W.frame;
        Until(()=>S.protection<=0,370);Need(W.frame-frame>=360&&W.holes.Count==1&&W.Leaks(S)==1&&S.hold,"rearm must respect protection");
        Press(stale);Need(H.walk==0&&H.job==0&&W.holes.Single().id!=b.id,"old row acquired new leak");
        See("rearmed","cabin");Advance(60);Need(W.holes.Count==1&&W.people.All(p=>p.walk==0&&p.job==0),"unexpected additional damage or aid");
        Console.WriteLine($"PASS real suffocation tick {deadline}; {wait} ticks to relaunch; grace {W.frame-frame-60} ticks; #{old} to #{S.id}");
        Success(false,"relaunch");
    }
    void Suit(bool die){
        Press("repair");Until(()=>W.Leaks(S)==0,650);Press("deck");int at=W.frame;
        Press("repair");Until(()=>W.holes.Count==0,650);
        Need(S.hull==100&&H.Outside(),"exterior robot should have finished");See("skin alone not enough","2","below");
        Advance(at+899-W.frame);Need(H.hp==240&&H.tank>0,"early suit exhaustion");See("last suit tick","2");
        Advance(1);Need(H.tank==0&&H.hp==240,"last gas tick not protected");See("empty suit","2","empty");
        Advance(1);Need(H.hp<240&&H.hp>0,"no damage after empty");See("first dry damage","2");
        if(die){
            Until(()=>H.hp==0,300);Need(See("medbay").recovering,"medbay hidden");Until(()=>H.hp>0,340);
            Press("cabin");Advance(5);See("rescue is not a safe return","medbay","Esc");Restart();SaveRun("medbay");return;
        }
        float hp=H.hp;Press("cabin");Advance(89);
        Need(H.tank<30&&H.hp==hp,"early refill or healing");See("one refill tick left","refill");Advance(1);
        Need(H.tank==30&&H.hp==hp,"suit fill or hp changed");See("late recovery","Drill complete");Restart();SaveRun("dry suit");
    }
    void Unsafe(){
        Press("repair");Until(()=>W.Leaks(S)==0,650);Press("deck");Advance(855);Press("repair");Until(()=>H.job!=0);
        Press("tab:4");var r=See("unsafe placement","2","refill");
        Need(!r.warning.Contains("hold still")&&!r.items.Any(i=>i.sub.StartsWith("Hold ")),"hold conflicts with emergency exit");
        Press("cabin");Advance(1);Need(H.job==0&&H.hp==240&&W.holes.Single().done==0,"escape did not cancel");
        See("low suit below","refill");SaveRun("unsafe deployment");
    }
    static void Regular(){
        var ordinary=new List<object>();
        foreach(bool raid in new[]{false,true})foreach(int hull in new[]{2,5,10,24}){
            var g=new GameSession();g.Begin(new Passage{design=hull,name="Pilot",crew=4,raid=raid});
            var ui=new Instruments(g,true);
            void Record(){
                var packet=Codec.Print(new {world=g.State,ui=ui.View(),notice=g.Notice});
                var digest=System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(packet));
                ordinary.Add(new {hull,raid,g.State.frame,sha256=Convert.ToHexString(digest)});
            }
            Need(g.State.raiders==raid&&!g.Vessel.hold&&g.State.Leaks(g.Vessel)==0,"changed standard launch");
            Record();ui.Press("tab:7");Need(ui.View().items.Any(i=>i.key=="mentor"),"First Watch missing");
            ui.Press("tab:7");if(raid){ui.Press("area:4");ui.Press("primary");}else ui.Press("course");
            for(int i=1;i<=630;i++){g.Tick();if(i%90==0)Record();}
        }
        File.WriteAllText("ordinary.json",Codec.Print(ordinary));
        Console.WriteLine("PASS ordinary Free sail/Raid opening, First Watch, course or lance and 630 ticks per hull");
    }
    static int Main(){
        Console.OutputEncoding=Encoding.UTF8;
        try{
            Regular();
            foreach(int hull in new[]{2,5,10,24})new Replay(hull).Success();
            new Replay(2,12).Success(true);new Replay(5,3).Isolation();
            new Replay(24).Shortcut();new Replay(10).Suit(false);new Replay(5).Loss();
            new Replay(24).Unsafe();new Replay(2).Suit(true);
            FirstWatchChecks.Main();Need(RepairRoute.Main()==0,"repair regressions");
            return 0;
        }catch(Exception e){Console.Error.WriteLine("FAIL "+e);return 1;}
        finally{File.WriteAllText("trace.json",System.Text.Json.JsonSerializer.Serialize(traces,new System.Text.Json.JsonSerializerOptions{IncludeFields=true,WriteIndented=true}));}
    }
}
