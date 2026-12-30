using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using Solar;

// Run against the private published assembly. Wire.Listen intentionally binds all interfaces
// for LAN play. Supply only a loopback listener here; never open that production LAN endpoint.
static class LoopbackPeer {
    static void Main(){
        using var wire=new Wire();
        using var listener=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp){Blocking=false};
        listener.Bind(new IPEndPoint(IPAddress.Loopback,0));
        int port=((IPEndPoint)listener.LocalEndPoint).Port;
        string code=Guid.NewGuid().ToString("N");
        const BindingFlags local=BindingFlags.NonPublic|BindingFlags.Instance;
        if(!(bool)typeof(Wire).GetMethod("Begin",local).Invoke(wire,new object[]{port,code}))
            throw new InvalidOperationException(wire.Error);
        listener.Listen(2);
        typeof(Wire).GetField("listener",local).SetValue(wire,listener);
        var host=new GameSession{Send=wire.Send,ValidVoice=VoicePacket.Valid};
        host.Begin(new Passage{name="Loopback",design=2,crew=4});
        wire.Message+=host.Receive;
        wire.Left+=host.Disconnect;
        Console.WriteLine($"{listener.LocalEndPoint} {code}");
        var watch=Stopwatch.StartNew();
        double next=0;
        while(watch.ElapsedMilliseconds<30000){
            wire.Poll();
            while(next<=watch.Elapsed.TotalSeconds){host.Tick();next+=World.Dt;}
            Thread.Sleep(2);
        }
    }
}
