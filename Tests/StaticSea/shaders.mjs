// Run the live dome and haze GLSL on a single offscreen float pixel. The only dome instrumentation
// is the texture lookup recorder. No player, page navigation, network resources, GPU or screenshot.
import assert from 'node:assert/strict';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import {reflection} from '../GlobeFit/reflection.mjs';
import {v,point} from '../../Playtest/src/assets.js';
import {angle} from './sky.mjs';

function sample({dome,haze}){
  const gl=document.createElement('canvas').getContext('webgl2',{antialias:false});
  const name=gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);
  if(!/SwiftShader/i.test(name)||!gl.getExtension('EXT_color_buffer_float'))throw Error('CPU float target required: '+name);
  gl.bindFramebuffer(gl.FRAMEBUFFER,gl.createFramebuffer());
  gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA32F,1,1);
  gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,gl.getParameter(gl.TEXTURE_BINDING_2D),0);
  gl.bindTexture(gl.TEXTURE_2D,null);gl.viewport(0,0,1,1);
  if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)throw Error('incomplete target');
  function evaluate({vs,fs,rows},sky){
    const p=gl.createProgram();
    function attach(type,src){
      const s=gl.createShader(type);gl.shaderSource(s,src);gl.compileShader(s);
      if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));
      gl.attachShader(p,s);
    }
    attach(gl.VERTEX_SHADER,`#version 300 es
      precision highp float;uniform vec3 position,normal,cameraPosition;
      uniform mat4 modelMatrix,viewMatrix,projectionMatrix;
      #define varying out
      #define main liveMain
      ${vs}
      #undef main
      void main(){liveMain();gl_PointSize=1.;}`);
    attach(gl.FRAGMENT_SHADER,`#version 300 es
      precision highp float;layout(location=0) out vec4 outputColor;
      #define varying in
      #define gl_FragColor outputColor
      vec2 tap=vec2(-1.);
      vec4 lookup(sampler2D image,vec2 uv){tap=uv;return vec4(1.);}
      #define texture2D lookup
      #define main liveMain
      ${fs.replace(/^\s*#include\s*<(?:tonemapping|colorspace)_fragment>\s*$/gm,'')}
      #undef main
      void main(){liveMain();${sky?'outputColor=vec4(tap,0.,1.);':''}}`);
    gl.linkProgram(p);if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(p));
    gl.useProgram(p);
    return rows.map(row=>{
      for(const [key,a] of Object.entries(row)){
        const loc=gl.getUniformLocation(p,key);
        if(a.length===3)gl.uniform3fv(loc,a);
        else if(a.length===9)gl.uniformMatrix3fv(loc,false,a);
        else gl.uniformMatrix4fv(loc,false,a);
      }
      const x=new Float32Array(4);gl.clearBufferfv(gl.COLOR,0,x);gl.drawArrays(gl.POINTS,0,1);
      gl.readPixels(0,0,1,1,gl.RGBA,gl.FLOAT,x);
      if(gl.getError()!==gl.NO_ERROR||x[3]!==1||!x.every(Number.isFinite))throw Error('no finite shader sample');
      return [...x];
    });
  }
  return {renderer:name,sky:evaluate(dome,true),rgb:evaluate(haze,false)};
}

function vertex(position,eye){
  const lens=new T.PerspectiveCamera(51,1,.1,12000);
  lens.position.copy(eye);lens.lookAt(position);lens.updateMatrixWorld();
  return {position:position.toArray(),cameraPosition:eye.toArray(),viewMatrix:lens.matrixWorldInverse.toArray(),
          projectionMatrix:lens.projectionMatrix.toArray(),modelMatrix:new T.Matrix4().toArray()};
}
export async function evaluateShaders(flight,config){
  const {haze,dome,attitude}=flight;
  const basis=[v(1,1,1),v(-1,1,1),v(1,-1,1)].map(x=>x.normalize());
  const rays=[...basis.map(x=>point(x)),haze.material.uniforms.sun.value,...Array.from({length:64},(_,i)=>{
    const y=(i+.5)/32-1,r=Math.sqrt(1-y*y);return v(Math.cos(i*2.4)*r,y,Math.sin(i*2.4)*r);
  })];
  const skyRows=rays.map(d=>({...vertex(d,v()),attitude:attitude.toArray()}));
  const cases=[],hazeRows=[];
  for(const mode of ['rig','fallback']){
    const axis=mode==='rig'?point(haze.material.uniforms.sun.value):v(...config[mode].global).normalize();
    const right=v().crossVectors(axis,v(0,1,0)).normalize(),top=v().crossVectors(axis,right);
    for(const [light,edge] of [[-.99,.08],[-.19,.04],[-.1,.1],[0,.1],[.22,.25],[.49,.07],[.99,.09],[.4,.9]]){
      const normal=axis.clone().multiplyScalar(light).addScaledVector(right,Math.sqrt(1-light*light));
      const eye=normal.clone().multiplyScalar(edge).addScaledVector(top,Math.sqrt(1-edge*edge));
      cases.push({mode,light,edge,normal:normal.toArray(),eye:eye.toArray()});
      const pos=point(normal);
      hazeRows.push({...vertex(pos,pos.clone().add(point(eye))),normal:pos.toArray(),sun:point(axis).toArray()});
    }
  }
  const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--disable-component-update']});
  const program=(mesh,rows)=>({vs:mesh.material.vertexShader,fs:mesh.material.fragmentShader,rows});
  let actual;
  try {
    const page=await browser.newPage({offline:true});
    actual=await page.evaluate(sample,{dome:program(dome,skyRows),haze:program(haze,hazeRows)});
  } finally {await browser.close();}
  const sampled=actual.sky.map(([u,t])=>{
    assert(u>=0&&u<=1&&t>=0&&t<=1,'invalid sky lookup');
    const a=(u-.5)*2*Math.PI,b=(t-.5)*Math.PI;
    return v(Math.cos(a)*Math.cos(b),Math.sin(b),Math.sin(a)*Math.cos(b));
  });
  const e=sampled.map((d,i)=>angle(d,rays[i].clone().applyMatrix3(attitude)));
  const parity=([x,y,z])=>Math.sign(v().crossVectors(x,y).dot(z));
  return {renderer:actual.renderer,skyRays:e.length,skyUVMaxDeg:Math.max(...e),
          skyBasis:basis.map(x=>x.toArray()),flightSkyParity:parity(basis)*parity(sampled),
          haze:cases.map((c,i)=>({...c,flight:actual.rgb[i].slice(0,3)})),reflection:await reflection()};
}
