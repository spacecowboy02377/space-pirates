"""Offline shader and panorama measurements. Run only from check.py."""
import re
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'Tools/Rendering'))
sys.path.insert(0, str(ROOT/'Evidence/SunMatch'))
import check_shaders as dx
from reorient import read_hdr


def literal(x):
    return f'float{len(x)}(' + ','.join(f'{v:.10f}' for v in x) + ')'


def folded(code):
    # Accept only a constant float4 returned by the compiler, not an unexecuted dynamic path.
    value, = re.findall(r'mov o0\.xyzw, l\(([^)]+)\)',dx.disassemble(code))
    result = np.array(list(map(float,value.split(','))))
    if result.shape != (4,) or not np.all(np.isfinite(result)):
        raise ValueError('Not a finite folded return')
    return result


def panorama(report, data):
    # Exercise the installed Core/HDRP helpers, not just the analytic inverse used for the lap.
    # The default importer is still a model: this cannot inspect native BC6H cube faces.
    packages=(data/'Resources/PackageManager/BuiltInPackages').resolve()
    program = '''
    #pragma target 4.5
    #pragma vertex vert
    #pragma fragment frag
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Sky/SkyUtils.hlsl"
    float4 vert(float4 p:POSITION):SV_POSITION{return p;}
    float4 frag():SV_Target{return float4(DirectionToLatLongCoordinate(RotationUp(%s,%s)),0,0);}
    '''
    sh,obs = report['shaders'],report['observations']
    basis=np.array(sh['skyBasis'])
    taps={}
    for mode,atlas,axis in [('rig','matchedSky',obs['disks']['unity']),('fallback','sky',obs['lowDisk'])]:
        yaw=report['settings'][mode]['yaw']
        cs=literal([np.cos(np.radians(-yaw)),np.sin(np.radians(-yaw))])
        directions=[*basis,[axis[k] for k in 'xyz']]
        def direction(ray):
            code=dx._compile(program%(literal(ray),cs),'StaticSea/Sky',packages)
            return ((folded(code['frag'])[:2]%1)-.5)*[360,180]
        coords=np.array([direction(ray) for ray in directions])
        x,y,z=basis.T
        reference=np.degrees(np.column_stack([np.arctan2(x,z),np.arcsin(y)]))
        reference[:,0]+=yaw
        errors=coords-np.vstack([reference,report[atlas]['bands'][1]['lonLatDeg']])
        errors[:,0]=(errors[:,0]+180)%360-180
        a,b=np.radians(coords[:3]).T
        rays=np.stack([np.cos(a)*np.cos(b),np.sin(b),np.sin(a)*np.cos(b)],axis=1)
        taps[mode]={'maxDeg':float(np.abs(errors).max()),'lonLatDeg':coords.tolist(),
                    'parity':int(np.sign(np.linalg.det(rays)*np.linalg.det(basis)))}
    sh['hdrpSky']=taps
    obs['skyParity']=[taps['rig']['parity'],sh['flightSkyParity']]


def haze(report, data):
    source = dx.HAZE.read_text(encoding='utf-8-sig')
    code = dx.compile_haze(source, data.parent)
    samples = report['shaders']['haze']
    air = report['settings']['bodies'][3]
    # Read the ShaderLab default only if the stage didn't override it. Values, not source tokens, are tested.
    tint = air['colors'].get('_Tint')
    if tint is None:
        match, = re.findall(r'_Tint\s*\([^)]*\)\s*=\s*\(([^)]*)\)',source)
        tint = list(map(float,match.split(',')))
    gain = air['numbers']['_Gain']
    # Inject only data at the pixel entry point. Reject any nonconstant result.
    entry, = re.findall(r'#pragma\s+fragment\s+(\w+)',source)
    start, = re.finditer(rf'\b{entry}\s*\(\s*\w+\s+(\w+)\s*\)\s*:\s*\w+\s*\{{',source)
    def evaluate(row, axis):
        pin = start[1]
        constants = (f'\n#define _SolarSunward {literal(axis)}\n#define _Tint {literal(tint)}\n#define _Gain {gain}\n'
                     f'{pin}.normal={literal(row["normal"])};{pin}.view={literal(row["eye"])};\n')
        program = source[:start.end()]+constants+source[start.end():]
        result = folded(dx.compile_haze(program,data.parent)[entry])
        if result[3] != 0:
            raise ValueError('Not a finite, folded additive haze return')
        return result[:3]
    for row in samples:
        expected = row['flight']
        value = evaluate(row, report['settings'][row['mode']]['global'])
        row.update(hdrp=value.tolist(),maxAbs=float(np.max(abs(value-expected))))
    term = next(x for x in samples if x['mode']=='rig' and x['light']==0)
    opposite = next(x for x in samples if x['mode']=='fallback' and x['light']==0)
    report['shaders'].update(dxbcBytes={k:len(v) for k,v in code.items()},tint=tint,gain=gain,
        wrongBindingError=float(max(abs(evaluate(term,report['settings']['fallback']['global'])-term['flight']))),
        unboundPreviewError=float(max(abs(evaluate(opposite,[0,0,0])-opposite['flight']))))
    return max(x['maxAbs'] for x in samples)


def atlas(report, original, candidate):
    # Independent from the baker transform, from the running Flight uniform + the selected HDRP yaw.
    src, dst = read_hdr(original), read_hdr(candidate)
    h,w = dst.shape[:2]
    x,y = np.meshgrid(np.linspace(0,w-1,257,dtype=int),np.linspace(0,h-1,129,dtype=int))
    cx,cy = report['matchedSky']['peakXY']
    dx,dy = np.meshgrid(np.arange(-9,10),np.arange(-9,10))
    x,y = np.append(x,cx+dx),np.append(y,cy+dy)
    lon = ((x+.5)/w-.5)*2*np.pi - np.radians(report['settings']['rig']['yaw'])
    lat = (.5-(y+.5)/h)*np.pi
    flight = np.stack((-np.sin(lon)*np.cos(lat),np.sin(lat),np.cos(lon)*np.cos(lat)))
    mat = np.reshape(report['flightAttitudeColumnMajor'],(3,3),order='F')
    a,b,c = mat@flight
    u = (np.arctan2(c,a)/(2*np.pi)+.5)*w-.5
    v = (.5-np.arctan2(b,np.hypot(a,c))/np.pi)*h-.5
    expected = np.zeros((len(x),3))
    for i in (0,1):
        for j in (0,1):
            col,row = np.floor(u).astype(int)+i,np.floor(v).astype(int)+j
            weight = (1-abs(col-u))*(1-abs(row-v))
            expected += weight[:,None]*src[row.clip(0,h-1),col%w]
    rel = abs(dst[y,x]-expected).max(axis=1)/np.maximum(expected.max(axis=1),1e-10)
    area = np.sin((np.arange(h)+.5)*np.pi/h)
    flux = lambda image: area@image.sum(axis=1,dtype=float)
    ratio = flux(dst)/flux(src)
    return {'samples':len(x),'maxChannelOverLocalPeak':float(rel.max()),'fluxRatio':ratio.tolist(),
            'maxFluxError':float(abs(ratio-1).max()),'determinant':float(np.linalg.det(mat))}
