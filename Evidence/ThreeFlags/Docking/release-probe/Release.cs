using System;
using System.Linq;
using Solar;

sealed partial class Battle {
    void Release(string action) {
        Board(red[1],G); Do(red[1],"room",(int)Room.Cabin);
        Tick(90); Do(host,"yield");
        float spent=R.combat; int start=W.frame;
        Check(spent>0 && spent<32,"old lock did not decay");
        Do(red[0],action,G.id); Home(red[1],R);
        Check(R.combat==32 && R.claims==1 && G.mode==Mode.Prize,"failed to renew 32 second lock");
        Console.WriteLine($"{action} f={start} remaining={spent:R}s renewed={R.combat:R}s");
        Do(red[0],"course",-1); Tick(32*30-1);
        Check(R.combat>0,"lock lifted before 32 seconds");
        while(R.combat>0 && W.frame-start<=32*30) {
            Check(World.Helm(H(red[0]),R) && V.Distance(R.p,Orbit.Port())<=99 && W.people.All(p=>p.aboard==0),"other dock guard present");
            Do(red[0],"dock",deny:true);
            Check(!R.docked && red[0].Notice=="Port closed until combat ends","wrong refusal");
            Console.WriteLine($"{action} f={W.frame} ticks={W.frame-start} combat={R.combat:R} docked={R.docked} {red[0].Notice}");
            Tick(1);
        }
        Check(R.combat==0,"lock outlasted countdown");
        Do(red[0],"dock"); Check(R.docked,"dock not accepted at release");
        Console.WriteLine($"{action} f={W.frame} ticks={W.frame-start} combat={R.combat:R} docked={R.docked}");
    }
    static void Main() { new Battle().Release("accept"); new Battle().Release("execute"); }
}
