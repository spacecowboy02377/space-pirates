"""Shipwright's offsets, plated strakes, ventral machinery and modular ion hardware."""
from forge import *

# Stations: transom to cutwater. The same offsets drive the deck, ports and railings.
STATIONS=(-20,-18,-15,-12,-9,-7,-4,0,4,7,10,13,16,18,19.3,20)
OFFSETS={
 2:((3.8,4.48,4.9,4.94,4.86,4.8,4.78,4.8,4.7,4.5,4.13,3.62,2.74,1.72,.85,.18),(-2.6,-3.35,-3.95,-4.17,-4.24,-4.27,-4.3,-4.34,-4.2,-4.05,-3.84,-3.52,-2.95,-2.1,-.84,.73)),
 5:((2.65,3.63,4.24,4.48,4.51,4.46,4.39,4.29,4.2,4.03,3.8,3.38,2.78,1.94,1.1,.24),(-1.42,-2.6,-3.29,-3.57,-3.79,-3.87,-3.98,-4.1,-4.03,-3.9,-3.68,-3.39,-2.65,-2.09,-1.2,.32)),
 10:((3.95,4.89,5.31,5.46,5.47,5.43,5.38,5.29,5.06,4.81,4.37,3.71,2.7,1.78,.86,.17),(-2.27,-3.41,-4.05,-4.35,-4.45,-4.44,-4.41,-4.38,-4.19,-3.89,-3.6,-3.19,-2.55,-1.78,-.43,.79)),
 24:((5.,5.26,5.37,5.3,5.18,5.14,5.12,5.09,4.98,4.82,4.58,4.17,3.39,2.32,1.51,.52),(-3.83,-4.05,-4.2,-4.27,-4.31,-4.34,-4.38,-4.4,-4.37,-4.25,-4.13,-3.97,-3.55,-2.83,-1.95,-.23))}
SECTIONS={ # relative beam from keel to gunwale
 2:((0,.055),(.07,.34),(.19,.63),(.38,.87),(.57,.985),(.72,1.01),(.91,.985),(1,.946)),
 5:((0,.11),(.055,.46),(.18,.76),(.33,.89),(.46,.95),(.56,1.00),(.78,1.),(.93,.98),(1,.96)),
 10:((0,.045),(.055,.30),(.17,.61),(.32,.84),(.47,.954),(.67,1),(.83,.995),(.97,.955),(1,.926)),
 24:((0,.47),(.055,.66),(.17,.85),(.32,.947),(.43,.977),(.5,1.),(.82,1.),(.956,.97),(1,.935))}
# Lacquer, line metal, dark field, weathered brass, deck timber, running lamps, gallery glass.
COLOURS={2:('f2e6da','926c72','202738','ffcb9e','956548','40e7f5','233b56'),
         5:('57516c','af8590','171931','e0a682','805049','3cddf7','194560'),
         10:('184164','994937','191829','ec9e53','965335','ffc478','362335'),
         24:('c51636','80313a','191d32','ffc155','8e4541','c96cff','f7cd93')}

def colours(y):
    d=y.design; shell,lining,iron,brass,deck,light,glass=COLOURS[d]
    y.mat('shell','metal' if d in (2,5) else 'wood',shell,.36 if d!=24 else .18,.5)
    y.mat('inset','metal',lining,.59,.54); y.mat('iron','metal',iron,.68,.48)
    y.mat('brass','gold',brass,.78,.59); y.mat('deck','wood',deck,.03,.32)
    y.mat('window','glass',glass,.32,.54,{2:(.15,.25,.38),5:(.09,.44,.5),10:(.23,.11,.055),24:(.64,.41,.23)}[d])
    y.mat('lamp','glass',light,.28,.55,{2:(.35,1.03,1.2),5:(.17,.91,1.10),10:(1.23,.59,.21),24:(1.29,.39,2.01)}[d])
    y.mat('ion','glass','71f4ff',.07,.74,(.47,1.96,3.07)); y.mat('flux','glass','1552c9',.25,.67,(.09,.62,1.61))
    y.mat('blade','metal','fff7dd',.65,.7,(1.34,1.15,.92))

