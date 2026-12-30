import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createRequire} from 'node:module';
const here=fileURLToPath(new URL('.',import.meta.url));
const load=createRequire(import.meta.url);
async function bundled(script){
 const r=await build({absWorkingDir:here,entryPoints:[script],platform:'node',nodePaths:[join(here,'../../Playtest/node_modules')],bundle:true,write:false,format:'cjs'});
 const out=join(here,'.work/unit.cjs');
 const {writeFileSync}=await import('node:fs');writeFileSync(out,r.outputFiles[0].text);delete load.cache[out];return load(out);
}
for(const arm of ['stock','trial'])await bundled('.work/'+arm+'/legacy.mjs');
await bundled('unit.js');
