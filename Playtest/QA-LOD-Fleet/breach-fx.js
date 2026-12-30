import * as T from 'three';

// One dynamic sheet for the whole fleet. Local +Z points away from the surface
// (into the room on the cabin cutaway). Only the basis crosses handedness.
const {min,max,abs,sin,cos,sqrt,exp,floor,PI}=Math;
const sat=x=>min(1,max(0,x)),cycle=x=>x-floor(x);
const SITES=12,QUADS=96*SITES,TILE=64,SIDE=4,GAIN=2.65;
const JET=0,MIST=1,ICE=2,FOIL=3,BRASS=4,DANGER=5;
const CELL=6,SEAL=7,GLOW=8,WELD=9,LOCK=10,EMBER=11,SLATE=12,FAULT=13,GLINT=14;

// Linear RGBA. Encode shape AND pigment in the UVs, just like the HDRP path:
// the retained transparent/unlit material does not need a new shader variant.
let palette;
function pigment(){
  const size=TILE*SIDE,rgba=new Uint8Array(size*size*4);
  for(let tile=0;tile<=GLINT;tile++)for(let j=0;j<TILE;j++)for(let i=0;i<TILE;i++){
    const u=2*i/(TILE-1)-1,t=j/(TILE-1),v=2*t-1,x=abs(u),y=abs(v),r=x*x+y*y;
    const ripple=sin(14*u+5*sin(4*t))+sin(27*t+6*u)+sin(36*u-11*t);
    let a,red,green,blue;
    if(tile===JET){
      const heat=exp(-10*x*x)*(1-t);
      a=(.4+.055*ripple)*sat(1-x*x)**2*(1-t)**1.45*sat(t*18);
      red=.12+.61*heat;green=.42+.46*heat;blue=.86;
    }else if(tile===MIST){
      const swirl=sin(6*v+2*sin(9*u))+sin(10*u+2*sin(9*v));
      a=.26*sat(1-r+.036*ripple+.12*swirl)**2;red=.23;green=.55;blue=.81;
    }else if(tile===GLINT){
      a=sat((1-x-y-5*x*y)*2.8);red=.67;green=.89;blue=1;
    }else if(tile===FOIL||tile===BRASS){
      a=sat((1-abs(u+.34*v)-y*.26)*14)*sat((1-y-.22*x)*16);
      const light=u-.35*v>.34?.95:u+.56*v>-.46?.42:.08;
      red=light;green=light*(tile===BRASS?.55:.91);blue=light*(tile===BRASS?.15:1);
    }else if(tile===CELL||tile===SEAL){
      const hex=max(x+.5*y,y),edge=tile===CELL?sat(1-abs(hex-.87)*10):sat(1-abs(hex-.82)*18);
      a=sat((1-hex)*23)*((tile===CELL?.26:.93)+.72*edge);
      red=.006+.02*edge;green=.046+.68*edge;blue=.058+edge*(tile===CELL?.82:.34);
      if(tile===SEAL&&hex>.89){
        const bevel=.06+.04*v+.04*u;red=bevel;green=bevel*.76;blue=bevel*.58;
      }
    }else if(tile===GLOW){
      a=sat(1-r)**3;red=.09;green=.94;blue=.85;
    }else if(tile===FAULT){
      a=sat((1-abs(v+.23*sin(u*6)+.075*sin(u*23))-.4*x)*8)*sat((1-x)*8);
      red=.004;green=.004;blue=.007;
    }else{
      a=sat((1-x)*4)*sat((1-y)*5);
      red=tile===ICE?.61:tile===LOCK?.012:tile===WELD?.06:tile===SLATE?.018:1;
      green=tile===DANGER?.055:tile===EMBER?.29:tile===SLATE?.045:.88;
      blue=tile===ICE||tile===WELD?1:tile===LOCK?.36:tile===SLATE?.059:.01;
    }
    let n=((floor(tile/SIDE)*TILE+j)*size+(tile%SIDE)*TILE+i)*4;
    rgba[n++]=255*red;rgba[n++]=255*green;rgba[n++]=255*blue;rgba[n]=255*sat(a);
  }
  return rgba;
}
function atlas(){
  const map=new T.DataTexture(palette,TILE*SIDE,TILE*SIDE);
  map.magFilter=map.minFilter=T.LinearFilter;map.needsUpdate=true;return map;
}

