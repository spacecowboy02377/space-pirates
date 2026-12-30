// Browser side. One real Ocean, one renderer and two independent Optics chains.
// Hold each loaded scene still so draw order cannot change pose, FX or depth.
export async function setup(){
  const {T,Ocean,Trial}=window.library;
  // Pin the 2D readback backend. Chrome may switch GPU→CPU text rasterization
  // mid-pair after repeated getImageData calls, even for stock vs stock.
  document.getElementById('scope').getContext('2d',{willReadFrequently:true});
  const o=new Ocean(document.getElementById('sky'),document.getElementById('scope'),1);
  const {r,camera,scene}=o,gl=r.getContext(),w=o.canvas.width,h=o.canvas.height;
  const stock=o.post,trial=new Trial(r);o.post=trial;trial.size(w,h,1);
  const require=(ok,why)=>{if(!ok)throw Error(why);};
  require(gl instanceof WebGL2RenderingContext&&trial.level,'WebGL2 HDR required');
  await o.prepare(()=>{});
  const debug=gl.getExtension('WEBGL_debug_renderer_info'),timer=gl.getExtension('EXT_disjoint_timer_query_webgl2');
  const raf=()=>new Promise(requestAnimationFrame),trim={x:0,y:0};
  const draw=(p,dt=1/60)=>{r.info.reset();p.draw(scene,camera,dt);};
  const pixels=(x=0,y=0,width=w,height=h)=>{
    const bytes=new Uint8Array(width*height*4);gl.readPixels(x,y,width,height,gl.RGBA,gl.UNSIGNED_BYTE,bytes);return bytes;
  };
  const half=target=>{
    const bytes=new Uint16Array(target.width*target.height*4);
    r.readRenderTargetPixels(target,0,0,target.width,target.height,bytes);return bytes;
  };
  const png=bytes=>{
    const c=document.createElement('canvas');c.width=w;c.height=h;
    const ctx=c.getContext('2d'),image=ctx.createImageData(w,h);
    for(let y=0;y<h;y++)image.data.set(bytes.subarray(y*w*4,(y+1)*w*4),(h-1-y)*w*4);
    ctx.putImageData(image,0,0);return c.toDataURL().split(',')[1];
  };
  const scope=()=>{
    o.scopePaint(o.packet.world,o.s,o.hand,trim,o.fleet.get(o.s.id).root);
    return o.ctx.getImageData(0,0,w,h).data;
  };
  const check=()=>require(!gl.isContextLost()&&!gl.getError(),'render error or context lost');
  function reset(){for(const p of [stock,trial]){p.step=0;p.flow.reset();}}
  function enter(name,packet){
    o.reset();
    const hand=packet.world.people.find(p=>p.id===packet.id),home=packet.world.ships.find(s=>s.id===hand.ship);
    // Freeze only interpolation age and random debris at the chosen snapshot.
    // Native browser time and rAF remain untouched during samples.
    const rand=Math.random;let seed=2037;
    try{
      performance.now=()=>1000;Math.random=()=>((seed=seed*16807%2147483647)/2147483647);
      o.snapshot(packet,home,hand);
      if(name==='battle')[o.az,o.el,o.zoom]=[90,10,102];
      o.draw(1/60,false,trim);
    }finally{Math.random=rand;delete performance.now;}
    reset();check();
  }
  window.lab={o,r,gl,stock,trial,enter,reset,check,require,draw,pixels,half,png,scope,timer,raf,w,h,trim};
  return {gpu:gl.getParameter(debug?debug.UNMASKED_RENDERER_WEBGL:gl.RENDERER),timer:!!timer,
    size:[w,h],webgl:gl.getParameter(gl.VERSION),level:o.level,lods:o.yard.lods.size};
}

