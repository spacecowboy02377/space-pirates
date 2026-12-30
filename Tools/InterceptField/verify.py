"""Offline-only verification, using installed SDK, managed references and browser."""
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/InterceptField'
TEST = 'Tests/InterceptField'
TRACE = TEST + '/obj/study'
ENV = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
           DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_GENERATE_ASPNET_CERTIFICATE='false')


def run(*args):
    result = subprocess.run(args, cwd=ROOT, env=ENV, capture_output=True, text=True, encoding='utf-8', errors='replace')
    print(result.stdout, end='', flush=True)
    if result.stderr:
        print(result.stderr, end='', file=sys.stderr, flush=True)
    result.check_returncode()
    return result.stdout


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    proof = {}
    proof['compile'] = run('dotnet', 'build', TEST, '-c', 'Release', '--disable-build-servers', '-p:UseSharedCompilation=false')
    proof['managed'] = run('dotnet', TEST + '/bin/Release/net8.0/InterceptCheck.dll', TRACE)
    proof['web'] = run('node', TEST + '/flight.mjs', TRACE)
    run('node', TEST + '/render.mjs')
    run(sys.executable, '-B', TEST + '/pixels.py')
    run(sys.executable, '-B', 'Tools/InterceptField/sheet.py')
    if '--clip' in sys.argv:
        run('node', TEST + '/render.mjs', '--clip')
        streams = json.loads(run('ffprobe', '-v', 'error', '-show_entries',
                                 'stream=codec_type,codec_name,width,height,r_frame_rate,nb_frames,duration',
                                 '-of', 'json', str(OUT / 'interception.mp4')))['streams']
        assert len(streams) == 1 and streams[0]['codec_type'] == 'video'
        assert streams[0]['nb_frames'] == '120' and streams[0]['r_frame_rate'] == '30/1'
        proof['clip'] = streams[0]
    (OUT / 'verification.json').write_text(json.dumps(proof, indent=2)+'\n', encoding='utf-8')


if __name__ == '__main__':
    main()
