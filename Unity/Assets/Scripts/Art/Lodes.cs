using System;
using System.Collections.Generic;
using UnityEngine;
using static System.MathF;
using V3 = UnityEngine.Vector3;

namespace Solar {
    /// <summary>Unparented unit-tip-radius deposits. The stage owns the transforms and roots.</summary>
    public static class Lodes {
        // Eight fractures per ore, not one allocation per network id or respawn.
        static readonly Mesh[] Meshes = new Mesh[16];
        static readonly Material[] Crystals = new Material[2];
        static Texture2D crystalMap;
        static readonly Vector2[] Prism = {
            new(-1,0), new(-.46f,-.84f), new(.53f,-.84f), new(1,0), new(.46f,.84f), new(-.53f,.84f)
        };
        static readonly Vector2[] Chisel = {
            new(-1,-.52f), new(.75f,-.52f), new(1,-.33f), new(1,.52f), new(-.75f,.52f), new(-1,.33f)
        };
        // Foot, two side and two bevel triangles, then the tip. One strip per facet.
        static readonly Vector2[] Panel = {
            new(.5f,.01f),new(1,.04f),new(0,.04f), new(0,.04f),new(1,.04f),new(1,.72f), new(0,.04f),new(1,.72f),new(0,.72f),
            new(0,.72f),new(1,.72f),new(1,.91f), new(0,.72f),new(1,.91f),new(0,.91f), new(0,.91f),new(1,.91f),new(.5f,.99f)
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() {
            for (int i=0;i<Meshes.Length;i++) {
                if (Meshes[i]) UnityEngine.Object.Destroy(Meshes[i]);
                Meshes[i] = null;
            }
            for (int i=0;i<Crystals.Length;i++) {
                if (Crystals[i]) UnityEngine.Object.Destroy(Crystals[i]);
                Crystals[i]=null;
            }
            if (crystalMap) UnityEngine.Object.Destroy(crystalMap);
            crystalMap=null;
        }

        internal static Color32[] Cleavage() {
            int[] shine={93,44,72,108,54,79};
            var pixels=new Color32[192*128];
            for (int y=0;y<128;y++) for (int x=0;x<192;x++) {
                int level=26+((y*y*211)>>14), groove=(x*37)%17-8;
                int face=level*shine[x>>5]/100;
                int tone=(y>115 ? 221 : face)+groove+(x%32<2 ? 67 : 0)+(y==92 ? 53 : 0);
                byte value=(byte)Math.Min(255,tone);
                pixels[y*192+x]=new Color32(value,value,value,255);
            }
            return pixels;
        }

        static Material Crystal(bool gold,Color tint) {
            int key=gold ? 1 : 0;
            if (!crystalMap) {
                var map=new Texture2D(192,128,TextureFormat.RGBA32,true,true);
                try {
                    map.name="Lode / growth bands";
                    map.SetPixels32(Cleavage());
                    map.Apply(true,true);
                    // Both private crystals share the same bands, even across a map reload.
                    foreach (var crystal in Crystals) if (crystal) BindBands(crystal,map);
                } catch { UnityEngine.Object.Destroy(map); throw; }
                crystalMap=map;
            }
            if (Crystals[key]) return Crystals[key];
            // Keep the project's metal normal and mask maps, never mutate the shared template.
            var mat=new Material(Finish.Get(gold ? "gold" : "metal",tint,.72f,.76f,(tint.linear*.29f).gamma));
            try {
                BindBands(mat,crystalMap);
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);
            } catch { UnityEngine.Object.Destroy(mat); throw; }
            Crystals[key]=mat;
            return mat;
        }

        static void BindBands(Material crystal,Texture2D map) {
            crystal.SetTexture("_BaseColorMap",map);
            crystal.SetTexture("_EmissiveColorMap",map);
        }

        public static GameObject Create(bool gold, int seed) {
            int key = (seed & 7) + (gold ? 8 : 0);
            if (!Meshes[key]) Meshes[key] = Build(gold,seed).Upload();
            // Finish owns the stone, seam and original metal templates.
            var host = gold ? new Color(.62f,.45f,.36f) : new Color(.46f,.53f,.63f);
            var tint = gold ? new Color(1,.71f,.196f) : new Color(.467f,.839f,.929f);
            var seam = gold ? new Color(2.1f,.46f,.018f) : new Color(.018f,.78f,1.56f);
            var appearance = new[] {
                Finish.Get("rock",host,.08f,.12f,Color.black),
                Crystal(gold,tint),
                Finish.Get("",tint,.32f,.54f,seam.gamma)
            };
            var rock = new GameObject(gold ? "Gold lode" : "Iron lode");
            rock.AddComponent<MeshFilter>().sharedMesh = Meshes[key];
            rock.AddComponent<MeshRenderer>().sharedMaterials = appearance;
            return rock;
        }

