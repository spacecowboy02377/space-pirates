// Optional direct-display pass: test the actual diff applied on top of the material diff.
import {lab,sha} from './lab.mjs';
import {setup,views,pair} from './views.mjs';
import {regions} from './sample.mjs';
import {motion} from './stability.mjs';
import {profile,summarize} from './perf.mjs';
await lab(process.argv[2],async({page,packet,receipt,png,save})=>{
  receipt.gpu=await page.evaluate(setup,packet);
  await page.evaluate(()=>{const {fog,require}=window.lab;require(fog[0]!==fog[1],'missing direct variant');});
  const timings=[];
  for(const key of ['Baja','Pacific','Baja'])timings.push(...await page.evaluate(profile,{view:views[key],direct:true}));
  save('timing.json',timings);save('cost.json',timings.map(summarize));
  const stills={},series={};
  for(const [label,key] of [['pan','Pacific'],['coast','Baja'],['inland','Desert']]){
    const {roll,shots}=await page.evaluate(motion,{mode:label==='pan'?'pan':'orbit',args:views[key],lean:true});
    const hashes={};for(const [id,url] of Object.entries(shots))hashes[id]=png(`${label}-${id}`,url);
    series[label]={roll,hashes};save('motion.json',series);
  }
  for(const [key,args] of Object.entries(views))for(const lean of [false,true]){
    const id=key+(lean?'Lean':'');
    const {images,...info}=await page.evaluate(pair,{args,lean});
    const row=stills[id]={...info,hashes:{}};
    if(lean&&args){
      const {mask,...data}=await page.evaluate(regions);Object.assign(row,data);
      const {counts:c,regions:q}=row;
      console.log(key,'land',c.landLeak,'clipped%',(100*q.globe.clipA).toFixed(2),(100*q.globe.clipB).toFixed(2),'core',q.core?.clipB);
    }
    for(const [arm,url] of Object.entries(images))if(arm==='A'||arm==='B'){
      if(lean)row.hashes[arm]=png(`${id}-${arm}`,url);
      else row.hashes[arm]=sha(Buffer.from(url.split(',').at(-1),'base64'));
    }
    save('views.json',stills);
  }
},{live:process.argv.includes('--live'),rim:true});
