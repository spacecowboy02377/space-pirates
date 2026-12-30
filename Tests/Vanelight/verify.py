"""Check paired proof captures, then assemble unscaled comparison crops."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence/Vanelight'
CHANGES = {'Playtest/src/hud.js', 'Docs/Field-guide.md', *(f'Unity/Assets/Scripts/Session/{name}.cs' for name in ('Instruments', 'Panels', 'Telemetry'))}


def digest(p):
    return sha256(p.read_bytes()).hexdigest()


def load(path, candidate):
    info = json.loads((path/'inputs.json').read_text('utf8'))
    assert not info['drift']
    assert set(info['changed']) == (CHANGES if candidate else set())
    assert info['patch'] == (digest(HERE/'candidate.patch') if candidate else None)
    screen = json.loads((path/'screen.json').read_text('utf8'))
    assert screen['mode'] == 'proof' and 'SwiftShader' in screen['adapter']
    assert not screen['errors'] and screen['exit'] == 0
    assert bool(screen['failures']) != candidate
    trace = {f['label']: f for f in screen['trace']}
    assert len(trace) == len(screen['trace'])
    assert {tuple(f['size']) for f in trace.values()} == {(1280,720),(800,500),(1024,768)}
    assert all(f['calls'] > 0 for f in trace.values())
    for key in ('north-helm','south-turn-2','south-aim','north-aim','first-watch-K','guide-trim','compact-800-helm','compact-800-aim','guided','card'):
        assert key in screen['shots']
    for label, sha in screen['shots'].items():
        pic = path / (label+'.png')
        assert digest(pic) == sha
        with Image.open(pic) as im:
            assert im.size == ((1280,720) if label == 'card' else tuple(trace[label]['size']))
            im.verify()
        if label != 'card':
            with Image.open(pic) as im:
                area = im.crop((int(.31*im.width),int(.28*im.height),int(.65*im.width),int(.67*im.height)))
                assert area.getcolors(1000) is None, f'Blank or incomplete WebGL frame: {pic}'
    for log, last in [('GunDirector','PASS vertical sights, shot life and locked helm'),('ArcSafety','PASS ArcSafety')]:
        assert (path/(log+'.txt')).read_text('utf8').rstrip().endswith(last)
    return info, screen, trace


def counts(path):
    rows = [json.loads(line) for line in path.read_text('utf8').splitlines()]
    formations = Counter((r['design'], r['seed']) for r in rows)
    assert len(formations) == 248 and set(formations.values()) == {10}
    assert len({(r['design'],r['seed'],r['kind'],r['mark']) for r in rows}) == len(rows)
    assert all(min(r['own'], r['target']) > 10 for r in rows)
    regions = Counter(('north' if r['latitude'] > 0 else 'south') + ('-starboard' if r['windX'] > 0 else '-port') for r in rows)
    assert len(regions) == 4
    aft = [r for r in rows if r['windX']*r['zero']['windSide'] < 0]
    assert aft and all(abs(r['bearing'])>90 for r in aft)
    returns = []
    for r in rows:
        z = r['zero']
        if z['contact']:
            continue
        for axis,observed in [('x','across'),('y','rise')]:
            v = r[axis]
            if abs(v) >= 3 and z[observed]*v > 3*abs(v):
                assert axis == 'x' and r['kind'] == 1
                assert z['atHint']*v < 0 and z['firstPass']*v < 0 and z['firstTick'] < z['ticks']
                returns.append(r)
    def stats(subset):
        return {k: sum(r[k]['contact'] for r in subset) for k in ('zero','trim')} | {'pairs':len(subset)}
    return dict(pairs=len(rows),formations=len(formations),turns=len(formations)*2,shots=len(rows)*2,
                by_flow=dict(regions),opposite_bow_and_sight=len(aft),late_guided_returns=len(returns),
                late_return_ranges=[min(r['range'] for r in returns),max(r['range'] for r in returns)],
                contacts={'all':stats(rows),'guided':stats([r for r in rows if r['kind']==1]),
                          'other':stats([r for r in rows if r['kind']!=1])})


def plate(paths, trace, output):
    width, height = 1176, 806
    image = Image.new('RGB',(width,height),'#081625')
    draw = ImageDraw.Draw(image)
    crops = []
    mint, gold, white, dim = '#7bffe8', '#f6c68b', '#f2f8fd', '#b0c5d6'
    def line(x,y,s,sz=17,color=white,bold=False):
        face='segoeuib.ttf' if bold else 'segoeui.ttf'
        font=ImageFont.truetype('C:/Windows/Fonts/'+face,sz)
        assert draw.textbbox((x,y),s,font)[2] < width-6
        draw.text((x,y),s,font=font,fill=color)
    def pair(label,box,y):
        for path,x in zip(paths,(36,604)):
            with Image.open(path/(label+'.png')) as src:
                crop=src.convert('RGB').crop(box)
            image.paste(crop,(x,y))
            crops.append(((x,y,x+crop.width,y+crop.height),crop.tobytes()))
    line(36,21,'VANELIGHT     /     SOLAR CUTTHROATS     •     FLIGHT',15,gold,True)
    line(36,47,'Wind at the helm, drift at the gun',33,white,True)
    line(36,101,'CURRENT  /  unlabelled trim',18,dim,True)
    line(604,101,'CANDIDATE  /  signed trim in metres',18,mint,True)
    for index,(hemisphere,turn,controls) in enumerate([('north','A','Right + Down'),('south','D','Left + Up')]):
        a=trace[hemisphere+'-helm']['speed'].split()[1]
        b=trace[hemisphere+'-turn-2']['speed'].split()[1]
        pos=142+index*93
        line(36,pos, f'{hemisphere.upper()}    /    Helm     •     {turn} turns toward the flow: SOL {a} to {b}',17,gold,True)
        pair(hemisphere+'-helm',(372,9,908,50),pos+30)
        pos=331+index*176
        line(36,pos,f'{hemisphere.upper()}    /    Battery     •     {controls}     •     same keys and moving ships',17,gold,True)
        pair(hemisphere+'-aim',(372,46,908,87),pos+30)
        pair(hemisphere+'-aim',(372,555,908,620),pos+74)
    draw.line((36,690,width-36,690),fill='#335163',width=1)
    line(36,706,'In both crossings, firing from centre missed. Firing with the shown trim made contact on both builds.',18,white,True)
    line(36,740,'The candidate changes what you can read, not how the round flies. Aft-facing sight directions can oppose the bow-up radar.',16,dim)
    line(36,768,'Unscaled HUD crops   /   offline WebGL replay   /   1280 × 720   /   stepped clock, not a performance sample',15,mint)
    image.save(output)
    with Image.open(output) as saved:
        assert all(saved.crop(box).tobytes()==pixels for box,pixels in crops)


def main():
    arg = argparse.ArgumentParser(description=__doc__)
    arg.add_argument('current',nargs='?',default='current')
    arg.add_argument('candidate',nargs='?',default='candidate')
    arg.add_argument('--label',default='')
    opts = arg.parse_args()
    assert all(re.fullmatch('[a-z][a-z0-9-]{0,36}',s) for s in (opts.current,opts.candidate,opts.label or 'proof'))
    before, after = [EVIDENCE/s for s in (opts.current,opts.candidate)]
    origin,a,ta = load(before,False)
    info,b,tb = load(after,True)
    assert origin['baseline'] == info['baseline']
    assert a['assets'] == b['assets'] and a['shots']['card'] == b['shots']['card']
    assert len(a['trials']) == 2 and len(b['trials']) == 4 and a['trials'] == b['trials'][:2]
    assert all(not r['neutral']['contact'] and r['trimmed']['contact'] for r in b['trials'])
    assert {r['label'] for r in b['trials'] if 'taps' in r} == {'aft-48','aft-53'}
    assert a['bundle'] != b['bundle']
    for key in ('north-helm','south-helm','north-turn-2','south-turn-2','north-aim','south-aim','first-watch-K','guided'):
        for field in ('ship','target','frame','windX','windZ','vane','advice','reticle'):
            assert ta[key][field] == tb[key][field], (key,field)
    for name in ('crossings.jsonl','GunDirector.txt','ArcSafety.txt'):
        assert digest(before/name) == digest(after/name)
    evidence = counts(after/'crossings.jsonl')
    dest = EVIDENCE / opts.label
    if opts.label:
        dest.mkdir(exist_ok=False)
    output = dest/'comparison.png'
    plate((before,after),tb,output)
    result = dict(current=before.name,candidate=after.name,current_failures=len(a['failures']),candidate_failures=len(b['failures']),
                  webgl_captures=[len(a['shots'])-1,len(b['shots'])-1],matched_inputs=len(origin['baseline']),asset_count=len(a['assets']),
                  matched_trials=len(a['trials']),by_eye_nudges={r['label']:len(r['taps']) for r in b['trials'] if 'taps' in r},
                  patch_sha256=info['patch'],crossing_sha256=digest(after/'crossings.jsonl'),plate_sha256=digest(output),**evidence)
    (dest/'summary.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf8')
    print(json.dumps(result,indent=2))


if __name__ == '__main__':
    main()
