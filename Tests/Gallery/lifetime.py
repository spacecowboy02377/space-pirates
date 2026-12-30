"""Keep cutaway trials out of the existing production captures."""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tests/NativeLifetime'))
import production

if __name__ == '__main__':
    trial = sys.argv.pop(1)
    if not trial.isalnum():
        raise ValueError('use a new short trial name')
    production.OUT = ROOT / 'Evidence/Gallery' / trial
    production.OUT.mkdir(parents=True, exist_ok=False)
    production.main()
