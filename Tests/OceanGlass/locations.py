"""Design witnesses (not images). Solve the mirror ray using the two moving shells."""
import numpy as np
from PIL import Image
from fixture import SURFACE


def basis(frame, rate):
    x,y,z=.21,frame / 30 * rate + 1.65,-.51
    a,b,c=np.cos([x,y,z]); d,e,f=np.sin([x,y,z])
    return np.array([[1,0,0],[0,a,-d],[0,d,a]]) @ np.array([[b,0,e],[0,1,0],[-e,0,b]]) @ np.array([[c,-f,0],[f,c,0],[0,0,1]])


def point(lon, lat):
    l,t=np.deg2rad([lon,lat]); return np.array([np.cos(l)*np.cos(t),np.sin(t),-np.sin(l)*np.cos(t)])


def sample(d, img, r=14):
    x,y=int(((np.arctan2(-d[2],d[0])/(2*np.pi)+.5)%1)*4096),int((.5-np.arcsin(d[1])/np.pi)*2048)
    return img[y-r:y+r+1][:,np.arange(x-r,x+r+1)%4096]


if __name__ == '__main__':
    sun=np.array([.41,.84,-.37]); sun/=np.linalg.norm(sun)
    weather=np.asarray(Image.open(SURFACE/'Clouds.png'))[:,:,3]/255
    earth=np.asarray(Image.open(SURFACE/'Earth.png')); r,g,b=earth.transpose(2,0,1)
    sea=(r<=15)&(g<=84)&(b>=45)
    for lon,lat in [(-145,25),(-136,17),(-165,32),(-170,12),(-180,22),(-115,27),(-108,23),(-110,24),(-121,36),(-122,38),(-97,22),(-98,26),(-105,34),(-109,36),(-99,45),(140,34),(117,18),(115,28),(88,44),(92,38),(76,20),(60,25),(21,30),(13,25),(1,13),(-20,22),(-40,27),(-45,69),(-10,60),(-70,42)]:
        base=point(lon,lat); ocean=sample(base,sea,55).mean(); picks=[]
        for t in range(0,3140,5):
            n=basis(t*30,.002)@base; mu=n@sun
            if not .43<mu<.95: continue
            v=2*mu*n-sun; h=965*mu
            c=(965*n + (np.sqrt(h*h+973**2-965**2)-h)*v)/973
            alpha=sample(basis(t*30,.006).T@c,weather,25)
            picks.append((round(alpha.mean(),3),t,round(mu,3),round(alpha[25,25],3)))
        if picks: print((lon,lat),round(ocean,2),min(picks),max(picks),min(picks,key=lambda s:s[0]+abs(s[2]-.55)))
