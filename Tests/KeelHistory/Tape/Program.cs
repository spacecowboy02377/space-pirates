using Solar;
using System.IO.Compression;
using System.Text;

using var stream = new GZipStream(File.Create(args.Single()), CompressionLevel.Fastest);
using var file = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine="\n" };
foreach (int design in new[] {2,5,10,24}) {
    GameSession game = new();
    game.Begin(new Passage {name="Keel", design=design, crew=7, raid=false});
    var w=game.State; var hud=new Instruments(game); var s=game.Vessel;
    void Order(Order cmd) { if(!w.Act(game.Id,cmd)) throw new Exception($"Refused {cmd.op} at {w.frame}"); }
    void RoomChange(Room r) => Order(new Order {op="room", n=(int)r});
    void Publish(){
        var packet = new {ui=hud.View(), world=w, id=game.Id, online=false, host=game.Hosting, channels=0,
            status="", version=1, notice=game.Notice, signal=game.NoticeId, paused=false};
        file.WriteLine(Codec.Print(packet));
    }
    // Normal free launch and helm input. Begin capture at cruising speed.
    for(int i=0;i<80;i++) { if(i%8==0) Order(new Order {op="move",z=1}); game.Tick(); }
    Console.WriteLine($"{design:D2} starts {s.v.Length():F1} m/s @ tick {w.frame}");
    for(int i=0;i<100;i++) {
        switch(i){
        case 0: case 8: Order(new Order {op="move",x=1,z=1}); break;
        case 16: RoomChange(Room.Cabin); Order(new Order {op="move",x=1,z=1}); break;
        case 27: Order(new Order {op="move",x=-1,z=1}); break;
        case 35: RoomChange(Room.Deck); Order(new Order {op="move",x=-1,z=1}); break;
        case 45: Order(new Order {op="move",x=1,z=1}); break;
        case 51: RoomChange(Room.Helm); break;
        case 59: if(w.Hit(s,Area.ForeSail,15)==null) throw new Exception("tear"); break;
        case 68: w.Hit(s,Area.Hull,200); if(s.mode!=Mode.Split) throw new Exception("loss"); break;
        }
        game.Tick();Publish();
    }
    Console.WriteLine($"{design:D2} ends {s.mode} {s.wreck:F2} s @ tick {w.frame}");
}
