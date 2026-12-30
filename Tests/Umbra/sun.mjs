// Linear, untonemapped receiver. This exercises the live Three shader, not a CPU port of it.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
const play=fileURLToPath(new URL('../../Playtest/',import.meta.url));
const require=createRequire(join(play,'package.json'));
const {chromium}=require('playwright-core');
const built=await require('esbuild').build({absWorkingDir:play,bundle:true,write:false,platform:'browser',target:'chrome110',minify:true,
  stdin:{resolveDir:play,contents:`import * as T from 'three';import {lit} from './src/assets.js';import {sunward} from './src/firmament.js';window.k={T,lit,sunward};`}});
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
  args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-background-networking']});
try {
  const page=await browser.newPage(),errors=[];
  await page.route('**/*',r=>r.abort());
  page.on('pageerror',e=>errors.push(String(e)));
  page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,1600));});
  await page.addScriptTag({content:built.outputFiles[0].text});
  const result=await page.evaluate(()=>{
    const {T,lit,sunward:S}=window.k,N=501,R=965,stats=[];
    const renderer=new T.WebGLRenderer({antialias:false}),gl=renderer.getContext();
    const ext=gl.getExtension('WEBGL_debug_renderer_info');
    const device=ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER);
    if(!gl.getExtension('EXT_color_buffer_float'))throw Error('Float radiance target unavailable');
    const rt=new T.WebGLRenderTarget(N,1,{type:T.FloatType}),scene=new T.Scene();
    const cam=new T.OrthographicCamera(-10,10,1,-1,.1,100);
    const active=lit(0xffe6cc,.09),plain=active.clone(),surface=new T.Mesh(new T.PlaneGeometry(22,3),active);
    const key=new T.DirectionalLight(0xfff0dc,3.1),rim=new T.DirectionalLight(0xadcaff,1.37),lamp=new T.PointLight(0x33ccff,1.7);
    key.position.copy(S);rim.position.set(-28,29,15);
    scene.add(surface,key,rim,new T.AmbientLight(0x6e90fe,.42),lamp);
    renderer.setRenderTarget(rt);
    function read(material,centre,amount){
      key.intensity=amount;surface.material=material;
      surface.position.copy(centre);cam.position.copy(centre).addScaledVector(S,12);
      lamp.position.copy(centre).addScaledVector(S,3);
      renderer.render(scene,cam);
      const pixels=new Float32Array(N*4);renderer.readRenderTargetPixels(rt,0,0,N,1,pixels);
      return pixels;
    }
    for(const radius of [1060,1250,1590])for(const roll of [0,.61,1.57,2.7,4.14]){
      cam.position.copy(S);cam.lookAt(0,0,0);cam.rotateZ(roll);surface.quaternion.copy(cam.quaternion);
      const right=new T.Vector3(1,0,0).applyQuaternion(cam.quaternion);
      const behind=Math.sqrt(radius**2-R**2),far=right.clone().multiplyScalar(R).addScaledVector(S,-behind);
      const front=right.clone().multiplyScalar(R).addScaledVector(S,behind);
      // Plain clone = reference renderer without the material hook. Test active and reference at identical poses.
      const sunlit=read(plain,far,3.1),unlit=read(plain,far,0),night=read(active,far,3.1),artificial=read(active,far,0);
      const near=read(plain,front,3.1),day=read(active,front,3.1);
      let err=0,dayErr=0,fillErr=0,transitions=0,prev=-1,reversed=0,minKey=Infinity,mid=0,dark=0,light=0;
      for(let i=0;i<N;i++){
        const rho=R+20*((i+.5)/N-.5);
        // Earth angular radius and separation seen by this receiver; circular segment of a .533 degree sun.
        const x=(Math.atan2(rho,behind)-Math.asin(R/Math.hypot(rho,behind)))/(.533*Math.PI/360);
        const ref=x<=-1?0:x>=1?1:.5+(Math.asin(x)+x*Math.sqrt(1-x*x))/Math.PI;
        for(let ch=0;ch<3;ch++){
          const j=i*4+ch,delta=sunlit[j]-unlit[j],v=(night[j]-unlit[j])/delta;
          if(!Number.isFinite(v))throw Error(`Non-finite radiance at ${radius}/${roll}/${i}`);
          minKey=Math.min(minKey,delta);err=Math.max(err,Math.abs(v-ref));
          dayErr=Math.max(dayErr,Math.abs(near[j]-day[j]));fillErr=Math.max(fillErr,Math.abs(artificial[j]-unlit[j]));
          if(ch===0){
            if(v>.001&&v<.999)transitions++;if(v<prev-.0002)reversed++;prev=v;
            if(!i)dark=v;if(i===(N-1)/2)mid=v;if(i===N-1)light=v;
          }
        }
      }
      stats.push({radius,roll,err,dayErr,fillErr,transitions,reversed,minKey,mid,dark,light});
    }
    const code=gl.getError();rt.dispose();plain.dispose();surface.geometry.dispose();renderer.dispose();
    return {device,code,stats,N};
  });
  assert.deepEqual(errors,[]);assert.equal(result.code,0);
  const {stats,device,N}=result,max=k=>Math.max(...stats.map(s=>s[k])),min=k=>Math.min(...stats.map(s=>s[k]));
  console.log(`${device}\n${stats.length} cuts x ${N} pixels RGB; largest visibility error ${max('err')}, day ${max('dayErr')}, non-sun ${max('fillErr')}`);
  for(const s of stats.filter(s=>s.roll===0))console.log(`orbit ${s.radius}: inside ${s.dark.toFixed(6)} centre ${s.mid.toFixed(6)} outside ${s.light.toFixed(6)}, blended pixels ${s.transitions}`);
  assert.ok(min('minKey')>.1,'reference key visible');assert.ok(max('dayErr')<.0001,'day changed');assert.ok(max('fillErr')<.0001,'artificial lights changed');
  assert.ok(max('err')<.003,'Earth fails to occult the solar key');assert.equal(max('reversed'),0);
  assert.ok(min('transitions')>80,'hard edge');console.log('PASS linear visibility, night, day, limb and fill on three orbital shells');
} finally {await browser.close();}
