using System;
using System.Collections.Generic;
using System.Linq;
namespace Solar {
    [Serializable] public sealed class Fitting {
        public string tag,surface,hex;
        public float x,y,z,w,h,d,yaw,bank,glow;
        public bool pipe;
    }
    public static class Compartment {
        // Both clients merge by this exact key. Stable groups also keep Flight's export contiguous.
        static List<Fitting> Batched(List<Fitting> parts) => parts
            .GroupBy(p => (p.surface, p.hex, p.glow)).SelectMany(group => group).ToList();

        // Use the same sRGB/finish/emission triple on every occurrence of a material.
        readonly struct Tint {
            public readonly string surface, hex;
            public readonly float glow;
            public Tint(string surface, string hex, float glow = 0) {
                this.surface = surface; this.hex = hex; this.glow = glow;
            }
        }
        static readonly Tint Iron = new Tint("metal", "25384B", .085f);
        static readonly Tint Steel = new Tint("metal", "81A6AD", .123f);
        static readonly Tint Brass = new Tint("gold", "F3B15C", .162f);
        static readonly Tint Oak = new Tint("wood", "A5663F", .028f);
        static readonly Tint Hemp = new Tint("cloth", "E9BB76", .125f);
        static readonly Tint Gas = new Tint("glass", "48DDF9", 1.16f);
        static readonly Tint Fire = new Tint("glass", "FFAC43", 1.31f);

        // Heights are measured above the walking surface, including on the exposed deck.
        sealed class Rig {
            readonly List<Fitting> parts;
            readonly float floor;
            public Rig(List<Fitting> parts, float floor) { this.parts = parts; this.floor = floor; }

            public void Fit(string tag, Tint tint, float x, float y, float z, float w, float h, float d,
                            float yaw = 0, float bank = 0, bool tube = false) {
                parts.Add(new Fitting {tag=tag, surface=tint.surface, hex=tint.hex, glow=tint.glow,
                    x=x, y=y+floor, z=z, w=w, h=h, d=d, yaw=yaw, bank=bank, pipe=tube});
            }
            public void Drum(string tag, Tint tint, float x, float y, float z, float diameter, float length,
                             float bank = 0, float yaw = 0) =>
                Fit(tag, tint, x,y,z, diameter,length,diameter, yaw,bank,true);

            // A square spar along the segment. Local Y is banked down first, then yawed;
            // Flight mirrors X and both rotations. Save capped cylinders for broad silhouettes.
            public void Link(string tag, Tint tint, float gauge, float x, float y, float z, float u, float v, float w) {
                float dx=u-x, dy=v-y, dz=w-z, span=MathF.Sqrt(dx*dx+dz*dz);
                float yaw=MathF.Atan2(-dz,dx)*180/MathF.PI, bank=-MathF.Atan2(span,dy)*180/MathF.PI;
                Fit(tag,tint,(x+u)*.5f,(y+v)*.5f,(z+w)*.5f,gauge,MathF.Sqrt(span*span+dy*dy)+gauge*.28f,gauge,yaw,bank);
            }
        }

        static void Compass(Rig r) {
            // The ship mesh already has a raised grille aft of centre. Seat the star just above
            // its bars and below the dynamic breach ring. The long pairs indicate the cardinals.
            r.Drum("airlock", Iron, 0,.044f,0, 2.74f,.066f);
            r.Drum("hatch lip", Brass, 0,.078f,0, 2.58f,.018f);
            r.Drum("iris", Iron, 0,.087f,0, 2.34f,.012f);
            for (int i=0; i<32; i++) {
                float a=i*11.25f, rad=a*MathF.PI/180, x=MathF.Sin(rad), z=MathF.Cos(rad);
                if (i%4 != 0) {
                    r.Fit("index", i%2==0 ? Steel : Iron, x*1.229f,.089f,z*1.229f, .038f,.012f,.088f,a);
                    continue;
                }
                bool major = i%8 == 0;
                r.Fit("hatch dog", Steel, x*1.227f,.092f,z*1.227f, .28f,.027f,.266f,a);
                r.Fit("lock light", Gas, x*1.227f,.108f,z*1.227f, .172f,.012f,.101f,a);
                float spoke = major ? 1.07f : .73f;
                for (int side=-1; side<=1; side+=2) {
                    r.Fit("rose spoke", Brass, x*spoke*.54f+side*z*.078f,.098f,z*spoke*.54f-side*x*.078f,
                          side>0 ? .114f : .058f, .012f,spoke*.95f,a-side*(major ? 9 : 13));
                }
                if (major) r.Fit("compass point", Fire, x*.832f,.104f,z*.832f, .072f,.012f,.324f,a);
            }
            r.Drum("iris boss", Brass, 0,.102f,0,.53f,.012f);
            r.Drum("airlock signal", Gas, 0,.111f,0,.31f,.011f);
            for (int s=-1; s<=1; s+=2) {
                r.Fit("companion rail", Brass, s*.678f,.076f,-1.82f, .075f,.028f,1.02f);
                for (int k=0; k<2; k++) r.Fit("descent", Gas, s*.213f,.087f,-1.67f-k*.348f, .48f,.018f,.084f,-s*27);
            }
        }

