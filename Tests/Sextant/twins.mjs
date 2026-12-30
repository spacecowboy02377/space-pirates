// Runs in the same Chromium context as the replay, on the actual loaded meshes.
// Counts are from reconstruction without a gallery, not from the renderer cuts.
export function twins(){
 const {stage}=window.scan,{attachCrest}=window.fleet;
 const {gallery,yard}=stage;stage.reset();
 const out=[];
 for(const [id,closed,open] of [[2,62976,26938],[5,41576,25274],[10,75686,29358],[24,73608,27114]]){
  const key=String(id).padStart(2,'0');
  const require=(pass,msg)=>{if(!pass)throw Error(`${key}: ${msg}`);};
  function copy(far=false){
   const hull=yard.clone((far?'lod/':'')+key),badge=far?null:attachCrest(hull,id);
   const root=hull.getObjectByName('Stern'),crest=root.getObjectByName('Heraldry');
   const parts=root.children.filter(c=>c.isMesh&&c.name.startsWith('Stern_'));
   const base=parts.map(c=>c.geometry),indices=base.map(g=>g.index?.array.slice()),vis=parts.map(c=>c.visible),show=crest?.visible;
   const count=()=>parts.reduce((n,m)=>n+(m.visible?(m.geometry.index??m.geometry.attributes.position).count/3:0),0);
   const intact=()=>{
    require(crest?.visible===show,'crest visibility not restored');
    parts.forEach((m,i)=>{
     require(m.geometry===base[i]&&m.visible===vis[i],'lost original mesh '+m.name);
     if(indices[i])require(indices[i].every((v,j)=>v===base[i].index.array[j]),'edited shared indices');
    });
   };
   return {root,badge,crest,parts,base,count,intact};
  }
  const a=copy(),b=copy(),far=copy(true),bad=copy();
  require(a.count()===closed&&b.count()===closed&&far.count()>0,'unexpected hull');
  require(a.base.every((g,i)=>g===b.base[i]),'twins lack shared geometry');
  let views;
  for(const [self,other] of [[a,b],[b,a],[a,b]]){
   gallery.show(self.root,id);other.intact();far.intact();
   require(self.count()===open&&!self.crest?.visible,'bad open stern');
   const current=self.parts.map((m,i)=>{
    const source=self.base[i];
    require(Object.keys(source.attributes).every(k=>source.attributes[k]===m.geometry.attributes[k]),'duplicated or lost '+m.name+' attributes');
    if(source!==m.geometry)require(source.index!==m.geometry.index,'shared mutable index');
    return m.geometry;
   });
   if(views)require(views.every((v,i)=>current[i]===v),'rebuilt cached geometry');
   views=current;
   gallery.show(self.root,id);
   require(views.every((v,i)=>self.parts[i].geometry===v)&&self.count()===open,'warm swap');
  }
  gallery.show(far.root,id);a.intact();b.intact();far.intact();
  const iron=bad.root.getObjectByName('Stern_iron');iron.name='unrecognised';
  gallery.show(bad.root,id);bad.intact();far.intact();
  gallery.show(a.root,-1);a.intact();bad.intact();
  gallery.show(b.root,id);require(b.count()===open,'lost valid hull after an unknown design');
  stage.reset();a.intact();b.intact();far.intact();bad.intact();
  for(const twin of [a,b,bad])twin.badge.dispose();
  out.push({key,closed,open,distant:far.count(),badge:!!a.crest});
 }
 return out;
}
