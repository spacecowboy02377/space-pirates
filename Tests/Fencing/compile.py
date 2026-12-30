"""Compile only Fencing and its direct source dependencies, offline. No MSBuild or editor."""
import os
import subprocess
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / 'Unity/Assets/Scripts'
UNITY = Path(os.environ.get('UNITY_MANAGED', 'C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))
HDRP = ROOT / 'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
sdks = subprocess.check_output(['dotnet', '--list-sdks'], text=True).strip().splitlines()
version, path = sdks[-1].split(' [')
sdk = Path(path.rstrip(']'))
compiler = sdk / version / 'Roslyn/bincore/csc.dll'
net = sdk.parent / 'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1'
refs = [net / 'netstandard.dll', UNITY / 'UnityEngine/UnityEngine.CoreModule.dll',
        *sorted(HDRP.glob('Unity.*.dll'))]
sources = [*sorted((SCRIPTS / 'Simulation').glob('*.cs')),
           SCRIPTS / 'Art/Compartment.cs', SCRIPTS / 'Rendering/Finish.cs',
           SCRIPTS / 'Client/StageKit.cs', SCRIPTS / 'Client/Fencing.cs']
if '--cached' in sys.argv:
    # Concurrent edits to simulation needn't block isolated checks of the client surface.
    refs.append(ROOT / 'Tests/UnityCompile/bin/Release/netstandard2.1/Assembly-CSharp.dll')
    sources = sources[-2:]
with TemporaryDirectory(dir=Path(__file__).parent) as tmp:
    output = Path(tmp) / 'Fencing.Check.dll'
    result = subprocess.run(['dotnet', compiler, '-nologo', '-target:library', '-langversion:9',
                    '-nostdlib+', '-warnaserror+', '-define:UNITY_2022_3;UNITY_5_3_OR_NEWER',
                    f'-out:{output}', *(f'-r:{ref}' for ref in refs), *sources])
    if result.returncode:
        raise SystemExit(result.returncode)
    print(f'PASS: C# 9, Unity managed + HDRP references, {len(sources)} source files, {output.stat().st_size} bytes (temporary DLL).')
