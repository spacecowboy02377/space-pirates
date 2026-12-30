"""Tie both plate inputs and the production LOD proof back to the actual two-format files."""
import json
from statistics import mean
from prepare import ROOT, LAB, OUT, RIG, SHA, PATCH
from study import ANCHORS, parts_at, cloth, ladders, crop, np
from joints import touch


def read(path):
    return json.loads((OUT / path).read_bytes())


def check_models(key, tier, measurements, production):
    far = tier == 'far'
    scf, glb = ('Art/ShipLOD/Fleet', 'Art/ShipLOD/Web') if far else ('Unity/Assets/Resources/Fleet', 'Art/Shipyard/Web')
    assert measurements['proposal'] == production[tier], (key, tier, 'stale LOD proof')
    crossings = {}
    for label, root in [('existing', ROOT), ('proposal', LAB)]:
        stats = measurements[label]
        for folder, suffix, name in [(scf, '.bytes', 'scf2'), (glb, '.glb', 'glb')]:
            asset = root / folder / (key + suffix)
            assert SHA(asset) == stats[name + '_sha256'], (asset, 'stale comparison')
        rows = parts_at(root, key, far)
        canvas = np.concatenate(list(cloth(rows).values()))
        crossings[label] = sum(touch(t, crop(canvas, c[0], c[-1], .065))
                               for _, _, bank in ladders(rows) for c, _, t in bank)
    assert crossings['proposal'] == 0
    assert len(measurements['projections']) == 27 and measurements['min_iou'] > .95
    return crossings


def summary(tier, direct, production, joints, sights):
    safety = read('safety-' + tier + '.json')
    tests = [direct[k][tier] for k in ANCHORS]
    costs = {v: {field: sum(test[v][field] for test in tests) for field in
                 ('triangles', 'vertices', 'draws', 'mesh_bytes', 'scf2_bytes', 'rgba8_base_bytes')}
             for v in ['existing', 'proposal']}
    crossings = {k: check_models(k, tier, direct[k][tier], production[k]) for k in ANCHORS}
    banks = [b for k in ANCHORS for b in joints[k][tier]['metrics']]
    scenarios = [safety[k]['candidate'] for k in ANCHORS]
    return dict(shrouds_hitting_cloth=crossings, banks=len(banks), shrouds=sum(b['stays'] for b in banks),
                levels=sum(b['rows'] for b in banks), bays=sum(b['bays'] for b in banks),
                cost=costs, triangle_change_pct=round((costs['proposal']['triangles']/costs['existing']['triangles']-1)*100,5),
                shots=sum(sum(r['counts'].values()) for r in scenarios),
                control_contacts=sum(len(safety[k]['control']['contacts']) for k in ANCHORS),
                proposed_contacts=sum(len(r['contacts']) for r in scenarios),
                sight_samples=sum(sights[k][tier]['sight_lines'] for k in ANCHORS),
                walk_margin_m=min(r['walk_margin_m'] for r in scenarios),
                cloth_bound_m=min(r['canvas'][0]['bound_m'] for r in scenarios),
                phase_mean={v:mean(test['mean_phase_mae'][v] for test in tests) for v in ['existing','proposal']},
                coverage_min=min(t['min_iou'] for t in tests),coverage_mean=mean(t['mean_iou'] for t in tests))


def main():
    direct=read('direct-comparison.json'); production=read('bench/Art/ShipLOD/metrics.json')['hulls']
    joints=read('joints.json'); sights=read('sights.json'); replay=read('replay.json')
    assert set(production)==set(direct)==set(ANCHORS)
    pairs=[p for k in ANCHORS for p in production[k]['projections']]
    lod=dict(projections=len(pairs), coverage_min=min(p['coverage_iou'] for p in pairs),
             coverage_mean=mean(p['coverage_iou'] for p in pairs), max_common_sail_mae=max(p['sail_rgb_mae'] for p in pairs))
    assert lod['projections']==108 and lod['coverage_min']>.95 and lod['max_common_sail_mae']<8
    tiers={tier:summary(tier,direct,production,joints,sights) for tier in ('near','far')}
    paths=['direct-comparison.json','bench/Art/ShipLOD/metrics.json','Distance.png','Load-paths.png',
           'joints.json','replay.json','safety-near.json','safety-far.json','sights.json','traces.json.gz','loader.json',
           *[k+'-comparison.png' for k in ANCHORS]]
    result=dict(patch_sha256=SHA(PATCH),rig_before=SHA(ROOT/RIG),rig_after=SHA(LAB/RIG),
                tiers=tiers,proposed_lod=lod,cuts=replay['hits'],
                animated_panels=sum(len(t['moved']) for t in replay['tests'].values()),
                evidence_sha256={path:SHA(OUT/path) for path in paths})
    (OUT/'receipt.json').write_text(json.dumps(result,indent=2,allow_nan=False)+'\n')
    print(json.dumps(dict(tiers=tiers,lod=lod),indent=2))


if __name__=='__main__':
    main()
