using System;
using System.Net;
namespace Solar {
    /// <summary>The simulation runs exclusively on the host. A peer can send only its orders and voice.</summary>
    public sealed class Direct : IDisposable {
        public const int Port=28777;
        readonly Wire socket;
        readonly GameSession game;
        readonly Passage hello;
        readonly bool server;
        bool requested;
        public string Error=>socket.Error??"";
        // Stand-alone matches bind one explicit local interface, never wildcard or public IPv4.
        internal static bool PrivateBind(string address,out IPAddress ip){
            if(address=="localhost")address="127.0.0.1";
            if(!IPAddress.TryParse(address,out ip)||ip.ToString()!=address)return false;
            var b=ip.GetAddressBytes();
            return b.Length==4&&(IPAddress.IsLoopback(ip)||b[0]==10||b[0]==192&&b[1]==168||
                b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==100&&b[1]>=64&&b[1]<=127);
        }
        public Direct(GameSession session,Passage start,string address,int port,string code)
            :this(session,start,address,port,code,new Wire(),false){}
#if SOLAR_SECURE_SAIL
        public Direct(GameSession session,Passage start,string address,int port,string code,WireTls tls)
            :this(session,start,address,port,code,new Wire(tls),true){}
#endif
        private Direct(GameSession session,Passage start,string address,int port,string code,Wire transport,bool secure){
            if(port<1024||port>65535)throw new ArgumentException("Use a port from 1024 to 65535");
            if(string.IsNullOrWhiteSpace(code)||code.Length<8||code.Length>48)throw new ArgumentException("Use a private 8–48 character crew code");
            socket=transport;game=session;server=session.Hosting;hello=start;
            game.ValidVoice=VoicePacket.Valid;game.Send=socket.Send;
            socket.Joined+=Connected;socket.Message+=Receive;socket.Left+=session.Disconnect;
            try{
                if(session.Uncrewed||server&&secure){
                    if(!PrivateBind(address,out var bind))throw new ArgumentException("Use loopback or a private LAN/VPN IPv4 address");
                    socket.Listen(port,code,bind);
                }else if(server)socket.Listen(port,code);
                else socket.Connect(address,port,code);
                if(!string.IsNullOrEmpty(socket.Error))throw new InvalidOperationException(socket.Error);
            }
            catch{Dispose();throw;}
        }
        public void Poll(){socket.Poll();if(!server&&!requested&&socket.PeerId>0)Connected(0);}
        void Connected(int peer){if(server||requested)return;requested=true;game.Request(hello);}
        void Receive(int peer,byte[] packet){
            game.Receive(peer,packet);
            // An older host can assign a berth before we see its version. Release the link
            // without replacing the mismatch warning with a generic disconnect notice.
            if(!server&&game.Id==0&&packet.Length>0&&packet[0]==Codec.Accepted)Dispose();
        }
        public void Dispose(){socket.Joined-=Connected;socket.Message-=Receive;socket.Left-=game.Disconnect;game.Send=null;socket.Dispose();}
    }
}
