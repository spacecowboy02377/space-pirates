// Scripted orders, real rules/transport codec, memory-only Wire and device edges from RadioWatch.
using System.Reflection;
using Solar;
using UnityEngine;

static class Battlewake {
    static void Main() => Watch.Fight();
}

static partial class Watch {
    static void SendProbes(Flight flight, Peer[] peers) {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bridge = new Bridge(null, null);
        var dispatch = typeof(Bridge).GetMethod("Hear",flags).CreateDelegate<Action<int,byte[],float,float>>(bridge);
        var queue = (Queue<byte[]>)typeof(Bridge).GetField("voice",flags).GetValue(bridge);
        flight.Session.GotVoice += dispatch;
        var packets = new List<object>();
        var random = new Random(105);
        var noise = new double[peers.Length];
        double origin = AudioSettings.dspTime;
        // Structure mirrors MixFix/Radio: bounded filtered noise in two independent ADPCM streams.
        for(int n=0;n<12;n++) {
            for(int i=0;i<peers.Length;i++) {
                var samples = new short[VoicePacket.SamplesPerPacket];
                for(int j=0;j<samples.Length;j++) {
                    noise[i]=.75*noise[i]+.25*(random.NextDouble()*2-1);
                    samples[j]=(short)Math.Round(noise[i]*11000);
                }
                var packet=VoicePacket.Encode(samples);
                var decoded=VoicePacket.Decode(packet);
                int was=Starts(flight);
                peers[i].Game.Talk(packet);
                Check(Starts(flight)==was+1 && queue.Count==1,"missing or extra radio packet");
                var body=queue.Dequeue();
                var src=flight.gameObject.Sources.Single(s=>s.isPlaying && s.clip.Pcm.SequenceEqual(decoded.Select(v=>v/32768f)));
                Check(BitConverter.ToInt32(body)==peers[i].Game.Id && BitConverter.ToSingle(body,4)==src.volume &&
                    BitConverter.ToSingle(body,8)==src.panStereo && body.Length==12+2*decoded.Length,"radio path drift");
                for(int j=0;j<decoded.Length;j++) Check(BitConverter.ToInt16(body,12+2*j)==decoded[j],"radio PCM drift");
                Check(Math.Abs(src.Start-origin-(.04+n*.02))<1e-6 && !src.loop && src.spatialBlend==0,"managed schedule");
                packets.Add(new { body, start=src.Start-origin });
            }
            Advance(.02);
        }
        flight.Session.GotVoice -= dispatch;
        var master = AudioListener.volume;
        Check(Pending(flight)>0 && master==.83f && Microphone.Starts==0,"managed gain or device");
        flight.Mute();
        int starts=Starts(flight);
        peers[0].Game.Talk(Pulse);
        var muted=AudioListener.volume;
        Check(muted==0 && Pending(flight)==0 && Starts(flight)==starts,"queued or audible during mute");
        flight.Mute();
        var resumed=AudioListener.volume;
        Check(resumed==master && Pending(flight)==0,"managed unmute replay");
        peers[0].Game.Talk(Pulse);
        Check(Pending(flight)==1 && Microphone.Starts==0,"fresh voice after unmute");
        Console.WriteLine(Codec.Print(new {master,muted,resumed,packets}));
    }

    public static void Fight() {
        var flight=Start();
        try {
            // Default launch points: Keelwing at zero, two Shearwaters on opposite beams.
            using var port=new Peer(0);
            using var starboard=new Peer(0);
            using var radioA=new Peer();
            using var radioB=new Peer();
            var game=flight.Session;var w=game.State;
            var a=new Instruments(port.Game);var b=new Instruments(starboard.Game);
            flight.Press("assist");flight.Press("deck");
            a.Press("gun:1");b.Press("gun:0");
            new Instruments(radioA.Game).Press("gun:0");new Instruments(radioB.Game).Press("gun:1");
            Check(game.Vessel.hold && game.Self.Outside(),"repair watch / exposure");
            void Cannon(Instruments keys,Peer shooter,Area area) {
                keys.Press("target:"+game.Vessel.id);keys.Press("area:"+(int)area);keys.Press("kind:0");
                int n=w.shots.Count;keys.Press("primary");
                Check(w.shots.Count==n+1 && w.shots.Last().kind==0 && w.shots.Last().gunner==shooter.Game.Id,
                    "rejected cannon: "+shooter.Game.Notice);
            }
            for(int tick=1;tick<=1170;tick++) {
                if(w.frame==444)Cannon(a,port,Area.Hull);
                if(w.frame==588)flight.Press("repair:"+w.holes.Single().id);
                if(w.frame==679)Cannon(b,starboard,Area.ForeSail);
                if(w.frame==681)Cannon(a,port,Area.Hull);
                if(w.frame==801)Cannon(a,port,Area.ForeSail);
                if(w.frame==801)Cannon(b,starboard,Area.Hull);
                if(w.frame==891)flight.Press("cabin");
                game.Tick();
                if(w.frame%3!=0 || w.frame<411)continue;
                Check(Codec.Print(radioA.Game.State)==Codec.Print(w),"decoded snapshot mismatch");
                if(w.frame==690)SendProbes(flight,new[]{radioA,radioB});
                Console.WriteLine(Codec.Print(new {world=radioA.Game.State,listener=game.Id,time=(w.frame-411)/30.0}));
            }
        } finally {flight.EndGame();}
        Check(Pending(flight)==0 && Microphone.Starts==0,"audio after exit");
    }
}
