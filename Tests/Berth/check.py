"""Offline: C# 9 / Unity API compile, managed simulation trial, Three and CPU proof. No editor or GL."""
import json
import os
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ART = ROOT / 'Evidence/Berth'
SRC = ROOT / 'Unity/Assets/Scripts'
UNITY = Path(os.environ.get('UNITY_MANAGED', 'C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))
HDRP = ROOT / 'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'


def run(*args):
    result = subprocess.run(args, cwd=ROOT)
    if result.returncode:
        raise SystemExit(result.returncode)


def trial(tmp):
    sdk = subprocess.check_output(['dotnet', '--list-sdks'], text=True).strip().splitlines()[-1]
    version, base = sdk.split(' [')
    base = Path(base.rstrip(']'))
    csc = base / version / 'Roslyn/bincore/csc.dll'
    std = base.parent / 'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll'
    net8 = sorted((base.parent / 'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'))[-1]
    core = UNITY / 'UnityEngine/UnityEngine.CoreModule.dll'
    refs = [core, *HDRP.glob('Unity.RenderPipelines.*.dll')]
    sources = [*sorted((SRC / 'Simulation').glob('*.cs')), SRC / 'Rendering/Finish.cs', SRC / 'Client/Berth.cs']
    command = ['dotnet', csc, '-nologo', '-langversion:9', '-nostdlib+', '-warnaserror+', *[f'-r:{r}' for r in refs]]
    run(*command, '-target:library', '-define:UNITY_2022_3;UNITY_5_3_OR_NEWER', f'-r:{std}',
        f'-out:{tmp / "Berth.API.dll"}', *sources)
    print('PASS: Unity 2022.3 + HDRP API compile (isolated, netstandard2.1)', flush=True)
    for ref in refs:
        shutil.copyfile(ref, tmp / ref.name)
    run(*command, '-target:exe', *(f'-r:{r}' for r in net8.glob('*.dll')), f'-out:{tmp / "Trial.dll"}',
        *sources, SRC / 'Session/Codec.cs', HERE / 'Trial.cs')
    runtime = {'runtimeOptions': {'tfm': 'net8.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}
    (tmp / 'Trial.runtimeconfig.json').write_text(json.dumps(runtime))
    run('dotnet', tmp / 'Trial.dll', tmp)


def board(temp):
    import numpy as np
    from PIL import Image, ImageDraw, ImageFilter, ImageFont
    report = json.loads((temp / 'proof.json').read_text())
    page = Image.new('RGB', (1664, 2400), '#081120')
    draw = ImageDraw.Draw(page)
    def text(x, y, message, size=21, ink='#b2c7d6'):
        path = Path('C:/Windows/Fonts') / ('georgiab.ttf' if size > 30 else 'consola.ttf')
        font = ImageFont.truetype(str(path), size) if path.exists() else ImageFont.load_default(size=size)
        draw.text((x, y), message, fill=ink, font=font)
    text(32, 19, 'Moonside Anchorage', 39, '#f9e7bc')
    text(888, 32, 'BERTH    /    CPU PROJECTION   ·   NOT A GAME CAPTURE', 21)
    panels = [(32, 94, '01   INBOUND     /   Follow the amber sweep to the 99 m boundary.'),
              (32, 895, '02   HELM CLEAR   /   96 m   ·   teal inward tips'),
              (840, 895, '03   PORT BARRED  /   red crosses   ·   no inward chase'),
              (32, 1397, '04   MOORED       /   steady rail lanterns, gate retired'),
              (840, 1397, '05   CLEARANCE    /   Keelwing · centred on the approach'),
              (32, 1899, '06   SPAWN        /   helm camera · orbit'),
              (840, 1899, '07   AFTER FLARE  /   helm camera · port tracking')]
    for render, (x, y, caption) in zip(report['panels'], panels, strict=True):
        w, h = render['width'], render['height']
        linear = np.fromfile(temp / (render['name'] + '.rgb'), dtype='<f4').reshape(h, w, 3)
        # Common light response in every panel. Bloom comes only from bright pixels.
        halo = Image.fromarray(np.clip((linear - .87) * 72, 0, 255).astype('uint8'))
        linear += np.asarray(halo.filter(ImageFilter.GaussianBlur(7))) * (.19 / 72)
        linear += np.asarray(halo.filter(ImageFilter.GaussianBlur(22))) * (.12 / 72)
        linear += np.array([.002, .006, .015], dtype='float32')
        srgb = np.clip((linear * (2.51 * linear + .03)) / (linear * (2.43 * linear + .59) + .14), 0, 1) ** (1/2.2)
        image = Image.fromarray((srgb * 255).astype('uint8')).resize((w // 2, h // 2), Image.Resampling.LANCZOS)
        page.paste(image, (x, y))
        text(x, y + h // 2 + 8, caption, 20)
    ART.mkdir(parents=True, exist_ok=True)
    page.save(ART / 'Moonside.png')
    samples = json.loads((temp / 'samples.json').read_text())
    report['signals'] = {entry['label']: entry['signal'] for entry in samples}
    (ART / 'proof.json').write_text(json.dumps(report, indent=2) + '\n')


if __name__ == '__main__':
    with TemporaryDirectory(dir=HERE) as folder:
        temp = Path(folder)
        trial(temp)
        run('node', HERE / 'test.mjs', temp)
        run('node', HERE / 'proof.mjs', temp)
        board(temp)
