"""Run the compiled C# behavior tests; preserve measured results without machine-specific build logs."""
import subprocess,sys
from pathlib import Path
root=Path(__file__).resolve().parents[1]
reports=root/'Evidence/QA';reports.mkdir(exist_ok=True,parents=True)
for tag in ['Simulation','Session','Trials','PrizeAudit']+(['Direct'] if '--network' in sys.argv else []):
    result=subprocess.run(['dotnet','run','--project','Tests/'+tag,'-c','Release'],cwd=root,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,encoding='utf-8',errors='replace')
    (reports/(tag+'.txt')).write_text(result.stdout,encoding='utf-8');print(tag,result.returncode,result.stdout.splitlines()[-1:] if result.returncode==0 else result.stdout[-1300:]);result.check_returncode()
