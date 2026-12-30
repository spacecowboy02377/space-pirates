// Linked with the existing Tests/SurfaceMatch recording boundary and actual FleetMesh + Finish.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.IO;
using Solar;
using UnityEngine;

static class Probe
{
    static bool dark;
    public static byte[] ReadData(string root,string key)
    {
        var bytes=File.ReadAllBytes(Path.Combine(root,key+".bytes"));
        if(!dark||!(key=="Fleet/02"||key=="Fleet/05"||key=="Fleet/10"))return bytes;
        // Fixture only: disable the gallery emission in the in-memory payload, leaving
        // the slot, finish, tint, scalar fields and geometry byte-for-byte intact.
        using var r=new BinaryReader(new MemoryStream(bytes));
        r.BaseStream.Position=16;
        for(int i=0;i<=5;i++)
        {
            string finish=r.ReadString();r.BaseStream.Position+=20;
            if(i==5)
            {
                if(finish!="glass")throw new Exception("SCF2 slot contract changed");
                Array.Clear(bytes,(int)r.BaseStream.Position,12);return bytes;
            }
            r.BaseStream.Position+=12;int length=r.ReadInt32();r.BaseStream.Position+=length;
        }
        throw new Exception("missing gallery slot");
    }

    static void Main(string[] args)
    {
        dark=args.Length>1;
        Resources.root=args[0];
        var batches=new Dictionary<string,object>();
        var materials=new HashSet<Material>();
        var meshes=new HashSet<Mesh>();
        var paint=new HashSet<Texture2D>();
        int triangles=0;
        foreach(bool far in new[]{false,true}) foreach(int design in new[]{2,5,10,24})
        {
            GameObject.loaded.Clear();
            var one=FleetMesh.Create(design,far);
            var first=GameObject.loaded.Skip(8).ToArray();
            GameObject.loaded.Clear();var two=FleetMesh.Create(design,far);
            if(one==two||first.Length!=GameObject.loaded.Count-8)throw new Exception("tier not independent");
            for(int i=0;i<first.Length;i++)
            {
                var a=first[i];var b=GameObject.loaded[i+8];
                var geo=a.GetComponent<MeshFilter>().sharedMesh;
                var mat=a.GetComponent<MeshRenderer>().sharedMaterials.Single();
                if(geo!=b.GetComponent<MeshFilter>().sharedMesh||mat!=b.GetComponent<MeshRenderer>().sharedMaterials.Single())
                    throw new Exception("mesh or material allocation per copy");
                if(!meshes.Add(geo))throw new Exception("unexpected repeated geometry");
                materials.Add(mat);foreach(var tex in mat.textures.Values)paint.Add(tex);
                int tris=geo.slots.Single().ix.Length/3;triangles+=tris;
                string key=(far?"lod/":"")+design.ToString("00")+"/"+geo.name;
                batches.Add(key,new {vertices=geo.vertices.Length,triangles=tris,data=mat.Trace()});
            }
        }
        var budget=new {batches=batches.Count,triangles,meshes=meshes.Count,materials=materials.Count,maps=paint.Count};
        File.WriteAllText("probe.json",JsonSerializer.Serialize(new {budget,batches}));
    }
}
