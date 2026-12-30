import * as T from 'three';

export const EARTH_RADIUS=965,CLOUD_RADIUS=EARTH_RADIUS+8,HAZE_RADIUS=EARTH_RADIUS+27,MOON_RADIUS=227;

// The atlas wraps at the dateline, not across the poles. SphereGeometry's U
// already runs west to east; no second mirror for the scene's X conversion.
export function globeMaps(tex){
 for(const map of [tex.Earth,tex.Night,tex.Clouds,tex.Moon]){
  map.wrapS=T.RepeatWrapping;map.wrapT=T.ClampToEdgeWrapping;map.needsUpdate=true;
 }
 return tex;
}

// Keep Flight's original XYZ attitude. GlobePose.cs reflects it into simulation space.
export function poseGlobes({earth,clouds,moon},frame){
 const t=frame/30;
 earth.rotation.set(.21,t*.002+1.65,-.51,'XYZ');
 clouds.rotation.set(.21,t*.006+1.65,-.51,'XYZ');
 moon.rotation.set(0,t*.013,0,'XYZ');
}

// Same near-plane allowance as GlobePose.cs. Both functions mutate and return eye.
const eyeRadius=HAZE_RADIUS+.5,eyeRadiusSq=eyeRadius*eyeRadius;

// Intersect the requested boom before smoothing; keep the user's zoom intact.
export function clampEye(at,eye){
 if(eye.lengthSq()>=eyeRadiusSq)return eye;
 const c=at.lengthSq()-eyeRadiusSq;
 if(c<=0)return clearEye(eye);
 const delta=eye.sub(at),b=-at.dot(delta);
 const t=c/(b+Math.sqrt(Math.max(0,b*b-c*delta.lengthSq())));
 return delta.multiplyScalar(t).add(at);
}

// After smoothing, prevent a fast orbit's chord from dipping inside the shell.
export function clearEye(eye){
 const r2=eye.lengthSq();
 if(r2>=eyeRadiusSq)return eye;
 return r2>0?eye.multiplyScalar(eyeRadius/Math.sqrt(r2)):eye.set(0,eyeRadius,0);
}
