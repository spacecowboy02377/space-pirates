// Bundle the project's installed Three.js only; never invoke npm or write to Playtest.
import { build } from '../../Playtest/node_modules/esbuild/lib/main.js';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
const root = fileURLToPath(new URL('../../', import.meta.url));
const playtest = join(root, 'Playtest');
const result = await build({
  absWorkingDir: root, write: false, bundle: true, minify: true, platform: 'browser',
  globalName: 'Dock', format: 'iife', target: 'es2020', legalComments: 'inline', metafile: true,
  stdin: { resolveDir: playtest, sourcefile: 'dock-libraries.mjs', contents: `
    export { WebGLRenderer, Scene, PerspectiveCamera, Vector2, Vector3, Box3, MeshBasicMaterial, MeshStandardMaterial,
      PMREMGenerator, DirectionalLight, HemisphereLight, Raycaster, ACESFilmicToneMapping } from 'three';
    export { OrbitControls } from 'three/addons/controls/OrbitControls.js';
    export { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
    export { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
  ` }
});
for (const path of Object.keys(result.metafile.inputs)) {
  if (!path.endsWith('dock-libraries.mjs') && !path.startsWith('Playtest/node_modules/three/')) {
    throw new Error(`Unexpected module: ${path}`);
  }
}
process.stdout.write(result.outputFiles[0].contents);
