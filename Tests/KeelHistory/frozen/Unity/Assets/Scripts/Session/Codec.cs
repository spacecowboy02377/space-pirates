using System;
using System.Text;
using System.IO;
using System.IO.Compression;
#if !UNITY_5_3_OR_NEWER
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
#endif
namespace Solar {
    [Serializable] public sealed class Passage {
        public string name,resume;
        public bool raid;
        public int design,crew,join,protocol;
        // Stamp only the outgoing copy. A missing field on the wire must decode as zero.
        internal Passage ForHello(){
            var hello=(Passage)MemberwiseClone();
            hello.protocol=Codec.Protocol;
            return hello;
        }
    }
    [Serializable] public sealed class Welcome {public int id,protocol;public string key;}
    [Serializable] public sealed class Ledger {
        public int credits,kit,blade,gun,design,plates,rig,level,contract;
        public bool crawl;
        public static Ledger Capture(Hand h,Ship s)=>new Ledger{credits=h.credits,kit=h.kit,blade=h.blade,gun=h.gun,
            design=s.design,plates=s.plates,rig=s.rig,level=s.level,contract=h.contract,crawl=s.crawl};
        public static void Load(Ledger entry,Hand h,Ship s){
            if(entry==null||h==null||s==null||entry.design!=s.design)return;
            h.credits=(int)Orbit.Clamp(entry.credits,0,10000000);h.kit=Tier(entry.kit);h.blade=Tier(entry.blade);h.gun=Tier(entry.gun);
            h.tank=h.TankSize();h.contract=Tier(entry.contract);s.plates=Tier(entry.plates);s.rig=Tier(entry.rig);s.level=Tier(entry.level);s.crawl=entry.crawl;
        }
        static int Tier(int i)=>Math.Min(3,Math.Max(0,i));
    }
    public static class Codec {
        public const byte Hello=1,Run=2,Accepted=3,Denied=4,Frame=5,Voice=250,Heard=7;
        public const int Protocol=4; // Older hosts ignore station preconditions.
#if UNITY_5_3_OR_NEWER
        public static string Print<T>(T obj)=>UnityEngine.JsonUtility.ToJson(obj);
        public static T Read<T>(string json)=>UnityEngine.JsonUtility.FromJson<T>(json);
#else
        static readonly JsonSerializerOptions Fields=WireFields();
        static JsonSerializerOptions WireFields(){
            // Keep System.Text.Json and Unity's JsonUtility on the same public-field contract.
            var resolver=new DefaultJsonTypeInfoResolver();
            resolver.Modifiers.Add(type=>{
                for(int i=type.Properties.Count-1;i>=0;i--)
                    if(type.Properties[i].AttributeProvider?.IsDefined(typeof(NonSerializedAttribute),false)==true)type.Properties.RemoveAt(i);
            });
            return new JsonSerializerOptions{IncludeFields=true,MaxDepth=16,TypeInfoResolver=resolver};
        }
        public static string Print<T>(T obj)=>JsonSerializer.Serialize(obj,Fields);
        public static T Read<T>(string json)=>JsonSerializer.Deserialize<T>(json,Fields);
#endif
        public static byte[] Pack<T>(byte tag,T obj){
            var content=Print(obj);var bytes=new byte[Encoding.UTF8.GetByteCount(content)+1];bytes[0]=tag;
            Encoding.UTF8.GetBytes(content,0,content.Length,bytes,1);return bytes;
        }
        public static T Unpack<T>(byte[] bytes) where T:class {
            if(bytes.Length<3||bytes.Length>1024||bytes[1]!=123)return null;
            try{return Read<T>(Encoding.UTF8.GetString(bytes,1,bytes.Length-1));}
            catch(ArgumentException){return null;}
#if !UNITY_5_3_OR_NEWER
            catch(JsonException){return null;}
#endif
        }
        public static byte[] Snapshot(World state){
            var bytes=Encoding.UTF8.GetBytes(Print(state));
            using(var buf=new MemoryStream()){
                buf.WriteByte(Frame);
                using(var compressor=new DeflateStream(buf,CompressionLevel.Fastest,true))compressor.Write(bytes,0,bytes.Length);
                return buf.ToArray();
            }
        }
        public static World Decode(byte[] packet){
            if(packet.Length<2||packet.Length>131072||packet[0]!=Frame)return null;
            try{
                using(var source=new MemoryStream(packet,1,packet.Length-1))
                using(var stream=new DeflateStream(source,CompressionMode.Decompress))
                using(var buffer=new MemoryStream()){
                    var block=new byte[8192];int len;
                    while((len=stream.Read(block,0,block.Length))>0){if(buffer.Length+len>1048576)return null;buffer.Write(block,0,len);}
                    return Read<World>(Encoding.UTF8.GetString(buffer.GetBuffer(),0,(int)buffer.Length));
                }
            }catch(InvalidDataException){return null;}catch(ArgumentException){return null;}
#if !UNITY_5_3_OR_NEWER
            catch(JsonException){return null;}
#endif
        }
    }
}
