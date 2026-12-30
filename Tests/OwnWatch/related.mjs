// Keep other suites' temporary outputs, copies of local dependencies and profiles private.
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {cpSync,mkdirSync,mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/OwnWatch');
mkdirSync(out,{recursive:true});const work=mkdtempSync(join(out,'related-'));
const suites=['PanelKeys','FlightFocus','LinkRecovery','RadioFlush'];
const report={source:{},suites:{}};
try{
  for(const name of ['Playtest/src','Playtest/package.json','Playtest/node_modules','Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs',
    'Unity/Assets/Resources/Cards','Unity/Assets/Resources/Foley','Tests/ViewAccess/layout.mjs','Tests/KeyParity/web.mjs','Tests/FrameTime/input.mjs',
    'Tests/PrivateCard/check.mjs','Tools/package.py','Docs/Private-match.html','Docs/Stations.html','Docs/Field-guide.md',...suites.map(x=>`Tests/${x}/check.mjs`)])
    cpSync(join(root,name),join(work,name),{recursive:true});
  for(const name of ['index.html','style.css','flight.js'])report.source[name]=createHash('sha256').update(readFileSync(join(work,'Playtest/src',name))).digest('hex');
  const env={...process.env,TEMP:work,TMP:work,TMPDIR:work,PANEL_KEYS_SRC:'',GAME_BROWSER:'C:/Program Files/Google/Chrome/Application/chrome.exe'};
  function run(label,args){
    const r=spawnSync(process.execPath,args,{cwd:work,env,encoding:'utf8',windowsHide:true,timeout:125000});
    const record=report.suites[label]={exit:r.status};
    if(args[0]==='--test'){
      for(const k of ['tests','pass','fail','skipped'])record[k]=Number(r.stdout.match(new RegExp(`# ${k} (\\d+)`))?.[1]);
      record.failedCases=r.stdout.split(/\r?\n/).filter(line=>line.startsWith('not ok '));
    }
    if(label==='PrivateCard'&&r.status!==0)console.error(r.stderr.slice(0,800));
    console.log(label,JSON.stringify(record));if(r.status!==0)process.exitCode=1;
  }
  for(const suite of suites)run(suite,['--test',`Tests/${suite}/check.mjs`]);
  run('FrameTime input',['Tests/FrameTime/input.mjs','Playtest/src/flight.js','trace.json']);
  run('KeyParity launch',['--input-type=module','-e',`
    import {readFileSync} from 'node:fs'; import assert from 'node:assert/strict';
    import {webFlight} from './Tests/KeyParity/web.mjs';
    for(const mode of ['captain','deckhand','officer','host','solo']){
      const {launch}=await webFlight(f=>readFileSync(f,'utf8'),false,{mode,hull:24,fixture:'free'});
      const home=['host','solo'].includes(mode);
      assert.deepEqual(launch,{mode:home?mode:'join',join:mode==='captain'?0:-1,design:24,crew:home?6:4,raid:false});
    }`]);
  run('PrivateCard',['Tests/PrivateCard/check.mjs']);
  assert(Object.values(report.suites).every(s=>s.exit===0));
  for(const label of suites){
    const s=report.suites[label];assert(s.tests>0&&s.tests===s.pass&&s.fail===0&&s.skipped===0,label);
  }
  for(const [file,digest] of Object.entries(report.source))assert.equal(createHash('sha256').update(readFileSync(join(root,'Playtest/src',file))).digest('hex'),digest,file);
}finally{
  rmSync(work,{recursive:true,force:true,maxRetries:5});
  writeFileSync(join(out,'related.json'),JSON.stringify(report,null,2)+'\n');
}
