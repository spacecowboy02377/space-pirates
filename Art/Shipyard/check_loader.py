"""Compile the unmodified loader using installed Roslyn. Exercise it using no editor.
The test-only recording stand-ins intentionally live outside Unity/Assets.
"""
from pathlib import Path
import os,subprocess
root=Path(__file__).resolve().parent; scratch=root/'Tests'; core='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
exe=(scratch/'LoaderContract.exe').as_posix()
compiler='C:/Program Files/dotnet/sdk/8.0.408/Roslyn/bincore/csc.dll'
args=['dotnet',compiler,'-nologo','-noconfig','-nostdlib','-langversion:9',
      *['-r:'+core+'/'+n+'.dll' for n in ['mscorlib','System','System.Core']],'-out:'+exe,
      (scratch/'LoaderContract.cs').as_posix(),(root.parents[1]/'Unity/Assets/Scripts/Art/FleetMesh.cs').as_posix()]
env=dict(os.environ,TEMP=scratch.as_posix(),TMP=scratch.as_posix(),DOTNET_CLI_TELEMETRY_OPTOUT='1')
subprocess.run(args,env=env,check=True)
try: subprocess.run([exe],cwd=root.parents[1],env=env,check=True)
finally: Path(exe).unlink(missing_ok=True)
