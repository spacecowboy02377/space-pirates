"""Verify a silent Last Salvo take without running any game client."""
import argparse
from itertools import groupby
import json
from pathlib import Path
import subprocess

import numpy as np
from PIL import Image
from film import BASE, HERE, LABEL, digest, verify_game


def verify_player(root, packet):
    proof = json.loads((root/'receipt.json').read_bytes())
    assert proof['stage'] == packet['stage'] == LABEL
    assert proof['ok'] and not proof['practice'] and not packet['practice']
    assert packet['mode'] == 'Solo / Raid' and not packet['errors']
    assert 'CINEMA' in packet['quality'].upper() and proof['clean']
    assert proof['observations'] == digest(root/'take.json')
    assert proof['recorder'] == digest(HERE/'helm.mjs'), 'use matching recorded choreography'
    assert proof['source'] == verify_game()
    owner, = proof['hosts']
    assert owner['stoppedByHarness'] and owner['portReleased'] and owner['saves'] == 'disposable'
    assert len(owner['servedSha256']) == 3
    for route, actual in owner['servedSha256'].items():
        name = route.lstrip('/') or 'index.html'
        assert actual == proof['source']['player']['Flight/' + name]


def action(take):
    world = take['world']
    assert len(world) > 500 and world[0]['ms'] < 125
    assert world[-1]['ms'] > take['elapsedMs'] - 260
    assert all(a['t'] <= b['t'] and a['ms'] <= b['ms'] for a,b in zip(world, world[1:]))
    initial = world[0]
    assert initial['design'] == take['design']
    assert initial['enemy'] == initial['lock'] and initial['mode'] == 0 and initial['hull'] == 100
    assert abs((world[-1]['t']-initial['t'])/30 - (world[-1]['ms']-initial['ms'])/1000) < .15, 'battle clock drift'
    assert all(len({r[k] for r in world}) == 1 for k in ['enemy','rival','ship','design','hand'])
    victim, hand, own = initial['enemy'], initial['hand'], initial['ship']
    shots = sorted(set(tuple(shot) for row in world for shot in row['bolts']))
    assert [s[1:] for s in shots] == [(4,victim,1), (0,victim,5), (0,victim,1), (0,victim,1), (1,victim,1)]
    crew = [e for e in take['events'] if e['ship'] == own and e['who'] == hand]
    fire = [e for e in crew if e['kind'] in ('cannon','laser','missile','bullet')]
    hits = [e for e in crew if e['kind'] == 'impact' and e['text'].endswith(' hit')]
    assert [f['kind'] for f in fire] == ['laser','cannon','cannon','cannon','missile']
    assert len(hits) == len(fire) and 'ForeSail hit' in hits[1]['text']
    assert all(f['frame'] < h['frame'] for f,h in zip(fire,hits))
    assert min(f2['frame']-f1['frame'] for f1,f2 in zip(fire[1:],fire[2:])) >= 108
    for shot, launch, hit in zip(shots, fire, hits):
        index, kind, target, area = shot
        first = next(s for s in world if any(b[0]==index for b in s['bolts']))
        assert launch['frame'] <= first['t'] <= launch['frame']+3 < hit['frame']
        assert first['station'] == ('Helm' if kind==4 else 'Starboard 1')
        assert first['zone'] == area and first['lock'] == victim == target
    assert all(s['lock']==victim for s in world if s['t']<hits[-1]['frame'])
    presses = [k for k in take['inputs'] if k['action'] == 'down Space']
    assert len(presses) == len(fire)
    assert all(-30 <= f['ms']-i['ms'] < 200 for f,i in zip(fire,presses))
    assert not any(i['action'] == 'down v' for i in take['inputs'])
    hull = [v for v,_ in groupby(s['hull'] for s in world)]
    ammo = [v for v,_ in groupby(s['ammo'] for s in world)]
    assert hull == [100,58,34,10,0] and ammo == [70,69,68,67,66]
    tear = next(s for s in world if any(area==5 and loss==24 for num,area,loss in s['wounds']))
    assert tear['hull'] == 58 and tear['ammo'] == 69
    disabled = next(s for s in world if s['mode'] == 1)
    assert disabled['hull'] == 10 and disabled['ammo'] == 67
    death = next(s for s in world if s['mode'] == 3)
    assert death['station'] == 'Helm' and death['hull'] == 0 and world[-1]['mode'] == 3
    assert world[-1]['t']-death['t'] >= 120
    boom, = [e for e in take['events'] if e['ship']==victim and e['kind']=='explosion']
    assert boom['frame'] == hits[-1]['frame'] and boom['text'].endswith(' split apart')
    loot, = [e for e in take['events'] if e['ship']==own and e['text'].startswith('Salvaged ')]
    assert loot['kind']=='ore' and loot['frame']==boom['frame']
    assert tear['t'] < disabled['t'] < boom['frame'] <= death['t']
    approach = [s['distance'] for s in world if s['t'] <= tear['t'] and s['lock']==victim]
    assert max(approach)-min(approach) > 67 and min(approach) < 80
    return dict(ship=initial['design'], opponent=initial['rival'], firstTick=initial['t'], lastTick=world[-1]['t'],
                samples=len(world), rangeMetres=[max(approach),min(approach)], hullPct=hull, ammo=ammo,
                impacts=[dict(launchedMs=f['ms'], seenMs=h['ms'], event=h['text'], ticks=h['frame']-f['frame'])
                         for f,h in zip(fire,hits)], tearMs=tear['ms'], disabledMs=disabled['ms'], splitMs=death['ms'])


