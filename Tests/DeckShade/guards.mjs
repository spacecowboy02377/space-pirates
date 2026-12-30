// Exercise the same translations, occlusion and lens checks as Playtest/qa/optics.mjs,
// plus a real shutter/no-shutter image control. Never writes to shared QA evidence.
export function motion(){
  const {T,Trial}=window.library,{r,check,require}=window.lab;
  const w=320,h=180,c=new T.PerspectiveCamera(60,w/h,.1,2000),scene=new T.Scene();
  c.position.z=10;const initial=c.projectionMatrix.clone(),post=new Trial(r);r.setSize(w,h,false);post.size(w,h,2);
  const mesh=(x,z,width,height,color)=>{
    const m=new T.Mesh(new T.PlaneGeometry(width,height),new T.MeshBasicMaterial({color}));
    m.position.set(x,0,z);scene.add(m);return m;
  };
  const a=mesh(-3.5,0,5,5,0xe2b769),b=mesh(3.5,0,5,5,0x35caaa);
  mesh(0,2,1.4,4,0x142434);mesh(0,-4,60,60,0x0f1123);
  const draw=(dt=1/60)=>post.draw(scene,c,dt);
  const sample=x=>{
    const buf=new Uint16Array(4);r.readRenderTargetPixels(post.velocity,x,90,1,1,buf);
    const [dx,dy,z,valid]=Array.from(buf,T.DataUtils.fromHalfFloat);return {x:dx*w,y:dy*h,z,valid};
  };
  draw();const cold=sample(120);a.position.x+=1.1;b.position.x-=1.1;draw();
  const east=sample(120),west=sample(200),hidden=sample(160),u=post.taa.uniforms,hold=u.hold.value,shutter=u.shutter.value;
  const {half}=window.lab,withBlur=half(post.b),target=post.b.clone();
  // Replay the same material and inputs with shutter zero to prove that the
  // moving image actually changes, not just a value on a JS material object.
  u.shutter.value=0;post.pass(target,post.taa);const sharp=half(target);target.dispose();u.shutter.value=shutter;
  const blurChannels=sharp.reduce((n,v,i)=>n+(v!==withBlur[i]),0);
  c.position.x+=.7;a.position.x+=.7;draw();const follow=sample(120);
  draw(.3);const stall=u.shutter.value,maxError=Math.max(...initial.elements.map((n,i)=>Math.abs(n-c.projectionMatrix.elements[i])));
  post.size(w,h,1);draw();a.position.y+=.4;draw();const vertical=sample(120);post.size(w,h,0);
  r.setSize(window.lab.w,window.lab.h,false);
  require(!cold.valid&&!hidden.valid&&east.x>16.9&&east.x<17.4&&west.x< -16.9&&west.x> -17.4,'opposite motion or visibility');
  require(Math.abs(east.y)<.03&&Math.abs(follow.x)<.03&&Math.abs(follow.y)<.03&&follow.valid===1,'tracked motion');
  require(vertical.y>6&&vertical.y<6.5&&hold===1&&shutter>0&&stall===0&&maxError<1e-7&&blurChannels>0,'lens or shutter');
  check();return {cold,east,west,hidden,follow,vertical,hold,shutter,stall,maxError,blurChannels};
}

export async function lifecycle(packet){
  const {o,stock,trial,gl,r,enter,w,h,draw,check,require,pixels,half,trim,raf}=window.lab;
  enter('cabin',packet);o.quality(0);stock.size(w,h,0);o.draw(1/60,false,trim);
  function lean(p){
    let passes=0,direct=0;const original=p.pass,render=r.render;
    r.render=function(scene,camera){
      require(scene===o.scene&&camera===o.camera&&r.getRenderTarget()===null,'Lean did not render directly');
      direct++;return render.call(this,scene,camera);
    };
    p.pass=function(...args){passes++;return original.apply(this,args);};
    try{draw(p);}finally{p.pass=original;r.render=render;}
    const {calls,triangles}=r.info.render;
    return {image:pixels(),direct,passes,calls,triangles,targets:[p.color,p.a,p.b,p.halo,p.velocity].filter(Boolean).length};
  }
  const a=lean(stock),again=lean(stock),b=lean(trial);
  // Direct MSAA has A/A variability at the limb of Earth. Keep the observed
  // control and A/B counts; require direct rendering and measure the centre separately.
  const mismatches=(x,y)=>{
    let all=0,centre=0;
    for(let i=0;i<x.length;i++)if(x[i]!==y[i]){
      all++;if(Math.abs((i>>2)%w-w/2)<w*.22)centre++;
    }
    return {all,centre};
  };
  const aa=mismatches(a.image,again.image),ab=mismatches(a.image,b.image);
  delete a.image;delete b.image;check();
  require(a.direct===1&&b.direct===1&&!a.passes&&!b.passes&&!a.targets&&!b.targets&&a.calls===b.calls&&a.triangles===b.triangles&&ab.all<200&&ab.centre===0,'Lean changed '+JSON.stringify({a,b,aa,ab}));
  o.quality(1);o.draw(1/60,false,trim);o.draw(1/60,false,trim);check();
  const before=o.yard.ibl,ext=gl.getExtension('WEBGL_lose_context');require(ext,'no loss extension');
  const wait=name=>new Promise((resolve,reject)=>{
    const id=setTimeout(()=>reject(Error('no '+name)),12000);
    o.canvas.addEventListener(name,e=>{clearTimeout(id);resolve({trusted:e.isTrusted,prevented:e.defaultPrevented});},{once:true});
  });
  const lost=wait('webglcontextlost');ext.loseContext();const loss=await lost;
  require(loss.trusted&&loss.prevented&&gl.isContextLost(),'real loss or renderer listener missing');
  await raf();await raf();const ready=wait('webglcontextrestored');ext.restoreContext();const restored=await ready;
  const probe=before!==o.yard.ibl&&o.scene.environment===o.yard.ibl.texture;
  require(restored.trusted&&probe&&!gl.isContextLost(),'IBL not restored');
  const first=trial.step;
  for(let i=0;i<3;i++){o.draw(1/60,false,trim);check();}
  const active=trial.taa.uniforms.hold.value,shutter=trial.taa.uniforms.shutter.value;
  const history=trial.taa.uniforms.history.value===trial.a.texture,nonzero=half(trial.halo).filter(v=>v>0).length;
  // Same restored HDR + glow input, changing only the original/candidate resolve.
  const after=pixels();stock.present.uniforms.tex.value=trial.b.texture;stock.present.uniforms.halo.value=trial.halo.texture;
  stock.pass(null,stock.present);const ref=pixels();check();
  const changed=ref.reduce((n,v,i)=>n+(v!==after[i]),0);
  require(trial.step===first+3&&active===1&&shutter>0&&history&&nonzero>0&&changed>100,'restored render failed');
  return {lean:{before:a,after:b,aa,ab},recovery:{loss,restored,probe,active,shutter,history,nonzero,changed,gl:gl.getError()}};
}
