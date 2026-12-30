using System;
using System.Linq;
using Solar;
using static Check;

sealed partial class CrewRun {
    // No preliminaries, contract, errors or threats. One clean sale at the first rock.
    public void QuietPosts(){
        var rock=W.nodes.First(n=>n.duration==10);
        Mate.Click(2,"gun:3");Watch.Click(2,"look:2");Tick();
        Mate.Panel(0);Watch.Panel(0);
        Mate.Lock(-1);Watch.Lock(rock.id);
        Plot(rock);Helm.Press("mine");int start=Now;Tick(60);
        var gun=Mate.See("quiet gun off-lock");var look=Watch.See("quiet lookout on seam");
        Need(gun.locked==-1&&look.locked==rock.id&&Mate.H.mine==0&&Watch.H.mine==0&&gun.sightNote.Contains("No hostile")&&look.sightNote.Contains("No hostile"),"no quiet-post baseline");
        Expect(Meter(gun,rock)&&gun.advice.Contains("Tab")&&gun.advice.Contains("#"+rock.id)&&!gun.advice.StartsWith("M "),"quiet: idle gun lacks safe path from port to cutter");
        Expect(Meter(look,rock)&&look.advice.StartsWith("M ")&&look.advice.Contains("speed"),"quiet: idle lookout cannot discover same-speed backup in place");
        Mate.Lock(rock.id);Mate.Click(6,"mine");Watch.Press("mine");Tick(30);
        Need(crew.All(p=>p.H.mine==rock.id)&&rock.progress==3&&Hold(Main)==0,"three cutters changed speed");
        var all=Mate.See("three cutters",6);
        Expect(all.items.Any(i=>i.text.Contains("3 ")&&i.text.Contains("speed")),"quiet: crew size or speed hidden with three cutters");
        Mate.Click(6,"mine");Tick(30);Watch.Press("mine");Tick();
        Need(Mate.H.mine==0&&Watch.H.mine==0&&Helm.H.mine==rock.id&&rock.progress==(Now-start)/30f,"two relief hands disturbed the helm");
        Tick(start+300-Now-1);Need(rock.progress==299/30f&&Hold(Main)==0,"early quiet sale");Tick(1);
        Need(Main.cargo==84&&Main.gold==0&&crew.All(p=>p.H.credits==250&&p.H.contract==0),"wrong first hold");
        Helm.Press("home");Until(()=>Main.nav==0&&V.Distance(Main.p,Orbit.Port())<=99,360,"clear return");
        Helm.Press("dock");Tick();
        Need(Main.docked&&Hold(Main)==0&&Mate.H.room==Room.Gun&&Mate.H.slot==3&&Watch.H.room==Room.Lookout&&Watch.H.slot==2,"changed post or cargo");
        Need(crew.All(p=>p.H.credits==278&&p.Denials==0&&p.Game.NoticeId==0),"unclean trip or wrong first split");
        Console.WriteLine($"  QUIET f{start}->{start+300} 84 cr shared 28 each. No contract, denied action, prior dock or station change.");
    }

    public void ResetCut(){
        var rock=W.nodes.First(n=>n.duration==10);
        Mate.Lock(-1);Watch.Lock(rock.id);
        Plot(rock);
        Need(!Mate.View.advice.StartsWith("M "),"M directed to Anchorage");
        Helm.Press("mine");Tick(75);
        var observer=Mate.See("off-lock cabin");
        Expect(Meter(observer,rock)&&observer.advice.Contains("Tab")&&observer.advice.Contains("#"+rock.id),"reset: no safe reselect path to the ship's seam");
        Need(observer.locked==-1&&observer.targetChoice==-1&&!observer.advice.StartsWith("M "),"swapped port lock or suggested cutting port");
        Mate.Lock(rock.id);
        var start=Mate.See("ready for relief");
        Expect(start.advice.StartsWith("M ")&&start.advice.Contains("back",StringComparison.OrdinalIgnoreCase)&&start.advice.Contains("speed"),"reset: no visible same-speed backup prompt");
        Mate.Press("mine");Tick(15);
        Need(rock.progress==3&&Mate.H.mine==rock.id,"failed backup");
        Mate.Press("mine");Tick(15);
        Need(rock.progress==3.5f&&Mate.H.mine==0&&Helm.H.mine==rock.id,"backup stole primary cut");
        Helm.Press("mine");Tick();
        Need(rock.progress==0&&rock.owner==0&&crew.All(p=>p.View.activity==""&&p.View.fraction==0),"stale meter after stopping");
        Mate.Press("mine");Tick(30);
        Mate.Move(1,0);Tick();Mate.Move(0,0);Tick();
        Need(rock.owner==0&&rock.progress==0&&crew.All(p=>p.H.mine==0&&p.View.activity==""),"walking did not reset last cutter");
        Watch.Click(6,"mine");Tick(30);Watch.Press("look");
        Need(Watch.View.readiness=="Pending"&&Watch.View.advice=="","changing post told to use old post");
        Tick();
        Need(Watch.H.room==Room.Lookout&&rock.owner==0&&rock.progress==0&&crew.All(p=>p.View.activity==""),"mounting kept unbacked work");
        Watch.Press("mine");Tick(15);Watch.Lock(-1);
        Need(Watch.H.mine==rock.id&&Watch.View.activity=="Extract iron"&&Watch.Row(6,"mine").sub=="M","retarget lost personal cutter or cancel");
        Watch.Click(6,"mine");Tick();
        Need(rock.owner==0&&rock.progress==0&&Watch.View.activity==""&&Watch.View.locked==-1,"unrelated lock could not stop cut");
        Mate.Press("deck");Tick();
        Helm.Press("mine");Tick(30);
        var eva=Mate.See("EVA during cut");
        Need(eva.warning.Contains("refill")&&!eva.advice.StartsWith("M "),"cutter hint displaced EVA");
        Helm.Press("mine");Tick();Mate.Press("cabin");Tick();
        Need(crew.All(p=>p.H.mine==0&&p.H.credits==250&&Hold(p.S)==0)&&rock.owner==0&&rock.cool==0,"cancel paid cargo");
        Console.WriteLine("  Abandoned cuts reset; covered handoff and personal retarget preserved; no pay.");
    }
}
