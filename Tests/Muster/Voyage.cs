using System;
using System.Linq;
using Solar;

static partial class Muster {
    static int[] Picks(Readout view) => view.items.Where(i=>i.key.StartsWith("pick:"))
        .Select(i=>int.Parse(i.key.Split(':')[1])).ToArray();

    // This plays from spawn through a real prize. No writes to World, Ship or Hand.
    sealed class Voyage {
        public readonly Match m;
        public readonly GameSession cap, enemy, left, right;
        public readonly Instruments ui;
        public readonly int home, target, a, b;
        public readonly Readout roster;
        public Voyage(string first, string second, bool local=false) {
            m=local?new Match("Moonwake",4):new Match();
            cap=local?m.host:m.Join("Moonwake",0);
            enemy=local?m.Join("Driftwood",0):m.host;
            home=cap.Self.ship; target=enemy.Self.ship;
            left=m.Join(first,local?-1:home); a=left.Id;
            if(second!=null){right=m.Join(second,home); b=right.Id;}
            if(local){
                // Have the other skipper mark us to end their launch grace.
                var watch=new Instruments(enemy);
                watch.Press("look:0"); m.Sync(); watch.Press("spot"); watch.Press("helm");
            }
            m.Sync(); ui=new Instruments(cap);
            ui.Press(Pick(Panel(ui,5),cap.Id).key); roster=ui.View();
            Need(left.Self.rank==1 && (right==null || right.Self.rank==1),"Unexpected rank");
            foreach(var peer in new[]{left,right}.Where(p=>p!=null)){
                var rows=Panel(new Instruments(peer),5);
                Need(Picks(rows).SequenceEqual(Picks(roster)),"J order disagrees between peers");
                Need(Picks(rows).Distinct().Count()==Picks(rows).Length,"Duplicate J key");
            }
        }
        public Readout Capture() {
            var rival=new Instruments(enemy);
            ui.Press(Row(Panel(ui,1),"target:"+target).key);
            ui.Press("area:4"); ui.Press("primary");
            for(int i=0;i<12 && enemy.Vessel.mode==Mode.Sailing;i++)m.Sync();
            Need(enemy.Vessel.mode==Mode.Drifting && cap.State.CanBoard(cap.Vessel,cap.State.Find(target)),
                $"Boarding setup: {enemy.Vessel.mode} {cap.Notice} {ui.View().distance:F1}m");
            ui.Press(Row(Panel(ui,5),"board").key); m.Sync();
            rival.Press(Row(Panel(rival,5),"yield").key); m.Sync();
            ui.Press(Row(Panel(ui,5),"accept").key); m.Sync();
            var prize=ui.View();
            Need(prize.tab==5 && cap.State.Find(target).mode==Mode.Prize,"No prize");
            var ids=Picks(prize);
            var ranks=ids.Select(id=>cap.State.Player(id).rank).ToArray();
            Need(ids.Distinct().Count()==ids.Length && ranks.SequenceEqual(ranks.OrderByDescending(x=>x)),"Wrong prize rank order");
            Need(prize.pick==ids[0],"Default does not match first eligible row");
            if(right!=null)Need(ids.Take(2).SequenceEqual(new[]{a,b}),"Equal officers reordered");
            return prize;
        }
        public Choice Select(int id) {
            ui.Press(Pick(ui.View(),id).key);
            var selected=ui.View();
            Need(selected.pick==id && Pick(selected,id).tone==1,"Selection did not move");
            return Give(selected);
        }
        public void Confirm(Choice button,int id) {
            m.lastOrder=null; ui.Press(button.key); m.Sync();
            var winner=id==a?left:right; var other=id==a?right:left;
            Need(m.host.State.Captain(target)?.id==id && winner.Self.rank==2 && winner.Self.ship==target &&
                other.Self.rank==1 && other.Self.ship==home && cap.State.Captain(target)?.id==id &&
                other.State.Captain(target)?.id==id && new Instruments(winner).View().rankName=="Captain",
                "Stable promotion chose wrong officer");
            if(!cap.Hosting)Need(m.lastOrder?.op=="appoint" && m.lastOrder.m==id && m.lastOrder.n==target,"Wrong recipient sent");
        }
    }
}
