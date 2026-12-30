"""Sample unlabelled framebuffer captures, not the input colour swatches."""
import json
from pathlib import Path
import itertools
import numpy as np
from PIL import Image

folder=Path(__file__).resolve().parents[2]/'Evidence/Livery'

def rgb(name):
    return np.asarray(Image.open(folder/(name+'.png')).convert('RGB')).astype(int)

houses=rgb('houses'); height,width,_=houses.shape
# Left shoulder of each projected actor. Isolate the bright surface from its dark field.
colours=[]
for i in range(4):
    x=int((i+.469)*width/4); y=int(height/2-.17*width/7.36)
    patch=houses[y-14:y+14,x-11:x+11]
    signal=patch[patch.max(axis=2)>140]
    assert len(signal)>100, f'House {i+1}: dim enamel'
    colour=np.median(signal,axis=0).astype(int)
    assert np.ptp(colour)>=70, f'House {i+1}: washed out under ACES: {colour}'
    colours.append(colour)
print('PASS: four ACES house colours',[tuple(map(int,c)) for c in colours])
assert min(np.linalg.norm(a-b) for a,b in itertools.combinations(colours,2))>50

equal=rgb('equal-720')
tiles=[equal[y:y+90,x:x+100] for y in range(0,270,90) for x in range(0,400,100)]
different=lambda a,b: (np.abs(a-b).sum(axis=2)>=80)
pairs=[(int(different(a,b).sum()),i,j) for (i,a),(j,b) in itertools.combinations(enumerate(tiles),2)]
assert len(pairs)==66 and min(pairs)[0]>=18, min(pairs)
print(f'PASS: {len(pairs)} pairs from identical far-row pose, camera and lighting, at least {min(pairs)[0]} distinct 720p pixels')

report={'threshold':'sum of absolute RGB8 differences >= 80', 'same_pose_720p':{},'images':{}}
roster=json.loads((folder/'roster.json').read_text())
for rank in (0,1):
    same=[n for n,i,j in pairs if roster[i]['rank']==roster[j]['rank']==rank]
    report['same_pose_720p'][f'personal_rank_{rank}']={'pairs':len(same),'min_pixels':min(same)}
    print(f'PASS: {len(same)} same-rank pairs (rank {rank}), minimum {min(same)} changed pixels')

# The first 13 crops change ONLY the faction including mutiny. The last
# three change ONLY braid rank, right down to keeping the same body mesh.
def read_controls(name):
    controls=rgb(name)
    assert controls.shape==(360,400,3)
    return [controls[y:y+90,x:x+100] for y in range(0,360,90) for x in range(0,400,100)]

variants=read_controls('controls-720')
assert np.array_equal(variants[0],variants[13]), 'drifted control pose, exposure or crop'
control_groups={'rank':variants[13:],'crew':variants[:13],
                'officer':read_controls('controls-Officer-720')[:13],
                'captain':read_controls('controls-Captain-720')[:13]}
for group,images in control_groups.items():
    counts=[(int(different(a,b).sum()),i+1,j+1) for (i,a),(j,b) in itertools.combinations(enumerate(images),2)]
    assert min(counts)[0]>=12, (group,min(counts))
    key='braid' if group=='rank' else 'house_'+group
    report['same_pose_720p'][key]={'pairs':len(counts),'min_pixels':min(counts)[0]}
    print(f'PASS: {key}: same body and ID, {len(counts)} pairs, minimum {min(counts)[0]} changed 720p pixels')

data=json.loads((folder/'webgl.json').read_text())['results']
for shot in ('cabin-720','deck-720','cabin-1080','cabin-hdr','hbr-webgl'):
    changed=different(rgb(shot),rgb(shot+'-plain'))
    if shot=='hbr-webgl':
        assert changed.sum()>1600
    else:
        assert int(changed.sum())==sum(data[shot]['changed']) and min(data[shot]['changed'])>120
    m=data[shot]
    report['images'][shot]={'changed_pixels':int(changed.sum()),'added_draws':m['calls']-m['baseCalls'],
                           'added_triangles':m['triangles']-m['baseTriangles']}
    print(f'PASS: {shot}: {int(changed.sum())} changed pixels vs bare bodies')
(folder/'readability.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
