"""Label the actual WebGL captures outside the image area. No simulated overlays."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[2] / 'Evidence/InterceptField'
size = (608, 342)
board = Image.new('RGB', (1294, 1340), '#08121d')
pen = ImageDraw.Draw(board)


def font(name, size):
    file = Path('C:/Windows/Fonts') / (name+'.ttf')
    return ImageFont.truetype(str(file), size) if file.is_file() else ImageFont.load_default(size=size)


title, label, note = font('seguisb', 31), font('seguisb', 20), font('consola', 15)
pen.text((28, 21), '33   /   Interception', fill='#f3dbab', font=title)
pen.text((1266, 46), 'FLIGHT TEST    /    WEBGL 2    /    SECONDHAND GHOST', anchor='rs', fill='#8fc4cd', font=note)
pen.line((28, 74, 1266, 74), fill='#4c635f', width=1)
shots = [('grace', 'Launch protection', 'BLUE CORNERS'), ('deploy', 'Screen deployed', 'OUTWARD WAVE'),
         ('armed', 'Point defence', 'OPEN LATTICE'), ('detail', 'Shot deflected', 'CLOSE VIEW'),
         ('battery', 'Battery sight', 'CLEAR CENTRE'), ('cooldown', 'Screen expired', 'NO RESIDUE')]
for i, (file, heading, caption) in enumerate(shots):
    x, y = 28+(i % 2)*630, 97+(i // 2)*413
    with Image.open(OUT/(file+'.png')) as image:
        board.paste(image.convert('RGB').resize(size, Image.Resampling.LANCZOS), (x, y))
    pen.text((x, y+351), heading, font=label, fill='#d4eff0')
    pen.text((x+608, y+373), caption, font=note, fill='#d3ad6f', anchor='rs')
board.save(OUT/'sequence.jpg', quality=96, subsampling=0)
