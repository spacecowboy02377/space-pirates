// Local Three.js modules only. The page receives no package manager, server or remote code.
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
const root=fileURLToPath(new URL('../../',import.meta.url));
const result=await build({absWorkingDir:root,minify:true,write:false,metafile:true,bundle:true,
  legalComments:'inline',target:'es2020',globalName:'Slip',platform:'browser',format:'iife',
  stdin:{resolveDir:join(root,'Playtest'),sourcefile:'fitting-room.mjs',contents:`
  export {Scene,Color,WebGLRenderer,OrthographicCamera,Vector3,Quaternion,Matrix4,Box3,AnimationMixer,
          DirectionalLight,HemisphereLight,MeshBasicMaterial,PMREMGenerator,PCFSoftShadowMap,
          EquirectangularReflectionMapping,DataTexture,LinearFilter,LinearSRGBColorSpace,RGBAFormat,
          ACESFilmicToneMapping,LoopOnce,DoubleSide,SRGBColorSpace} from 'three';
  export {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js';
  export {RGBELoader} from 'three/addons/loaders/RGBELoader.js';
  export {inflateSync} from 'three/addons/libs/fflate.module.js';
  export {OrbitControls} from 'three/addons/controls/OrbitControls.js';`}
});
for(const name of Object.keys(result.metafile.inputs)){
  if(!name.endsWith('fitting-room.mjs')&&!name.startsWith('Playtest/node_modules/three/'))throw new Error(`Unexpected dependency: ${name}`);
}
if(result.outputFiles.length!==1||Object.values(result.metafile.outputs)[0].imports.length)throw new Error('Offline build must be self contained');
process.stdout.write(result.outputFiles[0].contents);
