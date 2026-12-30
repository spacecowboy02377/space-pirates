// Isolated loopback page only. No synthetic packets, GL results or loss handlers.
export function install(optics) {
  if(location.origin!=='http://127.0.0.1:39463')return;
  localStorage.setItem('sc-muted','1'); localStorage.setItem('sc-quality','1');
  // Optional, separate optics control only. Slow software frames normally suppress
  // shutter and temporal hold. Pin the two sample deltas, not the host or timers.
  let stamp, steps=0;
  if(optics){
    const real=window.requestAnimationFrame.bind(window);let last;
    window.requestAnimationFrame=cb=>real(now=>{
      if(last!==now){last=now;if(steps){stamp+=1000/60;steps--;}else stamp=now;}
      cb(stamp);
    });
  }
  const proto=WebGL2RenderingContext.prototype, textures=new WeakMap(), programs=new WeakMap(), locations=new WeakMap();
  let unit=0, current, bindings=[], nextId=0, sample, gl, canvas, extension;
  function observe(key,fn) {
    const original=proto[key];
    proto[key]=function(...args){
      const result=original.apply(this,args);
      if(this.canvas.id==='sky')fn(this,args,result);
      return result;
    };
  }
  const texture=t=>textures.get(t);
  observe('createTexture',(_,a,t)=>{if(t)textures.set(t,{id:++nextId});});
  observe('activeTexture',(g,[slot])=>{unit=slot-g.TEXTURE0;});
  observe('bindTexture',(g,[type,t])=>{if(type===g.TEXTURE_2D)bindings[unit]=t;});
  for(const method of ['texStorage2D','texImage2D','texSubImage2D'])observe(method,(g,a)=>{
    if(a[0]!==g.TEXTURE_2D || (method!=='texStorage2D' && a[1]!==0))return;
    const meta=texture(bindings[unit]); if(!meta)return;
    const src=a.at(-1);
    if(method!=='texSubImage2D')Object.assign(meta,{format:a[2],w:a.length===6?src.width:a[3],h:a.length===6?src.height:a[4]});
    if(src instanceof HTMLImageElement)meta.src=new URL(src.src).pathname;
    else if(src instanceof HTMLCanvasElement)meta.src='canvas';
    else if(ArrayBuffer.isView(src))meta.src=src.constructor.name;
  });
  observe('useProgram',(_,a)=>{current=a[0];});
  observe('getUniformLocation',(_,[program,name],loc)=>{
    if(!loc)return;
    if(!programs.has(program))programs.set(program,Object.create(null));
    const uniforms=programs.get(program);uniforms[name]=0;locations.set(loc,{uniforms,name});
  });
  for(const method of ['uniform1i','uniform1f'])observe(method,(_,[loc,value])=>{
    const entry=locations.get(loc);if(entry)entry.uniforms[entry.name]=value;
  });
  function draw(g) {
    if(!sample)return;
    const u=programs.get(current);if(!u)return;
    const bound=name=>name in u?bindings[u[name]]:null;
    const map=texture(bound('map'));
    let category;
    if('puncture[0]' in u)category='sail';
    else if(map?.src==='/surface/metal.png' && 'normalMap' in u)category='hull';
    else if(map?.w===256 && map.h===256 && bound('map')===bound('bumpMap'))category='stone';
    else if(map?.w===192 && map.h===128 && bound('map')===bound('emissiveMap'))category='crystal';
    else if('priorClip' in u && 'zbuffer' in u)category='motion';
    else if('history' in u && 'velocity' in u)category='taa';
    else if('halo' in u && 'tex' in u)category='present';
    else if('tex' in u && 'px' in u)category='glow';
    if(!category)return;
    const {frame,refs}=sample;
    if(frame[category]){frame[category].draws++;return;}
    const screen=!g.getParameter(g.DRAW_FRAMEBUFFER_BINDING);
    const attachment=slot=>screen?null:g.getFramebufferAttachmentParameter(g.DRAW_FRAMEBUFFER,slot,g.FRAMEBUFFER_ATTACHMENT_OBJECT_NAME);
    const save=t=>{
      const meta=texture(t);if(!meta)return null;
      if(!refs.has(t))refs.set(t,{...meta});return refs.get(t);
    };
    const target=attachment(g.COLOR_ATTACHMENT0);
    const item=frame[category]={draws:1,screen,target:texture(target)?.id,depth:texture(attachment(g.DEPTH_ATTACHMENT))?.id};
    for(const slot of ['map','bumpMap','emissiveMap','normalMap','roughnessMap','envMap','current','velocity','zbuffer','history','tex','halo']){
      if(slot in u)item[slot]=save(bound(slot));
    }
    if(category==='taa'||category==='glow')item.out=save(target);
    if(category==='taa')Object.assign(item,{hold:u.hold,shutter:u.shutter});
  }
  for(const method of ['drawElements','drawArrays','drawElementsInstanced','drawArraysInstanced'])observe(method,draw);
  function stats(values) {
    let min=Infinity,max=-Infinity,nz=0;
    for(let i=0;i<values.length;i+=4){
      min=Math.min(min,values[i],values[i+1],values[i+2]);max=Math.max(max,values[i],values[i+1],values[i+2]);
      if(values[i]||values[i+1]||values[i+2])nz++;
    }
    return {range:max-min,nonzero:nz*4/values.length};
  }
  async function digest(data) {
    const hash=await crypto.subtle.digest('SHA-256',data);
    return Array.from(new Uint8Array(hash),n=>n.toString(16).padStart(2,'0')).join('');
  }
  function read(frame,refs) {
    const pending=[];
    const error=stage=>{const code=gl.getError();if(code)frame.errors.push({stage,code});};
    error('game');
    const rgb=new Uint8Array(canvas.width*canvas.height*4);
    gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,rgb);
    frame.rgb=stats(rgb);error('screen');
    // Bind both points to the temporary FBO: ANGLE can otherwise resolve its
    // multisampled default target into the reader. No draws, no changed images.
    const old=gl.getParameter(gl.READ_FRAMEBUFFER_BINDING),draw=gl.getParameter(gl.DRAW_FRAMEBUFFER_BINDING);
    const reader=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,reader);
    try {
      for(const [t,m] of refs){
        if(!m.w||!m.h||m.id===frame.taa?.zbuffer?.id)continue;
        const velocity=m.id===frame.taa?.velocity?.id;
        if(velocity&&!optics)continue;
        gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,t,0);
        const status=gl.checkFramebufferStatus(gl.FRAMEBUFFER);
        if(status!==gl.FRAMEBUFFER_COMPLETE){frame.errors.push({id:m.id,status});continue;}
        const floating=m.format===gl.RGBA16F||m.format===gl.RGBA32F;
        // Centred patches suffice for static-map identity. Read all of the reduced glow buffer.
        const patch=velocity?384:m.id===frame.glow?.out?.id?512:64;
        const w=Math.min(patch,m.w),h=Math.min(patch,m.h),pixels=floating?new Float32Array(w*h*4):new Uint8Array(w*h*4);
        gl.readPixels((m.w-w)>>1,(m.h-h)>>1,w,h,gl.RGBA,floating?gl.FLOAT:gl.UNSIGNED_BYTE,pixels);
        error('texture '+m.id);Object.assign(m,stats(pixels),{patch:[w,h]});
        if(velocity){
          m.coverage=0;m.motion=0;
          for(let i=0;i<pixels.length;i+=4)if(pixels[i+3]>.5){
            m.coverage++;if(pixels[i]||pixels[i+1])m.motion++;
          }
        }
        pending.push(digest(pixels).then(hash=>{m.sha256=hash;}));
      }
    } finally {
      gl.bindFramebuffer(gl.FRAMEBUFFER,draw);
      if(old!==draw)gl.bindFramebuffer(gl.READ_FRAMEBUFFER,old);
      gl.deleteFramebuffer(reader);error('reader teardown');
    }
    return Promise.all(pending);
  }
  const raf=()=>new Promise(requestAnimationFrame);
  const $=id=>document.getElementById(id);
  function hud() {
    const count=id=>{const c=$(id),p=c.getContext('2d').getImageData(0,0,c.width,c.height).data;let n=0;for(let i=3;i<p.length;i+=4)if(p[i])n++;return n;};
    return {game:!$('game').hidden,hud:!$('hud').hidden,visible:!!$('ownCode').getClientRects().length,
      code:$('ownCode').textContent,ship:$('ownName').textContent,berth:$('berth').textContent,target:$('target').textContent,
      distance:$('dist').textContent,speeds:$('speeds').textContent,readiness:$('readiness').textContent,
      radar:count('radar'),scope:count('scope'),muted:localStorage.getItem('sc-muted')==='1',calls:+canvas.dataset.calls};
  }
  const events=[];
  window.RR={
    attach(){
      canvas=$('sky');gl=canvas.getContext('webgl2');extension=gl.getExtension('WEBGL_lose_context');
      if(!extension)throw Error('WEBGL_lose_context unavailable');
      for(const type of ['webglcontextlost','webglcontextrestored'])canvas.addEventListener(type,e=>{
        events.push({type,trusted:e.isTrusted,prevented:e.defaultPrevented,lost:gl.isContextLost(),ms:Math.round(performance.now())});
      });
      return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);
    },
    events,lose(){extension.loseContext();},restore(){extension.restoreContext();},
    during(){return {isLost:gl.isContextLost(),hud:hud()};},
    async capture(){
      const frames=[],jobs=[];let pixels;
      await raf();
      if(optics)steps=2;
      for(let i=0;i<2;i++){
        const frame={errors:[]},refs=new Map();sample={frame,refs};
        await raf();sample=null;frame.lost=gl.isContextLost();
        jobs.push(read(frame,refs));frames.push(frame);
        if(i===1)pixels=canvas.toDataURL('image/png');
      }
      const state=hud();await Promise.all(jobs);return {frames,hud:state,pixels};
    }
  };
}
