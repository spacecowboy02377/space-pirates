import {lab,out,save,sha,tape} from './lab.mjs';
import {setup} from './start.mjs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {mkdirSync,writeFileSync} from 'node:fs';

// No read of the candidate's motion code. Compute the pixels independently
// using r174 Mesh.getVertexPosition, both poses, and perspective barycentrics.
function walk({level,packets,frames,plates}){
  const {T}=window.lib,{p,b,o,r,camera,scene,w,h,px,fp,png,check,ok,reset,push,mismatch,hudSnap,compareHud}=window.lab;
  const from=T.DataUtils.fromHalfFloat,rows=[],images={},partial=p.b.clone();
  const diff=(x,y,i)=>Math.max(Math.abs(x[i]-y[i]),Math.abs(x[i+1]-y[i+1]),Math.abs(x[i+2]-y[i+2]));
  const q=(x,f)=>x.sort((u,v)=>u-v)[Math.floor((x.length-1)*f)]??0;
  const stats=arr=>({n:arr.length,p50:q(arr,.5),p95:q(arr,.95),peak:arr.at(-1),ge8:arr.filter(x=>x>=8).length,mae:arr.reduce((a,v)=>a+v,0)/Math.max(arr.length,1)});
  function positions(mesh){
    const n=mesh.geometry.attributes.position.count,mvp=p.current.clone().multiply(mesh.matrixWorld);
    const v=new T.Vector3(),pt=new T.Vector4(),xyz=new Float64Array(n*3);
    for(let j=0;j<n;j++){
      mesh.getVertexPosition(j,v);pt.set(v.x,v.y,v.z,1).applyMatrix4(mvp);
      xyz[3*j]=(.5+.5*pt.x/pt.w)*w;xyz[3*j+1]=(.5+.5*pt.y/pt.w)*h;xyz[3*j+2]=pt.w;
    }
    return xyz;
  }
  function plot(mesh,prev,now,depth,flow,actor){
    const ix=mesh.geometry.index.array,pts=new Map(),joint=mesh.geometry.attributes.skinIndex;
    for(let j=0;j<ix.length;j+=3){
      const a=ix[j]*3,b=ix[j+1]*3,c=ix[j+2]*3;
      const ax=now[a],ay=now[a+1],bx=now[b],by=now[b+1],cx=now[c],cy=now[c+1];
      const det=(by-cy)*(ax-cx)+(cx-bx)*(ay-cy);if(Math.abs(det)<.001)continue;
      const loX=Math.max(0,Math.ceil(Math.min(ax,bx,cx)-.5)),hiX=Math.min(w-1,Math.floor(Math.max(ax,bx,cx)-.5));
      const loY=Math.max(0,Math.ceil(Math.min(ay,by,cy)-.5)),hiY=Math.min(h-1,Math.floor(Math.max(ay,by,cy)-.5));
      for(let y=loY;y<=hiY;y++)for(let x=loX;x<=hiX;x++){
        const i=(x+y*w)*4;if(!actor[i])continue;
        const u=((by-cy)*(x+.5-cx)+(cx-bx)*(y+.5-cy))/det,v=((cy-ay)*(x+.5-cx)+(ax-cx)*(y+.5-cy))/det,t=1-u-v;
        if(Math.min(u,v,t)<0)continue;
        const aa=u/now[a+2],bb=v/now[b+2],cc=t/now[c+2],z=1/(aa+bb+cc);
        if(Math.abs(z-from(depth[i+3]))>.014||z>=(pts.get(i)?.z??Infinity))continue;
        const A=aa*prev[a+2],B=bb*prev[b+2],C=cc*prev[c+2],inv=1/(A+B+C);
        const ox=(A*prev[a]+B*prev[b]+C*prev[c])*inv,oy=(A*prev[a+1]+B*prev[b+1]+C*prev[c+1])*inv;
        pts.set(i,{x:(x+.5-ox)/w-p.jitter.x,y:(y+.5-oy)/h-p.jitter.y,z,oldZ:z/inv,limb:joint.getX(ix[j])!==0});
      }
    }
    const alt=flow.slice(),rounded=new Float16Array(alt.buffer);
    for(const [i,v]of pts){rounded[i]=v.x;rounded[i+1]=v.y;rounded[i+2]=v.oldZ;rounded[i+3]=1;}
    const ref=new T.DataTexture(alt,w,h,T.RGBAFormat,T.HalfFloatType);ref.needsUpdate=true;
    return {pts,ref};
  }
  // Measure only visible pose mesh pixels: remove the animated body, leave
  // shoulder mount, hats on neighbours, particles, floor and front posts intact.
  const omit=p.color.clone();omit.depthTexture=new T.DepthTexture(w,h,T.UnsignedIntType);
  const matte=new T.ShaderMaterial({vertexShader:p.taa.vertexShader,uniforms:{a:{value:null},c:{value:omit.depthTexture}},depthTest:false,depthWrite:false,
      fragmentShader:`uniform sampler2D a,c;void main(){ivec2 pt=ivec2(gl_FragCoord.xy);gl_FragColor=vec4(float(texelFetch(a,pt,0).x<texelFetch(c,pt,0).x));}`});
  function mask(mesh){
    const proj=camera.projectionMatrix.clone();camera.projectionMatrix.elements[8]+=p.last.x*2/w;camera.projectionMatrix.elements[9]+=p.last.y*2/h;camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();
    const update=r.shadowMap.autoUpdate;r.shadowMap.autoUpdate=false;mesh.visible=false;
    try{r.setRenderTarget(omit);r.render(scene,camera);}finally{mesh.visible=true;r.shadowMap.autoUpdate=update;camera.projectionMatrix.copy(proj);camera.projectionMatrixInverse.copy(proj).invert();}
    matte.uniforms.a.value=p.color.depthTexture;p.pass(partial,matte);return fp(partial);
  }
  function matched(snap,velocity,hold=snap.hold,shutter=snap.shutter){
    const u=p.taa.uniforms,old={...u};Object.assign(u,{velocity:{value:velocity},previous:{value:snap.before},shutter:{value:shutter},hold:{value:hold}});
    p.taa.uniformsNeedUpdate=true;
    try{p.pass(partial,p.taa);}finally{Object.assign(u,old);p.taa.uniformsNeedUpdate=true;}
    p.present.uniforms.tex.value=partial.texture;try{p.pass(null,p.present);return px();}finally{p.present.uniforms.tex.value=p.b.texture;}
  }
  reset(level,88,30,54);let prev,priorMesh;
  for(let i=0;i<=Math.max(...frames);i++){
    if(i>=10&&i<30){o.az-=2;o.el+=1.15;}
    const snap=push(i,i%2===0?packets[i/2]:null),mesh=o.people.get(o.hand.id)?.getObjectByName('PoseRig');
    const save=frames.includes(i),a=save?px():null,hud=save?hudSnap():null;
    const work=[r.info.render.calls,r.info.render.triangles];if(p.step===1)b.step=0;
    r.info.reset();b.draw(scene,camera,1/60);const workB=[r.info.render.calls,r.info.render.triangles];
    if(save){
      const independent=px(),aFlow=fp(p.velocity),bFlow=fp(b.velocity);
      const row={frame:i,level,room:o.hand.room,step:p.step,tick:o.packet.world.frame,work,workB,hud:compareHud(hud),raw:mismatch(fp(p.color),fp(b.color)),hold:snap.hold,shutter:snap.shutter};
      ok(!row.raw&&b.step===p.step&&p.last.equals(b.last),'unmatched current RGB or jitter');
      if(!mesh?.visible||!snap.hold){row.cutMismatch=mismatch(a,independent);rows.push(row);continue;}
      ok(mesh===priorMesh,'pose transition');
      const actor=mask(mesh),depth=fp(p.b),{pts,ref}=plot(mesh,prev,positions(mesh),depth,aFlow,actor);
      const aa=matched(snap,p.velocity.texture),trial=matched(snap,b.velocity.texture),truth=matched(snap,ref);
      const shutterA=matched(snap,p.velocity.texture,0),shutterB=matched(snap,b.velocity.texture,0),shutterTruth=matched(snap,ref,0);
      const taaA=matched(snap,p.velocity.texture,1,0),taaB=matched(snap,b.velocity.texture,1,0),taaTruth=matched(snap,ref,1,0);
      const off=matched(snap,ref,0,0);ref.dispose();row.aa=mismatch(aa,a);ok(!row.aa,'replay mismatch');
      let covered=0,validA=0,validB=0,limbs=0;
      const vals=Object.fromEntries(['A','B','shutterA','shutterB','taaA','taaB','realBlur','realTaa','chain','speed','errorA','errorB','limbError'].map(k=>[k,[]]));
      for(let j=0;j<actor.length;j+=4)if(actor[j]){covered++;validA+=aFlow[j+3]!==0;validB+=bFlow[j+3]!==0;}
      for(const [j,v] of pts){
        if(v.limb)limbs++;
        vals.speed.push(Math.hypot(v.x*w,v.y*h));
        const err=data=>Math.hypot((from(data[j])-v.x)*w,(from(data[j+1])-v.y)*h);
        if(aFlow[j+3])vals.errorA.push(err(aFlow));
        if(bFlow[j+3]){vals.errorB.push(err(bFlow));if(v.limb)vals.limbError.push(err(bFlow));}
        for(const [k,x,y]of [['A',a,truth],['B',trial,truth],['shutterA',shutterA,shutterTruth],['shutterB',shutterB,shutterTruth],['taaA',taaA,taaTruth],['taaB',taaB,taaTruth],['realBlur',shutterB,off],['realTaa',taaB,off],['chain',a,independent]])vals[k].push(diff(x,y,j));
      }
      Object.assign(row,{covered,validA,validB,limbs},Object.fromEntries(Object.entries(vals).map(([k,v])=>[k,stats(v)])));
      if(plates.includes(i))for(const [label,data]of Object.entries({stock:a,same:trial,reference:truth,trial:independent,off}))images[i+'-'+label]=png(data);
      rows.push(row);check();
    }
    if(frames.includes(i+1)&&mesh?.visible){prev=positions(mesh);priorMesh=mesh;}
  }
  for(const t of [partial,omit,matte])t.dispose();return {rows,images};
}
const [, ,name,variant]=process.argv;assert(/^[\w-]+$/.test(name));const dir=join(out,name);mkdirSync(dir);
const packets=tape().slice(0,52),frames=[32,36,40,45,52,54,60,65,70,73,76,82,87,94,96,100,102];
const rows=await lab(variant==='stock'?null:variant,async(page,meta)=>{
  const env=await page.evaluate(setup),all=[],files={};
  for(const level of [1,2]){
    const {rows,images}=await page.evaluate(walk,{level,packets,frames,plates:level===1?[45,54,82,96]:[]});
    for(const [key,val]of Object.entries(images)){const name=key+'.png',data=Buffer.from(val,'base64');writeFileSync(join(dir,name),data);files[name]=sha(data);}
    all.push(...rows);console.log('level',level);console.table(rows.map(x=>({i:x.frame,N:x.covered,A:x.validA,B:x.validB,pts:x.A?.n,VA:x.A?.ge8,VB:x.B?.ge8,speed:x.speed?.p95,err:x.errorB?.p95,calls:x.workB[0]-x.work[0]})));
  }
  save(join(dir,'result.json'),{env,meta,files,rows:all});return all;
});
for(const row of rows){
  assert(!row.hud.html&&!row.hud.radar&&!row.hud.scope);
  if(row.step===1){assert.equal(row.cutMismatch,0);continue;}
  assert(row.A.n>=row.covered*.92&&row.limbs>100,'unreliable sample');
  assert(row.validB>row.covered*.98&&row.errorB.p95<.04&&row.limbError.p95<.04,'walking skin lacks correct object motion');
  assert(row.B.ge8<row.A.n*.025&&row.A.ge8>row.A.n*.4,'visible smear vs CPU reprojection');
}
