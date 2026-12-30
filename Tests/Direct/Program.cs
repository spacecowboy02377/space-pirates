using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Solar;

static class Links {
    static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS  "+msg);}
    static void Main(){
        var addr="127.0.0.1";var reservation=new TcpListener(IPAddress.Loopback,0);reservation.Start();int port=((IPEndPoint)reservation.LocalEndpoint).Port;reservation.Stop();
        var match=Guid.NewGuid().ToString("N");var host=new GameSession();var crew=new GameSession();var pirate=new GameSession();
        var c=new Passage{name="Leader",design=2,crew=4,raid=false};var member=new Passage{name="Crew",join=-1};var rival=new Passage{name="Foe",join=0,design=24,crew=4};
        host.Begin(c);using var hs=new Direct(host,c,addr,port,match);using var cs=new Direct(crew,member,addr,port,match);using var ps=new Direct(pirate,rival,addr,port,match);
        var links=new List<Direct>{hs,cs,ps};
        var extra=new GameSession();extra.Begin(c);bool conflict=false;
        try{using var duplicate=new Direct(extra,c,addr,port,match);}catch(InvalidOperationException){conflict=true;}
        Need(conflict && extra.Send==null,"Occupied server port rejects a false host and unbinds its sender");
        void Wait(Func<bool> f,int ms=6000){
            var sw=Stopwatch.StartNew();double next=0;
            while(!f()){
                foreach(var e in links)e.Poll();if(sw.Elapsed.TotalMilliseconds>=next){host.Tick();next+=1000.0/30;}
                if(sw.ElapsedMilliseconds>ms)throw new Exception("Network deadline: "+string.Join(" / ",links.Select(x=>x.Error))+" | "+crew.Notice+" | "+pirate.Notice);
                Thread.Sleep(2);
            }
        }
        Wait(()=>crew.Self!=null&&pirate.Self!=null&&crew.State.ships.Count==2);
        Need(crew.Self.ship==host.Self.ship&&pirate.Self.ship!=host.Self.ship&&host.Connections==2,"Live TCP: one host, a crew member, one rival");
        crew.Input(new Order{op="room",n=1});Wait(()=>crew.Notice.Length>0);Need(crew.Self.room!=Room.Helm,"Remote cannot steal helm");
        crew.Input(new Order{op="room",n=3,m=0});Wait(()=>crew.Self.room==Room.Gun);
        crew.Input(new Order{op="fire",n=pirate.Vessel.id,m=(int)Area.ForeSail,k=0});Wait(()=>crew.NoticeId>1);
        Need(!host.State.shots.Any()&&pirate.Vessel.protection>0,"New arrivals cannot be hit during launch protection");
        Wait(()=>pirate.Vessel.protection==0,9500);
        crew.Input(new Order{op="fire",n=pirate.Vessel.id,m=(int)Area.ForeSail,k=0});Wait(()=>pirate.State.holes.Any()&&crew.State.holes.Any());
        Need(pirate.State.holes.Any(h=>h.zone==Area.ForeSail&&h.ship==pirate.Vessel.id),"Real-time packet: gunner hit the rival sail");
        pirate.Input(new Order{op="dock"});Wait(()=>pirate.NoticeId>0);Need(!pirate.Vessel.docked,"Remote port lock");
        int heard=0,far=0;float peak=0;
        host.GotVoice=(id,bytes,gain,pan)=>{if(id==crew.Id){heard++;peak=gain;}};pirate.GotVoice=(id,bytes,gain,pan)=>far++;
        host.Vessel.p=Orbit.Point(0);host.State.Find(pirate.Self.ship).p=Orbit.Point(.37f);
        var pcm=new short[320];for(int i=0;i<pcm.Length;i++)pcm[i]=(short)((i%17-8)*400);
        var voice=VoicePacket.Encode(pcm);Need(VoicePacket.Valid(voice)&&VoicePacket.Decode(voice).Length==pcm.Length,"Voice codec frame round-trip (generated test signal, no mic)");
        crew.Talk(voice);Wait(()=>heard>0);int mark=host.State.frame;Wait(()=>host.State.frame>mark+6);Need(far==0&&peak>.3f,"Distant ship did not receive proximate voice");
        int id=crew.Id;string resume=crew.Resume;links.Remove(cs);cs.Dispose();Wait(()=>host.Connections==1);
        var replacement=new GameSession();member.resume=resume;using var reconnect=new Direct(replacement,member,addr,port,match);links.Add(reconnect);
        Wait(()=>replacement.Self!=null);Need(replacement.Id==id&&host.State.Count(host.Self.ship)==4,"Reconnect reclaims bridge slot");
        int start=host.State.frame;host.Input(new Order{op="move",z=1});Wait(()=>pirate.State.frame>start+24);
        Need(pirate.State.Find(host.Vessel.id).p.z>0,"Rival receives helm motion");
        Console.WriteLine($"Authoritative frames {host.State.frame}, total outgoing state {host.BytesSent} bytes");
    }
}