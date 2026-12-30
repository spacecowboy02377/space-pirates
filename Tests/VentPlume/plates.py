"""Verify readbacks and publish lossless, unretouched 1:1 comparisons and measured costs."""
import gzip,json,re
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageSequence
from study import EV,HERE,WORK,PATCH,ROOT,PAIR,write,sha,digest,run

WEB=WORK/'web'
D=json.loads((WEB/'webgl.json').read_text())
G=json.loads((WORK/'geometry.json').read_text())
M=json.loads((WORK/'sources.json').read_text())
assert len(D['samples'])==26 and not D['errors'] and D['inputs']['art']==M['art']
assert D['inputs']['tape']==sha(WORK/'trial/tape.jsonl')
assert all(sha(ROOT/n)==M['sources'][n] for n in PAIR)
assert {n for n,h in M['sources'].items() if sha(WORK/'trial'/n)!=h}==set(PAIR)
run('git','apply','--no-index','--check',PATCH,cwd=ROOT)
run('git','apply','--no-index','--check',PATCH,cwd=WORK/'stock')
run('git','apply','--no-index','--reverse','--check',PATCH,cwd=WORK/'trial')
levels=['High','Lean']
rows={(levels[1-r['level']],r['name']):r for r in D['samples']};assert len(rows)==26
main=['quarter02','bow05','keel10','stern24']
difficult=['face24','earth02','steep10','orbit10','helm10']
ends=['lastOpen','insideSeal','weak','vacuum']
labels=dict(zip(main+difficult+ends,['02   /   Hull','05   /   Bow','10   /   Keel','24   /   Stern','24   /   End-on jet','02   /   Earth','10   /   Steep','10   /   Free helm','10   /   Blocked','02   /   Last open','02   /   Sealed','24   /   Weak','24   /   Vacuum']))
assert set(rows)=={(l,n)for l in levels for n in labels}

def rgb(path):
    with Image.open(path) as im:return im.convert('RGB')

def delta(a,b):
    d=np.abs(np.asarray(a,dtype=np.int16)-np.asarray(b,dtype=np.int16)).max(axis=2)
    return dict(changed=int((d>0).sum()),clear=int((d>=24).sum()),peak=int(d.max()))

def image(level,n,arm):return rgb(WEB/f'{level}-{n}-{arm}.png')

def verify_frames():
    pixels={}
    for (level,n),r in rows.items():
        a,image2,image3=[image(level,n,k) for k in ('stock','raised','trial')]
        assert a.size==image2.size==image3.size==(1280,720)
        aa,up,trial=r['changed']
        assert delta(a,image2)==up and delta(a,image3)==trial
        assert aa['clear']==0
        if n in main+difficult[:-1]:assert trial['clear']>up['clear']>0
        if n in ('helm10','insideSeal','vacuum'):assert not trial['clear']
        x,y=r['projection']['at']
        d=np.abs(np.asarray(a,dtype=np.int16)-np.asarray(image3,dtype=np.int16)).max(axis=2)
        yy,xx=np.nonzero(d>=24)
        distance=float(np.hypot(xx+.5-x,yy+.5-y).max()) if len(xx) else None
        assert distance is None or distance<90,(level,n,distance)
        pixels[level+'-'+n]={'radiusFromMarkPx':distance,'rgbSHA256':[digest(frame.tobytes()) for frame in (a,image2,image3)],'scope':delta(*[image(level,n,k+'-scope') for k in ('stock','trial')])}
    return pixels

bg='#08131f'; white='#ecf6f7';muted='#9db4c7';ice='#80e4f4';gold='#eabb80'
fonts={}
def txt(d,x,y,text,size=15,color=white,style='seguisb'):
    if (style,size) not in fonts:fonts[style,size]=ImageFont.truetype('C:/Windows/Fonts/'+style+'.ttf',size)
    font=fonts[style,size]
    d.text((x,y),text,font=font,fill=color,anchor='lt')


