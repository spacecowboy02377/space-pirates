// Run the Stage-M simulation and presenter in memory, not the host entry point. No saves or sockets.
using System;
using Solar;
static class Views {
    static GameSession game;
    static Instruments panel;
    static World World => game.State;
    static Ship Ship => game.Vessel;
    static Hand Hand => game.Self;
    static void Require(bool ok,string why) { if (!ok) throw new Exception(why+": "+game.Notice); }
    static void Start(int design) {
        game=new GameSession();
        game.Begin(new Passage {name="Rook",design=design,crew=4,raid=false});
        panel=new Instruments(game,true);
        panel.View();game.Tick();
    }
    static void Save(string name,string key="") {
        var packet=new {ui=panel.View(),world=World,id=game.Id,online=false,host=game.Hosting,
            channels=0,status="",version=1,notice=game.Notice,signal=game.NoticeId,paused=false};
        Console.WriteLine(name+"\t"+key+"\t"+Codec.Print(packet));
    }
    static void Press(string name,string key,Room room,int tab=0) {
        panel.Press(key);
        Require(Hand.room==room && panel.View().tab==tab,name);
        Save(name,key);
    }
    static void Main() {
        Start(2);Save("helm");
        panel.Press("assist"); // let the player take the wound
        Press("cabin","cabin",Room.Cabin);
        Press("chart","tab:1",Room.Cabin,1);
        Press("closed","tab:1",Room.Cabin);
        var hole=World.Hit(Ship,Area.Hull,19,0,new V(3.7f,0,-1));
        Require(hole!=null&&hole.open,"hull damage");
        Press("repairs","tab:4",Room.Cabin,4);
        Press("placing","repair",Room.Cabin,4);
        for(int k=0;k<300 && hole.done==0;k++)game.Tick();
        Require(hole.done>World.frame&&hole.inside&&hole.worker==0,"active cabin robot");
        Save("working");
        Press("inside","tab:4",Room.Cabin);
        Press("deck","deck",Room.Deck);
        Press("returned","cabin",Room.Cabin);
        for(int k=0;k<500 && hole.open;k++)game.Tick();
        Require(!hole.open&&hole.skin,"sealed lower deck, retained exterior plate damage");
        Save("sealed");
        Press("outer-skin","helm",Room.Helm);
        Start(10);Save("intact");
        var tear=World.Hit(Ship,Area.ForeSail,32,0,new V(4,14,9));
        Require(tear!=null,"sail damage");Save("cutout");
        Press("lookout","look",Room.Lookout);
        Press("charge","flare",Room.Lookout);
        for(int k=0;k<9;k++)game.Tick();
        Require(Ship.shield>0,"flare");
        Press("flare","helm",Room.Helm);
        foreach(int design in new[]{2,5,10,24}) {
            Start(design);Save("skin-"+design.ToString("D2"));
        }
    }
}
