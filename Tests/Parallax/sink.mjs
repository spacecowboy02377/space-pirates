// Recording back ends only. All coordinate decisions are made by the real Readout/Ocean/Vessel.
import assert from 'node:assert/strict';
import {Manometer} from '../../Playtest/src/manometer.js';
import {Debris} from '../../Playtest/src/ships.js';
import {Wreckage} from '../../Playtest/src/wreckage.js';

class Canvas {
 constructor(){this.clearRect();}
 clearRect(){this.circles=[];this.text=[];this.fills=[];this.lines=[];this.rects=[];this.offset=[0,0];this.stack=[];}
 save(){this.stack.push(this.offset);}
 restore(){this.offset=this.stack.pop();}
 translate(x,y){this.offset=[x,y];}
 setTransform(...values){this.transform=values;}
 beginPath(){this.circle=null;this.path=[];}
 closePath(){}
 moveTo(x,y){this.path.push([x,y]);}
 lineTo(x,y){this.path.push([x,y]);}
 arc(x,y,r){this.circle={x,y,r};}
 stroke(){
  if(this.circle)this.circles.push({...this.circle,color:this.strokeStyle,fill:false});
  this.lines.push({path:this.path,color:this.strokeStyle,offset:this.offset});
 }
 fill(){
  if(this.circle)this.circles.push({...this.circle,color:this.fillStyle,fill:true});
  else this.fills.push({path:this.path,color:this.fillStyle});
 }
 fillRect(x,y,width,height){this.rects.push({x:x+this.offset[0],y:y+this.offset[1],width,height,color:this.fillStyle});}
 measureText(s){return {width:s.length*.6*parseFloat(this.font)};}
 fillText(str,x,y){this.text.push({str,x:x+this.offset[0],y:y+this.offset[1],color:this.fillStyle,offset:this.offset});}
}
class Element {
 constructor(tag){this.localName=tag;this.dataset={};this.children=[];this.style={setProperty(){}};this.classList={toggle(){}};}
 append(...all){for(const e of all){e.parent=this;this.children.push(e);}}
 prepend(e){e.parent=this;this.children.unshift(e);}
 replaceChildren(...all){this.children=[];this.append(...all);}
 replaceWith(e){e.parent=this.parent;this.parent.children[this.parent.children.indexOf(this)]=e;}
 remove(){this.parent.children.splice(this.parent.children.indexOf(this),1);}
 get firstElementChild(){return this.children[0];}
}
export function surface(Readout){
 const els=new Map(),ctx=new Canvas();
 const get=id=>{if(!els.has(id))els.set(id,new Element('div'));return els.get(id);};
 // Controlled HUD obstacles in CSS pixels, not a claim of browser layout.
 // Readout.paint owns their visibility. Include a real obstruction for the
 // chart and keep the deck solver responsible for positioning every pin.
 const masks={vessel:[24,24,360,219],compass:[464,24,672,146],lock:[1216,24,360,172],
  log:[24,252,250,108],radarwrap:[24,536,190,222],vitals:[24,764,306,112],
  activity:[644,632,312,40],dockbar:[448,680,704,196],navigation:[1423,510,153,320],
  tray:[1027,252,387,410],pauseToggle:[1423,835,153,41]};
 for(const [id,[left,top,width,height]] of Object.entries(masks))get(id).getBoundingClientRect=()=>({left,top,width,height});
 globalThis.document={getElementById:get,createElement:tag=>new Element(tag),createTextNode:text=>({text}),
  querySelectorAll(selector){
   assert.equal(selector,'#hud > :not([hidden])');
   assert.equal(innerWidth,1600);assert.equal(innerHeight,900);
   return Object.keys(masks).map(get).filter(e=>!e.hidden);
  }};
 get('radar').getContext=()=>ctx;get('meter').append(new Element('i'));
 const view=new Readout();
 return {paint(packet,ship,hand){
   view.paint(packet,ship,hand,'',0,{x:0,y:0});
   assert.deepEqual(ctx.transform,[2,0,0,2,185,185]);
   const pins=ctx.circles.filter(b=>b.fill&&b.r<10),rings=ctx.circles.filter(b=>!b.fill&&b.r<10);
   const rows=get('tray').hidden?[]:get('choices').children.map(e=>({key:e.dataset.key,text:e.children[0].textContent,sub:e.children[1].textContent,selected:e.className.includes(' on')}));
   const txt=id=>get(id).textContent;
   return {pins,ring:rings[0],rings:rings.length,rows,caption:txt('radarcap'),distance:txt('dist'),target:txt('target'),bearing:txt('bearing'),
    air:get('gauges').children[1].children[0].textContent,
    wind:ctx.lines.find(e=>e.color==='#7bffe8')?.path[1],details:txt('detail'),own:txt('ownName'),berth:txt('berth'),readiness:txt('readiness')};
 }};
}
// The two recorders exercise Ocean.reset, including the renderer cache
// release branch on subsequent passages, without constructing WebGL.
export function recordingOcean(Ocean,T,ctx,aspect){
 const cabin=new T.Group(),cache={released:0,reset:0};
 const scene=new T.Scene(),yard={clone(key){
  const art=new T.Group();
  // Only the art is empty. Let Ocean create and release the real Vessel,
  // including its cloth history, SplitMotion, socket hierarchy and pose.
  if(/^\d+$/.test(key))for(const name of ['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail'])
   art.add(Object.assign(new T.Group(),{name}));
  return art;
 }};
 const o=Object.assign(Object.create(Ocean.prototype),{
  camera:new T.PerspectiveCamera(51,aspect,.14,12000),pose:new T.Quaternion(),look:new T.Matrix4(),
  ctx,scope:{hidden:false},cabin,manometer:new Manometer(cabin),market:new T.Group(),fleet:new Map(),people:new Map(),
  r:{renderLists:{dispose(){cache.released++;}},resetState(){cache.reset++;}},
  post:{step:0,flow:{reset(){}}},level:1,scene,yard,wreckage:new Wreckage(scene),fx:new Debris(scene,new T.Group()),
  fencing:{reset(){}},canvas:Object.assign(new EventTarget(),{setPointerCapture(){}})
 });
 o.bind();
 function reset(){
  const expected=cache.reset+Number(!!o.packet);
  o.reset();
  assert.equal(cache.reset,expected);assert.equal(cache.released,expected);
  assert.ok(!o.manometer.root.visible&&o.manometer.last===undefined&&!o.packet&&!o.people.size&&!o.fleet.size);
 }
 return {o,reset};
}
const round=n=>Number(n.toFixed(3));
export function cameraProbe(Ocean,Vessel,T){
 globalThis.innerWidth=1600;globalThis.innerHeight=900;
 const ctx=new Canvas(),{o,reset}=recordingOcean(Ocean,T,ctx,innerWidth/innerHeight);
 reset();
 return {load(p,home,hand){
   o.snapshot(p,home,hand);
   for(const b of o.fleet.values()){
    assert.ok(b instanceof Vessel);b.root.position.copy(b.next);b.root.quaternion.copy(b.rotation);b.root.updateMatrixWorld(true);
   }
   const root=o.fleet.get(o.s.id).root;
   o.cabin.position.copy(root.position);o.cabin.quaternion.copy(root.quaternion);o.cabin.updateMatrixWorld(true);
   return o.s.id;
  },dispose(){reset();o.manometer.dispose();assert.equal(o.manometer.root,null);},drag(x,y){
   const mouse=o.canvas;
   mouse.onpointerdown({button:2,pointerId:1,clientX:300,clientY:350});
   mouse.onpointermove({pointerId:1,clientX:300+x,clientY:350+y});
   mouse.onpointerup({pointerId:1});
   return {az:o.az,el:o.el,...this.view(o.az,o.el,false,1/60)};
  },view(az,el,track,dt=2){
   o.az=az;o.el=el;
   o.observe(dt,track);
   const root=o.fleet.get(o.s.id).root;
   o.scopePaint(o.packet.world,o.s,o.hand,{x:0,y:0},root);
   const gun=[3,4].includes(o.hand.room),ui=o.packet.ui, raw=gun?ui.aimPoint:ui.point;
   // Project the known simulation target, not the position Ocean chose to tag.
   const goal=new T.Vector3(-raw.x,raw.y,raw.z),loc=goal.clone().applyMatrix4(o.camera.matrixWorldInverse),ndc=goal.clone().project(o.camera);
   assert.ok(o.targetPoint(gun).distanceTo(goal)<.001,'settled visual does not match simulation lock');
   const arrow=ctx.fills.find(x=>x.path.length===3),marker=ctx.text.find(x=>x.str.endsWith(' m'));
   const m=o.manometer, dial=m.root.visible?{alarm:m.flag.visible,angle:m.needle.rotation.z}:null;
   const deck=o.hand.aboard?{ink:ctx.rects,letters:ctx.text,
    masks:document.querySelectorAll('#hud > :not([hidden])').map(e=>e.getBoundingClientRect())}:undefined;
   return {cameraX:round(loc.x),depth:round(-loc.z),ndcX:round(ndc.x),ndcY:round(ndc.y),arrow:arrow?Math.sign(arrow.path[0][0]-innerWidth/2):0,
    ...(dial&&{dial}),...(deck&&{deck}),
    marker:marker?.offset.map(round),color:arrow?.color??marker?.color,labels:ctx.text.map(t=>t.str),reticle:ctx.circles.find(b=>b.r===21)?.color,
    axis:o.camera.getWorldDirection(new T.Vector3()).toArray().map(round)};
  }};
}
