"""Compare the same UV addresses, not unrelated near/far vertices or triangle counts."""
import numpy as np


def summarize(masks):
    """Map panel -> (sorted sample addresses, ship-local xyz, removed area) to a physical cut."""
    total = left = right = 0.
    moment = np.zeros(3)
    areas = {}
    for name, (_, xyz, weight) in masks.items():
        mass = float(weight.sum())
        if not mass:
            continue
        areas[name] = mass
        total += mass
        moment += (xyz * weight[:, None]).sum(axis=0)
        left += float(weight[xyz[:, 0] < 0].sum())
        right += float(weight[xyz[:, 0] > 0].sum())
    return dict(area=total, panel=max(areas, key=areas.get, default=None),
                xyz=(moment / total).tolist() if total else None,
                port=left / total if total else 0., starboard=right / total if total else 0.,
                areas=areas, masks=masks)


def compare(a, b):
    overlap = 0.
    for name in sorted(a['masks'].keys() & b['masks'].keys()):
        i, _, w = a['masks'][name]
        j, _, v = b['masks'][name]
        _, u, t = np.intersect1d(i, j, assume_unique=True, return_indices=True)
        overlap += float(np.minimum(w[u], v[t]).sum())
    mass = sum(float(w.sum()) for side in (a, b) for _, _, w in side['masks'].values())
    union = mass - overlap
    iou = overlap / union if union else 0.
    present = bool(a['area'] and b['area'])
    panel_change = present and a['panel'] != b['panel']
    confidence = max(min(a['port'], b['starboard']), min(a['starboard'], b['port']))
    opposite = confidence >= .75
    clear = confidence >= .60
    majority = present and (a['port'] - a['starboard']) * (b['port'] - b['starboard']) < 0
    centroid = present and a['xyz'][0] * b['xyz'][0] < 0
    shift = float(np.linalg.norm(np.subtract(a['xyz'], b['xyz']))) if present else None
    return dict(iou=iou, shift=shift, opposite=opposite, clear=clear, majority=majority, centroid=centroid,
                panel_change=panel_change, missing=not present,
                fail=not present or clear or panel_change or iou < .5)