        static void Companionway(Rig r) {
            r.Fit("grille", Iron, 0,.015f,0, 1.96f,.03f,3.16f);
            for (int side=-1; side<=1; side+=2) {
                r.Fit("ladder rail", Brass, side*.64f,.047f,0, .122f,.077f,2.91f);
                r.Fit("handhold", Steel, side*.825f,.041f,0, .19f,.052f,2.99f);
                r.Fit("threshold", Brass, 0,.05f,side*1.486f, 1.94f,.05f,.089f);
                for (int j=-1; j<=1; j++) {
                    r.Fit("latch", Brass, side*.816f,.074f,j*.95f,.236f,.042f,.245f);
                    r.Fit("lock light", Gas, side*.816f,.1f,j*.95f,.11f,.02f,.142f);
                }
                for (int k=0; k<2; k++) r.Fit("ascent", Gas,side*.249f,.059f,1.13f-k*.289f,.53f,.038f,.086f,side*25);
            }
            for (int k=0; k<6; k++) {
                float z=-1.2f+.337f*k;
                r.Fit("ladder rung", Steel, 0,.056f,z, 1.22f,.058f,.165f);
                r.Fit("tread", Brass, 0,.089f,z-.052f, 1.12f,.014f,.049f);
            }
        }

        // The navigation envelope tapers ahead of the foremast. Keep the raised rail outside
        // that line and inside even the Silk Knife's narrow gunwale. Nothing crosses overhead.
        public static List<Fitting> Deck() {
            var parts = new List<Fitting>();
            var r = new Rig(parts,2);
            Compass(r);
            Bridle(r);
            Azimuth(r);
            for (int s=-1; s<=1; s+=2) {
                Sheer(r,s);
                Socket(r,s*2.61f,-6.36f);
                Socket(r,s*2.61f,5.86f);
                Cargo(r,s,3.62f, s>0 ? 4.15f : -4.42f, .23f);
                Cargo(r,s,3.62f, s>0 ? -1.76f : 1.24f, .23f);
                Belay(r,s,s>0 ? -4.48f : 4.13f);
                Windlass(r,s*1.73f);
            }
            // WalkUp landings, not the elevated observation positions.
            Watch(r,0,14,1);
            Watch(r,0,-8.55f,2);
            Watch(r,3.01f,0,3);
            Watch(r,0,-6.52f,4);
            return Batched(parts);
        }

        // The actual stern watch sits in the gallery, behind its walk-up pad.
        // A flush pelorus frames the officer without suggesting another hatch.
        static void Azimuth(Rig r) {
            const float aft=-14, radius=1.79f;
            for (int i=0; i<16; i++) {
                float a=i*22.5f, b=a*MathF.PI/180, x=MathF.Sin(b), z=MathF.Cos(b);
                r.Fit("azimuth rim", Brass,x*radius,.024f,aft+z*radius,.685f,.03f,.084f,a);
                if (i%2!=0) continue;
                bool main=i%4==0;
                r.Fit("bearing index", main ? Gas : Fire,x*1.48f,.028f,aft+z*1.48f,
                      main ? .116f : .09f,.025f, main ? .43f : .20f,a);
                if (main) r.Fit("cardinal", Brass,x*2.07f,.028f,aft+z*2.07f,.26f,.028f,.26f,a+45);
            }
            for (int s=-1; s<=1; s+=2) {
                r.Fit("chart rebate", Iron,s*2.694f,.034f,aft,.219f,.05f,7.87f);
                r.Fit("chart rule", Brass,s*2.694f,.065f,aft,.069f,.019f,7.76f);
                for (int end=-1; end<=1; end+=2) {
                    r.Fit("rule stud", Brass,s*2.694f,.065f,aft+end*3.78f,.23f,.047f,.23f,45);
                    r.Fit("sight slit", Gas,s*2.694f,.083f,aft+end*2.48f,.073f,.013f,1.63f);
                    r.Fit("sweep", Brass,s*.491f,.027f,aft+end*3.08f,1.068f,.026f,.097f,19*s*end);
                }
            }
        }

