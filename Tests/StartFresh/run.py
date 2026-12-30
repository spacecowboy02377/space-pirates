"""Exercise the offline Bridge and Chromium UI in a private, disposable work tree."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def run():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--strict-labels', action='store_true', help='also fail on missing guidance')
    parser.add_argument('--proposal', action='store_true', help='use disposable copies with proposed wording')
    parser.add_argument('--capture', action='store_true', help='save UI crops in a new Evidence/StartFresh/Review subfolder')
    args = parser.parse_args()
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    with tempfile.TemporaryDirectory(prefix='work-', dir=HERE) as temp:
        build = Path(temp)
        env.update(TMP=temp, TEMP=temp, TMPDIR=temp)
        flags = []
        options = []
        if args.proposal:
            from proposal import stage
            stage(ROOT, build)
            flags.append(f'-p:BridgeSource={build / "Bridge.cs"}')
            options.append('--proposal')
        if args.strict_labels:
            options.append('--strict-labels')
        if args.capture:
            options.append('--capture')
        subprocess.run(['dotnet', 'build', str(HERE / 'StartFresh.csproj'), '-c', 'Release',
                        '--artifacts-path', temp, '--disable-build-servers', '-m:1', '-v:q',
                        '-p:UseSharedCompilation=false', *flags, '-o', str(build / 'private')],
                       cwd=HERE, env=env, check=True, timeout=90)
        return subprocess.run(['node', str(HERE / 'menu.mjs'), str(build / 'private/StartFresh.dll'), *options],
                              cwd=HERE, env=env, timeout=90).returncode


if __name__ == '__main__':
    raise SystemExit(run())
