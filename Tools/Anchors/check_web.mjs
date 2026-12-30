// Geometry-only: use the playtest's installed GLTFLoader without DOM texture decoding.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {Vector3, Vector2, Raycaster, MeshBasicMaterial, DoubleSide} from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';

const read = file => readFileSync(new URL('../../Art/' + file, import.meta.url));
const fleet = JSON.parse(read('Anchors/fleet.json'));
const point = ([x,y,z]) => new Vector3(-x,y,z);
const loader = new GLTFLoader().register(() => ({
    name:'GeometryOnly', loadMaterial:() => Promise.resolve(new MeshBasicMaterial({side:DoubleSide}))
}));
for (const key of ['02','05','10','24']) {
    const ship = fleet[key];
    const bytes = read(`Shipyard/Web/${key}.glb`);
    const {scene} = await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length), '');
    scene.updateMatrixWorld(true);
    const mesh = a => {
        const child = scene.getObjectByName(a.mesh);
        assert.equal(child.parent.name, a.group);
        return child;
    };
    const anchors = [...ship.guns,...ship.drives,...ship.driveExtras,...ship.trim,ship.lance];
    for (const a of anchors) {
        const dir = point(a.direction).normalize();
        const base = point(a.exit ?? a.center);
        // At rest, the center line beyond a visible port/exit must not strike the ship again.
        const out = new Raycaster(base,dir,.001,35);
        assert.equal(out.intersectObject(scene).length,0,`${key} blocked ${a.mesh}`);
        const emitter = mesh(a);
        if (a.kind === 'bell') {
            const v = emitter.geometry.attributes.position;
            let n = 0;
            for(let i=0;i<v.count;i++) {
                const vertex = new Vector3().fromBufferAttribute(v,i);
                if (Math.abs(vertex.z-base.z)<.00001 && Math.abs(vertex.distanceTo(base)-a.size[0]/2)<.00001) n++;
            }
            assert.equal(n,21);
        } else {
            const expected = point(a.center);
            const ray = new Raycaster(expected.clone().addScaledVector(dir,1),dir.negate(),0,1.02);
            const hit = ray.intersectObject(emitter)[0];
            assert.ok(hit && hit.point.distanceTo(expected)<.00001,`${key} off surface ${a.mesh} ${a.slot}`);
        }
    }
    const cloth = [...ship.sails,...ship.sailHits];
    for (const a of cloth) {
        const g = mesh(a).geometry;
        const verts = [0,1,2].map(k => g.index.getX(3*a.triangle+k));
        const [p,q,r] = verts.map(i => new Vector3().fromBufferAttribute(g.attributes.position,i));
        const center = p.clone().add(q).add(r).divideScalar(3);
        const normal = q.clone().sub(p).cross(r.clone().sub(p)).normalize();
        const uv = verts.map(i => new Vector2().fromBufferAttribute(g.attributes.uv,i))
                        .reduce((s,u)=>s.add(u), new Vector2()).divideScalar(3);
        assert.ok(center.distanceTo(point(a.center)) < .00001, a.mesh);
        assert.ok(normal.distanceTo(point(a.direction)) < .00001, a.mesh);
        assert.ok(uv.distanceTo(new Vector2(a.uv[0],1-a.uv[1])) < .00001, a.mesh);
    }
    console.log(`${key} GLTFLoader OK: ${anchors.length} clear axes, ${cloth.length} triangle / normal / flipped UV matches`);
}
