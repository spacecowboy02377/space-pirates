// Recorder substitutes components, not the stage or the shared warning logic. Real HDRP is compiled first.
using System;
using System.Linq;
using Solar;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static Contract;

namespace UnityEngine.Rendering.HighDefinition {
    public enum HDLightTypeAndShape { Point }
    public enum LightUnit { Candela }
    public static class RecorderLightFactory {
        public static HDAdditionalLightData AddHDLight(this GameObject go,HDLightTypeAndShape type){
            Require(type==HDLightTypeAndShape.Point,"wrong light shape");
            return go.AddComponent<HDAdditionalLightData>();
        }
    }
    public sealed class HDAdditionalLightData : Component {
        public bool shadows=true,temperature=true;
        public float radius,candela,volumetricDimmer=1;
        public Color tint;
        public int writes;
        public void EnableColorTemperature(bool value){Check();temperature=value;}
        public void SetRange(float value){Check();radius=value;}
        public void SetIntensity(float value,LightUnit unit){Check();Require(unit==LightUnit.Candela,"expected cd");candela=value;writes++;}
        public void SetColor(Color value){Check();tint=value;writes++;}
        public void EnableShadows(bool value){Check();shadows=value;}
    }
}

static partial class Contract {
    static void CabinTest(Flight f,int index){
        Battle.Begin(f,index,true);var session=f.Session;var w=session.State;var ship=session.Vessel;ship.hold=true;
        var all=Ledger.Live.OfType<HDAdditionalLightData>().ToArray();
        var bank=all.Where(b=>b.name.StartsWith("Damage control / bay ",StringComparison.Ordinal)).ToArray();
        var rails=all.Where(b=>b.name=="Rail lamp").ToArray();
        Require(bank.Length==4,"missing four pooled HDRP cabin sources");
        var glass=Compartment.Deck().Where(p=>p.tag=="lantern").ToList();
        Require(all.Length==14&&rails.Length==10&&glass.Count==10,"ten deck lanterns do not light their rail");
        Color warm=new Color32(255,202,138,255);
        foreach(var source in rails){
            var p=source.transform.localPosition;
            Require(glass.RemoveAll(g=>p.x==g.x&&p.y==g.y&&p.z==g.z)==1,"rail source outside its glass");
            Require(source.transform.parent.name=="Weather deck / rigging"&&!source.gameObject.activeInHierarchy,"rail lights escaped deck");
            Require(!source.shadows&&!source.temperature&&source.radius==8.4f&&source.volumetricDimmer==0,"wrong rail light budget");
            Require(source.tint==warm&&Math.Abs(source.candela/72000-16f/3.1f)<.0001f,"wrong rail light ratio or spectrum");
        }
        var initial=rails.Sum(p=>p.writes);
        void CheckBank(int affected,int channel){
            var view=f.Panel.View();
            f.Stage.Draw(w,session.Self,view,World.Dt,false,false,index%3);Ledger.Flush();
            Require(all.Length==Ledger.Live.OfType<HDAdditionalLightData>().Count()&&all.All(b=>b&&!b.pending),"pooled lights replaced");
            Require(rails.All(b=>!b.gameObject.activeInHierarchy)&&initial==rails.Sum(p=>p.writes),"deck lights active indoors or rewritten");
            var byBay=bank.OrderBy(b=>b.transform.localPosition.z).ToArray();
            for(int i=0;i<4;i++){
                var light=byBay[i];var item=view.lamps[i];var position=light.transform.localPosition;
                Require(light.gameObject.activeInHierarchy&&!light.shadows&&!light.temperature&&light.radius==10&&light.volumetricDimmer==0,"unexpected light budget");
                Require(position.x==item.x&&position.y==item.y&&position.z==item.z,"wrong local rail or bay");
                int tint=i==affected?channel:0xffc382;
                Color expected=new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,255);
                Require(light.tint==expected&&Math.Abs(light.candela/72000-item.power/3.1f)<.0001f,"wrong light ratio or spectrum");
            }
            int ops=bank.Sum(x=>x.writes);f.Stage.Draw(w,session.Self,f.Panel.View(),World.Dt,false,false,index%3);
            Require(ops==bank.Sum(x=>x.writes),"stationary source uploaded twice");
        }
        f.Press("cabin");Require(session.Self.room==Room.Cabin,"native cabin");CheckBank(-1,0);
        var hole=w.Hit(ship,Area.Hull,8,0,new V(-4.4f,0,2));CheckBank(2,0xff3b24);
        Require(w.Patch(session.Self,hole.id),"native seal");
        for(int i=0;i<90;i++)session.Tick();CheckBank(2,0x42ddff);
        f.Press("deck");Battle.Draw(f);Require(bank.All(b=>!b.gameObject.activeInHierarchy),"cabin lights reached open deck");
        Require(session.Self.room==Room.Deck&&rails.All(p=>p.gameObject.activeInHierarchy),"rail sources missing on EVA");
        f.Press("cabin");CheckBank(2,0x42ddff);
        for(int i=0;i<450;i++)session.Tick();CheckBank(-1,0);
        f.EndGame();Ledger.Flush();Require(all.All(x=>x.dead),"lamp not retired at end of voyage");
    }
}
