// Longitude east, latitude north, simulation seconds, camera radius, upward lens offset (rad).
// Deliberate witnesses for the mirror locus, not a claim about time spent there in combat.
export const views={
  Pacific:[-136,17,1395,1430,.145], Baja:[-110,24,1095,1450,.155],
  Desert:[-105,34,1030,1430,.145], Overcast:[-115,27,1135,1450,.155],
  Cities:[-45,-23,1190,1420,0,'night'], DateLine:[-180,22,1735,1580,.12],
  Greenland:[-45,69,580,1450,.14], Coast:[-121,36,1185,1420,.12],
  Grazing:[140,34,2735,1530,.19], Atlantic:[-40,27,2795,1120,.12],
  Terminator:[-45,-23,0,1480,.15,'side'], Launch:null
};

export async function setup(packet){
  const {T,Trial,Ocean,Optics,sunward}=window.lib;
  const v=(...a)=>new T.Vector3(...a),require=(x,why)=>{if(!x)throw Error(why);};
  const c=document.querySelector('#sky'),scope=document.querySelector('#scope');scope.getContext('2d',{willReadFrequently:true});
  const o=new Ocean(c,scope,1),{r,camera,scene}=o,gl=r.getContext(),w=c.width,h=c.height;
  await o.prepare(()=>{});
  const sys=o.system,stock=sys.earth.material,other=new Trial(new T.Scene(),o.yard),trial=other.earth.material;
  const haze=sys.air.children.find(m=>m.material.blending===T.AdditiveBlending);
  const brume=other.air.children.find(m=>m.material.blending===T.AdditiveBlending).material;
  const fog=[haze.material,haze.material.fragmentShader===brume.fragmentShader?haze.material:brume];
  const posts=[o.post,new Optics(r)];posts[1].size(w,h,1);
  require(gl instanceof WebGL2RenderingContext&&posts.every(p=>p.level===1),'HDR WebGL2 required');
  require(stock.map===trial.map&&stock.emissiveMap===trial.emissiveMap&&stock.map===o.yard.tex.Earth&&stock.emissiveMap===o.yard.tex.Night,'binding drift');
  const check=()=>{const code=gl.getError();require(!gl.isContextLost()&&!code,'render error '+code);};
  const timer=gl.getExtension('EXT_disjoint_timer_query_webgl2'),dbg=gl.getExtension('WEBGL_debug_renderer_info');
  const gpu=gl.getParameter(dbg?dbg.UNMASKED_RENDERER_WEBGL:gl.RENDERER),raf=()=>new Promise(requestAnimationFrame);
  const pixels=()=>{const a=new Uint8Array(w*h*4);gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,a);return a;};
  const half=t=>{const a=new Uint16Array(t.width*t.height*4);r.readRenderTargetPixels(t,0,0,t.width,t.height,a);return a;};
  const png=a=>{const el=document.createElement('canvas');el.width=w;el.height=h;const ctx=el.getContext('2d'),im=ctx.createImageData(w,h);
    for(let y=0;y<h;y++)im.data.set(a.subarray(y*w*4,(y+1)*w*4),(h-1-y)*w*4);ctx.putImageData(im,0,0);return el.toDataURL();};
  const reset=()=>{for(const p of posts){p.step=0;p.flow.reset();}};
  const quality=q=>{o.quality(q);posts[1].size(w,h,q);};
  function draw(arm,dt=1/60){sys.earth.material=arm?trial:stock;haze.material=fog[arm];r.info.reset();posts[arm].draw(scene,camera,dt);}
  function frame(tick){
    const a=tick/30*.012-.43,moon={x:2850*Math.cos(a)*Math.cos(.19),y:2850*Math.cos(a)*Math.sin(.19),z:2850*Math.sin(a)};
    // Isolate the actual Orrery. No ship, nodes or port in synthetic surface cases.
    sys.frame({world:{frame:tick,nodes:[]},ui:{moon,port:{x:0,y:1310.36,z:-65.57}}},null,camera.position,camera,false);sys.home.visible=false;
  }
  function enter(args){
    sys.earth.material=stock;haze.material=fog[0];let spot=null,tick=0,mu=null;
    if(!args){
      const h=packet.world.people.find(x=>x.id===packet.id),s=packet.world.ships.find(x=>x.id===h.ship);
      const rand=Math.random;let seed=36;
      try{performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);o.snapshot(packet,s,h);o.draw(1/60,false,{x:0,y:0});}
      finally{Math.random=rand;delete performance.now;}
    }else{
      const [lon,lat,time,radius,lift,mode]=args;tick=time*30;frame(tick);
      const u=lon*Math.PI/180,t=lat*Math.PI/180;
      const n=v(Math.cos(u)*Math.cos(t),Math.sin(t),-Math.sin(u)*Math.cos(t)).applyQuaternion(sys.earth.quaternion);
      mu=n.dot(sunward);
      if(!mode)require(mu>.3&&mu<.99,'unlit mirror');
      const view=mode?n.clone():sunward.clone().negate().reflect(n);
      const R=sys.earth.scale.x,base=n.clone().multiplyScalar(R),b=base.dot(view);
      const distance=Math.sqrt(b*b+radius*radius-R*R)-b;
      camera.position.copy(base).addScaledVector(view,distance);
      camera.up.copy(mode?v(0,1,0):camera.position).normalize();camera.lookAt(base);camera.rotateX(lift);camera.updateMatrixWorld();
      frame(tick);spot=base.clone().project(camera).toArray();
    }
    reset();check();
    return {args,tick,spot,mu,eye:camera.position.toArray(),quaternion:camera.quaternion.toArray(),fov:camera.fov,
      pose:sys.earth.quaternion.toArray(),weather:sys.clouds.quaternion.toArray(),scale:sys.earth.scale.x,cloudRadius:sys.clouds.scale.x};
  }
  const lut=Float32Array.from({length:65536},(_,i)=>T.DataUtils.fromHalfFloat(i));
  window.lab={o,r,gl,sys,stock,trial,haze,fog,scene,camera,posts,timer,raf,w,h,pixels,half,png,enter,reset,check,draw,frame,quality,require,lut,v};
  return {gpu,w,h,timer:!!timer,three:T.REVISION,exposure:r.toneMappingExposure,key:sunward.toArray(),render:gl.getParameter(gl.VERSION),quality:posts[0].level};
}

