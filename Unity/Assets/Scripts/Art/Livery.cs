using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Solar {
    /// <summary>Rigid fittings for the three Harbor bodies. No actor or session references are cached.</summary>
    public static class Livery {
        const string Mount = "Livery";
        static readonly Mesh[] Meshes = new Mesh[96];
        static readonly Enamel[] Materials = new Enamel[13];

        /// <summary>Call on the main thread with the hand's own ship, not the deck being boarded.</summary>
        public static void Fit(GameObject actor, Hand h, Ship ship) {
            if (!actor) return;
            if (h == null || (uint)h.rank > 2) { Remove(actor); return; }
            var style = Select(h,ship);
            var mesh = Meshes[style.mesh];
            if (!mesh) Meshes[style.mesh] = mesh = Cut(style).Upload();
            var material = Materials[style.house].Get(style.house);
            var child = actor.transform.Find(Mount);
            if (child) {
                var filter = child.GetComponent<MeshFilter>();
                var renderer = child.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == mesh && renderer.sharedMaterial == material && child.localScale.x == style.side) return;
                filter.sharedMesh = mesh; renderer.sharedMaterial = material;
            } else {
                var node = new GameObject(Mount) { layer = actor.layer };
                child = node.transform; child.SetParent(actor.transform,false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            child.localScale = new Vector3(style.side,1,1);
        }

        public static void Remove(GameObject actor) {
            if (!actor) return;
            var child = actor.transform.Find(Mount);
            if (!child) return;
            child.gameObject.SetActive(false);
            child.SetParent(null,false); // Destroy is deferred; permit a same-frame refit.
            Object.Destroy(child.gameObject);
        }

        /// <summary>At final teardown only, after the last actor. Finish owns its original template.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearCache() {
            foreach (var mesh in Meshes) if (mesh) Object.Destroy(mesh);
            Array.Clear(Meshes,0,Meshes.Length);
            foreach (var enamel in Materials) enamel.Release();
            Array.Clear(Materials,0,Materials.Length);
        }

        internal static (int mesh,int side,int house) Select(Hand h, Ship ship) {
            int id = h.id & 63, cut = (id+(id>>3)) & 3;
            int side = ((id^(id>>1)^(id>>3)^(id>>5)) & 1) == 1 ? -1 : 1;
            int faction = ship != null && ship.id == h.ship ? ship.Faction() : h.ship;
            int house = h.rebel ? Houses.Length-1 : (int)(Math.Abs((long)(faction == 0 ? 1 : faction)-1)%(Houses.Length-1));
            return (h.rank*32+cut*8+(id&7),side,house);
        }

        // Point samples in one row. Albedo and self-light share UVs and stay in one opaque submesh.
        internal static Color32[] Palette(int house, bool glow) {
            var pixels = new Color32[32];
            void Paint(int i,int rgb,double gain=1) {
                pixels[i] = new Color32((byte)((rgb>>16)*gain),(byte)(((rgb>>8)&255)*gain),(byte)((rgb&255)*gain),255);
            }
            for (int i=0;i<Metals.Length;i++) Paint(i,glow ? Light[i] : Metals[i]);
            if (house>=4) Paint(0,Fields[(house>>2)-1],glow ? .65 : 1);
            Paint(8,Houses[house],glow ? .82 : 1);
            // Mutineers fly a broken red/ivory chevron, not another orange house.
            Paint(9,house==Houses.Length-1 ? Metals[6] : Houses[house]);
            for (int i=0;i<Silks.Length;i++) {
                Paint(16+i,Silks[i],glow ? .79 : 1);
                Paint(24+i,Silks[i],glow ? .48 : .75);
            }
            return pixels;
        }

        static void Row(int house,bool glow,out Texture2D map) {
            map = new Texture2D(32,1,TextureFormat.RGBA32,false,false);
            map.name="Signal enamel"; map.filterMode=FilterMode.Point; map.wrapMode=TextureWrapMode.Clamp;
            map.SetPixels32(Palette(house,glow)); map.Apply(false,true);
        }

        // Keep explicit ownership of the two rows: the clone may be unloaded first.
        struct Enamel {
            Material mat;
            Texture2D paint,glow;

            internal Material Get(int house) {
                if (mat && paint && glow) return mat;
                try {
                    // LitEmissive is retained by RenderAssets. Never modify a shared Finish.
                    if (!mat) mat = new Material(Finish.Get("",Color.white,.37f,.59f,Color.white));
                    mat.name="Signal enamel";
                    if (!paint) Row(house,false,out paint);
                    if (!glow) Row(house,true,out glow);
                    mat.SetTexture("_BaseColorMap",paint);
                    mat.SetTexture("_EmissiveColorMap",glow);
                    HDMaterial.SetEmissiveColor(mat,Color.white*1.45f);
                    HDMaterial.ValidateMaterial(mat);
                    return mat;
                } catch { Release(); this=default; throw; }
            }

            internal void Release() {
                if (mat) Object.Destroy(mat);
                if (paint) Object.Destroy(paint);
                if (glow) Object.Destroy(glow);
            }
        }

        internal sealed class Pattern {
            internal readonly List<Vector3> Points = new(448);
            internal readonly List<Vector2> UV = new(448);
            internal readonly List<int> Triangles = new(720);
            internal void Add(short[] faces,int side,int ink) {
                int i=0;
                while (i<faces.Length) {
                    int swatch=faces[i++], count=faces[i++], start=Points.Count;
                    var uv=new Vector2((swatch+(swatch>=16 ? ink : 0)+.5f)/32,.5f);
                    for (int j=0;j<count;j++) {
                        Points.Add(new Vector3(side*faces[i++]*.001f,faces[i++]*.001f,faces[i++]*.001f));
                        UV.Add(uv);
                    }
                    for (int j=1;j<count-1;j++) {
                        Triangles.Add(start); Triangles.Add(start+j+(side<0 ? 1 : 0)); Triangles.Add(start+j+(side<0 ? 0 : 1));
                    }
                }
            }
            internal Mesh Upload() {
                var m = new Mesh();
                try {
                    m.name="Boarding jack"; m.indexFormat=IndexFormat.UInt16;
                    m.SetVertices(Points); m.SetUVs(0,UV); m.SetTriangles(Triangles,0);
                    m.RecalculateNormals(); m.UploadMeshData(true);
                    return m;
                } catch { Object.Destroy(m); throw; }
            }
        }

        internal static Pattern Cut((int mesh,int side,int house) style) {
            int ink=style.mesh&7, rank=style.mesh/32, cut=(style.mesh>>3)&3;
            var m=new Pattern();
            for (int side=-1;side<=1;side+=2) {
                m.Add(Shell,side,ink); m.Add(Braid[rank],side,ink);
            }
            m.Add(Clasp,1,ink); m.Add(Drape,1,ink); m.Add(Tails[cut],1,ink);
            return m;
        }

        // Face records: [swatch, vertex count, x,y,z ...] in millimetres.
        // BEGIN pattern.py
        static readonly int[] Metals = {
            0x10213C, 0x060C20, 0x4C6583, 0xFFB74F, 0xA8D1E5, 0xA35022, 0xFFF9DA, 0xFFE191,
        };
        static readonly int[] Light = {
            0x050A19, 0x030517, 0x122844, 0x75400F, 0x274765, 0x301119, 0xFFF4CF, 0xB57D30,
        };
        static readonly int[] Houses = {
            0x009E91, 0xDC280C, 0x8232DC, 0xCC9416, 0x3FAC16, 0x1454D7, 0xDB2283, 0x3699D0, 0xDB4618, 0x5C49CC, 0x9AB212, 0xD2D8E8, 0xE0061F,
        };
        static readonly int[] Fields = {
            0x601132, 0x0A5041, 0x300611,
        };
        static readonly int[] Silks = {
            0xE4143B, 0xE6A006, 0x2366F0, 0x77C20A, 0x8D2FE7, 0xEE4907, 0x00B594, 0xE016AA,
        };
        static readonly short[] Shell = {
            1, 8, 214, 1411, -76, 271, 1397, -139, 364, 1374, -118, 409, 1364, -44, 391, 1368, 65, 326, 1384, 115, 244, 1404, 117, 212, 1412, 60,
            8, 4, 214, 1411, -76, 212, 1412, 60, 210, 1434, 65, 212, 1433, -82,
            8, 4, 212, 1412, 60, 244, 1404, 117, 245, 1425, 126, 210, 1434, 65,
            8, 4, 244, 1404, 117, 326, 1384, 115, 333, 1404, 124, 245, 1425, 126,
            8, 4, 326, 1384, 115, 391, 1368, 65, 402, 1387, 70, 333, 1404, 124,
            8, 4, 391, 1368, 65, 409, 1364, -44, 422, 1382, -47, 402, 1387, 70,
            8, 4, 409, 1364, -44, 364, 1374, -118, 374, 1394, -127, 422, 1382, -47,
            8, 4, 364, 1374, -118, 271, 1397, -139, 274, 1418, -149, 374, 1394, -127,
            8, 4, 271, 1397, -139, 214, 1411, -76, 212, 1433, -82, 274, 1418, -149,
            5, 4, 212, 1433, -82, 210, 1434, 65, 224, 1446, 58, 226, 1445, -73,
            3, 4, 210, 1434, 65, 245, 1425, 126, 255, 1438, 112, 224, 1446, 58,
            7, 4, 245, 1425, 126, 333, 1404, 124, 334, 1419, 110, 255, 1438, 112,
            3, 4, 333, 1404, 124, 402, 1387, 70, 395, 1404, 62, 334, 1419, 110,
            5, 4, 402, 1387, 70, 422, 1382, -47, 413, 1400, -42, 395, 1404, 62,
            3, 4, 422, 1382, -47, 374, 1394, -127, 370, 1410, -113, 413, 1400, -42,
            7, 4, 374, 1394, -127, 274, 1418, -149, 281, 1432, -133, 370, 1410, -113,
            3, 4, 274, 1418, -149, 212, 1433, -82, 226, 1445, -73, 281, 1432, -133,
            0, 8, 224, 1446, 58, 255, 1438, 112, 334, 1419, 110, 395, 1404, 62, 413, 1400, -42, 370, 1410, -113, 281, 1432, -133, 226, 1445, -73,
            7, 4, 283, 1436, 86, 298, 1432, 102, 320, 1426, 86, 298, 1432, 70,
            1, 4, 295, 1435, 86, 301, 1433, 92, 309, 1431, 86, 301, 1433, 80,
            7, 4, 283, 1436, -96, 298, 1432, -80, 320, 1426, -96, 298, 1432, -112,
            1, 4, 295, 1435, -96, 301, 1433, -90, 309, 1431, -96, 301, 1433, -102,
        };
        static readonly short[] Single = {
            4, 4, 270, 1437, 69, 336, 1420, 69, 369, 1413, -3, 302, 1429, -3,
            9, 4, 274, 1438, 69, 336, 1423, 69, 368, 1415, -3, 306, 1430, -3,
            4, 4, 302, 1429, -3, 369, 1413, -3, 336, 1420, -75, 270, 1437, -75,
            8, 4, 306, 1430, -3, 368, 1415, -3, 336, 1423, -75, 274, 1438, -75,
        };
        static readonly short[] Double = {
            3, 4, 259, 1439, 69, 298, 1430, 69, 330, 1422, -3, 291, 1432, -3,
            9, 4, 262, 1441, 69, 297, 1432, 69, 329, 1424, -3, 294, 1433, -3,
            3, 4, 291, 1432, -3, 330, 1422, -3, 298, 1430, -75, 259, 1439, -75,
            8, 4, 294, 1433, -3, 329, 1424, -3, 297, 1432, -75, 262, 1441, -75,
            3, 4, 313, 1426, 64, 352, 1417, 64, 384, 1409, -3, 345, 1418, -3,
            9, 4, 317, 1427, 64, 352, 1419, 64, 384, 1411, -3, 349, 1420, -3,
            3, 4, 345, 1418, -3, 384, 1409, -3, 352, 1417, -70, 313, 1426, -70,
            8, 4, 349, 1420, -3, 384, 1411, -3, 352, 1419, -70, 317, 1427, -70,
            3, 3, 399, 1393, -15, 382, 1397, 46, 426, 1411, 6,
            5, 3, 382, 1397, 46, 416, 1385, 34, 426, 1411, 6,
            7, 3, 416, 1385, 34, 471, 1409, -34, 426, 1411, 6,
            3, 3, 471, 1409, -34, 399, 1393, -15, 426, 1411, 6,
            5, 4, 399, 1393, -15, 471, 1409, -34, 416, 1385, 34, 382, 1397, 46,
        };
        static readonly short[] Triple = {
            3, 4, 251, 1441, 69, 278, 1435, 69, 310, 1427, -3, 283, 1434, -3,
            9, 4, 254, 1443, 69, 278, 1437, 69, 310, 1429, -3, 286, 1435, -3,
            3, 4, 283, 1434, -3, 310, 1427, -3, 278, 1435, -75, 251, 1441, -75,
            8, 4, 286, 1435, -3, 310, 1429, -3, 278, 1437, -75, 254, 1443, -75,
            3, 4, 295, 1431, 64, 322, 1424, 64, 354, 1416, -3, 327, 1423, -3,
            9, 4, 298, 1432, 64, 321, 1426, 64, 353, 1418, -3, 330, 1424, -3,
            3, 4, 327, 1423, -3, 354, 1416, -3, 322, 1424, -70, 295, 1431, -70,
            8, 4, 330, 1424, -3, 353, 1418, -3, 321, 1426, -70, 298, 1432, -70,
            3, 4, 338, 1420, 59, 366, 1413, 59, 398, 1405, -3, 370, 1412, -3,
            9, 4, 342, 1421, 59, 365, 1415, 59, 397, 1408, -3, 374, 1413, -3,
            3, 4, 370, 1412, -3, 398, 1405, -3, 366, 1413, -65, 338, 1420, -65,
            8, 4, 374, 1413, -3, 397, 1408, -3, 365, 1415, -65, 342, 1421, -65,
            3, 3, 399, 1393, -15, 382, 1397, 46, 426, 1411, 6,
            5, 3, 382, 1397, 46, 416, 1385, 34, 426, 1411, 6,
            7, 3, 416, 1385, 34, 483, 1406, -34, 426, 1411, 6,
            3, 3, 483, 1406, -34, 399, 1393, -15, 426, 1411, 6,
            5, 4, 399, 1393, -15, 483, 1406, -34, 416, 1385, 34, 382, 1397, 46,
            3, 3, 399, 1393, -79, 382, 1397, -18, 426, 1411, -58,
            5, 3, 382, 1397, -18, 416, 1385, -30, 426, 1411, -58,
            7, 3, 416, 1385, -30, 483, 1406, -98, 426, 1411, -58,
            3, 3, 483, 1406, -98, 399, 1393, -79, 426, 1411, -58,
            5, 4, 399, 1393, -79, 483, 1406, -98, 416, 1385, -30, 382, 1397, -18,
        };
        static readonly short[] Clasp = {
            24, 3, 272, 1433, 108, 289, 1387, 139, 304, 1449, 117,
            16, 3, 289, 1387, 139, 336, 1418, 109, 304, 1449, 117,
            16, 3, 336, 1418, 109, 300, 1429, 68, 304, 1449, 117,
            16, 3, 300, 1429, 68, 272, 1433, 108, 304, 1449, 117,
            5, 4, 300, 1429, 68, 336, 1418, 109, 289, 1387, 139, 272, 1433, 108,
        };
        static readonly short[] Drape = {
            24, 4, 266, 1387, -90, 322, 1399, -90, 348, 1379, -168, 274, 1364, -168,
            24, 4, 266, 1387, -90, 274, 1364, -168, 348, 1379, -168, 322, 1399, -90,
            16, 4, 322, 1399, -90, 370, 1376, -90, 410, 1345, -168, 348, 1379, -168,
            16, 4, 322, 1399, -90, 348, 1379, -168, 410, 1345, -168, 370, 1376, -90,
            5, 4, 274, 1364, -168, 348, 1379, -168, 358, 1372, -192, 279, 1357, -192,
            5, 4, 274, 1364, -168, 279, 1357, -192, 358, 1372, -192, 348, 1379, -168,
            7, 4, 348, 1379, -168, 410, 1345, -168, 424, 1336, -192, 358, 1372, -192,
            7, 4, 348, 1379, -168, 358, 1372, -192, 424, 1336, -192, 410, 1345, -168,
            24, 4, 279, 1357, -192, 358, 1372, -192, 399, 1344, -310, 299, 1323, -310,
            24, 4, 279, 1357, -192, 299, 1323, -310, 399, 1344, -310, 358, 1372, -192,
            16, 4, 358, 1372, -192, 424, 1336, -192, 481, 1292, -310, 399, 1344, -310,
            16, 4, 358, 1372, -192, 399, 1344, -310, 481, 1292, -310, 424, 1336, -192,
            1, 4, 381, 1362, -256, 318, 1348, -256, 356, 1361, -240, 362, 1375, -202,
            1, 4, 381, 1362, -256, 399, 1350, -305, 367, 1354, -272, 318, 1348, -256,
            7, 3, 373, 1372, -229, 392, 1359, -283, 362, 1361, -256,
            1, 4, 381, 1362, -256, 362, 1375, -202, 392, 1356, -240, 433, 1331, -256,
            1, 4, 381, 1362, -256, 433, 1331, -256, 403, 1348, -272, 399, 1350, -305,
            7, 3, 373, 1372, -229, 399, 1356, -256, 392, 1359, -283,
        };
        static readonly short[] Fork = {
            24, 4, 299, 1323, -310, 399, 1344, -310, 418, 1306, -382, 335, 1251, -509,
            24, 4, 299, 1323, -310, 335, 1251, -509, 418, 1306, -382, 399, 1344, -310,
            16, 4, 399, 1344, -310, 481, 1292, -310, 515, 1257, -492, 418, 1306, -382,
            16, 4, 399, 1344, -310, 418, 1306, -382, 515, 1257, -492, 481, 1292, -310,
        };
        static readonly short[] Lance = {
            24, 4, 299, 1323, -310, 399, 1344, -310, 491, 1267, -534, 358, 1272, -412,
            24, 4, 299, 1323, -310, 358, 1272, -412, 491, 1267, -534, 399, 1344, -310,
            16, 4, 399, 1344, -310, 481, 1292, -310, 502, 1286, -374, 491, 1267, -534,
            16, 4, 399, 1344, -310, 491, 1267, -534, 502, 1286, -374, 481, 1292, -310,
        };
        static readonly short[] Broad = {
            24, 4, 299, 1323, -310, 399, 1344, -310, 403, 1286, -436, 302, 1248, -401,
            24, 4, 299, 1323, -310, 302, 1248, -401, 403, 1286, -436, 399, 1344, -310,
            16, 4, 399, 1344, -310, 481, 1292, -310, 498, 1283, -383, 403, 1286, -436,
            16, 4, 399, 1344, -310, 403, 1286, -436, 498, 1283, -383, 481, 1292, -310,
            4, 4, 302, 1248, -401, 403, 1286, -436, 400, 1281, -456, 306, 1238, -423,
            4, 4, 302, 1248, -401, 306, 1238, -423, 400, 1281, -456, 403, 1286, -436,
            7, 4, 403, 1286, -436, 498, 1283, -383, 500, 1277, -401, 400, 1281, -456,
            7, 4, 403, 1286, -436, 400, 1281, -456, 500, 1277, -401, 498, 1283, -383,
        };
        static readonly short[] Quill = {
            24, 4, 299, 1323, -310, 399, 1344, -310, 419, 1318, -393, 379, 1301, -382,
            24, 4, 299, 1323, -310, 379, 1301, -382, 419, 1318, -393, 399, 1344, -310,
            24, 4, 379, 1301, -382, 419, 1318, -393, 416, 1278, -486, 330, 1282, -459,
            24, 4, 379, 1301, -382, 330, 1282, -459, 416, 1278, -486, 419, 1318, -393,
            16, 4, 399, 1344, -310, 481, 1292, -310, 518, 1268, -417, 446, 1304, -363,
            16, 4, 399, 1344, -310, 446, 1304, -363, 518, 1268, -417, 481, 1292, -310,
            16, 3, 399, 1344, -310, 446, 1304, -363, 419, 1318, -393,
            16, 3, 399, 1344, -310, 419, 1318, -393, 446, 1304, -363,
            16, 3, 419, 1318, -393, 482, 1270, -447, 416, 1278, -486,
            16, 3, 419, 1318, -393, 416, 1278, -486, 482, 1270, -447,
        };
        // END pattern.py
        static readonly short[][] Braid = { Single,Double,Triple };
        static readonly short[][] Tails = { Fork,Lance,Broad,Quill };
    }
}
