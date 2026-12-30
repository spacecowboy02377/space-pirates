// Additional production checks; compiled only into the private recorder.
using System;
using System.Linq;
using Solar;
using UnityEngine;
using Obj = UnityEngine.Object;

static partial class Contract {
    static Obj rejected;
    static int skip;
    internal static void FailUpload(Obj obj) {
        if (Resources.fault.Length!=0 && Resources.fault=="upload:"+obj.key.Split(':')[0]) {
            if(skip>0){skip--;return;}
            rejected=obj;
            throw new InvalidOperationException(Resources.fault);
        }
    }

    static void UploadFailures() {
        void Fail(string site,Action action,int after=0) {
            rejected=null;skip=after;
            Reject<InvalidOperationException>(site+" #"+(after+1),action,"upload:"+site,"upload:"+site);
            if (rejected && Assets().Contains(rejected)) errors.Add(site+": failed object cached");
        }
        var kit = new StageKit();
        var world = new World(); var ship = world.Launch(1,"Test",2);
        var hand = world.people.First(h=>h.ship==ship.id);
        Fail("Material Finish.cs",()=>Finish.Get("glass",Color.white,.4f,.5f,Color.black));
        Fail("Mesh Harbor.cs",()=>Harbor.Create("Captain"));
        var actor = Harbor.Create("Captain");
        Fail("Mesh StallSigns.cs",()=>StallSigns.Attach(kit.root));
        StallSigns.Attach(kit.root);
        Fail("Mesh Livery.cs",()=>Livery.Fit(actor,hand,ship));
        Fail("Texture2D Livery.cs",()=>Livery.Fit(actor,hand,ship));
        Livery.Fit(actor,hand,ship);
        Fail("Mesh Lodes.cs",()=>Lodes.Create(false,1));
        Fail("Texture2D Lodes.cs",()=>Lodes.Create(false,1));
        var rock = Lodes.Create(false,1);
        Fail("Mesh Berth.cs",()=>new Berth(kit.root.transform));
        Fail("Mesh FleetMesh.cs",()=>FleetMesh.Create(2),after:5);
        var vessel = FleetMesh.Create(2);
        Fail("Mesh IonWake.cs",()=>new IonWake(kit,vessel.transform,ship));
        Fail("Mesh IonWake.cs",()=>new IonWake(kit,vessel.transform,ship),after:3);
        var wake = new IonWake(kit,vessel.transform,ship);
        Ledger.Flush();
        Obj.Destroy(actor);Obj.Destroy(rock);Obj.Destroy(vessel);wake.Dispose();kit.Dispose();Ledger.Flush();
        ResetSubsystem();
    }
}
