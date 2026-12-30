"""Aft relief: cut transom panels, cooling vanes, chased brackets and a roof armillary."""
from forge import *

def relief(o, *, upper=True):
    from carving import GALLERIES
    y=o.y; g='Stern'; d=o.d; gold=y(g,'brass'); iron=y(g,'iron'); inlay=y(g,'inset'); lamp=y(g,'lamp')
    h=o.h; c=V(0,1.676,-20.089); b=h.width(-20); back=GALLERIES[d][0]
    ledge=back[3]-back[4]
    if d==2:
        # A pearl-inlaid fan of tapering stern plates feeding the nacelle struts.
        for s in (-1,1):
            for k in range(4):
                def point(u,v):
                    width=lerp(1.315,3.58,v); f=(u+k)/4
                    return V(s*(width*f+.011*(2*u-1)),lerp(-2.21+.526*f,1.739,v),-20.113-(1-f*f)*(.12+.471*v))
                sheet(y(g,'shell'),point,1,3,reverse=s>0)
                hose(inlay,[point(1,t) for t in sample(0,1,5)],.045,5)
            for k in (1,2):
                scroll(gold,V(s*1.173*k,.963,-20.722+.083*k),s*X,Y,.427,pi*.13,1.12,.092)
        hose(gold,[V(0,-2.456,-20.312),V(0,.138,-20.541),V(0,1.896,-20.759)],.132,7)
    elif d==5:
        plate(iron,c-.976*Y,-X,Y,3.864,2.661,.25,.427)
        for k in range(6):
            a=c+V(0,-.187-k*.344,-.226)
            plate(inlay,a,-X,Y,2.994-.092*k,.277,.158,.106,.044)
            box(lamp,a-.087*Z,(1.319,.046,.028))
        for s in (-1,1):
            for x in (.86,1.19,1.65):
                pts=[c+V(s*(x+.817),-.219,.016),c+V(s*x,-.748,-.356),c+V(s*x,-1.618,-.346),c+V(s*(x+.446),-2.59,-.14)]
                hose(gold if x==1.65 else iron,curve(pts),.092 if x==1.65 else .117,6)
    elif d==10:
        plate(inlay,c-.648*Y,-X,Y,7.46,1.321,.195,.418)
        for s in (-1,1):
            scroll(gold,V(s*1.228,1.003,-20.352),s*X,Y,.641,pi*.536,-1.15,.103)
            scroll(gold,V(s*2.458,1.17,-20.353),s*X,Y,.536,pi*.501,1.07,.094)
            plate(iron,V(s*3.06,1.053,-20.252),-X,Y,1.085,.798,.121,.281)
        ring(gold,c-Y*.672-Z*.272,Z,.513,.081,12); knob(lamp,c-Y*.672-Z*.284,.275,8,Z,.832)
    else:
        # Black-and-gold grille above the Ghost's paired louvres; no protruding fuselage.
        plate(iron,c-Y*.551,-X,Y,9.875,.994,.217,.194)
        for i in range(-5,6):
            a=c-Y*.568+X*i*.856-Z*.171; plate(inlay,a,-X,Y,.762,.73,.111,.088)
            rod(iron,a,a-Z*.107,.303,8); ring(gold,a-Z*.126,Z,.289,.043,8,4)
            rod(gold,a-Z*.119,a-Z*.151,.117,7)
        for k in (-.081,-1.026): rod(gold,c+Y*k-Z*.209-X*4.992,c+Y*k-Z*.209+X*4.992,.067,6)
    for s in (-1,1):
        # Cornice brackets terminate in luminous faceted lanterns, not floating light points.
        for i in range(3):
            x=(.36+.285*i)*s*b
            root=V(x,1.056,-19.974); tip=V(x*s*.018+x,1.93,ledge-.212)
            hose(iron,arc(root,V(x,1.04,ledge-.151),tip,6),.177,7)
            hose(gold,arc(root-.09*Y,V(x,.824,ledge-.324),tip-.085*Z,6),.062,5)
        a=V(s*(back[2]-.436),2.335,ledge+.69)
        rod(inlay,a-.488*Y,a+1.258*Y,.128,7)
        revolve(lamp,a,Y,[(.322,.17),(.466,.285),(.945,.25),(1.046,.168)],7)
        for k,r in ((.363,.309),(.986,.268)): rod(gold,a+Y*k,a+Y*(k+.119),r,7,r*.831)
        for i in range(4):
            v=V(cos(i*pi/2),0,sin(i*pi/2)); rod(iron,a+.411*Y+v*.298,a+1.017*Y+v*.266,.034,4)
        knob(gold,a+1.256*Y,.147,6)
    # These fittings stay on the hull when the upper gallery is lifted in deck view.
    if not upper: return
    # Vertical braces at each sheer break read from the elevated follow camera.
    for level,(low,high,w,z,depth,cut,nx,nz) in enumerate(GALLERIES[d]):
        for side in (-1,1):
            for end in (-1,1):
                foot=V(side*(w+.186),low+.087,z+end*(depth-cut-.011))
                shoulder=foot+.286*side*X+.122*end*Z+Y*.284
                elbow=foot+.149*side*X+.331*end*Z+Y*(high-low-.504)
                top=foot+Y*(high-low-.051)+.126*side*X+.441*end*Z
                def rib(a,b,c,d):
                    return [(1-t)**3*a+3*t*(1-t)**2*b+3*t*t*(1-t)*c+t**3*d for t in sample(0,1,10)]
                hose(inlay,rib(foot,shoulder,elbow,top),.179,6)
                hose(gold,rib(foot+.089*side*X,shoulder+.158*side*X,elbow+.164*side*X,top+.109*side*X),.063,5)
                knob(gold,shoulder,.199,6)
                if d==10:
                    for k in (.55,.812):
                        p=lerp(foot,top,k)+X*side*.236
                        ring(gold,p,X,.301,.06,9,4)
                        knob(inlay,p,.184,6)
    _,y0,w,z,depth,cut,*rest=GALLERIES[d][-1]
    if d in (2,24):
        seat=V(0,y0+.054,z-1.141)
        # Brass and stained glass cupola with articulated meridian circles.
        revolve(iron,seat,Y,[(0,2.071),(.111,2.182),(.312,1.894),(.482,1.723)],16)
        revolve(y(g,'window'),seat,Y,[(.399,1.754),(.931,1.565),(1.273,1.036),(1.435,.29)],16)
        for k,r in ((.217,2.054),(.472,1.759),(1.323,.873)): ring(gold,seat+Y*k,Y,r,.078,16,5)
        for t in sample(0,tau,12)[:-1]:
            v=V(cos(t),0,sin(t)); hose(gold,curve([seat+Y*.427+v*1.836,seat+Y*.948+v*1.603,seat+Y*1.33+v*1.046,seat+Y*1.473+v*.262],3),.053,5)
        center=seat+2.106*Y
        knob(lamp,center,.277,9); rod(gold,seat+1.29*Y,center+Y*.916,.071,6,.042)
        for axis in [Z,norm(Y+.51*X),norm(X-.5*Y)]: ring(gold,center,axis,.625,.049,16,4)
    # Parapet lattice along both sides of the upper gallery.
    for s in (-1,1):
        for end in (-1,1):
            a=V(s*(w-cut),y0,z+end*depth); b=V(s*w,y0,z+end*(depth-cut))
            rod(gold,a+.688*Y,b+.688*Y,.066,6)
            for f in (.167,.5,.833): rod(inlay,lerp(a,b,f),lerp(a,b,f)+.688*Y,.043,5)
        a,b=[V(s*w,y0,z+end*(depth-cut)) for end in (-1,1)]
        rod(gold,a+.688*Y,b+.688*Y,.062,6)
        for f in sample(0,1,11): rod(inlay,lerp(a,b,f),lerp(a,b,f)+.688*Y,.047,5)
