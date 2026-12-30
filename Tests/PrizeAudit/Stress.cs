using System;
using System.Linq;
using Solar;

static partial class Audit {
    static readonly int[] Designs={2,5,10,24};
    static void CheckCrew(World w,string context) {
        Check(w.ships.Count<=12 && w.people.Select(p=>p.id).Distinct().Count()==w.people.Count,context+": fleet size or duplicate hand");
        Check(w.people.All(p=>w.Find(p.ship)!=null && (p.aboard==0 || w.Find(p.aboard)!=null)),context+": orphaned hand");
        foreach(var ship in w.ships.Where(s=>s.mode==Mode.Sailing)) {
            var crew=w.people.Where(p=>p.ship==ship.id && !p.exiled).ToArray();
            Check(crew.Length>=3 && crew.Length<=12 && crew.Count(p=>p.rank==2)==1 && crew.Count(p=>p.rank==1)<=2,
                $"{context}: ship {ship.id}, crew={crew.Length}, captains={crew.Count(p=>p.rank==2)}, officers={crew.Count(p=>p.rank==1)}");
        }
    }
    static void Stress() {
        Test("capture-matrix",()=>{
            int accepted=0,executed=0;
            foreach(int design in Designs) for(int left=3;left<=12;left++) for(int right=3;right<=12;right++) foreach(bool fill in new[]{true,false}) {
                string key=$"design={design} crews={left}/{right} all-human={fill}";
                var w=new World(); var a=w.Launch(1,"Flag",design,left); var b=Nearby(w,a,2,right);
                int own=fill?left:2, rivals=fill?right:1;
                for(int i=1;i<own;i++) Setup(w.Enlist(2+i,"Mate",a.id)!=null,key+": enlist flagship");
                for(int i=1;i<rivals;i++) Setup(w.Enlist(100+i,"Mate",b.id)!=null,key+": enlist defenders");
                w.Populate(false); CheckCrew(w,key); Surrender(w,a,b);
                bool merged=Try(w,1,"accept",b.id);
                Check(merged==(own+rivals<=12),key+": wrong accept decision");
                if(!merged) {
                    Check(a.claims==0 && a.cargo==0 && b.mode==Mode.Surrendered && w.Count(b.id)==right,key+": failed accept mutated battle");
                    Do(w,1,"execute",b.id); executed++;
                } else accepted++;
                int payment=a.cargo;
                Check(!Try(w,1,"accept",b.id) && !Try(w,1,"execute",b.id) && a.cargo==payment && a.claims==1,key+": settlement replay");
                Do(w,1,"appoint",b.id,3); CheckCrew(w,key);
                int order=w.nodes[9].id; Do(w,1,"command",b.id,order); Check(!Try(w,3,"brake"),key+": disobedient prize");
                w.Leave(3); Ticks(w,10*30);
                CheckCrew(w,key);
                Check(b.ai && w.Captain(b.id).bot && b.nav==order,key+": bot did not take ordered prize");
                var rival=w.Player(2);
                Check(!rival.exiled && rival.hp>0 && (merged?rival.ship==a.id && rival.rank==0:rival.rank==2 && rival.ship!=b.id),key+": missing survivor or rescue");
            }
            Console.WriteLine($"  {accepted+executed} matchups: {accepted} accepted, {executed} over-cap refusals followed by bounties; each followed by appointment and bot takeover");
        });
        Test("mutiny-matrix",()=>{
            int rounds=0;
            foreach(int design in Designs) for(int size=3;size<=12;size++) foreach(int rebel in new[]{2,size}.Distinct()) {
                string key=$"design={design} crew={size} rebel={rebel}";
                var w=new World(); var a=w.Launch(1,"Captain",design,size);
                for(int i=2;i<=size;i++) Setup(w.Enlist(i,"Mate",a.id)!=null,key+": enlist");
                w.Populate(false); Do(w,1,"room",(int)Room.Cabin);
                Check(!Try(w,rebel,"strike",1),key+": friendly fire without declaration"); Do(w,rebel,"mutiny");
                for(int i=0;i<8 && w.Player(1).hp>0;i++) { Do(w,rebel,"strike",1); Ticks(w,26); }
                Check(w.Player(1).hp==0 && w.Captain(a.id).id==rebel && w.people.All(q=>!q.rebel),key+": mutiny resolution");
                CheckCrew(w,key); w.Leave(rebel); Ticks(w,13*30); CheckCrew(w,key);
                Check(w.Player(1).hp>0 && w.Player(1).rank==0 && !Try(w,1,"room",(int)Room.Helm) && w.Captain(a.id).hp>0,key+": death/turnover");
                rounds++;
            }
            Console.WriteLine($"  {rounds} mutinies, captain deaths, handovers and respawns");
        });
    }
}
