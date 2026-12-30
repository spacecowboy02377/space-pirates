// A secondary, unlit ID pass of actual visible geometry, not a screenshot or a change to play.
// Count each body unoccluded, behind its own ship, then in the crowd. No shared state edits.
export function silhouette(){
 const {stage,T}=window.scan, {camera,r,canvas,people,packet,weather,cabin}=stage, local=stage.fleet.get(stage.s.id);
 const scale=Math.min(1,960/canvas.width),w=Math.round(canvas.width*scale),h=Math.round(canvas.height*scale);
 const target=new T.WebGLRenderTarget(w,h),pixels=new Uint8Array(w*h*4);
 const scene=new T.Scene();scene.background=new T.Color(0);
 const mats=new Map();
 function flat(m,color){
  const key=color+'-'+m.side;
  if(!mats.has(key))mats.set(key,new T.MeshBasicMaterial({side:m.side,color,toneMapped:false}));
  return mats.get(key);
 }
 const hands=new Set(people.values());
 function add(object,color=0){
  object.traverseVisible(m=>{
   if(!m.isMesh||m.isInstancedMesh)return;
   // The cabin parents its occupants; exclude those subtrees from the ship mask.
   if(object===cabin)for(let n=m;n!==object;n=n.parent)if(hands.has(n))return;
   if(m.isSkinnedMesh)throw Error('inspector needs live skin');
   const material=m.material;
   if(!Array.isArray(material)&&(material.transparent||!material.visible||!material.depthWrite))return;
   const copy=new T.Mesh(m.geometry,Array.isArray(material)?material.map(x=>flat(x,color)):flat(material,color));
   copy.matrixAutoUpdate=false;copy.matrix.copy(m.matrixWorld);copy.name=m.name||m.parent.name;scene.add(copy);
  });
 }
 function coverage(){
  r.setRenderTarget(target);r.render(scene,camera);r.readRenderTargetPixels(target,0,0,w,h,pixels);
  let count=0;for(let i=0;i<pixels.length;i+=4)if(pixels[i]===255&&pixels[i+1]===0&&pixels[i+2]===0)count++;
  return count;
 }
 function probe(id){
  const body=people.get(id);scene.clear();add(body,0xff0000);const full=coverage();
  const walls=cabin.visible?cabin:weather;
  if(!walls.visible)throw Error('missing layer');
  const start=scene.children.length;
  if(!cabin.visible)add(local.model);
  add(walls);
  const vessel=coverage();
  const rays=[];
  for(const y of [.48,1.04,1.62,1.87]){
   const to=body.localToWorld(new T.Vector3(0,y,0)).sub(camera.position);
   const ray=new T.Raycaster(camera.position,to.clone().normalize(),camera.near,to.length()-.01);
   const hits=ray.intersectObjects(scene.children.slice(start),false);
   rays.push(hits.length?[hits[0].object.name,+hits[0].distance.toFixed(3)]:null);
  }
  for(const [other,pilot]of people)if(other!==id)add(pilot);
  const crowded=coverage();return {id,full,vessel,crowded,rays};
 }
 try{
  return {w,h,own:probe(packet.id),target:probe(packet.ui.foe)};
 }finally{
  r.setRenderTarget(null);target.dispose();for(const m of mats.values())m.dispose();
 }
}
