"""Optional context proof: use existing Flight QA card strips, not a live client."""
from check import IDS, VIEWS, ROOT, SLOTS, pic, slot, button
from sheet import face, HERE, GOLD, CREAM, STEEL
from PIL import Image, ImageDraw

# Keep the original labels, title typography, selection borders and button positions.
# Only cover the old JPEG swatches in memory. Source captures are not overwritten.
FLIGHT = (
    ('TideGlass/check-ZjALLb/menu-800.png', (800, 520), (24, 214, 404, 594), 458, 3),
    ('RejoinFlow/run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/07-menu.png',
     (1366, 768), (71, 380, 690, 999), 658, 0),
)


def flight(which, view):
    filename, size, starts, top, selected = FLIGHT[which]
    with Image.open(ROOT/'Evidence'/filename) as src:
        assert src.size == size
        strip = src.convert('RGB')
    w, h = SLOTS[which]
    for i, key in enumerate(IDS):
        x, y = starts[i]+1, top+1
        tile = Image.new('RGBA', (w, h))
        # Extend the existing dark field from immediately beside the old art.
        for j in range(h):
            bg = strip.getpixel((x+w+1, y+j))
            tile.paste(bg+(255,), (0, j, w, j+1))
        tile.alpha_composite(button(pic(key, view), (w, h)))
        # The selected underline is foreground in the actual CSS too.
        end = h-2 if i == selected else h
        strip.paste(tile.crop((0, 0, w, end)), (x, y))
    return strip.crop((starts[0], top, size[0]-starts[0], top+h+2))


def unity(view, compact):
    w, h = SLOTS[2 if compact else 3]
    scale = 720/780 if compact else 1
    gap, bar = round(8*scale), round(28*scale)
    image = Image.new('RGBA', (4*w+3*gap, h+bar), '#02050b')
    draw = ImageDraw.Draw(image)
    for i, key in enumerate(IDS):
        x = (w+gap)*i
        image.alpha_composite(slot(pic(key, view), (w, h)), (x, 0))
        active = i == (2 if compact else 1)
        draw.rectangle((x, h, x+w-1, h+bar-1), fill='#5cf2e8' if active else '#05101a')
        draw.line((x, h+bar-1, x+w-1, h+bar-1), '#5cf2e8' if active else '#223b49')
        draw.text((x+w//2, h+bar//2), key, font=face('bahnschrift', round(16*scale)),
                  fill='#040b14' if active else CREAM, anchor='mm')
    return image


def main():
    out = Image.new('RGB', (1304, 702), '#020712')
    d = ImageDraw.Draw(out)

    def tag(x, y, s, c=STEEL):
        d.text((x, y), s, font=face('consola', 14), fill=c, anchor='lm')

    d.text((40, 38), 'Choose your vessel', font=face('georgia', 31), fill=CREAM, anchor='lm')
    tag(789, 39, 'OFFLINE COMPOSITES    /    FLIGHT CROPS + CANVASHUD LAYOUT', GOLD)
    for i, view in enumerate(VIEWS):
        y = 85 + i*304
        d.line((40, y, 1264, y), '#294151')
        tag(40, y+24, f'0{i+1}  /  {view.upper()}', GOLD)
        tag(983, y+24, 'FLIGHT    1366 × 768    /    112 × 73')
        out.paste(flight(1, view), (40, y+49))
        tag(40, y+160, 'FLIGHT    800 × 520    /    61 × 44')
        out.paste(flight(0, view), (40, y+186))
        tag(848, y+160, 'UNITY    '+('1280 × 720    /    90 × 66' if i else '1260 × 780    /    98 × 71'))
        out.paste(unity(view, bool(i)), (848, y+178))
    HERE.mkdir(parents=True, exist_ok=True)
    out.save(HERE/'selection.jpg', quality=97, subsampling=0, optimize=True)
    print(HERE/'selection.jpg')


if __name__ == '__main__':
    main()
