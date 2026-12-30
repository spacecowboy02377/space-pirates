using System.IO.Compression;
using System.Text;
using Solar;

// Offline Flight packets: launch actual crews; exercise the same simulation, ordnance,
// presenter and serializer as the host. Only initial formation and loss impulses are fixtures.
sealed class Replay {
    readonly GameSession game = new();
    readonly Instruments panel;
    readonly StreamWriter output;
    World W => game.State;
    const int Crew = 12;
    readonly int[] designs = {2,5,10,24};
    readonly int[] target = {3,2,1,0,6,7,4,5,9,8,11,10};
    // Depth along starboard, desired broadside centre in 16:9 clip coordinates.
    readonly (int x,float horizontal,float vertical)[] field = {
        (0,0,0), (42,-.51f,-.11f), (42,.51f,-.11f), (93,-.11f,-.52f),
        (350,-.55f,.42f), (410,.55f,.42f), (400,-.18f,.44f), (355,.18f,.44f),
        (315,-.31f,.14f), (300,.31f,.14f), (284,-.39f,-.48f), (308,.32f,-.48f)
    };

    Replay(StreamWriter writer) {
        output = writer;
        game.Begin(new Passage {name="Keel",design=2,crew=Crew,raid=false});
        panel = new Instruments(game);
        for(int i=1;i<field.Length;i++) {
            if(W.Launch(i+1,"Watch "+i,designs[i%4],Crew)==null) throw new InvalidOperationException("Hull limit");
        }
    }
    void Form(bool range) {
        const float orbit=-1.4f, zoom=102, elevation=10*MathF.PI/180, eye=3.9f;
        var basePoint=Orbit.Point(orbit);
        var up=basePoint.Unit(); var bow=V.Cross(new V(1,0,0),up);
        float c=MathF.Cos(elevation), sn=MathF.Sin(elevation), slope=MathF.Tan(25.5f*MathF.PI/180);
        for(int i=0;i<W.ships.Count;i++) {
            var ship=W.ships[i];
            var (x,h,v)=field[i];
            if(range && (i==8||i==9)) { x=705; h*=.74f; }
            float delta=v*slope*(zoom+x/c)/(c+v*slope*sn);
            float y=eye-x*sn/c+delta, z=h*16/9*slope*(zoom+x/c-sn*delta);
            ship.p=basePoint+new V(x,0,0)+bow*z+up*(i==0?0:y);
            if(range && i>=10) ship.p=Orbit.Point(orbit+(i==10?-.076f:.076f),1250,1.05f);
            ship.f=bow.Plane(ship.Up()).Unit();
            ship.throttle=.07f+(i%4)*.015f;
        }
    }
    void Write(string tag) {
        var packet=new {ui=panel.View(),world=W,id=game.Id,online=false,host=game.Hosting,
            channels=0,status="",version=1,notice=game.Notice,signal=game.NoticeId,paused=false};
        output.Write(tag); output.Write('\t'); output.WriteLine(Codec.Print(packet));
    }
    void Battle(string name,int ticks) {
        Form(name=="range");
        for(int i=0;i<field.Length;i++) {
            var t=W.ships[target[i]];
            // Stern-on lance hits can disable a drive in a single shot; aim the
            // cross-field pairs at canvas while the flagship duels at hull level.
            int aim=i==0 || i==3 ? (int)Area.Hull : (int)Area.ForeSail;
            if(!W.Act(i+1,new Order {op="special",n=t.id,m=aim})) throw new InvalidOperationException($"No shot {name} #{i}");
        }
        for(int k=0;k<ticks;k++) {
            // Additional normal broadside fire. Allow the engine to reject a poor arc or a busy crew.
            for(int i=k%4;i<field.Length;i+=4) {
                if(k%8>=4) continue;
                var s=W.ships[i];
                var t=W.ships.Where(t=>t!=s && V.Distance(t.p,s.p)<470 &&
                    Math.Abs(V.Dot((t.p-s.p).Unit(),s.Right()))>.28f).OrderByDescending(t=>V.Distance(t.p,s.p)).FirstOrDefault();
                if(t==null) continue;
                int slot=(V.Dot(t.p-s.p,s.Right())>0?1:0)+2*((k/8)%4);
                var hand=W.people.FirstOrDefault(p=>p.ship==s.id && p.room==Room.Gun && p.slot==slot);
                if(hand==null) {
                    hand=W.people.FirstOrDefault(p=>p.ship==s.id && p.room==Room.Cabin && p.job==0 && p.walk==0);
                    if(hand==null || !W.Act(hand.id,new Order{op="room",n=(int)Room.Gun,m=slot})) continue;
                }
                W.Act(hand.id,new Order {op="fire",n=t.id,m=5,k=(i+k/8)%4,x=i%2==0?.38f:-.38f,y=.13f});
            }
            game.Tick(); Write(name);
            foreach(var s in W.ships.Where(s=>s.docked||s.mode!=Mode.Sailing||s.combat<=0))
                throw new InvalidOperationException($"Inactive #{s.id} at {name} {k}: {s.mode} hull={s.hull} combat={s.combat} damage={string.Join(',',W.holes.Where(h=>h.ship==s.id).Select(h=>h.zone))}");
        }
    }
    void Cycles(int count) {
        for(int i=0;i<count;i++) {
            string tag="cycle"+i;
            Form(false);
            for(int j=0;j<field.Length;j++) {
                if(!W.Act(j+1,new Order {op="special",n=W.ships[target[j]].id,m=1})) throw new InvalidOperationException("Cycle shot");
            }
            game.Tick(); Write(tag);
            foreach(var s in W.ships) W.Hit(s,Area.Hull,200);
            for(int j=0;j<12;j++) game.Tick();
            Write(tag);
            for(int j=0;j<151;j++) game.Tick();
            for(int j=0;j<field.Length;j++) {
                if(!W.Act(j+1,new Order {op="relaunch"})) throw new InvalidOperationException($"Relaunch {i} {j}");
            }
            Form(false); game.Tick(); Write(tag);
            if(i+1<count) for(int j=0;j<365;j++) game.Tick(); // real spawn grace
        }
    }
    static void Main(string[] args) {
        using var file=new FileStream(args[0],FileMode.CreateNew);
        using var gz=new GZipStream(file,CompressionLevel.Fastest);
        using var writer=new StreamWriter(gz,new UTF8Encoding(false)) { NewLine="\n" };
        foreach(string name in new[]{"packed","range"}) new Replay(writer).Battle(name,int.Parse(args[1]));
        new Replay(writer).Cycles(int.Parse(args[2]));
    }
}
