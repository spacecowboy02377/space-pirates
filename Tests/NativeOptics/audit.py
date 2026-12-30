"""Run from the project root with python -B Tests/NativeOptics/audit.py. Never starts Unity."""
import csv
from collections import Counter
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

from check import (ASSET, DATA, DIFF, HERE, OPTICS, OUT, ROOT, TEMPLATE, cs,
                   installation, presets, verify)
import stripping

spec = importlib.util.spec_from_file_location('optics_policy', OPTICS/'check.py')
policy = importlib.util.module_from_spec(spec)
spec.loader.exec_module(policy)
PKG = DATA/'Resources/PackageManager/BuiltInPackages'
HD = PKG/verify.HDRP
CORE = PKG/'com.unity.render-pipelines.core'
PROFILE = HD/'Editor/RenderPipelineResources/DefaultSettingsVolumeProfile.asset'
EDITOR_RESOURCES = PROFILE.parent/'HDRenderPipelineEditorResources.asset'
RESOURCES = HD/'Runtime/RenderPipelineResources/HDRenderPipelineRuntimeResources.asset'
MONO = DATA/'MonoBleedingEdge/bin/mono-sgen.exe'
NET = sorted((DATA/'NetStandard').rglob('*.dll'))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def inputs():
    paths = [ROOT/'Tools/Build-Unity.cmd', DIFF, ROOT/'Unity/Packages/manifest.json',
             ROOT/'Unity/ProjectSettings/ProjectVersion.txt', Path(cs.__file__), Path(verify.__file__),
             *sorted((ROOT/'Unity/Assets').rglob('*.cs')), *sorted((ROOT/'Unity/Assets').rglob('*.shader')),
             *sorted(verify.TESTS.glob('*.cs')), *sorted(OPTICS.glob('*.cs')), OPTICS/'check.py',
             *sorted(HERE.glob('*.cs')), *sorted(HERE.glob('*.py'))]
    return {p.relative_to(ROOT).as_posix():sha(p) for p in paths}


def copy_candidate(work):
    for src in (ROOT/'Unity/Assets').rglob('*.cs'):
        dest=work/src.relative_to(ROOT)
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(src,dest)
    subprocess.run(['git','apply','--check',DIFF],cwd=work,check=True)
    subprocess.run(['git','apply',DIFF],cwd=work,check=True)
    verify.ASSETS=work/'Unity/Assets'
    policy.SRC=verify.ASSETS/'Scripts'
    policy.EDITOR=verify.ASSETS/'Editor'
    # OpticsPolicy predates Placards. Adapt only its test doubles; fail if these UI paths run.
    boundaries={
        'Boundary.cs': {'public class Transform {': 'public class Transform { public Vector3 InverseTransformPoint(Vector3 v)=>throw new System.NotSupportedException();'},
        'Buttons.cs': {'sealed class GUIContent {':'sealed class GUIContent { public string text;',
                       'sealed class GUIStyle {':'sealed class GUIStyle { public Vector2 CalcSize(GUIContent c)=>throw new System.NotSupportedException();'}
    }
    sources=policy.player_sources()
    for filename,extensions in boundaries.items():
        text=(OPTICS/filename).read_text(encoding='utf-8-sig')
        for match,extra in extensions.items():
            if text.count(match)!=1:
                raise ValueError('test double changed: '+filename)
            text=text.replace(match,extra)
        (work/filename).write_text(text,encoding='utf-8')
        sources[sources.index(OPTICS/filename)]=work/filename
    sources.append(policy.SRC/'Client/Placards.cs')
    policy.player_sources=lambda:sources
    return work/ASSET.relative_to(ROOT)


def scalars(work):
    yaml=PROFILE.read_text(encoding='utf-8-sig')
    guid=re.search(r'(?m)^guid: (\w+)',PROFILE.with_suffix('.asset.meta').read_text())[1]
    if 'defaultSettingsVolumeProfile: {fileID: 11400000, guid: '+guid not in EDITOR_RESOURCES.read_text():
        raise ValueError('profile is not the default editor resource')
    blocks={b.splitlines()[0]:b for b in re.split(r'(?m)^--- !u!114 &',yaml)[1:]}
    links=re.findall(r'(?m)^  - \{fileID: (-?\d+)\}',blocks['11400000'])
    rows=[]
    for ref in links:
        b=blocks[ref]
        if not re.search(r'(?m)^  active: 1$',b):
            continue
        name=re.search(r'(?m)^  m_Name: (.+)$',b)[1]
        if name=='AmbientOcclusion':
            name='ScreenSpaceAmbientOcclusion'
        if name=='WaterRendering': # not part of the game override stack
            continue
        meta,=list((HD/'Runtime').rglob(name+'.cs.meta'))
        guid=re.search(r'(?m)^guid: (\w+)',meta.read_text())[1]
        if 'm_Script: {fileID: 11500000, guid: '+guid not in b:
            raise ValueError('wrong component for '+name)
        rows.extend((name,key,val) for key,val in re.findall(
            r'(?m)^  (\w+):\n    m_OverrideState: 1\n    m_Value: (-?[\d.eE+-]+)$',b))
    (work/'scalars.csv').write_text(''.join(','.join(r)+'\n' for r in rows),encoding='utf-8')
    return rows