class Hull:
    def __init__(self,yard):
        self.y=yard; self.d=yard.design; self.beam,self.draft=OFFSETS[self.d]; self.sec=SECTIONS[self.d]
        self.frac,self.radii=zip(*self.sec); colours(yard)
    def width(self,z): return float(np.interp(z,STATIONS,self.beam))
    def bottom(self,z): return float(np.interp(z,STATIONS,self.draft))
    def radius(self,z,f): return self.width(z)*float(np.interp(f,self.frac,self.radii))
    def pt(self,s,z,f,off=0): return V(s*(self.radius(z,f)+off),lerp(self.bottom(z),1.957,f),z)
    def edge(self,s,z,h=0,off=0): return V(s*(self.radius(z,1)+off),2+h,z)
    def rise(self,z):
        prow=max(0,(z-9)/11)**2; aft=max(0,(-z-5)/15)**1.4
        return {2:.87,5:.77,10:1.05,24:1.22}[self.d]+prow*{2:1.08,5:.47,10:1.94,24:1.88}[self.d]+aft*2.03
    def face(self,s,z,f):
        c=self.pt(s,z,f); a=self.pt(s,z+.1,f)-self.pt(s,z-.1,f); b=self.pt(s,z,f+.01)-self.pt(s,z,f-.01)
        return c,norm(cross(b,a))*s
    def build(self):
        for part,a,b in [('Hull',-7,7),('Bow',7,20),('Stern',-20,-7)]:
            self.panel(part,a,b); self.deck(part,a,b); self.rails(part,a,b); self.battery(part,a,b)
        self.bilge(); self.engines(); self.trim()
    def panel(self,g,a,b):
        y=self.y; dark=y(g,'iron'); shell=y(g,'shell'); brass=y(g,'brass'); inset=y(g,'inset')
        stations=sorted(set([a,b,*[z for z in STATIONS if a<z<b],*sample(a,b,14)]))
        zs=[x for i,x in enumerate(stations) if not i or x-stations[i-1]>1.e-5]
        for s in (-1,1):
            for i,(lo,hi) in enumerate(zip(self.frac,self.frac[1:])):
                mat=dark if hi<=(.43 if self.d==24 else .19) else shell
                # Longitudinal panels end exactly at the break planes, including the ledge below the deck.
                verts=[self.pt(s,z,f) for f in (lo,hi) for z in zs]
                uv=[(z*.18,f*1.63) for f in (lo,hi) for z in zs]
                grid(mat,verts,uv,len(zs),reverse=s==1)
            bands=[(.17,.093,dark),(.32,.072,inset),(.465,.071,brass),(.69,.076,dark),(.914,.13,dark),(.967,.054,brass)]
            if self.d==5: bands=[(.19,.14,dark),(.35,.128,dark),(.39,.053,brass),(.58,.14,dark),(.62,.055,inset),(.91,.15,dark),(.942,.048,brass)]
            if self.d==24: bands=[(.16,.12,dark),(.29,.1,dark),(.4,.145,dark),(.452,.045,brass),(.91,.10,dark),(.952,.063,brass)]
            for f,r,m in bands: hose(m,[self.pt(s,z,f,.008) for z in zs],r,6)
            # Caulking and riveted ribs track the hull's actual curvature.
            for f in np.linspace(.48,.91,10 if self.d==24 else 6):
                if abs(f-.69)>.02: hose(inset if self.d!=10 else dark,[self.pt(s,z,f,.008) for z in zs],.018,4)
            for j,z in enumerate(sample(a+.27,b-.28,6 if self.d!=24 else 5)):
                rib=[self.pt(s,z+.27*(.6-f),f,.022) for f in self.frac]
                hose(dark if self.d in (2,5) else inset,rib,.079 if self.d!=5 else .106,6)
                if j%2==0: hose(brass,[p+.036*s*X+.076*Z for p in rib],.032,4)
                for f in (.34,.89):
                    c,n=self.face(s,z+.27*(.6-f),f); rod(brass,c+n*.03,c+n*.119,.075,6,.052)
            for z in (a,b):
                sign=1 if z==b else -1
                for f1,f2 in zip(self.frac,self.frac[1:]):
                    p,q=self.pt(s,z,f1),self.pt(s,z,f2)
                    delta=-sign*.002*Z if abs(z)==7 else 0*Z
                    quad(dark,p+delta,q+delta,q*[0,1,1]+delta,p*[0,1,1]+delta,sign*Z)
        for z1,z2 in zip(zs,zs[1:]):
            for f,n in [(0,-Y),(1,Y)]: quad(dark,self.pt(-1,z1,f),self.pt(1,z1,f),self.pt(1,z2,f),self.pt(-1,z2,f),n)
    def deck(self,g,a,b):
        m=self.y(g,'deck'); dark=self.y(g,'iron'); gold=self.y(g,'brass')
        # Closely spaced tapered strakes leave dark caulk visible over the structural lid.
        n=26; zs=sorted(set([a,b,*[z for z in STATIONS if a<z<b],*sample(a,b,12)]))
        for i in range(n):
            f0=2*(i+.017)/n-1; f1=2*(i+.983)/n-1
            def plank(f,z): return V(f*self.radius(z,1),2,z)
            for j,k in zip(zs,zs[1:]):
                if k-j>.001: quad(m,plank(f0,j),plank(f0,k),plank(f1,k),plank(f1,j),Y,(k-j)*.25,.25)
            for z in np.arange(a+.45+(i*2.924)%5.13,b-.044,5.15):
                e,f=plank(f0,z)+.004*Y,plank(f1,z)+.004*Y
                quad(dark,e,f,f+.028*Z,e+.028*Z,Y)
        for s in (-1,1):
            for x in (.66,.70): hose(gold if x==.66 else dark,[self.edge(s,z)*[x,1,1]+.001*Y for z in zs],.025 if x==.66 else .042,5)
        if g!='Stern':
            z=13.3 if g=='Bow' else -1.08
            plate(dark,V(0,2.004,z),X,-Z,2.08,2.8,.065,.18)
            for u in (-1,1):
                box(gold,(u*.926,2.048,z),(.058,.035,2.49)); box(gold,(0,2.048,z+u*1.23),(1.84,.035,.058))
            grate=self.y(g,'inset')
            for x in np.linspace(-.80,.8,10): box(grate,(x,2.035,z),(.074,.066,2.31))
            for dz in np.linspace(-1.08,1.08,9): box(grate,(0,2.03,z+dz),(1.76,.05,.068))
    def rails(self,g,a,b):
        d=self.d; y=self.y; iron=y(g,'iron'); brass=y(g,'brass'); shell=y(g,'shell'); inset=y(g,'inset')
        zs=sample(a,b,18)
        for s in (-1,1):
            def p(z,t,x=0): return self.edge(s,z,t*self.rise(z),x)
            for j,k in zip(zs,zs[1:]):
                for off in (-.15,.012):
                    quad(shell if d!=5 else inset,p(j,0,off),p(k,0,off),p(k,.48,off),p(j,.48,off),s*X*(1 if off>0 else -1))
            for t,r,m in [(0,.119,iron),(.46,.105,brass),(.93,.125,iron),(1,.079,brass)]:
                hose(m,[p(z,t,-.036) for z in zs],r,7,caps=True)
            for j,z in enumerate(sample(a+.12,b-.12,13)):
                rod(inset if j%3 else brass,p(z,.38,-.06),p(z,.983,-.06),.071 if j%3 else .112,6)
                if not j%3: knob(brass,p(z,1.024,-.06),.129,6)
            if g!='Stern':
                for z in (a+1.14,b-1.25):
                    if z>17: continue
                    c=p(z,.1,-.44); rod(iron,c-.18*Y,c+.52*Y,.147,8,.105)
                    rod(brass,c+.4*Y-.31*Z,c+.4*Y+.31*Z,.079,7)
    def battery(self,g,a,b):
        d=self.d; y=self.y; iron=y(g,'iron'); brass=y(g,'brass'); inset=y(g,'inset')
        for s in (-1,1):
            if d==5:
                # Armoured circuit galleries in two banks. No broadside cannons on the pursuit xebec.
                for start,stop in [(max(a+.12,-16.8),min(b-.12,-1.9)),(max(a+.12,1.3),min(b-.12,16.2))]:
                    if stop<=start: continue
                    for row,f in enumerate((.425,.538,.676,.802,.904)):
                        zs=sample(start,stop,9); points=[self.pt(s,z,f,.13) for z in zs]
                        hose(iron,points,.212,8,caps=True)
                        hose(inset,[p+s*X*.134+Y*.093 for p in points],.071,5)
                        for k,(i,j) in enumerate(zip(zs,zs[1:])):
                            if (k+row)%3: rod(y(g,'lamp'),self.pt(s,i+.1,f,.341),self.pt(s,lerp(i,j,.82),f,.341),.036,5)
                            if (k+row)%2==0:
                                c=self.pt(s,i,f,.245); box(brass if k%4==0 else inset,c,(.24,.4,.095))
                continue
            first,last=max(a+1.,-16.9),min(b-1.,16.55)
            rows={2:((.58,5,.31),(.826,9,.281)),10:((.562,6,.30),(.809,6,.33)),24:((.649,5,.433),(.895,4,.195))}[d]
            for row,(f,count,r) in enumerate(rows):
                for j,z in enumerate(sample(first,last,count-1)):
                    z+=.45 if row and d==10 else 0
                    c,n=self.face(s,z,f); protrude=.63 if d==10 or (d==24 and row) else .24
                    revolve(iron,c,n,[(-.15,r*1.38),(.09,r*1.44),(.19,r*1.12),(protrude,r*.884)],10)
                    ring(brass if d!=24 or row else y(g,'lamp'),c+n*.184,n,r*1.134,.049 if d!=24 else .062,10,5)
                    if d==10 or (d==24 and row):
                        revolve(inset,c+n*protrude,n,[(-.25,r*.86),(-.109,r*.96),(0,r*.8),(.028,r*.59)],10,False)
                        ring(brass,c+n*(protrude+.02),n,r*.716,.042,10,4)
                        rod(iron,c+n*(protrude+.006),c+n*(protrude+.02),r*.56,10)
                    if d==2:
                        rod(y(g,'lamp'),c+n*.251,c+n*.286,r*(.81 if row else .42),10)
                        if row and j%3==0:
                            hose(inset,[self.pt(s,z+.28*(.8-v),v,.106) for v in (.36,.5,.66,.79,.96)],.084,5)
                    if d==24 and not row:
                        ring(y(g,'lamp'),c+n*.249,n,r*.86,.035,12,5)
                        rod(y(g,'window'),c+n*.246,c+n*.253,.112,7)
    def bilge(self):
        g='Keel'; dark=self.y(g,'iron'); brass=self.y(g,'brass'); inset=self.y(g,'inset')
        path=[V(0,self.bottom(z)-.025,z) for z in STATIONS]
        hose(dark,path,.27,8,caps=True); hose(brass,[p-.201*Y for p in path],.093,6)
        for s in (-1,1):
            for a,b in [(-17,-7),(-7,7),(7,16)]:
                for f in (.07,.13,.211): hose(inset if f==.13 else dark,[self.pt(s,z,f,.03) for z in sample(a,b,8)],.097,6)
            if self.d==5:
                for z in (-6.42,5.7):
                    c=V(s*2.99,-3.63,z)
                    for dz in (-3.1,3.1): rod(dark,c+dz*Z+1.65*Y,c+dz*Z,.33,8)
                    revolve(dark,c,Z,[(-5.51,.24),(-5.17,.74),(-4.72,1.),(4.4,1.),(4.98,.79),(5.4,.27)],14)
                    for dz in (-3.78,-1.35,1.12,3.58):
                        revolve(inset,c+dz*Z,Z,[(-1.06,1.01),(-.93,1.09),(.93,1.09),(1.06,1.01)],14,False)
                        ring(brass,c+Z*(dz-.83),Z,1.092,.053,14,5)
                    for t in (0,.28,pi,pi-.28): rod(dark,c+V(cos(t)*1.09,sin(t)*1.09,-4.91),c+V(cos(t)*1.09,sin(t)*1.09,4.86),.063,6)
                    for dz in (-4.96,4.96): ring(self.y(g,'lamp'),c+dz*Z,Z,.812,.054,14,5)
            if self.d==24:
                for j,z in enumerate(np.arange(-16.3,16.8,2.67)):
                    c,n=self.face(s,z,.273); u=norm(cross(Y,n)); v=norm(cross(n,u))
                    plate(dark,c+.084*n,u,v,2.48,1.05,.29,.18)
                    for k in range(3): box(inset,c+.243*n+(k-1)*.251*v,(1.67,.115,.07),(u,v,n))
                    if j%2==0: box(brass,c+.287*n+.933*u,(.081,.74,.063),(u,v,n))
    def trim(self):
        y=self.y
        for g,z in (('Bow',14.64),('Stern',-13.45)):
            for s in (-1,1):
                c,n=self.face(s,z,.256 if self.d==24 else .35)
                c+=n*.037; dark=y(g,'iron'); gold=y(g,'brass'); inset=y(g,'inset'); ion=y(g,'ion')
                axis=norm(V(s*.79,-.53,.46 if z>0 else -.46))
                if self.d==24:
                    # Inlaid iris in a chased oval fairing, not a bolt-on turbine.
                    u=norm(cross(Y,n)); v=norm(cross(n,u)); axis=norm(n-.25*Y)
                    plate(dark,c,u,v,2.69,1.08,.37,.4)
                    for t in (-1,1):
                        hose(gold,[c+.23*n+u*(a*1.68)+v*t*(.58*np.cos(a*pi/2)**3) for a in sample(-1,1,14)],.094,7)
                    c+=.245*n; ring(gold,c,axis,.475,.089); rod(ion,c,c+.085*axis,.344,12)
                    for j in (-1,0,1): rod(dark,c+.115*axis+u*.36+v*.17*j,c+.115*axis-u*.36+v*.17*j,.029,6)
                else:
                    revolve(dark,c,n,[(-.22,.74),(.08,.81),(.36,.68),(.59,.51)],12)
                    ring(gold,c+.24*n,n,.719,.065,12); c+=n*.43
                    revolve(inset,c,axis,[(0,.52),(.36,.6),(.49,.47),(.84,.4),(1.02,.525),(1.15,.488)],12)
                    for x,r in ((.27,.594),(.61,.462),(.813,.423),(1.058,.52)): ring(dark if x<1 else gold,c+axis*x,axis,r,.061,12,5)
                    for x in (.46,.95): ring(y(g,'flux'),c+x*axis,axis,.483,.043,12,4)
                    rod(ion,c+axis*1.144,c+axis*1.222,.37,12,.302)
                    revolve(ion,c+axis*1.213,axis,[(0,.264),(.27,.176),(.657,.034)],10,False)
    def engines(self):
        g='Drive'; d=self.d; y=self.y; dark=y(g,'iron'); brass=y(g,'brass'); inset=y(g,'inset'); ion=y(g,'ion'); flux=y(g,'flux')
        if d==24:
            # Transom-integrated paired octagonal three-louvre apertures. Keel never carries a drum.
            plate(dark,V(0,-1.68,-20.01),-X,Y,9.92,4.14,.23,.95)
            plate(brass,V(0,-1.68,-20.198),-X,Y,.21,4.01,.16,.045)
            for s in (-1,1):
                c=V(s*2.606,-1.72,-20.155)
                for m,w,h,z in [(inset,4.28,2.79,0),(brass,4.1,2.64,.057),(dark,3.949,2.49,.103),(inset,3.62,2.29,.131),(dark,3.48,2.158,.165),(flux,3.165,1.82,.188)]:
                    plate(m,c-Z*z,-X,Y,w,h,.07,.576,.016)
                for j in (-1,0,1):
                    plate(ion,c-.249*Z+.527*j*Y,-X,Y,2.938-.414*abs(j),.311,.032,.14,.007)
                    if j!=0: plate(dark,c-.239*Z+.262*j*Y,-X,Y,3.17,.12,.041,.03,.009)
            return
        x,y0,z,r={2:(2.24,-3.59,-21.64,1.787),5:(3.01,-1.042,-21.07,1.438),10:(2.174,-1.01,-21.35,1.38)}[d]
        for s in (-1,1):
            c=V(x*s,y0,z); axis=-Z
            for dz in (1.18,3.55):
                a=c+Z*dz; b=V(s*x*.83,.256,min(-17,z+dz+1))
                beam(dark,a,b,1.43,.93,Z); beam(brass,a+X*s*.617,b+X*s*.617,.235,1.01,Z)
            revolve(dark,c,axis,[(a*r,b*r) for a,b in [(-3.19,.452),(-2.9,.793),(-2.36,.978),(-1,.97),(-.49,1.07),(-.087,1.03),(0,.947),(-.077,.789),(-.49,.494)]],20,False)
            for a,q,m in [(-2.59,.929,inset),(-2.04,.988,brass),(-1.24,.987,inset),(-.66,1.04,brass),(-.338,1.066,inset),(-.029,.97,brass)]:
                ring(m,c+axis*(a*r),axis,r*q,.078,18,5)
            for j in range(12):
                w=V(sin(tau*j/12),cos(tau*j/12),0); u=cross(w,axis); local=c+w*r*.976
                box(flux if j%2==0 or d==2 else inset,local-axis*1.632*r,(r*.351,.062,r*.542),(u,w,axis))
                beam(inset,c+w*.98*r-axis*2.53*r,c+w*1.04*r-axis*.53*r,.103,.089,w)
                rod(brass,c+w*r*.925+Z*.076,c+w*r*.925-Z*.07,.074,7)
            for a,q,m in [(-.093,.798,flux),(-.183,.748,inset),(-.248,.685,flux),(-.338,.57,ion)]: ring(m,c+axis*(a*r),axis,r*q,.077,20,6)
            revolve(ion,c,axis,[(-.65*r,.652*r),(-.235*r,.513*r),(-.087*r,.32*r)],20)
            if d==5:
                a=c+.28*Z+1.43*Y; rod(dark,a+Z*2.54,a,.637,12); ring(brass,a,axis,.585,.075,12)
                rod(flux,a,a+axis*.1,.47,12); rod(ion,a+axis*.09,a+axis*.14,.335,12)
        if d==10:
            # The central steering lens sits between the two primary bells.
            c=V(0,-1.03,z+.19); rod(dark,c+Z*1.51,c,.805,14); ring(brass,c,-Z,.755,.09,16)
            rod(flux,c,c-Z*.093,.615,14); ring(ion,c-Z*.112,Z,.379,.061,14)
