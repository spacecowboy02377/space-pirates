// Optional economized display-space haze compensation: test in private shader clones only.
import {lab} from './lab.mjs';
import {setup,views,pair} from './views.mjs';
import {regions} from './sample.mjs';
const variants={
  scalar:`#include <colorspace_fragment>
 #ifdef TONE_MAPPING
  gl_FragColor.rgb*=1.-.58*smoothstep(0.,.30,l)*smoothstep(.232,.27,d);
 #endif`,
  transfer:`vec3 delta=gl_FragColor.rgb;
 #include <colorspace_fragment>
 #ifdef TONE_MAPPING
  gl_FragColor.rgb=mix(gl_FragColor.rgb,delta,smoothstep(0.,.30,l)*smoothstep(.232,.27,d));
 #endif`,
  tint:`#include <colorspace_fragment>
 #ifdef TONE_MAPPING
  gl_FragColor.rgb*=1.-vec3(.45,.45,.68)*smoothstep(0.,.30,l)*smoothstep(.232,.27,d);
 #endif`
};
await lab(process.argv[2],async({page,packet,receipt,png,save})=>{
  receipt.gpu=await page.evaluate(setup,packet);const windows={};
  await page.evaluate(()=>{
    const {T}=window.lib,{sys,require}=window.lab;
    const band=sys.air.children.filter(m=>m.material.blending===T.AdditiveBlending);
    require(band.length===1,'unknown haze');window.haze=band[0];window.original=window.haze.material;
  });
  for(const [test,fragment] of Object.entries(variants)){
    await page.evaluate(fragment=>{
      const m=window.haze.material=window.original.clone();m.fragmentShader=m.fragmentShader.replace('#include <colorspace_fragment>',fragment);window.lab.fog.fill(m);
    },fragment);
    for(const key of ['Pacific','Baja','Grazing','Cities','Terminator']){
      const {images,meta}=await page.evaluate(pair,{args:views[key],lean:true});
      const {regions:result,counts}=await page.evaluate(regions);
      const id=`${test}-${key}`;
      const hash=png(id,images.B);windows[id]={meta,regions:result,counts,hash};
      console.log(id,'clipped/globe',result.globe.clipB.toFixed(5),'limb Y,B',result.limb?.B,result.limb?.blueB,'core Y',result.core?.B);
      save('trim.json',windows);
    }
  }
},{live:process.argv.includes('--live')});
