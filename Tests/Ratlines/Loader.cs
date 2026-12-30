// Compile the shipping loader against the project's recording stand-ins; no editor or engine.
using System;
using System.Linq;
using Solar;
using UnityEngine;
public static class RatlinesLoader {
    static void Require(bool ok,string what){if(!ok)throw new InvalidOperationException(what);}
    static void Main(){
        string[] roots={"Bow","Hull","Stern","Keel","Drive","ForeSail","AftSail"};
        foreach(int d in new[]{2,5,10,24}) foreach(bool far in new[]{false,true}) {
            var ship=FleetMesh.Create(d,far);var other=FleetMesh.Create(d,far);
            Require(ship!=other && ship.transform.children.Select(x=>x.name).SequenceEqual(roots),"roots");
            int sum=0,count=0,panels=0;
            for(int i=0;i<roots.Length;i++){
                var children=ship.transform.children[i].transform.children;
                Require(children.Count>0,"missing root");
                for(int j=0;j<children.Count;j++){
                    var item=children[j]; var b=other.transform.children[i].transform.children[j];
                    var m=item.mf.sharedMesh;var material=item.mr.sharedMaterial;
                    Require(item!=b && m==b.mf.sharedMesh && material==b.mr.sharedMaterial,"instance sharing");
                    int n=m.vertices.Length;
                    Require(m.bounds&&m.normals.Length==n&&m.uv.Length==n&&m.tangents.Length==n,"layout");
                    Require(m.triangles.All(x=>x>=0&&x<n),"indices");
                    if(item.name.StartsWith("Curtain_")){
                        Require(i>=5&&material.key=="cloth"&&material.maps.Count==3&&material.copied,"panel");
                        panels++;
                    }
                    sum+=m.triangles.Length/3; count++;
                }
            }
            Console.WriteLine("{0:00} {1} {2} {3} {4}",d,far?"far":"near",count,sum,panels);
        }
        Require(Resources.reads==8,"design+tier cache");
    }
}
