(()=>{
'use strict';
const T=Slip, $=id=>document.getElementById(id), all=q=>[...document.querySelectorAll(q)];
const catalog=JSON.parse($('index').textContent), ids=all('[data-ship]').map(b=>b.dataset.ship);
const field=$('field'), canvas=document.querySelector('canvas'), problem=$('problem'), loading=$('pending');
const shot={quarter:[1,.245,.41],profile:[1,.008,0],bow:[.1,.08,1],stern:[.18,.095,-1],deck:[0,1,-.0001]};
const view=$('view'),section=$('section'),clock=$('clock'),guide=$('manual'), vector=(...xyz)=>new T.Vector3(...xyz);
const state={code:'02',tier:'Near',view:'quarter',part:'All',wire:false,trim:true,spin:false,playing:false,t:0};
const ship=()=>catalog.ships[state.code], active=()=>state.code+'-'+state.tier;
const pressed=(button,yes)=>button.setAttribute('aria-pressed',String(yes));
const tick=()=>new Promise(r=>requestAnimationFrame(r));
let renderer,scene,camera,controls,probe,sun,wire,model,mixer,action,currentBytes;
let updating=false, userMoved=false, lost=false, queued=false, loadingVersion=0, painted='', duration=11, frame=0,last=0;
const materials=new Map(),close=()=>state.view==='casting'||state.view==='detail';

function engraving(){
  let seed=20481;
  const rand=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296;};
  let stars='',ticks='';
  for(let i=0;i<560;i++){
    const x=Math.round(rand()*1200),y=Math.round(rand()*700),r=.16+.92*rand()**4;
    stars+=`<circle cx="${x}" cy="${y}" r="${r.toFixed(2)}" fill="${i%5?'#aeebfa':'#ffe2ab'}" opacity="${(.12+rand()*.66).toFixed(2)}"/>`;
  }
  for(let i=0;i<180;i++){
    const a=i*Math.PI/90,x=Math.cos(a),y=Math.sin(a),r=i%15===0?283:i%5===0?276:270;
    ticks+=`M${300+266*x} ${300+266*y}L${300+r*x} ${300+r*y}`;
  }
  $('sky').innerHTML=stars;$('ticks').setAttribute('d',ticks);
}
function block(id){
  const text=$('p'+id).textContent, n=catalog.sizes[id];
  let raw;
  if(Uint8Array.fromBase64)raw=Uint8Array.fromBase64(text);
  else{const s=atob(text);raw=new Uint8Array(s.length);for(let j=0;j<s.length;j++)raw[j]=s.charCodeAt(j);}
  const result=n?T.inflateSync(raw):raw;
  if(n&&result.length!==n)throw Error('Incomplete data block');
  return result;
}
async function bytes(info){
  const out=new Uint8Array(info.bytes);let offset=0;
  for(const id of info.chunks){const part=block(id);out.set(part,offset);offset+=part.length;}
  if(offset!==info.bytes)throw Error('Incomplete ship');
  if(window.crypto?.subtle){
    const hash=await window.crypto.subtle.digest('SHA-256',out);
    if([...new Uint8Array(hash)].map(i=>i.toString(16).padStart(2,'0')).join('')!==info.sha)throw Error('Corrupt ship');
  }
  return out;
}
function tools(enabled){
  for(const el of all('#settings button, #transport button, #desk select, #clock, #png'))el.disabled=!enabled;
}
function setupSky(){
  const {data,width,height,type}=new T.RGBELoader().parse(block(catalog.sky).buffer);
  const hdr=new T.DataTexture(data,width,height,T.RGBAFormat,type);
  hdr.colorSpace=T.LinearSRGBColorSpace;hdr.flipY=true;hdr.mapping=T.EquirectangularReflectionMapping;
  hdr.minFilter=hdr.magFilter=T.LinearFilter;hdr.generateMipmaps=false;hdr.needsUpdate=true;
  const pmrem=new T.PMREMGenerator(renderer);
  probe?.dispose();probe=pmrem.fromEquirectangular(hdr);scene.environment=probe.texture;
  scene.environmentIntensity=1.22;pmrem.dispose();hdr.dispose();
}
function setup(){
  if(!canvas.getContext('webgl2',{alpha:true,antialias:true,powerPreference:'high-performance'}))return false;
  renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:true});
  renderer.setPixelRatio(Math.min(devicePixelRatio||1,2));
  renderer.outputColorSpace=T.SRGBColorSpace;renderer.toneMapping=T.ACESFilmicToneMapping;renderer.toneMappingExposure=1.09;
  renderer.shadowMap.enabled=true;renderer.shadowMap.type=T.PCFSoftShadowMap;
  scene=new T.Scene();camera=new T.OrthographicCamera(-30,30,20,-20,.1,460);camera.position.set(100,25,45);
  const direct=(rgb,intensity,p)=>{
    const light=new T.DirectionalLight(rgb,intensity);light.position.set(...p);scene.add(light);return light;
  };
  sun=direct(0xffe4c5,2.45,[66,104,59]);sun.castShadow=true;
  sun.shadow.mapSize.set(2048,2048);sun.shadow.normalBias=.015;sun.shadow.bias=-.00006;
  Object.assign(sun.shadow.camera,{left:-46,right:46,top:46,bottom:-46,near:5,far:280});sun.shadow.camera.updateProjectionMatrix();
  direct(0x88cdff,2.7,[-66,25,-41]);direct(0xffb479,1.22,[16,10,-75]);
  scene.add(new T.HemisphereLight(0xb4d4f8,0x49709c,.56));
  wire=new T.MeshBasicMaterial({color:0x84e8dd,wireframe:true,toneMapped:false});
  controls=new T.OrbitControls(camera,canvas);controls.enableDamping=false;controls.zoomSpeed=1.05;
  controls.minZoom=.04;controls.maxZoom=85;controls.screenSpacePanning=true;
  controls.addEventListener('start',()=>{spin(false);userMoved=true;});
  controls.addEventListener('change',()=>{if(!updating&&model)draw();});
  setupSky();
  canvas.addEventListener('webglcontextlost',e=>{
    e.preventDefault();lost=true;pause();spin(false);canvas.dataset.ready='';loading.hidden=true;
    tools(false);
    problem.hidden=false;problem.textContent='Graphics paused. Waiting for WebGL to recover…';
  });
  canvas.addEventListener('webglcontextrestored',()=>{
    try{lost=false;setupSky();problem.hidden=true;
      if(model&&painted===active()){draw();canvas.dataset.ready=painted;tools(true);}else requestHull();
    }catch{fallback('Graphics did not recover. Reload this file to retry.');}
  });
  return true;
}
function fallback(text){
  canvas.dataset.ready='';canvas.hidden=true;loading.hidden=true;
  $('still').src='data:image/webp;base64,'+ship().poster;$('still').hidden=false;
  $('metrics').textContent='Static view';
  problem.textContent=text;problem.hidden=false;
  tools(false);
}
function release(root){
  const assets=new Set(),bitmaps=new Set();
  root.traverse(o=>{
    if(!o.isMesh)return;
    assets.add(o.geometry);const m=materials.get(o)||o.material;assets.add(m);
    for(const map of Object.values(m))if(map?.isTexture){assets.add(map);bitmaps.add(map.image);}
    materials.delete(o);
  });
  for(const a of assets)a.dispose();
  for(const image of bitmaps)image?.close?.();
  root.removeFromParent();
}
function install(parsed,raw,tag){
  if(model){mixer.stopAllAction();mixer.uncacheRoot(model);release(model);}
  model=parsed.scene;currentBytes=raw;painted=tag;scene.add(model);
  model.traverse(o=>{if(o.isMesh){o.castShadow=o.receiveShadow=true;materials.set(o,o.material);}});
  const clip=parsed.animations[0];duration=clip.duration;
  mixer=new T.AnimationMixer(model);action=mixer.clipAction(clip);action.setLoop(T.LoopOnce,1);action.clampWhenFinished=true;action.play();
  lost=false;canvas.hidden=false;$('still').hidden=problem.hidden=true;
  canvas.dataset.maps=String(parsed.parser.json.images.length);
  tools(true);
  setTime(state.t);arrange();orient();loading.hidden=true;canvas.dataset.ready=tag;
}
async function pump(){
  if(queued||lost)return;
  queued=true;
  while(!lost){
    await tick();const version=loadingVersion,tag=active();
    try{
      if(!renderer){fallback('Static render. Enable WebGL 2 and reopen for the interactive view. GLB downloads still work.');break;}
      const raw=await bytes(ship()[state.tier]);
      if(lost||loadingVersion!==version)continue;
      const parsed=await new T.GLTFLoader().parseAsync(raw.buffer,'');
      if(lost||loadingVersion!==version){release(parsed.scene);continue;}
      install(parsed,raw,tag);break;
    }catch(err){
      if(loadingVersion!==version)continue;
      console.error(err);fallback('Cannot open this model. Reopen a complete copy of Fleet.html.');break;
    }
  }
  queued=false;
}
function requestHull(){
  $('still').hidden=true;
  pause();spin(false);loadingVersion++;canvas.dataset.ready='';
  loading.hidden=false;loading.textContent='Fitting '+ship().name+'…';problem.hidden=true;
  for(const b of all('[data-ship]'))pressed(b,b.dataset.ship===state.code);
  for(const b of all('[data-tier]'))pressed(b,b.dataset.tier===state.tier);
  $('name').textContent=ship().name;$('role').textContent=ship().role;$('code').textContent=state.code;
  $('casting').querySelector('span').textContent=ship().views[0].name;
  $('detail').querySelector('span').textContent=ship().views[1].name;
  $('save').title=`Save ${state.code} ${ship().name} · ${state.tier} GLB · ${(ship()[state.tier].bytes/1048576).toFixed(1)} MiB`;
  $('metrics').textContent='Reading hull';
  tools(false);
  if(lost){painted='';loading.hidden=true;problem.hidden=false;return;}
  pump();
}
function choose(code,tier){
  if(code===state.code&&tier===state.tier)return;
  if(code!==state.code)Object.assign(state,{part:'All',view:'quarter',trim:true,t:0,wire:false});
  state.code=code;state.tier=tier;requestHull();
}
function arrange(){
  for(const root of model.children)root.visible=state.part==='All'||state.part===root.name;
  let tris=0;
  for(const [mesh,m] of materials){
    mesh.material=state.wire?wire:m;mesh.visible=state.trim||!mesh.name.startsWith('Crest_');
    if(mesh.visible&&mesh.parent.visible)tris+=mesh.geometry.index.count/3;
  }
  canvas.dataset.tris=String(tris);
  $('metrics').textContent=tris.toLocaleString('en-AU')+' tris';
  pressed($('trim'),state.trim);pressed($('wire'),state.wire);
  section.value=state.part;
}
function draw(){
  if(!model||lost)return;
  renderer.render(scene,camera);
  canvas.dataset.elapsed=String(state.t);canvas.dataset.view=state.view;
  canvas.dataset.drawn=String(renderer.info.render.triangles);
}
// Project actual vertices onto camera axes. The long blades and split sails make a world AABB too loose.
function bounds(){
  model.updateMatrixWorld(true);
  const matrix=new T.Matrix4().makeRotationFromQuaternion(camera.quaternion),inv=matrix.clone().transpose(),m=new T.Matrix4();
  let minX=Infinity,minY=Infinity,minZ=Infinity,maxX=-Infinity,maxY=-Infinity,maxZ=-Infinity;
  for(const mesh of materials.keys()){
    if(!mesh.parent.visible||!mesh.visible)continue;
    const e=m.multiplyMatrices(inv,mesh.matrixWorld).elements,a=mesh.geometry.attributes.position.array;
    for(let i=0;i<a.length;i+=3){
      const x=a[i],y=a[i+1],z=a[i+2];
      const u=e[0]*x+e[4]*y+e[8]*z+e[12],v=e[1]*x+e[5]*y+e[9]*z+e[13],d=e[2]*x+e[6]*y+e[10]*z+e[14];
      minX=Math.min(minX,u);maxX=Math.max(maxX,u);minY=Math.min(minY,v);maxY=Math.max(maxY,v);minZ=Math.min(minZ,d);maxZ=Math.max(maxZ,d);
    }
  }
  return {center:vector((minX+maxX)*.5,(minY+maxY)*.5,(minZ+maxZ)*.5).applyMatrix4(matrix),width:maxX-minX,height:maxY-minY};
}
function pose(axis,center,height){
  const width=height*field.clientWidth/field.clientHeight;
  camera.position.copy(center).addScaledVector(axis,170);controls.target.copy(center);
  Object.assign(camera,{left:-width*.5,right:width*.5,top:height*.5,bottom:-height*.5,zoom:1});
  camera.updateProjectionMatrix();updating=true;controls.update();updating=false;
}
function fit(){
  const axis=camera.position.clone().sub(controls.target).normalize();
  const {center,width,height}=bounds();
  const padding=field.clientHeight>385?1.136:1.09;
  pose(axis,center,Math.max(height,width*field.clientHeight/field.clientWidth)*padding);
  userMoved=false;draw();
}
function orient(){
  const macro=close();
  $('desk').dataset.lens=macro?'close':'whole';
  for(const id of ['casting','detail'])pressed($(id),state.view===id);
  view.value=macro?'focus':state.view;
  if(macro){
    const {axis,target,scale,size}=ship().views[state.view==='casting'?0:1];
    const span=scale*Math.max(size[1],size[0]*field.clientHeight/field.clientWidth)/Math.max(...size);
    pose(vector(...axis).normalize(),vector(...target),span);userMoved=false;draw();
  }else{
    pose(vector(...shot[state.view]).normalize(),vector(0,0,0),55);fit();
  }
}
function inspect(name){
  pause();spin(false);state.view=name;userMoved=false;
  if(close()){state.trim=true;state.wire=false;state.part='All';setTime(0);}
  arrange();orient();
}
function resize(){
  if(!renderer||field.clientHeight<1)return;
  renderer.setSize(field.clientWidth,field.clientHeight,false);
  if(!model||lost)return;
  if(close()&&!userMoved)orient();
  else if(!userMoved)fit();
  else{
    camera.right=camera.top*field.clientWidth/field.clientHeight;camera.left=-camera.right;
    camera.updateProjectionMatrix();draw();
  }
}
function setTime(t){
  state.t=Math.max(0,Math.min(duration,t));action.paused=false;mixer.setTime(state.t);
  clock.value=String(state.t);clock.style.setProperty('--played',100*state.t/duration+'%');
  $('time').firstChild.textContent=state.t.toFixed(1)+' ';
}
function seek(t){
  if(close()){state.view='quarter';orient();}
  const start=!state.t;setTime(t);
  if(start||!userMoved)fit();else draw();
}
function pause(){
  state.playing=false;$('play').setAttribute('aria-label','Play breakup');$('play').title='Play breakup (Space)';
  $('playmark').setAttribute('d','M6 3v18l15-9z');
}
function spin(on){
  state.spin=on;pressed($('spin'),on);
  if(on){if(close())inspect('quarter');pause();state.spin=true;pressed($('spin'),true);loop();}
}
function play(){
  if(state.playing){pause();return;}
  spin(false);if(close())inspect('quarter');if(state.t>=duration)setTime(0);
  userMoved=false;state.playing=true;$('play').setAttribute('aria-label','Pause breakup');$('play').title='Pause breakup (Space)';
  $('playmark').setAttribute('d','M5 4h5v16H5zm9 0h5v16h-5z');loop();
}
function rotate(yaw,pitch,scale=1){
  if(scale!==1){
    camera.zoom=Math.min(controls.maxZoom,Math.max(controls.minZoom,camera.zoom*scale));
    camera.updateProjectionMatrix();return;
  }
  const offset=camera.position.clone().sub(controls.target),radius=offset.length(),angle=Math.atan2(offset.x,offset.z)+yaw;
  const elevation=Math.min(Math.PI*.5-.003,Math.max(-Math.PI*.5+.003,Math.asin(offset.y/radius)+pitch));
  offset.set(Math.sin(angle)*Math.cos(elevation),Math.sin(elevation),Math.cos(angle)*Math.cos(elevation));
  camera.position.copy(controls.target).addScaledVector(offset,radius);
  updating=true;controls.update();updating=false;
}
function loop(){
  last=performance.now();
  if(!frame)frame=requestAnimationFrame(step);
}
function step(now){
  frame=0;const delta=Math.min(.1,Math.max(0,(now-last)*.001));last=now;
  if(state.playing){seek(state.t+delta);if(state.t>=duration)pause();}
  if(state.spin){rotate(delta*.215,0);fit();}
  if(state.playing||state.spin)frame=requestAnimationFrame(step);
}
function restore(){
  state.part='All';state.trim=true;state.wire=false;setTime(0);inspect('quarter');
}
function exportBlob(blob,name){
  if(!blob){problem.textContent='Image export failed. Try a smaller window.';problem.hidden=false;return;}
  const a=document.createElement('a'),link=URL.createObjectURL(blob);a.download=name;a.href=link;
  document.body.append(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(link),10000);
}
function connect(){
  for(const b of all('[data-ship]'))b.onclick=()=>choose(b.dataset.ship,state.tier);
  for(const b of all('[data-tier]'))b.onclick=()=>choose(state.code,b.dataset.tier);
  for(const name of ['casting','detail'])$(name).onclick=()=>inspect(state.view===name?'quarter':name);
  view.onchange=()=>inspect(view.value);
  section.onchange=()=>{state.part=section.value;inspect(close()?'quarter':state.view);};
  $('wire').onclick=()=>{state.wire=!state.wire;arrange();draw();};
  $('trim').onclick=()=>{state.trim=!state.trim;arrange();draw();};
  $('spin').onclick=()=>spin(!state.spin);
  $('fit').onclick=()=>{spin(false);if(close())inspect('quarter');else fit();};
  $('restore').onclick=restore;$('play').onclick=play;
  clock.oninput=()=>{pause();spin(false);userMoved=false;seek(+clock.value);};
  $('save').onclick=async()=>{
    const name=`Solar-${active()}.glb`;
    try{const raw=painted===active()?currentBytes:await bytes(ship()[state.tier]);exportBlob(new Blob([raw],{type:'model/gltf-binary'}),name);}
    catch{problem.hidden=false;problem.textContent='This model is incomplete. Reopen an intact copy of the library.';}
  };
  $('png').onclick=()=>{draw();const name=`Solar-${active()}-${state.view}-${state.part}-${state.t.toFixed(2)}.png`;canvas.toBlob(b=>exportBlob(b,name));};
  $('help').onclick=()=>{pause();spin(false);guide.showModal();};$('close').onclick=()=>guide.close();
  document.addEventListener('visibilitychange',()=>{if(document.hidden){pause();spin(false);}});
  document.addEventListener('keydown',event=>{
    if(guide.open||event.shiftKey&&!['?','+'].includes(event.key)||event.ctrlKey||event.altKey||event.metaKey)return;
    if(event.key==='Escape'){canvas.focus({preventScroll:true});return;}
    if(event.target.matches('input,select')||event.code==='Space'&&event.target.matches('button'))return;
    if(event.key==='?'){$('help').click();return;}
    if(ids[+event.key-1]){choose(ids[+event.key-1],state.tier);return;}
    if(canvas.dataset.ready!==active())return;
    const bind={KeyF:'fit',KeyH:'trim',KeyW:'wire',KeyT:'spin',Digit0:'restore',Space:'play'}[event.code];
    if(bind){event.preventDefault();if(!event.repeat)$(bind).click();return;}
    if(event.code==='KeyL'&&!event.repeat){choose(state.code,state.tier==='Near'?'Far':'Near');return;}
    const move={ArrowLeft:[-.1,0],ArrowRight:[.1,0],ArrowUp:[0,.083],ArrowDown:[0,-.083],Equal:[0,0,1.16],Minus:[0,0,1/1.16],NumpadAdd:[0,0,1.16],NumpadSubtract:[0,0,1/1.16]}[event.code];
    if(move){event.preventDefault();spin(false);userMoved=true;rotate(...move);draw();}
  });
}
engraving();connect();
try{if(!setup())renderer=null;}
catch{renderer?.dispose();renderer=null;}
new ResizeObserver(resize).observe(field);resize();requestHull();
})();
