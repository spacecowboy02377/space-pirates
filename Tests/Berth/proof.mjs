// CPU raster only. Use the shipped port, actual Three guide buffers and controller snapshots.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Berth} from '../../Playtest/src/berth.js';

const temp=process.argv[2],V=(...args)=>new T.Vector3(...args),samples=JSON.parse(readFileSync(join(temp,'samples.json')));
const load=label=>JSON.parse(samples.find(x=>x.label===label).payload);
const file=readFileSync('Art/Harbor/Web/Port.glb');
const {scene:port}=await new GLTFLoader().parseAsync(file.buffer.slice(file.byteOffset,file.byteOffset+file.byteLength),'');
const model=port.children[0],guide=new Berth(port),root=port.children.at(-1);
const [blue,gold,glass,gate]=root.children;
const info={source:'CPU z-buffer / real Port.glb and Three buffers, managed parity / no GPU or Unity player',panels:[]};
const triangles=m=>m.geometry.index.count/3;
const positions=m=>Array.from({length:m.geometry.attributes.position.count},(_,i)=>V().fromBufferAttribute(m.geometry.attributes.position,i));
info.portTriangles=model.children.map(triangles).reduce((a,b)=>a+b);
info.yawChecks=JSON.parse(readFileSync(join(temp,'yaw.json')));
assert.equal(info.portTriangles,40512);
// Cast onto the real mesh at every octagonal foot, not a guessed bounding box.
let feet=0,maxError=0;port.updateMatrixWorld();
for(let j=0;j<6;j++)for(let k=0;k<2;k++){
 const foot=j*2+k;
 const corners=positions(blue).slice(foot*blue.geometry.attributes.position.count/12).slice(0,32).filter((_,i)=>!(i%4));
 const anchor=corners.reduce((p,q)=>p.add(q),V()).multiplyScalar(1/8);
 const lamp=positions(glass).slice(foot*glass.geometry.attributes.position.count/12,(foot+1)*glass.geometry.attributes.position.count/12);
 assert.ok(lamp.every(p=>Math.hypot(p.x-anchor.x,p.z-anchor.z)<.8),'lens over cap');
 for(const p of [anchor,...corners]){
  const ray=new T.Raycaster(p.clone().add(V(0,7,0)),V(0,-1,0),0,8);
  const hit=ray.intersectObject(model,true)[0];assert.equal(hit?.object.material.name,'brass','no overhead collision, correct physical socket');
  maxError=Math.max(maxError,Math.abs(hit.distance-7));
 }
 feet++;
}
assert.ok(maxError<.00005,'no floating lamps');
info.fittedLanterns=feet;info.maxContactErrorMetres=maxError;
const hulls=Object.values(JSON.parse(readFileSync('Art/Anchors/fleet.json'))),bounds=hulls.map(h=>h.bounds);
const widest=Math.max(...bounds.flatMap(b=>[-b.min[0],b.max[0]])),bow=Math.max(...bounds.map(b=>b.max[2]));
const stationRadius=Math.max(...[...model.children,blue,gold,glass].map(m=>Math.max(...positions(m).map(v=>v.length()))));
const minX=Math.min(...positions(gate).map(p=>Math.abs(p.x)));
info.gateHalfWidth=minX;info.widestHalfBeam=widest;info.minimumSideMargin=minX-widest;
info.stationRadius=stationRadius;info.thresholdBowMargin=99-bow-stationRadius;
assert.ok(info.minimumSideMargin>3&&info.thresholdBowMargin>4,'centred inbound clearance across all four approved hulls');

// Load the real SCF2 prototype for the aligned helm view. Only base colours, not canvas maps.
function vessel(){
 const buf=readFileSync('Unity/Assets/Resources/Fleet/02.bytes');let offset=0;
 const int=()=>{offset+=4;return buf.readInt32LE(offset-4);};
 const float=()=>{offset+=4;return buf.readFloatLE(offset-4);};
 const name=()=>{const n=buf[offset++];offset+=n;return buf.toString('ascii',offset-n,offset);};
 const rgb=()=>new T.Color(float(),float(),float()).convertSRGBToLinear();
 assert.equal(int(),0x32464353);assert.equal(int(),2);const nm=int(),n=int(),mats=[],ship=new T.Group();
 for(let i=0;i<nm;i++){
  name();const color=rgb(),metalness=float(),roughness=1-float(),emissive=rgb(),size=int();offset+=size;
  mats.push(new T.MeshStandardMaterial({color,metalness,roughness,emissive}));
 }
 for(let i=0;i<n;i++){
  offset++;const mat=buf[offset++];name();const nv=int(),ne=int(),geo=new T.BufferGeometry();
  const points=new Float32Array(nv*3);for(let j=0;j<nv;j++){points[j*3]=-float();points[j*3+1]=float();points[j*3+2]=float();offset+=36;}
  const idx=Array(ne);for(let j=0;j<ne;j++){idx[j]=nv<65536?buf.readUInt16LE(offset):buf.readUInt32LE(offset);offset+=nv<65536?2:4;}
  for(let j=0;j<ne;j+=3)[idx[j],idx[j+2]]=[idx[j+2],idx[j]]; // X reflection, as in the Web ship exporter.
  geo.setAttribute('position',new T.BufferAttribute(points,3));geo.setIndex(idx);ship.add(new T.Mesh(geo,mats[mat]));
 }
 assert.equal(offset,buf.length);return ship;
}
const ship=vessel();port.add(ship);
info.hullTriangles=ship.children.map(triangles).reduce((a,b)=>a+b);