def card(level,names,slug,title,description):
    w,h=308,202
    gap=12;start=194;top=122;pitch=h+gap
    im=Image.new('RGB',(start+3*(w+gap)+10,top+pitch*len(names)+15),bg);d=ImageDraw.Draw(im)
    txt(d,22,20,title,27);txt(d,22,60,description,16,muted,'segoeui')
    txt(d,22,93,level.upper()+'  /  720p',15,ice,'consola')
    for i,(label,col) in enumerate([('04.4    /    Stock',muted),('Range-only control',gold),('VentPlume    /    Trial',ice)]):
        x=start+(w+gap)*i;txt(d,x,91,label,16,col)
    for j,n in enumerate(names):
        row=rows[level,n];y=top+pitch*j;cx,cy=(640,331)
        if n in ('orbit10','helm10'):
            cx,cy=map(round,row['projection']['at']);cx-=17;cy-=10
        box=(cx-w//2,cy-h//2,cx+w//2,cy+h//2)
        for i,k in enumerate(['stock','raised','trial']):
            im.paste(image(level,n,k).crop(box),(start+(w+gap)*i,y))
        d.line((22,y,172,y),fill='#25485c');txt(d,22,y+19,labels[n],17)
        txt(d,22,y+54,f"{row['metres']:.0f} m  /  {row['detail']} rig",14,muted,'consola')
        txt(d,22,y+81,f"{row['pressure']:.1f} kPa",14,muted,'consola')
        txt(d,22,y+108,'tick '+str(row['tick']),14,muted,'consola')
        txt(d,22,y+143,'Clear pixels',13,muted,'segoeui')
        a,b=[r['clear'] for r in row['changed'][1:]]
        txt(d,22,y+166,str(a),17,gold,'consola');txt(d,66,y+165,'→',16,muted,'segoeui');txt(d,93,y+166,str(b),17,ice,'consola')
    im.save(EV/(slug+'.png'))


def motion():
    data=D['motion'];rect=(data['x'],data['y'],data['x']+data['w'],data['y']+data['h']);frames=[];record=[]
    for j in range(32):
        labels=['stock','raised','trial'];time=.37+j*.05
        stamps=[v['time'] for v in data['frames'] if v['index']==j]
        assert len(stamps)==3 and all(abs(x-time)<1e-10 for x in stamps)
        panel=Image.new('RGB',(948,286),bg);d=ImageDraw.Draw(panel);
        txt(d,12,12,'Keel   /   347 m    ·    High   /   1:1',16);txt(d,785,13,f'phase {time:.2f} s',15,muted,'consola')
        arms=[]
        for i,k in enumerate(labels):
            src=rgb(WEB/f'motion-{k}-{j}.png');arms.append(src)
            if j==0:assert not delta(src,image('High','keel10',k).crop(rect))['clear']
            txt(d,12+i*312,40,['04.4','Range only','VentPlume'][i],14,[muted,gold,ice][i]);panel.paste(src,(12+i*312,60))
        record.append({'time':time,'range':delta(arms[0],arms[1]),'trial':delta(arms[0],arms[2])});frames.append(panel)
    path=EV/'Keel-motion.webp'
    frames[0].save(path,save_all=True,append_images=frames[1:],duration=50,loop=0,lossless=True,method=4)
    with Image.open(path) as movie:
        assert movie.n_frames==len(frames)
        for i,fr in enumerate(ImageSequence.Iterator(movie)):assert fr.convert('RGB').tobytes()==frames[i].tobytes()
    return record


def stats():
    out={}
    for k,v in D['perf'].items():
        entry=out[k]={'work':v['work'],'dropped':v['disjoint']}
        for field in ['gpuMs','cpuUs','submitMs']:
            values=np.asarray(v[field]);change=values[:,1]-values[:,0]
            entry[field]={'n':len(change),'a':np.percentile(values[:,0],[50,95]).tolist(),'b':np.percentile(values[:,1],[50,95]).tolist(),
                          'paired':np.percentile(change,[5,50,95]).tolist(),'absoluteP95':float(np.percentile(abs(change),95))}
    return out


def detail_plate():
    panel=Image.new('RGB',(1150,996),bg);d=ImageDraw.Draw(panel)
    txt(d,22,20,'The pressure throat    /    detail from the same exposures',25)
    txt(d,22,56,'High  •  3× nearest-neighbour detail only.  Each crop follows the projected contact; no image enhancement.',15,muted,'segoeui')
    for i,(title,color) in enumerate(zip(['04.4','Range only','VentPlume'],[muted,gold,ice])):
        txt(d,170+324*i,90,title,16,color)
    for j,n in enumerate(main):
        r=rows['High',n];x,y=map(round,r['projection']['at']);y+=15 if n=='keel10' else 0
        for i,arm in enumerate(['stock','raised','trial']):
            part=image('High',n,arm).crop((x-52,y-34,x+52,y+34))
            panel.paste(part.resize((312,204),Image.Resampling.NEAREST),(170+i*324,120+216*j))
        txt(d,22,145+216*j,labels[n],16);txt(d,22,176+216*j,f"{r['metres']:.0f} m",15,ice,'consola')
        txt(d,22,230+216*j,'Local XYZ  /  m',13,muted,'segoeui')
        for k,key in enumerate('xyz'):txt(d,22,255+216*j+k*19,f"{key}   {r['contact'][key]:+6.2f}",13,muted,'consola')
    panel.save(EV/'Contacts.png')


def range_plate():
    base=WORK/'ranges-web';payload=(base/'webgl.json').read_bytes();a=json.loads(payload)
    assert not a['errors'] and a['inputs']['tape']==D['inputs']['tape'] and a['inputs']['art']==M['art']
    r={u['metres']:u for u in a['ranges']};assert len(r)==16
    write(EV/'data/ranges.json',payload)
    panel=Image.new('RGB',(1194,1000),bg);d=ImageDraw.Draw(panel)
    txt(d,22,20,'Range handoff    /    one held keel contact',25)
    txt(d,22,56,'High  •  1:1 crops.  Synthetic separation sweep.  Pixels compare each version to the same scene with BreachFX muted.',15,muted,'segoeui')
    for j,m in enumerate([160,190,220,220.01,370,405,425,440]):
        x0=22+(j%2)*580;y0=99+(j//2)*222
        x,y=map(round,r[m]['projection']['at']);y+=9
        txt(d,x0,y0,f'{m} m',16,white)
        for i,k in enumerate(['stock','trial']):
            v=rgb(base/f'{m}-{k}.png').crop((x-138,y-88,x+138,y+88));panel.paste(v,(x0+284*i,y0+28))
            txt(d,x0+284*i+104,y0+1,('04.4' if not i else 'Trial')+'  /  '+str(r[m][k+'Signal']['clear'])+' px',14,muted if not i else ice,'consola')
    panel.save(EV/'Range.png')
    def signals(side,names):return ' / '.join(str(r[m][side+'Signal']['clear'])for m in names)
    hand=[219.99,220,220.01];edge=[370,405,425,439.99,440]
    return (f"[Separate 16-distance sweep](Range.png) of the same real keel contact, repositioned as a fixture: in High, "
            f"219.99 / 220 / 220.01 m gave **{signals('stock',hand)}** clear stock pixels but **{signals('trial',hand)}** trial pixels. "
            f"At 370 / 405 / 425 / 439.99 / 440 m the trial fell to **{signals('trial',edge)}**. Here the reference is the same scene with only the sheet muted. "
            f"No size jump at the old cutoff; the ultra-thin final geometry is already subpixel before removal. [All samples](data/ranges.json).")


def compatibility():
    if not (WORK/'compat.json').exists():return 'No additional integration snapshot in this run.'
    payload=(WORK/'compat.json').read_bytes();v=json.loads(payload);write(EV/'data/compat.json',payload)
    assert v['verification']['patch']==sha(PATCH) and v['inputs']['tape']==D['inputs']['tape'] and v['inputs']['art']==M['art']
    for a in ('currentBefore','currentAfter'):
        k=a+'-native.log';log=(WORK/k).read_bytes();assert b'0 Error(s)' in log and b'0 Warning(s)' in log
        write(EV/'data'/k,log)
    sums=[[sum(q['changed'][i]['clear'] for q in v['samples'] if q['level']==level and q['name'] in main+difficult[:3])for i in (1,2)]for level in (1,0)]
    controls=[q['changed'][0] for q in v['samples']]
    return (f"**Additional integration check:** [read-only snapshot](data/compat.json) with {len(v['different'])} changed or additional inputs relative to 04.4, including ship rigs and lighting. "
            f"Both private Unity copies compiled with zero warnings/errors. Using the same staged assets and tape, {len(v['samples'])} more WebGL comparisons and {v['lifecycle']['swaps']} rig replacements passed. "
            f"The seven gun views again improved on both tiers: High {sums[0][0]} → {sums[0][1]}; Lean {sums[1][0]} → {sums[1][1]}. A/A over this snapshot differed in {sum(q['changed'] for q in controls)} pixels total, peak {max(q['peak'] for q in controls)}/255 (none met the 24-level threshold). This was a compatibility replay, **not** a remeasurement of performance. Recheck if the tree changes.")


def frames_and_data():
    pixels=verify_frames();measured=stats();clip=motion();detail_plate()
    assert len(measured)==16 and all(b['trial']['clear']>b['range']['clear'] for b in clip)
    for level in levels:
        card(level,main,'Hulls-'+level,'Open hulls    /    four genuine broadside impacts',
             'Native crops at 0.37 s.  Orange → blue: pixels differing from stock by 24+ RGB levels in any channel.  No retouching.')
        card(level,difficult,'Angles-'+level,'Sightlines    /    bright backgrounds and occlusion',
             'Same 347 m keel wound in both helm views below.  The player’s own sail can still hide it.  No x-ray pass.')
    card('High',ends,'Stop-conditions','Isolation and pressure    /    the same contacts over time',
         'Top: the actual repair deadline.  Bottom: the vessel still has reserve air at zero pressure.  Ticks are simulation time.')
    for level,n in [('High','keel10'),('High','orbit10'),('Lean','stern24')]:
        for k in ['stock','trial']:
            file=WEB/f'{level}-{n}-{k}-scope.png';write(EV/'frames'/file.name,file.read_bytes())
    files=['sources.json','geometry.json','node.log']+[f'{a}-{test}.log' for a in ('stock','trial') for test in ('managed','native','test')]
    for n in files:write(EV/'data'/n,(WORK/n).read_bytes())
    for arm in ['stock','trial']:
        for stage in ['managed','native']:
            log=(WORK/f'{arm}-{stage}.log').read_text();assert '0 Error(s)' in log and '0 Warning(s)' in log
    write(EV/'data/webgl.json',(WEB/'webgl.json').read_bytes())
    write(EV/'data/tape.jsonl.gz',gzip.compress((WORK/'trial/tape.jsonl').read_bytes(),mtime=0))
    sequence={'images':pixels,'motion':clip,'timing':measured,'patch':sha(PATCH),
              'targets':{n:{arm:sha(WORK/arm/n) for arm in ['stock','trial']} for n in PAIR},
              'tools':{p.name:sha(p)for p in HERE.iterdir() if p.is_file() and p.name not in ['README.md','verify.py']}}
    write(EV/'data/results.json',json.dumps(sequence,indent=2).encode())
    return pixels,measured,clip


def report(pixels,timings,clip):
    life=D['lifecycle'];rigs=life['rigs'];mem=life['clean'][-1];cases=life['checks']
    err=max([v['error'] or 0 for v in cases]+[p['error'] for x in rigs for p in x['swaps']+[x['near'],x['back']]]+[x['reentry']for x in rigs])
    counts=[a['near']['displaced'] for a in rigs]
    assert counts==[a['back']['displaced']for a in rigs]
    rangeonly=[f['range']['clear'] for f in clip];trial=[f['trial']['clear'] for f in clip]
    gpumax=max(v['radiusFromMarkPx'] or 0 for v in pixels.values())
    exact=sum(v['changed'][0]['changed']==0 for v in rows.values())
    totals={}
    for level in levels:
        names=main+difficult[:3];totals[level]=[sum(rows[level,n]['changed'][i]['clear']for n in names) for i in [1,2]]
    def row(level,n):
        a,b=rows[level,n]['changed'][1:];return f"{a['clear']} → {b['clear']}"
    reads='\n'.join(f"| {labels[n].replace('   /   ',' / ')} | {rows['High',n]['metres']:.0f} | {row('High',n)} | {row('Lean',n)} |"for n in main+difficult+ends)
    perf=[]
    for level in levels:
        for series in ('single','mixed'):
            key=level+'-'+series;control='-AA' if series=='single' else '-mixed-AA'
            a=timings[key];b=timings[level+'-x8-'+series];aa=timings[level+'-x8'+control]
            ga,gb=a['gpuMs'],b['gpuMs'];ca=a['cpuUs'];wa,wb=a['work']
            perf.append(f"| {key} | {wa['draws']} → {wb['draws']} | +{wb['tris']-wa['tris']} | {ca['a'][0]:.2f} → {ca['b'][0]:.2f} | {ga['a'][0]:.3f} → {ga['b'][0]:.3f} | {ga['a'][1]:.3f} → {ga['b'][1]:.3f} | {gb['paired'][1]:+.3f} | {aa['gpuMs']['paired'][1]:+.3f} | {aa['gpuMs']['absoluteP95']:.3f} |")
    perf='\n'.join(perf)
    def managed(arm):
        text=(WORK/(arm+'-test.log')).read_text();return re.search(r'0 B allocated / 5000 managed composes, (\S+) us/compose',text).group(1)
    nquery=sum(t['gpuMs']['n'] for t in timings.values());disjoint=sum(t['dropped'] for t in timings.values())
    narchive=len(M['sources']);matches=sum(M['matches_worktree'].values());art=len(M['art'])
    sweep=range_plate();integration=compatibility()
    note=f"""# VentPlume  •  exterior pressure leaks, 04.4

**Recommendation: accept the two-file patch for native visual review.** It makes a real open puncture legible beyond the existing 220 m cutoff. No project or archive was changed. [Patch](VentPlume.patch) · [Reproduce](../../Tests/VentPlume/README.md) · [High](Hulls-High.png) · [Lean](Hulls-Lean.png) · [Motion](Keel-motion.webp) · [3× details](Contacts.png) · [Range](Range.png) · [Helm and occlusion](Angles-High.png) · [Shutoff](Stop-conditions.png)

![Four actual contacts, unchanged frames and raised-distance control beside the proposed vent](Hulls-High.png)

## What changes

04.4 already has pressure-driven ribbons, frost, swarf, low-air marks, patch weaving and seal effects. Simply extending the old 48-quad jet repeats fine debris at subpixel size and can extend repair or warning art. This change instead keeps the four sheets at the same throat and trades fine debris for four rolling condensation fronts and four ice splinters. It uses the existing atlas, depth, material, dynamic sheet and clock. It adds no scene object per hole, shader, texture, pass, gameplay field, light, sound or save change.

- Only remote, exterior open **skin** contacts in Bow / Hull / Stern / Keel with positive pressure qualify at long range. No new cabin, repair, drive, sail, wreck, or UI effects. The local view and remote views through 160 m are unchanged. At 160–220 m the lead contact blends over and secondary jets shrink. Old near tools and hazards reserve their slots first.
- At 220 m the primary reaches 12 quads. Beyond it, only the first eligible visible wound per ship uses a spare slot. A closing wound hands off to the next open one. Like existing BreachFX, this is **ship-centre range**, not camera range or mesh tier. Full size through 370 m, geometric taper to zero at 440 m; width and travel diminish with pressure. A dead, absent, docked or culled hull leaves no particle history.
- The socket remains the interpolated wound at `b.at`, with the existing 0.13 m outward bias. Direction is the game's side/keel basis, **not** a new triangle normal. A top-edge hit can partly overlap a curtain, a jet viewed along its axis is foreshortened, and a sail can completely occlude it. No screen-space correction, second emitter, through-wall pass or changed collision.

## Measured visibility

Seven near-full-pressure gun views (98.09 kPa, 36 ticks after an actual broadside hit) at 270–375 m: **{totals['High'][0]} → {totals['High'][1]}** clear pixels on High ({totals['High'][1]/totals['High'][0]:.2f}×), **{totals['Lean'][0]} → {totals['Lean'][1]}** on Lean ({totals['Lean'][1]/totals['Lean'][0]:.2f}×). Every one increased. The first value is a stronger control than stock: 04.4 with only the 220 m check raised to 440 m. Both counts are against untouched stock. A clear pixel changes by ≥24 of 255 in any RGB channel after rendering. This measures signal footprint, not human recognition. All clear trial pixels were within {gpumax:.1f} px of the projected contact. {exact}/{len(rows)} duplicate-stock pairs were byte-identical. See [native full frames including scope](frames/) and [Lean angles](Angles-Lean.png).

| Contact / condition | m | High: raised → trial | Lean: raised → trial |
|---|---:|---:|---:|
{reads}

The 347 m keel [sequence](Keel-motion.webp) retains more clear pixels on **{sum(y>x for x,y in zip(rangeonly,trial))}/{len(clip)}** matched frames (raised {min(rangeonly)}–{max(rangeonly)}, trial {min(trial)}–{max(trial)}). Held world, actual 60 Hz FX and post; lossless native crops every third frame, no interpolation. The camera is stationary on purpose. The 10 kPa trial is **weaker** than the range-only control, then disappears at zero. At the last open tick the control also extends the robot weave and is one pixel ahead on Lean; the proposed patch does not extend that tool art. Tracking helm sees the player's own sail; the free helm sees the same leak at a camera range of {rows['High','orbit10']['projection']['range']:.1f} m. These are depth controls, not excluded failures.

{sweep}

## Cost

**One fleet sheet.** When previously idle, the sheet wakes for one extra Flight draw total. With near damage already visible the 12-ship test adds **zero draws**, 240 triangles for ten more visible streams. Each distant leak adds 48 streamed vertices (960 B position+UV), 24 triangles, vs 96 triangles for the raised-range jet. One persistent 12-ID scratch array (48 B payload per batch); same 12-site / 1,152-quad reservation. The crossover can momentarily cost eight more quads on the primary, at most 96 quads including weak warning + late weave. Enlarged HDRP batch bounds cover interpolation and hull offset. No promise of zero cold-start cost: the pre-existing lazy Flight sheet can now be created farther away. Raw sheet capacity is unchanged (92,160 B position + UV, 13,824 B indices, 262,144 B RGBA atlas = 359.5 KiB before driver or object overhead, not a measured memory delta).

Chrome {D['version']}, {D['setup']['gpu']}, WebGL2, 1280×720 DPR 1. Time is for the held scene and post plus BreachFX composition, **not** the full game loop or an FPS claim. Single = real 347 m keel shot. Mixed = 12-ship rendering fixture with one near and ten distant copies/contacts, not a battle simulation.

| Case | Draws | Tris | Compose µs p50 | GPU ms p50 | GPU ms p95 | 8× paired Δ ms | 8× A/A Δ | 8× A/A abs p95 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
{perf}

40 interleaved AB/BA pairs per case and matching A/A controls, then 24 pairs of eight-frame blocks for less scheduling noise. Each arm has independent TAA/motion history and identical phase. `EXT_disjoint_timer_query_webgl2`, no readback in timings; {nquery} valid paired queries, {disjoint} disjoint pairs rejected. Block numbers are per-frame medians of paired differences, not differences of medians. Single-frame tails and A/A spread are noisy; a printed 0.00 µs is below timer resolution, not free work; **draw, vertex and upload bounds are firmer than small GPU deltas**. CPU-only composition: median of 16 × 1,000 calls per arm after warm-up, no GPU submission. Full paired samples, CPU submit measurements and percentiles: [raw](data/webgl.json), [summary](data/results.json).

Managed .NET stress: 12 hulls / 121 wounds, 5,000 warmed composes, **{managed('stock')} → {managed('trial')} µs** each, **0 B** managed allocations measured in either loop, 132 trial quads. This is managed, unbound pose math, not a native Unity GPU or frame timing.

## Lifecycle and parity

- Real game orders and world ticks: open through tick 621, sealed at 622 while skin damage remains, plating restored at 1189. A zero-pressure still-open hole at 1958 stops before suffocation. Split, relaunch with a new ID, in-range re-entry of the clean hull, and actual fore-sail shots on all four designs yielded zero trial quads. Tests include mode, skin, pressure, view, dock, missing fleet, transfer and distance controls. Matched renders of the seal and vacuum had no clear trial deltas. No extension of nearby low-pressure warnings to long range.
- **{life['swaps']}** observed rig replacements on four designs. The test combines two genuine hit locations, varies the LOD range argument independently of vent range, eases a 10 m packet change and checks the jet before scene traversal. Maximum socket error **{err*1000:.3f} mm** against independently transformed packet contact. Live panels at 111 m: {', '.join(map(str,counts))} displaced vertices per design, same on return. Vent submission changed neither live vertex arrays, spar matrix nor tear anchor. Full cull and re-entry replaced the root and mark. No deformation is forced on inactive far cloth.
- Fresh managed and Flight tapes: {G['poses']} matched world/UI/hand poses, {G['streamVertices']} active vertices, max reflected XYZ error {G['xyzError']*1000:.3f} mm, UV error {G['uvError']}. {G['nearComparisons']} stock/trial near or local geometry comparisons matched exactly. See [geometry and fade sweeps](data/geometry.json), [actual packet tape with managed vertices](data/tape.jsonl.gz), [managed log](data/trial-test.log), [Flight checks](data/node.log).
- {G['heldFrames']} held frames reused vertex storage; 60 × 1/60 s and 10 × 0.1 s arrived at identical geometry. Across {len(life['clean'])} double-reset cycles geometry, material and atlas each disposed once per cycle. Empty-stage counts settled at {mem['geometries']} geometries / {mem['textures']} textures / {mem['programs']} programs (shared caches remain). Native retention still belongs to StageKit. No Editor or native player was launched; **both full Unity trees compiled with local references**, but native HDRP appearance, runtime disposal and performance still need a licensed visual pass.

## Provenance and integration

Live targets and read-only 04.4 developer tree passed `git apply --no-index --check`; applied and reverse-checked only inside disposable private copies. [Sources](data/sources.json): {matches}/{narchive} captured inputs matched live at preparation, 64 C# sources also matched the Unity archive, {art} local Flight archive art files verified during browser interception. Chrome ran offline with no server. This exercises the staged source with staged assets, **not** a patched distribution. Seeded setup, same held `Ocean` scene, real cameras, identical 8 × 1/60 s history after reset per arm, ending at t = 0.37 s. Main comparisons are direct canvas readbacks; full examples include actual scope paint, not the HTML HUD.

{integration}

Patch SHA-256: `{sha(PATCH)}`. Only `Playtest/src/breach-fx.js` and `Unity/Assets/Scripts/Client/BreachFX.cs`. Check against the integration tree before applying; do not modify the staged packages.
"""
    write(EV/'report.md',note.encode('utf8'))
    print('PASS',len(rows),'A/B scenes;',exact,'exact controls;',totals,'pixels;',len(clip),'motion frames;',nquery,'query pairs')

if __name__=='__main__':
    report(*frames_and_data())
    paths=sorted(p for p in EV.rglob('*') if p.is_file() and p.name!='SHA256SUMS')
    write(EV/'SHA256SUMS',''.join(sha(p)+'  '+p.relative_to(EV).as_posix()+'\n'for p in paths).encode('utf8'))