def audit(root):
    take = json.loads((root/'take.json').read_bytes())
    verify_player(root, take)
    story = action(take)
    movie, sheet = root/'Last-Salvo.mp4', root/'Contact.jpg'
    with Image.open(sheet) as im:
        assert im.width >= 1600 and im.height >= 800
        im.verify()
    info = json.loads(subprocess.check_output(['ffprobe', '-v', 'error', '-show_streams', '-show_format',
                                               '-of', 'json', str(movie)]))
    stream, = info['streams']
    assert (stream['codec_name'], stream['pix_fmt'], stream['width'], stream['height']) == ('h264', 'yuv420p', 1920, 1080)
    duration = float(info['format']['duration'])
    assert 20 <= duration <= 40 and abs(duration - take['elapsedMs'] / 1000) < .18, 'must match wall time'
    assert take['capture']['canvas'] == [1920, 1080] and take['capture']['audioTracks'] == 0
    pts = np.array(json.loads(subprocess.check_output(['ffprobe', '-v', 'error', '-select_streams', 'v',
                    '-show_entries', 'packet=pts_time', '-of', 'json', str(movie)]))['packets'])
    pts = np.sort([float(p['pts_time']) for p in pts])
    # The first real frame may arrive just after the end of the encoder leader. Do not retime it.
    expected = np.asarray(take['sourcePts'])-take['leaderMs']/1000
    assert len(pts)==len(expected) and np.max(np.abs(pts-expected)) < .00005, 'PTS changed'
    assert 0 <= pts[0] < .05 and np.all(np.diff(pts)>0)
    assert np.max(np.diff(pts)) < .085, 'capture stall'
    # Count changes in the scene, avoiding small codec noise and using elapsed PTS, not nominal frame rate.
    cmd = ['ffmpeg', '-nostdin', '-v', 'error', '-xerror', '-i', str(movie), '-vf',
           'scale=320:180:flags=area,format=gray', '-enc_time_base', 'demux', '-fps_mode', 'passthrough', '-f', 'rawvideo', '-']
    frames = np.frombuffer(subprocess.check_output(cmd), dtype=np.uint8).reshape(-1, 180, 320)
    assert len(frames) == len(pts)
    changed = [0]
    fractions = []
    for i, frame in enumerate(frames):
        if not i:
            continue
        delta = np.abs(frame.astype(np.int16) - frames[i-1])
        fractions.append(float((delta >= 4).mean()))
        if fractions[-1] >= .003:
            changed.append(i)
    gaps = np.diff(np.r_[pts[changed], duration])
    assert max(gaps) < .12 and min(np.histogram(pts[changed[1:]], bins=np.arange(int(duration)+1))[0])>=40, 'too little distinct motion'
    assert np.min(frames.max(axis=(1, 2))) > 90, 'black frame'
    hud = take['hud']
    assert all(s['clean'] for s in hud) and len(hud) > duration*3
    assert len({i['ownName'] for i in hud}) == 1
    assert any('Salvaged ' in s['log'] and 'Helm' in s['berth'] for s in hud)
    assert any('ForeSail hit' in s['log'] and 'Starboard' in s['berth'] for s in hud)
    assert any('Missile' in s['primary'] and 'Starboard' in s['berth'] for s in hud)
    largest = int(np.argmax(np.diff(pts)))
    files = [movie,sheet,root/'take.json',root/'receipt.json']
    return {'action':story, 'duration':duration, 'wallMs':take['elapsedMs'],
          'decoded': len(pts), 'distinctTransitions': len(changed)-1,
          'changesPerSecond': round((len(changed)-1)/duration,2), 'maxChangedGapMs': round(max(gaps)*1000,2),
          'p95IntervalMs': round(np.quantile(np.diff(pts),.95)*1000,2), 'largestIntervalMs':round(max(np.diff(pts))*1000,2),
          'largestGapSeconds':pts[largest:largest+2].tolist(), 'intervalsOverOneThirtieth':int(sum(np.diff(pts)>1/30)),
          'maxTimestampErrorUs':round(float(np.max(np.abs(pts-expected))*1e6),3),
          'fractionChangedP10MedianP90':np.quantile(fractions,[.1,.5,.9]).round(4).tolist(),
          'changesInEachFullSecond':np.histogram(pts[changed[1:]], bins=np.arange(int(duration)+1))[0].tolist(),
          'sha256':{f.name:digest(f) for f in files}}


if __name__ == '__main__':
    if not __debug__:
        raise SystemExit('Use normal Python with checks enabled')
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('take')
    parser.add_argument('--save',action='store_true')
    args=parser.parse_args()
    root=(BASE / args.take).resolve()
    assert __debug__ and root.parent==BASE and root.name.startswith('take-')
    result = json.dumps(audit(root),indent=2)+'\n'
    receipt = root/'verification.json'
    if args.save:
        with receipt.open('x', encoding='utf-8', newline='\n') as dst:
            dst.write(result)
    elif receipt.is_file():
        assert json.loads(receipt.read_bytes()) == json.loads(result), 'result changed'
    print(result)