// The lane must not slice the stern of a vessel lying across the entrance.
{
 const {w,s,h,port:p}=load('clear 0');port.position.set(-p.x,p.y,p.z);port.rotation.x=-.05;
 s.f={x:-1,y:0,z:0};guide.reset();guide.draw(w,s,h,0);
 ship.position.set(0,0,96);ship.rotation.y=Math.PI/2;port.updateMatrixWorld(true);
 const box=new T.Box3().setFromObject(ship,true);
 const rays=new T.Raycaster();let intersections=0;
 for(const marker of root.children.slice(3)){
  const pts=positions(marker).map(p=>p.applyMatrix4(marker.matrixWorld));
  const idx=marker.geometry.index.array;
  for(let i=0;i<idx.length;i++){
   const a=pts[idx[i]],b=pts[idx[i%3===2?i-2:i+1]];
   if(!box.containsPoint(a)&&!box.containsPoint(b))continue;
   rays.set(a,b.clone().sub(a).normalize());rays.far=a.distanceTo(b);
   if(rays.intersectObject(ship,true).length)intersections++;
  }
 }
 info.broadsideGateIntersections=intersections;
 assert.equal(intersections,0,'projected gate crossing the broadside Keelwing');
 console.log('PASS: broadside Keelwing, no marker / hull intersections');
}

