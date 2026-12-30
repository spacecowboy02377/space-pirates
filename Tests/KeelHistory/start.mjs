// Browser-only setup. One advancing Ocean, with all readbacks outside timing.
export async function setup({level=1,width=1280,height=720}={}){
  const {Ocean,Test,T,Readout}=window.lib;
  const $=x=>document.getElementById(x),ok=(v,why)=>{if(!v)throw Error(why);};
  $('game').hidden=false;$('menu').hidden=true;
  for(const id of ['scope','radar'])$(id).getContext('2d',{willReadFrequently:true});
  const hud=new Readout(),o=new Ocean($('sky'),$('scope'),level),{r,camera,scene}=o,p=o.post,b=new Test(r);
  const gl=r.getContext(),w=o.canvas.width,h=o.canvas.height;
  const trim={x:0,y:0};const dbg=gl.getExtension('WEBGL_debug_renderer_info');
  const adapter=gl.getParameter(dbg?dbg.UNMASKED_RENDERER_WEBGL:gl.RENDERER);
  ok(adapter.includes('3080')&&T.REVISION==='174'&&p.hdr&&w===width&&h===height,'verify platform '+adapter);
  await o.prepare(()=>{});await document.fonts.ready;
  const check=()=>ok(!gl.isContextLost()&&gl.getError()===0,'WebGL failure');
  const px=()=>{const arr=new Uint8Array(w*h*4);gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,arr);return arr;};
  const fp=t=>{const arr=new Uint16Array(t.width*t.height*4);r.readRenderTargetPixels(t,0,0,t.width,t.height,arr);return arr;};
  const png=arr=>{const el=document.createElement('canvas');el.width=w;el.height=h;const ctx=el.getContext('2d'),img=ctx.createImageData(w,h);for(let y=0;y<h;y++)img.data.set(arr.subarray(y*w*4,(y+1)*w*4),(h-y-1)*w*4);ctx.putImageData(img,0,0);return el.toDataURL().split(',')[1];};
  const mismatch=(a,b)=>{let n=0;for(let i=0;i<a.length;i++)if(a[i]!==b[i])n++;return n;};
  function reset(level,az,el,zoom){
    o.reset();hud.reset();o.quality(level);b.size(w,h,level);
    o.az=az;o.el=el;o.zoom=zoom;
    window.lab.seed=407;window.lab.time=0;
  }
  function push(frame,packet,dt=1/60,tracking=false){
    const saved=Math.random;const lab=window.lab;
    try{
      lab.time+=dt*1000;performance.now=()=>10000+lab.time;
      Math.random=()=>((lab.seed=lab.seed*16807%2147483647)/2147483647);
      if(packet){
        const me=packet.world.people.find(x=>x.id===packet.id),s=packet.world.ships.find(x=>x.id===me.ship);
        o.snapshot(packet,s,me);hud.paint(packet,s,me,'',0,trim);
      }
      const before=p.previous.clone(),proj=camera.projectionMatrix.clone();
      o.draw(dt,tracking,trim);
      return {frame,before,proj,dt,step:p.step,hold:p.level?p.taa.uniforms.hold.value:0,shutter:p.level?p.taa.uniforms.shutter.value:0};
    }finally{delete performance.now;Math.random=saved;}
  }
  function hudSnap(){return {html:$('hud').innerHTML,scope:o.ctx.getImageData(0,0,w,h).data,radar:$('radar').getContext('2d').getImageData(0,0,370,370).data};}
  function compareHud(first){
    const now=performance.now;performance.now=()=>10000+window.lab.time;
    try{hud.paint(o.packet,o.home,o.hand,'',0,trim);o.scopePaint(o.packet.world,o.s,o.hand,trim,o.fleet.get(o.s.id).root);}finally{delete performance.now;}
    const second=hudSnap();return {html:first.html!==second.html,scope:mismatch(first.scope,second.scope),radar:mismatch(first.radar,second.radar),labels:[first.scope.some(z=>z!==0),first.radar.some(z=>z!==0)]};
  }
  window.lab={o,r,p,b,gl,w,h,hud,trim,camera,scene,px,png,fp,check,ok,mismatch,reset,push,hudSnap,compareHud};
  check();return {adapter,w,h,three:T.REVISION,webgl:gl.getParameter(gl.VERSION),timer:!!gl.getExtension('EXT_disjoint_timer_query_webgl2'),hdr:p.hdr};
}
