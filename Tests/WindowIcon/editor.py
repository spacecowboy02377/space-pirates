"""Standalone icon checks using Unity's compiler and managed settings only. No Editor launch."""
import argparse
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / 'Tools/Rendering'))
import verify


def check(work, full_project):
    editor = verify.EDITOR
    cache = Path(os.environ['LOCALAPPDATA']) / 'Unity/cache/packages/packages.unity.com'
    verify.check_package(editor)
    verify.compile_check(editor, cache, work, editor_mode=True, full_project=full_project)
    data = editor / 'Data'
    env = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work),
               MONO_PATH=str(data / 'Managed/UnityEngine'), DOTNET_CLI_TELEMETRY_OPTOUT='1')
    # Compile the same Editor sources with the same warnings-as-errors and references as verify.py.
    subprocess.run([data / 'NetCoreRuntime/dotnet.exe', data / 'DotNetSdkRoslyn/csc.dll', '/noconfig',
                    '@Solar.Editor.rsp', '/target:exe', '/out:IconContract.exe', HERE / 'IconContract.cs'],
                   cwd=work, env=env, check=True)
    subprocess.run([data / 'MonoBleedingEdge/bin/mono.exe', 'IconContract.exe', ROOT],
                   cwd=work, env=env, check=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project', action='store_true', help='also typecheck all client scripts and Flight')
    args = parser.parse_args()
    evidence = ROOT / 'Evidence/WindowIcon'
    evidence.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=evidence) as temp:
        check(Path(temp) / 'editor', args.project)
