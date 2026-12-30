// Exercise the real Ocean camera, avatars, cutaways, postprocessing and reset.
// If stage hooks have not landed yet, attach only to this private instance.
import {Ocean} from '../../Playtest/src/stage.js';
import {BreachFX} from '../../Playtest/src/breach-fx.js';
window.ready=(async()=>{
  const canvas=document.querySelector('canvas'),scope=document.createElement('canvas');scope.hidden=true;
  const o=new Ocean(canvas,scope,1);await o.prepare(()=>{});
  const attached=Object.values(o).find(v=>v instanceof BreachFX),fx=attached||new BreachFX(o.scene);
  if(!attached){
    fx.bind(o.fx.scars,o.cabin);
    const previous=o.fx.draw.bind(o.fx);
    o.fx.draw=dt=>{previous(dt);fx.draw(o.packet.world,o.s,o.hand,dt);};
  }
  const ui={wind:{x:.25,y:0,z:.97},moon:{x:0,y:0,z:6200},port:{x:0,y:-1300,z:0},locked:0};
  o.az=-52;o.el=18;o.zoom=44;
  window.studyStage=row=>{
    o.snapshot({world:row.w,ui},row.w.ships[0],row.h);
    for(let i=0;i<4;i++)o.draw(1/60,false,{x:0,y:0});
    return {name:row.name,image:canvas.toDataURL('image/jpeg',.96),gl:o.r.getContext().getError(),vertices:fx.count,calls:o.r.info.render.calls};
  };
  window.unload=()=>{o.reset();if(!attached)fx.reset();return !o.scene.children.some(c=>c.name==='Breach / pressure and weave');};
  return {hdr:o.post.hdr,attachedByStage:!!attached};
})();
