// Active ship, same-design bystander and identity round trip through real deck orders.
using System;
using System.Linq;
using Solar;
using UnityEngine;
using Obj=UnityEngine.Object;

static partial class Contract {
    // Totals from the four independent gallery-free models in Art/Shipyard/cutaway.py.
    static void GalleryTest(Flight f,int index){
        Battle.Begin(f,index,true); Battle.Draw(f);
        var ship=f.Session.Vessel;
        var (closed,open,points)=ship.design switch {
            2=>(62976,26938,21879),5=>(41576,25274,21707),10=>(75686,29358,23612),
            24=>(73608,27114,22644),_=>throw new InvalidOperationException("design")};
        var rig=Ledger.Live.OfType<GameObject>().Single(g=>g.name==ship.name+" / "+ship.id).transform.GetChild(0);
        var stern=rig.Find("Stern");var crest=stern.Find("Heraldry");
        var filters=stern.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.name.StartsWith("Stern_")).ToArray();
        var originals=filters.Select(m=>m.sharedMesh).ToArray();
        var twin=FleetMesh.Create(ship.design);
        var others=twin.transform.Find("Stern").GetComponentsInChildren<MeshFilter>(true);
        int Triangles(MeshFilter[] parts)=>parts.Where(m=>m.gameObject.activeSelf).Sum(m=>m.sharedMesh.triangles.Length/3);
        Require(Triangles(filters)==closed&&Triangles(others)==closed,"bad full hull fixture");
        Require(others.Select(m=>m.sharedMesh).SequenceEqual(originals),"twin did not borrow near assets");
        var initial=crest&&crest.gameObject.activeSelf;
        Mesh[] views=null;
        for(int turn=0;turn<3;turn++){
            f.Press("deck");Battle.Draw(f);
            Require(f.Session.Self.room==Room.Deck,"not on deck");
            Require(Triangles(filters)==open,"gallery still covers stern watch or hull missing on "+ship.design+": "+Triangles(filters)+" vs "+open);
            Require(!crest||!crest.gameObject.activeSelf,"floating stern badge");
            var active=filters.Where(m=>m.gameObject.activeSelf).Select(m=>m.sharedMesh).ToArray();
            Require(active.Length==8&&active.Sum(m=>m.vertexCount)==points,"retained gallery vertices");
            Require(active.All(m=>m.uv.Length==m.vertexCount&&m.tangents.Length==m.vertexCount&&m.normals.Length==m.vertexCount&&m.triangles.All(i=>i>=0&&i<m.vertexCount)),"open surface lost PBR attributes");
            views??=active;
            Require(views.SequenceEqual(active),"same stage rebuilt open meshes");
            Require(Triangles(others)==closed&&others.Select(m=>m.sharedMesh).SequenceEqual(originals),"opened the bystander");
            int high=Ledger.issued;Battle.Draw(f);Require(high==Ledger.issued,"warm deck allocated");
            if(turn==2)break;
            f.Press("cabin");Battle.Draw(f);
            Require(f.Session.Self.room==Room.Cabin&&Triangles(filters)==closed,"indoor exit did not restore hull");
            Require(filters.Select(m=>m.sharedMesh).SequenceEqual(originals)&&(!initial||crest.gameObject.activeSelf),"original mesh or badge not restored");
        }
        Obj.Destroy(twin);f.EndGame();Ledger.Flush();
        Require(views.Except(originals).All(m=>m.dead)&&originals.All(m=>m),"cutaway ownership after exit");
    }
}
