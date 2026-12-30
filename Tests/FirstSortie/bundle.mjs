// Reproduce Playtest/build.mjs's JS options against the disposable source copy only.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {readFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {basename, dirname, join} from 'node:path';
const code = process.cwd(), work = dirname(code);
const root = fileURLToPath(new URL('../../',import.meta.url));
assert.equal(dirname(dirname(work)),join(root,'Evidence/FirstSortie'));
assert.equal(basename(code),'clone'); assert.equal(basename(work),'private');
const deps = join(root,'Playtest');
const {build} = createRequire(join(deps,'package.json'))('esbuild');
const portraits = Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+
  readFileSync(join(code,'Unity/Assets/Resources/HullPortraits',id+'.png')).toString('base64')]));
await build({define:{__HULL_PORTRAITS__:JSON.stringify(portraits)},absWorkingDir:join(code,'Playtest'),
  entryPoints:['src/flight.js','src/pcm.js'],nodePaths:[join(deps,'node_modules')],bundle:true,format:'esm',
  platform:'browser',target:'chrome110',minify:true,outdir:join(work,'app/Flight'),legalComments:'eof'});
