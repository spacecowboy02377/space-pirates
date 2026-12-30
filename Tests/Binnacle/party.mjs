// Three continuous viewpoints per hull. Browser-side; deliberately not included in the client bundle.
export function boarding([id,q]){
 const {o,visible,enter,glass,lamps,render,check,power,png}=window.bench;
 const {weather,cabin,people,camera}=o, V=window.T.Vector3;
 const rows=[],images=[];
 for(const sequence of [['before','helm','deck','cabin','clear'],['watch','defend','standdown'],['cross','board','below','home']]){
  let me;
  for(const tag of sequence){
   const name=id+'-'+tag;
   const h=enter(name,q,!!me), ui=o.packet.ui;
   if(me)check(me===h.id,'view changed within a sequence');
   me=h.id;
   const action=['deck','helm','defend','cross','board'].includes(tag);
   const inside=tag==='cabin'||tag==='below',enemy=['cross','board','below'].includes(tag);
   const deckCount=visible(weather),cabinCount=visible(cabin);
   check(deckCount===(action?10:0)&&cabinCount===(inside?4:0),name+' light banks');
   check(lamps.every(l=>l.parent===weather&&l.visible),'retired or reallocated rails');
   check((o.home.id!==o.s.id)===enemy&&o.s.id===(h.aboard||h.ship),name+' wrong hull');
   const row={name,q,id:h.id,frame:o.packet.world.frame,body:o.s.id,home:o.home.id,deckCount,cabinCount,actors:people.size};
   if(action||inside){
    const ship=o.fleet.get(o.s.id).root,parent=inside?cabin:ship;
    check(o.s.design===Number(id),name+' wrong design');
    check(people.size===24&&ui.foe&&people.has(ui.foe)&&people.has(h.id),name+' missing crew');
    let onScreen=0;
    for(const [pid,actor] of people){
     check(actor.parent===parent&&actor.visible,name+' detached hand '+pid);
     const chest=actor.localToWorld(new V(0,.95,0)).project(camera);
     const framed=Math.max(Math.abs(chest.x),Math.abs(chest.y),Math.abs(chest.z))<=1;
     if(framed)onScreen++;
     if(pid===h.id||pid===ui.foe)check(framed,name+' offscreen duel '+pid);
    }
    row.onScreen=onScreen;
    if(action){
     for(const g of glass){
      const p=new V(-g.x,g.y,g.z),lamp=lamps.find(l=>l.position.distanceTo(p)<1e-5);
      const t=lamp.getWorldPosition(new V());
      check(t.distanceTo(ship.localToWorld(p.clone()))<1e-4,'drifting deck');
      if(enemy)check(t.distanceTo(o.fleet.get(h.ship).root.localToWorld(p))>20,'lamp followed attacker');
     }
    }
   }
   // Compare pairs on a fixed pose. The signal must reach the actor silhouettes,
   // not just brighten the horizon or wood. Omit scope overlays from that measurement.
   if(tag==='board'||tag==='deck'){
    const on=render(),save=q===1&&tag==='board';
    if(save)images.push([name,png()]);
    power(false);const off=render();
    if(save)images.push([name+'-unlit',png()]);
    check(off.calls===on.calls&&off.tris===on.tris,name+' geometry changed');
    for(const p of people.values())p.visible=false;
    const background=render();
    for(const p of people.values())p.visible=true;
    power(true);const repeat=render();
    let raised=0,exposed=0,delta=0,unstable=0;
    for(let i=0;i<off.buf.length;i+=4){
     let change=0,mask=0,noise=0;
     for(let j=i;j<i+3;j++){
      change+=on.buf[j]-off.buf[j];mask+=Math.abs(off.buf[j]-background.buf[j]);noise+=Math.abs(repeat.buf[j]-on.buf[j]);
     }
     if(noise>9)unstable++;
     if(mask>36){exposed++;if(change>9)raised++;delta+=change/3;}
    }
    Object.assign(row,{raised,exposed,delta:delta/Math.max(1,exposed),unstable,calls:on.calls,triangles:on.tris});
   }
   rows.push(row);
  }
  o.reset();check(!visible(weather)&&!visible(cabin),'lights survived return');
 }
 return {rows,images};
}
