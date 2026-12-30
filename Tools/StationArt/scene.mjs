import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Shipyard} from '../../Playtest/src/assets.js';
import {Ocean} from '../../Playtest/src/stage.js';
import {Optics} from '../../Playtest/src/optics.js';
import {Stations} from '../../Playtest/src/stations.js';

// Synthetic occupant and helm volumes, not a loaded hull or pilot. The actual
// fittings, pads, sight lines and cabin lights come from Compartment / Shipyard.
function fixture(upper){
 const cube=new T.BoxGeometry(),drum=new T.CylinderGeometry(.5,.5,1,12),brass=0xdca656,navy=0x1d3042;
 function part(parent,shape,color,x,y,z,w,h,d){
  const obj=new T.Mesh(shape,new T.MeshStandardMaterial({color,roughness:.68,metalness:.16}));
  obj.position.set(x,y,z);obj.scale.set(w,h,d);parent.add(obj);return obj;
 }
 for(let k=-9;k<=9;k++)part(upper,cube,[0x714127,0x865239,0x925537][Math.abs(k)%3],k*.48,1.88,3.54,.47,.24,29);
 const wheel=part(upper,new T.TorusGeometry(.7,.075,6,20),brass,0,3.362,-8.797,1,1,1);
 for(let i=0;i<5;i++)part(wheel,cube,brass,0,0,0,.065,1.97,.065).rotation.z=i*Math.PI/5;
 part(upper,cube,navy,0,2.7,-9.02,.36,1.4,.36);
 part(upper,drum,brass,0,3.362,-8.797,.39,.54,.39).rotation.x=Math.PI/2;
 const hand=new T.Group();
 for(const s of [-1,1]){
  part(hand,cube,0x181a23,s*.135,.23,.025,.18,.45,.32);
  part(hand,drum,navy,s*.316,1.06,0,.215,.68,.215).rotation.z=s*.1;
  part(hand,drum,brass,s*.345,.84,0,.236,.11,.236);
 }
 part(hand,drum,navy,0,.99,0,.64,1.12,.64);
 part(hand,drum,brass,0,1.26,0,.68,.115,.68);
 part(hand,drum,0x75482a,0,1.62,0,.44,.42,.44);
 part(hand,drum,brass,0,1.81,0,.84,.067,.84);
 part(hand,drum,navy,0,1.886,0,.65,.145,.65);
 return hand;
}
function view(camera,room,h,ship,actor,unity){
 const upper=h.room!==0;
 if(!unity){
  // Call the production walk camera, without starting Ocean or any I/O.
  Ocean.prototype.observe.call({camera,packet:{ui:{}},hand:h,s:ship,fleet:new Map([[ship.id,{root:room}]]),
   cabin:upper?{visible:false}:room,market:{visible:false},people:new Map([[h.id,actor]]),post:{},pose:new T.Quaternion(),look:new T.Matrix4()},1/60,false);
  return;
 }
 // Mirror OrbitalStage.FrameCamera in WebGL's X-reflected basis. This is the
 // recorded C# mesh and walk projection, not a native Unity framebuffer.
 const follow=upper?T.MathUtils.clamp(h.z+8.8,1.4,7.25):7;
 const aim=new T.Vector3(-h.x,(upper?2.1:0)+1.1,h.z+1.1);
 camera.position.copy(room.localToWorld(aim.clone().add(new T.Vector3(0,upper?11.3:8.8,-follow))));
 camera.up.set(0,1,0).applyQuaternion(room.quaternion);camera.lookAt(room.localToWorld(aim));
 camera.fov=56;camera.updateProjectionMatrix();camera.updateMatrixWorld();
}
function replay(capture){
 const map=new T.DataTexture(Uint8Array.from(capture.rgba),8,1);map.needsUpdate=true;
 const mat=new T.MeshBasicMaterial({color:new T.Color(2,2,2),map});
 const meshes=capture.meshes.map(({xyz,uv})=>{
  const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(xyz,3));g.setAttribute('uv',new T.Float32BufferAttribute(uv,2));
  g.setIndex(new T.BufferAttribute(new Uint16Array(xyz.length),1));
  const m=new T.Mesh(g,mat);m.scale.x=-1;m.visible=false;return m;
 });
 return {meshes,select(layer,indices){const m=meshes[layer];m.geometry.index.array.set(indices);m.geometry.index.needsUpdate=true;m.geometry.setDrawRange(0,indices.length);return m;},
  dispose(){for(const m of meshes){m.removeFromParent();m.geometry.dispose();}mat.dispose();map.dispose();}};
}
// Recover the individual backplates from the actual submitted triangles; do
// not query hardcoded glyph positions or infer a focus from player proximity.
function plates(mesh){
 const g=mesh.geometry,{position,uv}=g.attributes,out=[];let active=false;
 for(let i=0;i<g.drawRange.count;i++){
  const id=g.index.getX(i);
  if(Math.floor(uv.getX(id)*8)!==1){active=false;continue;}
  if(!active)out.push(new T.Box3());active=true;
  out.at(-1).expandByPoint(new T.Vector3().fromBufferAttribute(position,id));
 }
 return out.map(b=>b.getCenter(new T.Vector3()));
}
window.prove=({capture,cases,repair})=>{
 const canvas=document.querySelector('canvas'),W=canvas.width,H=canvas.height;
 const r=new T.WebGLRenderer({canvas,antialias:true,preserveDrawingBuffer:true});r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;
 const gl=r.getContext(),scene=new T.Scene(),camera=new T.PerspectiveCamera(51,W/H,.14,12000);
 scene.background=new T.Color(0x071424);
 const yard=new Shipyard(r);yard.cabin=capture.cabin;yard.deck=capture.deck;
 const rooms=[yard.interior(),yard.interior('deck')];
 for(const room of rooms){room.position.set(17,1244,64);room.rotation.set(.12,-.43,.16);scene.add(room);}
 scene.add(new T.HemisphereLight(0xd5eeff,0x6f8dbd,1.26));
 const main=new T.DirectionalLight(0xffddaa,1.84);main.position.set(-2,4,1);scene.add(main);
 const actor=fixture(rooms[1]),cover=new T.Mesh(new T.BoxGeometry(1.85,.2,1.81),new T.MeshBasicMaterial({color:0x522330}));
 cover.renderOrder=-20;
 const kit=new Stations(...rooms),flight=[kit.lower.mesh,kit.upper.mesh],cs=replay(capture);
 cs.meshes.forEach((o,i)=>rooms[i].add(o));
 const memory=()=>({geometry:r.info.memory.geometries,texture:r.info.memory.textures});
 const images={},views=[];
 const samples=['gun5','watch1','watch2','up','down'],sheet=document.createElement('canvas');
 sheet.width=234*samples.length-4;sheet.height=428;
 const grid=sheet.getContext('2d');grid.fillStyle='#071424';grid.fillRect(0,0,sheet.width,sheet.height);
 function sceneFor(f,unity){
  const layer=f.h.room===0?0:1,room=rooms[layer];rooms[1-layer].visible=false;room.visible=true;
  room.add(actor,cover);actor.position.set(-f.h.x,layer*2.1,f.h.z);cover.visible=false;
  view(camera,room,f.h,f.ship,actor,unity);
  return room;
 }
 // Warm all synthetic geometry except markers so the before/after counters
 // do not conflate bootstrapping of the room or the opaque depth witness.
 for(const f of cases.filter(v=>['up','down','watch1'].includes(v.name))){sceneFor(f,false);cover.visible=true;cover.position.set(0,1,0);r.render(scene,camera);}
 const before=memory();
 function switchTo(f,unity){
  const layer=f.h.room===0?0:1;
  if(!unity){kit.draw(f,f.ship,f.h,{useLabel:f.useLabel});return flight[layer];}
  const mesh=cs.meshes[layer];mesh.visible=f.indices!==null;
  if(mesh.visible)cs.select(layer,f.indices);
  return mesh;
 }
 function render(mesh,enabled=mesh.visible){
  mesh.visible=enabled;r.render(scene,camera);
  const rgba=new Uint8Array(W*H*4);gl.readPixels(0,0,W,H,gl.RGBA,gl.UNSIGNED_BYTE,rgba);
  return {rgba,calls:r.info.render.calls,triangles:r.info.render.triangles};
 }
 function measure(base,art,box){
  let changed=0,gold=0,focus=0;
  for(let y=box.bottom;y<=box.top;y++)for(let x=box.left;x<=box.right;x++){
   const i=4*(y*W+x),a=art.rgba,b=base.rgba;
   if(Math.abs(a[i]-b[i])+Math.abs(a[i+1]-b[i+1])+Math.abs(a[i+2]-b[i+2])<38)continue;
   changed++;if(a[i]>184&&a[i]>a[i+2]+23&&a[i+1]>108)gold++;
   if(a[i+1]>210&&a[i+2]>180&&a[i+1]-a[i]>50)focus++;
  }
  return {changed,gold,focus};
 }
 function bounds(room,x,z,w,d,y){
  const b=new T.Box2();
  for(const a of [-1,1])for(const c of [-1,1]){
   const p=room.localToWorld(new T.Vector3(-x+w*a,y,z+d*c)).project(camera);
   b.expandByPoint(new T.Vector2((p.x+1)*W/2,(p.y+1)*H/2));
  }
  return {left:Math.max(0,Math.floor(b.min.x)),right:Math.min(W-1,Math.ceil(b.max.x)),bottom:Math.max(0,Math.floor(b.min.y)),top:Math.min(H-1,Math.ceil(b.max.y))};
 }
 const frame={left:0,right:W-1,bottom:0,top:H-1},hidden={};
 const idle=[cases.find(f=>f.name==='approachCabin'),cases.find(f=>f.name==='approachDeck')];
 for(const client of ['Flight','Unity-data'])for(const f of cases){
  const unity=client==='Unity-data',layer=f.h.room===0?0:1,room=sceneFor(f,unity);
  kit.reset();cs.meshes.forEach(m=>m.visible=false);
  const base=render(unity?cs.meshes[layer]:flight[layer]);
  // Keep the camera and people fixed; only swap the submitted E selection.
  const quiet=f.focus?render(switchTo(idle[layer],unity)):null;
  const mesh=switchTo(f,unity),art=render(mesh);
  const result={client,name:f.name,action:f.useLabel,approach:!f.focus,calls:art.calls-base.calls,triangles:art.triangles-base.triangles,
   changed:measure(base,art,frame).changed,blocked:null};
  const cell=samples.indexOf(f.name);
  if(cell>=0)grid.drawImage(canvas,365,210,230,212,cell*234,unity?216:0,230,212);
  if(cell>=0||f.name==='approachCabin')images[client+'-'+f.name]=canvas.toDataURL();
  if(f.focus){
   const centers=plates(mesh),{x,z}=centers[Math.log2(f.focus)],floor=layer*2;
   if(f.name==='up')result.aisleGap=Math.abs(z-centers[5].z);
   const plate=bounds(room,x,z,.50,.44,floor+.103);
   const pad=bounds(room,f.site.x,f.site.z,f.focus===1?1.16:.77,f.focus===1?1.65:.93,floor+.118);
   result.width=plate.right-plate.left;result.height=plate.top-plate.bottom;
   const focusDiff=measure(quiet,art,pad);
   result.gold=measure(base,art,plate).gold;result.focus=focusDiff.focus;
   result.focusSpill=measure(quiet,art,frame).changed-focusDiff.changed;
   if(['gun5','watch1','down','up'].includes(f.name)){
    cover.position.set(-x,floor+.30,z);cover.visible=true;
    const blockedBase=render(mesh,false),blocked=render(mesh,true);
    result.blocked=measure(blockedBase,blocked,plate).changed;
    if(f.name==='gun5')images[client+'-blocked']=canvas.toDataURL();
   }
  }
  if(f.name==='gun0'){
   const suppressed=render(switchTo(repair,unity));
   hidden[client]={calls:suppressed.calls-base.calls,changed:measure(base,suppressed,frame).changed};
  }
  views.push(result);
 }
 images['Station-pair']=sheet.toDataURL();
 const peak=memory(),flightMotion={};
 // Draw the production temporal pipeline. Only count proxies referencing a
 // station mesh; motion of all the other fittings is outside this budget.
 cs.meshes.forEach(m=>m.visible=false);
 const post=new Optics(r);
 for(const [layer,name] of ['gun5','watch2'].entries()){
  const f=cases.find(test=>test.name===name),room=sceneFor(f,false),origin=room.position.clone();
  kit.draw(f,f.ship,f.h,{useLabel:f.useLabel});post.size(W,H,1);
  if(!post.level)throw new Error('Optics needs EXT_color_buffer_float');
  const counts=flightMotion[layer?'deck':'cabin']=[];
  for(let i=0;i<5;i++){
   if(i===2)room.position.x+=.12;
   if(i===4){kit.reset();room.position.copy(origin);}
   post.draw(scene,camera,1/60);
   counts.push(post.flow.pass.children.filter(m=>m.visible&&m.geometry===flight[layer].geometry).length);
   if(i===3)images['Flight-optics-'+name]=canvas.toDataURL();
  }
 }
 post.size(W,H,0);
 for(const item of [post.tri.geometry,post.taa,post.glow,post.present,post.flow.material,post.flow.cloth,post.flow.blank])item.dispose();
 kit.dispose();cs.dispose();r.render(scene,camera);
 const report={description:'Offline synthetic WebGL. Unity-data is a recording of C# mesh submissions, not a Unity render.',width:W,height:H,
  renderer:gl.getParameter(gl.RENDERER),version:gl.getParameter(gl.VERSION),glError:gl.getError(),memory:{before,peak,after:memory()},hidden,flightMotion,views};
 r.dispose();return {report,images};
};
