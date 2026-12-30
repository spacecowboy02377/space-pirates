import {lab,test,sha} from './lab.mjs';
import {execFileSync} from 'node:child_process';
import {join} from 'node:path';
import {setup,views,pair} from './views.mjs';
import {regions} from './sample.mjs';
import {motion,restore} from './stability.mjs';
import {profile,summarize} from './perf.mjs';
import {probes} from './compare.mjs';
const flags=process.argv.slice(3),control=flags.includes('--aa'),quick=flags.includes('--quick'),timed=flags.includes('--timed');
await lab(process.argv[2],async({page,packet,receipt,png,save,dir})=>{
  receipt.gpu=await page.evaluate(setup,packet);console.log(receipt.gpu);
  if(!control)save('probes.json',await page.evaluate(probes));
  if(timed){
    const windows=await page.evaluate(profile,{view:views.Baja});
    save('timing.json',windows);save('cost.json',windows.map(summarize));console.log(windows.map(summarize));
  }
  if(!quick&&!control){
    const series={};
    for(const [label,view,mode] of [['held','Pacific','hold'],['spin','Pacific','spin'],['pan','Pacific','pan'],['orbit','Pacific','orbit'],['coast','Baja','orbit'],['inland','Desert','orbit']]){
      const film=['pan','coast','inland'].includes(label);
      const {roll,shots}=await page.evaluate(motion,{args:views[view],mode,film});
      const hashes={};for(const [id,url] of Object.entries(shots))if([0,24,47].includes(+id))hashes[id]=png(`${label}-${id}`,url);
      const reel=film?execFileSync('python',['-B',join(test,'reel.py'),dir,label],{input:JSON.stringify(shots),encoding:'utf8'}).trim():null;
      series[label]={roll,hashes,reel};save('motion.json',series);
      console.log(label,...['error','unstable','p99'].map(k=>Math.max(...roll.map(x=>x[k]??0)).toFixed(3)));
    }
  }
  const results={};
  const snaps=quick?['Pacific','Desert','Baja','Overcast','Cities','Launch']:Object.keys(views);
  if(!quick){
    for(const key of ['Pacific','Baja','Cities']){
      const {images,...info}=await page.evaluate(pair,{args:views[key],lean:true});
      const data=results[key+'Lean']={...info,hashes:{}};
      for(const [id,url] of Object.entries(images))data.hashes[id]=control?sha(Buffer.from(url.split(',').at(-1),'base64')):png(`${key}Lean-${id}`,url);
      console.log(key+'Lean',info.mismatch,'max',info.max.toFixed(2));
    }
  }
  for(const key of snaps){
    const {images,...info}=await page.evaluate(pair,{args:views[key]});
    const data=results[key]={...info,hashes:{}};
    if(views[key]){const {mask,...inspect}=await page.evaluate(regions);images.mask=mask;Object.assign(data,inspect);}
    for(const [id,url] of Object.entries(images))data.hashes[id]=control?sha(Buffer.from(url.split(',').at(-1),'base64')):png(`${key}-${id}`,url);
    console.log(key,info.mismatch,'max',info.max.toFixed(2),data.counts?.landLeak,Object.fromEntries(['core','landCore','outer','cloudCore','limb','cities'].filter(k=>data.regions?.[k]).map(k=>{const p=data.regions[k];return [k,[p.n,+p.A.toFixed(1),+p.B.toFixed(1),+p.rise.toFixed(1)]];})));
    save('views.json',results);
  }
  if(!quick){
    const recovery=await page.evaluate(restore,views.Baja);save('recovery.json',recovery);console.log('PMREM',recovery);
  }
},{control,live:flags.includes('--live'),...(quick?{width:960,height:540}:{})});
