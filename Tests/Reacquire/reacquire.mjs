// Browser-side twin. `permit` comes from the shared Reacquire.Permit gate, not a timer in the Bridge.
// Coordinates here are already reflected to Flight space. Apply to display copies only, not vessel.s.
import {point} from '../../Playtest/src/assets.js';

export class Reacquire {
  constructor(ms=200) { this.ramp=Math.max(100,Math.min(250,ms)); }
  step(now,tick,h,s,permit,cut,before,rootAlpha,eyeAlpha) {
    const ticks=tick-this.frame, old=this.old;
    const same=old && permit && !cut && now>=this.seen && now-this.seen<=75 && ticks>=0 &&
      s.id===old.id && s.design===old.design && h.id===old.viewer && h.room===old.room &&
      h.slot===old.slot && h.rank===old.rank && h.x===old.x && h.z===old.z &&
      (ticks || old.p.distanceTo(point(s.p))<=.001);
    if (!same) this.debt=null;
    if (tick!==this.frame) {
      const next=permit && !cut ? {p:point(s.p),v:point(s.v),f:point(s.f),id:s.id,design:s.design,
        viewer:h.id,room:h.room,slot:h.slot,rank:h.rank,x:h.x,z:h.z} : null;
      const gap=now-this.progress;
      const tangent=a=>a.v.clone().projectOnPlane(a.p.clone().normalize());
      const coast=same && ticks<=36 && old.f.dot(next.f)>.99 && old.v.distanceTo(next.v)<9 &&
        Math.abs(old.p.length()-next.p.length())<2 &&
        old.p.clone().addScaledVector(tangent(old).add(tangent(next)),ticks/60).distanceTo(next.p)<2.5;
      if (!coast) this.debt=null;
      if (coast && !this.debt && gap>=300 && gap<=1250 && ticks>=9 && old.p.distanceToSquared(next.p)>2600) {
        const debt=next.p.clone().sub(before);
        if (debt.length()>=12 && debt.length()<=72) {
          this.debt=debt; this.start=this.seen; this.body=this.eye=0;
        }
      }
      this.progress=now; this.frame=tick; this.old=next;
    } else if (!same) this.old=null;
    this.seen=now; this.stale=!!this.old && now-this.progress>=300;
    const age=now-this.start;
    if (!this.debt || age>=this.ramp+100) { this.debt=null; return null; }
    this.body+=(1-this.body)*rootAlpha;
    this.eye+=(this.body-this.eye)*eyeAlpha;
    const x=Math.min(1,age/this.ramp), side=Math.min(x,1-x);
    const half=side<.2 ? side*side*3.125 : (side-.1)*1.25;
    const q=x<.5 ? half : 1-half, fade=Math.min(1,(this.ramp+100-age)/100);
    return {root:this.debt.clone().multiplyScalar((q-this.body)*fade),
            eye:this.debt.clone().multiplyScalar((q-this.eye)*fade)};
  }
}
