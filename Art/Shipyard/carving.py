"""Figured head rails, cutwaters, transom galleries and navigational instruments."""
from forge import *
from quarter import relief

# Tiers: floor, eave, half-width, mid station, half-depth, plan corner cut, bays on stern and sides.
GALLERIES={
 2:[(1.93,5.32,5.076,-16.343,5.04,1.519,4,4),(5.32,8.812,4.705,-16.557,4.621,1.26,3,3)],
 5:[(2,4.005,4.35,-15.694,4.732,1.15,5,4),(4.005,5.87,3.976,-16.43,4.356,1.596,5,4),(5.87,7.71,3.37,-16.89,3.626,1.44,4,3)],
 10:[(1.986,4.525,5.48,-15.85,5.493,1.239,6,5),(4.525,7.038,4.884,-15.927,4.727,1.355,5,4),(7.038,9.034,3.943,-16.298,3.989,1.44,4,3)],
 24:[(1.945,4.378,5.653,-16.064,4.874,.856,6,5),(4.378,7.231,5.313,-16.272,4.34,1.017,5,5),(7.231,9.534,5.125,-16.406,4.245,1.173,5,4)]}

class Ornament:
    def __init__(self,h):
        self.h=h; self.y=h.y; self.d=h.d
    def bay(self,c,u,n,w,h,level,door=False):
        y=self.y; g='Stern'; d=self.d; glass=y(g,'window'); gold=y(g,'brass'); dark=y(g,'iron'); bronze=y(g,'inset')
        q=c+Y*.309+n*.026; width=w*(.79 if d!=10 else .697); a=width/2.; height=h-.635
        if door:
            plate(dark,q+.453*height*Y,u,Y,width,height+.37,.146,.208)
            for s in (-1,1):
                box(bronze,q+Y*height*.45+s*u*a*.498+n*.103,(a*.895,height*.906,.064),(u,Y,n))
                for t in (.12,.65): box(gold,q+Y*height*t+s*u*a*.487+n*.152,(a*.837,.06,.047),(u,Y,n))
                knob(gold,q+Y*height*.421+s*u*.136+n*.204,.073,6)
            return
        if d==24 and level==0:
            center=q+Y*height*.524
            plate(dark,center,u,Y,width*1.147,height*.937,.149,.138)
            for k in range(3):
                r=center+Y*(k-1)*height*.249+n*.125
                box(gold,r,(width*.973,.058,.08),(u,Y,n))
            for s in (-1,1):
                v=center+s*u*a*.843+n*.171
                rod(bronze,v-.736*Y,v+.736*Y,.072,5)
            knob(gold,center+n*.21,.202,7,n,.664)
            return
        if d==24:
            q+=Y*.406; height*=.716; a*=.792
        if d==10:
            q+=Y*.112; height*=.895; a*=.782
        if d==5:
            # Horizontal visor lights behind separate armoured eyebrow rails.
            center=q+Y*height*.493
            plate(dark,center,u,Y,width,height*.728,.094,.171)
            plate(glass,center+n*.077,u,Y,width*.86,height*.503,.077,.123)
            box(bronze,center+.153*n,(.084,height*.605,.093),(u,Y,n))
            for s in (-1,1): box(gold,center+s*Y*height*.348+n*.145,(width+.076,.053,.095),(u,Y,n))
            return
        start=.70 if d==2 else .75 if d==24 else .764
        path=[q-Y*.032-u*a]
        for t in sample(0,pi,9):
            k=1-abs(t/pi*2-1)
            path.append(q-u*a*cos(t)+Y*height*(start+(1-start)*(sin(t) if d!=2 else .74*sin(t)+.31*k**7)))
        path.append(q-Y*.032+u*a)
        fan(glass,path,n); hose(dark,path+[path[0]],.099 if d==2 else .082,5)
        hose(gold,[p+n*.071 for p in path],.049 if d!=10 else .066,5)
        for v in ((-.36,.36) if d==2 else (0,)):
            rod(bronze,q+n*.062+u*a*v,q+Y*height*(.954 if d==2 else .976)+n*.062+u*a*v,.038,5)
        for k in ([.298,.648] if d in (2,24) else [.424]):
            rod(gold,q+Y*height*k+n*.068-u*a,q+Y*height*k+n*.068+u*a,.037,5)
        if d==2:
            for s in (-1,1):
                tip=q+n*.119+Y*height*.966
                hose(gold,arc(q+s*u*a*.78+n*.09+Y*height*.684,tip+s*u*.119,tip,4),.041,5)
            knob(bronze,q+n*.11+Y*(height+.14),.117,7)
        elif d==10:
            rod(gold,q+n*.132+u*a*.884,q+n*.192+u*a*.988+Y*height,.068,6,.095)
    def tier(self,params,idx):
        d=self.d; y=self.y; g='Stern'; dark=y(g,'iron'); bronze=y(g,'inset'); gold=y(g,'brass')
        body=y(g,'shell') if d==2 or (d==24 and idx!=0) else dark
        low,high,w,z,depth,cut,nx,nz=params; mid=V(0,low,z); h=high-low
        def rim(height,ext=0): return chamfer(mid+height*Y,X,-Z,2*(w+ext),2*(depth+ext),cut)
        p=rim(0); q=rim(h); fan(dark,p,-Y); fan(bronze,q,Y)
        for i,(a,b) in enumerate(zip(p,p[1:]+p[:1])):
            u=norm(b-a); n=cross(u,Y); ln=float(np.linalg.norm(b-a)); aft=n[2]<-.94; front=n[2]>.94
            count=nx if aft else nz if abs(n[0])>.94 else 3 if front else 1
            quad(body,a,b,b+Y*h,a+Y*h,n,ln*.36,h*.36)
            for j in range(count):
                t=(j+.5)/count; c=lerp(a,b,t)
                self.bay(c,u,n,ln/count,h,idx,front and idx==0 and j==1)
                if j==0: continue
                c=lerp(a,b,j/count)+n*.166
                rod(bronze,c,c+h*Y,.102,7,.076)
                if d!=5:
                    for k in (.104,h-.21): rod(gold,c+k*Y,c+(k+.134)*Y,.146,7,.121)
            if not front and ((idx==0 and d!=5) or (idx==1 and d==24)):
                for t in sample(.061,.942,max(2,int(ln/.488))):
                    c=lerp(a,b,t)+n*.471
                    rod(gold,c+Y*.115,c+Y*.735,.038,5,.053)
                for hh in (.157,.727): rod(gold,a+n*.476+Y*hh,b+n*.476+Y*hh,.055,6)
            if abs(n[2])<.91 and abs(n[2])>.25 and d!=5:
                c=lerp(a,b,.5)+n*.257
                for s in (-1,1):
                    scroll(gold,c+Y*(h-.618)+u*s*.271,u*s,Y,.375,-pi*.52,1.21,.071,c+Y*.102)
                knob(y(g,'lamp'),c+Y*(h-.456),.139,6)
        # Each cornice has actual relief, reveals and a chamfered upper lip.
        for k,ext,r,m in [(0,.23,.181,dark),(.167,.321,.064,gold),(h-.285,.121,.093,bronze),(h-.081,.251,.108,gold),(h+.054,.302,.076,dark)]:
            c=rim(k,ext); hose(m,c+[c[0]],r,6)
        for i in range(8):
            c=rim(.029,.539 if idx==0 else .309); e=rim(-.142,.194)
            quad(bronze,c[i-1],c[i],p[i],p[i-1],Y)
            quad(dark,e[i-1],e[i],c[i],c[i-1])
        if d==5:
            for s in (-1,1):
                tip=V(s*w*.782,high-.284,z-depth-.18)
                rod(bronze,tip,tip+V(.287*s,.387,-2.31-idx*.414),.106,6,.031)
    def crown(self):
        g='Stern'; d=self.d; y=self.y; dark=y(g,'iron'); gold=y(g,'brass'); bronze=y(g,'inset')
        _,level,w,z,depth,cut,*_=GALLERIES[d][-1]; back=V(0,level,z-depth-.225)
        for s in (-1,1):
            for v in (0,1):
                a=back+s*(w-cut)*X+2*depth*v*Z
                rod(gold,a,a+Y*(1.161 if d!=5 else .735),.154,8,.061); knob(gold,a+.869*Y,.184,7)
                if d==24: rod(gold,a+.666*Y,a+1.864*Y,.155,7,.031)
            if d!=5:
                tip=back+Y*(2.073 if d==2 else 1.57); foot=back+s*X*(w-cut+.12)
                hose(gold,curve([foot,foot*.38+tip*.62+.012*Z,tip]),.132,7)
                scroll(gold,back+s*X*1.134+Y*.744,s*X,Y,.748,pi*.912,-1.249,.125,foot)
                scroll(bronze,back+s*X*2.375+Y*.583,s*X,Y,.497,pi*.66,-1.174,.102,tip)
                # Large paired leaf scrolls wrapping from stern to cabin flanks.
                c=V(s*(w+.221),level+.909,z-1.315)
                scroll(gold,c,-Z,Y,1.065,.33,-1.286,.133,V(s*(w-.257),level-.11,z+depth-.238))
                scroll(gold,c-1.486*Z-.242*Y,Z,Y,.626,1.73,1.374,.12,c+Y*1.23-Z*2.073)
                hose(bronze,curve([c+2.23*Z-.918*Y,c+Y*1.09,c-1.516*Z+Y*.817,c-2.05*Z+Y*1.817]),.139,6,.045)
                knob(gold,c-2.05*Z+Y*1.817,.175,7)
                if d==24:
                    a=back+s*(w-cut+.379)*X
                    scroll(gold,a-.719*Y,s*X,Y,.682,pi,-1.35,.145,a-3.617*Y-.633*s*X)
                    scroll(gold,a-1.748*Y,s*X,Y,.57,-1.55,1.12,.107,a-4.233*Y+.17*s*X)
                    knob(y(g,'lamp'),a-.812*Y-Z*.13,.161,7)
        if d in (2,10,24):
            c=back+.824*Y-.158*Z
            ring(gold,c,Z,.571,.094,12); rod(dark,c+.076*Z,c-.075*Z,.534,14)
            rod(y(g,'lamp'),c-.082*Z,c-.197*Z,.319,10,.18)
            for a in sample(0,tau,8)[:-1]:
                v=V(cos(a),sin(a),0); rod(gold,c+v*.38-Z*.088,c+v*.726-Z*.088,.087,6,.022)
        if d in (5,10):
            c=V(0,level,z-.878); scl=1. if d==5 else .756
            revolve(dark,c,Y,[(scl*k,scl*r) for k,r in [(0,1.686),(.34,1.735),(.644,1.166),(2.008,1.14),(2.149,1.322),(2.533,.821),(2.872,.313),(3.877,.132)]],14)
            revolve(y(g,'window'),c,Y,[(scl*.808,scl*1.204),(scl*1.894,scl*1.204)],14,False)
            for a in sample(0,tau,12)[:-1]:
                p=c+V(cos(a),0,sin(a))*scl*1.249; rod(bronze,p+.64*Y*scl,p+2.147*Y*scl,.084,6)
            for k,r in ((.287,1.74),(.729,1.283),(1.933,1.267),(2.242,1.291),(2.82,.522)):
                ring(gold,c+Y*k*scl,Y,r*scl,.073,14)
            knob(gold,c+Y*3.632*scl,.214,7)
            if d==5:
                rod(gold,c+3.479*Y,c+6.117*Y,.108,7,.045)
    def helm(self):
        g='Stern'; y=self.y; iron=y(g,'iron'); gold=y(g,'brass'); bronze=y(g,'inset')
        c=V(0,3.362,-9.02)
        plate(iron,c-1.263*Y,X,-Z,1.491,.76,.193,.159)
        for s in (-1,1): rod(bronze,c+s*X*.493-Y*1.302,c+.112*Y,.138,7,.102)
        c+=Z*.223
        rod(iron,c-.481*Z,c+.286*Z,.244,9); ring(bronze,c,Z,.661,.073,14); ring(gold,c,Z,.755,.04,14,4)
        for a in sample(0,tau,10)[:-1]:
            n=V(cos(a),sin(a),0); rod(gold,c+n*.12,c+n*.956,.041,5,.065); knob(bronze,c+n*.971,.092,6)
        knob(gold,c+.319*Z,.175,7)
        for s in (-1,1):
            c=V(s*3.198,2.047,-9.109)
            revolve(iron,c,Y,[(0,.521),(.187,.561),(.23,.449),(1.36,.445),(1.52,.553)],10)
            for dy in (.25,.713,1.236): ring(gold,c+Y*dy,Y,.443,.055,10,4)
            for dy in np.linspace(.367,1.12,6): ring(bronze,c+Y*dy,Y,.47,.062,10,4)
            rod(y(g,'lamp'),c+Y*1.523,c+Y*1.584,.292,10)
    def spear(self,c,direction,length,r,flare=False):
        y=self.y; g='Bow'; axis=norm(direction); u,v,_=frame(axis); dark=y(g,'iron'); gold=y(g,'brass')
        # Tapered, four-ridged blades with a forged rib, bright edge and paired channel.
        stations=[(-.036,.58),(.044,.976),(.123,.816),(.203,1.03),(.331,.764),(.71,.492),(1,.013)]
        fins=[]
        for k,(s,t) in enumerate(stations):
            q=c+axis*(length*s); x=r*t*(.68 if flare else .819); h=r*t*1.173
            fins.append([q+h*v,q+x*u*.82+h*v*.59,q+x*u,q+x*u*.82-h*v*.59,q-h*v,q-x*u*.82-h*v*.59,q-x*u,q-x*u*.82+h*v*.59])
        for k,(p,q) in enumerate(zip(fins,fins[1:])):
            for j in range(8):
                m=y(g,'blade') if flare and j in (1,2,5,6) else y(g,'shell') if not flare else gold
                quad(m,p[j],p[(j+1)%8],q[(j+1)%8],q[j],p[j]+p[(j+1)%8]-2*c)
        for j in (0,2,4,6):
            hose(dark if j in (0,4) else gold,[p[j] for p in fins],.073 if flare else .053,5,.009)
        revolve(dark,c,axis,[(-1.284,r*.69),(-.897,r*.766),(-.415,r*1.159),(-.142,r*1.131),(.282,r*1.057)],12)
        for s in (-.746,-.25,.217): ring(gold,c+s*axis,axis,r*(.948 if s<-.3 else 1.087),.087,12)
        for side in (-1,1):
            a=c-axis*.231+u*side*r*1.063; rod(gold,a,a+u*side*.216,r*.603,10,r*.471)
            rod(y(g,'lamp'),a+u*side*.216,a+u*side*.247,r*.261,10)
    def head(self):
        g='Bow'; d=self.d; y=self.y; dark=y(g,'iron'); gold=y(g,'brass'); bronze=y(g,'inset'); shell=y(g,'shell')
        if d==2:
            fork=V(0,3.176,22.432); self.spear(fork,V(0,.058,1),5.053,.689)
            hose(shell,curve([V(0,1.516,18.527),V(0,2.006,20.457),fork]),.824,10,.377)
            for s in (-1,1):
                for j in (0,1,2):
                    a=self.h.pt(s,14.185+j,.879-j*.134,.104); b=fork+s*.266*X-(.122+.174*j)*Y
                    p=arc(a,V(s*1.91,.717-.328*j,20.059),b)
                    hose(bronze,p,.163,6,.063); hose(gold,[q+.106*Y for q in p],.057,5)
                scroll(gold,V(s*1.844,2.538,18.385),Z,Y,.746,.866,-1.175,.1,self.h.edge(s,12.03,.581))
        elif d==5:
            # Reverse curl of the knife: a continuous, inlaid silver billet with an open centre.
            pts=curve([V(0,-1.01,18.76),V(0,.111,20.531),V(0,2.163,20.594),V(0,4.593,20.606),V(0,5.879,21.626),V(0,6.048,23.037),V(0,5.21,24.077),V(0,4.106,24.222),V(0,3.276,23.63)],6)
            for i,(m,r) in enumerate(((dark,.869),(bronze,.728),(gold,.451))):
                hose(m,pts,lambda f:r*(1-f**2.11)+.021,10,caps=True)
            for s in (-1,1):
                for i,r in enumerate((.69,.863)):
                    p=[pt+s*X*(r*(1-(j/(len(pts)-1))**2.11)+.011)+Z*(.342 if i==0 else -.078) for j,pt in enumerate(pts)]
                    hose(gold if i==0 else bronze,p,.155,7,.019)
                for j in range(3):
                    a=self.h.pt(s,11.456-j,.888-j*.146,.073); b=V(s*.581,4.47-.87*j,20.535)
                    hose(bronze if j!=1 else gold,curve([a,V(s*2.439,1.813-.531*j,17.84),V(s*1.228,2.183-.625*j,19.659),b]),.192,7,.071)
                scroll(gold,V(s*1.802,1.567,18.753),Z,Y,.783,.43,-1.361,.124,self.h.edge(s,13.27,.761))
            rod(bronze,V(0,2.96,16.343),V(0,5.533,21.867),.159,9,.07)
        elif d==10:
            self.spear(V(0,3.786,21.729),V(0,.136,1),15.823,.917,True)
            for s in (-1,1):
                c=V(s*.627,3.706+s*1.046,21.167)
                self.spear(c,V(s*.35,.248+.331*s,1),12.821,.823,True)
                for j in (0,1,2):
                    a=self.h.edge(s,11.36+j*.675,.38-j*.98); b=V(s*.709,5.083-j*1.279,21.205)
                    p=curve([a,V(s*2.471,2.419-j*1.148,16.318),V(s*1.497,3.382-j*1.234,19.412),b])
                    hose(dark,p,.335,8,.519); hose(gold,[q+s*.335*X for q in p],.179,6,.316)
                    hose(bronze,[q+s*.493*X+.061*Y for q in p],.062,5)
                scroll(gold,V(s*3.56,2.317,13.342),Z,Y,.629,-.71,1.2,.094,self.h.edge(s,9.32,.719))
        else:
            # A gilded avian skull locked into the red cutwater, with two flying cheek pieces.
            tip=V(0,7.364,23.479); hose(dark,arc(V(0,2.628,16.142),V(0,3.29,20.687),tip),.327,9,.081)
            rod(gold,V(0,4.018,19.844),tip,.19,8,.078); knob(gold,tip,.194,7)
            hose(gold,curve([V(0,-1.433,19.187),V(0,-.294,20.562),V(0,2.127,20.726),V(0,3.795,20.361),V(0,5.123,20.671)]),.363,9,.208)
            c=V(0,2.273,20.998)
            revolve(gold,c,Y,[(-1.122,.186),(-.819,.581),(-.382,.692),(-.066,1.004),(.472,.983),(.837,.674),(1.031,.371)],10)
            for s in (-1,1):
                eye=c+s*.446*X+.174*Y+.819*Z; knob(dark,eye,.324,8,Z,.496); knob(y(g,'lamp'),eye+.163*Z,.153,7)
                hose(gold,curve([eye-.396*s*X+.181*Y+.201*Z,eye+s*.063*X+.48*Y+.107*Z,eye+s*.763*X+.849*Y-.432*Z,eye+s*.918*X+1.816*Y-.711*Z]),.239,7,.033)
                for j in range(3):
                    a=self.h.pt(s,11.266+1.514*j,.888-j*.156,.093); b=c+s*.627*X+Y*(.31-j*.729)
                    path=curve([a,V(s*3.719,2.31-j*.968,15.635),V(s*2.513,1.418-j*.69,18.352),b])
                    hose(gold,path,.219,7,.104); hose(bronze,[k+Y*.212 for k in path],.076,6)
                scroll(gold,V(s*1.847,2.041,19.242),Z,Y,.769,.534,-1.36,.176,self.h.edge(s,14.269,.216))
                scroll(gold,V(s*.706,5.36,22.115),Z,Y,.677,.97,-1.25,.099,tip)
                line(bronze,tip,self.h.edge(s,16.229,1.278),1.046,.049)
            for i in range(5):
                a=c+X*(i-2)*.207-.483*Y+Z*.604; rod(bronze,a,a-Y*.554,.1,6,.057)

def carvings(h):
    o=Ornament(h)
    for i,p in enumerate(GALLERIES[h.d]): o.tier(p,i)
    o.crown(); o.helm(); o.head(); relief(o)
