import {test} from 'node:test';
import assert from 'node:assert/strict';
import {withLab} from './lab.mjs';

// A/A via DECK_CONTROL=1 must fail the first assertion, not silently pass a bypass.
test('local concavity shades a receiver, not detached silhouettes, sloped planes, lamps or sky',async()=>{
  const rows=await withLab(page=>page.evaluate(()=>{
    const {T,Stock,Trial}=window.library;
    const r=new T.WebGLRenderer({antialias:true}),gl=r.getContext();r.toneMapping=T.ACESFilmicToneMapping;
    function pair(w,h){
      const c=new T.PerspectiveCamera(56,w/h,.14,12000);c.position.z=10;r.setSize(w,h);
      const scene=new T.Scene();scene.background=new T.Color(.11,.19,.37);
      const plane=(x,y,z,width,height,k)=>{
        const mesh=new T.Mesh(new T.PlaneGeometry(width,height),new T.MeshBasicMaterial({color:new T.Color(k,k,k)}));
        mesh.position.set(x,y,z);scene.add(mesh);return mesh;
      };
      plane(0,0,0,11,6,.21);
      plane(-2.2,0,.14,1,1,.09); // near fitting
      plane(2.2,0,1.5,1,1,.09); // detached, not a contact
      plane(0,-2,.01,3,1,2.5);plane(0,-2,.16,1,.5,.12); // bright receiver with a step
      plane(0,2,.8,3,1,.19).rotation.x=.8;
      plane(-3.8,2,.001,1.5,1.25,.1).material.color.setRGB(0,.21,.42);
      plane(-3.8,2,.15,.6,.55,.10); // saturated panel, below bloom threshold
      // A thin deep slit (between planks) is not two broad ground contacts.
      // Recess it in two otherwise coplanar panels. Viewing the base through
      // the gap should not produce a bright, stippled streak in the AO delta.
      const slit=8/h;
      for(const sign of [-1,1])plane(5.25/h+sign*(.48+slit/2),0,.12,.96,1,.1);
      const render=Type=>{
        const post=new Type(r);post.size(w,h,1);if(!post.level)throw Error('HDR unavailable');
        post.draw(scene,c,1/60);const raw=new Uint8Array(w*h*4),hdr=new Uint16Array(w*h*4);
        gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,raw);r.readRenderTargetPixels(post.b,0,0,w,h,hdr);
        post.size(w,h,0);return {raw,hdr};
      };
      const a=render(Stock),b=render(Trial),counts={width:w,near:0,changed:0,peak:0,stray:0,slit:0,slitChanged:0,hdrMismatch:0,gl:gl.getError()};
      for(let i=0;i<w*h;i++){
        const x=(i%w+.5-w/2)/h,y=(Math.floor(i/w)+.5-h/2)/h;
        const z=T.DataUtils.fromHalfFloat(a.hdr[i*4+3]);
        const receiver=Math.abs(z-10)<.02&&Math.abs(x+.21)<.078&&Math.abs(y)<.075;
        if(receiver)counts.near++;
        for(let j=i*4;j<i*4+4;j++)if(a.hdr[j]!==b.hdr[j])counts.hdrMismatch++;
        const channels=[0,1,2].map(k=>a.raw[i*4+k]-b.raw[i*4+k]);
        const delta=Math.max(...channels.map(Math.abs));
        if(Math.abs(x)<.11&&Math.abs(y)<.075){
          if(i%w===w/2&&Math.abs(y)<.035&&z>9.98){counts.slit++;if(delta)counts.slitChanged++;}
          continue;
        }
        if(delta&&(!receiver||Math.min(...channels)<0)){
          counts.stray++;
          if(counts.stray<=4)(counts.examples??=[]).push([x,y,z,delta].map(n=>n.toFixed(4)).join(','));
        }
        if(receiver&&delta>0){counts.changed++;counts.peak=Math.max(counts.peak,delta);}
      }
      return counts;
    }
    return [pair(640,360),pair(1280,720)];
  }),{control:process.env.DECK_CONTROL==='1'});
  console.log(rows);
  for(const row of rows){
    assert(row.changed>row.near*.06&&row.peak>=4,'No visible fitting contact');
    assert(row.peak<=24,'heavy dark rim');assert.equal(row.stray,0);assert.equal(row.hdrMismatch,0);assert.equal(row.gl,0);
    assert(row.slit>0);assert.equal(row.slitChanged,0,'narrow plank slit acquired a stippled line');
  }
});
