"""Text-only layout guardrails, using the fonts selected by CanvasHud and build.mjs."""
from functools import lru_cache
import json
from pathlib import Path
import subprocess

from PIL import ImageFont

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
WINDOWS={'Georgia':'georgia.ttf','Bahnschrift':'bahnschrift.ttf','Consolas':'consola.ttf'}

@lru_cache(None)
def face(name,size):
    if name in WINDOWS:
        return ImageFont.truetype(WINDOWS[name],size)
    weight=400 if name=='ibm-plex-mono' else 600
    src=ROOT/'Playtest/node_modules/@fontsource'/name/'files'/f'{name}-latin-{weight}-normal.woff2'
    return ImageFont.truetype(src,size)


def length(text,font,size):
    # CJK may fall back to a different font. Count at least an em, not the
    # missing-glyph box width. This is a bound, not proof of installed glyphs.
    f=face(font,size)
    return sum(max(f.getlength(c),size if ord(c)>0x2fff else 0) for c in text)


def measure(report,tmp,env):
    maxima={}
    for op in report['draws']:
        width=length(op['text'],op['font'],op['px'])
        op['advance']=width
        if width>op['width']:
            report['issues'].setdefault('width: '+op['role'],f"{op['text']} {width:g}/{op['width']:g}")
        role=op['role']
        if role not in maxima or maxima[role]['width']-maxima[role]['advance']>op['width']-width:
            maxima[role]=op
    report['tightest']=maxima
    glyphs={px:{c:length(c,'ibm-plex-mono',px) for c in ''.join(map(chr,range(32,127)))+'›…'} for px in (13,14)}
    (tmp/'plex.json').write_text(json.dumps(glyphs),encoding='utf8')
    subprocess.run(['node',str(HERE/'scope.mjs')],cwd=tmp,env=env,check=True)
    report['flight']=json.loads((tmp/'flight.json').read_text('utf8'))
    for item in report['flight']:
        w,h=item['screenWidth'],item['screenHeight']
        if not item['match'] or not all(o['correct'] for o in item['markers']):
            report['issues'].setdefault('Flight identity',item['duel']+' / '+item['target'])
        if not item['separated']:
            report['issues'].setdefault('Flight markers overlap',f"{w}x{h}: {item['markers'][0]['text']}")
        if any(o['x']<o['width']/2 or w-o['x']<o['width']/2 for o in item['markers']):
            report['issues'].setdefault('Flight marker clipped',f'{w}x{h}')
        # style.css #dockbar and #readiness, for the desktop grid >=800 x 500.
        em=max(13,min(w*.0114,h*.02,20))
        px=max(11,.76*em)
        label=' '.join(item['duel'].upper().split())
        item['duelWidth']=max(386,min(.44*w,855))-2
        item['duelAdvance']=length(label,'ibm-plex-mono',px)+len(label)*px*.012
        if item['duelAdvance']>item['duelWidth']:
            report['issues'].setdefault('Flight duel clipped',label)
        # The lock and flex rows allow wrapping. Require the longest unbroken word
        # to fit the 222px-min wing without splitting the public hull tag.
        wing=max(222,min(.23*w,.40*h,400))
        pad=max(8,min(.0106*w,.016*h,22))
        size=min(1.47*em,.076*wing)
        item['lockWidth']=wing-2*pad-3
        item['lockLongest']=max(length(part,'cinzel',size) for part in item['target'].split())
        if item['lockLongest']>item['lockWidth']:
            report['issues'].setdefault('Flight lock token clipped',item['target'])
    return (f"{len(report['draws'])} native text widths; {len(report['flight'])} Flight camera/scope frames. "
            f"Combined failing categories: {len(report['issues'])}")
