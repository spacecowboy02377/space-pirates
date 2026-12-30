// Optional follow-up only: weakly watch the actual effect buffers, independently
// of their mesh and GL handles. Never hold their backing arrays in the harness.
export function inspectAttributes(){
  const {bind,remember,checkpoint}=bench;
  let ocean,generation=0,last='';
  const refs=[];
  bench.bind=o=>{
    ocean=bind(o);
    const submit=o.r.renderBufferDirect;
    o.r.renderBufferDirect=function(...args){last=args[4].name;return submit.apply(this,args);};
    return o;
  };
  bench.remember=()=>{
    generation++;
    for(const [key,mesh] of Object.entries({breach:ocean.breach.mesh,field:ocean.field.mesh,grapnels:ocean.grapnels.batch?.mesh})){
      if(!mesh)continue;
      const add=(name,obj,bytes=0)=>{if(obj)refs.push({generation,key,name,bytes,w:new WeakRef(obj)});};
      add('geometry',mesh.geometry);add('material',mesh.material);add('map',mesh.material.map);
      const seen=new Set();
      for(const [name,attr] of Object.entries({...mesh.geometry.attributes,index:mesh.geometry.index})){
        if(!attr)continue;
        const buf=attr.array.buffer;
        if(seen.has(buf))continue;
        seen.add(buf);add(name+'Buffer',buf,buf.byteLength);
      }
    }
    return remember();
  };
  bench.checkpoint=full=>{
    const report=checkpoint(full);report.lastSubmitted=last;report.attributeRefs=[];
    for(let i=refs.length-1;i>=0;i--){
      const {w,...data}=refs[i];
      if(!w.deref())refs.splice(i,1);else report.attributeRefs.push(data);
    }
    return report;
  };
  // Counterfactual on idle only. Never run between measured launches.
  bench.unbind=()=>ocean.r.resetState();
}
