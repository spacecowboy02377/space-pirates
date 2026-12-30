using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Solar;

// Same fixed orders, launches and clocks as the Trials soak. Observe every second
// without mutating the world. Compare AI decisions and public outcomes, not packet sizes.
static class WatchDrill {
    static void Main() {
        var fields=new DefaultJsonTypeInfoResolver();
        fields.Modifiers.Add(t=>{
            for(int i=t.Properties.Count-1;i>=0;i--) {
                var p=t.Properties[i];
                if(t.Type==typeof(Hand) && (p.Name=="x" || p.Name=="z"))t.Properties.RemoveAt(i);
            }
        });
        var options=new JsonSerializerOptions{IncludeFields=true,TypeInfoResolver=fields};
        var commands=new[]{"home","next","gun","cabin","volley","primary","round","helm","course","helm","next","look","flare","market","dock","helm","sector","volley","helm","course","mine","repair","ore","assist","brake","sector","primary","volley","helm","next","course","helm","repair","primary","volley","board"};
        foreach(int design in new[]{2,5,10,24}) {
            var g=new GameSession();g.Begin(new Passage{name="Pilot",design=design,raid=true,crew=12});
            var ui=new Instruments(g);var prng=new Random(732+design);var w=g.State;
            using var outcome=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int count=0, botSamples=0;
            for(int j=0;j<30*900;j++) {
                if(j%44==0 && g.Vessel.Lost()) {if(g.Vessel.wreck<=25)ui.Press("relaunch");}
                else if(j%31==0)ui.Press(commands[prng.Next(commands.Length)]);
                g.Tick();if(j%30!=0)continue;
                count++;botSamples+=w.people.Count(h=>h.bot);
                // Include non-wire watch decisions, axes, claims and timers as well.
                outcome.AppendData(JsonSerializer.SerializeToUtf8Bytes(w,options));
                if(count%60==0)Console.WriteLine($"WATCH {design:00} second {count:000} bots={botSamples} outcome={Convert.ToHexString(outcome.GetHashAndReset())}");
            }
            if(count!=900 || botSamples==0)throw new InvalidOperationException("incomplete watch");
        }
    }
}
