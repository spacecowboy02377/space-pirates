// Device boundary: no browser or installed Three package. Store exactly the arrays the
// Flight classes generate. No event, signal, ammo, shot or UI rules belong here.
class V {
 constructor(x=0,y=0,z=0){this.set(x,y,z)}
 set(x,y,z){Object.assign(this,{x,y,z});return this}
 copy(p){return this.set(p.x,p.y,p.z)}
 clone(){return new V().copy(this)}
 add(p){return this.addScaledVector(p,1)}
 sub(p){return this.addScaledVector(p,-1)}
 subVectors(p,q){return this.set(p.x-q.x,p.y-q.y,p.z-q.z)}
 addScaledVector(p,k){return this.set(this.x+p.x*k,this.y+p.y*k,this.z+p.z*k)}
 multiplyScalar(k){return this.set(this.x*k,this.y*k,this.z*k)}
 negate(){return this.multiplyScalar(-1)}
 dot(p){return this.x*p.x+this.y*p.y+this.z*p.z}
 crossVectors(a,b){return this.set(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x)}
 lengthSq(){return this.dot(this)}
 length(){return Math.sqrt(this.lengthSq())}
 distanceTo(p){return Math.hypot(this.x-p.x,this.y-p.y,this.z-p.z)}
 normalize(){return this.multiplyScalar(1/(this.length()||1))}
 lerpVectors(a,b,k){return this.set(a.x+(b.x-a.x)*k,a.y+(b.y-a.y)*k,a.z+(b.z-a.z)*k)}
 applyQuaternion(q){const {x,y,z}=this;return this.set(0,0,0).addScaledVector(q.u,x).addScaledVector(q.v,y).addScaledVector(q.n,z)}
}
class Attribute {
 constructor(array,stride){this.array=array;this.stride=stride;this.updateRanges=[]}
 setUsage(){return this}
 clearUpdateRanges(){this.updateRanges=[]}
 setXYZ(i,x,y,z){this.array.set([x,y,z],3*i)}
 setXY(i,x,y){this.array.set([x,y],2*i)}
}
class Geometry {
 setIndex(index){this.index=index}
 setAttribute(key,a){this[key]=a}
 setDrawRange(start,count){this.drawRange={start,count}}
}
class Object3D {
 constructor(geometry,material){this.position=new V();this.scale=new V();this.rotation={};this.quaternion={setFromUnitVectors(){}};
  this.geometry=geometry;this.material=material;this.children=[];this.visible=true;this.instanceMatrix=new Attribute();this.instanceColor={}}
 add(child){child.parent=this;this.children.push(child)}
 removeFromParent(){this.parent.children=this.parent.children.filter(x=>x!==this);this.parent=null}
 clone(){return new Object3D()}
 setColorAt(){} setMatrixAt(){} updateMatrix(){}
}
class Material {constructor(opts){Object.assign(this,opts);this.color={setScalar(){}}}}
export const T={Vector3:V,MathUtils:{clamp:(a,l,h)=>Math.min(h,Math.max(l,a))},
 Matrix4:class{makeBasis(u,v,n){return {u,v,n}}},Quaternion:class{setFromRotationMatrix(m){return m}},
 Sphere:class{constructor(center,r){this.center=center;this.radius=r}},DataTexture:class{constructor(data,width,height){this.image={data,width,height}}},
 InterleavedBuffer:Attribute,InterleavedBufferAttribute:Attribute,BufferAttribute:Attribute,BufferGeometry:Geometry,
 Color:class{constructor(c){this.value=c}},MeshBasicMaterial:Material,MeshStandardMaterial:Material,
 BoxGeometry:Geometry,SphereGeometry:Geometry,CylinderGeometry:Geometry,Mesh:Object3D,Group:Object3D,InstancedMesh:Object3D,Object3D};
class Element {
 constructor(){this.children=[];this.classList={toggle(){}};this.style={setProperty(){}};this.dataset={};this.textContent=''}
 replaceChildren(...items){this.children=items}
 append(...items){this.children.push(...items)}
 prepend(...items){this.children.unshift(...items)}
}
export function documentSink(){
 const nodes=new Map();return {createElement:()=>new Element(),createTextNode:text=>({textContent:text}),
  getElementById(id){if(!nodes.has(id))nodes.set(id,new Element());return nodes.get(id)}};
}
export function audioSink(foley){
 const knob={setTargetAtTime(){}};
 const bed={v:{gain:knob},tone:{frequency:knob},a:{playbackRate:knob}};
 foley.ctx={currentTime:0};foley.bus={wind:bed,engine:bed};foley.frame=-1;
 foley.play=name=>foley.calls.push(name);
}