export function capture({name,packet}){
  const {o,r,stock,trial,enter,check,draw,pixels,half,png,scope,w,h,reset}=window.lab;
  const {T}=window.library,from=T.DataUtils.fromHalfFloat;
  enter(name,packet);
  const hero=name==='battle'?null:o.people.get(packet.id),camera=o.camera,center=hero?.getWorldPosition(new T.Vector3()).project(camera);
  const ax=center?Math.round((1+center.x)*w/2):w/2,ay=center?Math.round((1+center.y)*h/2):h/2;
  const box=[ax-42,ay-42,84,84];
  const patches=[];
  for(let frame=0;frame<7;frame++){
    draw(stock);const a=hero?pixels(...box):null;draw(trial);if(hero)patches.push([a,pixels(...box)]);
  }
  const snap=p=>{
    draw(p);const raw=pixels();
    const {calls,triangles}=r.info.render;
    return {raw,calls,triangles,scope:scope(),hdr:half(p.b),halo:half(p.halo),flow:half(p.velocity)};
  };
  const a=snap(stock),repaint=scope(),b=snap(trial),repaintB=scope();
  if(hero)patches.push([a.raw,b.raw]);
  const diff=(x,y)=>{let n=0;for(let i=0;i<x.length;i++)if(x[i]!==y[i])n++;return n;};
  const mismatch={};for(const key of ['hdr','halo','scope','flow'])mismatch[key]=diff(a[key],b[key]);
  const count=x=>{let n=0;for(const v of x)if(v)n++;return n;};
  const view={name,tick:packet.world.frame,room:o.hand.room,fleet:o.fleet.size,shots:packet.world.shots.length,crew:o.people.size,
    eye:camera.position.toArray(),fov:camera.fov,anchor:hero?[ax,h-1-ay]:null,scene:{cabin:o.cabin.visible,market:o.market.visible,deck:o.weather.visible},
    draws:[a.calls,b.calls],triangles:[a.triangles,b.triangles],mismatch,scopeAA:diff(a.scope,repaint),scopeAB:diff(repaint,b.scope),scopeBB:diff(b.scope,repaintB),scopeNonZero:count(a.scope),haloNonZero:count(a.halo),
    hold:trial.taa.uniforms.hold.value,shutter:trial.taa.uniforms.shutter.value};
  const light=(img,i)=>.2126*img[i]+.7152*img[i+1]+.0722*img[i+2];
  const all={changed:0,brightened:0,channelRise:0,lumaRise:0,bright:0,brightChanged:0,sky:0,skyChanged:0,far:0,farChanged:0,maxDN:0,meanDrop:0};
  const seam={n:0,over4:0,max:0};
  const mask=new Uint8Array(w*h*4),drops=[];
  for(let i=0;i<a.raw.length;i+=4){
    const dr=a.raw[i]-b.raw[i],dg=a.raw[i+1]-b.raw[i+1],db=a.raw[i+2]-b.raw[i+2];
    const changed=!!(dr||dg||db),delta=light(a.raw,i)-light(b.raw,i);
    const z=from(a.hdr[i+3]),peak=from(Math.max(a.hdr[i],a.hdr[i+1],a.hdr[i+2]));
    if(name==='boards'){
      // The central bare stretch above the captain, between the brass runners.
      const x=(i>>2)%w,y=h-1-Math.floor((i>>2)/w);
      if(x>=613&&x<667&&y>=185&&y<335){seam.n++;if(delta>4)seam.over4++;seam.max=Math.max(seam.max,delta);}
    }
    if(Math.min(dr,dg,db)<0){all.brightened++;all.channelRise=Math.max(all.channelRise,-dr,-dg,-db);all.lumaRise=Math.max(all.lumaRise,-delta);}
    if(z>=10000){all.sky++;if(changed)all.skyChanged++;}
    if(z>=25){all.far++;if(changed)all.farChanged++;}
    if(peak>=.87){all.bright++;if(changed)all.brightChanged++;}
    if(changed){all.changed++;drops.push(delta);all.meanDrop+=delta;all.maxDN=Math.max(all.maxDN,dr,dg,db);}
    mask[i]=mask[i+1]=mask[i+2]=Math.max(0,Math.min(255,Math.round(delta*16)));mask[i+3]=255;
  }
  const quantile=(arr,f)=>arr.sort((a,b)=>a-b)[Math.max(0,Math.ceil(f*arr.length)-1)]??0;
  all.meanDrop/=w*h;all.changedP95=quantile(drops,.95);view.all=all;if(seam.n)view.seam=seam;
  if(hero){
    // One untimed, matched-jitter actor omission isolates visible floor, rather
    // than accidentally counting a darkened boot or a jacket as a floor shadow.
    hero.visible=false;stock.step=trial.step-1;draw(stock,.3);const empty=half(stock.b);hero.visible=true;
    const soles=[new T.Box3(),new T.Box3()],v=new T.Vector3(),inverse=hero.matrixWorld.clone().invert();
    hero.traverseVisible(m=>{
      if(!m.isMesh)return;
      const position=m.geometry.attributes.position,local=inverse.clone().multiply(m.matrixWorld);
      for(let i=0;i<position.count;i++){
        v.fromBufferAttribute(position,i).applyMatrix4(local);
        if(v.y<.03)soles[+(v.x>0)].expandByPoint(v);
      }
    });
    const proj=trial.current.clone().multiply(camera.matrixWorld).elements,eyeToHero=inverse.multiply(camera.matrixWorld);
    const groups={sole:[],tight:[],control:[],fittings:[]},jitter=[],centroid=[];
    for(let y=ay-115;y<=ay+120;y++)for(let x=ax-142;x<=ax+142;x++){
      const i=(x+y*w)*4,z=from(b.hdr[i+3]);
      if(b.hdr[i+3]!==empty[i+3]||z>=25)continue;
      v.set(((x+.5)*2/w-1+proj[8])*z/proj[0],((y+.5)*2/h-1+proj[9])*z/proj[5],-z).applyMatrix4(eyeToHero);
      const dx=Math.abs(v.x),dz=Math.abs(v.z),ry=Math.hypot(dx,dz);
      // Independent geometry windows for the cabin rails and the deck iris;
      // port uses the outboard floor away from the actor, not a guessed boot.
      if(Math.abs(v.y)<.13&&(name==='cabin'?dx>.52&&dx<.80&&dz<1.43:
        name==='deck'?ry>1.07&&ry<1.40:ry>1.1&&ry<1.85))groups.fittings.push(i);
      if(Math.abs(v.y)>.065)continue;
      v.y=0;const dist=Math.min(...soles.map(s=>s.distanceToPoint(v)));
      if(dist>.19&&dist<.30)groups.control.push(i);
      if(dist>.12)continue;
      groups.sole.push(i);if(dist<.06)groups.tight.push(i);centroid.push([x,h-1-y]);
      const offset=((x-box[0])+(y-box[1])*box[2])*4;
      if(x<box[0]||x>=box[0]+box[2]||y<box[1]||y>=box[1]+box[3])continue;
      const series=patches.map(([left,right],f)=>{const j=f===7?i:offset;return light(left,j)-light(right,j);});
      const avg=series.reduce((sum,n)=>sum+n,0)/series.length;
      jitter.push(Math.sqrt(series.reduce((sum,n)=>sum+(avg-n)**2,0)/series.length));
    }
    view.soleBounds=soles.map(s=>[s.min.toArray(),s.max.toArray()]);view.jitterP95=quantile(jitter,.95);
    view.stats={};
    for(const [key,idx] of Object.entries(groups)){
      const mean=img=>idx.reduce((sum,i)=>sum+light(img,i),0)/idx.length;
      const d=idx.map(i=>light(a.raw,i)-light(b.raw,i));
      view.stats[key]={n:idx.length,changed:d.filter(v=>v>0).length,before:mean(a.raw),after:mean(b.raw),p95:quantile(d,.95),max:d.at(-1)};
    }
    view.maskBounds=[0,1].map(axis=>[Math.min(...centroid.map(p=>p[axis])),Math.max(...centroid.map(p=>p[axis]))]);
  }
  reset();check();
  return {view,images:{before:png(a.raw),after:png(b.raw),delta:png(mask),...(view.scopeNonZero?{scope:o.scope.toDataURL().split(',')[1]}:{})}};
}
