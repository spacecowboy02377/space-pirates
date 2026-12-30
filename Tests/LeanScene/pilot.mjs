import {run,save} from './bench.mjs';
import {installTiming,summarize} from './timing.mjs';

// Diagnostic omission, never a game option. This estimates the full cost ceiling
// for each layer, not the improvement attainable with a visually matching patch.
await run(process.argv[2]??'ceiling',async({page,dir})=>{
  await page.evaluate(installTiming);
  const rows={};
  for(const [name,probes] of Object.entries({range:['control','world','effects','dome','updates'],launch:['world','dome'],nadir:['world'],market:['world'],cabin:['world']})){
    await page.evaluate(n=>lab.enter(n),name);
    for(const probe of probes){
      const pairs=await page.evaluate(async probe=>{
        const {o,sys,pairs,render,raf}=lab;
        const targets={world:[sys.air],effects:[o.salvos.mesh,o.fx.sparks,o.breach.mesh,o.slipstream.mesh],dome:[o.scene.getObjectByName('Solar curtain / deep field'),sys.stars],control:[],updates:[]}[probe];
        const actual=targets.map(t=>t.visible);
        const draw=b=>{
          for(let i=0;i<targets.length;i++)targets[i].visible=!b&&actual[i];
          o.scene.matrixWorldAutoUpdate=!(b&&probe==='updates');render();
        };
        for(let i=0;i<8;i++){await raf();draw(!!(i%2));}
        const res=await pairs(14,draw);draw(false);return res;
      },probe);
      const summary=summarize(pairs),key=name+'-'+probe;
      rows[key]={summary,pairs};save(dir,'diagnostics.json',rows);
      const {gpu,triangles,submit}=summary;console.log(key,'GPU',gpu.A.p50,gpu.B.p50,'paired saved',gpu.saved.p50,'AB/BA',gpu.AB,gpu.BA,'n+',gpu.wins,'tri',triangles.saved.p50,'submit saved',submit.saved.p50);
    }
  }
});
