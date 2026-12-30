import {run,save} from './bench.mjs';
// A/A: split repeated byte extraction from repeated renders of one held frame.
await run(process.argv[2]??'precision',async({page,dir})=>{
  const all={};
  for(const name of ['range','cabin','market','deck']){
    const row=await page.evaluate(async name=>{
      const {o,gl,enter,render,raf,png}=lab;await enter(name);
      function bytes(){const b=new Uint8Array(o.canvas.width*o.canvas.height*4);gl.readPixels(0,0,o.canvas.width,o.canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,b);return b;}
      function diff(a,b){let count=0,max=0;for(let i=0;i<a.length;i++)if(a[i]!==b[i]){count++;max=Math.max(max,Math.abs(a[i]-b[i]));}return {count,max};}
      const rows=[];let prev;
      for(let i=0;i<4;i++){
        await raf();render();const a=bytes(),b=bytes();const encode=png()===png();render();const c=bytes();
        rows.push({encode,sameFrame:diff(a,b),redraw:diff(a,c),rAF:prev&&diff(prev,a)});prev=a;
      }
      return rows;
    },name);
    console.log(name,JSON.stringify(row));all[name]=row;save(dir,'precision.json',all);
  }
});