        static void Sheer(Rig r, int s) {
            float Rail(float z) => s*(3.62f - MathF.Max(0,z-7)*.161f);
            for (int k=0; k<12; k++) {
                float z=-8+k*2, x=Rail(z), turn=k<8 ? 0 : -s*9.15f;
                r.Fit("waterway", Iron,x,.048f,z, .37f,.094f,2.01f,turn);
                if (k<8) r.Fit("steam line", Brass,x,.122f,z, .11f,.097f,2.03f);
                else for (int j=-1; j<=1; j+=2)
                    r.Fit("steam line", Brass,Rail(z+j*.5f),.122f,z+j*.5f, .11f,.097f,.994f,turn);
                r.Fit("coupling", Steel,Rail(z-.96f),.137f,z-.96f, .213f,.141f,.174f,turn);
                r.Fit("running light", Gas,x-s*.134f,.102f,z, .043f,.02f,k%2==0 ? .47f : 1.21f,turn);
                // Dark welt under the brass keeps the inlay distinct on the lightest deck timber.
                float lane=s*(k>=10 ? 1.162f : 1.4f);
                r.Fit("welt", Iron,lane,.01f,z, .126f,.014f,1.982f);
                r.Fit("inlay", Brass,lane,.021f,z, .048f,.012f,1.827f);
                r.Fit("fleuron", Brass,lane,.028f,z-.93f, .127f,.015f,.127f,45);
            }
            for (int k=0; k<5; k++) {
                float z=k==1 ? -3.042f : -7.64f+5.07f*k, x=Rail(z);
                r.Fit("lamp stand", Steel,x,.33f,z,.296f,.53f,.35f);
                Lamp(r,x,.58f,z);
            }
            // Leading marks, not a stripe through the airlock or the watch stations.
            for (int i=0; i<4; i++) {
                float z=i==0 ? -3.77f : 2.85f+(i-1)*3.81f;
                r.Fit("course", Brass,s*.257f,.026f,z,.554f,.023f,.1f,31*s);
                r.Fit("feather", Fire,s*.156f,.033f,z-.149f,.277f,.018f,.051f,31*s);
            }
        }

        // Brass binnacle lantern, bright glass between ribs, pyramidal stepped rain cap.
        static void Lamp(Rig r, float x, float y, float z) {
            r.Fit("lamp foot", Brass,x,y,z,.376f,.092f,.38f);
            r.Fit("lantern", Fire,x,y+.227f,z,.306f,.375f,.309f);
            for (int a=-1; a<=1; a+=2) for (int b=-1; b<=1; b+=2)
                r.Fit("cage", Iron,x+a*.153f,y+.22f,z+b*.154f,.041f,.399f,.047f);
            r.Fit("lamp hood", Brass,x,y+.434f,z,.37f,.073f,.376f);
            r.Fit("lamp crown", Iron,x,y+.5f,z,.234f,.078f,.24f);
            r.Fit("finial", Brass,x,y+.566f,z,.108f,.072f,.11f,45);
        }

        static void Socket(Rig r, float x, float z) {
            r.Drum("socket", Iron,x,.027f,z,1.123f,.05f);
            r.Drum("guide", Gas,x,.058f,z,.805f,.021f);
            r.Drum("insert", Steel,x,.075f,z,.664f,.023f);
            for (int k=0; k<3; k++) {
                float a=k*120, b=a*MathF.PI/180;
                r.Fit("socket jaw", Brass,x+.435f*MathF.Sin(b),.073f,z+.435f*MathF.Cos(b),.236f,.076f,.192f,a);
            }
            for (int k=-1; k<=1; k++) r.Fit("socket key", Iron,x+.118f*k,.095f,z,.061f,.022f,.271f);
        }

        static void Watch(Rig r, float x, float z, int n) {
            // Bow disk sits on top of the grille moulded into the hull mesh.
            r.Drum("lookout pedestal", Iron,x,.048f,z,1.177f,.055f);
            r.Drum("rangefinder", Fire,x,.078f,z,.872f,.015f);
            r.Drum("repeater", Iron,x,.089f,z,.709f,.017f);
            // The ship's wheel masks the stern repeater. Put its two strokes on the forward
            // edge of the very same landing instead of moving the pad or raising it underfoot.
            bool stern = n==2;
            if (stern) r.Fit("nameplate", Iron,x,.093f,z+.395f,.336f,.015f,.362f);
            for (int k=0; k<n; k++) r.Fit("station id", Fire,x+(k-(n-1)*.5f)*.129f,.109f,
                z+(stern ? .395f : 0),.067f,.017f,stern ? .281f : .332f);
            for (int s=-1; s<=1; s+=2) {
                r.Fit("bezel", Brass,x+.498f*s,.086f,z,.083f,.026f,.403f);
                if (!stern) r.Fit("bearing", Brass,x+.121f*s,.084f,z+.487f,.24f,.023f,.064f,28*s);
            }
        }