// Untouched A/B render paths. Inspect raw pre-post scene and display output; measure matching camera history.
export function pair({args,lean=false}){
  const {enter,draw,check,png,half,posts,pixels,w,h,r,require,quality,lut}=window.lab;
  quality(lean?0:1);const meta=enter(args);
  for(let i=0;i<(lean?1:7);i++){draw(0);draw(1);}
  const snap=arm=>{
    draw(arm);const p=posts[arm],raw=pixels(),{calls,triangles}=r.info.render;
    return {raw,calls,triangles,...(!lean?{scene:half(p.color),resolved:half(p.b),flow:half(p.velocity),halo:half(p.halo)}:{})};
  };
  const a=snap(0),b=snap(1),repeat=lean?snap(0):null;check();
  require(a.calls===b.calls&&a.triangles===b.triangles,'draw or triangle change');
  const mismatch={};for(const key of lean?['raw']:['scene','resolved','raw','flow','halo']){
    let n=0;for(let i=0;i<a[key].length;i++)if(a[key][i]!==b[key][i])n++;mismatch[key]=n;
  }
  let z=0,near=0,nearChange=0,sky=0,skyChange=0;
  if(!lean){
    require(posts[0].current.equals(posts[1].current)&&posts[0].step===8&&posts[1].step===8,'jitter drift');
    for(let i=0;i<a.resolved.length;i+=4){
      if(a.resolved[i+3]!==b.resolved[i+3])z++;
      const depth=lut[a.resolved[i+3]],changed=a.scene[i]!==b.scene[i]||a.scene[i+1]!==b.scene[i+1]||a.scene[i+2]!==b.scene[i+2];
      if(depth<130){near++;nearChange+=changed;}if(depth>9500){sky++;skyChange+=changed;}
    }
    require(!z&&!mismatch.flow,'depth/velocity mismatch');
  }
  const diff=new Uint8Array(a.raw.length);let max=0;
  for(let i=0;i<a.raw.length;i+=4){const x=a.raw,y=b.raw;
    const d=.2126*(y[i]-x[i])+.7152*(y[i+1]-x[i+1])+.0722*(y[i+2]-x[i+2]);
    diff[i]=Math.min(255,Math.max(0,d)*5);diff[i+1]=Math.min(255,Math.max(0,-d)*5);diff[i+2]=Math.min(255,Math.abs(d)*1.6);diff[i+3]=255;max=Math.max(max,Math.abs(d));}
  window.lab.last={a,b,meta,lean};
  const aa=repeat?repeat.raw.reduce((n,x,i)=>n+(x!==a.raw[i]),0):null;
  return {meta,calls:a.calls,triangles:a.triangles,mismatch,z,near,nearChange,sky,skyChange,max,aa,
    images:{A:png(a.raw),B:png(b.raw),delta:png(diff)}};
}
