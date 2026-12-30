// Sent to a single offline context by Playwright before flight.js loads. No wall
// clock substitution: Chromium supplies every animation timestamp and presentation.
export function install(plan) {
  const $=id=>document.getElementById(id);
  const raf=()=>new Promise(requestAnimationFrame);
  const ocean=()=>globalThis.__fleetOcean;
  const tape=Object.create(null);
  let frame,wire,launched=false,retainedRoots=0;
  localStorage.setItem('sc-muted','1');
  localStorage.setItem('sc-quality',String(plan.levels[0]));
  // Only Flight's own two rAF registrations are redirected. Keep its frame function,
  // JSON decoder, HUD clock, snapshot synchronisation and full WebGL draw pipeline.
  globalThis.__fleetFrame=callback=>{ frame=callback; };
  globalThis.__fleetSocket=class {
    constructor() { this.readyState=1; wire=this; queueMicrotask(()=>this.onopen()); }
    send(payload) {
      const msg=JSON.parse(payload);
      if(msg.op==='start') launched=true;
      if(msg.op==='stop') launched=false;
    }
  };
  function emit(packet) { wire.onmessage({data:packet}); }
  function tick(ts) {
    const run=frame; frame=null; run(ts);
    if(!frame || !ocean()?.packet || $('game').hidden) throw Error('Flight loop not active');
  }
  async function enter(name,level) {
    if(!launched) {
      $('launch').click();
      const deadline=performance.now()+10000;
      while(!launched) {
        if(performance.now()>deadline) throw Error('Launch: '+$('note').textContent);
        await raf();
      }
    }
    for(let i=0;i<3 && ocean().level!==level;i++) document.querySelector('#menu .quality').click();
    emit(tape[name][0]);
    Object.assign(ocean(),{az:90,el:10,zoom:102});
    retainedRoots=0;
  }
  function leave() {
    const o=ocean(),roots=Array.from(o.fleet.values(),boat=>boat.root);
    $('leave').click();
    // The next voyage's regular Ocean.reset, invoked now to measure the same empty
    // state at every checkpoint. Do not manually dispose renderer caches or lists.
    o.reset();
    retainedRoots=roots.filter(root=>root.parent).length;
  }
  function resources() {
    const o=ocean(), info=o.r.info;
    return {...info.memory,programs:info.programs.length,craft:o.fleet.size,people:o.people.size,
      shots:o.fx?.shots?.size??null,scars:o.fx?.scars?.size??null,retainedRoots,
      sceneChildren:o.scene.children.length,contextLost:o.r.getContext().isContextLost()};
  }
  async function init() {
    const data=await fetch('replay.tsv.gz');
    const text=await new Response(data.body.pipeThrough(new DecompressionStream('gzip'))).text();
    for(const line of text.trimEnd().split('\n')) {
      const idx=line.indexOf('\t');
      (tape[line.slice(0,idx)]??=[]).push(line.slice(idx+1));
    }
    const gl=ocean().r.getContext(), info=gl.getExtension('WEBGL_debug_renderer_info');
    return {renderer:gl.getParameter(info?info.UNMASKED_RENDERER_WEBGL:gl.RENDERER),
      vendor:gl.getParameter(info?info.UNMASKED_VENDOR_WEBGL:gl.VENDOR),version:gl.getParameter(gl.VERSION),
      timerSupported:!!gl.getExtension('EXT_disjoint_timer_query_webgl2'),dpr:devicePixelRatio,
      webgl:gl.getContextAttributes(),cases:Object.keys(tape)};
  }
  const sections=new Set(['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail']);
  async function audit(image,coverage=true) {
    const o=ocean(),r=o.r,gl=r.getContext(),cam=o.camera;
    const roots=new Map(), queries=[];
    for(const [id,{root}] of o.fleet) roots.set(root,{id,hits:new Set(),triangles:0,calls:0,passed:0,unresolved:0});
    const render=r.renderBufferDirect;
    // Pass-specific GL submissions and depth-test witnesses only on *untimed*
    // frames. Shadows, velocity proxies, particles and HUD do not count as hulls.
    r.renderBufferDirect=function(camera,scene,geo,mat,obj,group) {
      if(camera!==cam || scene!==o.scene || !obj.isMesh) return render.apply(this,arguments);
      let part,owner;
      for(let node=obj;node;node=node.parent) {
        if(sections.has(node.name)) part=node.name;
        if(roots.has(node)) { owner=roots.get(node); break; }
      }
      if(!part||!owner) return render.apply(this,arguments);
      const q=coverage?gl.createQuery():null;
      if(q) gl.beginQuery(gl.ANY_SAMPLES_PASSED,q);
      const before=r.info.render.triangles;
      try { return render.apply(this,arguments); }
      finally {
        if(q) { gl.endQuery(gl.ANY_SAMPLES_PASSED); queries.push([owner,q]); }
        const count=r.info.render.triangles-before;
        if(count>0) { owner.triangles+=count; owner.calls++; owner.hits.add(part); }
      }
    };
    try { tick(await raf()); } finally { r.renderBufferDirect=render; }
    const png=image?o.canvas.toDataURL('image/png').split(',')[1]:null;
    if(queries.length) {
      gl.flush();
      for(let i=0;i<16&&!gl.getQueryParameter(queries.at(-1)[1],gl.QUERY_RESULT_AVAILABLE);i++) await raf();
      for(const [owner,q] of queries) {
        if(!gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE)) owner.unresolved++;
        else if(gl.getQueryParameter(q,gl.QUERY_RESULT)) owner.passed++;
        gl.deleteQuery(q);
      }
    }
    const home=o.s.p;
    const rows=o.packet.world.ships.map(s=>{
      const {p,id,design}=s,root=o.fleet.get(id)?.root,entry=roots.get(root);
      const range=Math.hypot(p.x-home.x,p.y-home.y,p.z-home.z);
      const pos=root?.position.clone().project(cam);
      const onscreen=!!pos && Math.abs(pos.x)<1 && Math.abs(pos.y)<1 && Math.abs(pos.z)<1 && root.visible;
      return {id,design,range,loaded:!!root,distance:root?cam.position.distanceTo(root.position):null,
        x:pos?Math.round((1+pos.x)*innerWidth/2):null,y:pos?Math.round((1-pos.y)*innerHeight/2):null,
        onscreen,sections:entry?.hits.size??0,triangles:entry?.triangles??0,calls:entry?.calls??0,
        depthPassingDraws:coverage?(entry?.passed??0):null,unresolved:entry?.unresolved??0};
    });
    return {rows,level:o.level,post:o.post.level,shadows:r.shadowMap.enabled,viewport:[innerWidth,innerHeight],
      buffer:[gl.drawingBufferWidth,gl.drawingBufferHeight],scope:[o.scope.width,o.scope.height],
      shadowMap:o.system.sun.castShadow?o.system.sun.shadow.mapSize.toArray():null,
      fov:cam.fov,tick:o.packet.world.frame,glError:gl.getError(),png};
  }
  async function warm(name,level) {
    await enter(name,level);
    for(let i=0;i<plan.warm-12;i++) {
      const ts=await raf();
      if(i>0 && !(i%2)) emit(tape[name][i/2]);
      tick(ts);
    }
    return audit(false);
  }
  async function measure(name) {
    const o=ocean(),r=o.r,gl=r.getContext(),ext=gl.getExtension('EXT_disjoint_timer_query_webgl2');
    const frames=[],queries=[];
    if(ext) gl.getParameter(ext.GPU_DISJOINT_EXT);
    for(let i=plan.warm-12;i<plan.warm+plan.frames;i++) {
      const ts=await raf(),at=performance.now();
      if(i%2===0) emit(tape[name][i/2]);
      const ready=performance.now();
      const query=(ext && i>=plan.warm && (i-plan.warm)%8===0)?gl.createQuery():null;
      if(query) gl.beginQuery(ext.TIME_ELAPSED_EXT,query);
      tick(ts);
      if(query) gl.endQuery(ext.TIME_ELAPSED_EXT);
      const end=performance.now();
      if(i<plan.warm) continue;
      const w=o.packet.world,info=r.info.render;
      const sample={at,ts,tick:w.frame,submitMs:end-at,snapshotMs:ready-at,drawMs:end-ready,gpuMs:null,
        loaded:o.fleet.size,people:w.people.length,combat:w.ships.filter(s=>!s.docked&&s.mode===0&&s.combat>0).length,
        shots:w.shots.length,holes:w.holes.length,calls:info.calls,triangles:info.triangles,lines:info.lines,points:info.points,
        ...r.info.memory,programs:r.info.programs.length,jsBytes:i%10===0?(performance.memory?.usedJSHeapSize??null):null};
      frames.push(sample);
      if(query) queries.push([sample,query]);
    }
    const ts=await raf(),at=performance.now();
    frames.forEach((sample,i)=>{
      const next=frames[i+1]??{at,ts};
      sample.frameMs=next.at-sample.at;
      sample.rafMs=next.ts-sample.ts;
    });
    const disjoint=ext?gl.getParameter(ext.GPU_DISJOINT_EXT):null;
    for(const [sample,q] of queries) {
      if(!disjoint && gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE)) sample.gpuMs=gl.getQueryParameter(q,gl.QUERY_RESULT)/1e6;
      gl.deleteQuery(q);
    }
    return {frames,disjoint,glError:gl.getError(),lost:gl.isContextLost()};
  }
  async function cycle(i,level) {
    const name='cycle'+i;
    await enter(name,level);
    const o=ocean(),old=new Map([...o.fleet].map(([id,b])=>[id,b.root]));
    for(let j=0;j<3;j++) tick(await raf());
    const live=resources();
    emit(tape[name][1]);
    for(let j=0;j<3;j++) tick(await raf());
    const split=o.packet.world.ships.filter(s=>s.mode===3).length;
    const t=performance.now();
    emit(tape[name][2]);
    const replaceMs=performance.now()-t;
    for(let j=0;j<4;j++) tick(await raf());
    const replaced=[...old].filter(([id,root])=>!o.fleet.has(id)&&!root.parent).length;
    const probe=await audit(false,false);
    return {split,replaced,replaceMs,live,probe};
  }
  globalThis.fleetBench={init,warm,measure,audit,cycle,leave,resources,ready:()=>launched};
}
