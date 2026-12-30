using System;
using System.IO;
using Solar;

static class NativeLedger {
    static int checks;
    static void Assert(bool value,string line){if(!value)throw new Exception(line);checks++;}
    static void Refuse(Action a,string text){
        try{a();}catch(InvalidOperationException e){Assert(e.Message.Contains(text,StringComparison.OrdinalIgnoreCase),e.Message);return;}
        throw new Exception("Expected refusal: "+text);
    }
    static string NoLegacy()=>throw new Exception("Consulted stale preferences");
    static Ledger Entry(int design,int balance=165)=>new Ledger{design=design,credits=balance,kit=1,contract=1,crawl=true,rig=2};
    static void Check(string root,int id){
        string path=Path.Combine(root,$"Captain-{id:00}.json"),bak=path+".bak";
        using(var virgin=new SoloSlot(root,id)){
            Assert(virgin.Load(false,out bool recovered)==null&&!recovered&&!File.Exists(path),"A new voyage should not write to disk");
            Refuse(()=>{using var duplicate=new SoloSlot(root,id);},"already in use");
            using var independent=new SoloSlot(root,id==2?10:2);
        }
        string old=Codec.Print(Entry(id));int reads=0;
        using(var migrated=new SoloSlot(root,id)){
            var saved=migrated.Load(false,out bool recovered,()=>{reads++;return old;});
            Assert(!recovered&&reads==1&&saved.credits==165&&saved.kit==1&&saved.crawl&&saved.rig==2&&saved.contract==1,"Legacy port save is imported exactly once");
            Assert(File.ReadAllText(path)==old&&File.ReadAllText(bak)==old,"Migration seeded primary and backup immediately");
            var session=new GameSession();session.Begin(new Passage{design=id,crew=4,name="Avocet"},saved);
            var p=session.Self;var s=session.Vessel;
            Assert(!s.docked&&!migrated.SaveAtPort(p,s)&&File.ReadAllText(path)==old,"No saving mid-flight");
            Assert(session.State.Act(p.id,new Order{op="dock"}),"Dock");
            p.credits=104;p.gun=1;
            Assert(migrated.SaveAtPort(p,s),"Bank updated balance and equipment");
            Assert(File.ReadAllText(bak)==old&&Codec.Read<Ledger>(File.ReadAllText(path)).credits==104,"Previous good copy kept");
            for(int i=0;i<20;i++)migrated.SaveAtPort(p,s);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<10000;i++)if(!migrated.SaveAtPort(p,s))throw new Exception("Unchanged port save failed");
            Assert(GC.GetAllocatedBytesForCurrentThread()==before,"Idle port saves must not allocate every frame");
            Assert(File.ReadAllText(bak)==old,"Duplicate saves leave backup untouched");
        }
        using(var reopened=new SoloSlot(root,id)){
            var saved=reopened.Load(false,out bool recovered,NoLegacy);
            Assert(!recovered&&saved.gun==1&&saved.credits==104,"Disk wins over stale preferences");
            string conflicting=Codec.Print(Entry(id,888));File.WriteAllText(path,conflicting);
            Assert(!reopened.Commit(Entry(id,9))&&File.ReadAllText(path)==conflicting,"A different file was restored during the voyage");
        }
        foreach(string damage in new[]{"{", "{}", "{\"design\":"+id+"}", old.Replace("\"kit\":1", "\"kit\":1,\"kit\":2"),Codec.Print(Entry(id==2?10:2)), Codec.Print(Entry(id,-9)),old.Replace("\"rig\":2","\"rig\":7")}){
            File.WriteAllText(path,damage);
            using var restored=new SoloSlot(root,id);
            var backup=restored.Load(false,out bool recovered,NoLegacy);
            Assert(recovered&&backup.credits==165&&File.ReadAllText(path)==old&&File.ReadAllText(bak)==old,"Corruption recovered from the last good backup");
        }
        File.Delete(path);
        using(var missing=new SoloSlot(root,id)){
            Assert(missing.Load(false,out bool recovered,NoLegacy).kit==1&&recovered,"Missing ledger recovers even without old preferences");
        }
        File.WriteAllText(path,"invalid-a");File.WriteAllText(bak,"invalid-b");
        using(var damaged=new SoloSlot(root,id)){
            Refuse(()=>damaged.Load(false,out _,NoLegacy),"cannot recover");
            Refuse(()=>damaged.Load(true,out _,NoLegacy),"cannot recover");
            Assert(File.ReadAllText(path)=="invalid-a"&&File.ReadAllText(bak)=="invalid-b","Never blank an unrecoverable voyage");
        }
        File.Delete(path);File.Delete(bak);
        using(var legacy=new SoloSlot(root,id)){
            Refuse(()=>legacy.Load(false,out _,()=>"{\"design\":"+id+"}"),"previous");
            Assert(!File.Exists(path)&&!File.Exists(bak),"Invalid legacy payload does not seed a file");
        }
        using(var diskFull=new SoloSlot(root,id)){
            Directory.CreateDirectory(bak);
            Refuse(()=>diskFull.Load(false,out _,()=>old),"cannot recover");
            Assert(!File.Exists(path),"An obstructed backup must not be mistaken for a fresh install");
            Directory.Delete(bak);
        }
        using(var reset=new SoloSlot(root,id)){
            Assert(reset.Load(true,out _,NoLegacy)==null&&!File.Exists(path),"Start fresh does not import from preferences");
            Assert(reset.Commit(Entry(id,268)),"Reclaimed slot accepts a new valid balance");
        }
        Console.WriteLine($"PASS {id:D2} / lease, migration, 10,000 unallocated idle dock ticks, recovery and conflict checks");
    }
    static int Main(){
        string dir=Path.Combine(AppContext.BaseDirectory,"Cutthroats-ledger-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{foreach(var id in new[]{2,5,10,24})Check(dir,id);Console.WriteLine($"{checks} checks passed using disposable storage");return 0;}
        finally{Directory.Delete(dir,true);}
    }
}
