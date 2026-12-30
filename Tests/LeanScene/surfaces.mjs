import assert from 'node:assert/strict';
import {run,save} from './bench.mjs';

// Request the Cinema pixel ceiling once, then inspect what each real menu option
// actually allocated. These are logical uncompressed attachment payloads, not
// process memory, residency, bandwidth, or a profiler's VRAM measurement.
await run(process.argv[2]??'surfaces',async({page,dir})=>{
  await page.setViewportSize({width:2560,height:1440});
  const output=[];
  for(const level of [0,1,2,0]){
    const row=await page.evaluate(async level=>{
      const {o,gl,r,sys,enter,quality,require}=lab;
      await enter('range',level);const q=quality(level),p=o.post;
      require(!r.getRenderTarget(),'frame did not finish on screen');
      const frames=[];
      function inspect(name,target){
        if(name!=='screen'&&!target)return;
        r.setRenderTarget(target);
        const dim=target?[target.width,target.height]:q.buffer;
        const color=['RED','GREEN','BLUE','ALPHA'].map(k=>gl.getParameter(gl[k+'_BITS']));
        const depth=gl.getParameter(gl.DEPTH_BITS),samples=Math.max(1,gl.getParameter(gl.SAMPLES));
        const bytes=dim[0]*dim[1]*samples*(depth+color.reduce((a,b)=>a+b))/8;
        frames.push({name,dim,color,depth,samples,bytes});
      }
      try{
        inspect('screen',null);
        for(const k of ['color','a','b','velocity','halo'])inspect(k,p[k]);
        inspect('shadow',sys.sun.shadow.map);
      }finally{r.setRenderTarget(null);}
      require(gl.getError()===gl.NO_ERROR&&!gl.isContextLost(),'invalid attachment query');
      return {...q,frames,offscreenBytes:frames.slice(1).reduce((s,f)=>s+f.bytes,0)};
    },level);
    assert.deepEqual(row.buffer,[[1280,720],[1920,1080],[2560,1440]][level]);
    assert.equal(row.frames.length,level?7:1);
    assert.equal(row.post,level);assert.equal(row.shadows,!!level);
    output.push(row);save(dir,'attachments.json',output);
    console.log(row.setting,JSON.stringify(row.frames),'offscreen MiB',row.offscreenBytes/1048576);
  }
  assert.deepEqual(output[0],output.at(-1));
});
