// A physical occluder moving in front of a luminous wall. Compare a black wall
// behind the same foreground with the same shutter, TAA, depth and jitter.
import {lab,save,out} from './lab.mjs';
import assert from 'node:assert/strict';
import {join} from 'node:path';
const candidate=process.argv[2]||null;
const data=await lab(candidate,async(page,meta)=>{
  const cases=await page.evaluate(()=>{
    const {T,Test}=window.lib,w=320,h=180,el=document.getElementById('sky');
    const r=new T.WebGLRenderer({canvas:el,antialias:true,powerPreference:'high-performance'});r.setSize(w,h,false);
    r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.02;const gl=r.getContext();
    const s=new T.Scene(),c=new T.PerspectiveCamera(51,w/h,.14,12000);
    function rect(z,width,height,val){const m=new T.Mesh(new T.PlaneGeometry(width,height),new T.MeshBasicMaterial());m.material.color.setScalar(val);m.position.z=-z;s.add(m);return m;}
    const front=rect(50,24,18,.014),wall=rect(500,1400,900,0),detail=rect(49.99,1.1,10,.92);
    const p=new Test(r),t=new T.WebGLRenderTarget(w,h,{type:T.HalfFloatType,depthBuffer:false}),buf=()=>new Uint16Array(w*h*4);
    function pass(light,speed,quality){
      p.size(w,h,quality);if(p.level!==quality)throw Error('HDR unavailable');const prev=new T.Matrix4();
      for(let f=0;f<9;f++){
        front.position.x=detail.position.x=(f-8)*speed*50/(h*.5*c.projectionMatrix.elements[5]);
        // Histories identical; only the final backdrop changes. Ignore glow when
        // measuring a silhouette: the highlight pass intentionally crosses it.
        wall.material.color.setScalar(f===8?light:.014);prev.copy(p.previous);p.draw(s,c,1/60);
      }
      const u=p.taa.uniforms,a=buf(),b=buf(),v=buf();r.readRenderTargetPixels(p.b,0,0,w,h,a);r.readRenderTargetPixels(p.velocity,0,0,w,h,v);
      p.previous.copy(prev);u.shutter.value=0;p.pass(t,p.taa);r.readRenderTargetPixels(t,0,0,w,h,b);r.setRenderTarget(null);
      if(gl.getError()||gl.isContextLost())throw Error('bad frame');return {a,b,v};
    }
    const from=T.DataUtils.fromHalfFloat,rows=[];
    for(const quality of [1,2])for(const speed of [0,4,8,12,17,26,35]){
      const left=pass(0,speed,quality),right=pass(1,speed,quality);let bleed=0,peak=0,off=0,detailBlur=0,fore=0,flow=0;
      for(let i=0;i<left.a.length;i+=4){
        if(from(left.a[i+3])>55)continue;
        fore++;const delta=Math.abs(from(left.a[i])-from(right.a[i]));
        if(delta>.001)bleed++;peak=Math.max(peak,delta);off+=Math.abs(from(left.b[i])-from(right.b[i]))>.001;
        const x=i/4%w;if(Math.abs(x-w/2)<25&&Math.abs(from(right.b[i])-from(right.a[i]))>.001)detailBlur++;
        if(from(left.v[i+3])===1)flow=Math.max(flow,from(left.v[i])*w);
      }
      rows.push({quality,speed,fore,flow,bleed,peak,off,detailBlur});
    }
    return rows;
  });return {meta,cases};
});
console.table(data.cases);save(join(out,'edge-'+(candidate||'stock')+'.json'),data);
for(const row of data.cases){
  assert(row.fore>4000&&Math.abs(row.flow-row.speed)<.1);assert.equal(row.off,0,'off-shutter mismatch');
  if(row.speed>=8)assert(row.detailBlur>20,'foreground blur disabled');
}
assert(data.cases.every(x=>x.bleed===0),'behind an opaque moving silhouette, a remote wall must not change the shutter result');