        // The same lists are consumed by the offline geometry proof and the Mesh adapter.
        internal sealed class Shape {
            internal readonly List<V3>[] Parts = {new(6800),new(5200),new(920)};
            internal readonly List<Vector2> UV = new(12500);

            internal void FinishShape() {
                float radius = 0;
                foreach (var part in Parts) foreach (var p in part) radius = Max(radius,p.magnitude);
                foreach (var part in Parts) for (int i=0;i<part.Count;i+=3) {
                    var normal = V3.Cross(part[i+1]-part[i],part[i+2]-part[i]);
                    float x=Abs(normal.x), y=Abs(normal.y), z=Abs(normal.z);
                    for (int v=i;v<i+3;v++) {
                        var p = part[v];
                        if (part==Parts[1]) {
                            var t=Panel[v%Panel.Length];
                            UV.Add(new Vector2((v/Panel.Length%6+t.x)/6,t.y));
                        } else UV.Add(new Vector2(x>y && x>z ? p.z : p.x, y>=x && y>z ? p.z : p.y));
                        part[v]=p/radius;
                    }
                }
            }

            internal Mesh Upload() {
                var vertices = new List<V3>(UV.Count);
                foreach (var part in Parts) vertices.AddRange(part);
                var mesh = new Mesh();
                try {
                    mesh.name="Breccia / ore / fissures";
                    mesh.SetVertices(vertices);
                    mesh.SetUVs(0,UV);
                    mesh.subMeshCount=Parts.Length;
                    int offset=0;
                    for (int slot=0;slot<Parts.Length;slot++) {
                        var indices=new int[Parts[slot].Count];
                        for (int j=0;j<indices.Length;j++) indices[j]=offset++;
                        mesh.SetTriangles(indices,slot,false);
                    }
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    mesh.UploadMeshData(true);
                    return mesh;
                } catch { UnityEngine.Object.Destroy(mesh); throw; }
            }
        }

        internal static Shape Build(bool gold, int seed) {
            uint state = (uint)((seed & 7)+9247);
            float Next() {
                state = unchecked(state*1664525u+1013904223u);
                return (state>>8)/16777216f;
            }
            var shape = new Shape();
            var points = Strata(Next,seed & 7);
            Plates(shape.Parts,points,Next);
            for (int i=0;i<Beds.Length;i+=3)
                Fan(shape.Parts[1],points[Beds[i]],Beds[i+1]*.01f,Beds[i+2],gold,Next);
            shape.FinishShape();
            return shape;
        }

        static V3[] Strata(Func<float> r,int variant) {
            float yaw=(variant-1)*2.4f, co=Cos(yaw), si=Sin(yaw);
            float phase=6.28f*r()+yaw, sx=1.01f+.2f*r(), sy=.75f+.18f*r(), sz=.8f+.16f*r();
            var points = new V3[Joints.Length/3];
            for (int i=0;i<Joints.Length;i+=3) {
                float a=Joints[i]*.001f, b=Joints[i+1]*.001f, c=Joints[i+2]*.001f;
                float x=co*a+si*c, y=(variant&2)!=0 ? si*a-co*c : b, z=(variant&2)!=0 ? b : co*c-si*a;
                float d=.93f+.095f*Sin(4*x+2*z+phase)+.072f*Cos(6*y-3*z-phase)
                    +.044f*Sin(11*x-8*y+7*z+phase)+.087f*(r()-.5f);
                points[i/3] = new V3(sx*x+.16f*y+.105f*y*z,sy*y-.053f*x*z,sz*z+.093f*x*y)*d;
            }
            return points;
        }

        static void Tri(List<V3> batch,V3 a,V3 b,V3 c) {
            batch.Add(a);batch.Add(b);batch.Add(c);
        }
        static void Quad(List<V3> batch,V3 a,V3 b,V3 c,V3 d) {
            Tri(batch,a,b,c);Tri(batch,a,c,d);
        }
        static float Square(float a) => a*a;

