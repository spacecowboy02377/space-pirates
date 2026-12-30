using Solar;
using static Assure;

static partial class Replay {
    // Different signals have different lifetimes. Preserve a later unrelated refusal;
    // a stale Reloading toast must not contradict an actionable, acknowledged green light.
    static void Notice(bool guest,int kind,bool replace=false,bool retry=true) {
        using var r=new Match(); var p=guest?r.Join():r.Captain;
        string prefix="notice/"+(guest?"guest":"host")+"-"+kind+(replace?"-replace":retry?"":"-single");
        r.Arm(p,"gun:0",kind);r.Tick(3);
        int start=r.W.frame;
        var initial=r.Read(prefix+"/first",p,start,"ready",0,"primary","shot",kind);
        Need(initial.kind==kind,"missing control shot");
        int edge=Cadence[kind],seen=guest?((edge+2)/3)*3:edge;
        void Checkpoint(int t,string tag,bool fire=false) {
            r.Tick(start+t-r.W.frame);
            int elapsed=p.G.State.frame-start;
            bool pending=guest && elapsed==0;
            string expected=pending?"pending":elapsed<edge?"reload":"ready";
            string outcome=fire?(t<edge?"deny":"shot"):"";
            r.Read(prefix+"/"+tag,p,start,expected,edge-elapsed,fire?"primary":"",outcome,kind);
        }
        Checkpoint(0,"submitted");Checkpoint(1,"waiting");Checkpoint(3,"ack");
        Checkpoint(6,"retry",retry);
        Checkpoint(6,"same-frame");
        if(replace) {
            r.Press(p,"helm");
            Need(r.Actor(p).room==Room.Gun && p.G.Notice!="" && p.G.Notice!="Reloading","no newer, unrelated refusal");
        }
        Checkpoint(9,"next-frame");
        Checkpoint(edge-1,"last-closed");Checkpoint(seen,"first-open", !replace);
        if(!replace) {
            r.Tick(3);r.Read(prefix+"/after",p,start,"reload",edge-3,kind:kind);
        }
    }

    static void HotTransition() {
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(a,"gun:0",1);int start=r.Open(a,1);r.Press(a,"helm");
        r.Arm(b,"gun:0",2);
        r.Read("burst/stale-seat",b,start,"pending",0,"primary","safe");
        r.Read("burst/response",b,start,"pending");
        r.Tick(1);r.Read("burst/old-copy",b,start,"pending");
        r.Tick(2);r.Read("burst/ack",b,start,"reload",Cadence[1]-3,kind:2);
        r.Tick(3);Take("burst/retry",r,b,start,Cadence[1],2);
    }

    static void HeldMount() {
        // Track one uninterrupted operator after a hand-off; no probes until the edge.
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(a,"gun:0",1);int start=r.Open(a,1);r.Press(a,"helm");
        r.Press(b,"tab:2");r.Tick(3);
        r.Read("passive/choice",b,start,"observe");
        r.Arm(b,"gun:0",2);
        int edge=Cadence[1];int ready=((edge+2)/3)*3;
        foreach(int age in new[]{6,9,36,90,180,ready-3,ready}) {
            r.Tick(start+age-r.W.frame);
            Need(r.S.ammo==69,"uncommanded second round");
            if(age<edge)r.Read("passive/"+age,b,start,"reload",edge-age,kind:2);
            else Take("passive/open",r,b,start,edge,2);
        }
    }

    static void RetryBeforeFrame() {
        using var r=new Match();var p=r.Join();r.Arm(p,"gun:0",2);r.Tick(3);
        var start=r.Open(p,2);
        r.Read("quick/trigger",p,start,"pending",0,"primary","deny",2);
        r.Read("quick/refused",p,start,"pending",kind:2);
        r.Tick(1);r.Read("quick/old",p,start,"pending",kind:2);
        r.Tick(2);r.Read("quick/first-frame",p,start,"reload",Cadence[2]-3,kind:2);
        r.Tick(3);r.Read("quick/second-frame",p,start,"reload",Cadence[2]-6,kind:2);
        r.Tick(((Cadence[2]+2)/3)*3-6);Take("quick/open",r,p,start,Cadence[2],2);
    }
    // Prove a displayed zero is not necessarily a green light. The penultimate
    // sample is an actual retry, not a prediction from the hand's countdown.
    static void Boundary(bool guest,int kind) {
        using var r=new Match();var p=guest?r.Join():r.Captain;
        int edge=Cadence[kind];
        r.Arm(p,kind==4?"helm":"gun:0",kind==4?0:kind);
        r.Tick(3+(guest?(3-(edge-1)%3)%3:0));
        int start=r.Open(p,kind);
        string prefix=$"edge/{(guest?"peer":"captain")}-{kind}";
        r.Tick(edge-1);Need(p.G.State.frame==r.W.frame,"edge observation not confirmed");
        Take(prefix+"/last",r,p,start,edge,kind);
        r.Read(prefix+"/response",p,start,"reload",1,kind:kind);
        r.Tick(guest?3:1);
        Take(prefix+"/open",r,p,start,edge,kind);
    }

    static void Timing() {
        Notice(false,2);Notice(true,2);Notice(true,1);Notice(true,2,true);Notice(true,2,false,false);
        HotTransition();HeldMount();RetryBeforeFrame();
        foreach(int k in new[]{0,1,2,3,4})Boundary(false,k);
        Boundary(true,1);Boundary(true,2);
    }
}
