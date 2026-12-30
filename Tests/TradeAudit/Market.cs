using Solar;

static partial class Trade {
    static void Market() {
        Test("three-stalls-proximity-and-stock",()=>{
            var g=new GameSession(); g.Begin(new Passage{design=2,crew=3,name="Shopper"});
            var ui=new Instruments(g); var w=g.State; var h=g.Self; var s=g.Vessel;
            Check(!Try(w,1,"buy",4) && !Try(w,1,"quest",1),"remote sale");
            ui.Press("dock"); ui.Press("market");
            Check(s.docked && h.room==Room.Market && World.Vendor(h)==-1 && !Try(w,1,"buy",4) && !Try(w,1,"quest",1),"market entrance can transact");
            string[] signs={"Shipwright","Armourer","Factor"};
            string[][] offers={new[]{"buy:0","buy:1","buy:2","buy:3"},new[]{"buy:4","buy:5","buy:6"},new[]{"quest:1","quest:2","quest:3"}};
            for(int v=0;v<3;v++) {
                Visit(w,1,v); ui.Press("use"); var view=ui.View();
                var choices=view.items.Select(i=>i.key).Where(k=>k.StartsWith("quest:") || k.StartsWith("buy:")).ToArray();
                Check(view.tab==6 && view.useLabel==signs[v] && choices.SequenceEqual(offers[v]),$"{signs[v]} displayed {string.Join(",",choices)}");
                for(int item=-1;item<=7;item++) if(item<0 || item>6 || v!=(item<4?0:1)) Check(!Try(w,1,"buy",item),$"{signs[v]} sold {item}");
                for(int quest=0;quest<=4;quest++) if(v!=2 || quest<1 || quest>3) Check(!Try(w,1,"quest",quest),$"{signs[v]} issued {quest}");
            }
            Check(h.credits==250 && h.contract==0,"bad request mutated wallet or quest");
            ui.Press("quest:2"); Check(h.contract==2 && !Try(w,1,"quest",1) && h.credits==250,"contract overwritten/paid on sign");
            ui.Press("dock"); ui.Press("dock"); Check(h.credits==250 && h.contract==2,"empty voyage minted payout");
        });
        Test("upgrades-price-owner-and-caps",()=>{
            var w=new World(); var s=w.Launch(1,"Owner",5,4); var h=w.Player(1); var mate=w.Enlist(2,"Mate",s.id);
            int[] price={155,110,135,165,85,100,120}; Do(w,1,"dock");
            for(int i=0;i<price.Length;i++) {
                Visit(w,2,i<4?0:1); int cap=i==0?1:3;
                mate.credits=price[i]-1;
                Check(!Try(w,2,"buy",i) && mate.credits==price[i]-1 && World.Level(mate,s,i)==0,"short purchase changed balance or level: "+i);
                mate.credits=price[i]*(cap+1);
                for(int level=1;level<=cap;level++) {
                    int before=mate.credits; bool bought=Try(w,2,"buy",i);
                    Check(bought && before-mate.credits==price[i] && World.Level(mate,s,i)==level && h.credits==250 && World.Level(h,s,i)==(i<4?level:0),
                        $"item={i}, tier={level}, owner delta={before-mate.credits}, levels={World.Level(mate,s,i)}/{World.Level(h,s,i)}");
                }
                Check(!Try(w,2,"buy",i) && mate.credits==price[i] && World.Level(mate,s,i)==cap,"max tier charged: "+i);
            }
            Do(w,1,"dock"); Tick(w,7*30); w.Hit(s,Area.Hull,300); Tick(w,6*30); Do(w,1,"relaunch"); var next=w.Find(h.ship);
            Check(next!=s && next.plates==3 && next.rig==3 && next.level==3 && next.crawl && mate.kit==3 && mate.blade==3 && mate.gun==3 && mate.ship==next.id && mate.tank==45,"relaunch lost installed or personal upgrades");
        });
        Test("equipment-stays-with-hand-or-hull",()=>{
            var w=new World(); var f=w.Launch(1,"Flag",2); var mate=w.Enlist(3,"Buyer",f.id);
            Do(w,1,"dock"); Visit(w,3,0); Do(w,3,"buy",1); Visit(w,3,1); Do(w,3,"buy",4); Visit(w,3,2); Do(w,3,"quest",2); Do(w,1,"dock");
            var t=w.Launch(2,"Prize",10); t.p=f.p+f.f*50;
            Do(w,1,"special",t.id,(int)Area.Drive); Tick(w,15); Do(w,1,"board",t.id); Do(w,2,"yield"); Do(w,1,"accept",t.id); Do(w,1,"appoint",t.id,3);
            Check(f.plates==1 && t.plates==0 && mate.ship==t.id && mate.rank==2 && mate.kit==1 && mate.credits==250-110-85 && mate.contract==2 && w.Player(1).kit==0,
                "moving the buyer moved the plating, lost kit, cash or contract");
        });
        foreach(bool gold in new[]{false,true}) Test(gold?"gold-quest":"iron-quest",()=>{
            var w=new World(); var s=w.Launch(1,"Buyer",10); var h=w.Player(1); var mate=w.Enlist(2,"Mate",s.id); w.Populate(false);
            Do(w,1,"dock"); Visit(w,1,2); Do(w,1,"quest",gold?2:1); Visit(w,2,2); Do(w,2,"quest",gold?1:2); Do(w,1,"dock");
            var n=w.nodes.First(x=>x.gold==gold); s.p=n.p;
            Do(w,2,"mine",n.id); Tick(w,n.duration*30);
            Check(h.progress==1 && mate.progress==0 && s.cargo+s.gold==n.worth && h.credits==250 && mate.credits==250,"wrong resource or instant payout");
            Do(w,1,"course",-1); Tick(w,45*30); Do(w,1,"dock");
            Check(h.credits==250+(n.worth+1)/2+175 && mate.credits==250+n.worth/2 && h.contract==0 && h.progress==0 && mate.contract==(gold?1:2) && s.gold+s.cargo==0,
                $"{n.worth} haul docked: wallets={h.credits}/{mate.credits}, contracts={h.contract}/{mate.contract}");
            int sum=h.credits+mate.credits; Do(w,1,"dock"); Do(w,1,"dock"); Check(h.credits+mate.credits==sum,"double bank");
        });
    }
}
