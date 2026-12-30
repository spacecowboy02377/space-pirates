using System.Reflection;
using System.Text;
using Solar;

static partial class Trade {
    // Drive the real offline Flight bridge at its JSON dispatch boundary. No server, socket or wall clock.
    // Reflection only binds dispatch and advances the same GameSession the bridge owns.
    sealed class Solo : IDisposable {
        const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance;
        readonly Bridge bridge;
        readonly Action<byte[]> dispatch;
        public GameSession Game => (GameSession)typeof(Bridge).GetField("game",Instance).GetValue(bridge);
        public Solo(string folder,int design) {
            bridge=new Bridge(null,folder);
            dispatch=typeof(Bridge).GetMethod("Dispatch",Instance).CreateDelegate<Action<byte[]>>(bridge);
            Send(new {op="start",mode="solo",name="Test",design,crew=4,raid=false,fresh=false});
            Setup(Game?.Vessel?.design==design,"solo not started");
        }
        public void Dispose() { if(Game!=null)Send(new {op="stop"}); }
        public void Send<T>(T obj) => dispatch(Encoding.UTF8.GetBytes(Codec.Print(obj)));
        public void Press(string key) => Send(new {op="press",key});
        public void Advance(int frames) { var g=Game; while(frames-->0)g.Tick(); }
        public void Stall(int booth) {
            Press("market"); Send(new Order{op="move",z=1}); Advance(12);
            if(booth!=1) for(int i=0;i<3;i++) { Send(new Order{op="move",x=booth-1}); Advance(12); }
            Setup(World.Vendor(Game.Self)==booth,"Flight did not reach booth "+booth);
        }
    }
    // Inspect exactly the committed bytes while the original voyage is still active. Starting
    // a second writer in its live slot is forbidden, and stopping it would mask a missed save.
    static GameSession ReloadCopy(string file) {
        string copy=Path.Combine(Path.GetDirectoryName(file),"Reload");
        Directory.CreateDirectory(copy);
        try {
            File.Copy(file,Path.Combine(copy,Path.GetFileName(file)));
            using var restart=new Solo(copy,2);
            return restart.Game;
        } finally { Directory.Delete(copy,true); }
    }
    static void Persistence() {
        Test("flight-solo-port-only-reload",()=>{
            // Never use the shipped host's default location. Remove only this case's unique directory.
            string folder=Path.Combine(AppContext.BaseDirectory,"TradeAudit-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                using(var undocked=new Solo(folder,2)) {
                    Check(Directory.GetFiles(folder).All(f=>Path.GetFileName(f)=="Captain-02.json.lock" && new FileInfo(f).Length==0),
                        "flight wrote data before reaching port");
                }
                Check(Directory.GetFiles(folder).Length==0,"flight wrote before reaching port");
                using var flight=new Solo(folder,2); var g=flight.Game; int afterShopping=250-155-85;
                flight.Press("dock"); flight.Stall(0); flight.Press("buy:0"); flight.Stall(1); flight.Press("buy:4");
                flight.Stall(2); flight.Send(new Order{op="quest",n=1});
                Check(g.Self.credits==afterShopping && g.Vessel.crawl && g.Self.kit==1 && g.Self.contract==1,"port transaction failed");
                string file=Directory.GetFiles(folder,"*.json",SearchOption.AllDirectories).Single(); byte[] signed=File.ReadAllBytes(file);
                var loaded=ReloadCopy(file); using var separate=new Solo(folder,5); var other=separate.Game;
                Check(loaded.Self.credits==afterShopping && loaded.Self.contract==1 && loaded.Vessel.crawl && loaded.Self.kit==1 && loaded.Self.tank==loaded.Self.TankSize(),"signed contract/gear did not survive restart");
                Check(other.Self.credits==250 && other.Self.contract==0 && !other.Vessel.crawl && other.Self.kit==0,"save crossed ship designs");
                flight.Press("dock"); flight.Press("ore"); flight.Press("course"); flight.Advance(480); flight.Press("mine"); flight.Advance(310);
                int haul=g.Vessel.cargo; Setup(haul>0 && g.Self.progress==1 && !g.Vessel.docked,"Flight did not mine iron");
                var inSpace=ReloadCopy(file);
                Check(File.ReadAllBytes(file).SequenceEqual(signed) && inSpace.Self.credits==afterShopping && inSpace.Self.progress==0 && inSpace.Self.contract==1 && inSpace.Vessel.cargo==0,"in-space state leaked into port record");
                flight.Press("home"); flight.Advance(780); flight.Press("dock");
                var banked=ReloadCopy(file);
                Check(g.Vessel.docked && banked.Self.credits==afterShopping+haul+175 && banked.Self.contract==0 && banked.Vessel.crawl && banked.Self.kit==1 && banked.Vessel.cargo==0,
                    $"reload after sale: docked={g.Vessel.docked}, credits={banked.Self.credits}, quest={banked.Self.contract}");
                flight.Send(new {op="stop"});
                using var final=new Solo(folder,2);
                Check(Directory.GetFiles(folder,"*.tmp",SearchOption.AllDirectories).Length==0 && final.Game.Self.credits==banked.Self.credits,"save replayed sale or left pending writes");
                Console.WriteLine($"  {Path.GetFileName(file)}: after shopping {afterShopping}, ore {haul}, after restart {banked.Self.credits}; design 05 untouched");
            } finally { Directory.Delete(folder,true); }
        });
        Test("full-loadout-ledger-roundtrip",()=>{
            foreach(int design in Designs) {
                var g=new GameSession(); g.Begin(new Passage{design=design,crew=4,name="Owner"}); var w=g.State;
                g.Self.credits=3000; Do(w,1,"dock");
                for(int v=0;v<2;v++) { Visit(w,1,v); for(int item=v==0?0:4;item<(v==0?4:7);item++) for(int tier=0;tier<(item==0?1:3);tier++) Do(w,1,"buy",item); }
                Visit(w,1,2); Do(w,1,"quest",3);
                var copy=Codec.Read<Ledger>(Codec.Print(Ledger.Capture(g.Self,g.Vessel)));
                var next=new GameSession(); next.Begin(new Passage{design=design,name="Same",crew=3},copy);
                Check(next.Self.credits==g.Self.credits && next.Self.contract==3 && next.Vessel.crawl && Enumerable.Range(1,6).All(i=>World.Level(next.Self,next.Vessel,i)==3),$"{design} loadout lost on restart");
                var other=new GameSession(); other.Begin(new Passage{design=design==2?5:2,name="Different",crew=3},copy);
                Check(other.Self.credits==250 && other.Self.contract==0 && Enumerable.Range(0,7).All(i=>World.Level(other.Self,other.Vessel,i)==0),"wrong-design ledger accepted");
            }
        });
    }
}
