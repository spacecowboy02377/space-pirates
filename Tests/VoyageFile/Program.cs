using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Solar;

static class Checks {
    static void Require(bool ok, string why) {
        if (!ok) throw new Exception(why);
    }

    static string LedgerJson(int credits) => Codec.Print(new Ledger {
        design=2, credits=credits, kit=1, blade=2, gun=3, contract=1,
        plates=3, rig=1, level=2, crawl=true
    });
    static bool Valid(string json) => Codec.Read<Ledger>(json)?.design == 2;

    static void Save(string path, string json) {
        Require(VoyageFile.TryCommit(path,json,Valid),"commit failed: "+path);
        Require(File.ReadAllText(path)==json,"payload was rewritten");
    }

    static void Recovery(string path) {
        string prior=LedgerJson(100), next=LedgerJson(200);
        Save(path,prior);
        Require(File.Exists(path+".bak") && File.ReadAllText(path+".bak")==prior,"first save has no fallback");
        Save(path,next);
        Save(path,next);
        Require(!VoyageFile.TryCommit(path,"{",Valid),"accepted malformed JSON");
        Require(!VoyageFile.TryCommit(path,"{\"design\":5}",Valid),"accepted wrong hull");
        Require(File.ReadAllText(path)==next,"invalid payload replaced primary");
        File.WriteAllText(path,next.Substring(0,next.Length-1));
        Require(File.Exists(path+".bak") && File.ReadAllText(path+".bak")==prior,
            "truncated primary: no intact previous docked ledger");
        Save(path,LedgerJson(300));
        Require(File.ReadAllText(path+".bak")==prior,"corrupt primary replaced good backup");
    }