// Perspective raster, one face normal per triangle, real nearest-depth occlusion.
// Store scene-linear RGB so the proof can use a common exposure for every state.
function draw(name,label,time,eye,look,fov,width,height,hull=false){
 const {w,s,h,port:p}=load(label);port.position.set(-p.x,p.y,p.z);port.rotation.x=-.05;
 guide.reset();guide.draw(w,s,h,time);ship.visible=hull;
 ship.position.set(0,0,96);ship.rotation.y=Math.PI;
 const camera=new T.PerspectiveCamera(fov,width/height,.14,12000);
 if(eye==='helm'){
  // Stage.observe's launch orbit and tracking offset, expressed in port space.
  const local=port.quaternion.clone().invert();
  ship.position.set(-s.p.x,s.p.y,s.p.z).sub(port.position).applyQuaternion(local);
  const up=V(-s.p.x,s.p.y,s.p.z).normalize().applyQuaternion(local),f=V(-s.f.x,s.f.y,s.f.z).normalize().applyQuaternion(local);
  const east=V().crossVectors(up,f).normalize();ship.quaternion.setFromRotationMatrix(new T.Matrix4().makeBasis(east,up,f));
  const at=ship.position.clone().addScaledVector(up,3.9),a=88*Math.PI/180,b=30*Math.PI/180;
  camera.position.copy(at);camera.up.copy(up);
  if(look==='track'){
   const d=at.clone().negate().normalize();
   camera.position.addScaledVector(d,-72).addScaledVector(up,22).addScaledVector(V().crossVectors(up,d).normalize(),16);
  }else camera.position.addScaledVector(up,72*Math.sin(b)).addScaledVector(east,72*Math.cos(b)*Math.sin(a)).addScaledVector(f,-72*Math.cos(b)*Math.cos(a));
  camera.lookAt(at);
 }else{camera.position.set(...eye);camera.lookAt(...look);}
 port.add(camera);
 port.updateMatrixWorld(true);
 const res=width*height,depth=new Float32Array(res).fill(1),type=new Uint8Array(res),light=new Float32Array(res*3);
 const key=V(-.42,.73,.79).normalize(),rim=V(.64,.44,-.45).normalize(),normal=V(),ab=V(),ac=V(),view=V();
 const inv=port.matrixWorld.clone().invert(),vp=new T.Matrix4().multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse);
 port.traverseVisible(m=>{
  if(!m.isMesh)return;
  const group=m===gate?3:m===glass?2:m===blue||m===gold?1:m.parent===ship?5:4;
  const mat=m.material,geometry=m.geometry,index=geometry.index.array,uv=geometry.attributes.uv;
  const modelToPort=inv.clone().multiply(m.matrixWorld),projection=vp.clone().multiply(m.matrixWorld);
  const verts=positions(m),screen=verts.map(p=>{
   const v=p.clone().applyMatrix4(projection);v.x=(1+v.x)*.5*width;v.y=(1-v.y)*.5*height;return v;
  });
  for(const p of verts)p.applyMatrix4(modelToPort);
  for(let t=0;t<index.length;t+=3){
   const i=index[t],j=index[t+1],k=index[t+2],a=screen[i],b=screen[j],c=screen[k];
   if(a.z>1||b.z>1||c.z>1)continue;
   const dx=b.x-a.x,dy=b.y-a.y,ex=c.x-a.x,ey=c.y-a.y,area=dx*ey-ex*dy;
   if(area>=-1e-7&&mat.side!==T.DoubleSide||Math.abs(area)<1e-7)continue;
   const left=Math.max(0,Math.floor(Math.min(a.x,b.x,c.x))),right=Math.min(width-1,Math.ceil(Math.max(a.x,b.x,c.x)));
   const top=Math.max(0,Math.floor(Math.min(a.y,b.y,c.y))),bottom=Math.min(height-1,Math.ceil(Math.max(a.y,b.y,c.y)));
   if(left>right||top>bottom)continue;
   let {r,g,b:bl}=mat.color;
   if(mat.isMeshBasicMaterial){
    const map=mat.map,d=map.image.data,u=(uv.getX(i)+map.offset.x)*64-.5,col=Math.floor(u),mix=u-col;
    const row=uv.getY(i)>.5?64:0,read=c=>d[4*(row+(c&63))]/255;
    const e=read(col)*(1-mix)+read(col+1)*mix;r*=e;g*=e;bl*=e;
   }else{
    normal.crossVectors(ab.subVectors(verts[j],verts[i]),ac.subVectors(verts[k],verts[i])).normalize();
    if(area>0)normal.negate();
    view.copy(camera.position).sub(verts[i]).normalize().add(key).normalize();
    const sun=Math.max(0,normal.dot(key)),edge=Math.max(0,normal.dot(rim));
    const gain=.32+sun*.9+edge*.47+.15*normal.y,shine=Math.max(0,normal.dot(view))**36*(.14+mat.metalness*.55);
    r=r*gain+mat.emissive.r+shine;g=g*(gain+.02)+mat.emissive.g+shine;bl=bl*(gain+.08)+mat.emissive.b+shine;
   }
   for(let y=top;y<=bottom;y++)for(let x=left;x<=right;x++){
    const X=x+.5-a.x,Y=y+.5-a.y,u=(X*ey-ex*Y)/area,v=(dx*Y-X*dy)/area;
    if(u<0||v<0||u+v>1)continue;
    const z=a.z+u*(b.z-a.z)+v*(c.z-a.z),n=y*width+x;
    if(z>=depth[n])continue;
    depth[n]=z;type[n]=group;light[3*n]=r;light[3*n+1]=g;light[3*n+2]=bl;
   }
  }
 });
 const counts=[0,0,0,0,0,0];for(const id of type)counts[id]++;
 const meshes=root.children.filter(m=>m.visible),tris=meshes.map(triangles).reduce((a,b)=>a+b);
 const panel={name,label,time,width,height,batches:meshes.length,guideTriangles:tris,visibleSamples:{case:counts[1],lamp:counts[2],gate:counts[3],port:counts[4],ship:counts[5]}};
 info.panels.push(panel);if(eye!=='helm')assert.ok(counts[2]>10&&counts[4]>1000,'lamps and port visible: '+label);
 if(label==='moored')assert.equal(counts[3],0);else assert.ok(counts[3]>800,'guide visible: '+label);
 if(hull)assert.ok(counts[5]>10000,'ship visible');
 writeFileSync(join(temp,name+'.rgb'),new Uint8Array(light.buffer));camera.removeFromParent();
}

draw('inbound','slip 0',.94,[110,55,185],[0,3,70],38,3200,1500);
draw('clear','clear 0',1.64,[0,12,193],[0,4,54],34,1584,904);
draw('blocked','barred 0',0,[0,12,193],[0,4,54],34,1584,904);
draw('moored','moored',0,[8,4,79],[0,4.3,49],46,1584,904);
draw('passage','clear 0',.9,[44,31,162],[0,7,77],43,1584,904,true);
draw('launch','launch',1.25,'helm','orbit',51,1584,892,true);
draw('track','interception',.3,'helm','track',51,1584,892,true);
writeFileSync(join(temp,'proof.json'),JSON.stringify(info,null,2)+'\n');
console.log(`PASS: ${feet} cap contacts, max error ${maxError.toFixed(6)} m; all-hull side margin ${info.minimumSideMargin.toFixed(2)} m; bow margin ${info.thresholdBowMargin.toFixed(2)} m`);
console.log(`PASS: ${info.panels.length} depth-tested CPU projections, ${info.portTriangles} port + ${info.hullTriangles} Keelwing triangles`);
