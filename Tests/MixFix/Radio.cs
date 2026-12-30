// Add one measurement to the private RadioWatch executable, not to the game.
// Lab substitutes every transport, time, microphone and Unity device call.
using System.Reflection;
using Solar;
using UnityEngine;

static class MixRadio {
    static int Main(string[] args) => Watch.Measure(args);
}

static partial class Watch {
    public static int Measure(string[] args) {
        if (!args.Contains("--mix")) return Main(args);
        if (!Console.IsOutputRedirected) return 2;
        var f = Start();
        try {
            using var left = new Peer();
            using var right = new Peer();
            var peers = new[] { left, right };
            for (int i=0; i<peers.Length; i++) new Instruments(peers[i].Game).Press("gun:"+i);
            const BindingFlags flags = BindingFlags.Instance|BindingFlags.NonPublic;
            var bridge = new Bridge(null,null);
            f.Session.GotVoice += typeof(Bridge).GetMethod("Hear",flags).CreateDelegate<Action<int,byte[],float,float>>(bridge);
            var queue = (Queue<byte[]>)typeof(Bridge).GetField("voice",flags).GetValue(bridge);
            var results = new List<object>();
            var rng = new Random(105);
            var noise = new double[2];
            double origin = AudioSettings.dspTime;
            for (int n=0; n<12; n++) {
                for (int i=0; i<peers.Length; i++) {
                    // Independent, bounded filtered-noise markers. No stored or captured speech.
                    var pcm = new short[VoicePacket.SamplesPerPacket];
                    for (int j=0; j<pcm.Length; j++) {
                        noise[i]=.75*noise[i]+.25*(2*rng.NextDouble()-1);
                        pcm[j]=(short)Math.Round(noise[i]*11000);
                    }
                    var talker = peers[i].Game;
                    var packet = VoicePacket.Encode(pcm);
                    var decoded = VoicePacket.Decode(packet);
                    int starts = Starts(f);
                    talker.Talk(packet);
                    Check(Starts(f)==starts+1 && queue.Count==1,"scheduled block missing");
                    var body = queue.Dequeue();
                    var voice = f.gameObject.Sources.Single(a=>a.isPlaying && a.clip.Pcm.SequenceEqual(decoded.Select(v=>v/32768f)));
                    Check(BitConverter.ToInt32(body)==talker.Id && BitConverter.ToSingle(body,4)==voice.volume &&
                          BitConverter.ToSingle(body,8)==voice.panStereo && body.Length==12+2*pcm.Length,"voice routing mismatch");
                    for(int j=0; j<pcm.Length; j++) Check(BitConverter.ToInt16(body,12+2*j)==decoded[j],"PCM mismatch");
                    Check(Math.Abs(voice.Start-origin-(.04+n*.02))<1e-6 && !voice.loop && voice.spatialBlend==0,"voice clock or routing");
                    results.Add(new { body, start=voice.Start-origin });
                }
                Advance(.02);
            }
            Check(Pending(f)>0 && Microphone.Starts==0,"no queued test or unexpected capture");
            f.EndGame();
            Check(Pending(f)==0,"speech survived leave");
            Console.WriteLine(Codec.Print(results));
            return 0;
        } finally { f.EndGame(); }
    }
}
