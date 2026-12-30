// Controlled, physically separated camera pans, ground UV motion, and orbit motion. Each frame is a real post draw.
export function motion({args,mode,steps=48,film=false,lean=false}){
  const {v,w,h,enter,draw,pixels,frame,camera,posts,quality,check,require,sys}=window.lab;
  const {T,sunward}=window.lib;
  quality(lean?0:1);const {tick,spot}=enter(args);
  const p0=camera.position.clone(),q0=camera.quaternion.clone(),right=v(1,0,0).applyQuaternion(q0);
  const cx=Math.round((1+spot[0])*w/2),cy=Math.round((1+spot[1])*h/2),rx=Math.round(w*.115),ry=Math.round(h*.135);
  const expected=(pos)=>{const d=pos.clone().project(camera);return [(1+d.x)*w/2,(1+d.y)*h/2];};
  function center(){
    // Independent mirror solution: normal lies in the plane of camera and key.
    // Intersect the normal bisector using scalar angles, not the shader's reflection test.
    const up=camera.position.clone().normalize(),toward=sunward.clone().addScaledVector(up,-up.dot(sunward)).normalize();
    const R=sys.earth.scale.x,r=camera.position.length(),angle=Math.acos(up.dot(sunward));let lo=0,hi=Math.acos(R/r);
    for(let j=0;j<32;j++){
      const m=(lo+hi)/2,bearing=Math.atan2(r*Math.sin(m),r*Math.cos(m)-R);
      if(bearing<angle-m)lo=m;else hi=m;
    }
    return expected(up.multiplyScalar(R*Math.cos(lo)).addScaledVector(toward,R*Math.sin(lo)));
  }
  // Copy unscaled pixels from the matched readbacks; no GPU timing occurs here.
  const width=384,height=224,strip=document.createElement('canvas');strip.width=width*2;strip.height=height;
  const ctx=strip.getContext('2d'),im=ctx.createImageData(strip.width,height);
  function crop(a,b){
    for(const [x0,p] of [[0,a],[width,b]])for(let y=0;y<height;y++){
      const i=4*((cy+height/2-1-y)*w+cx-width/2);im.data.set(p.subarray(i,i+width*4),(y*strip.width+x0)*4);
    }
    ctx.putImageData(im,0,0);return strip.toDataURL();
  }
  const roll=[],shots={};let prev=null,prev2=null;
  for(let j=-8;j<steps;j++){
    const t=Math.max(0,j);camera.position.copy(p0);camera.quaternion.copy(q0);
    if(mode==='pan')camera.rotateY(t*.00087);
    if(mode==='orbit'){
      // Translate an orbit eye at constant radius, rather than teleporting the globe.
      const axis=v().crossVectors(p0,right).normalize();camera.position.applyAxisAngle(axis,t*.00061);
      camera.quaternion.premultiply(new T.Quaternion().setFromAxisAngle(axis,t*.00061));
    }
    if(mode!=='hold')frame(tick+Math.floor(t/2));camera.updateMatrixWorld();
    draw(0);const a=pixels();draw(1);const b=pixels();
    require(lean||posts[0].current.equals(posts[1].current),'unequal motion');if(j<0)continue;
    const [goalX,goalY]=center(),delta=new Float32Array(4*rx*ry);
    let mass=0,sx=0,sy=0,peak=0,near=0,mean=0,q=0,acc=0,accN=0,samples=0,avg=0,p99=[];
    for(let y=cy-ry;y<cy+ry;y++)for(let x=cx-rx;x<cx+rx;x++){
      const i=(x+y*w)*4,d=.2126*(b[i]-a[i])+.7152*(b[i+1]-a[i+1])+.0722*(b[i+2]-a[i+2]);
      const weight=Math.max(0,d-30);mass+=weight;peak=Math.max(peak,d);sx+=(x+.5)*weight;sy+=(y+.5)*weight;
      if((x-goalX)**2+(y-goalY)**2<9**2){near++;mean+=d;}
      delta[q]=d;
      if(prev){samples++;avg+=Math.abs(d-prev[q]);if(prev2){const v=Math.abs(d-2*prev[q]+prev2[q]);acc+=v;accN++;p99.push(v);}}
      q++;
    }
    p99.sort((a,b)=>a-b);
    roll.push({step:j,frame:tick+(mode==='hold'?0:Math.floor(t/2)),goal:[goalX,goalY],center:mass?[sx/mass,sy/mass]:null,error:mass?Math.hypot(sx/mass-goalX,sy/mass-goalY):null,mass,peak,core:mean/near,
      velocity:samples?avg/samples:null,unstable:accN?acc/accN:null,p99:accN?p99[Math.ceil(p99.length*.99)-1]:null});
    if(film||j===0||j===steps/2||j===steps-1)shots[j]=crop(a,b);
    prev2=prev;prev=delta;
  }
  check();return {roll,shots};
}

export async function restore(view){
  const {o,gl,enter,raf,draw,reset,check,require,pixels}=window.lab;
  o.reset();enter(view);
  function compare(){
    for(let i=0;i<7;i++){draw(0);draw(1);}draw(0);const a=pixels();draw(1);const b=pixels();
    const n=a.reduce((q,x,i)=>q+(x!==b[i]),0);return {a,b,n};
  }
  const pre=compare(),prior=o.yard.ibl;
  const ext=gl.getExtension('WEBGL_lose_context');require(ext,'loss unsupported');
  const c=gl.canvas,once=name=>new Promise((res,reject)=>{const t=setTimeout(()=>reject(Error('timeout: '+name)),12000);c.addEventListener(name,e=>{clearTimeout(t);res(e.isTrusted);},{once:true});});
  const loss=once('webglcontextlost'),restored=once('webglcontextrestored');ext.loseContext();const lost=await loss;
  await raf();await raf();ext.restoreContext();const recovered=await restored;await raf();
  require(lost&&recovered&&o.yard.ibl!==prior&&o.scene.environment===o.yard.ibl.texture,'untrusted restore or lost PMREM');
  // No resize: deleting pre-loss targets after restore can address stale handles in Three.
  check();reset();const post=compare();check();
  const changed=pre.b.reduce((q,x,i)=>q+(x!==post.b[i]),0);
  return {lost,recovered,changed,pre:pre.n,post:post.n};
}
