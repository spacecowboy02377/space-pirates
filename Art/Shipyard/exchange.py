"""One tessellation, two runtimes. No interchange plugins or native dependencies."""
import io, json, struct
import numpy as np
from forge import PARTS,NAMES,HERE,DEST

def linear(c): return [(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in c]

def unity(y,blocks):
    stream=io.BytesIO(); put=stream.write
    def pack(fmt,*data): put(struct.pack('<'+fmt,*data))
    def text(s):
        b=s.encode('ascii'); pack('B',len(b)); put(b)
    put(b'SCF2'); pack('iii',y.design,len(y.materials),len(blocks))
    for key,rgb,metal,gloss,emit,paint in y.materials.values():
        text(key); data=y.paints[paint] if paint else b''
        pack('8fi',*rgb,metal,gloss,*emit,len(data)); put(data)
    for m,p,n,uv,t,f in blocks:
        pack('BB',PARTS.index(m.group),list(y.materials).index(m.finish_id)); text(m.name)
        pack('ii',len(p),f.size); put(np.column_stack((p,n,t,uv)).astype('<f4').tobytes())
        put(f.astype('<u2' if len(p)<65536 else '<u4').tobytes())
    return stream.getvalue()

def parse_fleet(b):
    s=io.BytesIO(b)
    def read(fmt): return struct.unpack('<'+fmt,s.read(struct.calcsize('<'+fmt)))
    def text(): return s.read(read('B')[0]).decode('ascii')
    assert s.read(4)==b'SCF2'
    design,nmat,nmesh=read('iii'); assert design in NAMES
    materials=[]; parts=[]
    for j in range(nmat):
        key=text(); v=read('8fi'); materials.append((key,v[:3],v[3],v[4],v[5:8],s.read(v[8])))
    for j in range(nmesh):
        group,index=read('BB'); name=text(); nv,ni=read('ii')
        v=np.frombuffer(s.read(48*nv),'<f4').reshape(-1,12); wide=nv>=65536
        f=np.frombuffer(s.read(ni*(4 if wide else 2)),'<u4' if wide else '<u2').reshape(-1,3)
        parts.append((PARTS[group],name,index,v[:,:3],v[:,3:6],v[:,10:12],v[:,6:10],f))
    assert not s.read(1)
    return materials,parts

def web(y,blocks):
    doc={'asset':{'version':'2.0','generator':'Solar / Shipyard'},'scene':0,
         'scenes':[{'name':NAMES[y.design],'nodes':list(range(7))}],
         'nodes':[{'name':name,'children':[]} for name in PARTS],
         'meshes':[],'materials':[],'accessors':[],'bufferViews':[]}
    data=bytearray()
    def view(raw,target=0):
        data.extend(b'\0'*(-len(data)%4)); a={'buffer':0,'byteOffset':len(data),'byteLength':len(raw)}
        if target: a['target']=target
        data.extend(raw); doc['bufferViews'].append(a); return len(doc['bufferViews'])-1
    def accessor(v,pos=False,index=False):
        a={'bufferView':view(v.tobytes(),34963 if index else 34962),
           'componentType':{np.dtype('<f4'):5126,np.dtype('<u2'):5123,np.dtype('<u4'):5125}[v.dtype],
           'count':len(v),'type':'SCALAR' if index else 'VEC'+str(v.shape[1])}
        if pos: a.update(min=v.min(axis=0).tolist(),max=v.max(axis=0).tolist())
        doc['accessors'].append(a); return len(doc['accessors'])-1
    for name,(key,rgb,metal,gloss,emit,paint) in y.materials.items():
        pbr={'baseColorFactor':[*linear(rgb),1],'metallicFactor':metal,'roughnessFactor':max(.16,1-gloss)}
        mat={'name':name,'extras':{'finish':key},'pbrMetallicRoughness':pbr}
        if paint:
            im=doc.setdefault('images',[]); tx=doc.setdefault('textures',[])
            im.append({'name':paint,'bufferView':view(y.paints[paint]),'mimeType':'image/png'})
            doc['samplers']=[{'wrapS':33071,'wrapT':33071,'magFilter':9729,'minFilter':9987}]
            tx.append({'source':len(im)-1,'sampler':0}); pbr['baseColorTexture']={'index':len(tx)-1}
        e=linear(emit); strength=max(1,*e)
        if any(e):
            mat['emissiveFactor']=[x/strength for x in e]
            if paint: mat['emissiveTexture']=pbr['baseColorTexture']
            if strength>1:
                doc['extensionsUsed']=['KHR_materials_emissive_strength']
                mat['extensions']={'KHR_materials_emissive_strength':{'emissiveStrength':strength}}
        doc['materials'].append(mat)
    for m,p,n,uv,t,f in blocks:
        # X reflection preserves forward +Z. Upper-left texture origin in glTF
        # cancels the sign flip of the tangent basis under this reflection.
        a,b,u,h=p.copy(),n.copy(),uv.copy(),t.copy(); a[:,0]*=-1; b[:,0]*=-1; h[:,0]*=-1; u[:,1]=1-u[:,1]
        at={'POSITION':accessor(a,True),'NORMAL':accessor(b),'TEXCOORD_0':accessor(u),'TANGENT':accessor(h)}
        i=accessor(f[:,[0,2,1]].flatten().astype('<u2' if len(p)<65536 else '<u4'),index=True)
        pr={'attributes':at,'indices':i,'material':list(y.materials).index(m.finish_id)}
        doc['nodes'][PARTS.index(m.group)]['children'].append(len(doc['nodes']))
        doc['nodes'].append({'name':m.name,'mesh':len(doc['meshes'])})
        doc['meshes'].append({'name':m.name,'primitives':[pr]})
    data.extend(b'\0'*(-len(data)%4)); doc['buffers']=[{'byteLength':len(data)}]
    meta=json.dumps(doc,separators=(',',':'),allow_nan=False).encode(); meta+=b' '*(-len(meta)%4)
    return struct.pack('<4sIII4s',b'glTF',2,28+len(meta)+len(data),len(meta),b'JSON')+meta+struct.pack('<I4s',len(data),b'BIN\0')+data

def parse_glb(b):
    magic,v,total,size,kind=struct.unpack_from('<4sIII4s',b); assert (magic,v,total,kind)==(b'glTF',2,len(b),b'JSON')
    d=json.loads(b[20:20+size]); off=28+size; assert struct.unpack_from('<I4s',b,20+size)==(len(b)-off,b'BIN\0')
    def arr(i):
        a=d['accessors'][i]; view=d['bufferViews'][a['bufferView']]; tp={5126:'<f4',5123:'<u2',5125:'<u4'}[a['componentType']]
        q=np.frombuffer(b,tp,view['byteLength']//np.dtype(tp).itemsize,off+view['byteOffset']); return q.reshape(a['count'],-1)
    blocks=[]
    for m in d['meshes']:
        pr=m['primitives'][0]; att=pr['attributes']
        blocks.append((*(arr(att[k]) for k in ('POSITION','NORMAL','TEXCOORD_0','TANGENT')),arr(pr['indices']).reshape(-1,3)))
    return d,blocks

def export(y):
    blocks=[(m,*m.finish()) for m in y.batches.values() if m.f]
    for folder in (DEST,HERE/'Web',HERE/'Paint'): folder.mkdir(exist_ok=True,parents=True)
    for name,png in y.paints.items(): (HERE/'Paint'/(name+'.png')).write_bytes(png)
    name='%02d'%y.design
    for p,data in [(HERE/'Web'/(name+'.glb'),web(y,blocks)),(DEST/(name+'.bytes'),unity(y,blocks))]:
        tmp=HERE/(p.name+'.work'); tmp.write_bytes(data); tmp.replace(p)
    print(name,NAMES[y.design],len(blocks),'draws',sum(len(x[1]) for x in blocks),'vertices',sum(len(x[-1]) for x in blocks),'triangles',flush=True)
