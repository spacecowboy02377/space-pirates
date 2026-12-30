using System;
using System.Linq;
using System.Text.Json;
using Solar;

static partial class GeometryTests {
    // Additional raking beam packets aimed through the visible root, not just the
    // outboard centre. SCF2 face 277 (fore) / 364 (aft), mirrored in the paired mesh.
    static void WingRoots() {
        foreach(int side in new[]{-1,1}) foreach(bool fore in new[]{true,false}) {
            var w=new World();var t=w.Launch(1,"Target",2);
            t.p=Orbit.Point(0);
            var p=fore?new V(side*4.222638f,-1.577932f,10.54583f):new V(side*4.589332f,-2.526959f,-14.828229f);
            var normal=new V(side*.08f,-1,0).Unit();
            w.shots.Add(new Bolt{p=At(t,p+normal*40),v=normal*-480,kind=3,damage=17,life=1});
            for(int i=0;i<3;i++) w.Step();
            var hit=w.holes.SingleOrDefault();
            Check(hit?.zone==(fore?Area.ForeSail:Area.AftSail) && V.Distance(hit.at,p)<.35f,
                  $"wing root at {Pos(p)} was {hit?.zone} at {Pos(hit?.at??default)}");
        }
    }

    static void Cloth(int design,JsonElement model) {
        var sails=model.GetProperty("sails").EnumerateArray().ToArray();
        int hits=0;
        var target=new World().Launch(1,"Helm",design);
        foreach (var zone in new[]{Area.ForeSail,Area.AftSail}) {
            var marker=World.Aim(target,(int)zone);
            Check(sails.Any(s=>s.GetProperty("group").GetString()==zone.ToString() &&
                  s.GetProperty("layer").GetString()=="upper" && V.Distance(marker,At(target,Vec(s)))<.001f),
                  $"{design:00} {zone}: marker off the cloth");
        }
        foreach (var sail in sails) {
            V p=Vec(sail), n=Vec(sail,"direction");
            var zone=Enum.Parse<Area>(sail.GetProperty("group").GetString());
            var name=sail.GetProperty("mesh").GetString();
            bool wing=sail.GetProperty("layer").GetString()=="lower";
            // Come up under the correct wing. Afterimage's other face is sheltered
            // behind PixelSkull. The others have a clear shot from their front face.
            if (wing) n=new V(Math.Sign(p.x),-.8f,0).Unit();
            else {
                n=new V(n.x,n.y*.4f,n.z).Unit();
                if (name=="Curtain_Afterimage") n=n*-1;
            }
            var hit=FireAt(design,p+n*96,p,wing?Area.Hull:zone,name);
            if (hit?.zone==zone && !hit.open && V.Distance(hit.at,p)<.9f) hits++;
            else Check(false,$"{name} wanted {zone} near {Pos(p)}, got {hit?.zone} at {Pos(hit?.at??default)}");
        }
        Console.WriteLine($"{design:00} {hits}/{sails.Length} cloth contacts near individual curtain anchors");
        if (design==2) {
            WingRoots();
            var empty=FireAt(2,new V(96,-12,6),new V(0,-12,6),Area.Hull,"empty space beneath wings");
            Check(empty==null,"hit empty space below Keelwing");
        }
        if (design==5) {
            var empty=FireAt(5,new V(0,16,100),new V(0,16,6),Area.ForeSail,"open sail gap");
            Check(empty==null,"hit empty space between Knife curtains");
        }
    }
}