        static void Cargo(Rig r, int s, float offset, float z, float foot) {
            float x=s*offset, y=foot+.3f;
            r.Fit("dunnage", Oak,x,foot,z,.5f,.123f,1.75f);
            r.Fit("canvas roll", Steel,x,y,z,.41f,.467f,1.54f);
            for (int a=-1; a<=1; a+=2) {
                r.Fit("end block", Oak,x,y,z+a*.78f,.447f,.499f,.087f);
                r.Fit("band", Iron,x,y,z+a*.53f,.436f,.5f,.089f);
                r.Fit("buckle", Brass,x,y+.259f,z+a*.53f,.15f,.044f,.121f);
                for (int i=-1; i<=1; i++) {
                    float mid=z+.47f*i, start=mid-a*.235f, end=mid+a*.235f;
                    // The same diagonal continues over the top and down the inboard face.
                    r.Link("cargo net", Hemp,.036f, x+s*.22f,y+.251f,start, x-s*.22f,y+.251f,end);
                    r.Link("cargo net", Hemp,.036f, x-s*.22f,y+.251f,end, x-s*.22f,foot+.054f,start);
                }
            }
        }

        static void Belay(Rig r, int s, float z) {
            float x=s*3.62f;
            r.Fit("cleat bed", Oak,x,.236f,z,.39f,.132f,1.02f);
            for (int e=-1; e<=1; e+=2) {
                r.Fit("cleat post", Brass,x,.466f,z+e*.228f,.2f,.44f,.14f);
                r.Fit("horn", Steel,x,.669f,z+e*.228f,.24f,.11f,.43f);
                r.Link("cleat hitch", Hemp,.069f,x-e*.132f,.57f,z-.293f,x+e*.132f,.478f,z+.293f);
                r.Link("cleat hitch", Hemp,.069f,x-.132f,.478f,z+e*.293f,x+.132f,.57f,z+e*.293f);
            }
            // A laid spiral, rather than stacked opaque cylinders. Its last turn leads to the horns.
            float cx=2.662f*s, px=cx-s*.167f, pz=z;
            for (int i=1; i<=30; i++) {
                float a=MathF.PI-i*MathF.PI/6, radius=.167f+i*.0091f;
                float qx=cx+s*radius*MathF.Cos(a), qz=z+radius*MathF.Sin(a);
                r.Link("hawser", Hemp,.079f,px,.056f,pz,qx,.056f,qz);
                px=qx; pz=qz;
            }
            r.Link("fall", Hemp,.064f,px,.048f,pz,x-s*.198f,.048f,z-.55f);
            r.Link("fall", Hemp,.064f,x-s*.198f,.048f,z-.55f,x-s*.132f,.54f,z-.293f);
        }

        static void Bridle(Rig r) {
            // Stow the tow eye flat below the prow ornament, beyond the forward walk clamp.
            r.Fit("pawl", Iron,0,.106f,17.664f,.507f,.198f,.443f,45);
            r.Fit("tow eye", Brass,0,.234f,17.664f,.327f,.096f,.327f,45);
            r.Fit("pin", Steel,0,.291f,17.664f,.169f,.05f,.169f,45);
            for (int s=-1; s<=1; s+=2) {
                float x=s*1.419f;
                r.Fit("hawse bed", Oak,x,.096f,16.16f,.502f,.18f,.87f);
                r.Fit("bitt", Iron,x,.334f,16.16f,.222f,.524f,.273f);
                r.Fit("fairlead", Brass,x,.59f,16.16f,.373f,.113f,.41f);
                r.Fit("turn", Hemp,x,.442f,16.16f,.28f,.088f,.318f);
                r.Link("towline", Hemp,.084f,x,.434f,16.286f,s*.91f,.135f,16.772f);
                r.Link("towline", Hemp,.084f,s*.91f,.135f,16.772f,s*.077f,.145f,17.627f);
            }
        }

