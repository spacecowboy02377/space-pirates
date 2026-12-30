import {register} from 'node:module';
register('./renderer.mjs',import.meta.url);
Object.assign(globalThis,{innerWidth:1920,innerHeight:1080,devicePixelRatio:1});
