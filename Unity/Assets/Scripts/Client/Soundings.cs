using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solar {
    public sealed class Soundings : IDisposable {
        // A filter acts on every source on its GameObject. Isolate the pooled voices
        // so an incoming round cannot change another gun's pan, pitch or colour.
        sealed class Voice {
            public readonly AudioSource source;
            readonly AudioLowPassFilter tone;
            public double start,end;
            public float volume,weight;
            public Voice(Transform parent,AudioClip loop=null){
                var node=new GameObject(loop==null?"Hull transient":loop.name);
                node.transform.SetParent(parent,false);
                source=node.AddComponent<AudioSource>();
                source.playOnAwake=false;source.spatialBlend=0;source.dopplerLevel=0;
                source.loop=loop!=null;source.clip=loop;
                tone=node.AddComponent<AudioLowPassFilter>();tone.lowpassResonanceQ=1;
            }
            public void Follow(float gain,float pitch,float cutoff,float dt){
                source.volume=Mathf.Lerp(source.volume,gain,1-Mathf.Exp(-dt/.055f));
                source.pitch=Mathf.Lerp(source.pitch,pitch,1-Mathf.Exp(-dt/.1f));
                tone.cutoffFrequency=Mathf.Lerp(tone.cutoffFrequency,cutoff,1-Mathf.Exp(-dt/.07f));
            }
            public void Stop(){source.Stop();end=0;}
            public bool Active(double now)=>now<end||source.isPlaying;
            public void Play(AudioClip clip,float gain,float pan,float pitch,float cutoff,float trim=1){
                start=AudioSettings.dspTime;end=start+clip.length/pitch;volume=gain;
                source.clip=clip;source.volume=gain*trim;source.panStereo=pan;source.pitch=pitch;
                tone.cutoffFrequency=cutoff;source.Play();
            }
        }
        readonly Dictionary<string,AudioClip> cache=new Dictionary<string, AudioClip>();
        readonly GameObject bus;
        readonly Voice wind,drive,alert;
        readonly Voice[] channels=new Voice[8];
        int last,frame=-1;
        bool running;
        int danger,lastBell,due;
        public Soundings(Transform parent){
            bus=new GameObject("Ship radio • Foley");bus.transform.SetParent(parent,false);
            for(int i=0;i<channels.Length;i++)channels[i]=new Voice(bus.transform);
            wind=new Voice(bus.transform,Clip("wind"));drive=new Voice(bus.transform,Clip("engine"));
            alert=new Voice(bus.transform);
        }
        AudioClip Clip(string name){if(!cache.TryGetValue(name,out var clip))cache[name]=clip=Resources.Load<AudioClip>("Foley/"+name);return clip;}
        public void Start(){
            Stop();running=true;wind.source.volume=drive.source.volume=0;
            wind.source.Play();drive.source.Play();
        }
        public void Click()=>Play("click",.28f);
        void StopEffects(){alert.Stop();foreach(var c in channels)c.Stop();}
        public void Stop(){running=false;frame=-1;wind.source.Stop();drive.source.Stop();StopEffects();}
        void Play(string name,float gain,float pan=0,float pitch=1,float cutoff=18000){
            const float clusterTime=.075f;
            var clip=Clip(name);if(clip==null)return;
            double now=AudioSettings.dspTime;
            Voice free=null,weakest=null,cluster=null;
            float weight=gain,total=gain;
            foreach(var c in channels){
                if(!c.Active(now)){free=c;continue;}
                float age=(float)(now-c.start);
                if(age<clusterTime&&c.source.clip==clip&&Math.Sign(c.source.panStereo)==Math.Sign(pan)){
                    if(c.volume*1.2f>=gain)return;
                    if(cluster==null||cluster.volume>c.volume)cluster=c;
                }
                c.weight=c.volume*Orbit.Clamp(1.3f-4*age,.2f,1);
                if(weakest==null||weakest.weight>c.weight)weakest=c;
                weight+=c.weight;total+=c.source.volume;
            }
            if(free==null){
                // Spend a nearly finished tail first. Otherwise upgrade the same-side
                // cluster instead of cutting an unrelated sound mid-strike.
                free=cluster!=null&&weakest.end-now>clusterTime?cluster:weakest;
                if(free.weight>=gain)return;
                weight-=free.weight;total-=free.source.volume;
                free.Stop();
            }
            // The bank peaks below .67. A unity sum leaves room for both beds
            // and the alarm even on coincident, hard-panned volleys.
            float trim=1;
            if(total>1){
                trim=Math.Min(1,1/weight);
                foreach(var c in channels)if(c.Active(now))c.source.volume=Math.Min(c.source.volume,c.weight*trim);
            }
            free.Play(clip,gain,pan,pitch,cutoff,trim);
        }

        static int Danger(World w,Hand h,Ship hull){
            if(h.hp<=0||hull.docked||hull.Lost())return 0;
            if(h.Outside())return h.tank<=3?3:h.tank<=7?2:0;
            if(hull.pressure<=12||hull.air<=10)return 3;
            if(hull.pressure<=28||hull.air<=20)return 2;
            return w.Leaks(hull)>0?1:0;
        }
        void Bell(int level){
            // The bank already contains a double warning. Share the lockout with world alerts.
            if(frame-lastBell<36)return;
            alert.Play(Clip("alarm"),.05f+level*.035f,0,.8f+level*.1f,18000);
            lastBell=frame;due=frame+(level==3?72:level==2?126:210);
        }

        // Sail exposure, drive coupling, transient gain and cutoff in a full atmosphere.
        static (float sail,float drive,float level,float hz) RoomMix(Room room)=>room switch {
            Room.Cabin      => (.30f,.54f,.74f,1850),
            Room.Helm       => (.82f,.88f,.96f,7200),
            Room.Deck       => (.50f,.42f,.80f,3800),
            Room.Gun        => (.50f,.58f,1,9600),
            Room.Lookout    => (.95f,.65f,.95f,10500),
            Room.Market     => (0,0,.48f,1400),
            Room.Boarding   => (.38f,.38f,.76f,3400),
            _               => (.18f,.50f,.64f,2250)
        };
        public void Draw(World w,Hand h){
            if(!running)return;
            var hull=w.Find(World.On(h));if(hull==null)return;
            var room=RoomMix(h.room);
            float air=h.Outside()?1:Mathf.Clamp01(hull.pressure/50),cutoff=620+(room.hz-620)*air;
            float speed=Mathf.Clamp01(hull.v.Length()/54),thrust=Mathf.Clamp01(Math.Abs(hull.throttle));
            float bed=hull.docked||hull.Lost()?0:.18f+.82f*air;
            wind.Follow(bed*room.sail*(.02f+.115f*speed),.9f+.22f*speed,cutoff,Time.unscaledDeltaTime);
            drive.Follow(hull.mode==Mode.Sailing?bed*room.drive*(.028f+.12f*thrust):0,
                         .76f+.32f*thrust+.17f*speed,cutoff,Time.unscaledDeltaTime);

            // A late join, world restart or long gap carries a rolling history, not live shots.
            int newest=w.events.Count==0?0:w.events[w.events.Count-1].id;
            bool reset=frame<0||w.frame<frame||w.frame-frame>30||newest<last;
            frame=w.frame;
            int level=Danger(w,h,hull);
            if(reset){StopEffects();last=newest;danger=level;due=frame+18;lastBell=-36;return;}
            if(level>danger)due=frame;
            danger=level;
            if(level>0&&frame>=due)Bell(level);
            if(newest==last)return;
            var ear=h.room==Room.Market?hull.p:w.Position(h);
            var right=hull.Right();
            foreach(var e in w.events){
                if(e.id<=last)continue;
                last=e.id;if(w.frame-e.frame>12)continue;
                switch(e.kind){
                    case "click":case "buy":case "ore":case "patch":case "seal":case "dock":case "hurt":case "alarm":
                        if(e.ship!=hull.id&&e.ship!=h.ship)continue;
                        if(e.kind=="alarm")Bell(2);else Play(e.kind,.46f);
                        continue;
                    case "cannon":case "missile":case "laser":case "bullet":case "impact":
                    case "tear":case "explosion":case "breach":case "cutlass":case "flare":
                        break;
                    default:continue;
                }
                var d=e.at-ear;float dist=d.Length();if(dist>=550)continue;
                float side=V.Dot(d,right)/Math.Max(2,dist*.8f);
                float range=1/(1+dist/95),strength=e.kind=="impact"?.64f:.54f;
                float gain=strength*room.level*(.46f+.54f*air)*range*Mathf.Clamp01((550-dist)/140);
                Play(e.kind,gain,.8f*Orbit.Clamp(side,-1,1),.96f+e.id%9*.01f,620+(cutoff-620)*range*range);
            }
        }
        public void Dispose(){if(bus!=null)UnityEngine.Object.Destroy(bus);}
    }
}
