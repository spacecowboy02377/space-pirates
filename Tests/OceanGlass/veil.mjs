// Attribution only. Never substitute these ablation frames for stock or proposal beauty.
import {lab} from './lab.mjs';
import {setup,views,pair} from './views.mjs';
import {regions} from './sample.mjs';
await lab(process.argv[2],async({page,packet,receipt,png,save})=>{
  receipt.gpu=await page.evaluate(setup,packet);const windows={};
  for(const key of ['Pacific','Baja','Cities'])for(const lean of [true,false])for(const haze of [true,false]){
    await page.evaluate(haze=>{
      const {T}=window.lib,{sys,require}=window.lab;
      const band=sys.air.children.filter(m=>m.material.blending===T.AdditiveBlending);
      require(band.length===1,'unknown haze');band[0].visible=haze;
    },haze);
    const {images,meta,mismatch,aa}=await page.evaluate(pair,{args:views[key],lean});
    const {regions:result,counts}=await page.evaluate(regions);
    const id=`${key}-${lean?'Lean':'High'}-${haze?'Full':'NoHaze'}`;
    const hashes={};if(lean&&key==='Pacific')for(const arm of ['A','B'])hashes[arm]=png(id+'-'+arm,images[arm]);
    windows[id]={meta,mismatch,aa,regions:result,counts,hashes};
    console.log(id,'clipped/globe',...['clipA','clipB'].map(k=>result.globe[k].toFixed(5)),'limb B',result.limb?.blueB);
    save('ablation.json',windows);
  }
},{live:process.argv.includes('--live')});
