// Test-only held poses. No shader replacement. Read the actual WebGL 2 drawing buffer.
export async function initialize(plan){
  const {T,Ocean}=window.lib;
  const canvas=document.getElementById('sky'),scope=document.getElementById('scope');
  scope.getContext('2d',{willReadFrequently:true});
  const o=new Ocean(canvas,scope,1),{scene,camera,r,post}=o;
  if(plan==='dark'){
    // Fault injection on decoded models only. No GLB is written or substituted.
    const loader=o.yard.glb,real=loader.loadAsync.bind(loader);
    loader.loadAsync=async path=>{
      const asset=await real(path);
      if(/^hull\/(02|05|10)\.glb$/.test(path)){
        const m=asset.scene.getObjectByName('Stern_window').material;
        if(path==='hull/05.glb')m.emissiveIntensity=0;else m.emissive.setRGB(0,0,0);
      }
      return asset;
    };
  }
  await o.prepare(()=>{});
  const gl=r.getContext(),w=canvas.width,h=canvas.height;
  const require=(v,why)=>{if(!v)throw Error(why);};
  require(gl instanceof WebGL2RenderingContext&&post.level===1&&o.yard.lods.size===4&&w===1920&&h===1080,'HDR High, 1080p, 4 LODs required');
  const dbg=gl.getExtension('WEBGL_debug_renderer_info'),timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
  const inventory={},bank=new Set(),geos=new Set(),images=new Set();
  function record(id,model){
    let idx=0;
    model.traverse(o=>{
      if(!o.isMesh)return;
      // Direct anonymous children are the merged Shipyard.interior() banks.
      if((id==='cabin'||id==='deck')&&(o.parent!==model||o.name))return;
      const m=o.material,geo=o.geometry,key=id+'/'+(o.name||idx++);
      require(!inventory[key]&&m.isMeshStandardMaterial,'duplicate or unknown mesh: '+key);
      const maps={};for(const k of ['map','normalMap','aoMap','metalnessMap','roughnessMap','emissiveMap'])if(m[k]){
        const t=m[k];images.add(t.source);maps[k]=[t.image.width,t.image.height,t.flipY,t.repeat.y,t.colorSpace];
      }
      bank.add(m);geos.add(geo);
      inventory[key]={name:m.name,family:m.userData.finished,tint:m.color.toArray(),e:m.emissive.toArray(),power:m.emissiveIntensity,
        metal:m.metalness,rough:m.roughness,normal:m.normalScale.toArray(),env:m.envMapIntensity,ao:m.aoMapIntensity,
        side:m.side,vertices:geo.attributes.position.count,indices:geo.index?.count??0,maps};
    });
  }
  for(const [key,obj] of [...Object.entries(o.yard.models),...o.yard.lods])record(key,obj);
  for(const [key,obj] of [['deck',o.weather],['cabin',o.cabin]])record(key,obj);
  function check(){require(!gl.isContextLost()&&gl.getError()===gl.NO_ERROR,'WebGL error or context loss');}
  function draw(){r.info.reset();post.draw(scene,camera,1/60);}
  const reset=()=>{post.step=0;post.flow.reset();};
  function png(bytes,mono=false){
    const c=document.createElement('canvas');c.width=w;c.height=h;
    const ctx=c.getContext('2d'),img=ctx.createImageData(w,h);
    if(mono)for(let j=0;j<h;j++)for(let i=0;i<w;i++){
      const k=(j*w+i)*4;img.data[k]=img.data[k+1]=img.data[k+2]=bytes[(h-1-j)*w+i];img.data[k+3]=255;
    }else for(let j=0;j<h;j++)img.data.set(bytes.subarray((h-1-j)*w*4,(h-j)*w*4),j*w*4);
    ctx.putImageData(img,0,0);return c.toDataURL('image/png').split(',')[1];
  }
  window.lab={o,r,camera,scene,gl,post,draw,reset,check,require,timer,w,h,png};
  check();return {gpu:gl.getParameter(dbg?dbg.UNMASKED_RENDERER_WEBGL:gl.RENDERER),inventory,
    cap:{w,h,level:post.level,timer:!!timer,materials:bank.size,geometries:geos.size,textureSources:images.size,webgl:gl.getParameter(gl.VERSION)}};
}

