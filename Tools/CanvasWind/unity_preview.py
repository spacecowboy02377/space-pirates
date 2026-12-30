"""Compile proposed Craft hooks in isolated intermediate files; never write Unity sources."""
from pathlib import Path
import subprocess

HERE = Path(__file__).resolve().parent
CLIENT = HERE.parents[1] / 'Unity/Assets/Scripts/Client'
PREVIEW = HERE / 'obj/preview'
PREVIEW.mkdir(exist_ok=True, parents=True)


def preview(name, changes):
    text = (CLIENT / name).read_text(encoding='utf-8-sig')
    if 'new CanvasWind(' not in (CLIENT / 'CombatArt.cs').read_text(encoding='utf-8-sig'):
        for before, after in changes:
            if text.count(before) != 1:
                raise ValueError(f'Update preview hook {name}: {before}')
            text = text.replace(before, after)
    (PREVIEW / name).write_text(text, encoding='utf-8')


preview('CombatArt.cs', [
    ('readonly SailDamage tears;', 'readonly SailDamage tears;readonly CanvasWind canvasWind;'),
    ('tears=new SailDamage(root);', 'tears=new SailDamage(root);canvasWind=new CanvasWind(root,tears);'),
    ('bool hidden,bool onDeck){', 'bool hidden,bool onDeck,float metres){'),
    ('tears.Apply(w,s.id);', 'canvasWind.Update(w,s,onDeck?float.PositiveInfinity:metres,dt);'),
    ('float sail=i<5?0:', 'float sail=i<5||s.mode!=Mode.Split?0:'),
    ('tears.Dispose();', 'canvasWind.Dispose();tears.Dispose();'),
])
preview('OrbitalStage.cs', [
    ('bool near=a==s||V.Distance(a.p,s.p)<', 'float metres=a==s?0:V.Distance(a.p,s.p);bool near=a==s||metres<'),
    (',deck);', ',deck,metres);'),
])
subprocess.run(['dotnet', 'build', 'Preview.csproj', '-c', 'Release', '--nologo',
                '-p:UseSharedCompilation=false', '--disable-build-servers'], cwd=HERE, check=True)
