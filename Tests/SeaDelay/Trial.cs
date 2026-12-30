using Solar;
using System.Globalization;
using System.Text.Json;

static partial class SeaDelay {
    public static void Need(bool ok,string what){if(!ok)throw new InvalidOperationException(what);}
    static readonly JsonSerializerOptions Json=new(){WriteIndented=false};
    static bool Smoke(TextWriter log) {
        var sea=new Sea(200,0,7);
        var captain=sea.Request(0,"Captain");
        sea.Wait(()=>captain.View!=null,"join");
        captain.Log();
        Need(captain.View.readiness=="Lance Ready" && captain.Score(0,0),"not ready before shot");
        sea.To(3*355);
        int press=sea.Now;captain.Press("primary");
        Need(captain.View.readiness=="Pending","no immediate Pending");
        bool early=false;int seen=-1;
        sea.Wait(()=>captain.Score(1,0),"lance confirmation",sample:()=>{
            if(seen==captain.LastFrame)return;
            seen=captain.LastFrame;
            sea.Record("UI",new{seen,captain.View.readiness,score=captain.Score(1,0),hostLaunch=sea.W.events.Any(e=>e.kind=="laser")});
            if(!captain.Score(1,0)&&captain.View.readiness!="Pending")early=true;
        });
        Need(captain.Ship.special>0 && captain.Game.Vessel.special>0 && captain.Denied==0,"not a legal shot");
        log.WriteLine(JsonSerializer.Serialize(new {rtt=200,witness=true,sea.Trace},Json));
        int launch=captain.Orders.Single().Arrived;
        Need(launch>press && sea.Now>launch,"witness ordering");
        Console.WriteLine($"{(early?"FAIL":"PASS")} 200ms stale-frame witness, Space {press/3.0}ms, launch {launch/3.0}ms, log {sea.Now/3.0}ms: early Ready={early}");
        return !early;
    }
    static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        Console.WriteLine($"net {Environment.Version}; protocol {Codec.Protocol}; age limit {StationCheck.MaxAge}; unit 1/3 ms");
        using var log=new StreamWriter(Path.Combine(args[0],"events.jsonl"));
        bool edges=Edges(log);
        edges&=Smoke(log);
        if(args[1]=="smoke")return edges?0:1;
        using var rows=new StreamWriter(Path.Combine(args[0],"trials.jsonl"));
        int n=0, flashes=0, quickEarly=0, staleText=0, staleRetry=0, stale=0, onCueEarly=0, beforeDenial=0;
        foreach((int rtt,int jitter) in new[]{(60,8),(120,15),(200,25)})foreach(int spread in new[]{0,jitter}){
            for(int phase=0;phase<100;phase+=5){
                int seed=3001+phase*67+rtt*443;
                var sea=new Sea(rtt,spread,seed);
                try{
                    var times=new Voyage(sea,phase).Play();
                    foreach(var weapon in new[]{"Lance","Cannon"})if(times[weapon+"FalseReady"]>0)flashes++;
                    var chords=new List<object>();
                    foreach(int gap in new[]{0,50,100,150,200,250,350}){
                        var link=new Sea(rtt,spread,seed);
                        var chord=Chord(link,phase,gap);chords.Add(chord);
                        if(chord.refused){
                            stale++;
                            if(chord.early>0)beforeDenial++;
                            if(!chord.notice.Contains("expired",StringComparison.OrdinalIgnoreCase))staleText++;
                            if(chord.afterRetry!="")staleRetry++;
                        }else if(chord.early>0)quickEarly++;
                        log.WriteLine(JsonSerializer.Serialize(new {rtt,spread,phase,seed,gap,link.Trace},Json));
                    }
                    var cue=new Sea(rtt,spread,seed);
                    var onCue=Chord(cue,phase,-1);
                    Need(onCue.published && !onCue.refused,"shot at first real station cue was not accepted");
                    if(onCue.early>0)onCueEarly++;
                    log.WriteLine(JsonSerializer.Serialize(new {rtt,spread,phase,seed,gap=-1,cue.Trace},Json));
                    rows.WriteLine(JsonSerializer.Serialize(new {rtt,spread,phase,seed,times,chords,onCue,sea.Ages,sea.SnapshotGaps,sea.FrameDelays,sea.InputDelays,sea.Frames,sea.Up,sea.Down,sea.Clamps,sea.Denied},Json));
                    log.WriteLine(JsonSerializer.Serialize(new {rtt,spread,phase,seed,sea.Trace},Json));
                    n++;
                }catch(Exception ex){
                    Console.WriteLine($"ERROR rtt={rtt} spread={spread} phase={phase}: {ex}\n{JsonSerializer.Serialize(sea.Trace.TakeLast(8))}");
                    return 2;
                }
            }
            Console.WriteLine($"Completed {rtt}ms +/-{spread}ms one-way jitter; cumulative {n} voyages, {flashes} early ready indications");
        }
        Console.WriteLine($"{(flashes>0?"FAIL":"PASS")} {flashes}/{2*n} settled-seat shots showed Ready before the matching snapshot");
        Console.WriteLine($"{(quickEarly>0?"FAIL":"PASS")} {quickEarly}/{7*n-stale} accepted 4 -> Space actions flashed Ready; {stale} correctly refused by age");
        Console.WriteLine($"{(staleText+staleRetry>0?"FAIL":"PASS")} expiry not explained on {staleText}/{stale} denials; warning persisted after {staleRetry}/{stale} successful retries");
        Console.WriteLine($"{(onCueEarly>0?"FAIL":"PASS")} first Starboard 1 + Ready cue: {n}/{n} accepted, {onCueEarly} early Ready indications after Space");
        Console.WriteLine($"{(beforeDenial>0?"FAIL":"PASS")} {beforeDenial}/{stale} expired presses advertised Ready before the refusal arrived");
        return !edges||flashes+quickEarly+staleText+staleRetry+onCueEarly+beforeDenial>0?1:0;
    }
}