        static void Windlass(Rig r, float x) {
            const float z=-9.99f;
            r.Drum("base", Iron,x,.09f,z,1.38f,.17f);
            r.Drum("windlass", Brass,x,.49f,z,.966f,.79f);
            for (int k=0; k<3; k++) r.Drum("coil", Hemp,x,.334f+k*.17f,z,1.067f,.148f);
            r.Drum("capstan", Iron,x,.91f,z,1.18f,.14f);
            for (int k=0; k<3; k++) r.Fit("ratchet", Oak,x,.989f,z,1.397f,.085f,.111f,k*60);
            r.Drum("capstan light", Gas,x,1.038f,z,.535f,.039f);
            r.Drum("capstan cap", Brass,x,1.065f,z,.388f,.043f);
        }

        public static List<Fitting> Drone(){
            const string black="101725",alloy="697583",copper="D58735",arc="79FFF4",lens="FA9C2D";
            var parts=new List<Fitting>();
            void Part(string tag,string surface,string colour,float x,float y,float z,float w,float h,float d,float angle=0,float glow=0,bool round=false){
                parts.Add(new Fitting{tag=tag,surface=surface,hex=colour,x=x,y=y,z=z,w=w,h=h,d=d,pipe=round,yaw=angle,glow=glow});
            }
            Part("core","metal",black,0,.35f,0,.86f,.49f,.86f,0,0,true);
            Part("armour","gold",copper,0,.51f,0,.93f,.19f,.93f,0,0,true);
            Part("reactor","glass",arc,0,.37f,0,.94f,.064f,.94f,0,2.3f,true);
            Part("optic","metal",black,0,.655f,0,.65f,.15f,.65f,0,0,true);
            Part("sensor","glass",arc,0,.741f,0,.421f,.09f,.421f,0,3.25f,true);
            for(int i=0;i<3;i++){
                float a=i*MathF.PI*2/3f,dx=MathF.Sin(a),dz=MathF.Cos(a),turn=120*i;
                Part("boom","metal",alloy,dx*.61f,.29f,dz*.61f,.213f,.23f,.72f,turn);
                Part("conduit","gold",copper,dx*.59f,.419f,dz*.59f,.13f,.105f,.58f,turn);
                Part("pivot","metal",black,dx*.88f,.39f,dz*.88f,.38f,.31f,.38f,0,0,true);
                Part("head","gold",copper,dx*.88f,.54f,dz*.88f,.26f,.085f,.26f,0,0,true);
                Part("indicator","glass",lens,dx*.88f,.594f,dz*.88f,.138f,.061f,.138f,0,1.7f,true);
                Part("foot","metal",alloy,dx*.94f,.137f,dz*.94f,.21f,.239f,.21f,0,0,true);
                Part("injector","glass",arc,dx*.94f,.041f,dz*.94f,.308f,.078f,.308f,0,2.4f,true);
            }
            return Batched(parts);
        }
        static readonly Tint Teak = new Tint("wood", "8A5035", .032f);
        static readonly Tint Walnut = new Tint("wood", "75432F", .035f);
        static readonly Tint Sea = new Tint("glass", "146189", .687f);
        static readonly Tint Port = new Tint("glass", "FF563A", 1.28f);
        static readonly Tint Starboard = new Tint("glass", "09CB76", 1.08f);