        static void Plates(List<V3>[] parts,V3[] points,Func<float> r) {
            var stone=parts[0];
            for (int k=0;k<Rings.Length;) {
                int count=Rings[k++];
                var bed=new V3[count];var toe=new V3[count];var rim=new V3[count];
                var center=V3.zero;
                for (int i=0;i<count;i++) {
                    bed[i]=points[Math.Abs(Rings[k+i])-1];
                    center+=bed[i];
                }
                center/=count;
                float h=.012f+.105f*Square(r());
                var crown=center*(1+h+.065f*r());
                for (int i=0;i<count;i++) {
                    float w=.026f+.097f*Square(r());
                    toe[i]=V3.Lerp(bed[i],center,w);
                    rim[i]=V3.Lerp(bed[i],center,w+.048f+.14f*r())*(1+h*(.5f+r()));
                }
                for (int i=0;i<count;i++) {
                    int j=(i+1)%count;
                    // A material boundary on the real crack floor, never a floating ribbon.
                    Quad(parts[Rings[k+i]<0 ? 2 : 0],bed[i],bed[j],toe[j],toe[i]);
                    Quad(stone,toe[i],toe[j],rim[j],rim[i]);
                    Tri(stone,rim[i],rim[j],crown);
                }
                k+=count;
            }
        }

        static void Fan(List<V3> ore,V3 at,float height,int count,bool gold,Func<float> r) {
            var normal=at.normalized;
            var east=V3.Cross(normal,V3.up).normalized;
            var north=V3.Cross(normal,east);
            float spin=6.28f*r();
            var section=gold ? Prism : Chisel;
            var foot=new V3[6];var neck=new V3[6];var cap=new V3[6];
            for (int q=0;q<count;q++) {
                float angle=spin+q*2.4f;
                var radial=east*Cos(angle)+north*Sin(angle);
                float scale=height*(q==0 ? 1 : .42f+.43f*r());
                var axis=(normal+radial*(q==0 ? .19f : .43f+.54f*r())).normalized;
                var side=V3.Cross(axis,radial).normalized;
                var across=V3.Cross(axis,side);
                float width=scale*(gold ? .096f : .143f)*(.91f+.36f*r());
                var root=at*.77f+radial*(q==0 ? 0 : .043f*height);
                // Short splinters need clearance above the highest lip on their fault.
                var tip=at+normal*(height<.5f ? .044f : 0)+axis*((gold ? .56f : .44f)*scale)+radial*(q==0 ? 0 : .105f*height);
                var shoulder=V3.Lerp(root,tip,gold ? .73f : .86f);
                for (int i=0;i<6;i++) {
                    float x=section[i].x, y=section[i].y;
                    var offset=side*(width*x)+across*(width*y);
                    foot[i]=root+offset*.76f;
                    neck[i]=shoulder+offset+axis*(width*(.25f*x+.16f*y));
                    cap[i]=tip+offset*(gold ? .32f : .79f)+axis*(width*(.29f*x+.12f*y));
                }
                var peak=tip+axis*(width*(gold ? .44f : .05f))+side*(.11f*width);
                for (int i=0;i<6;i++) {
                    int j=(i+1)%6;
                    Tri(ore,root,foot[j],foot[i]);
                    Quad(ore,foot[i],foot[j],neck[j],neck[i]);
                    Quad(ore,neck[i],neck[j],cap[j],cap[i]);
                    Tri(ore,cap[i],cap[j],peak);
                }
            }
        }

