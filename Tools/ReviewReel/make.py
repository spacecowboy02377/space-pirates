"""Regenerate with python -B Tools/ReviewReel/make.py. Requires Pillow and local FFmpeg."""
import argparse
from bisect import bisect_right
import json
from pathlib import Path
import subprocess as sp
from tempfile import TemporaryDirectory, mkdtemp

from PIL import Image

from verify import (ROOT, SOURCES, MOVIE, SIZE, RATE, FF, OUTPUTS, SUMS, checksums, cut_path,
                    digest, inspect_cut, require, media_path, private_sources)
import plates as art

LOCK = 'Art/Locked/'
HULL = 'Art/Shipyard/Renders/'
QA = 'Evidence/QA/'
BRIDGE = 'Evidence/BridgeDeck/release/'
RAID = 'Evidence/Plunder/2026-12-29T08-45-28-641Z-B3Dr6w/'
DRAWS = [LOCK + name + '/Concept.jpg' for name in ('02_keelwing', '05_silk_knife', '10_shearwater')]
HULLS = [HULL + name + '_beauty.png' for name in ('02','05','10')]
GHOST = [HULL + '24_' + name + '.png' for name in ('beauty','bow','stern')]


def edit_list():
    shots=[]
    def cut(kind,frames,label,text,paths,start=0,samples=None):
        shots.append(dict(kind=kind,first=sum(s['frames'] for s in shots),frames=frames,label=label,
                          caption=text,sources=[paths] if isinstance(paths,str) else paths,
                          source_frame=start,samples=samples or [frames//2]))
    def flight(frames,text,path):
        cut('flight',frames,'Flight Test still',text,path)
    cut('open',96,'Original concept','Secondhand Ghost',LOCK+'24_secondhand_ghost/Concept.jpg')
    cut('fleet',141,'Original concepts → 3D hulls','Keelwing / Silk Knife / Shearwater',DRAWS+HULLS,samples=[33,111])
    cut('ghost',72,'3D hull','Secondhand Ghost',GHOST)
    cut('fx',75,'Effects test','Twin ion drives','Evidence/Wakes/24-helm.mp4',9,[51])
    flight(64,'Order a broadside.',QA+'Broadside.png')
    flight(66,'Intercept incoming fire.',BRIDGE+'09-Intercept.png')
    cut('fx',90,'Effects test','Hull breakup','Evidence/Wreckage/24-split.mp4',15,[52])
    flight(72,'Cut iron from an asteroid.',BRIDGE+'05-Cutting.png')
    flight(60,'Race a rival to the claim.',RAID+'03-contested-miner.png')
    flight(60,'Knock out their drive.',RAID+'05-disabled-captain.png')
    flight(66,'Board before they can repair it.',QA+'Prize-Boarding.png')
    cut('duel',75,'Animation test','Cutlass & sidearm','Evidence/Fencing/duel.webp',samples=[22])
    flight(81,'Take their crew or claim the bounty.',QA+'Prize-Terms.png')
    flight(72,'Give the captured ship a captain.',QA+'Prize-Prize.png')
    cut('end',78,'Flight Test still','Solar Cutthroats',QA+'Hull-24.png')
    paths=sorted({path for s in shots for path in s['sources']})
    return dict(title='Solar Cutthroats',fps=RATE,shots=shots,source_root=SOURCES,
                sha256={p:digest(media_path(ROOT,p)) for p in paths})


def snapshot(project, folder, picks):
    # Copy bytes, not hardlinks. A QA rewrite during selection must abort, never re-pin the edit.
    base = folder / SOURCES
    base.mkdir()
    for rel, wanted in picks.items():
        source = media_path(project, rel)
        dest = base / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        with dest.open('xb') as out:
            out.write(source.read_bytes())
        require(digest(dest) == wanted, f'Source changed during selection: {rel}')
        dest.chmod(0o444)


def render_shots(edit, folder):
    paths = private_sources(folder, edit['sha256'])
    return [dict(s, sources=[paths[rel] for rel in s['sources']]) for s in edit['shots']]


class Motion:
    # Stage source frames before the encoder starts: no overlapping FFmpeg processes.
    def __init__(self,shots,folder):
        self.reels={}
        for shot in shots:
            path=shot['sources'][0]
            if shot['kind']=='fx':
                first,count=shot['source_frame'],shot['frames']
                raw=folder/(path.stem+'.rgb')
                sp.run([*FF,'-i',path,'-map','0:v:0','-an','-vf',
                        f'trim=start_frame={first}:end_frame={first+count},setpts=PTS-STARTPTS',
                        '-fps_mode','passthrough','-pix_fmt','rgb24','-threads','1','-f','rawvideo',raw],check=True)
                require(raw.stat().st_size==count*SIZE[0]*SIZE[1]*3,'Unexpected effect format')
                self.reels[shot['first']]=raw
            elif shot['kind']=='duel':
                self.frames=[]; self.times=[]
                with Image.open(path) as sprite:
                    elapsed=0
                    for n in range(sprite.n_frames):
                        sprite.seek(n)
                        self.frames.append(sprite.convert('RGB'))
                        elapsed+=sprite.info['duration']
                        self.times.append(elapsed)
                require(elapsed*RATE==1000*shot['frames'],'Animation timing changed')

    def get(self,shot,i):
        if shot['kind']=='duel':
            return self.frames[bisect_right(self.times,1000*(i+.5)/RATE)]
        stride=SIZE[0]*SIZE[1]*3
        with self.reels[shot['first']].open('rb') as raw:
            raw.seek(stride*i)
            return Image.frombytes('RGB',SIZE,raw.read(stride))


def draw(shot,i,motion):
    t=i/(shot['frames']-1)
    kind,paths,text=shot['kind'],shot['sources'],shot['caption']
    if kind=='open':
        return art.opening(paths,t)
    if kind=='fleet':
        return art.fleet(paths,t)
    if kind=='ghost':
        return art.ghost(paths,t)
    if kind=='flight':
        return art.flight(paths[0],text,t)
    if kind=='fx':
        return art.effects(motion.get(shot,i),text,t)
    if kind=='duel':
        return art.duel(motion.get(shot,i),t)
    if kind=='end':
        result=art.ending(paths[0],t)
        return Image.blend(result, Image.new('RGB',SIZE),art.ease((t-.82)/.18))
    raise ValueError(kind)


def frames(shots,motion):
    # Dissolve only the bookends. Hard cuts keep test labels from bleeding into the live HUD.
    previous=None
    for s in shots:
        for i in range(s['frames']):
            im=draw(s,i,motion)
            if s['kind'] in ('fleet','ghost','end') and i<8:
                im=Image.blend(previous,im,art.ease((i+1)/8))
            yield im
        previous=im


def encode(shots,motion,path):
    args=[*FF,'-f','rawvideo','-pixel_format','rgb24','-video_size','1280x720','-framerate',str(RATE),
          '-i','pipe:0','-map','0:v:0','-an','-sn','-dn','-vf','scale=out_color_matrix=bt709:out_range=tv',
          '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:v','libx264',
          '-threads','2','-x264-params','threads=2:lookahead-threads=1:sync-lookahead=0',
          '-preset','medium','-crf','15','-pix_fmt','yuv420p','-g','60','-movflags','+faststart',
          '-metadata','title=Solar Cutthroats','-metadata','comment=Concept art, ship renders, Flight Test stills and isolated studies.',path]
    samples = {s['first']+i for s in shots for i in s['samples']}
    references = {}
    with sp.Popen(args,stdin=sp.PIPE) as proc:
        for number,frame in enumerate(frames(shots,motion)):
            require(frame.mode=='RGB' and frame.size==SIZE,'Unexpected output frame')
            if number in samples:
                references[number] = frame.convert('L')
            proc.stdin.write(frame.tobytes())
        proc.stdin.close()
        require(proc.wait()==0,'Video encode failed')
    return references


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--proof',action='store_true',help='Render inspection stills instead of the MP4')
    parser.add_argument('--cut',help='Create a fresh named cut inside ReviewReelFinal/Cuts')
    args=parser.parse_args()
    out = cut_path(args.cut)
    delivery = (SOURCES, *OUTPUTS, SUMS)
    if not args.proof and any((out/name).exists() for name in delivery):
        parser.error('Cut already exists. Use --cut with a fresh name; nothing was overwritten.')
    out.mkdir(parents=True,exist_ok=True)
    edit=edit_list()
    with TemporaryDirectory(dir=out) as work:
        work=Path(work)
        snapshot(ROOT,work,edit['sha256'])
        shots=render_shots(edit,work)
        motion=Motion(shots,work)
        if args.proof:
            proof=Path(mkdtemp(prefix='Proof-', dir=out))
            for n,s in enumerate(shots):
                for i in s['samples']:
                    draw(s,i,motion).save(proof/f'{n:02d}-{i:03d}.jpg',quality=95,subsampling=0)
            print('Inspection stills in',proof)
            return
        refs=encode(shots,motion,work/MOVIE)
        grid,edit['proof_luma_psnr_db']=inspect_cut(work,edit,refs)
        grid.save(work/'Contact.jpg',quality=95,subsampling=0)
        (work/'shots.json').write_text(json.dumps(edit,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
        (work/SUMS).write_text(checksums(work),encoding='ascii',newline='\n')
        for name in (*OUTPUTS, SUMS):
            (work/name).chmod(0o444)
        # Publish the selection first as the exclusive claim, the checksums last as completion marker.
        for name in delivery:
            require(not (out/name).exists(), f'Cut already contains {name}')
            (work/name).rename(out/name)
        print(out/MOVIE)


if __name__=='__main__':
    main()