        static void Battery(Rig r, int s, int index) {
            float z=10-index*6, x=s*2.78f;
            Tint colour = s>0 ? Starboard : Port;
            // Pad centres predate the seat offsets. Keep the numbers under the gunner's feet,
            // but repeat the side colour on the barrel where it survives an occupied station.
            r.Fit("station pad", Iron,x,.024f,z,1.36f,.044f,1.9f);
            r.Fit("tread plate", Steel,s*3.084f,.055f,z,.422f,.034f,1.65f);
            for (int edge=-1; edge<=1; edge+=2) {
                r.Fit("boundary", Brass,x,.059f,z+edge*.886f,1.344f,.026f,.085f);
                r.Fit("pad corner", colour,2.176f*s,.073f,z+edge*.712f,.063f,.033f,.29f);
                r.Fit("loading chevron", Brass,s*3.06f,.089f,z+edge*.174f,.087f,.024f,.409f,edge*s*-35);
                // Cheek timbers cradle the barrel, with a pair of hydraulic buffers and hemp stops.
                float side=z+edge*.422f;
                r.Fit("skid", Iron,4.04f*s,.132f,side,1.244f,.251f,.261f);
                r.Fit("carriage", Oak,4.087f*s,.436f,side,1.132f,.448f,.215f,0,s*9);
                r.Fit("recoil rod", Steel,4.038f*s,.706f,side,1.097f,.131f,.15f);
                r.Fit("piston", Brass,4.295f*s,.732f,side,.573f,.183f,.211f);
                r.Fit("retainer", Brass,3.561f*s,.746f,side,.18f,.217f,.215f);
                r.Link("breeching rope", Hemp,.068f, 3.534f*s,.921f,z+edge*.196f, 3.644f*s,.573f,z+edge*.594f);
                r.Link("breeching rope", Hemp,.068f, 3.644f*s,.573f,z+edge*.594f, 4.531f*s,.678f,z+edge*.74f);
            }
            r.Fit("axle", Steel,4.018f*s,.875f,z,.212f,.225f,1.09f);
            r.Drum("battery", Iron,4.105f*s,1.043f,z,.552f,1.285f,90);
            for (int j=0; j<3; j++) r.Drum("barrel band", Brass,(3.63f+j*.433f)*s,1.043f,z,.633f-j*.026f,.091f,90);
            r.Drum("breech", Steel,3.522f*s,1.043f,z,.596f,.167f,90);
            r.Drum("sight", colour,3.802f*s,1.043f,z,.571f,.106f,90);
            r.Fit("fire slit", Gas,3.426f*s,1.041f,z,.047f,.09f,.32f);
            // Wooden rammer and fibre wad on the aft side, off the coloured station plate.
            r.Fit("tool rest", Iron,4.126f*s,.235f,z-.968f,1.06f,.44f,.282f);
            r.Fit("rammer", Oak,4.045f*s,.491f,z-.968f,1.109f,.108f,.088f);
            r.Fit("sponge", Hemp,3.599f*s,.499f,z-.968f,.242f,.174f,.193f);
            r.Fit("ferrule", Brass,3.74f*s,.501f,z-.968f,.068f,.165f,.177f);
            for (int id=0; id<=index; id++)
                r.Fit("battery stripes",colour,s*2.53f,.066f,z+(id-index*.5f)*.225f,.54f,.03f,.102f);
        }

        static void GunnerStores(Rig r, int s, float z) {
            // Stagger loaded cases and the armourer's bench, so each crossing has its own landmark.
            float x=s*4.175f;
            r.Fit("rack bed", Oak,x,.186f,z,.576f,.336f,1.546f);
            r.Fit("rack rail", Brass,x-s*.286f,.364f,z,.075f,.138f,1.59f);
            for (int i=-1; i<=1; i++) {
                float axis=z+i*.45f;
                r.Drum("charge", Iron,x,.581f,axis,.369f,.51f);
                r.Drum("crimp", Brass,x,.777f,axis,.392f,.094f);
                r.Fit("fuse", i==0 ? Steel : Fire,x,.851f,axis,.133f,.055f,.059f);
            }
            float bench=-x;
            r.Fit("toolchest", Teak,bench,.247f,z,.636f,.488f,1.603f);
            r.Fit("leather mat", Iron,bench,.516f,z,.659f,.062f,1.634f);
            for (int e=-1; e<=1; e+=2) {
                r.Fit("strap", Brass,bench,.305f,z+e*.645f,.676f,.534f,.096f);
                r.Fit("jaw", Steel,bench+e*.092f,.599f,z+.413f,.183f,.064f,.076f,-e*41);
            }
            r.Fit("spanner", Steel,bench,.593f,z+.106f,.566f,.062f,.101f,90);
            r.Fit("grip", Oak,bench,.608f,z-.344f,.11f,.101f,.355f);
            r.Fit("latch", Brass,bench+s*.334f,.326f,z,.082f,.144f,.163f);
        }

        public static List<Fitting> Layout() {
            var parts = new List<Fitting>();
            var r = new Rig(parts,0);
            Floorboards(r);
            Companionway(r);
            GunnerStores(r,-1,7);
            GunnerStores(r,1,-5);
            for (int s=-1; s<=1; s+=2) {
                Gallery(r,s);
                for (int k=0; k<4; k++) Battery(r,s,k);
                Oxygen(r,s,-13.92f);
                Oxygen(r,s,1.36f);
                Oxygen(r,s,13.27f);
                PressureDoor(r,s);
            }
            return Batched(parts);
        }

