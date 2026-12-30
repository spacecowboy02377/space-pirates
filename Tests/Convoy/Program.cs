using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Solar;

sealed partial class Convoy {
    static Result Run(string scenario,Defence action,bool swap=true,bool strict=false) {
        Console.WriteLine("\n--- "+scenario+" ---");
        var c=new Convoy();
        try {
            c.Commission(); c.Depart();
            c.Cut(6,false,Defence.Active);
            var result=c.Cut(3,swap,action);
            if(action==Defence.Active) {
                c.InspectTransfer(); c.Bank(swap);
                if(swap) c.Refit();
                else { c.Pending(); c.RecoverPending(); }
            }
            Need(!strict || c.prompts.Count==0,"Trade recommended a blocked command; see PROMPT rows");
            Console.WriteLine("PASS "+scenario);
            return result;
        } catch(Exception) {
            c.Dump();
            foreach(var ev in c.W.events) Console.WriteLine($"{ev.frame}: #{ev.ship}: {ev.text}");
            throw;
        }
    }
    static void Compare(Result active,Result hold,Result field) {
        Need(hold.finish==field.finish && hold.finish==active.finish && hold.missileFrame==field.missileFrame && hold.missileFrame>0
            && V.Distance(hold.missilePosition,field.missilePosition)==0 && V.Distance(hold.missileVelocity,field.missileVelocity)==0,"different cut or missile, comparison invalid");
        Need(hold.fields==0 && field.fields==1 && hold.resolution?.Contains("Silk Knife")==true && field.resolution=="Shot deflected" && field.deflected==1,"missile not intercepted for the allied miner");
        Need(active.hull>field.hull && field.hull>hold.hull && field.air>hold.air && field.incoming==hold.incoming && active.incoming<hold.incoming,"no measured protection");
        Console.WriteLine($"PASS same #3 cut, miner hull at completion: hold {hold.hull:F2} | one escort field {field.hull:F2} | active {active.hull:F2}. Single L spared {field.hull-hold.hull:F2} hull.");
    }
    static int Main(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string mode=args.Length>1?"":args.SingleOrDefault()??"all";
        if(!new[]{"all","rotate","guard","--strict"}.Contains(mode)) { Console.Error.WriteLine("all | rotate | guard | --strict"); return 2; }
        try {
            if(mode=="guard") { Run("Dedicated guard",Defence.Active,false); return 0; }
            var active=Run("Rotating crews",Defence.Active,strict:mode=="--strict");
            if(mode=="all") {
                Run("Dedicated guard",Defence.Active,false);
                var hold=Run("Matched hold fire",Defence.Hold);
                var field=Run("Matched one field",Defence.Field);
                Compare(active,hold,field);
            }
            return 0;
        } catch(Exception e) { Console.Error.WriteLine("FAIL "+e); return 1; }
    }
}
