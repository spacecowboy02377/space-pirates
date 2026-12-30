"""Same-camera near-v-near and far-v-far. Also estimate static sampling sensitivity at 170px."""
from render import *
import fleet
from itertools import product


def model(root,key,far):
    # No re-export. Pair() checks both shipping formats before accepting their mesh.
    for module in (proof,fleet):
        module.ART=root/'Art/ShipLOD';module.DEST=root/'Unity/Assets/Resources/Fleet';module.YARD=root/'Art/Shipyard'
    return proof.Model(key,far)


def texture_delta(key,far):
    file=Path('Art/ShipLOD/Fleet' if far else 'Unity/Assets/Resources/Fleet')/(key+'.bytes')
    a,b=[parse_fleet((r/file).read_bytes())[0] for r in [ROOT,LAB]]
    assert len(a)==len(b)
    fractions=[]
    for x,y in zip(a,b):
        assert x[:-1]==y[:-1]
        if x[-1]==y[-1]:continue
        assert far and x[0]!='cloth'
        old,new=[np.asarray(fleet.bitmap(z[-1])) for z in (x,y)]
        assert old.shape==new.shape
        fractions.append(round(float((old!=new).any(2).mean()),7))
    return fractions


def sensitivity(raw):
    # Four possible half-pixel phases of a 2x2 grid. Not an engine/fps or temporal-AA claim.
    rgb=raw[:,:,:3];n=rgb.shape[0]//4;sample=rgb.reshape(n,2,2,n,2,2,3)
    phases=sample.mean((1,4));mean=phases.mean((1,3),keepdims=True)
    return round(float(np.abs(phases-mean).mean((1,3,4)).sum()/(raw[:,:,3].sum()/16)),6)


def review(key):
    images={}; table={}
    for level,far in [('near',False),('far',True)]:
        a,b=[model(root,key,far) for root in (ROOT,LAB)]
        if not far: cameras={name:proof.frame(direction,a.p) for name,direction in proof.VIEWS.items()}
        entries=[]; phases=[]
        directions=np.array([v for v in product([-1,0,1],repeat=3) if any(v)])
        extents=[(m.p@directions.T).max(0) for m in (a,b)]
        assert np.array_equal(*extents), (key,level,extents[0]-extents[1])
        assert a.stats['draws']==b.stats['draws'] and a.stats['rgba8_base_bytes']==b.stats['rgba8_base_bytes']
        assert a.stats['bounds_m']==b.stats['bounds_m']
        assert b.stats['triangles']<a.stats['triangles']*(1 if far else 1.025)
        assert b.stats['vertices']<a.stats['vertices']*(1 if far else 1.035)
        if far: assert b.stats['triangles']<12000 and b.stats['scf2_bytes']<800000
        for view,camera in cameras.items():
            old,new=[q.render(camera) for q in (a,b)]
            phases.append(dict(view=view,existing=sensitivity(old),proposal=sensitivity(new)))
            for size in proof.SIZES:
                x,y=proof.rescale(old,size),proof.rescale(new,size)
                entries.append(proof.assess(view,size,x,y))
                if view in ('Port','Chase'):
                    images[level,view,size]=[proof.picture(m) for m in (x,y)]
        soft={v:round(float(np.mean([z[v] for z in phases])),6) for v in ('existing','proposal')}
        stats=dict(existing=a.stats,proposal=b.stats,changed_atlas_fractions=texture_delta(key,far),
                   min_iou=min(z['coverage_iou'] for z in entries),mean_iou=round(float(np.mean([z['coverage_iou'] for z in entries])),6),
                   mean_phase_mae=soft,phases=phases,projections=entries)
        print(key,level,a.stats['triangles'],b.stats['triangles'],stats['min_iou'],stats['mean_iou'],soft,flush=True)
        table[level]=stats
    return table,images


def plate(panels):
    page=Image.new('RGB',(1664,1072),INK)
    label(page,(34,27),'SHIPYARD    /    STANDING RIGGING                                  04.4   •   DISTANCE CHECK',18,GOLD,'consola')
    label(page,(33,58),'At fleet scale',39,TEXT,'georgia')
    specs=[('near','Port',170,143),('far','Port',170,529),('far','Chase',170,915),('far','Port',80,1303),('far','Chase',80,1480)]
    for level,view,pix,x in specs:
        label(page,(x,124),f'{level.upper()}  /  {view.upper()}  /  {pix}px',15,SEA,'consola')
        for i,title in enumerate(('Existing','Proposed')):
            label(page,(x+i*(188 if pix==170 else 86),151),title,15,TEXT if i else DIM)
    for j,(key,images) in enumerate(panels.items()):
        y=178+j*201
        label(page,(31,y+56),key,37,GOLD,'georgia')
        words=NAMES[int(key)].split(' ')
        for v,word in enumerate(words):label(page,(29,y+109+v*23),word,16,TEXT)
        for level,view,pix,x in specs:
            for i,image in enumerate(images[level,view,pix]):
                page.paste(image,(x+i*(188 if pix==170 else 86),y+(180-image.height)//2))
    label(page,(32,1000),'CPU   /   identical cameras for both versions and tiers   •   4 × 4 coverage at 170 px   •   area filtered to 80 px',17,GOLD,'consola')
    label(page,(32,1031),'The near model carries stepped ratlines, paired deadeyes and lanyards. Only the load lines and Silk Knife’s short rail extensions remain at distance.',16,DIM)
    page.save(OUT/'Distance.png')


if __name__=='__main__':
    results={}; panels={}
    for k in ANCHORS:results[k],panels[k]=review(k)
    (OUT/'direct-comparison.json').write_text(json.dumps(results,indent=1,allow_nan=False)+'\n')
    plate(panels)
    for hull in results.values():
        for tier,stats in hull.items():
            assert len(stats['projections'])==27
            assert stats['min_iou']>.95
            q=stats['mean_phase_mae']
            assert q['proposal']<q['existing']*1.025, (tier,q)
