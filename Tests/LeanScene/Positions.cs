// Compiled privately against the Stage-L assembly, never its entry point.
using System;
using System.IO;
using Solar;

static class Positions {
    static GameSession game;
    static Instruments panel;
    static World W => game.State;
    static Ship S => game.Vessel;
    static Hand H => game.Self;
    static void Need(bool value, string label) {
        if (!value) throw new Exception(label+": "+game.Notice);
    }
    static void Start(int design, int crew=4) {
        game=new GameSession();
        game.Begin(new Passage {name="Rook", design=design, crew=crew, raid=false});
        panel=new Instruments(game);
        panel.View(); game.Tick();
    }
    static void Write(string name) {
        var packet=new {ui=panel.View(),world=W,id=game.Id,online=false,host=game.Hosting,
            channels=0,status="",version=1,notice=game.Notice,signal=game.NoticeId,paused=false};
        Console.WriteLine(name+"\t"+Codec.Print(packet));
    }
    static Ship Other(int design, float x, float z=0) {
        var b=W.Launch(101,"Defender",design,4);
        b.p=S.At(x,0,z); b.f=S.f.Plane(b.Up()).Unit();
        panel.Press("target:"+b.id); return b;
    }
    static void Main() {
        Start(2); Write("launch");
        panel.Press("dock"); Need(S.docked,"dock");
        panel.Press("market"); Need(H.room==Room.Market,"market"); Write("market");
        Start(10,12); W.Hit(S,Area.Hull,19); panel.Press("cabin");
        Need(H.room==Room.Cabin&&panel.View().leaks>0,"cabin"); Write("cabin");
        panel.Press("deck"); Need(H.room==Room.Deck,"deck"); Write("deck");
        panel.Press("belly"); Need(H.Outside(),"keel"); Write("keel");
        Start(5); var target=Other(10,170);
        panel.Press("gun:1"); Need(H.room==Room.Gun&&panel.View().sightNote=="","gun");
        Need(W.Act(H.id,new Order{op="fire",n=target.id,m=(int)Area.Hull,k=0}),"shoot");
        for(int i=0;i<5;i++) game.Tick();
        Need(W.shots.Count>0,"round in flight");Write("gun");
        panel.Press("look:2"); Need(H.room==Room.Lookout,"lookout");Write("watch");
        Start(5); target=Other(24,45,3); W.Hit(target,Area.Drive,45,S.id);
        Need(W.CanBoard(S,target),"range");panel.Press("board");
        Need(H.aboard==target.id&&panel.View().duel!="","boarding"); Write("board");
        panel.Press("sidearm"); Need(W.events.Exists(e=>e.who==H.id&&e.victim!=0&&e.kind=="bullet"),"sidearm");Write("sidearm");
        panel.Press("cabin"); Need(H.room==Room.Cabin&&H.aboard==target.id,"enemy cabin");Write("invasion");
        panel.Press("board"); Need(H.aboard==0&&H.room==Room.Helm,"return");Write("return");
        Start(10); target=Other(2,40); W.Hit(S,Area.Drive,45,target.id);
        Need(W.Act(101,new Order{op="board",n=S.id})&&panel.View().defending,"repel");Write("defend");
    }
}
