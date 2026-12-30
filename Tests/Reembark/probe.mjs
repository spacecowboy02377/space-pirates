// Runs before the staged ES module. Only the application WebSocket is substituted.
// The browser clock, rAF, timers, graphics, game UI and stop/reset behavior stay live.
export function install() {
  const $ = sel => document.querySelector(sel);
  const check = (ok,why) => { if (!ok) throw Error(why); };
  const nativeFrame = requestAnimationFrame.bind(window), nativeTimer = setTimeout.bind(window);
  const tick = () => new Promise(resolve=>nativeFrame(resolve));
  const timers=new Map(), frames=new Map(), callbacks={started:0,fired:0,cancelled:0,peak:0,draws:0,frames:0};
  let generation=0, ocean, socket, lastReset, sent=[], snapshots=0, renders=0, stageDraws={}, phaseDraws={};
  let lastTimer=0, sockets=0, media=0, canvases=0;
  localStorage.setItem('sc-quality','0'); localStorage.setItem('sc-muted','1');
  if(navigator.mediaDevices) navigator.mediaDevices.getUserMedia=async()=>{media++;throw Error('No microphone in test');};
  const audioNodes=new Set(), makeSource=AudioContext.prototype.createBufferSource;
  AudioContext.prototype.createBufferSource=function(){
    const node=makeSource.call(this);audioNodes.add(new WeakRef(node));return node;
  };
  function audioListeners(){
    let ended=0;
    for(const w of audioNodes){const node=w.deref();if(!node)audioNodes.delete(w);else if(node.onended)ended++;}
    return {nodes:audioNodes.size,ended};
  }
  // Our own waits use the native functions saved above and don't appear as Flight work.
  window.requestAnimationFrame=fn=>{
    const id=nativeFrame(t=>{frames.delete(id);callbacks.frames++;fn(t);});
    frames.set(id,fn.name);return id;
  };
  const cancel=window.cancelAnimationFrame.bind(window);
  window.cancelAnimationFrame=id=>{frames.delete(id);cancel(id);};
  const watchdogs=()=>[...timers.values()].filter(t=>t.watch);
  for(const kind of ['Timeout','Interval']) {
    const repeating=kind==='Interval', set=window['set'+kind].bind(window), clear=window['clear'+kind].bind(window);
    window['set'+kind]=(fn,delay,...args)=>{
      if(typeof fn!=='function') return set(fn,delay,...args);
      const site=new Error().stack.split('\n').find(l=>l.includes('/flight.js:'))?.trim()??'other';
      const watch=!repeating&&delay===18000&&site!=='other';
      const id=set(function(...xs){
        if(!repeating) timers.delete(id);
        if(watch) callbacks.fired++;
        return fn.apply(this,xs);
      },delay,...args);
      timers.set(id,{kind,delay,site,watch,generation});
      if(watch){callbacks.started++;callbacks.peak=Math.max(callbacks.peak,watchdogs().length);lastTimer=performance.now();}
      return id;
    };
    window['clear'+kind]=id=>{if(timers.get(id)?.watch)callbacks.cancelled++;timers.delete(id);clear(id);};
  }
  const glCounts={}, proto=WebGL2RenderingContext.prototype;
  const liveGL={};
  for(const kind of ['Texture','Program','Buffer','VertexArray','Framebuffer','Renderbuffer']) {
    const make=proto['create'+kind], drop=proto['delete'+kind];
    const index=new WeakMap(),refs=new Set(),stats=glCounts[kind]={alloc:0,freed:0,expired:0};
    proto['create'+kind]=function(...args){
      const obj=make.apply(this,args);
      if(obj && this.canvas.id==='sky') {const weak=new WeakRef(obj);index.set(obj,weak);refs.add(weak);stats.alloc++;}
      return obj;
    };
    proto['delete'+kind]=function(obj){
      const result=drop.call(this,obj);
      if(refs.delete(index.get(obj)))stats.freed++;
      return result;
    };
    liveGL[kind]=gl=>{
      let active=0;
      for(const ref of refs){
        const v=ref.deref();if(!v){stats.expired++;refs.delete(ref);continue;}
        if(gl['is'+kind](v))active++;
      }
      return {...stats,tracked:refs.size,active};
    };
  }
  const cohorts=[];
  function remember(){
    const refs=[];
    const add=(type,obj)=>{if(obj)refs.push([type,new WeakRef(obj)]);};
    const o=ocean;
    add('packet',o.packet);add('world',o.packet.world);add('hand',o.hand);add('ship',o.s);
    for(const boat of o.fleet.values()) {
      add('vessel',boat);add('root',boat.root);add('model',boat.model);add('wake',boat.wake);
      for(const jet of boat.wake.jets){add('jetGeometry',jet.mesh.geometry);add('jetMaterial',jet.mesh.material);}
      for(const p of boat.canvasWind?.panels??[])add('cloth',p.live);
      for(const m of boat.damage.clones)add('perforated',m);
    }
    for(const obj of o.people.values()){
      add('actor',obj);
      const badge=obj.children.find(p=>p.name==='Livery');
      if(badge){add('badge',badge);add('liveryMap',badge.material.map);}
    }
    for(const b of o.fencing.bodies.values()){add('body',b);add('rig',b.rig);add('boneMap',b.rig?.mesh.skeleton.boneTexture);}
    for(const g of o.fencing.bank.cache.values())add('poseGeometry',g);
    for(const node of o.system.nodes.values())add('lodeRoot',node);
    for(const scar of o.fx.scars.values())add('scar',scar);
    add('breachMesh',o.breach.mesh); add('fieldMesh',o.field.mesh); add('grapnelMesh',o.grapnels.batch?.mesh);
    cohorts.push({generation,refs});
    return refs.length;
  }
  function survivors(){
    const groups=[];
    for(let k=cohorts.length-1;k>=0;k--){
      const c=cohorts[k],types={};
      c.refs=c.refs.filter(([type,ref])=>{if(!ref.deref())return false;types[type]=(types[type]??0)+1;return true;});
      if(!c.refs.length)cohorts.splice(k,1);else groups.push({generation:c.generation,alive:c.refs.length,types});
    }
    return groups;
  }
  const three=()=>{
    const {memory,programs}=ocean.r.info;
    return {...memory,programs:programs.length,usedTimes:programs.reduce((n,p)=>n+p.usedTimes,0)};
  };
  const world=()=>({packet:!!ocean.packet,hand:!!ocean.hand,ship:!!ocean.s,home:!!ocean.home,
    fleet:ocean.fleet.size,people:ocean.people.size,lodes:ocean.system.nodes.size,
    bodies:ocean.fencing.bodies.size,poseBank:ocean.fencing.bank.cache.size,
    scars:ocean.fx.scars.size,sparks:ocean.fx.sparks.count,particles:ocean.fx.particles.length,
    salvos:ocean.salvos.live,wreckage:ocean.wreckage.count,field:!!ocean.field.mesh,breach:!!ocean.breach.mesh,
    grapnels:!!ocean.grapnels.batch,cutter:ocean.cutter.used,cutterPool:ocean.cutter.pool.length,
    market:ocean.market.visible,cabin:ocean.cabin.visible,weather:ocean.weather.visible,
    sceneChildren:ocean.scene.children.length,flowPanels:ocean.post.flow.panels.size});
  // Renderer-lifetime objects, contrasted with the launch-scoped weak witnesses above.
  function inventory(){
    const o=ocean,items={};
    const add=(key,node)=>{
      if(!node)return;
      const geos=new Set(),materials=new Set(),textures=new Set(),arrays=new Set();
      node.traverse(m=>{
        if(!m.geometry)return;
        geos.add(m.geometry);
        for(const a of [...Object.values(m.geometry.attributes),m.geometry.index])if(a?.array)arrays.add(a.array.buffer);
        for(const mat of [m.material].flat()){
          materials.add(mat);
          for(const t of Object.values(mat))if(t?.isTexture)textures.add(t);
          for(const t of Object.values(mat.uniforms??{}))if(t.value?.isTexture)textures.add(t.value);
        }
        if(m.skeleton?.boneTexture)textures.add(m.skeleton.boneTexture);
      });
      items[key]={root:node.id,geometries:geos.size,materials:materials.size,textures:textures.size,
        uniqueAttributeBytes:[...arrays].reduce((n,a)=>n+a.byteLength,0),
        uploadedTextures:[...textures].filter(t=>o.r.properties.has(t)&&o.r.properties.get(t).__webglTexture).length};
    };
    for(const name of ['salvos','wreckage','breach','field','slipstream'])add(name,o[name].mesh);
    add('market',o.market);add('cabin',o.cabin);add('deck',o.weather);add('berth',o.berth.root);
    add('sparks',o.fx.sparks);add('cutter',o.cutter.root);add('orbit',o.system.air);add('firstLode',o.system.nodes.values().next().value);
    add('scene',o.scene);
    for(const [id,boat] of o.fleet)add('vessel'+id,boat.root);
    return {items,models:Object.keys(o.yard.models).length,lods:o.yard.lods.size,materials:o.yard.materials.size,
      renderList:['opaque','transparent','transmissive'].map(k=>o.r.renderLists.get(o.scene,0)[k].length),
      foleyBuffers:Object.keys(window.__audio.buffers).length,
      programs:o.r.info.programs.map(p=>({id:p.id,name:p.name,uses:p.usedTimes}))};
  }
  function bind(o){
    check(!ocean,'Second Ocean'); ocean=o;canvases++;
    const draw=o.draw,reset=o.reset,submit=o.r.renderBufferDirect;
    o.reset=function(){
      const pre=world();reset.call(this);lastReset={pre,post:world(),three:three()};
    };
    o.draw=function(...args){draw.apply(this,args);renders++;callbacks.draws++;};
    o.r.renderBufferDirect=function(cam,scene,g,m,obj,group){
      const name=obj.name||'',tag=name.startsWith('Curtain_')?'Curtain':
        /^(Livery|Heraldry|PoseRig|Ion wake|Trim pulse|Watch \/|Salvos \/|Wreckage \/|Moonside \/|Solar wind \/|Breach \/|Boarding \/|Cutter|Ore |Mining |Signal enamel)/.test(name)?name:
        obj===o.fx?.sparks&&obj.count?'Sparks':obj.parent===o.berth?.root?'Berth':obj.parent===o.cabin?'Cabin':null;
      if(tag&&g.drawRange.count>0){stageDraws[tag]=(stageDraws[tag]??0)+1;phaseDraws[tag]=(phaseDraws[tag]??0)+1;}
      return submit.call(this,cam,scene,g,m,obj,group);
    };
    return o;
  }
  class Local {
    constructor(){sockets++;socket=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
    send(text){
      check(typeof text==='string','Unexpected voice');
      const {op,key,x,y,z,design,mode,raid,name,join}=JSON.parse(text);
      sent.push({op,key,x,y,z,design,mode,raid,name,join});
    }
    close(){this.readyState=3;}
  }
  const click=sel=>{const node=$(sel);check(node?.getClientRects().length&&!node.disabled,'Unavailable: '+sel);node.click();};
  function key(code,down=true){
    const evt=type=>document.activeElement.dispatchEvent(new KeyboardEvent(type,{code,key:code,bubbles:true,cancelable:true}));
    if(down!==false)evt('keydown');if(down!=='hold')evt('keyup');
  }
  const keys={brake:'KeyC',cabin:'Digit2',deck:'Digit3',helm:'Digit1',market:'KeyG',dock:'KeyO','tab:5':'KeyJ',look:'Digit5',flare:'KeyL',primary:'Space',ore:'KeyN',course:'Enter',mine:'KeyM'};
  async function step({tag,step,packet,mode,name,design,raid}){
    sent=[];phaseDraws={};
    if(step==='launch'){
      generation++;stageDraws={};lastReset=null;
      click(`[data-mode="${mode}"]`);click(`[data-design="${design}"]`);
      if(mode!=='join')click(`[data-raid="${+raid}"]`);
      $('#callsign').value=name;
      if(mode!=='solo')$('#code').value='OfflineFixture';
      if(mode==='join')$('#join').value='-1';
      click('#launch');
      const limit=performance.now()+90000;
      while(!sent.some(x=>x.op==='start')){
        check(performance.now()<limit&&!$('#note.bad'),'Launch: '+$('#note').innerText);await tick();
      }
      const starts=sent.filter(x=>x.op==='start');const start=starts[0];
      check(starts.length===1&&start.mode===mode&&start.design===design&&start.name===name&&
        (mode==='join'?start.join===-1:start.raid===raid),'Wrong launch');
    }else if(step==='forward'||step==='still'){
      key('KeyW',step==='forward'?'hold':false);
      check(sent.some(x=>x.op==='move'&&x.z===(step==='forward'?1:0)),step+' rejected');
    }else if(keys[step]||step==='relaunch'){
      if(step==='relaunch')click('#loss button');else key(keys[step]);
      check(sent.filter(x=>x.op==='press'&&x.key===step).length===1,step+' not sent');
    }else check(['captainDock','drop','restored','hostEnded','breach','split','ready','cruise','arrived','cutting'].includes(step),'Unexpected '+step);
    const old=renders;
    socket.onmessage({data:packet}); snapshots++;
    if(step==='hostEnded')return finish(true);
    await tick();await tick();
    if(step==='ready')while($('#loss button').disabled&&renders-old<20)await tick();
    const o=ocean,w=o.packet.world;
    check(renders>old&&o.r.info.render.calls&&o.r.info.render.triangles>0&&!$('#game').hidden,'No draw for '+step);
    check(o.level===0&&o.post.level===0&&window.__audio.mute&&window.__audio.master.gain.value===0,'Expected muted Lean');
    return {tag,step,generation,snapshots,frame:w.frame,room:o.hand.room,name:o.hand.name,player:o.hand.id,ship:o.s.id,
      design:o.s.design,rank:o.hand.rank,online:o.packet.online,host:o.packet.host,links:o.packet.channels,
      docked:o.s.docked,tab:o.packet.ui.tab,mode:o.s.mode,shots:w.shots.length,holes:w.holes.length,
      calls:o.r.info.render.calls,triangles:o.r.info.render.triangles,draws:renders-old,submits:phaseDraws,
      world:world(),three:three(),sent,intervals:[...timers.values()].filter(t=>t.kind==='Interval').length,
      reset:step==='launch'?lastReset:undefined};
  }
  async function finish(auto=false){
    if(!auto){sent=[];key('Escape');check(!$('#pause').hidden,'Not paused');click('#leave');}
    const old=renders;await tick();await tick();
    check($('#game').hidden&&!$('#menu').hidden&&old===renders&&sent.filter(x=>x.op==='stop').length===1,'Failed leave');
    return {generation,auto,sent,submits:stageDraws,notice:$('#note').textContent};
  }
  function checkpoint(detail=false){
    const gl=ocean.r.getContext(), ext=gl.getExtension('WEBGL_debug_renderer_info');
    const counts=Object.fromEntries(Object.entries(liveGL).map(([k,f])=>[k,f(gl)]));
    return {generation,elapsed:Math.round(performance.now()),frames:[...frames.values()],timers:[...timers.values()],
      callbacks:{...callbacks,watchdogs:watchdogs().length},sockets,canvases,media,dom:document.getElementsByTagName('*').length,
      audio:audioListeners(),timings:performance.getEntriesByType('resource').length,
      level:ocean.level,muted:window.__audio.mute,bus:Object.keys(window.__audio.bus).length,oneShots:window.__audio.effects.size,
      renderer:ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER),
      size:[gl.drawingBufferWidth,gl.drawingBufferHeight],gl:counts,error:gl.getError(),lost:gl.isContextLost(),
      three:three(),world:world(),alive:survivors(),inventory:detail?inventory():undefined};
  }
  async function drain(){
    // Wait for real launch deadlines without replacing, shortening or invoking their callbacks.
    while(watchdogs().length){check(performance.now()-lastTimer<26000,'Timer failed to settle');await new Promise(r=>nativeTimer(r,125));}
    await tick();await tick();
  }
  async function deadlineCases(){
    // Separate post-reload negative control. No packet is supplied for either join.
    async function begin(){
      sent=[];generation++;click('[data-mode="join"]');$('#code').value='OfflineFixture';click('#launch');
      for(let i=0;i<200&&!sent.some(x=>x.op==='start');i++)await tick();
      check(sent.some(x=>x.op==='start'&&x.mode==='join')&&!$('#loading').hidden,'Join never armed');
      return watchdogs().length;
    }
    const armed=await begin();click('#loading button');await tick();
    const afterCancel=watchdogs().length;
    check(sent.filter(x=>x.op==='stop').length===1&&!$('#menu').hidden&&$('#loading').hidden,'Cancel did not return');
    const next=await begin(),start=performance.now();await drain();
    const elapsed=performance.now()-start;
    check($('#note.bad')?.innerText.startsWith('Join timed out.')&&$('#loading').hidden&&!$('#menu').hidden&&
      sent.filter(x=>x.op==='stop').length===1&&elapsed>17000,'Live launch timeout broken');
    return {armed,afterCancel,next,elapsed,post:watchdogs().length,callbacks};
  }
  window.bench={bind,Local,step,finish,checkpoint,remember,drain,deadlineCases};
}
