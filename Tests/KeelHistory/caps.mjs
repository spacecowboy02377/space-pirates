// Repeat the sharpest cases at High/Cinema's actual render-size ceilings.
import {lab,out,save,tape} from './lab.mjs';
import {setup} from './start.mjs';
import {watch} from './shot.mjs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
const label=process.argv[2]||'caps';assert(/^[\w-]+$/.test(label));
const frames=[28,32,45,70,82,102,112,120,136,166],packets=tape().slice(0,84),exceptions=[];
for(const [level,width,height]of [[1,1920,1080],[2,2560,1440]])await lab('both',async(page,meta)=>{
  await page.setViewportSize({width,height});
  const env=await page.evaluate(setup,{level,width,height});
  const {rows}=await page.evaluate(watch,{level,packets,frames,plates:[],end:166,rig:true});
  save(join(out,label+'-'+height+'.json'),{env,meta,rows});
  console.log(env);console.table(rows.map(x=>({frame:x.frame,A:x.groups[1].leakA,cloth:x.groups[2].leakA,B:x.groups[1].leakB+x.groups[2].leakB,ui:x.hud.scope+x.hud.radar,cut:x.step===1,extra:x.second[0]-x.work[0]})));
  for(const row of rows){
    assert(!row.hud.html&&!row.hud.scope&&!row.hud.radar&&!row.offAB&&!row.aaHdr);
    if(row.outsideActor)exceptions.push({level,frame:row.frame,details:row.exceptions});
    if(row.step===1)assert(!row.chain.pixels&&!row.blur.pixels&&!row.temporal.pixels&&!row.prior.pixels);
    if(row.room===1&&row.step!==1)assert(row.groups[1].leakA>500&&!row.groups[1].leakB&&!row.groups[2].leakB);
  }
});
console.log(JSON.stringify(exceptions));assert(!exceptions.length,'off-actor motion');