using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Solar;
using UnityEngine;

// Actual GameSession, Direct, Bridge, Flight, CanvasHud and rules. Only Wire and Unity APIs are in memory.
static class Probe {
    const string Lab="lab-only";
    const int Port=39493;
    static int failed;
    static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Case(string label,Action test){
        try{test();Console.WriteLine("PASS "+label);}
        catch(Exception e){failed++;Console.WriteLine("FAIL "+label+": "+e.GetBaseException().Message);}
    }
    static void Hold(string text,int actual,int wanted,string role="Officer"){
        Need(text.Contains("90 s")&&text.Contains("#"+actual)&&text.Contains("#"+wanted)&&text.Contains(role)&&text.Contains("resum",StringComparison.OrdinalIgnoreCase),"expected reservation + actual role and both ship IDs, got '"+text+"'");
    }
    static Passage Request(int join=0,string name="Drift",string ticket=null)=>new(){name=name,join=join,resume=ticket,design=24,crew=3};
    static void Advance(GameSession game,int frames){for(int i=0;i<frames;i++)game.Tick();}
    static void Act(World w,int id,string op,int n=0,int m=0)=>Need(w.Act(id,new Order{op=op,n=n,m=m}),"refused setup: "+op);
    sealed class Match : IDisposable {
        public readonly GameSession Captain=new();
        public World W=>Captain.State;
        readonly List<Direct> links=new();
        public int Home=>Captain.Vessel.id;
        public readonly GameSession Rival;
        public int Other=>Rival.Self.ship;
        public Match(){
            Captain.Begin(new Passage{name="Fallow",design=2,crew=4});
            links.Add(new Direct(Captain,Request(),"127.0.0.1",Port,Lab));
            Peer(0,"Quarry");Peer(0,"Ash");Rival=Peer(0,"Nacre");
            Need(Home==1&&Other==38&&W.Find(24)==null,"BerthChoice match no longer #1 / #38");
        }
        public GameSession Peer(int join,string name="Drift",string ticket=null){
            var game=new GameSession();var d=new Direct(game,Request(join,name,ticket),"127.0.0.1",Port,Lab);
            links.Add(d);d.Poll();return game;
        }
        public void Drop(){links[^1].Dispose();links.RemoveAt(links.Count-1);}
        public void Dispose(){for(int i=links.Count-1;i>=0;i--)links[i].Dispose();}
    }
    static Flight Guest(int type=2){
        var f=new GameObject().AddComponent<Flight>();f.InvokeEvent("Awake");f.ModeIndex=2;f.JoinType=type;
        f.Code=Lab;f.PortText=Port.ToString();f.Callsign="Drift";f.Raid=false;return f;
    }
    static void Paint(Flight f,Vector2? point=null){Screen.width=1280;Screen.height=720;GUI.Begin(0,point);f.InvokeEvent("OnGUI");}
    static void Click(Flight f,string label){
        Paint(f);var op=GUI.Ops.Single(o=>o.Kind=="button"&&o.Text==label);Need(op.Full,"clipped: "+label);Paint(f,op.Raw.centre);
    }
    static void NativeJoin(Flight f,int id){f.JoinId=id.ToString();Click(f,"JOIN VOYAGE");f.InvokeEvent("Update");}
    static void NativeInvalid(string value){
        using var match=new Match();var f=Guest();int peer=Wire.LatestPeer,n=Debug.Exceptions;
        try{
            GUI.ShipText=value;Paint(f);Need(f.JoinId==value||value.Length>10&&f.JoinId.Length>10,"field turned an invalid paste into '"+f.JoinId+"'");
            Click(f,"JOIN VOYAGE");Need(f.Session==null&&Wire.LatestPeer==peer&&f.Error.Contains("2147483647")&&Debug.Exceptions==n,"should reject before starting; '"+f.Error+"'");
        }finally{f.EndGame();}
    }
    static void NativeRetry(){
        using var match=new Match();var f=Guest();
        try{
            GUI.ShipText="2147483647";Paint(f);Need(f.JoinId=="2147483647","Unity truncates Int32.MaxValue");
            NativeJoin(f,int.MaxValue);Need(f.Session==null&&f.Error.Contains("#2147483647"),"wrong state after denial: "+f.Error);
            NativeJoin(f,24);Need(f.Session==null&&f.Error.Contains("#24")&&f.Error.Contains("HUD"),"expected immediate edit and retry: "+f.Error);
            GUI.ShipText="38";Paint(f);Need(f.Error==""&&f.JoinId=="38","stale #24 denial after edit");
            Click(f,"JOIN VOYAGE");f.InvokeEvent("Update");Need(f.Session?.Self?.ship==match.Other&&f.Session.Notice==""&&f.Error==""&&f.Code==Lab,"fresh correction not admitted");
        }finally{f.EndGame();}
    }
    static void NativeReclaim(bool badAddress){
        using var m=new Match();var f=Guest();
        try{
            NativeJoin(f,m.Home);int id=f.Session.Id;var h=m.W.Player(id);string key=f.Session.Resume;
            Need(h.rank==1&&f.Session.Notice=="","fresh on home");h.credits=117;h.kit=2;
            f.Pause();Click(f,"Leave voyage");Need(h.bot&&h.relief,"missing hold");
            if(badAddress){f.Address="bad";NativeJoin(f,m.Other);Need(!f.Playing,"unexpected bad address success");f.Address="127.0.0.1";}
            NativeJoin(f,m.Other);
            Need(f.Session.Id==id&&f.Session.Resume!=key&&m.W.Player(id)==h&&h.credits==117&&h.kit==2&&m.Captain.Connections==4&&m.W.people.Count(p=>p.name=="Drift")==1,"a second player or wallet was created");
            Hold(f.Toast,m.Home,m.Other);Paint(f);Need(GUI.Ops.Any(o=>o.Kind=="text"&&o.Text==f.Toast&&o.Full),"missing admission toast");
            Console.WriteLine("  Unity received: "+f.Toast);
            Time.realtimeSinceStartupAsDouble+=6;f.InvokeEvent("Update");f.Pause();Paint(f);
            Hold(string.Join(" ",GUI.Ops.Where(o=>o.Kind=="text"&&o.Full).Select(o=>o.Text)),m.Home,m.Other);
            Click(f,"Leave voyage");NativeJoin(f,m.Home);
            Need(f.Session.Id==id&&!f.Toast.Contains("90 s")&&f.Session.Notice=="","same-number rejoin carried stale notice");
        }finally{f.EndGame();}
    }
    static void NativeRenumber(){
        using var m=new Match();var f=Guest();int original=m.Home;
        try{
            NativeJoin(f,original);int id=f.Session.Id;var h=m.W.Player(id);h.credits=21;f.EndGame();
            m.W.Hit(m.Captain.Vessel,Area.Hull,155);Advance(m.Captain,180);Act(m.W,m.Captain.Id,"relaunch");
            Need(m.Home!=original&&m.W.Find(original)==null,"missing replacement ship");
            NativeJoin(f,original);Need(f.Session.Id==id&&f.Session.Self.ship==m.Home&&f.Session.Self.credits==21,"stale hull or new hand");
            Hold(f.Toast,m.Home,original);Console.WriteLine("  Relaunch: "+f.Toast);
        }finally{f.EndGame();}
    }
    static void NativeAlternate(int type){
        using var m=new Match();var f=Guest(type);f.JoinId="-9999999999999999";
        try{Click(f,"JOIN VOYAGE");f.InvokeEvent("Update");Need(f.Playing&&(type==0?f.Session.Self.ship==m.Home:f.Session.Self.rank==2&&f.Session.Self.ship!=m.Home),"inactive ID used");}
        finally{f.EndGame();}
    }
    static void Occupied(){
        using var m=new Match();var original=m.Peer(m.Home);var h=m.W.Player(original.Id);h.credits=9;
        int count=m.W.people.Count,humans=m.W.people.Count(p=>!p.bot);
        var concurrent=m.Peer(m.Other,"Other",original.Resume);
        Need(concurrent.Id==0&&concurrent.State==null&&concurrent.Notice.Contains("connected")&&m.W.Player(original.Id)==h&&h.credits==9&&m.W.people.Count==count&&m.W.people.Count(p=>!p.bot)==humans,"active ticket allocated a second funded hand");
        m.Drop();var same=m.Peer(m.Other,"Drift");Need(same.Id!=original.Id&&same.Self.credits==250,"callsign used as ticket");
    }
    static void DoubleResume(bool disconnected){
        using var m=new Match();var first=m.Peer(m.Home);int id=first.Id;var h=m.W.Player(id);h.credits=13;m.Drop();
        var back=m.Peer(m.Other,"Drift",first.Resume);Need(back.Id==id&&back.Resume!=first.Resume,"legitimate reclaim failed");
        if(disconnected)m.Drop();int n=m.Captain.Connections,live=m.W.people.Count(p=>!p.bot);
        var stale=m.Peer(m.Other,"Drift",first.Resume);
        Need(stale.Id==0&&stale.State==null&&stale.Notice.Contains("already resumed")&&m.Captain.Connections==n&&m.W.people.Count(p=>!p.bot)==live&&h.credits==13,"second copy of just-consumed request funded another hand");
        m.Drop();if(!disconnected)m.Drop();var again=m.Peer(m.Home,"Drift",back.Resume);
        Need(again.Id==id&&m.W.Player(id)==h&&again.Self.credits==13,"current ticket was displaced");
    }
    static void Deadline(bool expired){
        using var m=new Match();var g=m.Peer(m.Home);var h=m.W.Player(g.Id);h.credits=122;h.kit=1;m.Drop();
        Advance(m.Captain,expired?2701:2700);
        var retry=m.Peer(m.Other,"Drift",g.Resume);
        Need(retry.Self!=null&&retry.Resume!=g.Resume&&m.W.ships.Count==4&&m.Captain.Connections==4,"missing deadline admission");
        if(expired){Need(!h.relief&&h.bot&&retry.Id!=g.Id&&retry.Self.ship==m.Other&&retry.Self.credits==250&&retry.Self.kit==0&&!retry.Notice.Contains("90 s"),"expiry did not enlist independently");}
        else{
            Need(retry.Id==g.Id&&m.W.Player(g.Id)==h&&h.ship==m.Home&&h.credits==122&&h.kit==1&&!h.relief&&!h.bot,"inclusive deadline or wallet broken");
            Hold(retry.Notice,m.Home,m.Other);int signal=retry.NoticeId;Advance(m.Captain,9);Need(signal==retry.NoticeId,"notice repeated on later snapshots");
        }
    }
    static void Target(int kind){
        using var m=new Match();int dest=m.Other;var s=m.W.Find(dest);
        if(kind==0){s.mode=Mode.Prize;}
        if(kind==1){s.protection=0;m.W.Hit(s,Area.Hull,150);Need(s.Lost(),"wreck not set");}
        if(kind>=2){for(int i=0;i<11;i++)Need(m.Peer(dest,"Crew"+i).Self!=null,"fill");if(kind==3)m.Drop();}
        int n=m.Captain.Connections;var g=m.Peer(dest);
        string reason=new[]{"captain","relaunch","12/12","held"}[kind];
        Need(g.State==null&&g.Id==0&&g.Notice.Contains("#"+dest)&&g.Notice.Contains(reason)&&m.Captain.Connections==n,"missing denial reason: "+g.Notice);
    }
    static void Prize(bool rescue){
        using var m=new Match();var w=m.W;var s=m.Captain.Vessel;var t=w.Find(m.Other);var g=m.Peer(rescue?t.id:s.id);var h=w.Player(g.Id);
        h.credits=79;h.kit=1;h.blade=2;h.contract=2;h.progress=1;
        t.protection=0;t.p=s.p+s.Right()*38;w.Hit(t,Area.Drive,42,s.id);
        Act(w,m.Captain.Id,"board",t.id);Act(w,m.Rival.Id,"yield");Act(w,m.Captain.Id,rescue?"execute":"accept",t.id);
        Need(t.mode==Mode.Prize&&h.exiled==rescue,"missing settlement");int cargo=s.cargo;m.Drop();
        var back=m.Peer(rescue?s.id:t.id,"Drift",g.Resume);Need(back.Id==g.Id&&w.Player(g.Id)==h,"lost hand");
        if(rescue){
            Need(back.Self.exiled&&new Instruments(back).View().recovering,"recovery hidden");
            Advance(m.Captain,252);Need(!back.Self.exiled&&back.Self.ship!=t.id&&back.Self.ship!=s.id&&back.Self.hp>0,"bounty rescue failed");
            Hold(back.Notice,t.id,s.id,"rescue");
        }else{
            Need(!w.Act(g.Id,new Order{op="appoint",n=t.id,m=g.Id}),"self-authorized transfer");
            var panel=new Instruments(m.Captain);if(panel.View().tab!=5)panel.Press("tab:5");
            Choice Row(string key)=>panel.View().items.Single(row=>row.key==key);
            var flag=Row("target:"+t.id);panel.Press(flag.key);
            var nominee=Row("pick:"+g.Id);panel.Press(nominee.key);
            var consent=Row($"appoint:{g.Id}:{t.id}");Need(consent.sub=="Give prize"&&consent.text.Contains("P"+g.Id),"not an explicit promotion");
            Console.WriteLine($"  Crew: {flag.text} > {nominee.text} > {consent.text} / {consent.sub}");
            panel.Press(consent.key);Advance(m.Captain,3);
            Need(back.Self.ship==t.id&&back.Self.rank==2&&w.Captain(t.id)==h&&t.leader==s.id,"lawful appointment failed");
            Need(!w.Act(m.Captain.Id,new Order{op="appoint",n=t.id,m=g.Id}),"duplicate appointment");
            Console.WriteLine($"  Captain appointment: #{s.id} -> #{t.id}, same P{g.Id}, {h.credits} cr, kit {h.kit}; no extra reward");
        }
        Need(h.credits==79&&h.kit==1&&h.blade==2&&h.contract==2&&h.progress==1&&s.cargo==cargo&&s.claims==1&&m.Captain.Connections==4,"funds, equipment, payout or population changed");
    }
    static void AliasAndFresh(){
        using var m=new Match();var bridge=new Bridge(null,null);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var dispatch=typeof(Bridge).GetMethod("Dispatch",flags).CreateDelegate<Action<byte[]>>(bridge);
        void Send(string text)=>dispatch(Encoding.UTF8.GetBytes(text));
        GameSession Start(int number,string address,bool fresh){
            Send(Codec.Print(new{op="start",mode="join",name="Drift",design=24,join=number,address,port=Port,code=Lab,fresh}));
            ((Direct)typeof(Bridge).GetField("net",flags).GetValue(bridge))?.Poll();
            return (GameSession)typeof(Bridge).GetField("game",flags).GetValue(bridge);
        }
        try{
            var a=Start(m.Home,"127.0.0.1",false);int id=a.Id;var h=m.W.Player(id);h.credits=19;
            var b=Start(m.Other,"127.0.0.1",true);Need(b.Id==id&&b.Self.credits==19,"solo fresh flag bypassed reservation");
            var c=Start(m.Other,"localhost",false);Need(c.Id==id&&c.Self.credits==19,"loopback spelling lost ticket");
            var alias=Start(m.Other,"::ffff:127.0.0.1",false);Need(alias.Id==id&&alias.Self.credits==19,"mapped IPv4 spelling lost ticket");
            Need(Start(m.Other,"bad",false)==null,"failed address fixture");
            var d=Start(m.Other,"127.0.0.1",false);Need(d.Id==id&&d.Self.credits==19,"failed address displaced good ticket");
            foreach(string token in new[]{"2147483648","null","1.5","-2","\"38\""}){
                Send("{\"op\":\"start\",\"mode\":\"join\",\"design\":24,\"join\":"+token+"}");
                Need((string)typeof(Bridge).GetField("status",flags).GetValue(bridge) is string status&&status.Contains("ship",StringComparison.OrdinalIgnoreCase)&&ReferenceEquals(typeof(Bridge).GetField("game",flags).GetValue(bridge),d),"malformed control lost session or specific reason");
            }
        }finally{Send("{\"op\":\"stop\"}");}
    }
    static async Task Web(){
        string path=Path.GetFullPath("site"), saves=Path.GetFullPath("saves-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(saves);
        using var match=new Match();var host=match.Captain;
        var b=WebApplication.CreateSlimBuilder(new WebApplicationOptions{ContentRootPath=path,Args=Array.Empty<string>()});
        b.Logging.ClearProviders();b.WebHost.ConfigureKestrel(k=>k.Listen(IPAddress.Loopback,Port));
        await using var app=b.Build();app.UseWebSockets();
        string origin="http://127.0.0.1:"+Port;int connected=0;
        app.Use(async (c,next)=>{
            if(c.Request.Host.Value!="127.0.0.1:"+Port||!IPAddress.IsLoopback(c.Connection.RemoteIpAddress)){c.Response.StatusCode=403;return;}
            c.Response.Headers.ContentSecurityPolicy="default-src 'self';style-src 'self' 'unsafe-inline';img-src 'self' blob: data:;connect-src 'self' blob: ws://127.0.0.1:"+Port;
            if(c.Request.Path=="/flight"){
                if(!c.WebSockets.IsWebSocketRequest||c.Request.Headers.Origin!=origin||Interlocked.Exchange(ref connected,1)!=0){c.Response.StatusCode=403;return;}
                try{using var socket=await c.WebSockets.AcceptWebSocketAsync();await new Bridge(socket,saves).Serve(c.RequestAborted);}
                catch(WebSocketException){}finally{Volatile.Write(ref connected,0);}return;
            }
            if(c.Request.Path=="/")c.Request.Path="/index.html";await next();
        });
        app.UseStaticFiles(new StaticFileOptions{FileProvider=new Microsoft.Extensions.FileProviders.PhysicalFileProvider(path),ServeUnknownFileTypes=true,DefaultContentType="application/octet-stream"});
        await app.StartAsync();Console.WriteLine("PRIVATE "+origin);
        try{
            while(Console.ReadLine() is string cmd&&cmd!="end"){
                if(cmd=="expire"){Need(host.Connections==3,"must disconnect before advancing");Advance(host,2701);}
                else if(cmd=="wreck"){
                    Need(host.Connections==3,"must disconnect first");var held=match.W.people.Single(h=>h.relief&&h.rank==2);
                    var hull=match.W.Find(held.ship);hull.protection=0;match.W.Hit(hull,Area.Hull,150);Need(hull.Lost(),"missing wreck");
                }else Need(cmd=="state","unexpected test command");
                Console.WriteLine(Codec.Print(new{host.Connections,match.Home,match.Other,match.W.frame,ships=match.W.ships.Count,target=match.W.Find(match.Other)?.mode.ToString(),
                    drift=match.W.people.Where(h=>h.name=="Drift").Select(h=>new{h.id,h.ship,h.rank,h.credits}).ToArray(),held=match.W.people.Count(h=>h.relief)}));
            }
        }finally{await app.StopAsync();Need(!Directory.EnumerateFileSystemEntries(saves).Any(),"unexpected save writes");Console.WriteLine("CLOSED / no saves");}
    }
    static async Task<int> Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        if(args.SequenceEqual(new[]{"web"})){await Web();return 0;}
        foreach(string value in new[]{"","0","-1","1.5","1e2","+38","2147483648","99999999999999",new string('0',63)+"199999999999"})Case("Unity reject ["+value+"] before start",()=>NativeInvalid(value));
        Case("Unity max ID, denial, correct #24 to #38",NativeRetry);
        Case("Unity inactive number / host",()=>NativeAlternate(0));Case("Unity inactive number / own ship",()=>NativeAlternate(1));
        Case("Unity #1 then #38 / HUD and options",()=>NativeReclaim(false));Case("Unity failed endpoint preserves reservation",()=>NativeReclaim(true));
        Case("Unity notice after the captain renumbers a held hull",NativeRenumber);
        Case("Bridge fresh, alias, failed endpoint, bad controls",AliasAndFresh);
        Case("duplicate live ticket rejected; matching callsign independent",Occupied);
        Case("double reclaim while connected",()=>DoubleResume(false));Case("double reclaim after lost acknowledgement",()=>DoubleResume(true));
        Case("2700 ticks inclusive, one precise notice",()=>Deadline(false));Case("2701 ticks: new hand without wallet transfer",()=>Deadline(true));
        foreach(int kind in Enumerable.Range(0,4))Case("denial: "+new[]{"prize","wreck","full","held"}[kind],()=>Target(kind));
        Case("reclaim during exile -> rescue",()=>Prize(true));Case("only captain appoints to a prize without duplicating funds",()=>Prize(false));
        Need(Microphone.Starts==0,"audio fixture invoked");Console.WriteLine("Managed failed: "+failed);return failed==0?0:2;
    }
}
