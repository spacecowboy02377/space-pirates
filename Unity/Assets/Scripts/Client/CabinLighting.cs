using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Solar {
    // StageKit retires each bank with its room. Both follow the occupied ship.
    internal sealed class CabinLighting {
        // Match the point-to-key irradiance ratio at one metre under the fixed daylight exposure.
        const float KeyScale=72000f/3.1f;
        readonly HDAdditionalLightData[] lights=new HDAdditionalLightData[4];
        readonly CabinLamp[] previous=new CabinLamp[4];

        static HDAdditionalLightData Point(GameObject item,float range){
            var lamp=item.AddHDLight(HDLightTypeAndShape.Point);
            lamp.EnableColorTemperature(false);lamp.EnableShadows(false);
            lamp.SetRange(range);lamp.volumetricDimmer=0;
            return lamp;
        }

        public static void Rail(GameObject item){
            var lamp=Point(item,8.4f);
            lamp.SetColor(new Color32(255,202,138,255));
            lamp.SetIntensity(16f*KeyScale,LightUnit.Candela);
        }

        public CabinLighting(StageKit kit,GameObject cabin){
            for(int i=0;i<lights.Length;i++){
                var item=kit.Group("Damage control / bay "+(i+1),cabin.transform);
                lights[i]=Point(item,10);
            }
            cabin.SetActive(false);
        }

        public void Draw(CabinLamp[] bank){
            for(int i=0;i<lights.Length;i++){
                var cue=bank[i];var old=previous[i];var lamp=lights[i];
                if(old.tint!=cue.tint){
                    int tint=cue.tint;
                    lamp.SetColor(new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,255));
                }
                if(old.power!=cue.power)lamp.SetIntensity(cue.power*KeyScale,LightUnit.Candela);
                if(old.x!=cue.x||old.y!=cue.y||old.z!=cue.z)
                    lamp.transform.localPosition=new Vector3(cue.x,cue.y,cue.z);
                previous[i]=cue;
            }
        }
    }
}
