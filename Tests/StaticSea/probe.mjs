import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {point,v} from '../../Playtest/src/assets.js';
import {rad,angle,readSky,orrery,diskRays,alignmentOracle} from './sky.mjs';
import {altitude,bearing,diff,dist,floorBound,flightView,globes,flightFeatures,unityFeatures,hit,horizon,matrix,
        moonSeen,parity,reflection,shadow,skySeen,unit,view} from './geometry.mjs';
import {evaluateShaders} from './shaders.mjs';
import {sightlines} from './sights.mjs';
import {poleSweep} from './poles.mjs';

const work=process.argv[2],c=JSON.parse(readFileSync(join(work,'config.json')));
const binary=file=>new Float32Array(Uint8Array.from(readFileSync(join(work,file))).buffer);
const b=binary('lap.bin'),orbit=c.orbit,N=orbit.frames;
assert(N>360 && Math.abs(orbit.dt-1/30)<1e-7 && orbit.room===1);
assert.deepEqual(point(v(1,2,3)).toArray(),[-1,2,3]);
const flight=orrery(),{system,shine,haze,globe,tex}=flight,client=flightView(system);
const {rig,fallback,empty}=c;
const sky=readSky(join(work,'cubes/Surface/Sky.hdr')),matchedSky=readSky(join(work,'cubes/Surface/SkyFlight.hdr'));
const disks=diskRays(sky,flight,rig.yaw,matchedSky),lowDisk=diskRays(sky,flight,fallback.yaw).unity;
function rigAxes(data){
  assert.equal(data.lights.length,2);
  const key=data.lights.find(l=>l.sun),fill=data.lights.find(l=>!l.sun);
  assert(key.shadows&&!fill.shadows&&key.intensity>0&&fill.intensity>0);
  assert.equal(key.angularDiameter,.533);assert.equal(key.intensity,72000);
  return {key:unit(v(...key.forward)).negate(),rim:unit(v(...fill.forward)).negate(),haze:unit(v(...data.global)),
          ratio:fill.intensity/key.intensity};
}
const current=rigAxes(rig),legacy=rigAxes(fallback),noCube=rigAxes(empty),keyU=current.key;
const moonRadius=system.moon.scale.x,airRadius=haze.geometry.parameters.radius;
const cameras={};
for(const [name,limits,defaults,near,far] of [
  ['unity',orbit.limits,orbit.defaults,rig.nearClipPlane,rig.farClipPlane],
  ['flight',client.limits,client.defaults,client.camera.near,client.camera.far]]){
  assert(near>0 && far>near);
  cameras[name]={limits,defaults,near,far,floor:floorBound(orbit,limits,airRadius),outerEye:orbit.ceiling+6.1+limits[3]+22+16};
}
const mesh=globes(binary('mesh.bin'),system.earth.geometry);
const names=['earth','clouds','moon'];
const determinants=[parity(mesh.unity.points),parity(mesh.flight.points)];
for(const [i,name] of names.entries()){
  const obj=system[name],body=c.bodies[i];
  assert.equal(obj.geometry,system.earth.geometry);
  assert.equal(obj.material.map,tex[body.name]);
  assert.equal(body.maps._BaseColorMap,'Surface/'+body.name);
  assert.deepEqual(body.scales._BaseColorMap,[1,1]);
  assert.deepEqual(body.scale,obj.scale.toArray());
}
assert.deepEqual(c.bodies[3].scale,[airRadius,airRadius,airRadius]);
assert.equal(c.bodies[0].maps._EmissiveColorMap,'Surface/Night');
assert.equal(system.earth.material.emissiveMap,tex.Night);assert.equal(system.moon.material.bumpMap,tex.Moon);
assert.equal(shine.uniforms.terraDay.value,tex.Earth);assert.equal(shine.uniforms.terraWeather.value,tex.Clouds);
for(const t of Object.values(tex)){
  assert(t.flipY && t.wrapS===T.RepeatWrapping && t.wrapT===T.ClampToEdgeWrapping);
  t.updateMatrix();assert(t.matrix.equals(new T.Matrix3()));
}
assert.deepEqual([system.earth.scale.x,system.clouds.scale.x,moonRadius,airRadius],[orbit.earth,973,227,992]);
assert.equal(c.bodies[1].numbers._AlphaCutoff,.42);
assert.equal(haze.material.blending,T.AdditiveBlending);assert.equal(haze.material.depthWrite,false);
const stats={},events={},samples=[];
let frame=0,theta=0,time=0,bin=0,flightKey,flightRim;
function measure(name,x){
  assert(Number.isFinite(x),name+' at '+frame);
  const m=stats[name]??={first:x,min:x,max:x,minFrame:frame,maxFrame:frame,samples:0};
  if(x<m.min){m.min=x;m.minFrame=frame;}
  if(x>m.max){m.max=x;m.maxFrame=frame;}
  m.last=x;m.samples++;
}
function event(name,active){
  const e=events[name]??={ticks:0,windows:[]};
  if(!active||frame===N-1)return;
  e.ticks++;
  if(e.windows.at(-1)?.endFrame===frame)e.windows.at(-1).endFrame++;
  else e.windows.push({startFrame:frame,endFrame:frame+1});
}
function compareLens(name,u,j){
  measure(name+'EyeDeltaM',u.eye.distanceTo(j.eye));
  measure(name+'BasisDeg',Math.max(angle(u.axis,j.axis),angle(u.side,j.side),angle(u.up,j.up)));
  measure(name+'FovDeltaDeg',Math.abs(u.fov-j.fov));
}
function projection(name,u,j,world){
  const a=u.project(diff(world,u.eye)),d=j.project(diff(world,j.eye)),actual=j.projectWorld(world);
  measure('threeProjectionResidualPx',dist(d,actual));
  measure(name+'DeltaPx',dist(a,actual));
  return [a,actual];
}
const vec=i=>v().fromArray(b,i);
let offset=0;
const take=()=>{const p=vec(offset);offset+=3;return p;};
function readView(){const eye=take(),side=take(),up=take(),axis=take();return view(eye,axis,side,b[offset++],up);}
function checkFloor(name,low,blend,high,zoom,pivot){
  const cam=cameras[name],bound=cam.floor;
  const lowRadius=low.eye.length(),blendRadius=blend.eye.length();
  measure(name+'FloorMinRadiusM',Math.min(lowRadius,blendRadius));
  measure(name+'FloorBoundErrorM',Math.max(Math.abs(lowRadius-bound.safe),Math.abs(low.eye.distanceTo(pivot)-bound.boom)));
  measure(name+'ReversalRadiusM',blendRadius);
  measure(name+'RestoreZoomErrorM',Math.max(Math.abs(high.eye.distanceTo(pivot)-bound.restored),Math.abs(zoom-bound.restored)));
  measure(name+'ReversalTravelM',low.eye.distanceTo(blend.eye));
  event(name+'InsideEarthAtFloorExtreme',lowRadius<orbit.earth);
}
for(frame=0;frame<N;frame++){
  theta=b[offset++]/rad;time=b[offset++];
  const p=take(),f=unit(take()),velocity=take(),moon=take(),target=take(),precision=take(),mount=take(),stageMoon=take();
  const bases=names.map(()=>{const m=matrix(b,offset);offset+=9;return m;});
  const [u,sunU,fu,gunU,lookU,lowU,blendU,highU]=Array.from({length:8},readView);
  const zoomU=b[offset++],commonU=readView(),tallU=readView();
  const up=unit(p),right=unit(v().crossVectors(up,f)),at=p.clone().addScaledVector(up,3.9);
  const s={id:1,design:2,p,f,v:velocity};
  const packet={world:{frame,nodes:[]},ui:{moon,port:v(...orbit.port),locked:99,point:target,aimPoint:precision,mount}};
  client.snap(s,packet);
  const js=client.observe();
  system.frame(packet,s,client.boat.root.position,client.camera,false);
  const {toward:key,travel}=flight.lightAxes(client.camera);
  const rim=point(diff(system.rim.position,system.rim.target.position).normalize());
  if(!frame){flightKey=key;flightRim=rim;}
  measure('shadowCameraToKeyDeg',angle(key,travel.negate()));
  const shadowClip=client.boat.root.position.clone().project(system.sun.shadow.camera);
  measure('shadowTargetXY',Math.hypot(shadowClip.x,shadowClip.y));
  measure('shadowTargetDepth',Math.abs(shadowClip.z));
  measure('flightLightDriftDeg',angle(key,flightKey));measure('rimAxisDeg',angle(current.rim,rim));
  measure('jsHazeKeyDeg',angle(key,point(haze.material.uniforms.sun.value)));
  measure('jsNightKeyDeg',angle(key,point(globe.uniforms.sunAxis.value)));
  measure('jsReflectionKeyDeg',angle(key,point(shine.uniforms.lightAxis.value)));
  assert.equal(shine.uniforms.reflectionPower.value,1);
  measure('moonCentreDriftM',stageMoon.distanceTo(point(system.moon.position)));
  measure('moonOrbitRadiusM',moon.length());measure('altitudeRadiusM',p.length());
  compareLens('helm',u,js);measure('helmFov',u.fov);
  const uh=horizon(u,orbit.earth),jh=horizon(js,orbit.earth);
  measure('horizonDeltaPx',Math.abs(uh.y-jh.y));measure('unityHorizonY',uh.y);measure('flightHorizonY',jh.y);
  measure('legacyHorizonPx',Math.abs(horizon(view(u.eye,u.axis,u.side,52),orbit.earth).y-jh.y));
  projection('helmTarget',u,js,target);
  const ua=altitude(keyU,up),fa=altitude(key,up);
  measure('unitySunAltDeg',ua);measure('flightSunAltDeg',fa);
  const us=shadow(keyU,up),fs=shadow(key,up),delta=angle(us,fs);
  measure('shadowBearingErrorDeg',delta);
  if(ua>0&&fa>0)measure('bothAboveShadowDeltaDeg',delta);
  if(legacy.key.dot(up)>0&&fa>0)measure('legacyShadowDeltaDeg',angle(shadow(legacy.key,up),fs));
  event('oppositeSolarHemispheres',ua*fa<0);
  const umbU=hit(p,keyU,orbit.earth)<Infinity,umbF=hit(p,key,orbit.earth)<Infinity;
  event('shipInEarthShadowUnity',umbU);event('shipInEarthShadowFlight',umbF);
  event('differentEarthOccultation',umbU!==umbF);
  event('legacyDifferentEarthOccultation',(hit(p,legacy.key,orbit.earth)<Infinity)!==umbF);
  event('moonInEarthShadowUnity',hit(moon,keyU,orbit.earth)<Infinity);
  event('moonInEarthShadowFlight',hit(moon,key,orbit.earth)<Infinity);
  const sunsetU=skySeen(u,disks.unity,orbit.earth,moon,moonRadius),sunsetF=skySeen(js,disks.flight,orbit.earth,moon,moonRadius);
  event('defaultUnitySunCentre',sunsetU.visible);event('defaultFlightSunCentre',sunsetF.visible);
  const mp=moonSeen(u,stageMoon,orbit.earth),mq=moonSeen(js,point(system.moon.position),orbit.earth);
  event('defaultUnityMoonCentre',mp.visible);event('defaultFlightMoonCentre',mq.visible);
  event('moonVisibilityMismatch',mp.visible!==mq.visible);
  if(mp.visible&&mq.visible)projection('moonScreen',u,js,moon);
  const um=unit(diff(u.eye,stageMoon)),fm=unit(diff(js.eye,moon));
  const phaseU=angle(um,keyU),phaseF=angle(fm,key);
  measure('unityMoonPhaseDeg',phaseU);measure('flightMoonPhaseDeg',phaseF);
  measure('moonPhaseDeltaDeg',Math.abs(phaseU-phaseF));
  measure('legacyMoonPhaseDeg',Math.abs(angle(um,legacy.key)-phaseF));
  const opposite=um.dot(keyU)*fm.dot(key)<0;
  event('moonFaceCentreOppositeLight',opposite);event('framedMoonOppositeLight',opposite&&mp.visible&&mq.visible);
  measure('moonOuterDistanceM',Math.max(u.eye.distanceTo(stageMoon),js.eye.distanceTo(moon))+moonRadius);
  for(const [idx,k] of names.entries()){
    const basis=bases[idx],U=unityFeatures(mesh,basis),F=flightFeatures(mesh,system[k].quaternion);
    measure('basisDeterminantError',Math.abs(basis.determinant()-1));
    assert.equal(parity(U),determinants[0]);assert.equal(parity(F),determinants[1]);
    measure(k+'PoleDeg',angle(U[1],F[1]));measure(k+'MapCentreDeg',angle(U[3],F[3]));
    measure(k+'QuarterUDeg',angle(U[2],F[2]));measure(k+'MaxLandmarkDeg',Math.max(...U.map((x,i)=>angle(x,F[i]))));
    measure(k+'LegacyQuarterDeg',angle(U[4],F[2]));
    event(k+'MapCentreDifferentDay',U[3].dot(keyU)*F[3].dot(key)<0);
  }
  for(const fraction of [0,.95]){
    const mirror=reflection(client.boat,client.camera,system,shine,up,f,orbit.earth,fraction);
    measure('reflectionWorldRayDeg',mirror.direction);measure('reflectionGroundUVErrorDeg',mirror.ground);
    measure('reflectionLightResidual',mirror.lightError);measure('cloudAxisDeg',mirror.cloud);
    if(fraction)measure('legacyCloudParallaxDeg',mirror.oldHit);
    else{
      const screen=u.project(diff(mirror.hit,u.eye));
      event('nadirReflectionOffscreenUnity',!screen.visible);measure('nadirReflectionUnityY',screen.y);
    }
  }
  const sunF=client.observe([-36,0,client.defaults[2]]);
  compareLens('solarView',sunU,sunF);
  const a=skySeen(sunU,disks.unity,orbit.earth,moon,moonRadius),d=skySeen(sunF,disks.flight,orbit.earth,moon,moonRadius);
  event('alternateUnitySunCentre',a.visible);event('alternateFlightSunCentre',d.visible);
  event('alternateBothSunCentres',a.visible&&d.visible);event('alternateVisibilityMismatch',a.visible!==d.visible);
  if(a.visible&&d.visible){
    const live=sunF.projectWorld(sunF.eye.clone().addScaledVector(disks.flight,1000));
    measure('threeProjectionResidualPx',dist(live,d));measure('alternateSunDeltaPx',dist(a,live));
  }
  const old=skySeen(view(sunU.eye,sunU.axis,sunU.side,52),lowDisk,orbit.earth,moon,moonRadius);
  if(old.visible&&d.visible)measure('legacySunDeltaPx',dist(old,d));
  const fj=client.observe(client.defaults,true);
  compareLens('focus',fu,fj);
  const [fx,fy]=projection('focus',fu,fj,target);
  measure('unityFocusSideM',diff(fu.eye,at).dot(right));measure('flightFocusSideM',diff(fj.eye,at).dot(right));
  measure('unityLockX',fx.x);measure('flightLockX',fy.x);event('focusOppositeSides',(fx.x-960)*(fy.x-960)<0);
  const oldEye=at.clone().addScaledVector(f,-72).addScaledVector(up,22).addScaledVector(right,17),oldRay=diff(at,oldEye);
  measure('legacyFocusPx',dist(view(oldEye,oldRay,v().crossVectors(up,oldRay),52).project(diff(target,oldEye)),fy));
  for(const [name,room,cam] of [['gun',3,gunU],['lookout',4,lookU]]){
    const other=client.observe(client.defaults,false,room);
    compareLens(name,cam,other);projection(name,cam,other,precision);measure(name+'Fov',cam.fov);
  }
  const floorShip={...s,p:up.clone().multiplyScalar(orbit.floor)};
  client.snap(floorShip,packet);
  const [az]=client.defaults,[min,max,,z]=client.limits;
  const lowF=client.observe([az,min,z]),blendF=client.observe([az+180,min],false,1,false),highF=client.observe([az,max]);
  const pivot=up.clone().multiplyScalar(orbit.floor+3.9);
  checkFloor('unity',lowU,blendU,highU,zoomU,pivot);checkFloor('flight',lowF,blendF,highF,highF.zoom,pivot);
  compareLens('floor',commonU,client.observe([-17,-53,132]));
  client.snap({...floorShip,design:5},packet);compareLens('tallFloor',tallU,client.observe([-17,-53,132]));
  if(theta>=bin||frame===N-1){
    samples.push({frame,time,orbitDeg:theta,unityAlt:ua,flightAlt:fa,unityShadow:bearing(us,right,f),flightShadow:bearing(fs,right,f),
      shadowDelta:delta,earthBlockedU:+umbU,earthBlockedF:+umbF,moonPhaseU:phaseU,moonPhaseF:phaseF,
      moonInFrameU:+mp.visible,moonInFrameF:+mq.visible,earthPole:stats.earthPoleDeg.last,earthUV:stats.earthMapCentreDeg.last,
      cloudUV:stats.cloudsMapCentreDeg.last,moonUV:stats.moonMapCentreDeg.last,horizonYU:uh.y,horizonYF:jh.y,
      sunAltPoseU:+a.visible,sunAltPoseF:+d.visible,sunDeltaPx:a.visible&&d.visible?dist(a,d):null,
      legacySunDeltaPx:old.visible&&d.visible?dist(old,d):null,focusDeltaPx:dist(fx,fy),floorU:lowU.eye.length(),floorF:lowF.eye.length()});
    bin+=10;
  }
}
assert.equal(offset,b.length);assert(theta>=360&&theta<361&&samples.length===37,'incomplete circuit');
for(const e of Object.values(events)){e.seconds=e.ticks/30;e.fraction=e.ticks/(N-1);}
for(const cam of Object.values(cameras))cam.minFarMargin=cam.far-cam.outerEye-stats.moonOrbitRadiusM.max-moonRadius;
const observations={globeParity:determinants,mirroredParity:parity([mesh.unity.points[0],mesh.unity.points[1],mesh.unity.points[4]]),
  unityKey:keyU,flightKey,flightRim,legacy,noCube,disks,lowDisk,
  pmremMaxEntryDelta:Math.max(...flight.attitude.elements.map((x,i)=>Math.abs(x-flight.pmremMatrix.elements[i]))),
  shadowCasting:{unityBodies:c.bodies.map(x=>x.casts),flightBodies:[system.earth,system.clouds,system.moon,haze].map(x=>x.castShadow),
    flightKey:system.sun.castShadow,flightRim:system.rim.castShadow,flightTiers:client.tiers},
  colourDelta:Math.max(...[system.sun,system.rim].flatMap((l,i)=>l.color.clone().convertLinearToSRGB().toArray().map((n,j)=>Math.abs(n-rig.lights[i].rgb[j])))),
  ratioDelta:Math.abs(current.ratio-system.rim.intensity/system.sun.intensity),
  unityHazeErrorDeg:angle(current.haze,keyU),keyDeltaDeg:angle(keyU,flightKey),rimDeltaDeg:angle(current.rim,flightRim),
  fallbackHazeDeg:angle(legacy.haze,legacy.key),fallbackDiskDeg:angle(legacy.key,lowDisk),
  noCubeErrorDeg:Math.max(angle(noCube.key,flightKey),angle(noCube.haze,flightKey),angle(noCube.rim,flightRim)),
  diskDifferenceDeg:angle(disks.unity,disks.flight),flightIblDiskErrorDeg:angle(flightKey,disks.ibl),
  unityDiskErrorDeg:angle(keyU,disks.unity),flightDiskErrorDeg:angle(flightKey,disks.flight),
  legacyKeyDeltaDeg:angle(legacy.key,flightKey),unreflectedDeg:angle(keyU,point(flightKey)),
  oldHazeDeg:angle(legacy.key,v(-.65,.55,-.52)),
  alignmentOracle:alignmentOracle(fallback.yaw,sky),
  disksByBand:sky.bands.map(({fraction},i)=>{
    const rays=diskRays(sky,flight,rig.yaw,matchedSky,i);
    return {fraction,unity:angle(rays.unity,keyU),flight:angle(rays.flight,flightKey),fallback:angle(diskRays(sky,flight,fallback.yaw,sky,i).unity,legacy.key)};
  })};
