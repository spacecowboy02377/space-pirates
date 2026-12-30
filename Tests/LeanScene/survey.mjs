import assert from 'node:assert/strict';
import {run,save} from './bench.mjs';

await run(process.argv[2]??'survey',async({page,dir,validate})=>{
  const results={};
  for(const name of ['range','packed','rangeDown','launch','nadir','sky','cabin','market','deck','keel','board','invasion','return','defend','gun','watch','high','cinema','back']){
    const row=await page.evaluate(async name=>{
      const {o,sys,gl,enter,audit,render,matrices}=lab;
      const level=({high:1,cinema:2})[name]??0;
      await enter(['high','cinema','back'].includes(name)?'range':name,level);
      const matrix=matrices();if(level)lab.emit('range',45);
      const a=await audit(false,!!level);
      // A diagnostic upper bound only: visibility at draw time isn't enough to
      // establish whether any of these layers survive later depth writes.
      if(!level){
        const pixels=()=>{const buf=new Uint8Array(o.canvas.width*o.canvas.height*4);render();gl.readPixels(0,0,o.canvas.width,o.canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,buf);return buf;};
        const before=pixels();sys.air.visible=false;const after=pixels();sys.air.visible=true;
        let changed=0;for(let i=0;i<before.length;i+=4)if(before[i]!==after[i]||before[i+1]!==after[i+1]||before[i+2]!==after[i+2])changed++;
        a.planetChangedPixels=changed;
      }
      return {...a,matrix};
    },name);
    assert.equal(Object.values(row.layers).reduce((n,g)=>n+g.triangles,0),row.total.triangles);
    if(['range','packed','high','cinema','back'].includes(name))row.verified=validate(name==='packed'?name:'range',row);
    results[name]=row;save(dir,'survey.json',results);
    console.log(name,row.fov,row.total.calls,row.total.triangles,'planetPixels',row.planetChangedPixels,
      Object.entries(row.layers).map(([key,g])=>`${key}:${g.triangles||g.points}(${g.passed}/${g.calls})`).join(' '));
    if(['range','cabin','market'].includes(name))console.log(row.matrix);
  }
});
