// Execute earthshine's actual injected GLSL in an offline, 1-pixel SwiftShader target.
// Report texture sample coordinates as well as radiance. No scene capture or benchmark.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import {earthshine,orient} from '../../Playtest/src/earthshine.js';
import {poseGlobes} from '../../Playtest/src/globe-pose.js';

const vertex=`#version 300 es
void main(){gl_Position=vec4(0.,0.,0.,1.);gl_PointSize=1.;}`;
const prefix=`#version 300 es
precision highp float;
precision highp sampler2D;
layout(location=0) out vec4 taps;
layout(location=1) out vec4 light;
vec4 sampleMap(sampler2D source,vec2 uv,float level){
 vec4 texel=textureLod(source,uv,level);
 if(texel.r<.5)taps.xy=uv;else taps.zw=uv;
 return texel;
}
#define textureLod sampleMap
`;
const body=`uniform mat4 viewMatrix;
uniform vec3 cameraPosition,vViewPosition,normal;
struct Surface {float roughness;vec3 specularColor;float specularF90;vec3 diffuseColor;};
vec3 EnvironmentBRDF(vec3 n,vec3 v,vec3 c,float f,float r){return vec3(1.);}
void main(){
 taps=vec4(-1.); vec3 outgoingLight=vec3(0.);
 Surface material=Surface(.08,vec3(1.),1.,vec3(0.));
 #include <opaque_fragment>
}`;

function execute({vertex,fragment,inputs}){
 const gl=document.createElement('canvas').getContext('webgl2',{antialias:false});
 const renderer=gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);
 if(!/SwiftShader/i.test(renderer)||!gl.getExtension('EXT_color_buffer_float'))throw Error('Needs CPU SwiftShader with float targets: '+renderer);
 const program=gl.createProgram();
 for(const [type,source] of [[gl.VERTEX_SHADER,vertex],[gl.FRAGMENT_SHADER,fragment]]){
  const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);
  if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));
  gl.attachShader(program,s);
 }
 gl.linkProgram(program);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
 gl.useProgram(program);gl.viewport(0,0,1,1);
 const loc=name=>gl.getUniformLocation(program,name),buffers=[gl.COLOR_ATTACHMENT0,gl.COLOR_ATTACHMENT1];
 gl.bindFramebuffer(gl.FRAMEBUFFER,gl.createFramebuffer());
 for(const [i,attachment] of buffers.entries()){
  gl.activeTexture(gl.TEXTURE0+i);
  gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA32F,1,1);
  gl.framebufferTexture2D(gl.FRAMEBUFFER,attachment,gl.TEXTURE_2D,gl.getParameter(gl.TEXTURE_BINDING_2D),0);
  gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());
  gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,1,1);
  gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array([255*i,255,255,255]));
  gl.uniform1i(loc(i?'terraWeather':'terraDay'),i);
 }
 gl.drawBuffers(buffers);
 if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)throw Error('Framebuffer incomplete');
 const samples=inputs.map(row=>{
  for(const [name,x] of Object.entries(row)){
   if(typeof x==='number')gl.uniform1f(loc(name),x);
   else if(x.length===3)gl.uniform3fv(loc(name),x);
   else if(x.length===9)gl.uniformMatrix3fv(loc(name),false,x);
   else gl.uniformMatrix4fv(loc(name),false,x);
  }
  gl.drawArrays(gl.POINTS,0,1);
  const result=buffers.flatMap(b=>{const a=new Float32Array(4);gl.readBuffer(b);gl.readPixels(0,0,1,1,gl.RGBA,gl.FLOAT,a);return [...a];});
  if(gl.getError()!==gl.NO_ERROR)throw Error('GL evaluation failed');
  return result;
 });
 return {renderer,samples};
}

// Also check for collisions with the actual Three standard shader and its defines.
function standard(fragment){
 const T=window.THREE,canvas=document.createElement('canvas');canvas.width=canvas.height=1;
 const gl=canvas.getContext('webgl2');
 if(!/SwiftShader/i.test(gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL)))throw Error('CPU only');
 const renderer=new T.WebGLRenderer({canvas,context:gl}),scene=new T.Scene(),cam=new T.PerspectiveCamera();
 renderer.debug.onShaderError=(g,p,v,f)=>{throw Error(g.getProgramInfoLog(p)+g.getShaderInfoLog(v)+g.getShaderInfoLog(f));};
 const material=new T.MeshStandardMaterial();
 material.onBeforeCompile=s=>{
  s.fragmentShader=fragment;
  Object.assign(s.uniforms,{terraAxis:{value:new T.Matrix3()},weatherAxis:{value:new T.Matrix3()},
   terraDay:{value:null},terraWeather:{value:null},lightAxis:{value:new T.Vector3(0,1,0)},reflectionPower:{value:1}});
 };
 scene.add(new T.Mesh(new T.PlaneGeometry(),material),new T.DirectionalLight());cam.position.z=1;
 renderer.render(scene,cam);
 if(gl.getError()!==gl.NO_ERROR||!renderer.info.render.calls)throw Error('standard material failed');
 renderer.dispose();return T.REVISION;
}

