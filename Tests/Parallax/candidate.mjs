// Opt-in A/B control only. Applies to in-memory module text and the temporary
// native-method harness; this module never writes to the game or the stage.
const changes={
 'stage.js':[['const angle=u.bearing>0?1:-1;', 'const angle=goal.clone().applyMatrix4(c.matrixWorldInverse).x>=0?1:-1;']],
 'hud.js':[
  ['if(dist>710&&id!==u.locked&&id!==-1)return;', 'if(dist>600&&id!==u.locked&&id!==-1)return;'],
  [',k=Math.min(.136,74/(Math.hypot(x,y)||1));x*=k;y*=k;',`;
   if(dist>600&&Math.hypot(x,y)<.01){x=0;y=-1;}
   const k=Math.min(dist>600?Infinity:.136,74/(Math.hypot(x,y)||1));x*=k;y*=k;`]
 ],
 'Radar':[[
  'var v=Vector2.ClampMagnitude(new Vector2(V.Dot(d,right),-V.Dot(d,ship.f))*(extent/600),extent-4);',
  `var tangent=new Vector2(V.Dot(d,right),-V.Dot(d,ship.f));
                float length=Sqrt(tangent.x*tangent.x+tangent.y*tangent.y);
                var v=d.Length()>600
                    ? (length<.01f?new Vector2(0,4-extent):tangent*((extent-4)/length))
                    : Vector2.ClampMagnitude(tangent*(extent/600),extent-4);`
 ]],
 'Tag':[['if(loc.z<0){sx=u.bearing<0?45:w-45;', 'if(loc.z<0){sx=loc.x>.5f?45:w-45;']]
};
export function trial(name,text){
 for(const [before,after] of changes[name]){
  if(text.split(before).length!==2)throw Error(`Trial no longer applies to ${name}; rerun the actual suite without --candidate.`);
  text=text.replace(before,after);
 }
 return text;
}
export async function load(url,context,nextLoad){
 const result=await nextLoad(url,context);
 for(const name of ['stage.js','hud.js'])if(url===new URL('../../Playtest/src/'+name,import.meta.url).href){
  return {...result,source:trial(name,Buffer.from(result.source).toString('utf8'))};
 }
 return result;
}
