import {join} from 'node:path';

// A staged bundle directory shares neither files nor its build manifest with PLAY.cmd.
export function outputPath(root,args){
 let label;
 for(const arg of args){
  if(arg==='--debug'||arg==='--ui-only')continue;
  const stage=/^--stage=([A-Za-z0-9][A-Za-z0-9_-]{0,31})$/.exec(arg);
  if(!stage||label)throw new Error('Use at most one --stage=NAME (letters, digits, underscores or hyphens), --debug or --ui-only');
  label=stage[1];
 }
 return label?join(root,'Evidence','Builds','Stage-'+label,'Flight'):join(root,'Builds','Playtest','Flight');
}