export async function reflection(){
 const mat=new T.MeshStandardMaterial(),shader={uniforms:{},fragmentShader:body};
 earthshine(mat,{Earth:new T.Texture(),Clouds:new T.Texture()});mat.onBeforeCompile(shader);
 const fragment=prefix+shader.fragmentShader.replace('#include <opaque_fragment>','light=vec4(outgoingLight,1.);');
 const v=(x,y,z)=>new T.Vector3(x,y,z),system={earth:new T.Object3D(),clouds:new T.Object3D(),moon:new T.Object3D()};
 const inputs=[],expected=[];
 for(const [frame,p] of [[0,v(0,1250,0)],[2331,v(0,0,1060)],[4840,v(980,-610,780)],[108000,v(-1590,0,0)]]){
  poseGlobes(system,frame);
  const up=p.clone().normalize(),east=v(.52,-.21,.3).cross(up).normalize();
  const camera=new T.PerspectiveCamera();camera.position.copy(p).addScaledVector(up,39.9).addScaledVector(east,62.3);
  camera.up.copy(up);camera.lookAt(p);camera.updateMatrixWorld();
  const inverse=camera.quaternion.clone().invert(),view=camera.position.clone().sub(p),incident=view.clone().normalize().negate();
  for(const [impact,quality=1,inside=false] of [[0],[.95*965],[.999*965],[969],[974],[-1],[0,0],[0,2,true]]){
   orient(system.earth,system.clouds,quality,inside);
   const ratio=impact/p.length(),ray=impact<0?up:up.clone().multiplyScalar(-Math.sqrt(1-ratio*ratio)).addScaledVector(east,ratio);
   const n=incident.clone().sub(ray).normalize().applyQuaternion(inverse);
   const u=shader.uniforms;
   inputs.push({viewMatrix:camera.matrixWorldInverse.toArray(),cameraPosition:camera.position.toArray(),
    vViewPosition:view.clone().applyQuaternion(inverse).toArray(),normal:n.toArray(),terraAxis:u.terraAxis.value.toArray(),
    weatherAxis:u.weatherAxis.value.toArray(),lightAxis:u.lightAxis.value.toArray(),reflectionPower:u.reflectionPower.value});
   expected.push([965,973].map((r,i)=>{
    if(!quality||inside||impact<0||impact>=r)return null;
    // Independent triangle geometry: angle at centre between surface and first hit.
    const angle=Math.asin(impact/r)-Math.asin(impact/p.length());
    return up.clone().multiplyScalar(Math.cos(angle)).addScaledVector(east,Math.sin(angle))
     .applyQuaternion((i?system.clouds:system.earth).quaternion.clone().invert());
   }));
  }
 }
 const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--disable-component-update']});
 let result;
 try{
  const page=await browser.newPage({offline:true});result=await page.evaluate(execute,{vertex,fragment,inputs});
  const cjs=readFileSync(new URL('../../Playtest/node_modules/three/build/three.cjs',import.meta.url),'utf8');
  await page.addScriptTag({content:`(function(exports){${cjs}\n})(window.THREE={});`});
  const stock={uniforms:{},fragmentShader:T.ShaderLib.standard.fragmentShader};mat.onBeforeCompile(stock);
  result.standardRevision=await page.evaluate(standard,stock.fragmentShader);
  assert.equal(result.standardRevision,T.REVISION);
 }
 finally{await browser.close();}
 const worst=[0,0];let cloudOnly=0;
 for(const [j,row] of result.samples.entries()){
  assert.ok(row.every(Number.isFinite)&&row[7]===1,'missing shader output');
  for(const [i,hit] of expected[j].entries()){
   const uv=row.slice(i*2,i*2+2);
   if(!hit){assert.deepEqual(uv,[-1,-1]);continue;}
   assert.ok(uv.every(x=>x>=0&&x<=1),'missing layer '+i+' for ray '+j);
   const a=2*Math.PI*uv[0],b=Math.PI*(uv[1]-.5);
   const sampled=v(-Math.cos(a)*Math.cos(b),Math.sin(b),Math.sin(a)*Math.cos(b));
   const error=hit.angleTo(sampled)*180/Math.PI;
   assert.ok(error<.001,`ray ${j} layer ${i} sampled ${error} degrees away`);
   worst[i]=Math.max(worst[i],error);
  }
  if(!expected[j][0]&&expected[j][1])cloudOnly++;
  assert.equal(row[5]>0,!!expected[j][1],'radiance mismatch at ray '+j);
 }
 return {renderer:result.renderer,standardRevision:result.standardRevision,rays:inputs.length,cloudOnly,groundMaxDeg:worst[0],cloudMaxDeg:worst[1]};
}
