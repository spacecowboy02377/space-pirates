using Solar;
using UnityEngine;

static partial class Watch {
    // Twelve actual session identities. Compare the entire recipient matrix to the
    // boarding orders, not a second implementation of the host's range calculation.
    static void BoardingParty(Flight f,ProximityVoice v){
        var host=f.Session;
        using var rival=new Peer(0);
        var hands=Enumerable.Range(0,10).Select(_=>new Peer()).ToArray();
        try{
            var target=DisableRival(host,rival.Game);
            var peers=hands.Append(rival).ToArray();
            var ids=peers.Select(p=>p.Game.Id).Append(host.Id).ToArray();
            Check(host.State.people.Count(h=>!h.bot)==12&&ids.Distinct().Count()==12,"need 12 human seats");
            var away=new HashSet<int>{rival.Game.Id};
            f.Press("target:"+target.id);
            int phase=0;
            void Probe(string label){
                ++phase;
                short Marker(int id)=>(short)(phase*2048+Array.IndexOf(ids,id)*128);
                int[] Expected(int listener)=>ids.Where(id=>id!=listener&&away.Contains(id)==away.Contains(listener)).Order().ToArray();
                foreach(var peer in peers){
                    peer.Heard.Clear();
                    peer.Game.GotVoice=(id,block,gain,pan)=>{
                        Check(VoicePacket.Decode(block)[0]==Marker(id),label+": stale or misattributed sample");
                        peer.Heard.Add(id);
                    };
                }
                Microphone.Sample=Marker(host.Id)/32767f;
                Key(v,true);Key(v,true,.02);
                foreach(var peer in peers)peer.Game.Talk(VoicePacket.Encode(Enumerable.Repeat(Marker(peer.Game.Id),VoicePacket.SamplesPerPacket).ToArray()));
                foreach(var peer in peers)Check(peer.Heard.Order().SequenceEqual(Expected(peer.Game.Id)),label+": wrong listener set for "+peer.Game.Id);
                var output=f.gameObject.Sources.Where(s=>s.isPlaying).Select(s=>(short)(s.clip.First*32768)).Order();
                Check(output.SequenceEqual(Expected(host.Id).Select(Marker).Order()),label+": wrong host mix");
                Release(f,v);
            }
            void Cross(IEnumerable<Peer> group){
                foreach(var p in group){
                    p.Game.Input(new Order{op="board",n=target.id});
                    Check(host.State.Player(p.Game.Id).aboard==target.id,"could not board");
                    away.Add(p.Game.Id);
                }
            }
            Probe("11 home and 1 rival");
            f.Press("board");Check(host.Self.aboard==target.id,"captain failed to board");away.Add(host.Id);
            Cross(hands.Take(4));Probe("split 6/6");
            Cross(hands.Skip(4));Probe("12 aboard");
            rival.Game.Input(new Order{op="yield"});Check(target.mode==Mode.Surrendered,"terms failed");Probe("12 on terms");
            f.Press("accept");
            Check(target.mode==Mode.Prize&&ids.All(id=>host.State.Player(id).ship==host.Self.ship&&host.State.Player(id).aboard==0),"12-person settlement");
            away.Clear();Probe("12 reunited");
        }finally{Microphone.Sample=.25f;foreach(var p in hands)p.Dispose();}
    }
}
