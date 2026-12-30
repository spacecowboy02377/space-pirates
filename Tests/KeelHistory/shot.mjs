// Advance Ocean once, then run the independent second chain on that same pose.
// For attribution, replay the REAL current + depth + flow + prior HDR + jitter.
// No diagnostic pass ever writes either eye's history, velocities or halo.
export function watch({packets,level,frames,plates,end,rig=false,az=88,el=30,zoom=54}){
  const {T}=window.lib,{o,p,b,r,gl,w,h,scene,camera,px,png,fp,reset,push,check,ok,hudSnap,compareHud,mismatch}=window.lab;
  const from=T.DataUtils.fromHalfFloat;
  reset(level,az,el,zoom);
  const rows=[],images={},target=()=>new T.WebGLRenderTarget(w,h,{type:T.HalfFloatType,depthBuffer:false});
  const hdr=target(),mask=target(),cutout=target(),label=target();
  cutout.depthBuffer=true;cutout.depthTexture=new T.DepthTexture(w,h,T.UnsignedIntType);
  const shader=(uniforms,fs)=>new T.ShaderMaterial({vertexShader:p.taa.vertexShader,uniforms,depthWrite:false,depthTest:false,fragmentShader:fs});
  const erase=shader({raw:{value:null},depths:{value:null},band:{value:null}},`uniform sampler2D raw,depths; uniform vec2 band;void main(){
    ivec2 pt=ivec2(gl_FragCoord.xy);vec4 val=texelFetch(raw,pt,0);float z=texelFetch(depths,pt,0).a;
    if(z>=band.x&&z<=band.y)val.rgb=vec3(0.);gl_FragColor=val;}`);
  const labelAt=shader({lit:{value:null},omit:{value:null}},`uniform sampler2D lit,omit;void main(){
    ivec2 pt=ivec2(gl_FragCoord.xy);float z=texelFetch(lit,pt,0).x;gl_FragColor=vec4(float(texelFetch(omit,pt,0).x>z),0.,0.,1.);}`);
  function removed(objs){
    const visible=objs.filter(s=>s.visible);visible.forEach(s=>s.visible=false);
    const proj=camera.projectionMatrix.clone(),update=r.shadowMap.autoUpdate;
    camera.projectionMatrix.elements[8]+=p.last.x*2/w;camera.projectionMatrix.elements[9]+=p.last.y*2/h;
    camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();r.shadowMap.autoUpdate=false;
    try{r.setRenderTarget(cutout);r.render(scene,camera);}finally{
      visible.forEach(s=>s.visible=true);r.shadowMap.autoUpdate=update;camera.projectionMatrix.copy(proj);camera.projectionMatrixInverse.copy(proj).invert();
    }
    labelAt.uniforms.lit.value=p.color.depthTexture;labelAt.uniforms.omit.value=cutout.depthTexture;
    p.pass(label,labelAt);return fp(label);
  }
  function labels(){
    const boat=o.fleet.get(o.s.id),outside=o.hand.room===1;
    const all=removed(outside?[boat.root]:Array.from(o.people.values()));
    const focus=removed(outside?boat.damage.mesh.flat():[o.people.get(o.hand.id)]);
    const ids=new Uint8Array(w*h),counts=[0,0,0];
    for(let j=0;j<ids.length;j++){const k=j*4;ids[j]=!all[k]?0:focus[k]?2:1;counts[ids[j]]++;}
    return {ids,counts,kinds:outside?['field','rigid','curtains']:['field','otherCrew','captain']};
  }
  function masked(raw,depths,lo,hi){
    const u=erase.uniforms;u.raw.value=raw;u.depths.value=depths;u.band.value=new T.Vector2(lo,hi);p.pass(mask,erase);return mask.texture;
  }
  // The normal end-of-draw swap has already happened: a contains prior, b current.
  // previous is a shared mutable matrix, so use the saved PRE-draw value here.
  function resolve(material,snap,{current=p.color.texture,previous=p.a.texture,velocity=p.velocity.texture,hold=snap.hold,shutter=snap.shutter,half=false}={}){
    const old={...material.uniforms};
    // r174 caches the uniforms container; only change its entries.
    Object.assign(material.uniforms,p.taa.uniforms,{previous:{value:snap.hold?snap.before:p.current},current:{value:current},history:{value:previous},velocity:{value:velocity},hold:{value:hold},shutter:{value:shutter}});
    material.uniformsNeedUpdate=true;
    try{p.pass(hdr,material);}finally{Object.assign(material.uniforms,old);material.uniformsNeedUpdate=true;}
    const saved=p.present.uniforms.tex.value;p.present.uniforms.tex.value=hdr.texture;
    try{p.pass(null,p.present);return {image:px(),linear:half?fp(hdr):null};}finally{p.present.uniforms.tex.value=saved;}
  }
  const diff=(a,b,i)=>Math.max(Math.abs(a[i]-b[i]),Math.abs(a[i+1]-b[i+1]),Math.abs(a[i+2]-b[i+2]));
  function changed(a,b){let pixels=0,ge8=0,max=0;for(let i=0;i<a.length;i+=4){const d=diff(a,b,i);if(d)pixels++;if(d>=8)ge8++;max=Math.max(d,max);}return {pixels,ge8,max};}
  function audit(snap,a,independent,row,plate){
    const aa=resolve(p.taa,snap,{half:true}),zz=aa.linear,flow=fp(p.velocity);
    row.aa=changed(aa.image,a);row.aaHdr=mismatch(zz,fp(p.b));
    ok(!row.aa.pixels&&!row.aaHdr,'unmatched replay: '+JSON.stringify(row));
    const trial=resolve(b.taa,snap).image,ownPast=resolve(b.taa,snap,{previous:b.a.texture}).image;
    row.oneStep=changed(a,trial);row.chain=changed(a,independent);row.inherited=changed(trial,ownPast);row.haloOnly=changed(ownPast,independent);
    const sharp=resolve(p.taa,snap,{shutter:0,half:true}),sharpB=resolve(b.taa,snap,{shutter:0,half:true});
    row.offAB=mismatch(sharp.linear,sharpB.linear);
    const cold=resolve(p.taa,snap,{hold:0}).image;
    row.temporal=changed(a,cold);row.blur=changed(a,sharp.image);row.blurB=changed(trial,sharp.image);
    const {ids,kinds,counts}=labels();row.kinds=kinds;row.counts=counts;
    if(row.mismatches.velocity){
      const alt=fp(b.velocity);row.outsideActor=0;row.exceptions=[];
      for(let i=0;i<alt.length;i++)if(alt[i]!==flow[i]&&!ids[i>>2])row.outsideActor++;
      if(row.outsideActor){
        const corrected=resolve(b.taa,snap,{velocity:b.velocity.texture}).image;
        for(let j=0;j<ids.length;j++)if(!ids[j]){
          const i=j*4;
          if(diff(alt,flow,i)||alt[i+3]!==flow[i+3])row.exceptions.push({x:j%w,y:h-1-Math.floor(j/w),z:from(zz[i+3]),stock:Array.from(flow.slice(i,i+4),from),trial:Array.from(alt.slice(i,i+4),from),dn:diff(corrected,trial,i)});
        }
      }
    }
    const actor=o.hand.room!==1,near=actor?17:130,far=actor?30:220;
    const prior=masked(p.a.texture,p.a.texture,0,near),noPast=resolve(p.taa,snap,{previous:prior}).image;
    row.prior=changed(a,noPast);
    const blank=()=>({n:0,flow:0,fast:0,prior:0,aa:0,blurA:0,blurB:0,changed:0,carry:0,eligible:0,leakA:0,leakB:0,peakA:0,peakB:0,sumA:0,sumB:0});
    const groups=[blank(),blank(),blank()],leak=plate?new Uint8Array(a.length):null;
    const fromFar=masked(p.color.texture,p.b.texture,far,65504);
    const sharpMasked=resolve(p.taa,snap,{shutter:0,current:fromFar,half:true});
    const occluded=resolve(p.taa,snap,{current:fromFar}).image,occludedB=resolve(b.taa,snap,{current:fromFar}).image;
    for(let j=0;j<ids.length;j++){
      const i=j*4,z=from(zz[i+3]),g=groups[ids[j]];if(plate)leak[i+3]=255;
      if(z>=far&&diff(a,noPast,i)>=8)g.prior++; // revealing distant scenery
      if(!ids[j]||z>near)continue;
      g.n++;if(from(flow[i+3])===1){g.flow++;if(Math.hypot(from(flow[i])*w,from(flow[i+1])*h)>5)g.fast++;}
      if(diff(a,cold,i)>=8)g.aa++;if(diff(a,sharp.image,i)>=8)g.blurA++;if(diff(trial,sharp.image,i)>=8)g.blurB++;
      if(diff(trial,a,i)>=8)g.changed++;if(diff(ownPast,trial,i)>=8)g.carry++;
      // A far-only colour change can also shift TAA clamping. Keep only pixels
      // with exactly identical shutter-off linear RGB at the same prior history.
      if(diff(sharp.linear,sharpMasked.linear,i))continue;
      g.eligible++;const d=diff(a,occluded,i),e=diff(trial,occludedB,i);
      if(d>=8)g.leakA++;if(e>=8)g.leakB++;g.peakA=Math.max(g.peakA,d);g.peakB=Math.max(g.peakB,e);g.sumA+=d;g.sumB+=e;
      if(plate){leak[i]=Math.min(255,4*d);leak[i+1]=Math.min(255,4*e);leak[i+2]=ids[j]===2?Math.min(255,4*d):0;}
    }
    row.groups=groups;
    if(plate){images[snap.frame+'-leak']=png(leak);images[snap.frame+'-same']=png(trial);images[snap.frame+'-sharp']=png(sharp.image);images[snap.frame+'-counter']=png(occluded);}
  }
  let direct=0,posts=0;
  const render=r.render,passA=p.pass,passB=b.pass;
  if(!level){
    r.render=function(s,c){ok(s===scene&&c===camera&&r.getRenderTarget()===null,'Lean must render to screen');direct++;return render.call(this,s,c);};
    p.pass=b.pass=()=>{posts++;throw Error('Lean post pass');};
  }
  for(let i=0;i<=end;i++){
    direct=0;
    if(i>=10&&i<30){o.az-=2;o.el+=1.15;}
    if(i===102){o.az=85;o.el=55;o.zoom=56;}
    const snap=push(i,i%2===0?packets[i/2]:null,1/60,i>=112&&i<120);
    const sample=frames.includes(i),plate=plates.includes(i),a=sample?px():null,ui=sample?hudSnap():null;
    const work=[r.info.render.calls,r.info.render.triangles];
    if(snap.step===1)b.step=0;
    r.info.reset();b.draw(scene,camera,snap.dt);
    const second=[r.info.render.calls,r.info.render.triangles];
    let poses=0,tris=0;
    if(rig&&level&&p.step>1)for(const guy of o.people.values()){
      const pose=guy.getObjectByName('PoseRig');if(pose?.visible){poses++;tris+=pose.geometry.index.count/3;}
    }
    ok(b.step===p.step&&b.last.equals(p.last)&&second[0]>=work[0]&&second[0]<=work[0]+poses&&second[1]>=work[1]&&second[1]<=work[1]+tris,'chain mismatch '+[i,...work,...second]);
    if(!sample)continue;
    const after=px(),row={frame:i,tick:o.packet.world.frame,design:o.s.design,split:o.s.mode===3,room:o.hand.room,step:p.step,hold:snap.hold,shutter:snap.shutter,level,work,second,poses,panels:p.flow.panels.size,eye:camera.position.toArray(),hud:compareHud(ui)};
    if(plate){images[i+'-stock']=png(a);images[i+'-trial']=png(after);images[i+'-scope']=o.scope.toDataURL().split(',')[1];}
    if(level){
      row.mismatches={raw:mismatch(fp(p.color),fp(b.color)),velocity:mismatch(fp(p.velocity),fp(b.velocity))};
      ok(!row.mismatches.raw&&(!row.mismatches.velocity||poses>0),'different source '+JSON.stringify(row));
      audit(snap,a,after,row,plate);
    }else{
      row.targets=[p,b].map(t=>[t.color,t.a,t.b,t.halo,t.velocity].filter(Boolean).length);
      row.direct=direct;row.posts=posts;row.chain=changed(a,after);r.info.reset();p.draw(scene,camera,1/60);row.aa=changed(a,px());
    }
    check();rows.push(row);
  }
  if(!level){r.render=render;p.pass=passA;b.pass=passB;}
  for(const t of [hdr,mask,cutout,label,erase,labelAt])t.dispose();
  return {rows,images};
}
