import {Triangle,Vector3} from 'three';
import {point} from './assets.js';

// Near and far curtain vertices are baked in ship space. Use the original
// geometry references captured before flutter, never a posed bank or a live clone.
export function pointOnCloth(rest,at){
 const aim=point(at),center=aim.clone(),tri=new Triangle(),q=new Vector3();
 let best=Infinity;
 for(const geometry of rest){
  const pos=geometry.attributes.position,index=geometry.index;
  if(!pos)continue;
  const count=index?index.count:pos.count;
  for(let j=0;j+2<count;j+=3){
   if(index)tri.setFromAttributeAndIndices(pos,index.getX(j),index.getX(j+1),index.getX(j+2));
   else tri.setFromAttributeAndIndices(pos,j,j+1,j+2);
   tri.closestPointToPoint(aim,q);
   const score=q.distanceToSquared(aim);
   if(score<best){best=score;center.copy(q);}
  }
 }
 return center;
}
