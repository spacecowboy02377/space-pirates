using Solar;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

// Emit the managed Unity vertex stream and linear atlas as well as the actual
// simulation snapshots, for a separate GPU replay on a machine without Unity.
static class Study {
    public static void Write(string folder){
        Directory.CreateDirectory(folder);
        var rgba=BreachFX.Atlas();
        File.WriteAllBytes(Path.Combine(folder,"atlas.rgba"),MemoryMarshal.AsBytes(rgba.AsSpan()).ToArray());
        var options=new JsonSerializerOptions{IncludeFields=true};
        using var output=new StreamWriter(Path.Combine(folder,"states.jsonl"));
        using var reel=new StreamWriter(Path.Combine(folder,"motion.jsonl"));
        foreach(int design in new[]{2,5,10,24}){
            var w=new World();var ship=w.Launch(7,"Test pilot",design);var h=w.Player(7);
            // Fire a real swept kind-3 bolt at the broadside. Let CombatGeometry
            // decide the contact, area and wound flags, not a hand-placed mark.
            w.shots.Add(new Bolt{id=700,kind=3,damage=17,life=1,p=ship.At(11,.32f,.55f),v=ship.Right()*-480});
            w.Step();
            if(w.holes.Count!=1||w.holes[0].zone!=Area.Hull)throw new Exception("unexpected projectile contact");
            var hole=w.holes[0];
            var batch=new BreachFX.Batch();
            string Serialize(string name,BreachFX.Batch buffer){
                var vertices=Convert.ToBase64String(MemoryMarshal.AsBytes(buffer.vertices.AsSpan(0,buffer.count)));
                return JsonSerializer.Serialize(new{name,w,h,vertices},options);
            }
            void Record(string name){
                batch.time=.07f;batch.Compose(w,ship,h,0);
                output.WriteLine(Serialize(name,batch));
                Console.WriteLine($"{name}: frame {w.frame}, pressure {ship.pressure:n1}, {batch.count/4} quads");
            }
            void Order(string op,int n){if(!w.Act(7,new Order{op=op,n=n}))throw new Exception(op+" rejected");}
            void Step(int n){for(int i=0;i<n;i++)w.Step();}
            Step(24);Record("hull-"+design.ToString("00"));
            if(design!=24)continue;
            var moving=new BreachFX.Batch();
            void Take(string name,int frames,int stride=1){
                for(int i=0;i<frames;i++){
                    Step(stride);moving.Compose(w,ship,h,World.Dt);reel.WriteLine(Serialize(name,moving));
                }
            }
            Take("hull-24",55);Step(980);Take("low-pressure",45);Record("low-pressure");
            Order("room",(int)Room.Cabin);Record("intake");
            Order("patch",hole.id);Step(26);Take("deploy",42);Record("deploy");Step(100);
            if(hole.done<=w.frame)throw new Exception("no active robot");
            Step(hole.done-w.frame-78);Record("weave");
            Take("weave",77);Take("latch",8);Record("latch");Take("latch",26);Record("inside");
            Take("refilled",40,10);Step(32);
            if(ship.pressure!=100||ship.air>=100)throw new Exception("cabin did not repressurise separately from the reserve");
            Record("refilled");
            Order("room",(int)Room.Helm);Record("scar");Take("scar",36);
            Order("room",(int)Room.Deck);Order("patch",hole.id);Step(494);Record("outside");
            Take("outside",hole.done-w.frame-1);Take("restored",21);Record("restored");
            if(w.holes.Count!=0||ship.hull!=100)throw new Exception("incomplete exterior repair");
        }
    }
}
