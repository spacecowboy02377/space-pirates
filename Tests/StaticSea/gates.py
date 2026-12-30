"""Numeric acceptance only. The first 27 limits are the original StaticSea contract."""
from math import hypot, isfinite, radians, tan


def test(name, value, limit, unit):
    if not isfinite(value) or not isfinite(limit):
        raise ValueError(f'Nonfinite observation for {name}: {value}')
    return {'name':name,'value':value,'limit':limit,'unit':unit,'pass':value<=limit}


def evaluate(report):
    c, o, s = report['settings'], report['observations'], report['stats']
    cameras, events, shaders = report['cameras'], report['events'], report['shaders']
    reflection, atlas = shaders['reflection'], report['atlas']
    tests, controls = [], []
    def high(*keys):
        return max(s[k]['max'] for k in keys)
    def low(key):
        return s[key]['min']
    def gate(name, value, limit, unit, old=None):
        tests.append(test(name, value, limit, unit))
        if old is not None:
            controls.append(test(name, old, limit, unit))
    def require(name, ok):
        gate(name, int(not ok), 0, 'violations')
    # Do not relax the limit by making the light itself larger.
    half = .533/2
    gate('Unity Core panorama vs direct sun',o['unityDiskErrorDeg'],half,'deg')
    gate('Flight disk vs direct sun',o['flightDiskErrorDeg'],half,'deg')
    gate('Flight PMREM rotation vs visible sky',o['pmremMaxEntryDelta'],1e-6,'coefficient')
    gate('Flight actual shadow frustum vs directional light',high('shadowCameraToKeyDeg'),.001,'deg')
    gate('Camera shell analytic bound vs client poses',high('unityFloorBoundErrorM','flightFloorBoundErrorM'),.001,'m')
    gate('Counterfactual alignment control',o['alignmentOracle']['diskResidualDeg'],.001,'deg')
    gate('Both sky mappings have same parity',int(len(set(o['skyParity']))!=1),0,'different')
    gate('Flight haze/night/reflection vs light',high('jsHazeKeyDeg','jsNightKeyDeg','jsReflectionKeyDeg','flightLightDriftDeg'),.001,'deg')
    gate('Moon world position',high('moonCentreDriftM'),.001,'m')
    gate('Default helm location',high('helmEyeDeltaM'),.001,'m')
    gate('Default view and screen basis',high('helmBasisDeg'),.001,'deg')
    gate('Three actual projection vs independent pinhole',high('threeProjectionResidualPx'),.001,'px')
    gate('Analytic reflection orientation',high('reflectionGroundUVErrorDeg','reflectionWorldRayDeg'),.001,'deg')
    gate('Far-plane outer bound',-min(cam['minFarMargin'] for cam in cameras.values()),0,'m overflow')
    gate('Unity haze vs solar light',o['unityHazeErrorDeg'],half,'deg',o['oldHazeDeg'])
    gate('Clients share solar axis',o['keyDeltaDeg'],half,'deg',o['legacyKeyDeltaDeg'])
    gate('Directional shadows when both above tangent',high('bothAboveShadowDeltaDeg'),1,'deg',high('legacyShadowDeltaDeg'))
    gate('Clients share Moon phase',high('moonPhaseDeltaDeg'),1,'deg',high('legacyMoonPhaseDeg'))
    gate('Globe UV handedness',int(len(set(o['globeParity']))!=1),0,'different',int(o['mirroredParity']!=o['globeParity'][1]))
    for k in ('earth','clouds','moon'):
        gate(k+' orientation landmarks',high(k+'MaxLandmarkDeg'),1,'deg',high(k+'LegacyQuarterDeg'))
    gate('Helm geometric horizon',high('horizonDeltaPx'),2,'px',high('legacyHorizonPx'))
    gate('Focus side / lock position',high('focusDeltaPx'),2,'px',high('legacyFocusPx'))
    for name,cam in cameras.items():
        floor = report['orbit']['earth']+cam['near']
        gate(name+' floor clearance',floor-low(name+'FloorMinRadiusM'),0,'m intrusion incl near',floor-cam['floor']['unclamped'])
    gate('Flight cloud hit vs shell at 0.95 Earth radius',reflection['cloudMaxDeg'],.5,'deg',high('legacyCloudParallaxDeg'))
    original_count = len(tests)
    if original_count!=27 or len(controls)!=13:
        raise ValueError('lost an original limit or a regression control')

    rig,fallback,empty = c['rig'],c['fallback'],c['empty']
    require('Matched cube selected over original',rig['sky']=='Surface/SkyFlight' and rig['yaw']==0 and rig['kind'] and not rig['warning'])
    require('Shared cube selected in isolation',fallback['sky']=='Surface/Sky' and fallback['kind'] and not fallback['warning'])
    require('Missing cubes: warning, direct-only',empty['sky'] is None and empty['kind']==0 and bool(empty['warning']))
    gate('Original yaw',abs(fallback['yaw']-187.16),.001,'deg')
    gate('Matched, shared and no-cube global/rig directions',max(o['fallbackHazeDeg'],o['noCubeErrorDeg'],o['unityHazeErrorDeg'],
         o['managedAxisErrorDeg'],o['keyDeltaDeg'],high('rimAxisDeg')),.001,'deg')
    gate('All 50/10/1 percent disk centroids',max(x[k] for x in o['disksByBand'] for k in ('unity','flight','fallback')),.025,'deg')
    gate('Visible and reflected disk axes',max(o['diskDifferenceDeg'],o['flightIblDiskErrorDeg']),.025,'deg')
    gate('Light sRGB channels',o['colourDelta'],1e-5,'fraction')
    gate('Rim to sun intensity ratio',o['ratioDelta'],1e-6,'fraction')
    casting=o['shadowCasting']
    require('Shadow key only; no celestial casters',casting['flightKey'] and not casting['flightRim'] and
            not any(casting['unityBodies']+casting['flightBodies']))
    gate('Ship centred in actual shadow frustum',high('shadowTargetXY'),1e-6,'NDC')
    gate('Ship inside actual shadow depth range',high('shadowTargetDepth'),.999,'absolute NDC')
    require('Flight shadow quality transitions',len(casting['flightTiers'])==3 and all(
        t['frame']==t['caster']==(t['tier']>0) and not t['rim'] and t['resolution']==[3072 if t['tier']==2 else 1536]*2
        for t in casting['flightTiers']))
    require('HDRP shadow and contact quality transitions',all(len(state['tiers'])==3 and all(
        t['caster'] and t['resolutionOverride'] and t['resolution']==(2048 if t['tier'] else 1024) and
        t['distance']==[130,230,360][t['tier']] and t['cascades']==t['tier']+2 and
        t['contacts']==t['keyContact']==t['volume']==(t['tier']>0) for t in state['tiers']) for state in (rig,fallback,empty)))
    require('SSR sky and quality transitions',rig['ssr']['sky'] and len(rig['tiers'])==3 and
            all(x['ssr']==x['frame']==(x['tier']!=0) for x in rig['tiers']))
    require('Full-sky sampling including disk, seams and poles',atlas['samples']>=33514 and shaders['skyRays']>=65)
    gate('RGBE max channel over local peak',atlas['maxChannelOverLocalPeak'],.0041,'fraction')
    gate('Solid-angle flux',atlas['maxFluxError'],.005,'fraction')
    gate('Live GLSL panorama taps vs PMREM convention',shaders['skyUVMaxDeg'],.001,'deg')
    # This extra test includes FXC's approximate atan2/asin; measure in equirectangular texels.
    gate('Installed Core/HDRP panorama taps, both yaws',max(x['maxDeg'] for x in shaders['hdrpSky'].values())*
         report['sky']['width']/360,.025,'texel')
    require('Both HDRP and Flight UV triples reverse handedness',o['skyParity']==[-1,-1] and shaders['hdrpSky']['fallback']['parity']==-1)
    gate('Live HLSL / GLSL haze before post-processing',max(x['maxAbs'] for x in shaders['haze']),3e-6,'RGB')
    gate('Unbound haze preview uses low sky',shaders['unboundPreviewError'],3e-6,'RGB')
    require('Haze branch coverage',all(sum(x['mode']==m for x in shaders['haze'])>=8 for m in ('rig','fallback')))
    require('Non-vacuous overlap, occultation, reversal and shader coverage',events['alternateBothSunCentres']['ticks']>0 and
            events['defaultFlightMoonCentre']['ticks']>0 and 0<events['shipInEarthShadowUnity']['ticks']<report['orbit']['frames']-1 and
            reflection['rays']>=32 and reflection['cloudOnly']>=4 and min(low(k+'ReversalTravelM') for k in cameras)>1)
    gate('Geometric shadow, phase, sight and focus-side disagreements',sum(events[k]['ticks'] for k in (
        'oppositeSolarHemispheres','differentEarthOccultation','moonFaceCentreOppositeLight','moonVisibilityMismatch',
        'alternateVisibilityMismatch','focusOppositeSides','earthMapCentreDifferentDay','cloudsMapCentreDifferentDay','moonMapCentreDifferentDay')),0,'ticks')
    gate('All tangent bearings',high('shadowBearingErrorDeg'),.001,'deg')
    gate('Projected sun separation, alternate helm',high('alternateSunDeltaPx'),.1,'px')
    gate('Moon, helm, focus and precision screens',high('moonScreenDeltaPx','helmTargetDeltaPx','focusDeltaPx','gunDeltaPx','lookoutDeltaPx'),.02,'px')
    modes=('helm','solarView','focus','gun','lookout','floor','tallFloor')
    gate('All matched eye positions',high(*(mode+'EyeDeltaM' for mode in modes)),.001,'m')
    gate('All matched screen axes',high(*(mode+'BasisDeg' for mode in modes)),.001,'deg')
    gate('All matched lenses',high(*(mode+'FovDeltaDeg' for mode in modes)),.001,'deg')
    require('Helm, battery and lookout optics',all(low(k+'Fov')==high(k+'Fov')==n for k,n in [('helm',51),('gun',34),('lookout',47)]))
    # The straight-ahead lock uses the actual default boom, not the full-width shoulder at 96 m.
    gate('Focus shoulder',max(abs(s[k+'FocusSideM'][edge]+16*min(1,cam['defaults'][2]/96))
                              for k,cam in cameras.items() for edge in ('min','max')),.001,'m')
    sights=report['sightlines']
    expected={'close','onset','full','inclined','focusUp','focusDown','watchUp','watchDown',
              'localAim','worldAim','parkGun','parkWatch'}
    require('Focus, vertical, displayed/local and fallback sight coverage',set(sights)==expected)
    require('Shared close, onset and long zoom witnesses',[sights[n]['boom'] for n in ('close','onset','full')]==[35,96,132])
    for field,limit,unit in [('trackedErrorM',.001,'m'),('eyeErrorM',.001,'m'),('basisErrorDeg',.001,'deg'),
                             ('fovErrorDeg',.001,'deg'),('screenErrorPx',.02,'px')]:
        gate('Settled sight geometry: '+field,max(x[field] for x in sights.values()),limit,unit)
    gate('Zenith sun, helm and lookout',max(sights[n]['sunDeltaPx'] for n in ('focusUp','watchUp')),.1,'px')
    if c['poleSweep']:
        for key,count in [('focus',200),('watch',9)]:
            sweep=report['poleSweep'][key]
            require(key+' near-pole coverage',sweep['samples']==count)
            gate(key+' near-pole eye',sweep['max']['eyeM'],.001,'m')
            gate(key+' near-pole basis',sweep['max']['basisDeg'],.001,'deg')
            gate(key+' near-pole projected sun',sweep['max']['sunPx'],.1,'px')
    for k,cam in cameras.items():
        gate(k+' smoothed reversal radius',cam['floor']['safe']-low(k+'ReversalRadiusM'),.001,'m')
        gate(k+' recovered stored zoom',high(k+'RestoreZoomErrorM'),.001,'m')
        # Bound every corner by distance, even for an ultrawide at a wider FOV than the helm.
        corner=cam['near']*hypot(1,tan(radians(58/2))*hypot(1,32/9))
        cam['cornerMargin']=low(k+'FloorMinRadiusM')-c['bodies'][3]['scale'][0]-corner
        gate(k+' near-plane corners outside haze',-cam['cornerMargin'],0,'m intrusion')
    gate('Atlas and vertex normals, both actual meshes',max(m[k] for m in report['mesh'].values() for k in ('maxUV','maxNormal')),.0001,'deg')
    gate('Eight landmarks per body, lap plus long-time axes',max(o['extendedPoseDeg'],high('earthMaxLandmarkDeg','cloudsMaxLandmarkDeg','moonMaxLandmarkDeg')),.0001,'deg')
    gate('Right-handed rotation bases',max(high('basisDeterminantError'),abs(atlas['determinant']-1)),1e-6,'coefficient')
    gate('Separate cloud/ground shader taps and live matrices',max(reflection['groundMaxDeg'],reflection['cloudMaxDeg'],high('cloudAxisDeg')),.001,'deg')
    gate('Reflection irradiance axis',high('reflectionLightResidual'),1e-6,'dot product')
    for name,value,limit,unit in (
        ('No X reflection',o['unreflectedDeg'],.001,'deg'),
        ('Low disk and previous lens',high('legacySunDeltaPx'),.1,'px'),
        ('Low key in high-sky haze',shaders['wrongBindingError'],3e-6,'RGB'),
        ('Legacy Earth occultation',events['legacyDifferentEarthOccultation']['ticks'],0,'ticks'),
        ('Fixed shoulder at close zoom',min(abs(x+16) for x in sights['close']['shoulderM']),.001,'m'),
        ('Stale world aim instead of displayed section',sights['localAim']['staleAimM'],.001,'m'),
        ('Reversed vertical roll',min(sights[n]['reversedRollPx'] for n in ('focusUp','watchUp')),.1,'px')):
        controls.append(test(name,value,limit,unit))
    report.update(tests=tests,controls=controls,originalLimits=original_count)
    return [x for x in tests if not x['pass']]+[x for x in controls if x['pass']]
