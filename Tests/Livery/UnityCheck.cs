// Real managed simulation and mesh recipe; no Unity runtime or native object calls.
using System;
using System.Linq;
using System.Text.Json;
using Solar;

class UnityCheck {
    static void Check(bool pass,string reason) { if (!pass) throw new Exception(reason); }
    static object Data(Hand h,Ship ship) {
        var style = Livery.Select(h,ship);
        var m = Livery.Cut(style);
        Check(m.Triangles.Count/3<=240,"triangle budget");
        Check(m.Points.Count==m.UV.Count && m.Points.Count<600,"vertex budget");
        return new {
            h.id, h.rank, style.side, style.house,
            positions=m.Points.SelectMany(p=>new[]{p.x,p.y,p.z}),
            uv=m.UV.SelectMany(p=>new[]{p.x,p.y}), indices=m.Triangles
        };
    }
    public static void Main() {
        var w = new World(); var ship=w.Launch(1,"Corsair",2,12);
        var crew=w.people;
        Check(crew.Count==12 && crew.Count(x=>x.rank==2)==1 && crew.Count(x=>x.rank==1)==2 && crew.Count(x=>x.rank==0)==9,"roster");
        Check(crew.Select(h=>Livery.Select(h,ship).mesh).Distinct().Count()==12,"duplicate outfit");
        var first=crew.Select(h=>new { h.id,h.rank,h.name,h.ship,h.hp }).ToArray();
        var officer=crew[1];
        var original=Livery.Select(officer,ship);
        var prize=new Ship { id=2,leader=3 };
        officer.aboard=2;
        Check(Livery.Select(officer,prize)==original,"never wear the boarded ship's colours");
        Check(Livery.Select(officer,null)==original,"missing snapshot");
        Check(Livery.Select(new Hand{id=officer.id,rank=officer.rank},null)==original,"missing home");
        officer.aboard=0; officer.ship=2; prize.leader=ship.id;
        Check(Livery.Select(officer,prize)==original,"appointed ally");
        prize.leader=0;
        Check(Livery.Select(officer,prize).house!=original.house && Livery.Select(officer,prize).mesh==original.mesh,"defection");
        officer.ship=ship.id; officer.rebel=true;
        Check(Livery.Select(officer,ship).house==12,"mutiny");
        officer.rebel=false;
        for (int i=2;i<=12;i++) {
            Check(w.Enlist(i,"Guest",ship.id)!=null,"enlist");
            Check(crew.Select(h=>Livery.Select(h,ship)).Distinct().Count()==12,"mixed roster");
        }
        var swatches=Enumerable.Range(0,13).Select(i=>new[]{false,true}.Select(glow=>
            Livery.Palette(i,glow).SelectMany(c=>new int[]{c.r,c.g,c.b,c.a})));
        var samples=Enumerable.Range(0,3).SelectMany(rank=>Enumerable.Range(-32,64).Concat(new[]{int.MinValue,int.MaxValue})
            .Select(id=>Data(new Hand{id=id,rank=rank,ship=ship.id},ship)));
        Console.Write(JsonSerializer.Serialize(new { roster=first, samples, swatches }));
    }
}
