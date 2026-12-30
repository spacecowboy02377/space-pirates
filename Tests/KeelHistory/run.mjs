import {lab,out,save,tape,sha} from './lab.mjs';
import {setup} from './start.mjs';
import {watch} from './shot.mjs';
import {writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
const [, ,name,candidate,mode='short']=process.argv;
assert(name&&/^[\w-]+$/.test(name));const dir=join(out,name);mkdirSync(dir);
const records=tape();
const plan=mode==='short'?[[2,1,[16,28],[28]]]:mode==='probe'?[[2,1,[12,16,21,28,32,45,54,70,82,96,102,112,120,130,136,142,154,166,178],[28,45,82,166]]]:[2,5,10,24].flatMap(d=>[0,1,2].map(l=>[d,l,d===2?[8,12,16,21,26,27,28,29,32,33,45,54,70,71,82,96,102,103,112,113,120,121,130,136,142,154,165,166,167,178]:[16,28,32,54,70,82,102,112,120,130,136,142,166],d===2?(l===1?[28,32,45,70,82,102,112,130,136,166]:[28,166]):l===1?[28,166]:[]]));
const rows=await lab(candidate==='stock'?null:candidate,async(page,meta)=>{
  const env=await page.evaluate(setup);console.log(env);const all=[];
  for(const [design,level,frames,plates] of plan){
    const packets=records.filter(q=>q.world.ships[0].design===design);
    const {rows,images}=await page.evaluate(watch,{packets,level,frames,plates,end:Math.max(...frames),rig:candidate==='both'});
    const files={},prefix=String(design).padStart(2,'0')+'-'+['Lean','High','Cinema'][level];
    for(const [k,v]of Object.entries(images)){
      const bytes=Buffer.from(v,'base64'),file=prefix+'-'+k+'.png';files[file]=sha(bytes);writeFileSync(join(dir,file),bytes);
    }
    save(join(dir,prefix+'.json'),{env,meta,files,rows});all.push(...rows);
    console.log(prefix,rows.map(t=>t.frame+':'+(level?t.groups.slice(1).map(g=>`${g.leakA}/${g.leakB}(${g.peakA})`).join('|'):t.chain.pixels)).join(' '));
  }
  save(join(dir,'result.json'),{env,meta,plan,rows:all});return all;
});
for(const row of rows){
  assert(!row.hud.html&&!row.hud.scope&&!row.hud.radar,'HUD output changed');
  if(row.level){
    assert.equal(row.offAB,0,'shutter off changed');
    assert(!row.outsideActor,'pose vector outside crew coverage');
    if(row.step===1)assert(!row.blur.pixels&&!row.temporal.pixels&&!row.prior.pixels&&!row.chain.pixels,'camera cut');
  }else assert(!row.targets.some(Boolean)&&!row.posts&&row.direct===2&&row.chain.ge8<185,'Lean direct or >0.02% changed by >=8');
}
// Direct MSAA varies even stock against itself. Compare the same workload's
// summed counts, rather than claiming byte identity across direct renders.
const lean=rows.filter(r=>!r.level),n8=k=>lean.reduce((n,v)=>n+v[k].ge8,0);
assert(n8('chain')<=1.25*n8('aa')+lean.length,'Lean changed above repeated stock tolerance');
const active=rows.filter(row=>row.level&&row.room===1&&row.hold);
const leak=active.flatMap(row=>row.groups).reduce((s,g)=>s+g.leakB,0);
assert.equal(leak,0,'shutter: >7 DN changes from distant pixels across opaque silhouette');
