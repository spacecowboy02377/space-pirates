using Solar;

static partial class Trade {
    static void Extraction() {
        Test("mining-deadlines",()=>{
            var w=new World(); var s=w.Launch(1,"Cutter",2); w.SeedBelt();
            var times=new SortedDictionary<int,int>(); var late=new List<int>();
            Check(w.nodes.Count==32 && w.nodes.All(n=>n.duration>=10 && n.duration<=60),"invalid belt or times outside 10-60s");
            foreach(var n in w.nodes) {
                s.p=n.p; int start=w.frame, cargo=s.cargo, gold=s.gold;
                Do(w,1,"mine",n.id); Tick(w,n.duration*30-1);
                Check(s.cargo==cargo && s.gold==gold && n.progress>0 && n.owner==s.id,$"node {n.id} paid early or lost owner");
                w.Step();
                if(n.owner!=0) {
                    if(late.Count==0) Console.WriteLine($"  tick {w.frame-start} of {n.duration*30}: progress={n.progress:R}, owner={n.owner}, cargo delta={s.cargo-cargo+s.gold-gold}");
                    late.Add(n.id); w.Step();
                }
                times[n.duration]=w.frame-start;
                Check(n.owner==0 && n.progress==0 && n.cool>0 && s.cargo==cargo+(n.gold?0:n.worth) && s.gold==gold+(n.gold?n.worth:0),
                    $"node {n.id} failed to settle once: progress={n.progress:F6}, delta={s.cargo-cargo}+{s.gold-gold}");
                Check(!Try(w,1,"mine",n.id) && w.Player(1).credits==250,"repeated paid node or changed wallet in orbit");
            }
            Console.WriteLine($"  {w.nodes.Count} nodes, seconds:ticks "+string.Join(", ",times.Select(p=>$"{p.Key}:{p.Value}")));
            Check(late.Count==0,$"{late.Count} nodes exceeded posted extraction time: {string.Join(",",late)}");
        });
    }
}
