import {shoot} from './shot.mjs';
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync,existsSync} from 'node:fs';
import {join} from 'node:path';
import {gzipSync} from 'node:zlib';

export async function capture(page,out,hash,preview){
 const rows=[],actions=existsSync(join(out,'action.json'))?JSON.parse(readFileSync(join(out,'action.json'))):null;
 const selected=new Set(['24-deck-1280','24-board-1280','24-defend-800','05-below-1280','24-melee-1280','24-deck-800','24-cabin-1280','24-deck-1280-lean','02-defend-1280','10-cross-1280']);
 const sizes=[[1280,720,1],[800,520,1],[1920,1080,1],[1280,720,0],[1280,720,2]];
 const scenarios=['02','05','10','24'].flatMap(id=>['deck','board','cabin','below','helm','defend','cross'].map(tag=>id+'-'+tag));
 for(const [width,height,level] of sizes){
  const names=preview?['24-deck','24-board','05-below']:level===1&&width===1280?[...scenarios,'24-before','24-clear',...(actions?['24-melee']:[])]:
   level===1?['24-deck','24-board','24-defend','05-cabin','02-board','10-cross']:['24-deck','24-board','05-cabin','24-clear'];
  await page.setViewportSize({width,height});
  for(const name of names){
   const key=`${name}-${width}`+['-lean','','-cinema'][level], save=selected.has(key);
   const action=name==='24-melee'?actions:null, record={key,name,width,height,level,arm:{}};
   let ref,mask;
   for(const arm of name==='24-deck'&&width===1280&&level===1?['before','repeat','after']:['before','after']){
    const {scene,samples,pixels,changed,maxDelta,outside,bounds}=await page.evaluate(shoot,{name,arm,level,action});
    const {hands,world,projection,fills,hud,scope,posted,effects,...cost}=scene;
    const masks=hash(JSON.stringify(pixels.map(t=>t.slice(0,4))));
    const compare={cost,coords:hash(JSON.stringify([world,projection,hands])),fx:hash(JSON.stringify([effects,posted])),hud:hash(JSON.stringify([hud,fills,scope])),masks};
    if(!ref){ref=compare;mask=pixels;Object.assign(record,{...compare,actors:hands.length,signals:posted,trailVertices:effects.length/3,
      cyan:fills.filter(x=>x[0]==='#62fff4').length,gold:fills.filter(x=>x[0]==='#ffce81').length});}
    else assert.deepEqual(compare,ref,'different pose, depth mask, effects, HUD, cost or camera '+key);
    const other=samples.filter(h=>!h.own),withSignal=other.filter(h=>h.friend?h.blue-h.red>=8:h.red-h.blue>=8).length;
    record.arm[arm]={...compare,changed,maxDelta,outside,bounds,withSignal,samples};
    if(arm==='repeat')assert.ok(maxDelta<=1,'A/A mismatch '+key+': '+maxDelta);
    if(save&&arm!=='repeat'){
     const png=await page.screenshot({path:join(out,key+'-'+arm+'.png'),animations:'disabled'});
     record.arm[arm].png=hash(png);
     if(arm==='after'&&level){
      const ink=mask.map(([x,y,id,s,r,g,b],i)=>[x,y,id,s,r,g,b,...pixels[i].slice(4)]);
      writeFileSync(join(out,key+'.samples.json.gz'),gzipSync(JSON.stringify(ink)));
     }
    }
   }
   const {before,after}=record.arm;
   console.log(`${key} | ${before.withSignal}->${after.withSignal} | changed ${after.changed}, outside ${after.outside} | ${ref.cost.calls} calls / ${ref.cost.triangles} tris`);
   rows.push(record);
   writeFileSync(join(out,'renders.json'),JSON.stringify(rows,null,1));
   if(/-(clear|before)$/.test(name))assert.equal(after.maxDelta,0,'unchallenged crew must be identical');
   else{
    assert.equal(record.actors,24);assert.equal(record.cyan,4);assert.ok(record.gold>=8);
    assert.ok(after.changed>0,'unchanged battle');
   }
  }
  if(preview)break;
 }
 return rows;
}
