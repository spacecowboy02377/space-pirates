"""Check final composited pixels in the gap between the ships, not just mesh submission."""
from pathlib import Path
import numpy as np
from PIL import Image

folder = Path(__file__).resolve().parents[2] / 'Evidence/Grapnels'
for name in ('quiet', 'spread', 'latched', 'released'):
    with Image.open(folder / (name+'.png')) as image:
        assert image.size == (1440, 810)
        gap = np.asarray(image, dtype=np.int16)[320:465, 570:880, :3]
    r,g,b = gap.transpose(2,0,1)
    cable = (g>144) & (b>132) & (g-r>34)
    pulse = (r>195) & (g>124) & (b<160) & (r-b>60)
    pair = (cable[:70].any(axis=0) & cable[70:].any(axis=0)).sum()
    print(name, 'paired columns', pair, 'teal pixels', cable.sum(), 'amber pixels', pulse.sum())
    if name in ('quiet', 'released'):
        assert not cable.any() and not pulse.any(), 'ghost grapnels'
    else:
        assert pair>180 and cable.sum()<3600, 'missing or oversized lines'
        assert (50<pulse.sum()<850 if name=='spread' else not pulse.any()), 'pulse missing or persistent'
