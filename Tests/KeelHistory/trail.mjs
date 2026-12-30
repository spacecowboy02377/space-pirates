// Causal impulse: take away only a single frame's distant-colour shutter
// contribution ON visible own-ship surfaces; feed both histories the same future.
import {lab,out,save,tape,sha} from './lab.mjs';
import {setup} from './start.mjs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {mkdirSync,writeFileSync} from 'node:fs';
const name=process.argv[2]||'pulse';assert(/^[\w-]+$/.test(name));const dir=join(out,name);mkdirSync(dir);
function replay({packets,level}){
  const {o,p,b,r,scene,camera,w,h,ok,reset,check,push,px,png,fp,mismatch}=window.lab,{T}=window.lib;
  const rows=[],images={},from=T.DataUtils.fromHalfFloat;
  reset(level,88,30,54);
  const target=p.a.clone(),far=p.a.clone(),omit=p.color.clone();omit.depthTexture=new T.DepthTexture(w,h,T.UnsignedIntType);
  const mat=(uniforms,fragmentShader)=>new T.ShaderMaterial({vertexShader:p.taa.vertexShader,fragmentShader,uniforms,depthTest:false,depthWrite:false});
  const matte=mat({matte:{value:omit.depthTexture},lit:{value:p.color.depthTexture}},'uniform sampler2D matte,lit;void main(){ivec2 pt=ivec2(gl_FragCoord.xy);gl_FragColor=vec4(float(texelFetch(matte,pt,0).x>texelFetch(lit,pt,0).x));}');
  const erase=mat({raw:{value:p.color.texture},depth:{value:null}},'uniform sampler2D raw,depth;void main(){ivec2 pt=ivec2(gl_FragCoord.xy);vec4 v=texelFetch(raw,pt,0);if(texelFetch(depth,pt,0).a>=220.)v.rgb=vec3(0.);gl_FragColor=v;}');
  function shipMask(){
    const root=o.fleet.get(o.s.id).root,proj=camera.projectionMatrix.clone(),auto=r.shadowMap.autoUpdate;
    ok(root.visible,'hidden');root.visible=false;r.shadowMap.autoUpdate=false;
    camera.projectionMatrix.elements[8]+=p.last.x*2/w;camera.projectionMatrix.elements[9]+=p.last.y*2/h;camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();
    try{r.setRenderTarget(omit);r.render(scene,camera);}finally{root.visible=true;r.shadowMap.autoUpdate=auto;camera.projectionMatrix.copy(proj);camera.projectionMatrixInverse.copy(proj).invert();}
    p.pass(target,matte);return fp(target);
  }
  const texture=a=>{const t=new T.DataTexture(a,w,h,T.RGBAFormat,T.HalfFloatType);t.minFilter=t.magFilter=T.LinearFilter;t.needsUpdate=true;return t;};
  function render(snap,shader,history,current=p.color.texture,shutter=snap.shutter,hold=snap.hold){
    const old={...shader.uniforms};Object.assign(shader.uniforms,p.taa.uniforms,{current:{value:current},history:{value:history},previous:{value:snap.hold?snap.before:p.current},shutter:{value:shutter},hold:{value:hold}});shader.uniformsNeedUpdate=true;
    try{p.pass(target,shader);return fp(target);}finally{Object.assign(shader.uniforms,old);shader.uniformsNeedUpdate=true;}
  }
  function present(texture){const u=p.present.uniforms.tex,t=u.value;u.value=texture;
    try{p.pass(null,p.present);return px();}finally{u.value=t;}}
  let origin,history=[];
  for(let i=0;i<=172;i++){
    if(i>=10&&i<30){o.az-=2;o.el+=1.15;}if(i===102){o.az=85;o.el=55;o.zoom=56;}
    const snap=push(i,i%2===0?packets[i/2]:null,1/60,i>=112&&i<120);
    const pulse=[28,136,166].includes(i);if(pulse)origin=i;
    if(!origin)continue;
    const stock=px(),stockFp=fp(p.b),row={frame:i,origin,level,step:p.step,delay:i-origin};
    let mask,off,counter;
    if(pulse){
      mask=shipMask();erase.uniforms.depth.value=p.b.texture;p.pass(far,erase);
      off=render(snap,p.taa,p.a.texture,p.color.texture,0);counter=render(snap,p.taa,p.a.texture,far.texture,0);
    }
    for(const [key,shader]of [['stock',p.taa],['trial',b.taa]]){
      const old=history[key],hi=render(snap,shader,pulse?p.a.texture:old[0]);let lo,eligible=0;
      if(pulse){
        const remote=render(snap,shader,p.a.texture,far.texture);lo=hi.slice();
        for(let j=0;j<hi.length;j+=4)if(mask[j]&&from(hi[j+3])<=130&&off[j]===counter[j]&&off[j+1]===counter[j+1]&&off[j+2]===counter[j+2]){
          eligible++;lo[j]=remote[j];lo[j+1]=remote[j+1];lo[j+2]=remote[j+2];
        }
      }else{
        lo=render(snap,shader,old[1]);
        if(i-origin===1){const a=render(snap,shader,old[0],p.color.texture,snap.shutter,0),c=render(snap,shader,old[1],p.color.texture,snap.shutter,0);row[key+'HoldOff']=mismatch(a,c);}
      }
      for(const t of old||[])t.dispose();
      const pair=history[key]=[texture(hi),texture(lo)],a=present(pair[0]),c=present(pair[1]);
      if(key==='stock'){row.aafp=mismatch(hi,stockFp);row.aa=mismatch(a,stock);ok(!row.aafp&&!row.aa,'pulse A/A mismatch '+JSON.stringify(row));}
      const map=new Uint8Array(a.length);let changed=0,ge8=0,peak=0;
      for(let j=0;j<a.length;j+=4){const d=Math.max(Math.abs(a[j]-c[j]),Math.abs(a[j+1]-c[j+1]),Math.abs(a[j+2]-c[j+2]));if(d)changed++;if(d>=8)ge8++;peak=Math.max(peak,d);map[j]=Math.min(255,d*5);map[j+1]=Math.min(255,d*2);map[j+3]=255;}
      row[key]={eligible,changed,ge8,peak};
      if(level===1&&[0,1,2,3,4].includes(row.delay))images[origin+'-'+row.delay+'-'+key]=png(map);
    }
    rows.push(row);check();
    if(i===32||i-origin===6){for(const key of ['stock','trial'])for(const t of history[key])t.dispose();history=[];origin=null;}
  }
  for(const t of [target,far,omit,matte,erase])t.dispose();return {rows,images};
}
const rows=await lab('both',async(page,meta)=>{
  const env=await page.evaluate(setup),rows=[],files={};
  for(const level of [1,2]){
    const result=await page.evaluate(replay,{packets:tape().slice(0,87),level});
    for(const [key,value]of Object.entries(result.images)){const file=key+'.png',data=Buffer.from(value,'base64');files[file]=sha(data);writeFileSync(join(dir,file),data);}
    rows.push(...result.rows);console.table(result.rows.map(x=>({level,frame:x.frame,A:x.stock.ge8,max:x.stock.peak,B:x.trial.ge8,peak:x.trial.peak})));
  }
  save(join(dir,'result.json'),{env,meta,rows,files});return rows;
});
for(const x of rows){
  assert(!x.stockHoldOff&&!x.trialHoldOff);if(!x.delay)assert(x.stock.ge8>1000);if(x.delay===1)assert(x.stock.ge8>10,'missing inherited pulse');
  if(x.step===1)assert(!x.stock.changed,'crossed cut');assert(!x.trial.ge8,'persistent response');
}