    static void Repair(string path) {
        Require(!VoyageFile.TryRead(path,Valid,out var data,out bool recovered) && data==null && !recovered,
            "empty slot reported a save");
        string prior=LedgerJson(500), current=LedgerJson(600);
        Save(path,prior);
        Save(path,current);
        Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && !recovered && data==current,"valid primary lost");
        File.WriteAllText(path,"{\"credits\":");
        Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && recovered && data==prior,"truncated primary not recovered");
        Require(File.ReadAllText(path)==prior && File.ReadAllText(path+".bak")==prior,"repair poisoned backup");
        File.Delete(path);
        Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && recovered && data==prior && File.ReadAllText(path)==prior,
            "missing primary not recovered");
        File.WriteAllText(path,"broken");
        File.WriteAllText(path+".bak","also broken");
        Require(!VoyageFile.TryRead(path,Valid,out data,out recovered) && data==null && !recovered,"two corrupt copies accepted");
        Require(File.ReadAllText(path)=="broken" && File.ReadAllText(path+".bak")=="also broken","failed read was destructive");
    }

    static void Interrupt(string path) {
        string prior=LedgerJson(7), current=LedgerJson(8), next=LedgerJson(9);
        Save(path,prior);
        Save(path,current);
        string orphan=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(orphan,next);
        File.WriteAllText(path+".tmp","{\"credits\":9");
        Require(VoyageFile.TryRead(path,Valid,out var data,out bool recovered) && !recovered && data==current,
            "orphan superseded committed save");
        // Unix permits renaming an open file. Windows share modes let us force a real failure after flush.
        if (OperatingSystem.IsWindows()) {
            using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                Require(!VoyageFile.TryCommit(path,next,Valid),"reported success despite blocked replacement");
            using (File.Open(path+".bak",FileMode.Open,FileAccess.Read,FileShare.None))
                Require(!VoyageFile.TryCommit(path,next,Valid),"committed despite blocked backup");
            using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) {
                Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && recovered && data==prior,
                    "locked primary hid a healthy backup");
                Require(!VoyageFile.TryCommit(path,next,Valid),"treated unreadable primary as corrupt");
            }
        }
        Require(File.ReadAllText(path)==current && File.ReadAllText(path+".bak")==prior,"blocked commit changed a save");
        Require(Directory.GetFiles(Path.GetDirectoryName(path),"*.tmp").Length==2,"failed commit leaked temp or cleaned unrelated temp");
        File.WriteAllText(path,"{");
        using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && recovered && data==prior,"blocked repair lost readable backup");
        }
        Require(File.ReadAllText(path+".bak")==prior,"repair altered the backup");
        Save(path,next);
    }

    static void Schema(string path) {
        string original=LedgerJson(321);
        File.WriteAllText(path,original,new UTF8Encoding(true));
        byte[] bytes=File.ReadAllBytes(path);
        Require(VoyageFile.TryRead(path,Valid,out string data,out bool recovered) && !recovered && data==original,
            "could not read original unwrapped ledger");
        var world=new World();
        var ship=world.Launch(1,"Rook",2);
        Ledger.Load(Codec.Read<Ledger>(data),world.Player(1),ship);
        Require(Codec.Print(Ledger.Capture(world.Player(1),ship))==original,"progress changed on load");
        string v1=original.Insert(1,"\r\n  \"version\":1, \"extra\":\"Café\", ")+"\r\n";
        Save(path,v1);
        Require(File.ReadAllBytes(path+".bak").SequenceEqual(bytes),"original ledger backup was rewritten");
        Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && !recovered && data==v1,"v1 text changed");
        Save(path,LedgerJson(400));
        byte[] invalid=Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(v1)).ToArray();
        invalid[Array.IndexOf(invalid,(byte)'C')]=0xff;
        File.WriteAllBytes(path,invalid);
        Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && recovered && data==v1,
            "corrupt UTF-8 silently changed profile text");
        Require(!VoyageFile.TryCommit(path,"\ud800",_=>true),"accepted unencodable text");
        Require(!VoyageFile.TryCommit(path,"bad",_=>throw new ArgumentException()),"uncaught parser failure");
        Require(!VoyageFile.TryCommit(path,"bad",_=>false),"ignored caller rejection");
        Require(!VoyageFile.TryCommit(path,new string('x',1024*1024+1),_=>true),"unbounded profile accepted");
        File.WriteAllText(path,new string(' ',1024*1024)+original);
        Require(VoyageFile.TryRead(path,Valid,out data,out recovered) && recovered && data==v1,"oversized primary not recovered");
        Require(File.ReadAllText(path)==v1 && File.ReadAllText(path+".bak")==v1,"validation changed a save");
    }

    static void ParallelSaves(string path) {
        string first=LedgerJson(1), duplicate=LedgerJson(2);
        Save(path,first);
        using var start=new ManualResetEventSlim();
        var tasks=Enumerable.Range(0,16).Select(_ => Task.Factory.StartNew(() => {
            start.Wait();
            return VoyageFile.TryCommit(path,duplicate,Valid);
        },TaskCreationOptions.LongRunning)).ToArray();
        start.Set();
        Task.WaitAll(tasks);
        Require(tasks.All(t=>t.Result),"concurrent duplicate failed");
        Require(File.ReadAllText(path)==duplicate && File.ReadAllText(path+".bak")==first,
            "duplicate rotated away last distinct ledger");
        string[] writes=Enumerable.Range(3,24).Select(LedgerJson).ToArray();
        Parallel.ForEach(writes, json => {
            Require(VoyageFile.TryCommit(path,json,Valid),"concurrent writer failed");
            Require(VoyageFile.TryRead(path,Valid,out var data,out bool recovered) && !recovered && writes.Contains(data),
                "concurrent reader saw a torn or missing primary");
        });
        string main=File.ReadAllText(path), backup=File.ReadAllText(path+".bak");
        Require(writes.Contains(main) && writes.Contains(backup) && main!=backup,"lost concurrent save history");
    }

    static string LargeLedger(int id) => LedgerJson(id)+new string(' ',128*1024);

    static int CrashWriter() {
        string root=Environment.CurrentDirectory;
        if (!root.StartsWith(Path.Combine(Path.GetTempPath(),"SolarVoyage-"),StringComparison.OrdinalIgnoreCase)) return 2;
        for (int id=3; id<=66; id++) {
            if (!VoyageFile.TryCommit(Path.Combine(root,"crash.json"),LargeLedger(id),Valid)) return 3;
        }
        return 0;
    }

    static void Crash(string root) {
        string path=Path.Combine(root,"crash.json");
        Save(path,LargeLedger(1));
        Save(path,LargeLedger(2));
        using var started=new ManualResetEventSlim();
        using var watcher=new FileSystemWatcher(root,"crash.json.*.tmp");
        watcher.Created+=(_,__)=>started.Set();
        watcher.EnableRaisingEvents=true;
        var launch=new ProcessStartInfo("dotnet") {
            UseShellExecute=false, WorkingDirectory=root,
            ArgumentList={typeof(Checks).Assembly.Location,"--crash-writer"}
        };
        using var child=Process.Start(launch);
        try {
            Require(started.Wait(10000) && !child.HasExited,"writer did not start staging in time");
        } finally {
            if (!child.HasExited) child.Kill();
            Require(child.WaitForExit(5000),"writer did not terminate");
        }
        Require(VoyageFile.TryRead(path,Valid,out var data,out _),"writer termination lost all committed saves");
        int id=Codec.Read<Ledger>(data).credits;
        Require(id>=2 && id<=66 && data==LargeLedger(id),"torn or rolled-back payload after writer termination");
        Save(path,LedgerJson(99));
        Require(File.ReadAllText(path+".bak")==data,"could not rotate after writer termination");
    }

    static int Main(string[] args) {
        if (args.Length==1 && args[0]=="--crash-writer") return CrashWriter();
        string root=Directory.CreateTempSubdirectory("SolarVoyage-").FullName;
        try {
            Recovery(Path.Combine(root,"saves","Captain-02.json"));
            Console.WriteLine("PASS previous ledger survives truncation");
            Repair(Path.Combine(root,"repair.json"));
            Console.WriteLine("PASS primary preference, fallback and atomic repair");
            Interrupt(Path.Combine(root,"interrupt.json"));
            Console.WriteLine("PASS interrupted write, blocked replacement and read-only recovery");
            ParallelSaves(Path.Combine(root,"parallel.json"));
            Console.WriteLine("PASS 16 simultaneous duplicates and 24 competing saves with readers");
            Schema(Path.Combine(root,"legacy.json"));
            Console.WriteLine("PASS Ledger.Load/Capture, exact original and v1 text, UTF-8 and parser rejection");
            Crash(root);
            Console.WriteLine("PASS killed a staging writer, reloaded a complete ledger and saved again");
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        } finally { Directory.Delete(root,true); }
    }
}
