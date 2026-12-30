// Reduce CDP snapshots in Node, never in the measured isolate. No engine graph, game
// snapshot strings or local routes are exported. Retain class counts and shallow bytes.
export async function census(cdp){
  const chunks=[];
  const append=({chunk})=>chunks.push(chunk);
  cdp.on('HeapProfiler.addHeapSnapshotChunk',append);
  try{await cdp.send('HeapProfiler.takeHeapSnapshot',{reportProgress:false});}
  finally{cdp.off('HeapProfiler.addHeapSnapshotChunk',append);}
  const {snapshot,nodes,strings,edges}=JSON.parse(chunks.join(''));chunks.length=0;
  const {node_fields:fields,node_types:types}=snapshot.meta,step=fields.length;
  const size=fields.indexOf('self_size'),type=fields.indexOf('type'),name=fields.indexOf('name');
  const all=Object.create(null),classes=Object.create(null);
  function add(o,key,bytes){const v=o[key]??={n:0,bytes:0};v.n++;v.bytes+=bytes;}
  for(let i=0;i<nodes.length;i+=step){
    const t=types[type][nodes[i+type]],s=nodes[i+size],label=strings[nodes[i+name]];
    add(all,t,s);
    if(['string','concatenated string','sliced string','number','symbol','bigint','regexp'].includes(t)) {
      if(t==='string')add(classes,t+':'+(label.length>10000?'large':label.length>1000?'medium':'small'),s);
      continue;
    }
    if(t==='native'&&/^[<]/.test(label)){add(classes,'native:elements',s);continue;}
    add(classes,t+':'+(label.length>90?'(long)':label),s);
  }
  // A JS wrapper or Blink object can survive after deleteProgram. Group its
  // immediate incoming edges without mistaking a WeakRef or observer for ownership.
  const e=snapshot.meta.edge_fields,edgeType=e.indexOf('type'),to=e.indexOf('to_node');
  const count=fields.indexOf('edge_count'),parents={};
  for(let i=0,j=0;i<nodes.length;i+=step){
    const end=j+nodes[i+count]*e.length;
    for(;j<end;j+=e.length){
      const v=edges[j+to];if(strings[nodes[v+name]]!=='WebGLProgram'||types[type][nodes[v+type]]!=='native')continue;
      const src=strings[nodes[i+name]],kind=snapshot.meta.edge_types[edgeType][edges[j+edgeType]];
      const native=types[type][nodes[i+type]]==='native'&&/^blink::[A-Za-z]+Backing</.test(src);
      const key=kind+' from '+types[type][nodes[i+type]]+':'+(src.length>100&&!native?'(long)':src);
      parents[key]=(parents[key]??0)+1;
    }
  }
  return {total:snapshot.node_count,all,classes,parents};
}
export function delta(profiles){
  const rows=Object.entries(profiles),all=[...new Set(rows.flatMap(([,p])=>Object.keys(p.classes)))];
  const list=all.map(key=>{
    const series=rows.map(([,p])=>p.classes[key]??{n:0,bytes:0});
    return {key,n:series.map(v=>v.n),bytes:series.map(v=>v.bytes),dn:series.at(-1).n-series[0].n,db:series.at(-1).bytes-series[0].bytes};
  });
  return {labels:rows.map(([n])=>n),types:rows.map(([,p])=>p.all),programParents:rows.map(([,p])=>p.parents),
    bySize:list.filter(x=>x.db>0).sort((a,b)=>b.db-a.db).slice(0,40),byCount:list.filter(x=>x.dn>0).sort((a,b)=>b.dn-a.dn).slice(0,30),
    native:list.filter(x=>/^(object|native):.*(Audio|WebGL|Document|HTMLCanvas|AnimationFrame|ArrayBuffer|EventListener|Timeout|EventTarget|PerformanceResource|WeakRef|WeakMap)/.test(x.key))};
}
