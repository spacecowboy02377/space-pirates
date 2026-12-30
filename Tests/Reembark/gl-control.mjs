// Chrome native-object control. One tiny blank offline tab, no game or renderer library.
// Link identical trivial shaders, explicitly delete every GL handle, and inspect Blink
// retainers after GC. Compare the same tab without and with KHR_parallel_shader_compile.
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {mkdirSync,rmSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {census} from './heap.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url));
const {chromium}=createRequire(join(root,'Playtest/package.json'))('playwright-core');
const label=process.argv[2];assert(/^[\w-]+$/.test(label??''));
const out=join(root,'Evidence/Reembark',label),tmp=join(out,'tmp');
mkdirSync(join(root,'Evidence/Reembark'),{recursive:true});mkdirSync(out);mkdirSync(tmp);
for(const key of ['TMP','TMPDIR','TEMP'])process.env[key]=tmp;
const result={runs:[],errors:[]};let browser;
try{
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--enable-webgl','--ignore-gpu-blocklist','--mute-audio','--disable-audio-input','--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND','--no-proxy-server']});
  result.browser=browser.version();
  const context=await browser.newContext({viewport:{width:320,height:200},offline:true,permissions:[],serviceWorkers:'block'});
  const page=await context.newPage(),cdp=await context.newCDPSession(page);
  page.on('pageerror',err=>result.errors.push(String(err)));
  for(const parallel of [false,true]){
    if(parallel)await page.reload();
    const capabilities=await page.evaluate(parallel=>{
      const canvas=document.createElement('canvas');canvas.width=canvas.height=8;document.body.append(canvas);
      const gl=canvas.getContext('webgl2');if(!gl)throw Error('WebGL2 unavailable');
      const ext=parallel?gl.getExtension('KHR_parallel_shader_compile'):null;
      const driver=gl.getExtension('WEBGL_debug_renderer_info');
      function shader(kind,source){const s=gl.createShader(kind);gl.shaderSource(s,source);gl.compileShader(s);return s;}
      const vs=shader(gl.VERTEX_SHADER,'#version 300 es\nvoid main(){gl_Position=vec4(0.,0.,0.,1.);}');
      const fs=shader(gl.FRAGMENT_SHADER,'#version 300 es\nprecision highp float;out vec4 c;void main(){c=vec4(1.);}');
      window.batch=count=>{
        let live=0;
        for(let i=0;i<count;i++){
          const p=gl.createProgram();gl.attachShader(p,vs);gl.attachShader(p,fs);gl.linkProgram(p);
          if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw Error('Not linked');
          gl.useProgram(p);gl.useProgram(null);gl.deleteProgram(p);if(gl.isProgram(p))live++;
        }
        gl.finish();return {live,error:gl.getError()};
      };
      return {enabled:!!ext,driver:driver?gl.getParameter(driver.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER)};
    },parallel);
    assert.equal(capabilities.enabled,parallel);
    const row={parallel,...capabilities,windows:[]};result.runs.push(row);let total=0;
    for(const target of [16,64,128,192,320,512]){
      const test=await page.evaluate(n=>window.batch(n),target-total);total=target;
      assert.equal(test.error,0);assert.equal(test.live,0);
      await cdp.send('HeapProfiler.collectGarbage');await cdp.send('HeapProfiler.collectGarbage');
      const observation=await census(cdp);
      const wrappers=observation.classes['native:WebGLProgram']??{n:0,bytes:0};
      row.windows.push({total,...test,wrappers,parents:observation.parents});console.log(parallel,total,wrappers,observation.parents);
    }
  }
  assert.deepEqual(result.errors,[]);result.complete=true;
}finally{
  await browser?.close();result.closed=!browser?.isConnected();rmSync(tmp,{recursive:true,force:true,maxRetries:3});
  writeFileSync(join(out,'result.json'),JSON.stringify(result,null,2)+'\n');
}