        // Generated by Tools/Lodes/forge.py. Joints in thousandths; negative outgoing
        // edges carry ore; beds are (joint, height percent, shard count).
        // BEGIN shared fracture tables
        static readonly short[] Joints = {
            969,-106,-224,991,-112,72,969,176,-174,978,159,133,-123,-566,815,-324,-780,536,251,-656,712,39,-922,385,
            220,-562,797,-94,-936,339,143,782,606,-170,803,571,227,937,264,-30,983,183,-564,-718,408,-632,-615,471,
            -189,-423,886,-506,-330,797,828,-339,447,886,-265,381,941,-295,168,869,-495,5,725,-614,313,-507,253,-824,
            -362,-36,-932,-648,240,-723,-440,-263,-859,-596,-277,-754,-738,-58,-672,517,833,196,647,756,-98,858,481,179,
            788,605,-110,647,658,385,-622,-756,-205,-848,-526,55,-530,-830,-175,-797,-505,333,-498,-865,64,-603,698,-386,
            -373,709,-599,-155,751,-642,-43,832,-554,-126,992,-6,10,972,-234,-592,769,-241,-253,967,17,402,-612,681,
            553,-748,368,498,-845,194,391,-899,196,722,-231,652,741,160,652,925,154,347,447,-156,881,408,173,897,
            100,-100,990,149,150,977,299,-251,921,-880,269,-392,-969,197,-149,-882,-28,-471,-979,-43,-200,-70,-997,31,
            -259,-931,-257,132,-981,-141,-83,-932,-352,485,-27,-874,511,-224,-830,58,-326,-944,37,-36,-999,297,106,-949,
            334,-412,-848,437,-371,-820,-422,366,-830,-142,70,-987,-161,312,-936,755,171,-633,837,-164,-522,-769,408,-493,
            649,-280,707,674,262,691,450,272,850,347,923,163,294,932,-212,453,825,-336,357,870,-339,-893,443,74,
            -970,243,-21,-805,339,487,-977,67,202,-837,211,504,-300,665,684,-41,463,885,-286,761,583,244,591,769,
            283,665,691,901,-225,-371,830,-501,-245,-650,-633,-420,-931,-353,-93,-840,-400,-368,-737,-510,-444,-215,243,946,
            -60,318,946,-491,509,707,-404,302,864,-386,-618,-685,-262,-733,-627,-339,-885,-318,44,-717,-695,-12,-766,-643,
            252,-871,-422,395,-749,-532,285,-668,-687,36,-848,-528,-251,-9,968,-76,-159,984,-38,433,-901,301,630,-716,
            115,797,-593,214,411,-886,-628,736,253,-455,839,299,-688,478,546,-747,665,6,844,418,-335,946,233,224,
            -343,-402,-849,-43,-428,-903,-976,-213,-52,-975,-114,190,-876,-251,412,-535,-135,834,-599,-48,800,-849,-103,-519,
            -146,-973,179,712,324,-624,320,300,-898,605,616,505,733,421,-534,245,-953,-176,326,-937,-125,655,-666,-356,
            610,-632,-478,725,-633,-272,-770,-33,638,503,649,-570,
        };
        static readonly short[] Rings = {
            4,3,4,-2,1,6,7,9,5,-6,-10,8,4,-13,14,12,-11,6,17,18,-16,-15,6,5,
            5,-21,-20,-19,23,22,6,26,24,25,-27,-28,29,5,31,30,34,32,33,7,-16,38,36,35,
            37,39,-15,8,47,-44,-45,-43,-42,41,40,46,6,49,48,7,-8,-51,-50,5,54,53,-52,-19,
            20,5,56,58,-57,-59,55,4,-61,-60,62,63,4,65,67,-66,64,7,-71,72,68,69,74,73,
            -70,5,24,75,77,76,25,4,68,-78,79,69,6,40,41,75,24,26,80,7,53,82,83,56,
            -55,-81,52,6,87,85,84,30,31,86,5,90,88,-89,-91,92,7,-96,-97,11,12,95,93,-94,
            6,-98,-1,-2,21,22,99,6,36,101,102,103,100,35,6,94,93,106,107,-104,-105,6,100,108,
            109,110,37,35,6,-19,-52,81,48,-49,-23,6,112,-111,-115,-114,113,116,6,58,-105,-104,-117,-118,
            57,6,-42,43,121,120,-122,-119,6,-45,-44,-14,13,84,85,6,93,95,124,123,125,106,5,47,
            46,126,123,124,8,88,126,46,40,80,-60,-61,89,6,-127,33,32,128,4,3,7,25,76,-71,
            -70,-130,-129,27,6,-133,132,131,101,36,-38,5,104,107,-135,-134,-117,5,123,126,88,90,125,6,
            -59,-57,118,17,5,9,6,63,-62,136,102,101,131,5,-6,15,39,-137,-10,6,-28,-27,129,108,
            100,103,5,-139,-138,78,68,-72,5,140,-97,96,83,82,8,-78,-138,-141,127,3,-1,-98,-79,6,
            2,4,128,54,-20,-21,6,-81,-55,59,9,7,48,6,60,80,26,-29,-136,-62,6,-129,-130,111,
            112,109,108,5,-136,-29,28,103,102,6,39,37,110,65,-64,137,5,-118,-117,134,18,17,6,114,
            145,144,143,-142,-113,5,-130,70,73,-115,-111,5,116,-113,-142,66,67,6,146,99,22,-23,-49,50,
            7,32,34,140,82,53,54,128,5,144,146,-50,51,143,5,-92,-91,-132,133,-147,6,-96,-94,105,
            58,56,83,8,-51,-8,-10,-137,-64,-66,142,143,5,-41,-42,119,77,75,6,109,112,116,67,65,
            110,6,-91,-89,61,63,131,-132,7,30,84,-13,-11,97,140,34,6,-14,44,47,124,95,12,7,
            107,106,125,90,-92,-147,135,8,74,69,-79,98,99,146,144,145,5,121,87,86,148,120,6,86,
            31,-33,-127,141,148,7,77,-119,-122,-139,-72,71,76,6,120,148,-141,-138,-139,122,5,45,85,87,
            121,-43,7,18,-134,-135,147,-133,-38,16,5,73,74,145,-114,115,
        };
        static readonly short[] Beds = {
            10,104,7,90,86,5,5,72,4,18,87,6,137,91,5,128,105,7,40,43,3,113,39,2,
            37,40,2,116,38,3,32,31,2,59,38,2,
        };
        // END shared fracture tables
    }
}
