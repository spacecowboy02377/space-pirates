// These two functions execute inside an offline Playwright context. Only Flight's
// rAF registrations and socket are intercepted. The application creates Ocean.
export function install(){
  localStorage.setItem('sc-muted','1');localStorage.setItem('sc-quality','0');
  globalThis.AudioContext=class{constructor(){throw Error('audio not permitted');}};
  globalThis.__fleetSocket=class{
    constructor(){window.wire=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
    send(text){if(JSON.parse(text).op==='start')window.go=true;}
  };
  globalThis.__fleetFrame=fn=>window.flight=fn;
}
export function inventory(data){
  const o=window.__fleetOcean,r=o.r,gl=r.getContext(),sys=o.system,cam=o.camera;
  const debug=gl.getExtension('WEBGL_debug_renderer_info'),ext=gl.getExtension('EXT_disjoint_timer_query_webgl2');
  const require=(cond,msg)=>{if(!cond)throw Error(msg);};
  const raf=()=>new Promise(requestAnimationFrame),trim={x:0,y:0};
  function quality(level){
    for(let i=0;i<3&&o.level!==level;i++)document.querySelector('#menu .quality').click();
    require(o.level===level,'menu detail mismatch');
    return {level,setting:document.querySelector('#menu .quality').textContent,persisted:localStorage.getItem('sc-quality'),post:o.post.level,
      shadows:r.shadowMap.enabled,shadowMap:sys.sun.castShadow?sys.sun.shadow.mapSize.toArray():null,
      viewport:[innerWidth,innerHeight],buffer:[gl.drawingBufferWidth,gl.drawingBufferHeight],scope:[o.scope.width,o.scope.height]};
  }
  function emit(name,index=0){wire.onmessage({data:data[name][index]});require(o.packet&&o.hand,'snapshot not delivered');}
  function selected(name){
    const tag=({nadir:'launch',sky:'launch',rangeDown:'range'})[name]??name;
    const orbit={range:[90,10,102],packed:[90,10,102],rangeDown:[90,32,102],nadir:[88,78,72],sky:[88,-53,72]}[name];
    return {tag,orbit};
  }
  async function enter(name,level=0){
    const {tag,orbit}=selected(name);quality(level);o.reset();
    const battle=data[tag].length>1;
    for(let i=0;i<5;i++){
      if(battle||!i)emit(tag,battle?40+i:0);
      if(orbit)[o.az,o.el,o.zoom]=orbit;
      flight(await raf());
    }
    require(o.packet.world.frame===JSON.parse(data[tag][battle?44:0]).world.frame,'wrong packet');
  }
  const project=p=>p.clone().project(cam).toArray();
  const names=['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail'];
  function groups(){
    const map=new Map([[sys.earth,'earth'],[sys.clouds,'clouds'],[sys.air,'haze'],[sys.moon,'moon'],[sys.stars,'stars'],
      [o.scene.getObjectByName('Solar curtain / deep field'),'sky'],[sys.home,'port'],[o.market,'market'],[o.cabin,'cabin'],[o.weather,'deck'],
      [o.fx.sparks,'sparks'],[o.salvos.mesh,'salvos'],[o.breach.mesh,'breach'],[o.scene.getObjectByName('Boarding / grapnels'),'grapnels'],[o.field.mesh,'field'],[o.wreckage.mesh,'wreckage'],
      [o.scene.getObjectByName('Boarding / blade & coil'),'fencing'],[o.slipstream.mesh,'slipstream']]);
    for(const node of sys.nodes.values())map.set(node,'lodes');
    for(const guy of o.people.values())map.set(guy,'crew');
    for(const boat of o.fleet.values())map.set(boat.root,'ships');
    return map;
  }
  const family=(map,obj)=>{for(let p=obj;p;p=p.parent)if(map.has(p))return map.get(p);return 'other';};
  const render=()=>{r.info.reset();o.post.draw(o.scene,cam,1/60);};
  // Read the actual resolved WebGL samples. A 2D canvas is only the lossless
  // PNG encoder; it performs no scaling, alpha blending, or compositing.
  function png(){
    const {width:w,height:h}=o.canvas,bytes=new Uint8Array(w*h*4);
    gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,bytes);
    const c=document.createElement('canvas');c.width=w;c.height=h;
    const ctx=c.getContext('2d',{willReadFrequently:true}),img=ctx.createImageData(w,h);
    for(let y=0;y<h;y++)img.data.set(bytes.subarray(y*w*4,(y+1)*w*4),(h-y-1)*w*4);
    ctx.putImageData(img,0,0);return c.toDataURL('image/png').split(',')[1];
  }
  function matrices(){
    const map=groups(),counts={};let base=o.scene;
    while(!Object.hasOwn(base,'updateMatrix'))base=Object.getPrototypeOf(base);
    const update=base.updateMatrix;
    base.updateMatrix=function(){
      let hidden=false;for(let p=this;p;p=p.parent)if(!p.visible)hidden=true;
      const id=family(map,this),m=counts[id]??={compositions:0,hidden:0};m.compositions++;if(hidden)m.hidden++;
      return update.call(this);
    };
    try{o.draw(1/60,false,trim);}finally{base.updateMatrix=update;}
    return counts;
  }
  async function audit(capture=false,advance=false){
    const map=groups(),layers={},queries=[],owners=new Map(),panels=[];
    for(const [id,boat] of o.fleet){
      owners.set(boat.root,{id,sections:new Set(),calls:0,triangles:0,passed:0});
      for(const p of boat.canvasWind?.panels??[])if(p.mesh.geometry===p.live)panels.push([id,p.mesh.name,p.live.attributes.position.version]);
    }
    const draw=r.renderBufferDirect;
    r.renderBufferDirect=function(camera,scene,geo,mat,obj){
      const main=camera===cam&&scene===o.scene;
      const id=main?family(map,obj):camera===sys.sun.shadow.camera?'shadow':scene===o.post.screen?'post':'velocity';
      const layer=layers[id]??={calls:0,triangles:0,points:0,lines:0,transparent:0,passed:0};
      let section,owner;
      if(main&&id==='ships')for(let p=obj;p;p=p.parent){
        if(names.includes(p.name))section=p.name;
        if(owners.has(p)){owner=owners.get(p);break;}
      }
      const before={...r.info.render};const q=main?gl.createQuery():null;
      if(q)gl.beginQuery(gl.ANY_SAMPLES_PASSED,q);
      try{return draw.apply(this,arguments);}finally{
        if(q){gl.endQuery(gl.ANY_SAMPLES_PASSED);queries.push({q,layer,owner:section&&owner});}
        const info=r.info.render;
        for(const field of ['calls','triangles','points','lines'])layer[field]+=info[field]-before[field];
        if(mat.transparent)layer.transparent+=info.calls-before.calls;
        if(section&&owner&&info.triangles>before.triangles){owner.sections.add(section);owner.calls++;owner.triangles+=info.triangles-before.triangles;}
      }
    };
    try{if(advance)o.draw(1/60,false,trim);else render();}finally{r.renderBufferDirect=draw;}
    const total={...r.info.render};const frame=capture?png():null;
    gl.flush();
    for(let i=0;i<40&&!gl.getQueryParameter(queries.at(-1).q,gl.QUERY_RESULT_AVAILABLE);i++)await raf();
    for(const {q,layer,owner} of queries){
      require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'unresolved coverage query');
      if(gl.getQueryParameter(q,gl.QUERY_RESULT)){layer.passed++;if(owner)owner.passed++;}gl.deleteQuery(q);
    }
    const rows=o.packet.world.ships.map(s=>{
      const {id,design,p}=s,origin=o.s.p,boat=o.fleet.get(id),root=boat?.root,entry=owners.get(root);
      const pos=root?project(root.position):null;
      return {id,design,range:Math.hypot(p.x-origin.x,p.y-origin.y,p.z-origin.z),loaded:!!root,projected:pos,
        distance:root?cam.position.distanceTo(root.position):null,onscreen:!!root&&root.visible&&pos.every(n=>Math.abs(n)<1),
        sections:entry?.sections.size??0,calls:entry?.calls??0,triangles:entry?.triangles??0,depthPassingDraws:entry?.passed??0,unresolved:0};
    });
    const glError=gl.getError();require(!glError&&!gl.isContextLost(),'GL error '+glError);
    return {...quality(o.level),tick:o.packet.world.frame,room:o.hand.room,aboard:o.hand.aboard,defending:o.packet.ui.defending,
      fov:cam.fov,eye:cam.position.toArray(),rotation:cam.quaternion.toArray(),total,layers,rows,panels,crew:o.people.size,
      shots:o.packet.world.shots.length,liveShots:o.salvos.live,glError,png:frame};
  }
  window.lab={o,r,gl,sys,cam,require,raf,trim,ext,quality,enter,emit,selected,render,png,matrices,audit};
  return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),timer:!!ext,samples:gl.getParameter(gl.SAMPLES),
    webgl:gl.getContextAttributes(),dpr:devicePixelRatio,initial:quality(0),cases:Object.keys(data)};
}
