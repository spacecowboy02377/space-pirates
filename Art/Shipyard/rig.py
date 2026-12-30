"""The four sail plans. Cloth parameterisation doubles as damage-space UV0."""
import random
from forge import *
from paint import fabric

class Rig:
    def __init__(self,h):
        self.h=h; self.y=h.y; self.d=h.d; self.rng=random.Random(503+self.d)
    def paint(self,kind):
        if kind not in self.y.materials:
            ident='%02d_%s'%(self.d,kind)
            self.y.paints[ident]=fabric(self.d,kind)
            self.y.mat(kind,'cloth','ffffff',.115 if self.d!=10 else .03,.36,(.14,.14,.14) if kind!='flag' else (0,0,0),ident)
        return kind
    def mast(self,g,z,top,rake=0,platforms=(),base=2,large=True,flag=0):
        y=self.y; iron=y(g,'iron'); brass=y(g,'brass'); spar=y(g,'inset')
        def at(h): return V(0,h,z+rake*(h-base)/(top-base))
        w=norm(at(top)-at(base)); r=.335 if large else .245
        rod(spar,at(base),at(top),r,11,.103)
        revolve(iron,at(base),w,[(0,r*2.22),(.16,r*2.32),(.29,r*1.89),(.76,r*1.51),(1.05,r*1.34)],10)
        for dy in (.15,.69,1.07): ring(brass,at(base+dy),w,r*(2.23-dy*.82),.057,10,4)
        for f in (.11,.165,.29,.43,.56,.68,.76,.895,.95):
            c=at(lerp(base,top,f)); rod(iron,c-.111*w,c+.111*w,lerp(r,.103,f)+.063,9)
            rod(brass,c+.04*w,c+.091*w,lerp(r,.103,f)+.077,9)
        for h in platforms:
            cp=at(h); R=1.196 if large else .924
            revolve(iron,cp,Y,[(-.929,.31),(-.441,R*.82),(-.201,R),(-.11,R+.112),(0,R+.102)],12)
            for hh,rr in ((-.29,R),(.038,R+.075),(.94,R*1.119)):
                ring(brass,cp+Y*hh,Y,rr,.064,12,4)
            for a in sample(0,tau,12)[:-1]:
                q=V(cos(a),0,sin(a)); rod(spar,cp-.687*Y+q*R*.581,cp+q*R*1.12+.99*Y,.061,5,.039)
                if h==platforms[-1]: rod(iron,cp+q*R*1.135+Y*.91,at(top-.12),.021,4,caps=False)
        if large:
            h=platforms[0] if platforms else top-3
            for s in (-1,1):
                def ends(t):
                    sweep=(-3.86 if s<0 else -.47) if self.d in (2,24) else 1.74
                    foot=self.h.edge(s,z+sweep+(t-.5)*3.32,.5,.22); tip=at(h-.22)+s*X*.838+(t-.5)*Z*1.21-.453*Z
                    return foot,tip
                for i in range(5):
                    foot,tip=ends(i/4); rod(iron,foot,tip,.044 if i in (0,4) else .03,5)
                    rod(brass,foot-.47*Y,foot+.16*Y,.091,6,.128); ring(brass,foot+.23*Y,X,.132,.047,7,4)
                    rod(iron,foot-.15*Y,foot-1.456*Y+s*.231*X,.072,5)
                for t in np.arange(.06,.962,.74/(h-2)):
                    rod(spar,lerp(*ends(0),t),lerp(*ends(1),t),.028,4,caps=False)
                line(iron,at(top-.36),self.h.edge(s,z-5.11 if self.d in (2,24) else min(17.1,z+4.61),.95),.48,.029)
        rod(brass,at(top-.416),at(top+.348),.136,8,.026); knob(brass,at(top-.14),.17,7)
        if flag: self.flag(g,at(top-.354),flag)
        return at
    def flag(self,g,c,length):
        d=self.d; width=length*(.635 if d==2 else .432 if d==5 else .323)
        def fn(u,v):
            cut=1-(.26 if d==10 else .118)*(1-abs(2*v-1))**1.4*u**1.4
            t=u*cut
            return c+V(.16*sin(v*pi)+.374*sin(8*t+.64*v)*t,width*(v-1)+.236*sin(6.58*t+v)*t+.31*t,-length*t)
        m=self.y.batch(g,self.paint('flag'),'Colours_'+g+'_'+str(int(c[2])))
        sheet(m,fn,17,9,two=True); hose(self.y(g,'brass'),[fn(0,t) for t in sample(0,1,6)],.038,5)
    def yardarm(self,g,a,b,r=.115):
        m=self.y(g,'inset'); brass=self.y(g,'brass'); iron=self.y(g,'iron'); u=norm(b-a); mid=(a+b)*.5
        for q in (a,b):
            w=norm(q-mid); rod(m,mid,q+w*.336,r*1.338,8,r*.574)
            rod(iron,q-w*.32,q+w*.05,r*1.111,8); knob(brass,q+w*.355,r*1.421,7)
            for f in (.16,.55,.873):
                c=lerp(mid,q,f); rod(brass,c-w*.068,c+w*.068,r*(1.57-.76*f),7)
    def square(self,g,name,pole,top,bottom,width,skew,kind='silk',slash=0):
        y=self.y; digital=self.d==24; along=cos(skew)*X+sin(skew)*Z; wind=cos(skew)*Z-sin(skew)*X
        # The two planes share UVs and a sewn perimeter but have opposed winding.
        # Hand trim the leeches; individual loose cells are still part of the same renderer.
        def fn(u,v):
            q=2*u-1; across=width*.5*q*(1+.162*(1-v)**1.45-.034*sin(v*pi))
            y0=bottom+(1-q*q)*(1.39 if digital else 1.66)+slash*q
            h=lerp(y0,top,v); billow=(1-.36*q*q)*sin(pi*v)**.87 if 0<=v<=1 else 0
            folds=.086*sin(12*pi*u+.7*v)+.052*sin(26*pi*u+2.72*v)
            return pole(h)+along*across+wind*(.353+(top-bottom)*(.36*billow+.055*(1-v)*(1-q*q))+folds*sin(pi*v))
        nu,nv=(40,24) if digital else (24,15); cur=y.batch(g,self.paint(kind),'Curtain_'+name)
        if digital:
            rng=self.rng
            omit={(i,j) for j in range(nv-1) for i in (0,1,nu-2,nu-1) if rng.random()<(.33 if i in (0,nu-1) else .09)}
            sheet(cur,fn,nu,nv,two=True,keep=lambda i,j:(i,j) not in omit)
            for s in (-1,1):
                for k in range(30):
                    u=(1 if s>0 else 0)+s*rng.uniform(.002,.079); v=rng.uniform(.025,.975); scale=rng.uniform(.32,1.13)
                    a=fn(u,v)+wind*rng.uniform(-.314,.452); u0=along*(width/nu*.48*scale); v0=Y*((top-bottom)/nv*.47*scale)
                    spark=y(g,'lamp') if k%3 else y(g,'brass')
                    quad(spark,a-u0-v0,a+u0-v0,a+u0+v0,a-u0+v0); quad(spark,a-u0-v0,a-u0+v0,a+u0+v0,a+u0-v0)
        else: sheet(cur,fn,nu,nv,two=True)
        self.yardarm(g,fn(0,1),fn(1,1))
        for i in (0,1):
            if not digital: hose(y(g,'brass'),[fn(i,v) for v in sample(0,1,nv)],.052,5)
            a=fn(i,1); b=fn(i,0); line(y(g,'iron'),a,pole(top+1.51),.148,.031)
            line(y(g,'iron'),b,pole(bottom-.503),.16,.025)
            knob(y(g,'brass'),b,.126,6)
        for u in ((.075,.925) if digital else (.19,.81)):
            hose(y(g,'inset'),[fn(u,v)+wind*.026 for v in sample(0,1,nv)],.033,5)
        hose(y(g,'brass'),[fn(u,0) for u in sample(0,1,nu)],.043,5)
    def knife(self,g,name,heel,head,foot,bend=1,torn=False,kind='great'):
        # A twisted lateen; the yard itself follows the long leading diagonal.
        y=self.y; rng=self.rng; a,b,c=map(np.asarray,(heel,head,foot))
        # Oppose the forward weather face to the main. The two long yards describe a fork head-on.
        flip=g=='ForeSail' and self.d in (5,10)
        if flip: a,b,c=[p*[-1,1,1] for p in (a,b,c)]
        axis=norm(c-a)
        normal=norm(cross(axis,Y)); normal=normal if normal[0]<0 else -normal
        if flip: normal=-normal
        n,m=(33,28) if torn else (24,19)
        def fn(u,v):
            leading=lerp(a,b,v); trailing=lerp(c,b+.48*axis,v)-axis*(sin(pi*v)**1.22)*(.681 if name=='Cache' else 1.87)
            w=sin(pi*u); q=sin(pi*v)
            pt=(lerp(leading,trailing,u)+Y*(1.35*w*(1-v)**2)+normal*(bend*(q*(2.14+.72*w)+.8*(1-v)*w)
                +(.063*sin(16*pi*u+3*v)+.04*sin(23*pi*u))*q)-Y*(.46*u*v))
            if self.d in (5,10):
                # Pull the peak outboard so the ratlines stay inside the camber.
                sign=1 if flip else -1
                peak={'Jib':1.91,'Razor':2.25,'Scimitar':2.04,'Stiletto':1.57,'AmberKnife':3.123,'SunShred':3.319}[name]
                pt[0]=sign*(lerp(lerp(abs(a[0]),1.194,u),peak,v)+q*(2.98-.41*u+.23*w+.024*sin(12*pi*u)))
                pt[2]=lerp(lerp(a[2],b[2],v),lerp(c[2],b[2]-.669,v),u)+q*lerp(.416,1.837,u)
            return pt
        keep=None
        if torn:
            edge=[rng.choice((0,0,0,1,1,2,3))+(1 if j<5 else 0) if 0<j<m-2 else 0 for j in range(m)]
            base=[rng.choice((0,0,0,1,1,2)) if 1<i<n-2 else 0 for i in range(n)]
            edge[8]=5; edge[20]=5; base[4]=4; base[13]=3
            keep=lambda i,j: i<n-edge[j] and j>=base[i] and not ((i,j) in ((28,16),(3,3),(6,2)))
        sheet(y.batch(g,self.paint(kind),'Curtain_'+name),fn,n,m,two=True,keep=keep)
        luff=[fn(0,v) for v in sample(0,1,m)]; clew=fn(1,0)
        hose(y(g,'inset'),luff,.161,7,.074,True)
        for j in (1,4,8,12,16,m-1):
            p=luff[j]; w=norm(luff[j+1]-luff[j-1]); rod(y(g,'brass'),p-.078*w,p+.078*w,.159,7)
        knob(y(g,'brass'),luff[-1],.184,7)
        for um in (.0,.455,.72,1.):
            if torn and um==1: continue
            hose(y(g,'brass') if um in (0,1) else y(g,'inset'),[fn(um,t) for t in sample(0,1,m)],.043 if um in (0,1) else .026,5)
        if torn:
            for j in (1,4,7,11,16,21,24):
                t=j/m; p=fn(1-edge[j]/n,t)
                def rib(u,v): return p+axis*(u*(1.31-j*.024))+Y*(-u*.91+.42*v*(1-u*.96))+normal*(.19*sin(pi*u))
                sheet(y.batch(g,'great','Curtain_'+name),rib,5,2,two=True,tex=lambda u,v:(.927+.073*u,t+.026*v))
            for v in (.32,.672): hose(y(g,'inset'),[fn(u,v) for u in sample(0,.923,n)],.048,5)
        else: hose(y(g,'brass'),[fn(t,0) for t in sample(0,1,n)],.041,5)
        for p in (luff[0],clew):
            knob(y(g,'brass'),p,.152,6); z=min(18,max(-17,p[2])); s=1 if p[0]>0 else -1
            line(y(g,'iron'),p,self.h.edge(s,z,1),.41,.037)
            line(y(g,'iron'),p,self.h.edge(-s,z-1,1),.39,.021)
        line(y(g,'iron'),luff[-1],clew,.29,.029)
    def wing(self,g,which,s,front,rear,span):
        y=self.y; side='Port' if s<0 else 'Starboard'; name='Curtain_Wing'+which+side
        def wingpoint(u,v):
            z=lerp(rear,front,v)+(front-rear)*u*(.54-.361*v)
            root=self.h.pt(s,z,.238)
            return root+X*s*u*span*(.96+.12*sin(v*pi))+Y*(.27-.59*u-3.26*u*(1-v)**2+.641*sin(pi*u)+.71*sin(pi*v)*(1-u))
        sheet(y.batch(g,self.paint('silk'),name),wingpoint,15,12,two=True)
        for u in (0,.53,1): hose(y(g,'brass'),[wingpoint(u,v) for v in sample(0,1,12)],.064 if u!=.53 else .033,5)
        for v in (0,.46,1): hose(y(g,'iron'),[wingpoint(u,v) for u in sample(0,1,15)],.096 if v!=.46 else .041,6)
        for v in (0,.5,1): knob(y(g,'brass'),wingpoint(0,v),.246,7)
        line(y(g,'iron'),wingpoint(1,0),self.h.pt(s,rear,.62),.29,.041)
    def plan(self):
        d=self.d; f='ForeSail'; a='AftSail'; iron=self.y(a,'iron')
        if d==2:
            front=self.mast(f,10.97,19.94,-.42,[15.46]); main=self.mast(a,-2.63,27.35,-.49,[14.63,24.44]); miz=self.mast(a,-12.51,23.97,-.32,[19.34],base=8.774,large=False,flag=5.04)
            line(self.y(f,'iron'),front(19.63),V(-2.03,18.38,10.44),.04,.058)
            self.square(a,'Moonwake',main,13.61,5.14,15.82,.704,'great')
            self.square(a,'Topsail',main,20.21,13.97,13.69,.708)
            self.square(a,'Royals',main,25.73,20.49,10.29,.74)
            self.knife(f,'Forescythe',(-1.68,4.31,20.84),(-2.03,18.38,10.44),(-2.88,6.04,6.49),.91,False,'silk')
            for s in (-1,1):
                self.wing(f,'Fore',s,12.28,-.17,6.29); self.wing(a,'Aft',s,-1.74,-16.643,7.07)
            heads=[front(19.7),main(27.03),miz(23.5)]
        elif d==5:
            front=self.mast(f,9.49,23.34,-2.52,[18.81]); main=self.mast(a,-1.17,26.79,-2.67,[22.63]); miz=self.mast(a,-11.18,20.52,-.461,[17.19],base=3.978,large=False,flag=4.49)
            self.knife(f,'Jib',(-.984,5.53,21.68),(1.63,22.56,8.45),(-.176,8.76,12.02),.82)
            self.knife(f,'Razor',(-4.1,4.78,16.64),(2.25,24.58,4.26),(2.36,6.06,4.02),1.34)
            self.knife(a,'Scimitar',(-3.916,4.97,5.914),(2.04,26.03,-7.18),(3.29,6.24,-8.96),1.38)
            self.knife(a,'Stiletto',(-2.61,6.53,-7.016),(1.57,18.67,-15.89),(2.61,10.67,-16.19),.745)
            for g,p,q in [(f,front(22.9),V(2.25,24.58,4.26)),(f,front(22.9),V(1.91,22.56,8.45)),(a,main(26.64),V(-2.04,26.03,-7.18)),(a,miz(20.38),V(-1.57,18.67,-15.89))]: line(self.y(g,'iron'),p,q,.068,.063)
            heads=[front(23.12),main(26.53),miz(20.29)]
        elif d==10:
            front=self.mast(f,8.59,23.92,.17,[20.64],flag=4.196); main=self.mast(a,-3.72,24.62,.12,[21.01],flag=4.562)
            self.knife(f,'AmberKnife',(-5.129,9.95,14.56),(3.123,21.94,5.041),(3.569,7.16,3.78),1.24,True)
            self.knife(a,'SunShred',(-5.129,8.65,2.821),(3.319,22.61,-7.1),(4.629,6.14,-9.862),1.24,True)
            heads=[front(23.61),main(24.36)]
            for g,p,q in [(f,heads[0],V(3.123,21.94,5.041)),(a,heads[1],V(-3.319,22.61,-7.1))]: line(self.y(g,'iron'),p,q,.114,.045)
            for s in (-1,1): line(iron,main(20.61),self.h.edge(s,-16.3,6),.446,.044)
        else:
            front=self.mast(f,8.768,24.624,-.21,[15.11,22.24]); main=self.mast(a,-3.48,28.72,-.35,[16.557,26.62]); miz=self.mast(a,-13.083,19.95,-.15,[18.404],base=9.04,large=False)
            self.square(a,'PixelSkull',main,15.47,5.63,17.29,.854,'great')
            self.square(a,'StaticCrown',main,24.53,17.67,10.8,.749)
            self.square(f,'Violet',front,14.647,6.083,13.55,.745)
            self.square(f,'Flash',front,22.04,15.99,9.107,.791)
            self.square(a,'Afterimage',miz,17.15,11.19,8.681,.751)
            self.knife(f,'Cache',(-.726,7.62,23.272),(.34,20.75,14.209),(.327,8.921,15.914),.859,False,'silk')
            line(self.y(f,'iron'),front(22.24),V(.34,20.75,14.209),.18,.045)
            heads=[front(24.279),main(28.32),miz(19.773)]
        for i,(first,last) in enumerate(zip(heads,heads[1:])):
            sag=.218 if not i and d==2 else 1.278
            line(iron,first,last,sag,.046); line(iron,first-.36*Y,last-.52*Y,.401 if sag<1 else 1.517,.023)
        nose={2:V(0,3.167,23.051),5:V(0,5.361,21.713),10:V(0,4.513,21.126),24:V(0,7.363,23.48)}[d]
        line(self.y(f,'iron'),heads[0],nose,.107,.055)
        for s in (-1,1):
            foot=7.152+s*2.49 if d==24 else 16.043
            line(self.y(f,'iron'),heads[0]-Y*2.49,self.h.edge(s,foot,.881),.389,.028)

def sailplan(h): Rig(h).plan()