        static void Floorboards(Rig r) {
            // Break the scarf joints at different distances and trim both ends to the transom.
            r.Fit("caulking", Iron,0,-.16f,0,9.96f,.11f,34.68f);
            for (int i=0; i<20; i++) {
                float x=-4.75f+i*.5f, tail=-17.36f;
                for (int j=0; tail<17.36f; j++) {
                    float length=j==0 ? 2.65f+(i*7%9)*.46f : 6.37f;
                    float end=MathF.Min(17.36f,tail+length);
                    if (end>16.74f) end=17.36f;
                    Tint wood=(i+2*j)%5==0 ? Oak : (i+j)%3==0 ? Teak : Walnut;
                    r.Fit("plank", wood,x,-.057f,(tail+end)*.5f,.489f,.114f,end-tail-.021f);
                    tail=end;
                }
            }
            for (int s=-1; s<=1; s+=2) {
                float x=1.49f*s;
                r.Fit("king plank", Iron,x,.011f,0,.131f,.02f,32.44f);
                r.Fit("inlay", Brass,x,.024f,0,.047f,.012f,32.38f);
                for (int k=-5; k<=5; k++) {
                    float z=k*3+1;
                    r.Fit("key", Brass,x,.038f,z,.199f,.022f,.199f,45);
                    r.Fit("key centre", Iron,x,.051f,z,.105f,.014f,.105f,45);
                    if (k%2==0 && k!=0) {
                        for (int t=-1; t<=1; t+=2)
                            r.Fit("turnout", Brass,s*1.706f,.041f,z+t*.31f,.391f,.024f,.053f,-t*s*31);
                        r.Fit("pilot", Fire,1.828f*s,.047f,z,.062f,.033f,.277f);
                    }
                }
            }
        }

        static void Gallery(Rig r, int s) {
            float x=s*4.965f;
            r.Fit("bulkhead", Iron,x,1.668f,0,.394f,3.45f,34.51f);
            r.Fit("wainscot", Oak,s*4.74f,.582f,0,.162f,1.166f,33.74f);
            r.Fit("sill", Brass,s*4.611f,1.158f,0,.148f,.102f,33.55f);
            r.Fit("footlight", Gas,s*4.593f,.141f,0,.095f,.063f,33.33f);
            r.Fit("cap rail", Oak,s*4.91f,3.412f,0,.566f,.16f,34.58f);
            r.Fit("rail edge", Brass,s*4.662f,3.478f,0,.085f,.08f,34.47f);
            // Exposed feed and return, high enough to leave the windows unobstructed.
            r.Drum("supply", Brass,s*4.486f,3.217f,0,.157f,33.24f,90,90);
            r.Drum("return", Steel,s*4.528f,3.006f,0,.111f,33.14f,90,90);
            for (int k=-5; k<=5; k++) {
                float z=k*3-.5f;
                r.Fit("rib", Steel,4.62f*s,1.667f,z,.316f,3.344f,.216f,0,4*s);
                r.Fit("shoe", Iron,4.56f*s,.354f,z,.41f,.68f,.39f);
                r.Fit("knee", Oak,4.438f*s,2.988f,z,.24f,.983f,.3f,0,s*27);
                r.Fit("union", Iron,4.49f*s,3.13f,z,.292f,.439f,.268f);
                r.Fit("tie", Brass,4.467f*s,2.426f,z,.345f,.139f,.331f);
                if (k%2!=0) {
                    r.Fit("bracket", Brass,4.31f*s,2.153f,z,.521f,.081f,.178f);
                    Lamp(r,s*4.132f,2.213f,z);
                }
                // Banks of reserve air occupy every third or fourth light bay.
                if (k==-5 || k==0 || k==4 || k==5) continue;
                float port=z+1.5f;
                r.Fit("casement", Brass,4.736f*s,2.186f,port,1.51f,.158f,2.211f,0,90,true);
                r.Fit("porthole", Sea,4.631f*s,2.186f,port,1.316f,.091f,1.991f,0,90,true);
                r.Fit("horizon", Gas,4.576f*s,2.291f,port,.031f,.039f,1.92f);
                for (int e=-1; e<=1; e+=2)
                    r.Fit("mullion", Iron,4.556f*s,2.186f,port+e*.448f,.101f,1.235f,.091f);
            }
        }

