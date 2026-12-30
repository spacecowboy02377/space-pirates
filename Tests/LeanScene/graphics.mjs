import assert from 'node:assert/strict';
import {stats} from '../FleetPerf/metrics.mjs';
import {run,save} from './bench.mjs';
import {installTiming,summarize} from './timing.mjs';

// Compare real quality menu options and a diagnostic tessellation substitution.
// Do not change the Flight camera, shader, rotation, scale, textures or materials.
await run(process.argv[2]??'graphics',async({page,dir,validate})=>{
  await page.evaluate(installTiming);
  const menu=[];
  for(const level of [0,1,2,2,1,0]){
    const {audit,samples}=await page.evaluate(async level=>{
      const {o,enter,raf,trim,emit,pairs,audit}=lab;
      await enter('range',level);
      for(let i=0;i<8;i++){await raf();emit('range',45+i);o.draw(1/60,false,trim);}
      // A & B here are consecutive frames at the SAME menu setting; both
      // consume real combat states, not redraws of a frozen post-processing pass.
      let j=53;
      const samples=await pairs(8,()=>{emit('range',j++);o.draw(1/60,false,trim);});
      emit('range',j);return {audit:await audit(false,true),samples:samples.flatMap(p=>[p.A,p.B])};
    },level);
    audit.verified=validate('range',audit);
    if(level)assert(audit.layers.shadow.triangles>0&&audit.layers.velocity.triangles>0);
    else assert(!audit.layers.shadow&&!audit.layers.velocity&&!audit.layers.post);
    menu.push({audit,samples});
  }
  const byQuality={};
  for(const level of [0,1,2]){
    const rows=menu.filter(w=>w.audit.level===level),frames=rows.flatMap(r=>r.samples);
    const result=byQuality[level]={};
    for(const key of ['calls','triangles','gpu','submit'])result[key]=stats(frames.map(f=>f[key]));
    console.log('quality',level,'calls',result.calls.p50,'tris',result.triangles.p50,'GPU',result.gpu.p50,'submit',result.submit.p50);
  }
  save(dir,'menu.json',{byQuality,menu});
  const terrain={};
  for(const name of ['range','launch','nadir','market','cabin','board']){
    const row=await page.evaluate(async name=>{
      const {o,r,sys,gl,pairs,enter,render,raf}=lab;await enter(name);
      const glow=sys.air.children.find(n=>n!==sys.earth&&n!==sys.clouds&&n!==sys.moon),nodes=[sys.earth,sys.clouds,sys.moon,glow];
      const full=nodes.map(n=>n.geometry),Sphere=full[0].constructor;
      const primary=new Sphere(1,96,64),secondary=new Sphere(glow.geometry.parameters.radius,72,44);
      const half=[primary,primary,primary,secondary];
      const draw=b=>{for(let i=0;i<4;i++)nodes[i].geometry=(b?half:full)[i];render();};
      for(let i=0;i<8;i++){await raf();draw(i%2===1);}
      const samples=await pairs(16,draw);
      const pixels=b=>{const buf=new Uint8Array(o.canvas.width*o.canvas.height*4);draw(b);gl.readPixels(0,0,o.canvas.width,o.canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,buf);return buf;};
      const a=pixels(false),b=pixels(true);let changed=0,over8=0,over32=0,total=0,max=0;
      for(let i=0;i<a.length;i+=4){
        const e=Math.max(Math.abs(a[i]-b[i]),Math.abs(a[i+1]-b[i+1]),Math.abs(a[i+2]-b[i+2]));
        changed+=Number(e>0);over8+=Number(e>8);over32+=Number(e>32);total+=e;max=Math.max(max,e);
      }
      draw(false);primary.dispose();secondary.dispose();
      return {samples,diff:{pixels:a.length/4,changed,over8,over32,max,meanPeak:total/(a.length/4)}};
    },name);
    const summary=summarize(row.samples);terrain[name]={...row,summary};
    console.log(name,'tri cut',summary.triangles.saved.p50,'GPU saved',summary.gpu.saved.p50,'n+',summary.gpu.wins,'AB/BA',summary.gpu.AB,summary.gpu.BA,'changed >8',row.diff.over8,'max',row.diff.max);
    save(dir,'terrain.json',terrain);
  }
});
