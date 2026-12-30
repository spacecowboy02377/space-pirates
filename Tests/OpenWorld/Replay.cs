using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Solar;

sealed partial class Voyage
{
    static string StateDigest(World w) => Codec.Print(Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(Codec.Print(w)))));

    // No pilot decisions here: replay the recorded input frames. Unlike the audit's direct
    // World.Act calls, every remote order here crosses the actual in-memory peer boundary.
    static int Replay(string path)
    {
        GameSession host=null;
        var clients=new Dictionary<int,GameSession>();
        string label=null;
        int orders=0, sessions=0, joins=0;
        foreach(var line in File.ReadLines(path).Skip(1))
        {
            var fields=line.Split('\t');
            string name=fields[0], kind=fields[3], payload=fields[4];
            int frame=int.Parse(fields[1]), id=int.Parse(fields[2]);
            bool accepted=fields[5]=="1";
            if (kind=="begin")
            {
                Require(host==null && frame==0,"bad session boundary");
                clients.Clear(); label=name;
                host=new GameSession(); host.Begin(Codec.Read<Passage>(payload));
                host.Send=(_,__)=>{};
                continue;
            }
            Require(host!=null && name==label && frame>=host.State.frame && frame<=12*3600*Hz,"invalid replay frame");
            while (host.State.frame<frame) host.Tick();
            bool ok=true;
            switch(kind)
            {
                case "join":
                    var client=new GameSession();
                    client.Send=(_,b)=>host.Receive(id,b);
                    host.Send=(to,b)=>{ if(to==id) client.Receive(0,b); };
                    client.Request(Codec.Read<Passage>(payload));
                    host.Send=(_,__)=>{};
                    ok=client.Id!=0;
                    if(ok) clients.Add(client.Id,client);
                    joins++;
                    break;
                case "leave":
                    host.Disconnect(id);
                    break;
                case "input":
                    var cmd=Codec.Read<Order>(payload);
                    if (id==1) ok=host.Input(cmd);
                    else
                    {
                        var from=clients[id];
                        int prior=from.NoticeId;
                        host.Send=(_,b)=>from.Receive(0,b);
                        ok=from.Input(cmd) && from.NoticeId==prior;
                        host.Send=(_,__)=>{};
                    }
                    orders++;
                    break;
                case "end":
                    Require(payload==StateDigest(host.State), $"{label}: final public World differs at {frame}");
                    Console.WriteLine($"MATCH {label} f={frame} public state SHA-256 {payload}");
                    host=null; sessions++;
                    break;
                default: throw new InvalidDataException(kind);
            }
            Require(ok==accepted, $"{name} f={frame}: changed result for {kind} {payload}");
        }
        Require(host==null && sessions>0,"incomplete trace");
        Console.WriteLine($"REPLAY OK: {sessions} final worlds, {orders} commands, {joins} join requests; GameSession.Tick throughout.");
        return 0;
    }
}
