"""Emit real command replays only to our isolated evidence directory; no host, UI or project build."""
from study import *
import subprocess, tempfile, gzip, hashlib


def trace():
    work=OUT/'trace-work'; work.mkdir(parents=True,exist_ok=True)
    for k in ('TMP','TEMP','TMPDIR','DOTNET_CLI_HOME','NUGET_PACKAGES'):
        os.environ[k]=str(work)
    os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1')
    from traces import traces
    rows=traces(work)
    output=OUT/'traces.json.gz'
    output.write_bytes(gzip.compress(json.dumps(rows,separators=(',',':')).encode(),compresslevel=3,mtime=0))
    print('Command traces',len(rows),'launches',sum('own' in r for r in rows),'sha',hashlib.sha256(output.read_bytes()).hexdigest())


if __name__=='__main__':
    trace()
