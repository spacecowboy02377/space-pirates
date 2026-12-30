"""Generate only private loader variants. No source edits in Playtest or Unity."""
from pathlib import Path
import sys

OUT=Path(__file__).resolve().parents[2]/'Evidence/SternGlass'
label=sys.argv[1];assert label.isidentifier() and label not in ('base','Red')
run=OUT/label;run.mkdir(exist_ok=True)
kind=sys.argv[2] if len(sys.argv)>2 else 'colour'
field={'colour':'emission','metal':'metallic','reflection':'smoothness'}[kind]
# Coordinates are the authored SCF2 sRGB emission signature (not albedo), then the trial pigment.
fits={'02':('.15 .25 .38','.20 .35 .51'),'05':('.09 .44 .5','.24 .51 .555'),'10':('.23 .11 .055','.43 .235 .115')}
cs=lambda v:', '.join(x+'f' for x in v.split())
flight='''      // Only the lit gallery panes, never a running lamp, ion nozzle or distant atlas.
      if(ship&&o.name==='Stern_window'&&mat.name==='window'&&family==='glass'&&mat.emissiveIntensity>0&&mat.emissive.getHex()){
'''
native='''            // SCF2 slots carry no material names. Match each locked near gallery's
            // authored sRGB emission before interning; dark or revised finishes pass through.
            if (key == "glass" && slot == 5)
                '''+field+''' = (path, emission.r, emission.g, emission.b) switch
                {
'''
for i,(id,(orig,value)) in enumerate(fits.items()):
    color=','.join(value.split())
    expression={'colour':f'mat.emissive.setRGB({color},T.SRGBColorSpace)','metal':'mat.metalness=.28','reflection':'mat.roughness=.42'}[kind]
    flight+=f"       {'else ' if i else ''}if(m===this.models['{id}']){expression};\n"
    change={'colour':f'new Color({cs(value)})','metal':'.28f','reflection':'.58f'}[kind]
    native+=f'                    ("Fleet/{id}", {cs(orig)}) => {change},\n'
flight+='      }\n'
native+='                    _ => '+field+'\n                };\n'
for filename,marker,insert in [('assets.js','      if(o.geometry.attributes.uv){',flight),('FleetMesh.cs','            var finish = Solar.Finish.Get(key, tint, metallic, smoothness, emission);',native)]:
    raw=(OUT/'base'/filename).read_text(encoding='utf-8');assert raw.count(marker)==1
    (run/filename).write_text(raw.replace(marker,insert+marker),encoding='utf-8',newline='\n')
