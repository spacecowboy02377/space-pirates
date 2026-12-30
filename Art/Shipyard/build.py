"""Build all four from scratch in parallel. Optional args: specific ship numbers."""
from concurrent.futures import ProcessPoolExecutor
import sys
from forge import Yard,NAMES
from hull import Hull
from rig import sailplan
from carving import carvings
from exchange import export

def build(design):
    y=Yard(design); h=Hull(y); h.build(); carvings(h); sailplan(h); export(y)

if __name__=='__main__':
    requested=list(dict.fromkeys(map(int,sys.argv[1:]))) or list(NAMES)
    with ProcessPoolExecutor(max_workers=min(4,len(requested))) as jobs: list(jobs.map(build,requested))