export class BreachFX {
  constructor(scene){
    palette??=pigment(); // Warm the linear atlas at load, not on the first hit.
    this.scene=scene;this.time=0;this.count=0;
    this.seals=new Int32Array(SITES*2);this.cursor=0;
    this.positions={start:0,count:0};this.coords={start:0,count:0};
    this.origin=new T.Vector3();this.u=new T.Vector3();this.v=new T.Vector3();this.n=new T.Vector3();
    this.up=new T.Vector3();this.fwd=new T.Vector3();this.side=new T.Vector3();this.axis=new T.Matrix4();
    this.rotation=new T.Quaternion();this.originShip=new T.Vector3();
  }
  // Optional connection to the interpolated craft pose and precise cloth anchors.
  bind(scars,cabin){this.scars=scars;this.cabin=cabin;}
  create(){
    const g=new T.BufferGeometry(),idx=new Uint16Array(QUADS*6);
    this.pos=new T.BufferAttribute(new Float32Array(QUADS*12),3).setUsage(T.DynamicDrawUsage);
    this.uv=new T.BufferAttribute(new Float32Array(QUADS*8),2).setUsage(T.DynamicDrawUsage);
    for(let i=0,j=0;i<QUADS*4;i+=4){idx[j++]=i;idx[j++]=i+1;idx[j++]=i+2;idx[j++]=i;idx[j++]=i+2;idx[j++]=i+3;}
    g.setAttribute('position',this.pos);g.setAttribute('uv',this.uv);g.setIndex(new T.BufferAttribute(idx,1));
    const m=new T.MeshBasicMaterial({map:atlas(),transparent:true,depthWrite:false,side:T.DoubleSide});
    m.forceSinglePass=true;m.color.setScalar(GAIN);
    this.mesh=new T.Mesh(g,m);this.mesh.name='Breach / pressure and weave';this.mesh.renderOrder=4;
    this.mesh.frustumCulled=false;this.scene.add(this.mesh);
  }
  reset(){
    this.time=this.count=this.cursor=0;this.seals.fill(0);
    if(!this.mesh)return;
    this.mesh.removeFromParent();this.mesh.geometry.dispose();this.mesh.material.map.dispose();this.mesh.material.dispose();
    this.mesh=this.pos=this.uv=null;
  }
  vertex(x,y,z,u,v){
    const p=this.origin,a=this.u,b=this.v,c=this.n;
    this.pos.setXYZ(this.count,p.x+a.x*x+b.x*y+c.x*z,p.y+a.y*x+b.y*y+c.y*z,p.z+a.z*x+b.z*y+c.z*z);
    this.uv.setXY(this.count++,u,v);
  }
  // A tapered ribbon: root, half-width vector and travel vector in wound space.
  strip(tile,x,y,z,dx,dy,dz,lx,ly,lz,taper=1){
    const pad=.5/TILE,s=(tile%SIDE+pad)/SIDE,t=(floor(tile/SIDE)+pad)/SIDE,d=(1-2*pad)/SIDE;
    this.vertex(x-dx,y-dy,z-dz,s,t);this.vertex(x+dx,y+dy,z+dz,s+d,t);
    x+=lx;y+=ly;z+=lz;dx*=taper;dy*=taper;dz*=taper;
    this.vertex(x+dx,y+dy,z+dz,s+d,t+d);this.vertex(x-dx,y-dy,z-dz,s,t+d);
  }
  flat(tile,x,y,z,w,h,a=0){
    const c=cos(a),s=sin(a);
    this.strip(tile,x+s*h,y-c*h,z,c*w,s*w,0,-2*s*h,2*c*h,0);
  }
  frame(ship,b,room){
    const {p,f}=ship,inside=room===0,keel=b.zone===3,deck=(room===2||room===6)&&!keel;
    const at=deck?b.outlet:b.at;
    const mark=this.scars?.get(b.id),root=inside?this.cabin:mark?.parent;
    if(this.scars&&(!root||(!inside&&(!mark.visible||!root.visible))))return false;
    const o=this.origin.set(-at.x,at.y,at.z);
    if(inside)o.set(max(-4.2,min(4.2,o.x)),keel?.1:1.21,max(-15,min(15,o.z)));
    // Compartment.Layout: mount the pressure repeater on the face of the
    // bottle rack, not behind it. Never displace the open damage marker.
    if(inside&&!b.open&&!keel&&abs(o.x)>3.6&&(abs(o.z-1.38)<1.5||abs(abs(o.z)-13.8)<1.5))o.x-=Math.sign(o.x)*.54;
    let q;
    if(root){
      if(mark)o.copy(mark.position);
      q=root.quaternion;o.applyQuaternion(q).add(root.position);
    }else{
      this.originShip.set(-p.x,p.y,p.z);this.up.copy(this.originShip).normalize();this.fwd.set(-f.x,f.y,f.z).normalize();
      this.side.crossVectors(this.up,this.fwd).normalize();
      q=this.rotation.setFromRotationMatrix(this.axis.makeBasis(this.side,this.up,this.fwd));
      o.applyQuaternion(q).add(this.originShip);
    }
    const n=this.n;
    if(deck)n.set(0,1,0);else if(keel)n.set(0,-1,0);else if(b.zone===4)n.set(0,0,-1);else n.set(at.x>0?-1:1,0,0);
    if(inside)n.negate();
    this.v.set(0,n.y?0:1,n.y?1:0);this.u.crossVectors(n,this.v);
    this.u.applyQuaternion(q);this.v.applyQuaternion(q);n.applyQuaternion(q);
    if(inside&&!keel&&!b.open){
      // Hinge the pressure plate out at the bottom. A wall-flush gauge is
      // edge-on from the overhead walk camera, especially beside the worker.
      o.addScaledVector(n,.38);this.up.copy(n);
      n.multiplyScalar(.8).addScaledVector(this.v,.6);
      this.v.multiplyScalar(.8).addScaledVector(this.up,-.6);
    }
    return true;
  }
  vent(b,pressure,inside,deck){
    const seed=b.id%997*.723,t=this.time;
    if(pressure<.25){
      const w=.17+.05*sin(8*t+seed);
      for(let k=-1;k<=1;k+=2)this.flat(DANGER,.96*k,0,.17,w,.055,1.1*k);
    }
    if(pressure<=0)return;
    const strength=sqrt(pressure),size=.75+.34*sat(b.loss/20),pulse=1+.048*sin(t*17+seed)+.03*sin(t*9-seed);
    const reach=(inside?3.55:deck?4.2:8.6)*strength*size*pulse,throat=(.23+.19*strength)*size;
    for(let i=0;i<4;i++){
      const a=i*PI/4+seed,w=throat*(.86+.15*sin(11*t+i));
      this.strip(JET,0,0,.13,w*cos(a),w*sin(a),0,.21*sin(t*4+i),.21*cos(t*3+i),reach*(.86+.12*sin(i+seed)),4.1);
    }
    // Analytic ages avoid per-particle emitters, history buffers and teleport trails.
    // Cabin air and swarf are pulled into the rupture, not blown at the player.
    for(let i=0;i<44;i++){
      const a=seed+i*2.39996,c=cos(a),s=sin(a);
      let f=cycle(t*(1.04+.31*sin(a*7))+i*.618034+seed);if(inside)f=1-f;
      const fade=sat(f*9)*sat((1-f)*3.7),spread=(.08+f*(inside?1.23:1.63))*(.76+.28*sin(i*13.7));
      const x=c*spread,y=s*spread,z=.16+reach*f;
      if(i<8){
        const w=(.33+.86*f)*fade*size;
        this.strip(MIST,x*.55,y*.55,z-.16*reach*f,c*w,s*w,0,0,0,.32*reach*f+.36*fade);
      }else if(i<18){
        const d=.023*fade*(1+.5*c),l=(.14+.24*strength)*fade;
        this.strip(ICE,x,y,z,-s*d,c*d,0,.24*l*c,.24*l*s,l,.16);
      }else if(i<29){
        const q=7*t+i*4.17,w=(.041+.046*abs(s))*fade;
        this.strip(i%3?FOIL:BRASS,x,y,z,c*w,s*w,0,-s*w*1.7*cos(q),c*w*1.7*cos(q),w*1.7*sin(q),.75);
      }else{
        const d=fade*(.045+.052*abs(cos(t*8+a)));
        this.flat(GLINT,1.45*x,1.45*y,z,d,.7*d,a+t);
      }
    }
  }
  weave(b,frame){
    // The applicator and its rotating scan bar already belong to Debris. Trace
    // the weld pool at the advancing edge, not a second tool or impact burst.
    const t=this.time,load=b.done?1:sat(1-(b.install-frame)/90),fill=b.done?sat(1-(b.done-frame)/450):0;
    const extent=1.39-.29*load;
    for(let k=0;k<6;k++){
      const a=k*PI/3;
      this.flat(WELD,extent*cos(a),.88*extent*sin(a),.24,.055,.044+.18*load,a);
    }
    let x=cos(5*t)*extent,y=sin(5*t)*extent*.88;
    if(b.done){
      let index=0;
      for(let col=-2;col<=2;col++){
        const span=4-abs(col);
        for(let row=-span;row<=span;row+=2){
          const phase=19*fill-index++;
          if(phase<0)continue;
          x=col*.39;y=row*.204;
          const scale=.13+.87*sat(phase);
          this.flat(CELL,x,y,.215,.26*scale,.204*scale);
        }
      }
      x+=.23*cos(11*t);y+=.18*sin(11*t);
    }
    const hot=.22+.068*sin(t*34);
    this.flat(GLOW,x,y,.32,hot,hot);this.flat(ICE,x,y,.33,.13,.024,t*3);
    for(let i=0;i<(b.done?11:5);i++){
      const f=cycle(t*(2.9+.67*cos(i))+i*.618034),a=i*2.39996+2.2*t;
      const c=cos(a),s=sin(a),r=f*(.77+.31*sin(i)),w=.026*(1-f),l=.22*(1-f);
      this.strip(i%4?WELD:EMBER,x+c*r,y+s*r,.29+.24*f,-s*w,c*w,0,c*l,s*l,l*.67,.14);
    }
  }
  membrane(pressure){
    this.flat(SEAL,0,0,.18,.97,.78);
    for(let i=0;i<8;i++)this.flat(pressure*8>=i+.5?LOCK:SLATE,(i-3.5)*.133,0,.2,.055,.18);
    for(let k=-1;k<=1;k+=2){
      this.flat(LOCK,0,k*.415,.2,.43,.025);
      this.flat(LOCK,k*.68,0,.21,.04,.13);
    }
  }
  scar(){
    this.flat(FAULT,0,0,.17,1.04,.18,.32);
    for(let k=-1;k<=1;k+=2){
      this.flat(FAULT,k*.41,k*.31,.18,.46,.064,.77);
      for(let i=0;i<3;i++){
        const x=k*(.32+i*.19);
        this.flat(EMBER,x,x*.32,.2,.037,.16-i*.025,.53);
      }
    }
  }
  // Seal signals carry a ship, not a wound position. Match the exact observed
  // robot deadline before flashing a membrane; never replay a whole ship's scars.
  closure(w,b){
    if(!b.inside||!b.skin)return;
    const a=this.seals;
    let i=0;while(i<a.length&&a[i]!==b.id)i+=2;
    if(b.open){
      if(!b.done)return;
      if(i===a.length){i=this.cursor;this.cursor=(i+2)%a.length;}
      a[i]=b.id;a[i+1]=b.done;return;
    }
    if(i===a.length)return;
    const f=(w.frame-a[i+1])/22;
    if(f<0||f>=1)return;
    for(const e of w.events){
      if(e.kind!=='seal'||e.ship!==b.ship||e.frame!==a[i+1])continue;
      for(let k=-1;k<=1;k+=2){
        const x=k*.78*(1-f)**2;
        this.flat(GLOW,x,0,.25,.34*(1-f),.9);this.flat(ICE,x,0,.26,.046*(1-f),.57);
      }
      break;
    }
  }
  compose(w,s,h){
    if(!w.holes.length||h.room===5||s.docked||s.mode===3||s.mode===4)return;
    const inside=h.room===0,deck=h.room===2||h.room===6;
    let used=0;
    // Reserve the draw budget for local hazards and active tools, then seals,
    // then nearby vessels. No per-frame maps, array filters or particle objects.
    for(let pass=0;pass<(inside?2:3);pass++)for(const b of w.holes){
      const ours=b.ship===s.id,working=b.worker||b.done;
      if((!ours?2:b.open||working?0:1)!==pass)continue;
      if(!b.skin&&(!working||inside))continue;
      if(ours&&(h.room===3||h.room===4))continue;
      if(ours&&((h.room===7&&b.zone!==3)||(deck&&b.zone===3)))continue;
      let ship=s;
      if(!ours){
        if(!b.open&&!working)continue;
        ship=null;for(const other of w.ships)if(other.id===b.ship){ship=other;break;}
        if(!ship||ship.docked||ship.mode===3||ship.mode===4)continue;
        const x=ship.p.x-s.p.x,y=ship.p.y-s.p.y,z=ship.p.z-s.p.z;
        if(x*x+y*y+z*z>220*220)continue;
      }
      if(!this.frame(ship,b,ours?h.room:1))continue;
      if(!this.mesh)this.create();
      const pressure=sat(ship.pressure*.01);
      if(b.skin){
        if(b.open)this.vent(b,pressure,inside,ours&&deck);
        else if(inside)this.membrane(pressure);
        else this.scar();
        this.closure(w,b);
      }
      if(working&&(!inside||b.open))this.weave(b,w.frame);
      if(++used===SITES)return;
    }
  }
  draw(w,s,h,dt){
    this.count=0;this.time+=min(.1,max(0,dt));this.compose(w,s,h);
    if(!this.mesh)return;
    this.mesh.visible=!!this.count;
    this.mesh.geometry.setDrawRange(0,this.count/4*6);
    if(!this.count)return;
    this.positions.count=this.count*3;this.coords.count=this.count*2;
    this.pos.updateRanges[0]=this.positions;this.uv.updateRanges[0]=this.coords;
    this.pos.needsUpdate=this.uv.needsUpdate=true;
  }
}
