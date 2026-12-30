// Additional near-pole stress. Only unmodified stage observations feed the live gates.
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {v,point} from '../../Playtest/src/assets.js';
import {angle} from './sky.mjs';
import {diff,dist,skySeen,unit,view} from './geometry.mjs';

// A/B the roll hint only, not the eye, direction, aim or field of view. This is not a product patch.
function alternate(row,client,camera,goal){
  const {diagnostic:d,boom,ui}=row,root=client.boat.root;
  const local=x=>x.applyQuaternion(root.quaternion);
  const up=local(v(0,1,0)),forward=local(v(0,0,1)),eye=point(camera.eye);
  const pivot=root.position.clone().addScaledVector(up,3.9);
  const at=ui.room===1?pivot:point(goal),axis=diff(at,eye);
  const side=local(point(d.local));
  let hint;
  if(side.lengthSq()===0)hint=forward.multiplyScalar(axis.dot(up)>0?-1:1);
  else{
    if(ui.room===1){
      const scale=Math.min(1,boom/96),rise=unit(diff(point(goal),pivot)).dot(up);
      // Reflect X once. Cross product argument order reverses in Flight coordinates.
      const offset=v().crossVectors(side,up);
      side.multiplyScalar(boom+22*scale*rise).addScaledVector(offset,16*scale);
    }
    hint=v().crossVectors(side,axis).normalize();
  }
  const q=new T.Quaternion().setFromRotationMatrix(new T.Matrix4().lookAt(eye,at,hint));
  return view(camera.eye,point(v(0,0,-1).applyQuaternion(q)),point(v(1,0,0).applyQuaternion(q)),camera.fov);
}

export function poleSweep(rows,client,disks,earth,moonRadius){
  const empty=()=>({samples:0,overOneDegree:0,differentHints:0,max:{},witness:null});
  const result={focus:empty(),watch:empty()};
  for(const row of rows){
    const {name,ui,boom,diagnostic:d}=row,focus=ui.room===1,group=result[focus?'focus':'watch'];
    const target=client.tracked(row);
    assert(row.drawn&&target.drawn&&!ui.sightNote&&name.startsWith(focus?'focus/':'watch/'),name);
    const u=view(v(...row.eye),v(...row.axis),v(...row.side),row.fov,v(...row.up));
    const j=client.observe([0,0,boom],focus,ui.room);
    const visible=(lens,axis)=>skySeen(lens,axis,earth,v().copy(ui.moon),moonRadius);
    const sun=visible(u,disks.unity),disk=visible(j,disks.flight);
    const live=j.projectWorld(j.eye.clone().addScaledVector(disks.flight,1000));
    assert(sun.visible&&disk.visible&&live.visible&&dist(disk,live)<.001,name+' sun projection');
    // Reconstruct in double precision from the C# arguments before the native quaternion boundary.
    const rawAxis=v(...d.rawAxis),rawSide=v().crossVectors(v(...d.rawUp),rawAxis);
    const raw=view(u.eye,rawAxis,rawSide,u.fov);
    const altU=view(u.eye,v(...d.alternateAxis),v(...d.alternateSide),u.fov),altJ=alternate(row,client,j,target.goal);
    const basis=(a,b)=>Math.max(angle(a.side,b.side),angle(a.up,b.up),angle(a.axis,b.axis));
    const metrics={eyeM:u.eye.distanceTo(j.eye),hintDeg:angle(v(...d.rawUp),j.rollHint),axisDeg:angle(u.axis,j.axis),rightDeg:angle(u.side,j.side),
      basisDeg:basis(u,j),sunPx:dist(sun,live),rawRightDeg:angle(raw.side,j.side),rawSunPx:dist(raw.project(disks.unity),live),
      alternateBasisDeg:basis(altU,altJ),alternateSunPx:dist(altU.project(disks.unity),altJ.project(disks.flight))};
    group.samples++;if(metrics.rightDeg>1)group.overOneDegree++;if(metrics.hintDeg>1)group.differentHints++;
    if(!group.witness||metrics.sunPx>group.witness.metrics.sunPx)
      group.witness={name,metrics,home:row.home,target:row.other,slot:row.slot,boom,verticalSight:ui.verticalSight,
        rawAxis:d.rawAxis,rawUp:d.rawUp,flightUp:j.rollHint,unitySun:sun,flightSun:live,alternateLocal:d.local};
    for(const [k,value] of Object.entries(metrics))group.max[k]=Math.max(group.max[k]??0,value);
  }
  return result;
}
