"""CPU sky-only pinhole view of StaticSea's alternate helm. This is not a player capture."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


def project(base, candidate, data, src, dst, out):
    lap = np.genfromtxt(out.parent/'StaticSea/lap.csv', delimiter=',', names=True)
    row = lap[np.nanargmin(lap['sunDeltaPx'])]
    t, yaw = np.radians([row['orbitDeg'], 36])
    up = np.array([0, np.cos(t), np.sin(t)])
    fwd = np.array([-np.sin(yaw), -np.sin(t)*np.cos(yaw), np.cos(t)*np.cos(yaw)])
    side = np.cross(up, fwd)
    center = np.array([960, 540])
    def screen(ray, fov):
        return center + 540/np.tan(np.radians(fov)/2)*np.array([side@ray, -up@ray])/(fwd@ray)
    def xyz(d):
        return np.array([d[k] for k in 'xyz'])
    fov0, fov = base['settings']['fov'], base['settings']['jsLens'][0]
    old = screen(xyz(base['observations']['disk']['unity']), fov0)
    flight = screen(xyz(base['observations']['disk']['flight']), fov)
    new = screen(xyz(candidate['disk']['bands'][1]['axis'])[::-1], fov)
    before, after = np.linalg.norm(old-flight), np.linalg.norm(new-flight)
    assert abs(before-row['sunDeltaPx']) < .01 and after < .1
    # The corresponding world-to-source sampling matrices. Same diagnostic exposure for all three.
    a = np.reshape(data['attitude'], (3,3), order='F')
    y = np.radians(base['settings']['rotation'])
    rotate_y = np.array([[np.cos(y),0,np.sin(y)], [0,1,0], [-np.sin(y),0,np.cos(y)]])
    swap = np.eye(3)[::-1]
    panels = [('Original HDRP', src, swap@rotate_y, old, fov0),
              ('Flight', src, a@np.diag([-1,1,1]), flight, fov),
              ('HDRP candidate', dst, swap, new, fov)]
    w, h = 512, 288
    canvas = Image.new('RGB', (3*w+48, h+112), '#0d1520')
    draw = ImageDraw.Draw(canvas)
    def font(size):
        path = Path('C:/Windows/Fonts/segoeui.ttf')
        return ImageFont.truetype(str(path), size) if path.is_file() else ImageFont.load_default(size)
    draw.text((14,8), f"StaticSea   /   tick {int(row['frame'])}   /   alternate helm +36°   /   sky only, CPU pinhole, common display curve", '#deedf5', font(19))
    v, u = np.mgrid[:h,:w]
    for j, (name, image, transform, disk, lens) in enumerate(panels):
        left, top = 12+j*(w+12), 74
        draw.text((left,42), f'{name}   /   {lens}°   /   center {disk[0]:.2f}, {disk[1]:.2f} px', '#a6c6d9', font(16))
        focal = h*.5 / np.tan(np.radians(lens)*.5)
        rays = fwd*focal + (u[...,None]+.5-w*.5)*side - (v[...,None]+.5-h*.5)*up
        x, y, z = np.moveaxis(rays@transform.T, -1, 0)
        iw, ih = image.shape[1], image.shape[0]
        s = (.5+np.arctan2(z,x)/(2*np.pi))*iw-.5
        t = (.5-np.arctan2(y,np.hypot(x,z))/np.pi)*ih-.5
        rgb = np.zeros_like(rays)
        for dx in (0,1):
            for dy in (0,1):
                col, scan = np.floor(s).astype(int)+dx, np.floor(t).astype(int)+dy
                rgb += image[scan.clip(0,ih-1), col%iw] * ((1-abs(s-col))*(1-abs(t-scan)))[...,None]
        rgb *= 4
        canvas.paste(Image.fromarray(np.uint8(255*(rgb/(1+rgb))**(1/2.2))), (left,top))
        x, y = disk*w/1920 + [left,top]
        draw.ellipse((x-12,y-12,x+12,y+12), outline='#e9ca90' if j==0 else '#81f2e8', width=1)
    draw.text((14,h+81), f'Centroid offset from Flight at 1920 × 1080:    original {before:.2f} px     /     candidate {after:.3f} px     •     no scene geometry, post effects or native cubemap import', '#d4e3ed', font(17))
    canvas.save(out/'projection.png')
    return {'frame':int(row['frame']), 'originalPx':old.tolist(), 'flightPx':flight.tolist(), 'candidatePx':new.tolist(),
            'offsetBeforePx':float(before),'offsetAfterPx':float(after), 'candidateFovDeg':fov}
