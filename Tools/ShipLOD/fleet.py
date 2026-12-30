"""The near pair is the only modelling input. No procedural ship regeneration."""
import io
import os
from pathlib import Path
import struct
import sys

for k in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[k] = '1'
sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Art/ShipLOD'
YARD = ROOT / 'Art/Shipyard'
# Keep local build.py ahead of Shipyard's unrelated source exporter.
sys.path.append(str(YARD))
import numpy as np
from PIL import Image
import exchange
from forge import PARTS, NAMES, DEST


def pair(key, distant=False):
    fleet, web = (ART/'Fleet', ART/'Web') if distant else (DEST, YARD/'Web')
    binary = (fleet/(key+'.bytes')).read_bytes()
    glb = (web/(key+'.glb')).read_bytes()
    assert binary[:8] == struct.pack('<4si', b'SCF2', int(key))
    mats, parts = exchange.parse_fleet(binary)
    doc, web_parts = exchange.parse_glb(glb)
    scene = doc['scenes'][doc['scene']]
    assert scene['name'] == NAMES[int(key)]
    nodes = doc['nodes']
    assert tuple(nodes[i]['name'] for i in scene['nodes']) == PARTS
    assert not any(set(n) & {'translation','rotation','scale','matrix'} for n in nodes)
    assert len(parts) == len(web_parts) == len(nodes)-7
    assert len(mats) == len(doc['materials'])
    offset = 28 + struct.unpack_from('<I', glb, 12)[0]
    for mat, record in zip(doc['materials'], mats):
        assert mat['extras']['finish'] == record[0]
        pbr = mat['pbrMetallicRoughness']
        assert np.allclose(pbr['baseColorFactor'][:3], exchange.linear(record[1]))
        if record[-1]:
            tx = doc['textures'][pbr['baseColorTexture']['index']]
            view = doc['bufferViews'][doc['images'][tx['source']]['bufferView']]
            start = offset + view['byteOffset']
            assert glb[start:start+view['byteLength']] == record[-1]
    for i, ((g,name,m,p,n,uv,t,f), (a,b,u,v,w)) in enumerate(zip(parts, web_parts)):
        assert nodes[i+7] == {'name':name,'mesh':i} and i+7 in nodes[PARTS.index(g)]['children']
        assert doc['meshes'][i]['primitives'][0]['material'] == m
        assert np.array_equal(a,p*[-1,1,1]) and np.array_equal(b,n*[-1,1,1])
        assert np.array_equal(v,t*[-1,1,1,1]) and np.array_equal(w,f[:,[0,2,1]])
        assert np.array_equal(u[:,0],uv[:,0]) and np.array_equal(u[:,1],1-uv[:,1])
    return mats, parts, [m['name'] for m in doc['materials']], (len(binary), len(glb))


def png(im):
    out = io.BytesIO()
    im.save(out, format='PNG', compress_level=9)
    return out.getvalue()


def bitmap(raw):
    return Image.open(io.BytesIO(raw)).convert('RGB')


def pieces(f):
    """Find disjoint consecutive index ranges (the exporter has hard seams)."""
    end = np.maximum.accumulate(f.max(axis=1))
    start = np.minimum.accumulate(f.min(axis=1)[::-1])[::-1]
    for faces in np.split(f, np.flatnonzero(end[:-1] < start[1:])+1):
        begin = int(faces.min())
        yield slice(begin, int(faces.max())+1), faces.astype(np.int32)-begin
