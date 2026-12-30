"""Connectivity on actual exported triangles, including the reduced longitudinal rail profiles."""
from safety import *
from clearance import dot


def touch(p,q):
    if not len(p) or not len(q): return False
    left=p.min(1); right=p.max(1)
    i,j=np.nonzero(((left[:,None]<=q.max(1)+1e-7)&(right[:,None]>=q.min(1)-1e-7)).all(2))
    if not len(i):return False
    for first,second in [(p[i],q[j]),(q[j],p[i])]:
        a,b,c=second[:,None,:].transpose(2,0,1,3)
        e=b-a; f=c-a; edge=np.roll(first,-1,axis=1)-first; s=first-a
        h=np.cross(edge,f); k=np.cross(s,e); det=dot(e,h);det[abs(det)<1.e-14]=np.nan
        u=dot(s,h)/det; v=dot(edge,k)/det; t=dot(f,k)/det
        if ((u>=-1e-6)&(v>=-1e-6)&(u+v<=1+1e-6)&(t>=-1e-6)&(t<=1+1e-6)).any():return True
    return False


def rail_faces(old,group,side):
    return np.concatenate([t for row in old if row[0]==group for c,r,t in sweeps(row) if
         np.ptp(c[:,2])>5 and c[:,1].min()>2.5 and c[:,0].mean()*side>0 and .065<r.max()<.23])


def joint(tubes,group,point,rad):
    options=[(np.linalg.norm(c.mean(0)-point),t) for g,n,c,r,t in tubes if g==group and abs(r[0]-rad)<.001]
    best,faces=min(options,key=lambda x:x[0]); assert best<.25,(point,group,best)
    return faces


def with_caps(body,triangles):
    # Cap rims are separate flat-shaded fans in the file, with duplicated edge vertices.
    xyz=body.reshape(-1,3); lo=xyz.min(0)-1e-5;hi=xyz.max(0)+1e-5
    local=triangles[((triangles.min(1)>=lo)&(triangles.max(1)<=hi)).all(1)]
    rim=np.min(np.linalg.norm(local[:,:,None,:]-xyz[None,None,:,:],axis=-1),axis=2)<1e-5
    caps=local[(rim.sum(1)==2)&(np.ptp(local[:,:,0],axis=1)<1e-5)]
    assert len(caps)==14,len(caps)
    return np.concatenate([body,caps])


def verify(key,far):
    old=parts_at(ROOT,key,far); new=parts_at(LAB,key,far); delta=added(old,new)
    rails={(g,s):rail_faces(old,g,s) for g in ('Bow','Hull','Stern') for s in (-1,1)}
    for g,n,c,r,t in delta.tubes:
        if g in GROUPS:continue
        assert all(rail_root(z)==g for z in [t[:,:,2].min(),t[:,:,2].max()]),(g,c)
    metrics=[]; problems=[]
    for group,side,stays in ladders(new):
        p=platform(key,group)
        basket=next(t for row in old if row[0]==group and row[1] in (group+'_iron',group+'_laminate')
                    for c,r,t in sweeps(row) if np.linalg.norm(c[-1]-p)<.001 and r.max()>1)
        def require(ok,msg):
            if not ok: problems.append((group,side,i,msg))
        for i,(c,r,t) in enumerate(stays):
            foot=c[0]; top=c[-1]; rail=rail_root(foot[2]); body=rails[rail,side]
            require(foot[0]*side>0 and top[0]*side>0,'side')
            require(touch(t,basket),'platform')
            if key=='05':
                pin=joint(delta.tubes,rail,foot-[.20*side,0,0],.104)
                require(touch(pin,body),'pin-seat')
                body=pin
            if far:
                require(touch(t,body),'stay-seat')
                continue
            axis=unit(top-foot);u=foot+.586*axis;l=foot+.126*axis
            lower=joint(delta.tubes,rail,l,.142); upper=joint(delta.tubes,group,u,.142)
            require(touch(lower,body),'lower-seat')
            require(touch(upper,t),'upper-stay');require(touch(lower,t),'lower-stay')
            lanyards=[v for g,n,x,r,v in delta.tubes if g==group and len(x)==2 and abs(r[0]-.024)<.001 and np.linalg.norm(x[0]-l)<.13]
            require(len(lanyards)==2,'lanyards')
            # Lanyards enter the embossed dark face, which passes through the brass boss.
            for end,parent in [(l,rail),(u,group)]:
                cap=with_caps(joint(delta.tubes,parent,end,.107),delta.triangles)
                require(all(touch(v,cap) for v in lanyards),'lanyard-seating')
        levels=Counter(); errors=[]
        for g,n,x,r,faces in delta.tubes:
            if g!=group or x[0,0]*side<=0 or abs(x[0,1]-x[-1,1])>.00001: continue
            if far:raise AssertionError('unpruned tread')
            if not n.endswith('_inset'):continue
            levels[round(float(x[0,1]),4)]+=1;on=[]
            for point in x[[0,-1]]:
                test=[]
                for i,(c,_,t) in enumerate(stays):
                    a,b=c; q=a+(b-a)*((point[1]-a[1])/(b[1]-a[1]))
                    test.append((np.linalg.norm(q-point),i))
                error,station=min(test);on.append(station);errors.append(error)
                require(touch(faces,stays[station][2]),'tread-stay')
            require(on[1]==on[0]+1,'skip')
            if len(x)>2:require(x[1,1]<x[0,1],'sag')
        if not far:
            assert levels and set(levels.values())=={len(stays)-1}
            assert max(errors)<.00001
        metrics.append(dict(bank=group,side=side,stays=len(stays),rows=len(levels),bays=sum(levels.values()),
                         pitch_range_m=np.round([min(np.diff(sorted(levels)),default=0),max(np.diff(sorted(levels)),default=0)],5).tolist(),
                         endpoint_max_error_m=round(float(max(errors,default=0)),9)))
    expected=sum(b['stays'] for b in metrics)
    if far: assert len(delta.tubes)==expected*(2 if key=='05' else 1)
    else: assert len(delta.tubes)==expected*(8 if key=='05' else 7)+sum(b['bays'] for b in metrics)
    print(key,far,expected,'stays,',sum(b['bays'] for b in metrics),'bays,',len(problems),'problems',problems[:12],flush=True)
    return dict(metrics=metrics,problems=problems)


if __name__=='__main__':
    report={k:{tier:verify(k,tier=='far') for tier in ('near','far')} for k in ANCHORS}
    (OUT/'joints.json').write_text(json.dumps(report,indent=1,allow_nan=False)+'\n')
    assert not any(item['problems'] for d in report.values() for item in d.values())
