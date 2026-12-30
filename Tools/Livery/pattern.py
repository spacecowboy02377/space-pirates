"""One die for both clients. Author in the shoulder's tilted frame, millimetres.
Only the marked data sections of Livery.cs / livery.js are generated. No asset IO.
"""
from argparse import ArgumentParser
from math import cos, sin
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
START = '// BEGIN pattern.py'
STOP = '// END pattern.py'
# Swatches 0..7: lacquer, blackened edges, gunmetal, gold, platinum, bronze, pearl, champagne.
# 8..9: house enamel and its light. 16+ and 24+: personal dye and folded reverse.
METALS = [0x10213C, 0x060C20, 0x4C6583, 0xFFB74F, 0xA8D1E5, 0xA35022, 0xFFF9DA, 0xFFE191]
LIGHT = [0x050A19, 0x030517, 0x122844, 0x75400F, 0x274765, 0x301119, 0xFFF4CF, 0xB57D30]
# ACES pushes a saturated, high-energy cyan almost to white; tune in scene light.
HOUSES = [0x009E91, 0xDC280C, 0x8232DC, 0xCC9416, 0x3FAC16, 0x1454D7,
          0xDB2283, 0x3699D0, 0xDB4618, 0x5C49CC, 0x9AB212, 0xD2D8E8, 0xE0061F]  # last: mutiny
# A second cue when the arrows shrink to a few pixels. First quartet uses the
# original blue lacquer; subsequent quartets use wine and verdigris fields.
FIELDS = [0x601132, 0x0A5041, 0x300611]
SILKS = [0xE4143B, 0xE6A006, 0x2366F0, 0x77C20A, 0x8D2FE7, 0xEE4907, 0x00B594, 0xE016AA]


def socket(u, v, h):
    # arm() in Art/Harbor/raiders.py. Positive u: outboard, v: aft, h: up.
    # The other side is reflected, winding included, when the mesh is assembled.
    c, s = cos(.24), sin(.24)
    return (round(238 + c*u + s*h), round(1321 - s*u + c*h), round(-3-v))


class Part(list):
    def face(self, colour, *points, lining=False):
        p = [socket(*q) for q in points]
        assert len(set(p)) == len(p)
        self.append([colour, len(p), *(x for pt in p for x in pt)])
        if lining:
            # Reverse around the SAME diagonal; the cloth quads are non-planar.
            self.append([colour, len(p), *(x for pt in [p[0], *p[:0:-1]] for x in pt)])

    def flat(self, colour, h, *points):
        assert sum(x*b-y*a for (x,y),(a,b) in zip(points,points[1:]+points[:1]))>0
        self.face(colour, *((x, y, h) for x, y in points))

    def surround(self, a, b, colours):
        for i in range(len(a)):
            self.face(colours[i % len(colours)], a[i-1], a[i], b[i], b[i-1])


def pauldron():
    # Hammered bevel over a black gasket. The gasket sinks through the 105 mm
    # shoulder crown; the plate clears the breathing mask and stands off the collar.
    p = Part()
    outline = [(-54,-68),(-18,-129),(73,-127),(144,-73),(164,44),(115,124),(12,146),(-52,79)]
    def ring(radius,h):
        return [(44+(u-44)*radius,v*radius,h) for u,v in outline]
    foot, lip, deck = ring(.93,82), ring(1,103), ring(.89,118)
    p.face(1,*reversed(foot))
    p.surround(foot,lip,[8])
    p.surround(lip,deck,[5,3,7,3,5,3,7,3])
    p.face(0,*deck)
    # Born in the metal rather than a decal texture: two engraved compass studs.
    for y in (-89,93):
        p.flat(7,122,(16,y),(32,y-16),(55,y),(32,y+16))
        p.flat(1,124,(28,y),(34,y-6),(43,y),(34,y+6))
    return p


def braid(rank):
    # One, two or three broad, illuminated arrow-heads; graduated keel teeth.
    p = Part()
    for n in range(rank+1):
        base = (7,-5,-13)[rank] + (0,56,45)[rank]*n
        w, reach = (64,36,24)[rank], (72,72,72)[rank] - n*5
        for sign in (-1,1):
            def band(colour, a, b, height):
                row = [(base+33+a,0),(base+33+b,0),(base+b,reach*sign),(base+a,reach*sign)]
                p.flat(colour,height,*(row if sign>0 else row[::-1]))
            band(4 if not rank else 3,-3,w+1,120)
            band(8 if sign==1 else 9,0,w,122)
    # A scimitar-shaped extension of the edge on ranked uniforms only.
    for i in range(rank):
        v = -49+i*64
        knife = [(122,v,108),(158,v+12,105),(192+13*rank,v+80,141),(139,v+61,108)]
        crest = (161,v+40,132)
        for j,metal in enumerate([3,5,7,3]):
            p.face(metal,knife[j-1],knife[j],crest)
        p.face(5,*reversed(knife))
    return p


