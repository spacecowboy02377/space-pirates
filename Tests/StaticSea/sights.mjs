// Additional settled camera cases. Compare both stages against simulation-space geometry,
// including a deliberately non-axis-aligned orbit where the zenith disk is off-centre.
import assert from 'node:assert/strict';
import {v} from '../../Playtest/src/assets.js';
import {angle} from './sky.mjs';
import {diff,dist,skySeen,unit,view} from './geometry.mjs';

const vector=p=>v(p.x,p.y,p.z);
const cross=(a,b)=>v().crossVectors(a,b);
const basisError=(a,b)=>Math.max(angle(a.axis,b.axis),angle(a.side,b.side),angle(a.up,b.up));

function reference({name,home,ui,boom,goal}){
  const p=vector(home.p),up=unit(p),right=unit(cross(up,vector(home.f))),forward=cross(right,up);
  const local=a=>v().addScaledVector(right,a.x).addScaledVector(up,a.y).addScaledVector(forward,a.z);
  let at,eye;
  if(ui.room===1){
    at=p.clone().addScaledVector(up,3.9);
    const d=unit(diff(vector(goal),at)),side=cross(up,d),lift=cross(d,side);
    // The two transverse components are foreshortened by elevation; the axial one isn't.
    const scale=Math.min(1,boom/96);
    eye=at.clone().addScaledVector(d,-boom).addScaledVector(side,-16*scale).addScaledVector(lift,22*scale);
  }else{
    const mount=p.clone().add(local(ui.mount));
    at=vector(goal);
    if(ui.sightNote){
      const outward=name==='parkGun'?v(1,-.08,0):v(0,-.08,-1);
      at=mount.clone().addScaledVector(local(outward),100);
    }
    eye=mount.clone().addScaledVector(unit(diff(at,mount)),2.4);
    if(ui.room===4)eye.addScaledVector(up,1.8);
  }
  const axis=unit(diff(at,eye)),pole=/^(focus|watch)(Up|Down)$/.test(name);
  assert.equal(cross(up,axis).length()<1e-5,pole,name+' polar fixture');
  const roll=pole?forward.clone().multiplyScalar(name.endsWith('Up')?-1:1):up;
  return {lens:view(eye,axis,cross(roll,axis),{1:51,3:34,4:47}[ui.room]),at,right,pole};
}

export function sightlines(samples,client,disks,earth,moonRadius){
  const results={};
  for(const row of samples){
    const {name,ui,boom}=row,goal=vector(row.goal),focus=ui.room===1;
    assert(!Object.hasOwn(results,name),'duplicate sight: '+name);
    assert.equal(ui.room,/^(watch|parkWatch)/.test(name)?4:/Aim$|^parkGun$/.test(name)?3:1,name+' post');
    assert.equal(ui.verticalSight,name==='watchUp'||name==='watchDown',name+' vertical flag');
    assert.equal(Boolean(ui.sightNote),name.startsWith('park'),name+' parked flag');
    const tracked=client.tracked(row);
    assert.equal(row.drawn,!ui.sightNote&&name!=='worldAim',name+' managed target presence');
    assert.equal(tracked.drawn,row.drawn,name+' Flight target presence');
    const u=view(v(...row.eye),v(...row.axis),v(...row.side),row.fov,v(...row.up));
    const j=client.observe([0,0,boom],focus,ui.room);
    const {lens,at,right,pole}=reference(row);
    const mark=focus?goal:at,expected=lens.project(diff(mark,lens.eye));
    const a=u.project(diff(mark,u.eye)),b=j.projectWorld(mark);
    assert(expected.visible&&a.visible&&b.visible,name+' aim out of frame');
    const result=results[name]={boom,room:ui.room,slot:row.slot,drawn:row.drawn,pole,verticalSight:ui.verticalSight,parked:ui.sightNote,
      trackedErrorM:Math.max(goal.distanceTo(v(...row.tracked)),goal.distanceTo(tracked.goal)),
      eyeErrorM:Math.max(u.eye.distanceTo(j.eye),u.eye.distanceTo(lens.eye),j.eye.distanceTo(lens.eye)),
      basisErrorDeg:Math.max(basisError(u,j),basisError(u,lens),basisError(j,lens)),
      fovErrorDeg:Math.max(Math.abs(u.fov-j.fov),Math.abs(u.fov-lens.fov),Math.abs(j.fov-lens.fov)),
      screenErrorPx:Math.max(dist(a,b),dist(a,expected),dist(b,expected))};
    if(focus){
      const lateral=pole?right:unit(cross(vector(row.home.p),diff(goal,at)));
      result.shoulderM=[u,j].map(cam=>diff(cam.eye,at).dot(lateral));
    }
    if(name.endsWith('Aim'))assert(goal.distanceTo(vector(row.other.p))>1,'aim must not be the hull centre');
    if(name==='localAim')result.staleAimM=goal.distanceTo(vector(ui.aimPoint));
    if(name.endsWith('Up')){
      const moon=vector(ui.moon),sun=skySeen(u,disks.unity,earth,moon,moonRadius);
      const disk=skySeen(j,disks.flight,earth,moon,moonRadius);
      const live=j.projectWorld(j.eye.clone().addScaledVector(disks.flight,1000));
      assert(sun.visible&&disk.visible&&live.visible,name+' no shared sun');
      assert(dist(disk,live)<.001,name+' pinhole error');
      result.sunDeltaPx=dist(sun,live);
      result.reversedRollPx=dist({x:1920-sun.x,y:1080-sun.y},live);
    }
  }
  return results;
}
