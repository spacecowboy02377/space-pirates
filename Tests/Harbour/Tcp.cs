using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Solar;

static partial class HarbourTests {
    // Only the child server is started. No HTTP site, player data or audio hardware.
    static void RunMatch(string program,bool setup){
        var root=Path.GetDirectoryName(Path.GetFullPath(program));
        var reservation=new TcpListener(IPAddress.Loopback,0);reservation.Start();
        int port=((IPEndPoint)reservation.LocalEndpoint).Port;reservation.Stop();
        bool dll=program.EndsWith(".dll",StringComparison.OrdinalIgnoreCase);
        var start=new ProcessStartInfo(dll?"dotnet":Path.GetFullPath(program)){
            WorkingDirectory=root,UseShellExecute=false,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true
        };
        if(dll)start.ArgumentList.Add(Path.GetFullPath(program));
        start.ArgumentList.Add("--harbour");
        if(setup)start.ArgumentList.Add("--setup");
        else{
            start.ArgumentList.Add("--free-sail");start.ArgumentList.Add("--port");start.ArgumentList.Add(port.ToString());
        }
        string localCode=Guid.NewGuid().ToString("N");
        using var child=Process.Start(start);
        var seen=new System.Collections.Concurrent.ConcurrentQueue<string>();
        child.OutputDataReceived+=(s,e)=>{if(e.Data!=null)seen.Enqueue(e.Data);};
        child.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)seen.Enqueue(e.Data);};
        child.BeginOutputReadLine();child.BeginErrorReadLine();
        var links=new List<Direct>();var sailors=new List<GameSession>();
        void Until(Func<bool> done,string failure,int timeout=12000){
            var t=Stopwatch.StartNew();
            while(!done()&&t.ElapsedMilliseconds<timeout){
                if(child.HasExited)throw new Exception(failure+": dedicated child exited "+child.ExitCode);
                foreach(var link in links)link.Poll();Thread.Sleep(2);
            }
            Need(done(),failure);
        }
        GameSession Connect(int ship,int design=2,int crew=12,GameSession.ReturnTickets tickets=null){
            var client=new GameSession();var p=new Passage{join=ship,design=design,crew=crew,name="Pilot "+(sailors.Count+1)};
            tickets?.Offer(client,p,"127.0.0.1",port);
            links.Add(new Direct(client,p,"127.0.0.1",port,localCode));sailors.Add(client);return client;
        }
        void Close(GameSession g){int i=sailors.IndexOf(g);links[i].Dispose();links.RemoveAt(i);sailors.RemoveAt(i);}
        try{
            if(setup){child.StandardInput.WriteLine("127.0.0.1");child.StandardInput.WriteLine(port);child.StandardInput.WriteLine("R");}
            child.StandardInput.WriteLine(localCode);child.StandardInput.Flush();
            Until(()=>seen.Any(s=>s.Contains("127.0.0.1:"+port)),"no private TCP harbour");
            Need(!seen.Any(s=>s.Contains(localCode)),"operator code in output");
            var tickets=new GameSession.ReturnTickets();var captain=Connect(0,24,12,tickets);
            Until(()=>captain.Self!=null,"first launch");int number=captain.Vessel.id,id=captain.Id;
            Need(captain.Vessel.design==24&&captain.State.raiders==setup&&captain.State.ships.Count==(setup?4:1)&&captain.State.nodes.Count>0,"mode, hull and deposits");
            var mate=Connect(number);var rival=Connect(0,5);Until(()=>mate.Self!=null&&rival.Self!=null,"enlist and rival");
            Need(mate.Self.rank==1&&rival.Vessel.design==5&&rival.Vessel.id!=number,"berth");
            mate.Input(new Order{op="room",n=(int)Room.Helm});Until(()=>mate.NoticeId>0,"officer received no decision");
            Need(mate.Self.room!=Room.Helm,"remote officer took helm");
            int heard=0,echo=0;
            mate.GotVoice=(who,packet,gain,pan)=>{if(who==captain.Id&&gain>0&&VoicePacket.Valid(packet))heard++;};
            captain.GotVoice=(_,_,_,_)=>echo++;
            var sample=new short[VoicePacket.SamplesPerPacket];sample[11]=4200;captain.Talk(VoicePacket.Encode(sample));
            Until(()=>heard==1,"local generated voice frame not forwarded");
            Close(captain);Until(()=>mate.Self?.rank==2&&mate.Self.room==Room.Helm,"captain exit interrupted watch");
            int then=rival.State.frame;var origin=mate.Vessel.p;mate.Input(new Order{op="move",z=1});
            Until(()=>rival.State.frame>then+20&&V.Distance(origin,mate.Vessel.p)>.1f,"new captain cannot steer");
            var back=Connect(-1,2,3,tickets);Until(()=>back.Self!=null,"former captain did not return");
            Need(back.Id==id&&back.Self.rank==1&&back.Vessel.id==number&&echo==0,"rejoin authority or audio echo");
            if(!setup){
                for(int i=2;i<12;i++)Connect(number);
                for(int i=1;i<12;i++)Connect(rival.Vessel.id);
                var third=Connect(0,10,8);Until(()=>third.Self!=null,"third hull");
                for(int i=1;i<8;i++)Connect(third.Vessel.id);
                Until(()=>sailors.All(s=>s.Self!=null&&s.State.people.Count(p=>!p.bot)==32),"32 client convergence",25000);
                int frame=sailors.Max(s=>s.State.frame);
                var elapsed=Stopwatch.StartNew();Until(()=>sailors.All(s=>s.State?.frame>=frame+90),"all 32 must advance 90 ticks");
                Need(sailors.Count==32&&sailors.Select(s=>s.Id).Distinct().Count()==32,"shared or missing identity");
                foreach(var client in sailors){
                    var w=client.State;Need(w.ships.Count==3&&w.ships.Select(s=>w.Count(s.id)).OrderBy(x=>x).SequenceEqual(new[]{8,12,12}),"wrong crew count");
                }
                Console.WriteLine($"PASS 32 simultaneous TCP players, 12/12/8, no ghost host. All advanced 90 ticks in {elapsed.Elapsed.TotalSeconds:F2}s.");
            }
            child.StandardInput.WriteLine();child.StandardInput.Flush();Need(child.WaitForExit(5000)&&child.ExitCode==0,"operator stop");child.WaitForExit();
            Need(!seen.Any(s=>s.Contains(localCode)),"join code disclosed");
            var timer=Stopwatch.StartNew();while(timer.ElapsedMilliseconds<3000&&sailors.Any(x=>x.State!=null)){
                foreach(var link in links)link.Poll();Thread.Sleep(2);
            }
            Need(sailors.All(x=>x.State==null),"stale session after server closed");
            Console.WriteLine($"PASS {(setup?"operator setup Raid":"Free sail")} loopback using {Path.GetFileName(program)}: mode, officers, voice, handover, helm, return, explicit shutdown");
        } finally {
            foreach(var link in links)link.Dispose();
            if(!child.HasExited){child.Kill(true);child.WaitForExit();}
        }
    }
}
