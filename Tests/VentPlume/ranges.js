// Bundled only for the held-contact distance study, using lab.js's real Ocean.
window.lab.ranges=function({packet}){
 const results=[],images={};
 for(const metres of [150,160,175,190,205,219.99,220,220.01,290,347,370,405,425,439.99,440,455]){
  const p=structuredClone(packet),w=p.world,[s,t]=w.ships;
  // Vary ship-centre separation alone; keep the real keel contact on the ship.
  place(s,t,new T.Vector3(metres,0,0));enter(p,1);
  const projection=anchor(w),records=[],work=[];
  for(const [k,n] of [['mute',-1],['stock',0],['control',0],['trial',2]]){
   select(n<0?0:n);o.breach.time=.37-8*DT;o.post.step=0;o.post.flow.reset();
   for(let i=0;i<8;i++){
    if(n<0){r.info.reset();o.post.draw(scene,camera,DT);}else draw(o.breach);
   }
   const data=pixels();verify();records.push(data);
   const count=n<0?0:o.breach.count;
   if(n>=0){checkSheet(count);if(count)throat(w);}
   work.push({count,calls:r.info.render.calls,triangles:r.info.render.triangles});
   if(k==='trial'||k==='stock')images[metres+'-'+k]=image(data);
  }
  const [mute,stock,control,trial]=records;
  const aa=diff(stock,control),stockSignal=diff(mute,stock),trialSignal=diff(mute,trial),change=diff(stock,trial);
  require(aa.clear===0,'range control');
  require(work[3].count===(metres<=160?192:metres<220?224:metres<440?48:0),'bad transition at '+metres);
  require(work[1].count===(metres<=220?192:0),'stock cutoff');
  require(work[3].calls===work[0].calls+Number(metres<440),'draw increase');
  if(metres<=160||metres>=440)require(!change.clear,'changed stock at '+metres);
  if(metres>=439.99)require(!trialSignal.clear,'persistent far leak');
  results.push({metres,projection,work,aa,stockSignal,trialSignal,change});
 }
 o.reset();for(const p of proto)p.reset();return {results,images};
};
