using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Solar;

static partial class GeometryTests {
    // A surface-coverage measurement, separate from the outside-in command shots.
    // Fire a short probe at EVERY source triangle along its own normal on both sides.
    // A nearby *different* zone, an empty pass, or contact >50 cm away scores zero.
    static void Coverage(int design,JsonElement model,[CallerFilePath]string file="") {
        var path=Path.Combine(Path.GetDirectoryName(file),"../../Unity/Assets/Resources/Fleet",$"{design:00}.bytes");
        using var b=new BinaryReader(File.OpenRead(path));
        if (new string(b.ReadChars(4))!="SCF2" || b.ReadInt32()!=design) throw new InvalidDataException(path);
        int materials=b.ReadInt32(),blocks=b.ReadInt32();
        for(int i=0;i<materials;i++) {
            b.ReadString(); b.BaseStream.Seek(32,SeekOrigin.Current);
            b.BaseStream.Seek(b.ReadInt32(),SeekOrigin.Current);
        }
        var sails=model.GetProperty("sails").EnumerateArray().ToDictionary(q=>q.GetProperty("mesh").GetString());
        var w=new World();var t=w.Launch(1,"Fixture",design);
        t.p=Orbit.Point(0);
        for(int i=0;i<blocks;i++) {
            b.ReadUInt16();string name=b.ReadString();
            int vertices=b.ReadInt32(),indices=b.ReadInt32();
            if(!sails.Remove(name,out var sail)) {
                b.BaseStream.Seek(48L*vertices+indices*(vertices<65536?2:4),SeekOrigin.Current);
                continue;
            }
            var zone=Enum.Parse<Area>(sail.GetProperty("group").GetString());
            var points=new V[vertices];
            for(int j=0;j<vertices;j++) {
                points[j]=new V(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                b.BaseStream.Seek(36,SeekOrigin.Current);
            }
            V Point()=>points[vertices<65536?b.ReadUInt16():b.ReadInt32()];
            double total=0,covered=0;
            for(int j=0;j<indices;j+=3) {
                V a=Point(),c=Point(),d=Point(),p=(a+c+d)/3;
                V cross=V.Cross(c-a,d-a),n=cross.Unit();
                double area=cross.Length()*.25; // triangle half-cross, two windings
                total+=area;
                w.holes.Clear(); w.shots.Clear();
                w.shots.Add(new Bolt{p=At(t,p+n*.65f),v=n*-151,damage=.001f,life=1});
                w.Step();
                if(w.holes.Count==1 && w.holes[0].zone==zone && V.Distance(w.holes[0].at,p)<=.5f) covered+=area;
            }
            double ratio=covered/total;
            Console.WriteLine($"  {name,-28} {indices/3,4} probes  {covered,6:F2}/{total,6:F2} m²  {ratio,7:P2}");
            Check(Math.Abs(total-sail.GetProperty("area").GetDouble())<.01,$"{name}: SCF2 cloth area");
            // Wing roots run into the hull. Those portions must NOT override earlier hull impacts.
            Check(ratio>=(sail.GetProperty("layer").GetString()=="lower"?.80:.95),$"{name}: surface coverage {ratio:P2}");
        }
        Check(sails.Count==0 && b.BaseStream.Position==b.BaseStream.Length,$"{design:00}: incomplete SCF2 pass");
    }
}