def clasp():
    # A personal coloured cabochon passes over the front rim of the flying shoulder.
    p = Part()
    a,b,c,d = (6,-111,117),(34,-142,76),(72,-112,117),(34,-71,120)
    q = (34,-120,140)
    for i,(s,t) in enumerate([(a,b),(b,c),(c,d),(d,a)]):
        p.face(24 if i==0 else 16,s,t,q)
    p.face(5,d,c,b,a)
    return p


def drape():
    # A folded, double-faced boarding jack. Thickness is confined to the clasp,
    # no physics, transparency or per-frame work. Tail sections have real negative space.
    p = Part()
    def row(x,y,z,w,r):
        return [(x-w,y,z-19),(x,y,z+r),(x+w,y,z-5)]
    roots = [row(63,87,90,52,6),row(93,165,69,68,13),row(104,189,64,73,14),row(151,307,35,92,26)]
    for (a,b),(l,r) in zip(zip(roots,roots[1:]),[(24,16),(5,7),(24,16)]):
        for j,colour in enumerate((l,r)):
            p.face(colour,a[j],a[j+1],b[j+1],b[j],lining=True)
    # A split compass-rose appliqué follows the fold. Four ink facets frame a gilt core.
    for sign in (-1,1):
        def applique(colour, offsets):
            points=[]
            for across,aft in offsets:
                u=104+(aft-189)*47/118+sign*across
                h=78-(aft-189)*17/118-(.50 if sign<0 else .31)*across
                points.append((u,aft,h+(9 if colour==7 else 5)))
            p.face(colour,*(points if sign>0 else [points[0],*points[:0:-1]]))
        applique(1,[(0,253),(0,199),(18,237),(58,253)])
        applique(1,[(0,253),(58,253),(18,269),(0,302)])
        applique(7,[(0,226),(19,253),(0,280)])
    return p,roots[-1]


def pennon(cut):
    p=Part()
    a,b,c = drape()[1]
    # Two colour facets meet down the spine. Each outline also changes the reach.
    if cut==0:  # swallow-tail
        e,f,g = (111,506,-45),(178,379,28),(284,489,4)
        p.face(24,a,b,f,e,lining=True); p.face(16,b,c,g,f,lining=True)
    elif cut==1:  # long lance
        e,f,g = (128,409,-19),(258,531,8),(265,371,29)
        p.face(24,a,b,f,e,lining=True); p.face(16,b,c,g,f,lining=True)
    elif cut==2:  # cropped broadside
        e,f,g = (80,398,-56),(169,433,5),(262,380,25)
        p.face(24,a,b,f,e,lining=True); p.face(16,b,c,g,f,lining=True)
        p.face(4,e,f,(167,453,0),(86,420,-64),lining=True)
        p.face(7,f,g,(265,398,20),(167,453,0),lining=True)
    else:  # notched quill
        e,f,g = (99,456,-16),(183,483,1),(285,414,15)
        k,l,m = (177,390,40),(206,360,33),(142,379,14)
        p.face(24,a,b,k,m,lining=True); p.face(24,m,k,f,e,lining=True)
        p.face(16,b,c,g,l,lining=True); p.face(16,b,l,k,lining=True)
        p.face(16,k,(249,444,8),f,lining=True)
    return p


def tables(cs):
    prefix='        static readonly ' if cs else 'const '
    def array(name,rows,kind='short'):
        left,right = ('{','};') if cs else ('[','];')
        lead = prefix+(kind+'[] ' if cs else '')+name+' = '+left
        indent = '        ' if cs else ''
        return '\n'.join([lead, *(indent+'    '+', '.join(map(str,row))+',' for row in rows),indent+right])
    for key,swatches in [('Metals',METALS),('Light',LIGHT),('Houses',HOUSES),('Fields',FIELDS),('Silks',SILKS)]:
        yield array(key,[[f'0x{x:06X}' for x in swatches]],'int')
    for key,part in [('Shell',pauldron()),('Single',braid(0)),('Double',braid(1)),('Triple',braid(2)),
                     ('Clasp',clasp()),('Drape',drape()[0]),('Fork',pennon(0)),('Lance',pennon(1)),('Broad',pennon(2)),('Quill',pennon(3))]:
        yield array(key,part)


def main():
    parser=ArgumentParser(description=__doc__); parser.add_argument('--check',action='store_true')
    args=parser.parse_args()
    for path in (ROOT/'Playtest/src/livery.js', ROOT/'Unity/Assets/Scripts/Art/Livery.cs'):
        cs=path.suffix=='.cs'
        text=path.read_text(encoding='utf8')
        assert text.count(START)==text.count(STOP)==1
        before,after=text.split(START)[0],text.split(STOP)[1]
        code=before+START+'\n'+'\n'.join(tables(cs))+'\n'+('        ' if cs else '')+STOP+after
        if code!=text:
            if args.check: raise SystemExit(f'Out of date: {path}')
            path.write_text(code,encoding='utf8',newline='\n')
        print('Matched die:',path.relative_to(ROOT))


if __name__=='__main__': main()
