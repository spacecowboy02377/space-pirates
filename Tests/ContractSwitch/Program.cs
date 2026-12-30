using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Solar;

static partial class ContractSwitch {
    static string Evidence([CallerFilePath] string src="") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(src),"../../Evidence/ContractSwitch"));
    static void Minimal(string folder) {
        string original;
        using (var first=new Voyage(folder,true)) {
            first.Sign(3); original=first.Entry;
            Check(Primary(folder,2)==original,"signing did not reach disk before exit");
        }
        using var free=new Voyage(folder,false);
        free.Visit(2);
        Check(free.Entry==original && free.H.credits==250 && !free.W.HasPrizeOpponent(free.S),"unexpected reload or payout");
        var jobs=free.Offers;
        Console.WriteLine($"  #02 Raid sign only -> Free dock: {free.H.credits} cr, progress={free.H.progress}, ships={free.W.ships.Count}, offered=[{string.Join(",",jobs)}]");
        int replacement=jobs.FirstOrDefault(n=>n==1 || n==2);
        Check(replacement!=0,"no playable replacement offered after a clean port exit");
        free.Press("quest:"+replacement);
        Check(free.H.contract==replacement && free.H.credits==250 && free.H.progress==0,"replacement did not clear the prize without pay");
    }
    static void Replacement(string folder, bool fromRaid, int job) {
        string banked;
        using (var v=new Voyage(folder,fromRaid)) {
            v.Buy(1); v.Buy(4); v.Sign(3); banked=v.Entry;
            Console.WriteLine($"  {(fromRaid?"Raid":"Free")} banked {banked}");
            v.Dock(); v.AssertOffshore();
        }
        using (var v=new Voyage(folder,false)) {
            Check(v.Entry==banked && !v.recovered && !v.W.HasPrizeOpponent(v.S),"unexpected Free start");
            v.Tick(120*Hz);
            Check(v.W.ships.Count==1 && v.H.progress==0,"Free spawned a prize or marked progress");
            v.Visit(2);
            Check(v.Entry==banked,"first empty dock changed contract or balance");
            var offers=v.Offers;
            Console.WriteLine("  Free factor: "+string.Join(" | ",v.UI.View().items.Select(i=>i.text+" "+i.sub)));
            bool eligible=v.W.CanSignContract(v.H,v.S,job);
            int credits=v.H.credits;
            v.Press("quest:"+job);
            Console.WriteLine($"  {job}: rule={eligible} offered=[{string.Join(",",offers)}] after={v.Entry} notice='{v.G.Notice}'");
            Check(credits==v.H.credits && v.H.progress==0,"unearned replacement reward");
            Check(offers.Contains(job) && v.H.contract==job,"pending prize blocks the ore contract at the Free sail factor");
        }
        using (var after=new Voyage(folder,true)) {
            after.Dock();
            Check(after.H.contract==job && after.H.credits==55 && after.H.kit==1 && after.S.plates==1,"lost ore swap/refit on Raid re-entry");
        }
        using var delivery=new Voyage(folder,false);
        int cargo=Extract(delivery,job);
        Collect(delivery,cargo,175);
        Console.WriteLine($"  Swapped {Instruments.Contracts[job]} paid on delivery only: {delivery.H.credits} cr");
    }
    static int Main() {
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        int bad=0,total=0;
        void Run(string name,Action<string> test) {
            ++total;
            string folder=Path.Combine(Evidence(),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { test(folder); Console.WriteLine("PASS "+name); }
            catch (Exception e) { bad++; Console.WriteLine($"FAIL {name}: {e.Message}"); }
            finally { Directory.Delete(folder,true); }
        }
        Run("Clean port exit with no refits: Raid -> Free",Minimal);
        Run("Raid -> Free -> Iron",f=>Replacement(f,true,1));
        Run("Free -> Free -> Gold",f=>Replacement(f,false,2));
        Run("Concurrent same design refusal; other design allowed; sequential reuse",TwoSlots);
        Run("Solo Raid -> private host + crew + rejoin + same design rival -> solo Free",PrivateCrew);
        Run("Prize + wrong cargo, four changes of waters",WrongCargo);
        foreach (int job in new[]{1,2}) Run(Instruments.Contracts[job]+" Raid -> Free -> Raid -> Free -> Raid",f=>OreTransition(f,job));
        foreach (int design in new[]{2,5,10,24}) {
            string terms=design==2 || design==10?"accept":"execute";
            Run($"#{design:00} Free -> Raid -> Free -> Raid prize + backup recovery",f=>RaidReturn(f,design,terms));
        }
        Console.WriteLine($"{total-bad}/{total} passed");
        return bad==0?0:1;
    }
}
