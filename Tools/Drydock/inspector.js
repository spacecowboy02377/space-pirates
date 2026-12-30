(() => {
'use strict';
const $ = selector => document.querySelector(selector);
const $$ = selector => [...document.querySelectorAll(selector)];
const {ships,zones,views,files,archiveBytes} = JSON.parse($('#manifest').textContent);
const payload = $('#archive').textContent;
$('#archive').remove();
const canvas = $('canvas');
const frame = $('#stage');
const number = n => n.toLocaleString('en-AU');
const pressed = (node,on) => node.setAttribute('aria-pressed',String(on));
const buttons = (selector, values, attr, label) => {
  for (const value of values) {
    const b = document.createElement('button');
    b.dataset[attr] = value;
    b.innerHTML = label(value);
    $(selector).append(b);
  }
};
const state = {ship:ships[0],tier:'near',view:'Quarter',zone:'All',wire:false,compare:false,spin:false};
const labels = {All:'Whole ship',ForeSail:'Fore sail',AftSail:'Aft sail'};
buttons('#ships',ships.map(s=>s.id),'ship',id=>`<span>${id}</span>${ships.find(s=>s.id===id).name}`);
buttons('#views',views,'view',v=>v);
buttons('#zones',['All',...zones],'root',name=>`<b>${labels[name]||name}</b><span></span>`);
function failure(err) {
  $('#loading').hidden=true;
  $('[role=alert]').textContent = err.message;
  $('[role=alert]').hidden=false;
}

// Decode only the requested span; base64 boundaries occur every three file bytes.
function span(start,length) {
  const skip=start%3;
  const encoded=payload.slice(4*Math.floor(start/3),4*Math.ceil((start+length)/3));
  const bytes=Uint8Array.fromBase64 ? Uint8Array.fromBase64(encoded) : Uint8Array.from(atob(encoded),c=>c.charCodeAt(0));
  return bytes.subarray(skip,skip+length);
}
async function original(path) {
  const {start,length,size,deflated}=files[path];
  let blob = new Blob([span(start,length)],{type:path.endsWith('.jpg')?'image/jpeg':'application/octet-stream'});
  if (deflated) blob=await new Response(blob.stream().pipeThrough(new DecompressionStream('deflate-raw'))).blob();
  if (blob.size!==size) throw Error(`Incomplete source: ${path}`);
  return blob;
}

function save(blob,name) {
  const link=document.createElement('a');
  const url=URL.createObjectURL(blob);
  link.href=url;
  link.download=name;
  ($('dialog[open]')||document.body).append(link);
  link.click();
  link.remove();
  setTimeout(()=>URL.revokeObjectURL(url),30000);
}
function saveArchive() {
  const chunks=[];
  const stride=3*262144;
  for (let start=0;start<archiveBytes;start+=stride) chunks.push(span(start,Math.min(stride,archiveBytes-start)));
  save(new Blob(chunks,{type:'application/zip'}),'Drydock-source.zip');
}
function saveFile(path,name) {
  original(path).then(blob=>save(blob,name)).catch(failure);
}
function capture() {
  const {ship,tier,zone,wire}=state;
  const name=`${ship.id}-${tier}-${zone}${wire?'-wire':''}.png`;
  // Read in the same task as render; the WebGL back buffer isn't retained between paints.
  draw();
  canvas.toBlob(blob=>{
    if (blob) save(blob,name);
    else failure(Error('Could not capture a PNG. Refit the model and try again.'));
  },'image/png');
}
const size=bytes=>`${(bytes/1e6).toFixed(1)} MB`;
function populateSources() {
  const {ship,tier,view}=state;
  const choices=[
    ['#sourceModel',ship[tier],`${ship.id}-${tier}.glb`,`${tier==='near'?'Near':'Far'} mesh`],
    ['#sourceBlend',ship.blend,`${ship.id}.blend`,'Editable scene'],
    ['#sourceArt',ship.art[view],`${ship.id}-${view}.jpg`,view==='Quarter'?'Concept art':'Locked study']
  ];
  for (const [selector,path,name,label] of choices) {
    $(selector).innerHTML=`${label} · ${name}<span>${size(files[path].size)} ↓</span>`;
    $(selector).onclick=()=>saveFile(path,name);
  }
  $('#zip span').textContent=`Full source ZIP · ${size(archiveBytes)}`;
  $('#sourcePNG span').textContent=`${canvas.width} × ${canvas.height} ↓`;
}
let studyPath,studyURL;
async function reference() {
  const {ship,view}=state;
  const path=ship.art[view];
  if (!state.compare||studyPath===path) return;
  studyPath=path;
  const blob=await original(path);
  if (studyPath!==path) return;
  if (studyURL) URL.revokeObjectURL(studyURL);
  studyURL=URL.createObjectURL(blob);
  const image=$('#study');
  image.src=studyURL;
  image.alt=`${ship.name} · ${view==='Quarter'?'Concept':view} study`;
  image.dataset.source=path;
  $('#studyView').textContent=view==='Quarter'?'Concept':view+' study';
  $('#lock').textContent=ship.lock;
}
function panels() {
  $('#compareArt').onclick=()=>{
    state.compare=!state.compare;
    pressed($('#compareArt'),state.compare);
    $('#reference').hidden=!state.compare;
    reference().catch(failure);
  };
  $('#magnify').onclick=()=>{
    if (!studyURL) return;
    const image=$('#lightbox img');
    image.src=studyURL;
    image.alt=$('#study').alt;
    $('#lightbox').showModal();
  };
  $('#lightbox img').onclick=()=>$('#lightbox').close();
  for (const b of $$('.close')) b.onclick=()=>b.closest('dialog').close();
  for (const [selector,pane,title] of [['#sources','sourcePane','Sources'],['#help','keyPane','Shortcuts'],['#credits','creditPane','Credits']]) {
    $(selector).onclick=()=>{
      if (state.spin) spin(false);
      if (pane==='sourcePane') populateSources();
      $('#modalName').textContent=pane==='sourcePane'?`${state.ship.name} · Sources`:title;
      for (const section of $$('#info section')) section.hidden=section.id!==pane;
      $('#info').showModal();
      $('#info').scrollTop=0;
    };
  }
  $('#saveGLB').onclick=()=>saveFile(state.ship[state.tier],`${state.ship.id}-${state.tier}.glb`);
  $('#saveGLB').title='Download the complete, unmodified mesh at this detail level';
  $('#zip').onclick=saveArchive;
  $('#sourcePNG').onclick=capture;
}

const vector = (x,y,z) => new Dock.Vector3(x,y,z);
function direction(id,view) {
  // Right-handed web exports point +Z forward. Ghost's study faces the opposite way.
  const side=id==='24'?-1:1;
  const preset = {Quarter:[side,.27,id==='24'?-.58:.56],Profile:[side,0,0],
    Bow:[0,0,1],Stern:[0,0,-1],Overhead:[0,1,-.00001]};
  return vector(...preset[view]).normalize();
}
const camera = new Dock.PerspectiveCamera(32,1,.025,2500);
const scene = new Dock.Scene();
const loader = new Dock.GLTFLoader();
const cache = new Map();
const wire = new Dock.MeshStandardMaterial({color:0x56bab4,wireframe:true,roughness:.7,metalness:.22});
const underlay = new Dock.MeshBasicMaterial({color:0x0a1c28,toneMapped:false,polygonOffset:true,polygonOffsetFactor:1,polygonOffsetUnits:1});
let renderer,controls,current,revision=0;

function studio() {
  const ctx=canvas.getContext('webgl2',{alpha:true,antialias:true});
  if (!ctx) throw Error('WebGL 2 is unavailable. Enable graphics acceleration and reopen this file in Chrome or Edge.');
  renderer=new Dock.WebGLRenderer({canvas,context:ctx,antialias:true,alpha:true});
  renderer.setPixelRatio(Math.min(devicePixelRatio,2));
  renderer.toneMapping=Dock.ACESFilmicToneMapping;
  renderer.toneMappingExposure=1.03;
  const pmrem=new Dock.PMREMGenerator(renderer);
  const room=new Dock.RoomEnvironment();
  scene.environment=pmrem.fromScene(room,.04).texture;
  scene.environmentIntensity=.72;
  pmrem.dispose();
  room.dispose();
  const key=new Dock.DirectionalLight(0xffe5c3,2.3);
  key.position.set(6,9,5);
  const rim=new Dock.DirectionalLight(0xc6efff,2.9);
  rim.position.set(-6,5,-7);
  scene.add(key,rim,new Dock.HemisphereLight(0xe4f4ff,0xa5b6cc,.65));
  controls=new Dock.OrbitControls(camera,canvas);
  controls.minDistance=.65;
  controls.maxDistance=500;
  controls.rotateSpeed=.72;
  controls.autoRotateSpeed=1.65;
  controls.addEventListener('start',freeOrbit);
  controls.addEventListener('change',draw);
  new ResizeObserver(resize).observe(frame);
  resize();
}

async function decode(ship,tier) {
  const data=await original(ship[tier]);
  const gltf=await loader.parseAsync(await data.arrayBuffer(),'');
  const model=gltf.scene;
  const counts={All:0};
  const maps=new Set();
  if (model.children.length!==zones.length) throw Error('Unexpected damage-root count.');
  for (const root of model.children) {
    if (!zones.includes(root.name)) throw Error(`Unknown group: ${root.name}`);
    let triangles=0;
    root.traverse(o=>{
      if (!o.isMesh) return;
      triangles+=(o.geometry.index?.count??o.geometry.attributes.position.count)/3;
      if (o.material.map?.image?.width) maps.add(o.material.map.image);
    });
    counts[root.name]=triangles;
    counts.All+=triangles;
  }
  if (zones.some(name=>!counts[name])||maps.size!==ship.maps[tier]) throw Error(`Incomplete geometry or paint: ${ship[tier]}`);
  return {model,counts,maps:maps.size,ship};
}

function draw() {
  if (!current) return;
  if (state.wire) {
    // Hide back edges at small scales. Offset just the filled faces so visible lines win depth ties.
    scene.overrideMaterial=underlay;
    renderer.render(scene,camera);
    renderer.autoClear=false;
    scene.overrideMaterial=wire;
  }
  renderer.render(scene,camera);
  renderer.autoClear=true;
  scene.overrideMaterial=null;
  const deg=angle=>Math.round(angle*180/Math.PI);
  $('#angles').textContent=`AZ ${deg(controls.getAzimuthalAngle())}°  EL ${90-deg(controls.getPolarAngle())}°`;
  const pxPerMetre=frame.clientHeight/(2*Math.tan(camera.fov*Math.PI/360)*controls.getDistance());
  const metres=[.05,.1,.2,.5,1,2,5,10,20,50,100].find(m=>m*pxPerMetre>=42)??100;
  $('#scale').style.width=metres*pxPerMetre+'px';
  $('#scale').innerHTML=`<span>${metres} m</span>`;
  canvas.dataset.triangles=String(renderer.info.render.triangles);
  canvas.dataset.lines=String(renderer.info.render.lines);
  canvas.dataset.camera=[...camera.position.toArray(),...controls.target.toArray()].map(n=>n.toFixed(4)).join(',');
}
function resize() {
  const w=frame.clientWidth,h=frame.clientHeight;
  if (!w || !h) return;
  camera.aspect=w/h;
  camera.updateProjectionMatrix();
  renderer.setSize(w,h,false);
  if (current) fit();
}
function fit(eye=camera.position.clone().sub(controls.target).normalize()) {
  if (!current) return;
  const focus=state.zone==='All'?current.model:current.model.getObjectByName(state.zone);
  const box=new Dock.Box3().setFromObject(focus,true);
  const center=box.getCenter(vector());
  const right=vector().crossVectors(camera.up,eye).normalize();
  const up=vector().crossVectors(eye,right);
  const tangent=.855*Math.tan(camera.fov*Math.PI/360);
  const sin=eye.y, cos=Math.hypot(eye.x,eye.z);
  const sweepWidth=Math.hypot(cos,1/(camera.aspect*tangent));
  let distance=1;
  // Project each actual vertex. Empty bounding-box corners otherwise shrink diagonal sails.
  const point=vector();
  focus.traverse(o=>{
    if (!o.isMesh) return;
    const pos=o.geometry.attributes.position;
    for (let i=0;i<pos.count;i++) {
      point.fromBufferAttribute(pos,i).applyMatrix4(o.matrixWorld).sub(center);
      if (state.spin) {
        // Fit the entire horizontal sweep, not just the angle at which playback starts.
        const r=Math.hypot(point.x,point.z), y=point.y;
        distance=Math.max(distance,y*sin+r*sweepWidth,
          y*(sin+cos/tangent)+r*Math.abs(cos-sin/tangent),
          y*(sin-cos/tangent)+r*Math.abs(cos+sin/tangent));
      } else {
        const extent=Math.max(Math.abs(point.dot(right))/camera.aspect,Math.abs(point.dot(up)));
        distance=Math.max(distance,point.dot(eye)+extent/tangent);
      }
    }
  });
  controls.target.copy(center);
  camera.position.copy(center).addScaledVector(eye,distance);
  if (!controls.update(0)) draw();
}
function caption() {
  const {ship,tier,view,zone}=state;
  $('#name').textContent=ship.name;
  $('#role').textContent=`${ship.id} / ${ship.role}`;
  $('#saveGLB span').textContent=`Download ${tier} GLB`;
  reference().catch(failure);
  for(const [attr,value] of Object.entries({ship:ship.id,tier,view:state.free?null:view,root:zone})) {
    for (const b of $$(`button[data-${attr}]`)) pressed(b,b.dataset[attr]===value);
  }
  if (current) for (const b of $$('button[data-root]')) b.querySelector('span').textContent=number(current.counts[b.dataset.root]);
}
function show(zone=state.zone) {
  state.zone=zone;
  if (current) for (const root of current.model.children) root.visible=(zone==='All'||zone===root.name);
  caption();
}
async function load(ship=state.ship,tier=state.tier) {
  const ticket=++revision;
  state.ship=ship;
  state.tier=tier;
  const path=ship[tier];
  delete canvas.dataset.loaded;
  $('#sourcePNG').disabled=true;
  $('[role=alert]').hidden=true;
  $('#loading').hidden=false;
  caption();
  if (!cache.has(path)) cache.set(path,decode(ship,tier));
  let next;
  try { next=await cache.get(path); }
  catch (err) {
    cache.delete(path);
    if (ticket===revision) failure(err);
    return;
  }
  if (ticket!==revision) return;
  const swap=current?.ship===ship;
  current?.model.removeFromParent();
  current=next;
  scene.add(current.model);
  if (!swap) state.free=state.spin;
  show();
  if (swap) draw();
  else fit(direction(ship.id,state.view));
  canvas.dataset.maps=String(current.maps);
  canvas.dataset.loaded=`${ship.id}-${tier}`;
  $('#sourcePNG').disabled=false;
  $('#loading').hidden=true;
}
let animation,previous;
function turn(now) {
  controls.update(Math.min((now-previous)/1000,.1));
  previous=now;
  animation=requestAnimationFrame(turn);
}
function spin(on) {
  cancelAnimationFrame(animation);
  state.spin=controls.autoRotate=on;
  pressed($('#spin'),on);
  $('#spin span').textContent=on?'Pause':'Turntable';
  if (on) {
    state.free=true;
    caption();
    fit();
    previous=performance.now();
    animation=requestAnimationFrame(turn);
  }
}
function freeOrbit() {
  if (state.spin) spin(false);
  state.free=true;
  for (const b of $$('[data-view]')) pressed(b,false);
}
function preset(view) {
  spin(false);
  state.free=false;
  state.view=view;
  caption();
  fit(direction(state.ship.id,view));
}
function isolate(name) {
  show(name);
  fit();
}
function pick(event) {
  if (!current) return;
  const rect=canvas.getBoundingClientRect();
  const ray=new Dock.Raycaster();
  ray.setFromCamera(new Dock.Vector2(2*(event.clientX-rect.x)/rect.width-1,1-2*(event.clientY-rect.y)/rect.height),camera);
  let part=ray.intersectObjects(current.model.children.filter(root=>root.visible),true)[0]?.object;
  while (part && part.parent!==current.model) part=part.parent;
  isolate(part?.name===state.zone?'All':part?.name||'All');
}
function move(key) {
  freeOrbit();
  const change=.14;
  const az=controls.getAzimuthalAngle()+(key==='arrowleft'?-change:key==='arrowright'?change:0);
  const el=controls.getPolarAngle()+(key==='arrowup'?-change:key==='arrowdown'?change:0);
  const zoom=key==='-'?1.15:('+='.includes(key)?1/1.15:1);
  camera.position.setFromSphericalCoords(controls.getDistance()*zoom,Math.max(.001,Math.min(Math.PI-.001,el)),az).add(controls.target);
  controls.update();
}
function keyboard(e) {
  if (e.ctrlKey||e.metaKey||e.altKey||$('dialog[open]')) return;
  const key=e.key.toLowerCase();
  if (['arrowleft','arrowright','arrowup','arrowdown','-','+','='].includes(key)) {
    e.preventDefault();
    move(key);
    return;
  }
  if (e.repeat) return;
  if (/^[1-4]$/.test(key)) load(ships[Number(key)-1]);
  if (key==='escape') isolate('All');
  if (key==='r') { show('All'); preset('Quarter'); }
  if (key==='l') load(state.ship,state.tier==='near'?'far':'near');
  const action={f:'#fit',w:'#wire',t:'#spin',c:'#compareArt','?':'#help'}[key];
  if (action) $(action).click();
}
function inputs() {
  for (const b of $$('button[data-ship]')) b.onclick=()=>load(ships.find(s=>s.id===b.dataset.ship));
  for (const b of $$('button[data-tier]')) b.onclick=()=>load(state.ship,b.dataset.tier);
  for (const b of $$('button[data-root]')) b.onclick=()=>isolate(b.dataset.root);
  for (const b of $$('button[data-view]')) b.onclick=()=>preset(b.dataset.view);
  $('#fit').onclick=()=>fit();
  $('#spin').onclick=()=>spin(!state.spin);
  $('#wire').onclick=()=>{
    state.wire=!state.wire;
    pressed($('#wire'),state.wire);
    draw();
  };
  canvas.addEventListener('dblclick',pick);
  document.addEventListener('keydown',keyboard);
}
async function start() {
  panels();
  studio();
  inputs();
  await load();
}
start().catch(failure);
})();
