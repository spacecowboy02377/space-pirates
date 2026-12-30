// Called in the local page. Everything used for scoring is read *after* Ocean.draw.
// The separate ID target uses the exact last jitter, against the game's actual depth buffer.
export async function shoot({name,arm,level,action}){
 const {stage:o,packets,hud,Trial,Ocean,T,marker,$}=window.lab,{r,camera,post}=o;
 const guard=(ok,msg)=>{if(!ok)throw Error(name+' '+msg);};
 const packet=structuredClone(action||packets[name]),w=packet.world,h=w.people.find(p=>p.id===packet.id),home=w.ships.find(s=>s.id===h.ship);
 const trim={x:0,y:0},rand=Math.random;let seed=1957,clock=0;
 const gl=r.getContext(),draw=r.render,projection=new T.Matrix4();
 const fills=[],rect=o.ctx.fillRect;
 o.ctx.fillRect=function(...args){if(['#62fff4','#ffce81'].includes(this.fillStyle))fills.push([this.fillStyle,...args]);return rect.call(this,...args);};
 try{
  o.reset();hud.reset();Object.setPrototypeOf(o,(arm==='after'?Trial:Ocean).prototype);
  o.quality(level);guard(post.level===level,'wrong quality');
  Math.random=()=>((seed=seed*16807%2147483647)/2147483647);performance.now=()=>clock;
  r.render=function(scene,cam){if(scene===o.scene)projection.copy(cam.projectionMatrix);return draw.call(this,scene,cam);};
  hud.paint({...packet,online:true,host:h.id===1,channels:23},home,h,'Silent',0,trim);
  o.snapshot(packet,home,h);
  for(let i=0;i<8;i++){clock=i*1000/60;fills.length=0;o.draw(1/60,false,trim);}
 }finally{o.ctx.fillRect=rect;r.render=draw;Math.random=rand;delete performance.now;}
 const width=o.canvas.width,height=o.canvas.height;
 guard(width===innerWidth&&height===innerHeight,'pixel ratio');
 const rgb=new Uint8Array(width*height*4);gl.readPixels(0,0,width,height,gl.RGBA,gl.UNSIGNED_BYTE,rgb);
 const scene={calls:r.info.render.calls,triangles:r.info.render.triangles,history:post.step,world:camera.matrixWorld.elements.slice(),projection:projection.elements.slice(),
  hud:$('hud').innerText,fills,scope:o.scope.toDataURL(),hands:[],wearableTriangles:0,bodyTriangles:0,posted:[],effects:[]};
 const overlays=[...document.querySelectorAll('#hud > :not([hidden])')].map(e=>e.getBoundingClientRect()).filter(x=>x.width&&x.height);
 const overlay=o.ctx.getImageData(0,0,width,height).data;
 const occluded=(x,y)=>overlay[((height-1-y)*width+x)*4+3]!==0||overlays.some(r=>x>=r.left&&x<r.right&&height-y>r.top&&height-1-y<r.bottom);
 const ids=new T.Scene();ids.background=new T.Color(0);
 const samples=[],jitter=camera.clone();jitter.projectionMatrix.copy(projection);
 jitter.projectionMatrixInverse.copy(projection).invert();jitter.updateMatrixWorld();
 const pass=new T.ShaderMaterial({uniforms:{depth:{value:post.color?.depthTexture},who:{value:0}},
  vertexShader:`varying float swatch; void main(){swatch=floor(uv.x*32.0)+1.0;
    gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
  fragmentShader:`varying float swatch; uniform sampler2D depth; uniform float who;
    void main(){float plane=texelFetch(depth,ivec2(gl_FragCoord.xy),0).r;
    if(abs(plane-gl_FragCoord.z)>0.00000024)discard;
    gl_FragColor=vec4(who,swatch,255.,255.)/255.;}`});
 for(const [id,actor] of o.people){
  const p=w.people.find(t=>t.id===id), badge=actor.getObjectByName('Livery');
  guard(badge&&badge.visible&&badge.parent===actor,'badge detached');
  scene.wearableTriangles+=badge.geometry.index.count/3;
  actor.traverseVisible(m=>{if(m.isMesh&&m!==badge)scene.bodyTriangles+=m.geometry.index.count/3;});
  const weapon=[marker(actor,p.rank,false).toArray()];if(p.rank)weapon.push(marker(actor,p.rank,true).toArray());
  const rig=actor.getObjectByName('PoseRig');
  scene.hands.push([id,actor.matrixWorld.elements.slice(),badge.matrixWorld.elements.slice(),weapon,!!rig?.visible]);
  const who=samples.push({id,own:id===h.id,friend:p.ship===h.ship,rank:p.rank,tagged:packet.ui.foe===p.id,sites:0,blue:0,red:0,trim:0,jack:0,field:0});
  if(level){
   const m=new T.Mesh(badge.geometry,pass);m.matrixAutoUpdate=false;m.matrix.copy(badge.matrixWorld);
   m.onBeforeRender=()=>{pass.uniforms.who.value=who;pass.uniformsNeedUpdate=true;};ids.add(m);
  }
 }
 const trails=o.fencing.trails?.mesh;
 if(trails?.visible){
  scene.effects=Array.from(trails.geometry.attributes.position.array.slice(0,trails.geometry.drawRange.count*3));
  scene.posted=o.fencing.live.map(s=>[s.from.p.id,s.to.p.id,s.gun,s.frame,s.age]);
 }
 if(action)guard(scene.posted.length===2&&scene.effects.length,'real trails not active');
 const pixels=[];
 if(level&&samples.length){
  const buf=new Uint8Array(width*height*4),target=new T.WebGLRenderTarget(width,height);
  try{
   // Hash the complete 24-bit scene depth after the live render, not only the badges.
   const surface=new T.PlaneGeometry(2,2),pack=new T.ShaderMaterial({depthTest:false,depthWrite:false,
    uniforms:{z:{value:post.color.depthTexture}},vertexShader:`void main(){gl_Position=vec4(position,1.0);}`,
    fragmentShader:`uniform highp sampler2D z; void main(){
     uint d=uint(round(texelFetch(z,ivec2(gl_FragCoord.xy),0).r*16777215.0));
     gl_FragColor=vec4(float(d&255u),float((d>>8)&255u),float((d>>16)&255u),255.)/255.;}`});
   const quad=new T.Mesh(surface,pack);quad.frustumCulled=false;
   r.setRenderTarget(target);r.render(quad,jitter);r.readRenderTargetPixels(target,0,0,width,height,buf);
   guard(buf.some((v,i)=>i%4===0&&v!==buf[0]),'empty depth');
   const depth=crypto.subtle.digest('SHA-256',buf);
   surface.dispose();pack.dispose();
   r.render(ids,jitter);r.readRenderTargetPixels(target,0,0,width,height,buf);
   scene.depth=Array.from(new Uint8Array(await depth),n=>n.toString(16).padStart(2,'0')).join('');
  }finally{r.setRenderTarget(null);target.dispose();}
  for(let i=0;i<buf.length;i+=4){
   if(!buf[i])continue;
   const x=(i/4)%width,y=Math.floor(i/4/width),hand=samples[buf[i]-1],swatch=buf[i+1]-1;
   if(occluded(x,y))continue;
   guard(hand&&swatch>=0&&swatch<32,'ID shader mismatch');
   const red=rgb[i],green=rgb[i+1],blue=rgb[i+2];
   if(swatch===0||swatch===8||swatch===9){
    const stats=(hand[swatch?'braidRGB':'groundRGB']??=[0,0,0,0]);
    stats[0]+=red;stats[1]+=green;stats[2]+=blue;stats[3]++;
   }
   if(swatch>0&&swatch<16){hand.trim++;continue;}
   if(!swatch)hand.field++;else hand.jack++;
   hand.sites++;
   // A margin, not simply a red majority in a warm, red-lit scene.
   if(blue-red>=48&&blue>=green)hand.blue++;
   if(red-blue>=48&&red-green>=48)hand.red++;
   pixels.push([x,height-1-y,hand.id,swatch,red,green,blue]);
  }
 }
 pass.dispose();guard(!gl.isContextLost()&&gl.getError()===gl.NO_ERROR,'WebGL fault');
 // Keep raw framebuffer bytes in the page just long enough to compare / bound the changed area.
 let changed=0,maxDelta=0,outside=0,bounds=[width,height,0,0];
 if(arm==='before')window.lab.rgb=rgb;
 else{
  const ref=window.lab.rgb;
  const near=new Uint8Array(width*height);
  for(const [x,y] of pixels)near[(height-1-y)*width+x]=1;
  for(let i=0;i<rgb.length;i+=4){
   const diff=Math.max(Math.abs(rgb[i]-ref[i]),Math.abs(rgb[i+1]-ref[i+1]),Math.abs(rgb[i+2]-ref[i+2]));
   maxDelta=Math.max(diff,maxDelta);if(diff<24)continue;
   changed++;
   const x=(i/4)%width,y=height-1-Math.floor(i/4/width);
   bounds=[Math.min(x,bounds[0]),Math.min(y,bounds[1]),Math.max(x,bounds[2]),Math.max(y,bounds[3])];
   if(level){let found=false;for(let dy=-3;dy<=3&&!found;dy++)for(let dx=-3;dx<=3;dx++)if(near[i/4+dy*width+dx]){found=true;break;}
    if(!found&&!occluded(x,height-1-y))outside++;}
  }
 }
 return {scene,samples,pixels,changed,maxDelta,outside,bounds:changed?bounds:null};
}