        static void Oxygen(Rig r, int s, float z) {
            // Keep the area at Z=0 open for a patched hull. The clear gauge face inclines up
            // towards the walk camera, fed from the two cylinders rather than a floating LED.
            float x=4.182f*s;
            r.Fit("saddle", Iron,4.355f*s,.142f,z,.938f,.276f,1.589f);
            r.Fit("headboard", Teak,4.576f*s,1.256f,z,.166f,2.22f,1.536f);
            r.Drum("manifold", Brass,x,2.016f,z,.129f,1.493f,90,90);
            r.Link("riser", Brass,.124f, x,2.016f,z, x,2.673f,z);
            r.Link("swan neck", Brass,.124f, x,2.673f,z, s*4.489f,3.232f,z);
            for (int j=-1; j<=1; j+=2) {
                float axis=z+j*.356f;
                r.Drum("pressure bottle", Steel,x,.99f,axis,.528f,1.492f);
                for (int k=-1; k<=1; k+=2) r.Drum("pressure band", Brass,x,.99f+k*.579f,axis,.562f,.107f);
                r.Drum("shoulder", Iron,x,1.783f,axis,.397f,.121f);
                r.Fit("valve", Brass,x,1.933f,axis,.15f,.206f,.171f);
                r.Fit("sight tube", Iron,x-s*.249f,.991f,axis,.078f,1.042f,.133f);
                r.Fit("level glass", Gas,x-s*.291f,1+(j>0?.072f:-.045f),axis,.035f,j>0?.772f:.56f,.066f);
                r.Fit("stopcock", Brass,x-s*.116f,2.102f,axis,.294f,.064f,.223f,29*j);
            }
            r.Drum("gauge bezel", Iron,4.033f*s,2.322f,z,.579f,.296f,60*s);
            r.Drum("gauge", Fire,3.893f*s,2.403f,z,.442f,.048f,60*s);
            r.Fit("needle", Iron,3.849f*s,2.463f,z-.047f,.214f,.036f,.05f,s*28,60*s);
            r.Fit("vent", Iron,3.153f*s,.026f,z,1.16f,.047f,1.629f);
            for (int k=-3; k<=3; k++)
                r.Fit("louvre", Steel,3.153f*s,.061f,z+k*.204f,.926f,.055f,.117f,0,3*s);
        }

        static void PressureDoor(Rig r, int s) {
            // Recessed pressure door, not another use point. Match the spoke motif of the hatch.
            r.Fit("endwall", Teak,0,1.778f,s*17.269f,10.086f,3.634f,.277f);
            r.Fit("hatch", Iron,0,1.624f,s*17.035f,3.53f,3.24f,.318f);
            r.Fit("lintel", Brass,0,3.177f,s*16.824f,3.508f,.147f,.252f);
            r.Fit("header", Oak,0,3.606f,s*17.215f,10.241f,.188f,.424f);
            for (int w=-1; w<=1; w+=2) {
                r.Fit("door", Steel,w*.717f,1.467f,s*16.817f,1.35f,2.864f,.156f);
                r.Fit("seal", Brass,w*1.487f,1.521f,s*16.677f,.094f,3.024f,.25f);
                r.Fit("jamb", Iron,w*1.73f,1.547f,s*16.718f,.278f,3.084f,.448f);
                r.Fit("brace", Oak,w*3.212f,1.658f,s*16.966f,.23f,3.592f,.471f,0,-w*16);
                r.Fit("shut line", Iron,w*.696f,2.541f,s*16.721f,1.039f,.34f,.075f);
                r.Fit("port", Sea,w*.696f,2.541f,s*16.669f,.957f,.247f,.066f);
                for (int h=-1; h<=1; h+=2)
                    r.Fit("gusset", Brass,w*1.036f,1.456f+h*.975f,s*16.668f,.89f,.103f,.117f,0,-w*h*37);
                r.Fit("buttress", Steel,w*2.236f,1.283f,s*16.975f,.663f,2.537f,.375f);
                r.Fit("switch plate", Iron,w*2.236f,1.208f,s*16.704f,.524f,1.16f,.194f);
                for (int i=0; i<3; i++) r.Fit("indicator", i==0 ? Fire : Gas,w*2.236f,.955f+.234f*i,s*16.581f,.302f,.075f,.085f);
                Lamp(r,w*2.236f,2.553f,s*16.825f);
            }
            r.Drum("locking wheel", Brass,0,1.496f,s*16.636f,1.377f,.183f,90,90);
            r.Drum("lock plate", Iron,0,1.496f,s*16.513f,1.138f,.093f,90,90);
            for (int spoke=0; spoke<4; spoke++)
                r.Fit("wheel spoke", Brass,0,1.496f,s*16.439f,1.33f,.081f,.069f,0,spoke*45);
            r.Drum("wheel boss", Steel,0,1.496f,s*16.37f,.479f,.119f,90,90);
            r.Drum("wheel pin", Brass,0,1.496f,s*16.296f,.226f,.063f,90,90);
        }
    }
}
