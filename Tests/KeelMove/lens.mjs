// Settled camera: project real Ocean.snapshot actor placement against a fixed deck origin.
export function observeWalk(scene,track,T,Ocean){
 const h=scene.hand,room=h.room;
 if(![0,2,5,6,7].includes(room))return null;
 const root=scene.fleet.get(scene.s.id).root;
 if(scene.cabin.visible){scene.cabin.position.copy(root.position);scene.cabin.quaternion.copy(root.quaternion);}
 for(const guy of scene.people.values())guy.position.copy(guy.userData.goal);
 scene.camera.aspect=1366/768;
 Ocean.prototype.observe.call(scene,2,track);
 const actor=scene.people.get(h.id),feet=actor.getWorldPosition(new T.Vector3());
 const anchor=actor.parent.localToWorld(new T.Vector3(0,actor.position.y,h.aboard?4:0));
 feet.project(scene.camera);anchor.project(scene.camera);
 if(Math.max(Math.abs(feet.z),Math.abs(anchor.z))>=1)throw Error('Unprojectable walking lane');
 return {x:(feet.x-anchor.x)*683,y:(anchor.y-feet.y)*384};
}
