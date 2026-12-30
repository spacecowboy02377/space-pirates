// Offline contract for managed mount and control code. No engine objects or editor.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using Solar;

class UnityCheck {
    static void Check(bool ok, string reason) { if (!ok) throw new Exception(reason); }
    static Vector3 Point(JsonElement p) => new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
    // Drive the real 30 Hz simulation and compare Unity's sampled output to
    // the corresponding rendered Three.js transforms, including input decay.
    static void Trace(string path) {
        var world=new World();var ship=world.Launch(7,"Test pilot",24);
        var mounts=IonWake.Layout(ship.design);
        var json=new JsonSerializerOptions{IncludeFields=true};
        using var log=new StreamWriter(path);float time=0;
        for(int i=0;i<150;i++) {
            var move=new Order {op=i==142?"brake":"move", z=i>=9&&i<45?1:0,
                x=i>=37&&i<70?-1:i>=78&&i<111?1:0, y=i>=110&&i<137?-1:0};
            Check(world.Act(7,move),"helm order");world.Step();time+=World.Dt;
            var levels=mounts.Select((a,k)=>a.Sample(ship,time,k)).Select(o=>new[]{o.length,o.opacity,o.gain});
            log.WriteLine(JsonSerializer.Serialize(new{world.frame,ship,levels},json));
        }
        Console.WriteLine($"{world.frame} real World.Act/Step samples written for frame parity");
    }
    public static void Main(string[] args) {
        using var data=JsonDocument.Parse(File.ReadAllBytes(args[0]));
        foreach(var hull in data.RootElement.EnumerateObject()) {
            var s=new Ship { id=7, design=int.Parse(hull.Name), throttle=1 };
            var mounts=IonWake.Layout(s.design);
            var measured=hull.Value.GetProperty("drives").EnumerateArray().Concat(hull.Value.GetProperty("trim").EnumerateArray()).ToArray();
            Check(mounts.Length==measured.Length,"mount count");
            for(int i=0;i<mounts.Length;i++) {
                var a=mounts[i];var m=measured[i];
                Check(a.area.ToString()==m.GetProperty("group").GetString(),"section");
                Check((a.at-Point(m.GetProperty(i<2?"center":"exit"))).sqrMagnitude<1e-10f,"anchor");
                Check((a.axis-Point(m.GetProperty("direction"))).sqrMagnitude<1e-10f,"axis");
                if(m.TryGetProperty("slats",out var slats)) {
                    Check(a.slats.Length==3,"slit count");
                    for(int k=0;k<3;k++) {
                        var slit=a.slats[k];var size=slats[k].GetProperty("size");
                        Check(Math.Abs(slit.y+a.at.y-Point(slats[k].GetProperty("center")).y)<1e-5f,"slit offset");
                        Check(slit.width==size[0].GetSingle() && slit.height==size[1].GetSingle(),"slit dimensions");
                    }
                }
            }
            string Active()=>string.Join("",Enumerable.Range(0,mounts.Length).Where(i=>mounts[i].Sample(s,.3f,i).length>0));
            Check(Active()=="01","mains only");
            float full=mounts[0].Sample(s,0,0).length;
            s.throttle=.3f;Check(mounts[0].Sample(s,0,0).length<full,"drive response");
            s.throttle=0;Check(Active()=="","idle");
            s.yaw=1;Check(Active()=="25","starboard");
            var pulse=mounts[2].Sample(s,0,2);
            Check(pulse.length<full*.4f && pulse.opacity!=mounts[2].Sample(s,.08f,2).opacity,"trim size and animation");
            s.yaw=-1;Check(Active()=="34","port");
            s.yaw=0;s.pitch=1;Check(Active()=="23","lift");
            s.pitch=-1;Check(Active()=="45","descent");
            s.throttle=1;s.docked=true;Check(Active()=="","docked");s.docked=false;
            foreach(Mode mode in Enum.GetValues(typeof(Mode))) if(mode!=Mode.Sailing) {s.mode=mode;Check(Active()=="",mode.ToString());}
            Console.WriteLine(hull.Name+": Unity managed positions, axes, slits, size, animation, signed inputs and shutdown OK");
        }
        if(args.Length>1)Trace(args[1]);
    }
}
