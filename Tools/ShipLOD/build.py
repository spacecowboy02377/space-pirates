"""Rebuild only Art/ShipLOD from the locked runtime assets, one design at a time."""
import argparse
import sys
sys.dont_write_bytecode = True
from fleet import ART, NAMES, exchange, pair
from forge import Yard
from canvas import cloth
from atlas import bake, distant_canvas
from reduce import rigid


def build(key):
    materials, parts, names, _ = pair(key)
    yard = Yard(int(key))
    yard.paints[key+'_trim'] = bake(materials,parts)
    yard.materials['laminate'] = ('metal',(1,1,1),.39,.49,(0,0,0),key+'_trim')
    for row in parts:
        group,name,index = row[:3]
        mat = names[index]
        if name.startswith(('Curtain_','Colours_')):
            if mat not in yard.materials:
                texture = key+'_'+mat
                yard.materials[mat] = (*materials[index][:-1],texture)
                yard.paints[texture] = distant_canvas(mat,materials[index][-1])
            cloth(yard.batch(group,mat,name), row)
        else:
            # Keep the actual HDR emission and material for propulsion and cutter edges.
            finish = mat if mat in ('ion','blade') else 'laminate'
            if finish not in yard.materials:
                yard.materials[finish] = (*materials[index][:-1],'')
            rigid(yard.batch(group,finish), yard.design, mat, row)
    blocks = [(batch,*batch.finish()) for batch in yard.batches.values() if batch.f]
    for folder,ext,encoder in [('Fleet','.bytes',exchange.unity),('Web','.glb',exchange.web)]:
        path = ART / folder / (key+ext)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(encoder(yard,blocks))
    _, checks, _, sizes = pair(key,True)
    print(key, 'batches',len(checks),'tris',sum(len(b[-1]) for b in checks), 'bytes',sizes,flush=True)
    print('  ',{b[1]:len(b[-1]) for b in checks},flush=True)


if __name__=='__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('hulls', nargs='*', type=int)
    args = parser.parse_args()
    for n in args.hulls or NAMES:
        if n not in NAMES:
            parser.error('Expected 2, 5, 10 or 24')
        build(f'{n:02}')
