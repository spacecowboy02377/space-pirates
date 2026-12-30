// CPU-only Debris geometry against the source GLB, without reading mounted/baked geometry.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Shipyard, point} from '../../Playtest/src/assets.js';
import {Debris} from '../../Playtest/src/ships.js';

const {files, impacts, segments} = JSON.parse(readFileSync(0, 'utf8'));
const v = ([x,y,z]) => ({x,y,z});
const cast = new T.Ray(), at = new T.Vector3();
const zone = ['Bow','Hull','Stern','Keel','Drive'];
const yard = new Shipyard(null);
const scene = new T.Scene(), vessel = {id:1}, root = new T.Group();
scene.add(root);
const fleet = new Map([[1,{root}]]);
// Never request a worker or the cabin view. Test the real exterior plate and open rim.
const fx = new Debris(scene, new T.Group());

function triangles(obj) {
    obj.updateWorldMatrix(true,true);
    const faces = [];
    obj.traverseVisible(child => {
        if (!child.isMesh) return;
        const {index, attributes:{position}} = child.geometry;
        for (let i=0; i<index.count; i+=3) {
            const f = new T.Triangle().setFromAttributeAndIndices(position,index.getX(i),index.getX(i+1),index.getX(i+2));
            const p = [f.a,f.b,f.c];
            p.forEach(x => x.applyMatrix4(child.matrixWorld));
            faces.push({p, bounds:new T.Box3().setFromPoints(p)});
        }
    });
    return faces;
}

function pierce(a,b,tri) {
    cast.origin.copy(a);
    cast.direction.subVectors(b,a).normalize();
    return cast.intersectTriangle(...tri.p,false,at) && a.distanceToSquared(at)<=a.distanceToSquared(b);
}

function edgeInFace(f,other) {
    return f.p.some((p,i) => pierce(p,f.p[(i+1)%3],other));
}

function overlaps(obj, faces) {
    const box = new T.Box3().setFromObject(obj,true);
    const near = faces.filter(f => box.intersectsBox(f.bounds));
    if (!near.length) return false;
    return triangles(obj).some(a => near.some(b => a.bounds.intersectsBox(b.bounds) &&
        (edgeInFace(a,b) || edgeInFace(b,a))));
}

const results = {};
for (const [name,path] of Object.entries(files)) {
    const file = readFileSync(path);
    const scene = (await yard.glb.parseAsync(file.buffer.slice(file.byteOffset,file.byteOffset+file.byteLength),'')).scene;
    assert.ok(scene.getObjectByName('Bow_KeelwingMeridian'));
    const faces = triangles(scene);
    const out = results[name] = {faces:faces.length, segments:[], burn:[], ring:[], gridBurn:[], gridRing:[]};
    for (const [i,seg] of segments.entries()) {
        const [a,b] = seg.map(x => point(v(x)));
        if (faces.some(f => pierce(a,b,f))) out.segments.push(i);
    }
    for (const [i,{area,impact,grid}] of impacts.entries()) {
        const mark = {id:i+1,ship:1,zone:zone.indexOf(area),at:v(impact),open:true,skin:true,worker:0};
        assert.ok(mark.zone>=0);
        fx.sync({frame:0,holes:[mark],shots:[],events:[]},vessel,{room:1},fleet,null);
        const item = fx.scars.get(mark.id);
        item.updateWorldMatrix(true,true);
        const {burn,ring} = item.userData;
        assert.ok(item.visible && burn.visible && ring.visible);
        if (overlaps(burn,faces)) out[grid?'gridBurn':'burn'].push(i);
        if (overlaps(ring,faces)) out[grid?'gridRing':'ring'].push(i);
    }
}
process.stdout.write(JSON.stringify(results));
