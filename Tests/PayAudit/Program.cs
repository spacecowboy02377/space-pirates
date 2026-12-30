using Solar;
using System.Globalization;
using System.Text;

static partial class Pay {
    static int Main(string[] args) {
        Console.OutputEncoding=Encoding.UTF8;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool strict=args.Contains("--strict");
        var cases=new Dictionary<string,Action> {
            ["range"]=RangeAndMagazine, ["rotation"]=()=>Rotation(strict), ["posts"]=()=>Salvo(12,"posts"),
            ["repeat"]=RepeatGold, ["relay"]=()=>PanelRelay(strict),
            ["first-relaunch"]=()=>Relaunch(0), ["last-relaunch"]=()=>Relaunch(11),
            ["hired"]=()=>Salvo(3,"hired"), ["medbay"]=()=>Salvo(12,"medbay"),
            ["watch"]=Watch, ["resume-before"]=()=>Relief(true), ["resume-after"]=()=>Relief(false),
            ["dock"]=DeferredReceipt, ["theft"]=()=>StolenOre(false), ["betrayal"]=()=>StolenOre(true)
        };
        foreach(int n in new[]{3,4,6,12}) {
            foreach(string mode in new[]{"helm","early","late"}) cases[mode+n]=()=>Salvo(n,mode);
            cases["gold"+n]=()=>Gold(n);
            cases["raid"+n]=()=>Raid(n);
        }
        int failed=0;
        var names=args.Where(arg=>arg!="--strict").ToArray();
        if(names.Length==0) names=cases.Keys.ToArray();
        foreach(string name in names) {
            try { cases[name](); Console.WriteLine("PASS "+name); }
            catch(Exception ex) { failed++; Console.WriteLine($"FAIL {name}: {ex}"); }
        }
        Console.WriteLine($"{names.Length} cases: {names.Length-failed} passed, {failed} failed");
        return failed==0?0:1;
    }

    // A station can have only one occupant; is the reload also per station?
    static void Rotation(bool strict) {
        var m=new Match(12); var rival=m.Join(0); int id=rival.Vessel.id;
        m.Tick(183);
        foreach(var g in m.Team) {
            m.Press(g,"gun:0");
            Check(m.Hand(g).room==Room.Gun && m.Hand(g).slot==0,"failed to take gun 0");
            g.Input(new Order{op="fire",n=id,m=(int)Area.Hull}); // measure via host bolts, not Input's return
            // No snapshot between claim, reload refusal and exit in this wire stress test.
            // A panel exit would be stamped with the pre-claim revision; PanelRelay waits for it.
            m.Order(g,"room",(int)Room.Cabin);
            Check(m.Hand(g).room==Room.Cabin,"battery not vacated");
        }
        int fired=m.W.shots.Count;
        Check(fired>=1 && fired<=12 && m.S.ammo==70-fired && m.W.shots.All(b=>b.kind==0 && b.target==id &&
              V.Distance(b.p,m.W.shots[0].p)<.001f),"not a same-muzzle volley");
        m.Press(m.Host,"gun:2"); m.Order(m.Host,"fire",id,1,ok:false); // first gunner still cooling down
        m.Press(m.Host,"helm");
        Console.WriteLine($"  {(fired>1?"FINDING":"guarded")} one muzzle at frame {m.W.frame}: {fired} cannons, {m.S.ammo} ammo; same hand switching guns denied");
        Check(!strict || fired==1,$"one mount accepted {fired} rounds within one reload");
        if(fired>=5) {
            m.Until(()=>m.W.Find(id).mode==Mode.Split,30,"rotation volley missed");
            m.Until(()=>m.S.combat==0,970,"rotation lock");
            var shares=Bank(m,26,0);
            Console.WriteLine("  rotating gunners still banked just "+shares.Sum()+" cr "+Vector(shares));
        }
    }
}
