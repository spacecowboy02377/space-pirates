// Loaded only inside the scratch shadow. Reuse the real SurfaceMatch loader and material path.
import assert from 'node:assert/strict';
import {writeFileSync} from 'node:fs';
import {Shipyard} from '../../Playtest/src/assets.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {WebGLMaterials} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLMaterials.js';
import {WebGLProperties} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLProperties.js';

const load=Shipyard.prototype.load;
Shipyard.prototype.load=async function(...args){
  const result=await load.apply(this,args);
  const inspect=WebGLMaterials(null,WebGLProperties()).refreshMaterialUniforms;
  assert.match(T.ShaderChunk.emissivemap_fragment, /totalEmissiveRadiance\s*\*=\s*emissiveColor.rgb/);
  const surfaces={};
  for (const [id,object] of [...Object.entries(this.models),...this.lods]) {
    object.traverse(o=>{
      if(!o.isMesh||!o.material.emissiveMap)return;
      const u=T.UniformsUtils.clone(T.ShaderLib.standard.uniforms);
      inspect(u,o.material,1,720,null);
      assert.equal(u.emissiveMap.value.image,u.map.value.image);
      assert.equal(u.map.value.colorSpace,T.SRGBColorSpace);
      assert.equal(u.emissiveMap.value.colorSpace,T.SRGBColorSpace);
      assert.ok(u.emissiveMapTransform.value.equals(u.mapTransform.value));
      for(const p of ['flipY','wrapS','wrapT','channel'])assert.equal(u.emissiveMap.value[p],u.map.value[p]);
      assert.ok(o.material.normalMap && o.material.roughnessMap);
      surfaces[id+'/'+o.name]=u.emissive.value.toArray();
    });
  }
  writeFileSync('lit-paint.json',JSON.stringify(surfaces));
  return result;
};
