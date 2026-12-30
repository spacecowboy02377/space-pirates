"""Audit the locked Observatory maps without rebuilding or fetching source art."""
import json
import re
import sys
from PIL import Image
import numpy as np
from fixture import OUT, ROOT, SURFACE, EARTH, NIGHT, sha


def audit():
    # Check every texel against the independent convention used to suppress ocean lights.
    files={'Earth':EARTH,'Night':NIGHT}
    for name,digest in files.items():assert sha((SURFACE/(name+'.png')).read_bytes())==digest
    image=np.asarray(Image.open(SURFACE/'Earth.png')); red,green,blue=image.transpose(2,0,1)
    night=np.asarray(Image.open(SURFACE/'Night.png'))[:,:,0]
    sea=(red<=15)&(green<=84)&(blue>=45)
    x=np.arange(256)/255
    lin=np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4).astype('f')
    def ease(a,b,x):
        u=np.clip((x-a)/(b-a),0,1);return u*u*(3-2*u)
    f=(1-ease(.0037,.00478,lin[red]))*ease(.022,.044,lin[blue]-lin[green])*(1-ease(.067,.088,lin[green]))*(1-ease(0,.001,lin[night]))
    assert np.max(f[~sea])==0 and not np.any(f[night>=4])
    area=np.sin(np.pi*(np.arange(len(sea))+.5)/len(sea));area/=area.sum()
    wet=(f>.5)
    result={'maps':files,'pixels':int(f.size),'referenceWet':int(sea.sum()),'strong':int(wet.sum()),'falseOnReferenceDry':int(np.count_nonzero(f[~sea])),
        'anyWet':int((f>0).sum()),'strongFractionOfWet':float(wet.sum()/sea.sum()),'areaFraction':float(wet.mean(axis=1)@area),'brightCityFalse':int((wet&(night>=4)).sum()),
        'maxSeam':float(np.abs(f[:,0]-f[:,-1]).max()),'meanSeam':float(np.abs(f[:,0]-f[:,-1]).mean()),'maxPolarDifference':float(max(np.ptp(f[0]),np.ptp(f[-1])))}
    rock=Image.open(SURFACE/'rock_M.png');smooth=.18+.36*np.asarray(rock)[:,:,3]/255
    result['stockSmoothness']=np.quantile(smooth,[0,.01,.5,.99,1]).tolist()
    patches={}
    for name,lon,lat,expect in [('Sahara',10,24,0),('Amazon',-64,-6,0),('Greenland',-43,74,0),('Pacific',-145,-20,1),('Atlantic',-31,27,1),('Indian',75,-32,1),('Australia',134,-24,0),('Siberia',92,64,0),('Baja gulf',-110,25.5,1),('Antarctic ice',30,-78,0)]:
        x=int((lon+180)*4096/360);y=int((90-lat)*2048/180);patch=f[y-5:y+6,x-5:x+6]
        patches[name]=[lon,lat,float(patch.mean())];assert abs(patch.mean()-expect)<.08,(name,patch.mean())
    result['sites']=patches
    # Cross-check against the independent native-resolution Blue Marble topography source.
    observatory=ROOT/'Art/Observatory'
    src=json.loads((observatory/'inputs.json').read_text(encoding='utf8'))['day']
    path=observatory/'sources'/src['file'];assert sha(path.read_bytes())==src['sha256']
    old=Image.MAX_IMAGE_PIXELS
    try:
        Image.MAX_IMAGE_PIXELS=234000000
        with Image.open(path) as im:
            assert tuple(src['size'])==im.size
            ref=np.asarray(im.resize((4096,2048),Image.Resampling.LANCZOS),dtype='f')
    finally:Image.MAX_IMAGE_PIXELS=old
    r,g,b=ref.transpose(2,0,1)
    # Native source high-confidence dry interior; omit resample coast and the repaired NE fill corner.
    dry=(r>25)&(b<.55*r+.45*g+1)
    dry[:90,-520:]=False
    inner=dry.copy()
    for off in [-1,1]:
        inner&=np.roll(dry,off,axis=0)&np.roll(dry,off,axis=1)
    assert not np.any(inner&wet) and inner.sum()>1_900_000 and result['strongFractionOfWet']>.98
    result['original']={'digest':src['sha256'],'credit':src['credit'],'dryInterior':int(inner.sum()),'strongOnDryInterior':int((inner&wet).sum()),'strongOnDryUntrimmed':int((dry&wet).sum())}
    return result


if __name__=='__main__':
    result=audit();print(json.dumps(result,ensure_ascii=True))
    if len(sys.argv)>1:
        label=sys.argv[1];assert re.fullmatch(r'[\w-]+',label)
        (OUT/label/'maps.json').write_text(json.dumps(result,indent=2)+'\n')
