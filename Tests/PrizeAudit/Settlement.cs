using System.Linq;
using Solar;

static partial class Audit {
    static void Settlement() {
        Test("stale-hit-salvage",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2);
            var c=Nearby(w,b,3); Disable(w,b,c);
            Do(w,1,"board",b.id); Do(w,2,"yield"); Do(w,1,"accept",b.id);
            Setup(a.claims==1 && c.claims==0 && w.Count(b.id)==0,"first settlement");
            w.Hit(a,Area.Hull,125,c.id);
            int afterFlag=c.cargo;
            Ticks(w,2);
            Check(c.claims==1 && c.cargo==afterFlag,$"third party destroyed only the flagship but got {c.claims} claims; cargo {afterFlag}->{c.cargo} on automatic prize loss ({b.mode})");
        });
        Test("empty-prize-salvage",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2); var c=Nearby(w,b,3);
            w.Hit(b,Area.Hull,80,a.id); Surrender(w,a,b); Do(w,1,"accept",b.id);
            Setup(w.Count(b.id)==0 && a.claims==1 && b.mode==Mode.Prize,"uncrewed prize");
            if(Try(w,3,"special",b.id,(int)Area.Hull)) Ticks(w,45);
            Check(c.claims==0 && c.cargo==0,$"shooting already paid, empty {b.name} gave a second claim and {c.cargo} cargo; mode={b.mode}");
        });
        Test("empty-prize-slot",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2);
            for(int i=3;i<=12;i++) Setup(w.Launch(i,"Other",2)!=null,"fill world");
            w.Populate(false); Surrender(w,a,b); Do(w,1,"accept",b.id);
            w.Hit(a,Area.Hull,125,w.Player(3).ship); Ticks(w,40*30);
            Setup(w.Count(b.id)==0,"prize has crew");
            bool joined=w.Launch(13,"Replacement",2)!=null;
            Check(joined && w.ships.Count<=12,$"40s later: uncrewed wreck={b.mode}, age timer={b.wreck:F0}, {w.ships.Count} slots; replacement denied={!joined}");
        });
        Test("recapture-loop",()=>{
            // After initial placement every hit goes through the lance and swept collision model.
            var w=new World(); var a=w.Launch(1,"Flag",2,3); var b=Nearby(w,a,2);
            b.p=a.p+a.f*50; w.Populate(false);
            int initialLoot=0,rounds=0;
            for(int n=0;n<6;n++) {
                if(n>0) Ticks(w,19*30);
                if(!Try(w,1,"special",b.id,(int)Area.Drive)) break;
                Ticks(w,15);
                if(!Try(w,1,"board",b.id) || !Try(w,2,"yield") || !Try(w,1,"accept",b.id)) break;
                rounds++;
                if(n==0) initialLoot=a.cargo;
                if(!Try(w,1,"appoint",b.id,2) || !Try(w,2,"break")) break;
            }
            Setup(rounds>0 && initialLoot>0,"first lance/boarding failed: "+string.Join(",",w.holes.Select(x=>x.zone)));
            Check(a.claims==1 && a.cargo==initialLoot,$"same two players, same empty hull, {rounds} lance/surrender cycles: {a.claims} claims, {a.cargo} cargo (first {initialLoot})");
        });
    }
}
