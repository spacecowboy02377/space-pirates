// Move the real cabin captain across the grille. Ocean ticks the live rig, FX and
// camera only once, then the other chain consumes that identical moving scene.
export function walk([start,forward]){
  const {o,stock,trial,enter,draw,pixels,half,check,require,trim}=window.lab;
  const f=window.library.T.DataUtils.fromHalfFloat;
  enter('cabin',start);
  const actor=o.people.get(start.id),initial=actor.position.clone(),steps=[];
  const person=forward.world.people.find(p=>p.id===forward.id),home=forward.world.ships.find(s=>s.id===person.ship);
  try{
    performance.now=()=>1000;
    draw(stock);draw(trial);o.snapshot(forward,home,person);
    for(let i=0;i<6;i++){
      performance.now=()=>1000+(i+1)*1000/60;
      o.draw(1/60,false,trim);const after=pixels(),halo=half(trial.halo);
      draw(stock);const before=pixels(),haloA=half(stock.halo),depth=half(stock.b);
      let changed=0,farChanged=0,far=0;
      for(let j=0;j<before.length;j+=4){
        const diff=before[j]!==after[j]||before[j+1]!==after[j+1]||before[j+2]!==after[j+2];
        if(diff)changed++;
        if(f(depth[j+3])>=25){far++;if(diff)farChanged++;}
      }
      const haloDiff=halo.reduce((n,v,j)=>n+(v!==haloA[j]),0);
      const u=trial.taa.uniforms;
      steps.push({metres:initial.distanceTo(actor.position),changed,farChanged,far,haloDiff,hold:u.hold.value,shutter:u.shutter.value});
      check();
    }
  }finally{delete performance.now;}
  require(steps.at(-1).metres>.9&&steps.every(s=>s.hold===1&&s.shutter>0&&s.changed>0&&s.far>1000&&!s.farChanged&&!s.haloDiff),JSON.stringify(steps));
  return steps;
}