def matrix(work, built):
    params=scalars(work)
    refs=[*NET,*sorted(cs.PLAYER.glob('Unity*.dll')),*sorted(built.glob('Unity*.dll'))]
    cs.compile_cs(work,'Matrix.exe',[HERE/'Matrix.cs',*policy.player_sources()],refs,'/target:exe','/main:Solar.Matrix',
                  '/define:UNITY_2022_3;UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_64;ENABLE_MONO')
    trace=cs.run(work,MONO,'--optimize=-inline','Matrix.exe','prepared.csv','scalars.csv','levels.csv',
                 MONO_PATH=os.pathsep.join(map(str,(cs.PLAYER,built))))
    if 'cant resolve internal call' in trace:
        raise RuntimeError('unbound native dependency: '+str([s for s in trace.splitlines() if 'cant resolve internal call' in s]))
    rows=list(csv.DictReader(trace.splitlines()))
    levels=presets()
    if [(r['unityLevel'],r['tier']) for r in rows]!=[(p[0],str(t)) for p in levels for t in (2,0,1,2)]:
        raise ValueError('incomplete fixture trace')
    if len(set(tuple(list(r.values())[1:]) for r in rows))!=3 or any(int(r['defaultScalars'])!=len(params) for r in rows):
        raise ValueError('profile incomplete or inconsistent settings after switching')
    print(f'PASS {len(rows)} settings checkpoints, {len(params)} linked default scalars, {len(levels)} normalized level fixtures')
    return trace,dict(checkpoints=len(rows),tiers=['Lean','High','Cinema'],sequence=[2,0,1,2],defaultProfileScalars=params)


def registration(work,ready):
    cecil=DATA/'Managed/Unity.Cecil.dll'
    cs.compile_cs(work,'Registration.exe',[HERE/'Registration.cs'],[*NET,cecil],'/target:exe')
    trace=cs.run(work,MONO,'Registration.exe',cs.ENGINE/'UnityEngine.CoreModule.dll',MONO_PATH=str(cecil.parent)).splitlines()
    actual=Counter(r.split(',')[1] for r in trace if r.startswith('clone,'))
    if actual!={k:len(v) for k,v in ready['directLoads'].items()}:
        raise ValueError('direct loads do not match compiled material clones: '+str(actual))
    print('PASS read-only assembly inspection:',sum(actual.values()),'direct clone sites; menu, build and global settings registration paths')
    return trace


def main():
    OUT.mkdir(exist_ok=True)
    before=inputs()
    with tempfile.TemporaryDirectory(prefix='audit-',dir=OUT) as tmp:
        work=Path(tmp)
        source=copy_candidate(work)
        policy.build(work)
        code,ready=installation(work,source,work/'editor')
        if code:
            raise ValueError('candidate did not reject missing assets')
        trace,report=matrix(work,work/'player')
        policy_report,_=policy.check(work)
        il=registration(work,ready)
        processors=stripping.run(work,work/'editor',HD,CORE,RESOURCES,sha)
        report.update(hdrp=verify.VERSION, installation=ready, testedRenderAssetsSHA256=sha(source),stripping=processors,metadata=il,
                      policyReplay={k:policy_report[k] for k in ('checkpoints','voyages','controls','startup')},
                      sourceSHA256=before,referenceSHA256={p.relative_to(DATA).as_posix():sha(p) for p in
                      [TEMPLATE,PROFILE,EDITOR_RESOURCES,RESOURCES,cs.ENGINE/'UnityEngine.CoreModule.dll',cs.PLAYER/'UnityEngine.CoreModule.dll']},
                      scope='Managed source replay on isolated Mono with supplied engine boundaries. No Unity, asset import, player build, render or GPU.')
        if before!=inputs():
            raise RuntimeError('input changes during audit')
        for name,content in [('matrix.csv',trace),('audit.json',json.dumps(report,indent=2)+'\n')]:
            (work/name).write_text(content,encoding='utf-8',newline='\n')
            (work/name).replace(OUT/name)
        print(f"PASS {policy_report['checkpoints']} OpticsPolicy checkpoints, {len(policy_report['controls'])} controls")


if __name__=='__main__':
    main()