const native=c.managed.editor;
observations.managedAxisErrorDeg=Math.max(angle(v(...native.sun),flightKey),angle(v(...native.rim),flightRim));
let extended=0;
for(const sample of [0,3128,4840,108000,2592000,2147483647]){
  system.frame({world:{frame:sample,nodes:[]},ui:{moon:v(),port:v()}},{},v(),client.camera,false);
  for(const name of names){
    const ray=point(name==='clouds'?v(0,0,1):v(1,0,0));
    extended=Math.max(extended,angle(v(...native[name+sample]),point(ray.applyQuaternion(system[name].quaternion))));
  }
}
observations.extendedPoseDeg=extended;
const sightings=JSON.parse(readFileSync(join(work,'sights.json')));
const report={method:'Live managed arithmetic and stage writes to native-call sinks, Three matrices, CPU shader taps. No Unity import, native frame, or GPU.',
  settings:c,orbit:{...orbit,poses:N,seconds:time,angleDeg:theta,viewport:[1920,1080],model:'Launch(2), forward Navigate only, settled plus explicit reversal'},
  sky,matchedSky,mesh,observations,flightAttitudeColumnMajor:flight.attitude.elements,pmremColumnMajor:flight.pmremMatrix.elements,
  sightlines:sightlines(sightings.filter(x=>!x.diagnostic),client,disks,orbit.earth,moonRadius),
  cameras,stats,events,three:T.REVISION,shaders:await evaluateShaders(flight,c)};
if(c.poleSweep)report.poleSweep=poleSweep(sightings.filter(x=>x.diagnostic),client,disks,orbit.earth,moonRadius);
writeFileSync(join(work,'result.json'),JSON.stringify(report,(k,x)=>{if(typeof x==='number')assert(Number.isFinite(x),k);return x;}));
writeFileSync(join(work,'lap.csv'),[Object.keys(samples[0]).join(','),...samples.map(s=>Object.values(s).map(x=>x===null?'':Number(x.toFixed(8))).join(','))].join('\n')+'\n');
