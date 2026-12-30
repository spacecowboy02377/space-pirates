using Solar;
using static Assure;

static class Assure {
    public static void Need(bool ok,string reason) {
        if(!ok)throw new InvalidOperationException(reason);
    }
}

// Establish the clock from customer actions, not from delay fields, source formulas, or HUD text.
// The same man, same post, target in arc and no change of ammunition is the matched control.
static partial class Replay {
    public static readonly Dictionary<int,int> Cadence = new();
    static int Control(int weapon) {
        using var r = new Match();
        var p = r.Captain;
        r.Arm(p,weapon==4?"helm":weapon==5?"look:0":"gun:0",weapon>=4?1:weapon);
        int kind = weapon==5?2:weapon;
        var first = r.Attempt(p);
        Need(first.kind==kind,"control first shot "+weapon);
        for(int age=1;age<=600;age++) {
            r.Tick(1);
            var trial=r.Attempt(p);
            Need(trial.kind==-1 || trial.kind==kind,"unexpected control round");
            if(trial.kind==kind) {
                Need(age>1,"double-fired unchanged post");
                return age;
            }
        }
        throw new Exception("control never fired again "+weapon);
    }

    static void Relay(int oldKind,int nextKind,int when) {
        using var r = new Match();
        var mate = r.Join();
        r.Arm(mate,"gun:0",oldKind); r.Tick(3);
        int start = r.Open(mate,oldKind);
        r.Press(mate,"cabin");
        r.Arm(r.Captain,"gun:0",nextKind);
        r.Tick(when);
        Take($"captain/{oldKind}-{nextKind}/{when}",r,r.Captain,start,Cadence[oldKind],nextKind);
    }

    static void Main() {
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        Wire.WaitForPoll=false;
        foreach(int k in new[]{0,1,2,3,4,5}) Cadence[k]=Control(k);
        Cadence[6]=SidearmControl();
        // Public BatteryDrill control envelope, not an assumed release tick.
        int[] nominal={108,204,33,93,540,33};
        for(int k=0;k<nominal.Length;k++)Need(Cadence[k]>=nominal[k] && Cadence[k]<=nominal[k]+1,"control cadence outside documented envelope: "+k);
        Need(Cadence[2]<Cadence[1] && Cadence[2]==Cadence[5],"expected repeater < missile and point defence = repeater");
        Console.WriteLine(Codec.Print(new{cadence=Cadence,runtime=Environment.Version.ToString()}));
        Transfers();Timing();Contexts();
    }
}
