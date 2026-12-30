"""Contact sheets from the named raw captures. No painting, grading or compositing on top of the art."""
from base import check
from measure import ids,load,ends
from PIL import Image,ImageFont,ImageDraw
import sys
out=check(sys.argv[1]);pics=out/'proof';pics.mkdir(exist_ok=True)
m=load(out/'metrics.json')['data']
ships=['Keelwing','Silk Knife','Shearwater','Secondhand Ghost']
main='#efece6';base='#97aebe';gold='#ffb772';aqua='#70d8d3';bg='#0b111a';line='#26323f'
def f(size,name='seguisb'):return ImageFont.truetype('C:/Windows/Fonts/'+name+'.ttf',size)
def txt(im,x,y,t,col=main,size=22,font='seguisb',align='lt'):
    ImageDraw.Draw(im).text((x,y),t,col,font=f(size,font),anchor=align)
def bar(im,y):ImageDraw.Draw(im).line([36,y,im.width-36,y],line,1)
def frame(im,x,y,k,view,mode,group='web',box=None,size=None):
    path=out/(mode+'-'+group)/(k+'-'+view+'.png')
    with Image.open(path) as raw:
        tile=raw.convert('RGB');tile=tile.crop(box) if box else tile
        if size:tile=tile.resize(size,Image.Resampling.LANCZOS)
        im.paste(tile,(x,y))
def sheet(w,h,tag,title,description):
    im=Image.new('RGB',(w,h),bg)
    txt(im,36,30,'SOLAR CUTTHROATS     /     RIVEN HULL',gold,17,'consolab');txt(im,w-36,30,tag,aqua,17,'consolab','rt')
    txt(im,36,63,title,main,38);txt(im,36,122,description,base,21,'segoeui');bar(im,163);return im
def save(im,name):im.save(pics/(name+'.png'));print(name,im.size)

def lead():
    im=sheet(1852,1276,'01    /    FLIGHT    +    7.0 s','The end of a ship should look broken, not capped.',
        'Secondhand Ghost   /   Stern joint, 16 m.  The black plate moves inward. Folded steel, split frames and two severed copper feeds take its place.')
    for x,kind,label in [(36,'base','CURRENT     /     FLAT IRON'),(932,'trial','PROTOTYPE     /     RECESSED 1.64 m')]:
        txt(im,x,184,label,base if kind=='base' else aqua,18,'consolab')
        frame(im,x,219,'24','stern',kind,box=(320,90,1204,726))
        frame(im,x,893,'10','quarter',kind,box=(147,255,1031,583))
    txt(im,36,866,'Shearwater   /   Eye to aim 56 m. Both exposed faces remain readable after the loose plates have gone.',main,20)
    txt(im,36,1241,'Matched 1:1 crops     /     1440 × 810     /     HDR optics     /     Identical camera and section poses     /     No extra particles',base,17,'consola')
    save(im,'01-before-after')

def gallery(mgd=False):
    mode='pose' if mgd else 'web';tag='04    /    MANAGED MESH REPLAY' if mgd else '02    /    FLIGHT'
    title='The managed meshes in their own breakup poses' if mgd else 'Four cuts per hull, fitted to the original section edges'
    desc='Recorded C# positions, UVs, triangles and seven local transforms in the same WebGL camera. This is not a Unity or HDRP screenshot.' if mgd else 'Flight renderer   /   16 m to the joint   /   7 seconds after the split. Figures count pixels changed in the full view, not just this crop.'
    im=sheet(1916,1794,tag,title,desc)
    for i,label in enumerate(['BOW   /   AFT FACE','HULL   /   FORWARD FACE','HULL   /   AFT FACE','STERN   /   FORWARD FACE']):
        txt(im,36+i*464,188,label,aqua,18,'consolab')
    for j,k in enumerate(ids):
        y=230+385*j
        txt(im,36,y,k+'   /   '+ships[j],main,22)
        txt(im,1880,y+3,'+ {:,} TRIANGLES    /    3 MESHES'.format(m[k]['triangles']),gold,16,'consolab','rt')
        for i,view in enumerate(ends):
            x=36+i*464;frame(im,x,y+37,k,view,'trial',mode,(222,78,1212,738),(450,300))
            txt(im,x,y+348,f"{m[k][mode][view]['pixels']['24']:,}  px  /  Δ ≥ 24",base,16,'consola')
    save(im,'04-managed' if mgd else '02-fleet')

def marks():
    im=sheet(1682,1516,'03    /    LIVE CONTACT','A visible scar is not a hole in the hull.',
        'Storm lance, 65 m firing solution   /   Camera 13.6 m from impact. The same shell blocks each ray in all three states. These views do not change in the prototype.')
    for i,label in enumerate(['INTACT','OPEN   /   48 FX QUADS','SEALED INSIDE   /   9 FX QUADS']):txt(im,36+i*540,187,label,aqua,18,'consolab')
    for j,k in enumerate(ids):
        y=230+j*317;spot=m[k]['live'];txt(im,36,y,k+'   /   '+ships[j],main,21)
        txt(im,1646,y+3,'{:+.3f} m   /   ANCHOR MINUS FIRST VISIBLE SURFACE'.format(spot['offsetToFirstSkin']),gold,16,'consolab','rt')
        for i,name in enumerate(['clean','open','seal']):frame(im,36+i*540,y+35,k,name,'base','web',(435,264,961,524))
    save(im,'03-live-hits')

def rangeplate():
    im=sheet(1682,1446,'05    /    FLIGHT','When the debris clears',
        'Matched sightlines across the fleet. The burst plates are already in the game. The prototype changes only the dark ends that remain after release.')
    for i,label in enumerate(['1.8 s   /   LOOSE PLATES','7 s   /   56 m TO AIM','7 s   /   98 m TO AIM']):txt(im,36+i*540,187,label,aqua,18,'consolab')
    for j,k in enumerate(ids):
        y=230+j*300;txt(im,36,y,k+'   /   '+ships[j],main,21)
        for i,(view,kind,crop) in enumerate([('break','motion',(290,150,1440,695)),('quarter','web',(145,158,1355,732)),('wide','web',(110,120,1320,694))]):
            frame(im,36+i*540,y+35,k,view,'trial',kind,crop,(526,249))
    save(im,'05-distance')

lead();gallery();marks();gallery(True);rangeplate()
