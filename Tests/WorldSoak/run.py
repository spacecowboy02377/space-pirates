"""Run the offline navigation checks on a single logical CPU. No third-party packages."""
import argparse
import ctypes
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent


def pin():
    if os.name == 'nt':
        kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        proc = ctypes.c_void_p(-1)
        mask, system = ctypes.c_size_t(), ctypes.c_size_t()
        if not kernel.GetProcessAffinityMask(proc, ctypes.byref(mask), ctypes.byref(system)):
            raise ctypes.WinError(ctypes.get_last_error())
        # Keep the first CPU available for the desktop and other one-core jobs.
        cpu = 1 << (mask.value.bit_length() - 1)
        if not kernel.SetProcessAffinityMask(proc, ctypes.c_size_t(cpu)):
            raise ctypes.WinError(ctypes.get_last_error())
    else:
        os.sched_setaffinity(0, {min(os.sched_getaffinity(0))})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repro', action='store_true', help='only the opposite-side home route and control')
    parser.add_argument('--save', action='store_true', help='write the completed full report to Evidence/WorldSoak')
    args = parser.parse_args()
    if args.save and args.repro:
        parser.error('only full runs may replace the report')
    pin()
    with tempfile.TemporaryDirectory(dir=HERE, prefix='obj-') as work:
        env = dict(os.environ, DOTNET_PROCESSOR_COUNT='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_NOLOGO='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_HOME=work, TMP=work, TEMP=work, TMPDIR=work, NUGET_PACKAGES=work+'/packages',
                   NUGET_SCRATCH=work+'/scratch', NUGET_HTTP_CACHE_PATH=work+'/http',
                   NUGET_PLUGINS_CACHE_PATH=work+'/plugins', MSBUILDDISABLENODEREUSE='1')
        subprocess.run(['dotnet', 'build', 'WorldSoak.csproj', '-c', 'Release', '-m:1', '-v:q',
                        '--disable-build-servers', '-p:UseSharedCompilation=false',
                        '-p:BaseIntermediateOutputPath='+work+'/obj/', '-o', work+'/out'],
                       env=env, cwd=HERE, timeout=60, check=True)
        result = subprocess.run(['dotnet', work+'/out/WorldSoak.dll'] + (['--repro'] if args.repro else []),
                                env=env, cwd=HERE, timeout=75, stdout=subprocess.PIPE,
                                encoding='utf-8', check=False)
        print(result.stdout, end='')
        if args.save and result.returncode in (0, 1) and result.stdout.endswith('END\n'):
            folder = HERE.parents[1] / 'Evidence' / 'WorldSoak'
            folder.mkdir(parents=True, exist_ok=True)
            (folder / 'results.txt').write_text(result.stdout, encoding='utf-8', newline='\n')
        return result.returncode


if __name__ == '__main__':
    sys.exit(main())
