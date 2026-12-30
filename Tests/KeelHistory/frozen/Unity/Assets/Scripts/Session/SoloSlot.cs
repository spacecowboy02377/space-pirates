using System;
using System.IO;
#if UNITY_5_3_OR_NEWER
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;
#else
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
#endif
namespace Solar {
    // One writer per design, independent of the renderer or save location.
    sealed class SoloSlot : IDisposable {
        readonly int design;
        readonly string path;
        readonly FileStream lease;
        string baseline;
        Ledger banked;
        bool closed;
        public SoloSlot(string saves,int design){
            this.design=design;
            path=Path.Combine(saves,$"Captain-{design:00}.json");
            // A transaction alone cannot stop another tab from loading a stale balance.
            // The OS holds this lease across awaits and releases it even on a player crash.
            try{
                Directory.CreateDirectory(saves);
                lease=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,
                    FileShare.None,1,FileOptions.DeleteOnClose);
            }catch(IOException e)when((e.HResult&0xffff) is 32 or 33){
                throw new InvalidOperationException($"Solo design {design:00} is already in use. Leave the other voyage or choose another ship.");
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){
                throw new InvalidOperationException($"Cannot open the solo save for design {design:00}. Check the Saves folder permissions.");
            }
        }
        public void Dispose(){closed=true;lease.Dispose();}

        // Codec fills missing fields with zero; don't mistake partial JSON for a valid old save.
#if !UNITY_5_3_OR_NEWER
        static readonly string[] Required={"credits","kit","blade","gun","design","plates","rig","level","contract","crawl"};
#endif
        static bool Tier(int n)=>n is >=0 and <=3;
        bool Valid(string text){
            var e=Codec.Read<Ledger>(text);
            if(e==null||e.design!=design||e.credits is <0 or >10000000||!Tier(e.contract)||
               !Tier(e.kit)||!Tier(e.blade)||!Tier(e.gun)||!Tier(e.plates)||!Tier(e.rig)||!Tier(e.level))return false;
#if UNITY_5_3_OR_NEWER
            string canonical=Codec.Print(e);
            if(text==canonical)return true;
            // A full, reformatted ledger can have an older valid .bak. Never
            // mistake field order, whitespace or extensions for lost progress.
            try{
                var record=Fields(text);
                var names=new System.Collections.Generic.HashSet<XName>();
                foreach(var field in record.Elements())if(!names.Add(field.Name))return false;
                foreach(var field in Fields(canonical).Elements())
                    if(!XNode.DeepEquals(field,record.Element(field.Name)))return false;
                return true;
            }catch(XmlException){return false;}
#else
            var fields=new HashSet<string>(StringComparer.Ordinal);
            foreach(var property in Codec.Read<JsonElement>(text).EnumerateObject())
                if(!fields.Add(property.Name))return false;
            return Required.All(fields.Contains);
#endif
        }
#if UNITY_5_3_OR_NEWER
        static XElement Fields(string json){
            using var reader=JsonReaderWriterFactory.CreateJsonReader(System.Text.Encoding.UTF8.GetBytes(json),
                new XmlDictionaryReaderQuotas{MaxDepth=16,MaxStringContentLength=1024*1024});
            return XElement.Load(reader);
        }
#endif
        static bool Missing(string file){
            // File.Exists also returns false on access errors. Only genuine absence is a new game.
            try{File.GetAttributes(file);return false;}
            catch(FileNotFoundException){return true;}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
        }
        bool Inspect(out string payload,out bool recovered)=>
            VoyageFile.TryRead(path,Valid,out payload,out recovered)||(Missing(path)&&Missing(path+".bak"));
        public Ledger Load(bool fresh,out bool recovered,Func<string> oldPrefs=null){
            if(closed)throw new ObjectDisposedException(nameof(SoloSlot));
            if(!Inspect(out baseline,out recovered))
                throw new InvalidOperationException($"Cannot recover the solo save for design {design:00}. Check {Path.GetFileName(path)} and its .bak before retrying.");
            banked=null;
            // Only an actually absent primary AND backup allow one-time import.
            // Never delete the preference: a failed migration must be reversible.
            if(!fresh&&baseline==null&&oldPrefs!=null){
                var original=oldPrefs();
                if(original!=null){
                    if(!VoyageFile.TryCommit(path,original,Valid))
                        throw new InvalidOperationException($"Cannot import the previous solo save for design {design:00}. Your original preferences were left intact.");
                    baseline=original;
                }
            }
            return fresh||baseline==null?null:Codec.Read<Ledger>(baseline);
        }
        public bool SaveAtPort(Hand h,Ship s){
            if(closed||s==null||h==null||!s.docked||h.ship!=s.id||s.design!=design)return false;
            // The native client checks every frame. Keep unchanged reads free of
            // allocations and disk operations, including while browsing the market.
            var e=banked;
            if(e!=null&&e.credits==h.credits&&e.contract==h.contract&&e.kit==h.kit&&e.blade==h.blade&&e.gun==h.gun&&
               e.plates==s.plates&&e.rig==s.rig&&e.level==s.level&&e.crawl==s.crawl)return true;
            return Commit(Ledger.Capture(h,s));
        }
        public bool Commit(Ledger entry){
            if(closed||entry==null||entry.design!=design)return false;
            string current=Codec.Print(entry);
            // The first dock also seeds a missing backup. Preserve legacy formatting and extra fields
            // rather than rotating away a good fallback for a byte-only difference.
            string payload=banked==null&&baseline!=null&&Codec.Print(Codec.Read<Ledger>(baseline))==current?baseline:current;
            // Even under the lease, a disk fault or a manual restore can change the ledger.
            // A retry may already have published the primary but failed to seed the backup.
            if(!Inspect(out var disk,out _)||(disk!=baseline&&disk!=payload))return false;
            if(!VoyageFile.TryCommit(path,payload,Valid))return false;
            banked=Codec.Read<Ledger>(current);baseline=payload;
            return true;
        }
    }
}