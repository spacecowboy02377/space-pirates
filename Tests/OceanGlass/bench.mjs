// Two repeats and a more screen-filling orbit, same fresh offline asset fixture.
import {lab} from './lab.mjs';
import {setup,views} from './views.mjs';
import {profile,summarize} from './perf.mjs';
await lab(process.argv[2],async({page,packet,receipt,save})=>{
  receipt.gpu=await page.evaluate(setup,packet);
  for(const [name,key] of [['Baja1','Baja'],['Atlantic','Atlantic'],['Baja2','Baja']]){
    const windows=await page.evaluate(profile,{view:views[key],frames:48});
    save(name+'-timing.json',windows);save(name+'-cost.json',windows.map(summarize));
    for(const q of windows.map(summarize))console.log(name,q.mode,q.control?'AA':'AB',q.before.p50,q.after.p50,q.pair.p50);
  }
},{live:process.argv.includes('--live')});
