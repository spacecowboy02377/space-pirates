import * as T from 'three';

// Art/Shipyard/cutaway.py --check verifies these ranges against both full
// assets and the same hull built without the gallery. Retain the planks,
// rail, wheel and transom. Do not clip actors or change the damage model.
const ranges=[
 [2,"Stern_iron",39204,22224,36072,38820],
 [2,"Stern_shell",1752,1512,1608,1752],
 [2,"Stern_brass",98898,22464,81108,88722],
 [2,"Stern_inset",37524,9360,25848,32484],
 [2,"Stern_lamp",5766,3360,4920,5496],
 [2,"Stern_window",1608,0,1224,1224],
 [5,"Stern_iron",37716,22128,33096,37716],
 [5,"Stern_brass",36204,14904,24786,30012],
 [5,"Stern_inset",32796,12780,20016,26316],
 [5,"Stern_window",8148,0,8148,8148],
 [10,"Stern_iron",53172,25824,50136,53172],
 [10,"Stern_brass",123030,27216,103764,111654],
 [10,"Stern_inset",39648,11808,23268,28848],
 [10,"Stern_window",2208,0,2208,2208],
 [10,"Stern_lamp",3096,0,2280,3096],
 [24,"Stern_iron",41916,16992,37584,41532],
 [24,"Stern_shell",1392,1296,1392,1392],
 [24,"Stern_brass",121746,19776,102108,109650],
 [24,"Stern_inset",40104,13968,26604,33624],
 [24,"Stern_lamp",10146,6600,9300,9876],
 [24,"Stern_window",2736,840,2352,2352],
];

// The shipyard shares geometry between every instance of the same design.
// Cache just an alternate index stream and borrow the immutable attributes.
const views=new WeakMap();
function openGeometry(source,keep,start,end){
 if(views.has(source))return views.get(source);
 const base=source.index.array,indices=new base.constructor(keep+end-start);
 indices.set(base.subarray(0,keep));indices.set(base.subarray(start,end),keep);
 const view=new T.BufferGeometry();
 for(const [key,value] of Object.entries(source.attributes))view.setAttribute(key,value);
 view.setIndex(new T.BufferAttribute(indices,1));
 view.boundingBox=source.boundingBox;view.boundingSphere=source.boundingSphere;
 views.set(source,view);return view;
}

export class Gallery {
 constructor(){this.stern=null;this.bindings=[];}
 show(stern=null,design=0){
  if(stern===this.stern)return;
  // A boarded ship can become a remote contact on the very next frame.
  for(const {mesh,original,visible} of this.bindings){mesh.geometry=original;mesh.visible=visible;}
  this.bindings.length=0;this.stern=stern;
  if(!stern)return;
  const list=ranges.filter(r=>r[0]===design);
  if(!list.length||list.some(([,name,count])=>stern.getObjectByName(name)?.geometry?.index?.count!==count))return;
  for(const [,name,,keep,start,end] of list){
   const mesh=stern.getObjectByName(name),original=mesh.geometry;
   this.bindings.push({mesh,original,visible:mesh.visible});
   if(keep||start<end)mesh.geometry=openGeometry(original,keep,start,end);
   else mesh.visible=false;
  }
  const crest=stern.getObjectByName('Heraldry');
  if(crest){this.bindings.push({mesh:crest,original:crest.geometry,visible:crest.visible});crest.visible=false;}
 }
}