export async function capture({p,job}){
  const {o,r,camera,scene,gl,post,draw,reset,check,require,w,h,png}=window.lab,{T}=window.lib;
  const orig=Math.random;let seed=173;
  try{
    performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
    o.reset();const hand=p.world.people.find(a=>a.id===p.id),home=p.world.ships.find(a=>a.id===hand.ship);
    o.snapshot(p,home,hand);[o.az,o.el,o.zoom]=job.orbit;o.draw(1/60,false,{x:0,y:0});
  }finally{delete performance.now;Math.random=orig;}
  const ship=o.fleet.get(o.s.id),windowMesh=ship.model.getObjectByName('Stern_window');
  require(windowMesh&&windowMesh.parent===ship.sections[2]&&windowMesh.material.name==='window','wrong pane');
  const mat=windowMesh.material;window.lab.mat=mat;
  const vector=new T.Vector3(),positions=windowMesh.geometry.attributes.position;
  let minX=w,minY=h,maxX=0,maxY=0;
  for(let k=0;k<positions.count;k++){
    vector.fromBufferAttribute(positions,k).applyMatrix4(windowMesh.matrixWorld).project(camera);
    const x=(1+vector.x)*w/2,y=(1+vector.y)*h/2;minX=Math.min(minX,x);minY=Math.min(minY,y);maxX=Math.max(maxX,x);maxY=Math.max(maxY,y);
  }
  const x=Math.max(0,Math.floor(minX)-4),y=Math.max(0,Math.floor(minY)-4),width=Math.min(w,Math.ceil(maxX)+4)-x,height=Math.min(h,Math.ceil(maxY)+4)-y;
  require(width>0&&height>0,'window outside image');
  const roi=target=>{const v=new Uint16Array(width*height*4);r.readRenderTargetPixels(target,x,y,width,height,v);return v;};
  const raw=[];reset();for(let i=0;i<8;i++){draw();raw.push(roi(post.color));}
  const result=new Uint8Array(w*h*4);gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,result);check();
  const depth=new Uint16Array(width*height),hdr=roi(post.b);
  for(let i=0;i<depth.length;i++)depth[i]=hdr[i*4+3];
  const {calls,triangles,points,lines}=r.info.render;
  const budget={calls,triangles,points,lines,programs:r.info.programs.length,...r.info.memory};
  let lights=0;scene.traverseVisible(t=>{if(t.isLight)lights++;});
  const d=o.system.sun.position.clone().sub(o.system.sun.target.position).normalize();
  const sunAlt=Math.asin(d.dot(ship.root.position.clone().normalize()))*180/Math.PI;
  const view={job,sunAlt,budget,lights,sections:ship.sections.filter(x=>x.visible).length,pose:ship.sections.map(s=>s.matrix.toArray()),
    camera:camera.matrixWorld.toArray(),projection:camera.projectionMatrix.toArray(),tier:ship.distant?'far':'near',exposure:r.toneMappingExposure,
    region:[x,y,width,height],emissive:mat.emissive.toArray(),metal:mat.metalness,rough:mat.roughness,material:mat.name};
  // A second held history is diagnostic only. A large emissive marker in the same
  // shader identifies visible samples (not mullions/occluded triangles), before TAA.
  const mask=new Uint8Array(w*h),prior=mat.emissive.clone();
  try{
    reset();mat.emissive.setRGB(16,0,16);
    for(let i=0;i<8;i++){
      draw();const now=roi(post.color);
      for(let k=0;k<width*height;k++)if(now[k*4]!==raw[i][k*4]&&now[k*4+2]!==raw[i][k*4+2]){
        mask[(y+Math.floor(k/width))*w+x+k%width]++;
      }
    }
  }finally{mat.emissive.copy(prior);reset();}
  let coverage=0;for(const v of mask)if(v===8)coverage++;view.coverage=coverage;
  view.depthDigest=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',depth.buffer)),n=>n.toString(16).padStart(2,'0')).join('');
  check();return {view,image:png(result),mask:png(mask,true)};
}

export async function bench(settings){
  const {mat,gl,timer,check,require,r,post,w,h,scene,camera}=window.lab;
  require(timer,'WebGL2 timer not present');const raf=()=>new Promise(requestAnimationFrame);
  const pairPost={A:post,B:new post.constructor(r)};pairPost.B.size(w,h,1);
  const submitFrame=letter=>{r.info.reset();pairPost[letter].draw(scene,camera,1/60);};
  const bind=x=>{mat.emissive.fromArray(x.e);mat.metalness=x.metal;mat.roughness=x.rough;};
  const sets={},summary={};
  for(const [label,right] of [['AA',0],['AB',1]]){
    const pending=[],pairs=[];sets[label]=pairs;
    for(const p of Object.values(pairPost)){p.step=0;p.flow.reset();}
    for(let i=0;i<8;i++)for(const letter of 'AB'){bind(settings[letter==='A'?0:right]);submitFrame(letter);}
    gl.getParameter(timer.GPU_DISJOINT_EXT);
    for(let i=0;i<32;i++){
      await raf();const pair={order:i%2?'BA':'AB'};pairs.push(pair);
      for(const letter of pair.order){
        bind(settings[letter==='A'?0:right]);const q=gl.createQuery();
        gl.beginQuery(timer.TIME_ELAPSED_EXT,q);const start=performance.now();submitFrame(letter);const submit=performance.now()-start;gl.endQuery(timer.TIME_ELAPSED_EXT);
        const {calls,triangles}=r.info.render;pending.push({q,record:pair[letter]={calls,triangles,submit}});
      }
      require(pair.A.calls===pair.B.calls&&pair.A.triangles===pair.B.triangles,'work changed');
    }
    gl.flush();for(let i=0;i<120&&!gl.getQueryParameter(pending.at(-1).q,gl.QUERY_RESULT_AVAILABLE);i++)await raf();
    require(!gl.getParameter(timer.GPU_DISJOINT_EXT),'disjoint timer');
    for(const {q,record} of pending){require(gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE),'missing query');
      record.ns=gl.getQueryParameter(q,gl.QUERY_RESULT);require(record.ns>0,'empty query');gl.deleteQuery(q);}
    const stats=a=>{a.sort((x,y)=>x-y);return {p50:(a[15]+a[16])/2,p95:a[30]};};
    summary[label]={before:stats(pairs.map(p=>p.A.ns/1e6)),after:stats(pairs.map(p=>p.B.ns/1e6)),delta:stats(pairs.map(p=>(p.B.ns-p.A.ns)/1e6))};check();
  }
  return {sets,summary,settings};
}
