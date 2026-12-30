"""Independent end-to-end checks on the delivered, muted, real-time Flight take."""
import argparse
from pathlib import Path
import hashlib
import json
import subprocess
import re
import numpy as np
from PIL import Image

BASE = Path(__file__).resolve().parents[2] / 'Evidence/Underway'


def audit(root):
    movie, sheet = root / 'Underway.mp4', root / 'Contact.jpg'
    assert movie.is_file(), 'missing playable capture'
    assert sheet.is_file(), 'missing contact sheet'
    with Image.open(sheet) as im:
        assert im.width >= 1600 and im.height >= 800
        im.verify()
    take = json.loads((root / 'take.json').read_text(encoding='utf-8'))
    assert take['errors'] == [] and take['stage'] == 'Stage-M' and take['mode'] == 'Solo / Raid'
    for file, sha in take['source'].items():
        assert hashlib.sha256((BASE.parent / 'Builds/Stage-M' / file).read_bytes()).hexdigest() == sha
    stage = BASE.parent / 'Builds/Stage-M'
    manifest = json.loads((stage / 'flight-build.json').read_text(encoding='utf-8'))
    assert len(manifest)==take['verifiedFiles']>0
    for file, sha in manifest.items():
        assert hashlib.sha256((stage / 'Flight' / file).read_bytes()).hexdigest()==sha, file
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
    fired = next(s for s in hud if 'Battery' in s['log'])
    bomb = next(s for s in hud if 'Missile' in s['primary'] and 'Starboard' in s['berth'])
    hit = next(s for s in hud if 'Disabled' in s['detail'] and s['log'].startswith(s['target']+' • Hull hit'))
    boarded = next(s for s in hud if 'Boarding' in s['berth'] and 'boarded' in s['log'])
    finish = next(s for s in hud if 'Surrendered' in s['detail'])
    intent = next(i for i in take['inputs'] if i['action']=='down Space')
    before = next(s for s in reversed(hud) if s['ms']<intent['ms'])
    launch = next(s for s in hud if s['ms']>intent['ms'] and s['log'].startswith('Battery'))
    assert fired['ms'] < bomb['ms'] < intent['ms'] < launch['ms'] < hit['ms'] < boarded['ms'] < finish['ms']
    assert 'Missile' in before['primary']==launch['primary'] and before['berth']==bomb['berth']==launch['berth']
    rounds = lambda s:int(re.search(r'(\d+) rounds',s['readiness'])[1])
    hull = lambda s:int(re.search(r'(\d+)% hull',s['detail'])[1])
    assert rounds(before)-1==rounds(launch)==rounds(hit) and hull(before)==hull(launch)>hull(hit)
    distance = lambda s:int(s['dist'].split()[0])
    inbound = [s for s in hud if hit['ms']<=s['ms']<=boarded['ms']]
    assert max(map(distance,inbound))-distance(boarded)>46 and distance(boarded)<64
    stamps = dict(volley=fired,missileSelected=bomb,missileLaunched=launch,disabled=hit,boarded=boarded,surrender=finish)
    largest=int(np.argmax(np.diff(pts)))
    files=[movie,sheet,root/'take.json']
    if (root/'samples.json').is_file():
        files.extend(root/name for name in ('samples.json','Details.png','measurements.json'))
        with Image.open(root/'Details.png') as im:
            im.verify()
        evidence=json.loads((root/'measurements.json').read_text(encoding='utf-8'))
        assert all(abs(pts[c['frame']]-c['seconds']) < .00005 for c in evidence['crops'])
        assert evidence['drift']['relativePx']>15 and evidence['drift']['starPx']<5
    return {'duration':duration, 'wallMs':take['elapsedMs'],'verifiedStageFiles':len(manifest),
          'decoded': len(pts), 'distinctTransitions': len(changed)-1,
          'changesPerSecond': round((len(changed)-1)/duration,2), 'maxChangedGapMs': round(max(gaps)*1000,2),
          'p95IntervalMs': round(np.quantile(np.diff(pts),.95)*1000,2), 'largestIntervalMs':round(max(np.diff(pts))*1000,2),
          'largestGapSeconds':pts[largest:largest+2].tolist(), 'intervalsOverOneThirtieth':int(sum(np.diff(pts)>1/30)),
          'maxTimestampErrorUs':round(float(np.max(np.abs(pts-expected))*1e6),3),
          'fractionChangedP10MedianP90':np.quantile(fractions,[.1,.5,.9]).round(4).tolist(),
          'changesInEachFullSecond':np.histogram(pts[changed[1:]], bins=np.arange(int(duration)+1))[0].tolist(),
          'missileHullPct':[hull(before),hull(hit)],'missileRounds':[rounds(before),rounds(launch)],
          'approachMetres':[max(map(distance,inbound)),distance(boarded)],'firstObservedMs':{k:v['ms'] for k,v in stamps.items()},
          'sha256':{f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in files}}


if __name__ == '__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('take',nargs='?',default='.')
    parser.add_argument('--save',action='store_true')
    args=parser.parse_args()
    root=(BASE / args.take).resolve()
    assert root==BASE or root.parent==BASE
    report=json.dumps(audit(root),indent=2)+'\n'
    print(report)
    if args.save:
        (root / 'verification.json').write_text(report,encoding='utf-8')
