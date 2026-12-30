import {register} from 'node:module';
import {readFileSync} from 'node:fs';
register('./loader.mjs',import.meta.url);
const {verify}=await import('../Parallax/verify.mjs');
const packets=readFileSync(0,'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
const {checks,failures}=verify(packets);
console.log(JSON.stringify({frames:packets.length,checks,failures}));
