import {readFileSync,mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {gunzipSync} from 'node:zlib';
import assert from 'node:assert/strict';
import {root,evidence,withLab,sha} from './lab.mjs';
import {setup,capture} from './scene.mjs';
import {bench,summary} from './bench.mjs';
import {motion,lifecycle} from './guards.mjs';
import {walk} from './walk.mjs';

const name=process.argv[2]||'capture';assert(/^[a-zA-Z0-9_-]+$/.test(name));
const dir=join(evidence,name);mkdirSync(dir);
const save=(file,data)=>writeFileSync(join(dir,file),JSON.stringify(data,null,2)+'\n');
const sources={};
function tape(path){
  const data=readFileSync(join(root,'Evidence',path));sources[path]=sha(data);
  return gunzipSync(data).toString('utf8').trim().split('\n').map(line=>line.split('\t'));
}
const local=tape('Reembark/stock/views.tsv.gz');
const solo=tag=>JSON.parse(local.find(([round,,mode,label])=>round==='1'&&mode==='free'&&label===tag)[4]);
const forward=JSON.parse(local.find(([round,,mode,label,text])=>round==='1'&&mode==='free'&&label==='forward'&&JSON.parse(text).ui.room===0)[4]);
const boards=JSON.parse(local.filter(([round,,mode,label])=>round==='1'&&mode==='host'&&label==='still').at(-1)[4]);
const packed=tape('FleetPerf/I-match-fleet/replay.tsv.gz').filter(([mode])=>mode==='packed');
const views={cabin:solo('cabin'),boards,port:solo('market'),deck:solo('deck'),battle:JSON.parse(packed[44][1])};
const report=await withLab(async(page,provenance)=>{
  const capabilities=await page.evaluate(setup);console.log(capabilities);
  const data={provenance,capabilities,sources,views:{},timings:{}};
  for(const [name,packet] of Object.entries(views)){
    const {view,images}=await page.evaluate(capture,{name,packet});
    view.images={};
    for(const [label,img] of Object.entries(images)){
      const filename=`${name}-${label}.png`,bytes=Buffer.from(img,'base64');
      writeFileSync(join(dir,filename),bytes);view.images[filename]=sha(bytes);
    }
    console.log(name,JSON.stringify({mismatch:view.mismatch,frame:view.all,jitter:view.jitterP95,tight:view.stats?.tight,seam:view.seam}));
    data.views[name]=view;
    if(name!=='boards'&&!process.argv.includes('--untimed')){
      const measurements=await page.evaluate(bench);
      save(name+'-timing.json',measurements);
      data.timings[name]=Object.fromEntries(Object.entries(measurements).map(([key,v])=>[key,summary(v)]));
      console.log('ms',JSON.stringify(data.timings[name]));
    }
  }
  data.walk=await page.evaluate(walk,[views.cabin,forward]);
  console.log('walk',data.walk.at(-1));
  const vectors=await page.evaluate(motion);
  data.guards={motion:vectors,...await page.evaluate(lifecycle,views.cabin)};
  console.log(data.guards);
  return data;
});
save('result.json',report);
