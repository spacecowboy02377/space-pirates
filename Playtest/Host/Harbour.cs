#if DIRECT
using System.Diagnostics;
using Solar;

// Optional console host. It never constructs the web bridge, opens a local player or touches a save.
static class Harbour {
    const string Usage="--harbour [--bind private-IPv4] [--port 28777] [--free-sail]  |  --harbour --setup";
    const string Network="Use 127.0.0.1 or this PC's private LAN/VPN IPv4 address. No public addresses or wildcards.";

    static int Fail(string text){Console.Error.WriteLine(text);return 2;}
    static string Ask(string label,string fallback){
        Console.Write(label+" ["+fallback+"]: ");
        string answer=Console.ReadLine()?.Trim();
        return string.IsNullOrEmpty(answer)?fallback:answer;
    }
    static string ReadCode(){
        Console.WriteLine("Enter a new private 8–48 character crew code (input hidden), then press Enter.");
        if(Console.IsInputRedirected)return Console.ReadLine();
        var text=new System.Text.StringBuilder(48);int excess=0;
        while(true){
            var key=Console.ReadKey(true);
            if(key.Key==ConsoleKey.Enter)return excess==0?text.ToString():null;
            if(key.Key==ConsoleKey.Escape)return null;
            if(key.Key==ConsoleKey.Backspace){
                if(excess>0)excess--;else if(text.Length>0)text.Length--;
            }else if(!char.IsControl(key.KeyChar)){
                // Drain overlong pasted input here, not at the caller's command prompt.
                if(text.Length==48)excess++;else text.Append(key.KeyChar);
            }
        }
    }

    public static int Run(string[] args){
        if(args[0]!="--harbour")return Fail(Usage);
        Console.WriteLine("SOLAR CUTTHROATS   /   PRIVATE HARBOUR");
        Console.WriteLine("Trusted crew only. Traffic is not encrypted. Never forward the port to the internet.");
        if(args.Length==2&&args[1]=="--help"){Console.WriteLine(Usage);Console.WriteLine(Network);return 0;}
        string address="127.0.0.1",portText=Direct.Port.ToString();bool raid=true;
        if(args.Length==2&&args[1]=="--setup"){
            Console.WriteLine("Default is this PC only. For a private match choose the host's LAN or VPN address.");
            address=Ask("Listen IPv4",address);portText=Ask("TCP port",portText);
            string mode=Ask("R: Raid with AI rivals   F: Free sail without AI rivals","R").ToUpperInvariant();
            if(mode!="F"&&mode!="R")return Fail("Choose R or F.");
            raid=mode=="R";
        }else{
            var seen=new HashSet<string>();
            for(int i=1;i<args.Length;i++){
                string key=args[i];if(!seen.Add(key))return Fail(Usage);
                if(key=="--free-sail")raid=false;
                else if(key=="--bind"&&i+1<args.Length)address=args[++i];
                else if(key=="--port"&&i+1<args.Length)portText=args[++i];
                else return Fail(Usage);
            }
        }
        if(!Direct.PrivateBind(address,out var bind))return Fail(Network);
        if(!int.TryParse(portText,out int port)||port<1024||port>65535)return Fail("Use TCP port 1024–65535.");
        var game=new GameSession();game.BeginHarbour(raid);
        try{
            using var link=new Direct(game,null,bind.ToString(),port,ReadCode());
            Console.WriteLine($"{(raid?"RAID":"FREE SAIL")}   /   Listening on {bind}:{port}   /   32 player seats");
            Console.WriteLine("Everyone: Join crew. First captain: Captain a rival ship. Crew: Join by ship number (HUD #).");
            Console.WriteLine("The world resets 90 s after the last departure. Press Enter here to end the match.");
            return Serve(game,link);
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or IOException){return Fail(e.Message);}
    }

    static int Serve(GameSession game,Direct link){
        var stop=Task.Run(Console.ReadLine);var clock=Stopwatch.StartNew();
        int count=0;double previous=0,owed=0;
        while(!stop.IsCompleted){
            bool waiting=!game.State.automated;
            link.Poll();if(link.Error!="")return Fail(link.Error);
            if(game.Connections!=count){
                count=game.Connections;
                Console.WriteLine(count==0?"Empty • holding berths for 90 s.":$"Connected: {count} / 32");
            }
            double now=clock.Elapsed.TotalSeconds;
            // Time before the first ship arrives is not a debt to the next crew.
            owed=waiting?0:owed+(now-previous)*30;previous=now;
            // Carry debt between polls; don't starve input or voice during recovery from a stall.
            for(int i=0;i<8&&owed>=1;i++,owed--){
                bool live=game.State.automated;
                game.Tick();
                if(live&&!game.State.automated){
                    owed=0;Console.WriteLine("World reset • waiting for the next captain.");break;
                }
            }
            if(owed<1)stop.Wait(game.State.automated?5:15);
        }
        Console.WriteLine("Harbour closed.");return 0;
    }
}
#endif
