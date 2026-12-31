"""Sheet of twigs in winter: branches of a spruce, two of them below snow, and bare twigs with a white line on them.

Usage: python photo_winter.py <folder with twig_diff_1k.png, twig_alpha_1k.png and twig_nor_gl_1k.jpg> <output folder> [preview.png]
The pictures of the twigs belong to the model fir_tree_01 of Poly Haven (CC0). Laid out as the sheet of leaf_sheet.py, but with other
twigs in it: "needle" is green, "small" and "bush" carry snow and "broad" has no leaves. skigebiet_parts.py knows that.
"""
import glob
import math
import os
import sys
import tempfile

import numpy as np
from PIL import Image
from scipy import ndimage

import leaf_sheet
from photo_leaves import spread
from photo_textures import encode, to_linear, to_srgb
from photo_twigs import CELL, Sheet

# Single twigs on the picture, their tips at the top: left, top, right, bottom in thousandths
TWIGS = ((303, 397, 647, 778), (632, 450, 959, 832), (650, 40, 940, 371), (187, 45, 431, 313))
GREEN, SNOW, WOOD = np.array((0.060, 0.105, 0.045)), np.array((0.84, 0.89, 0.96)), (0.075, 0.06, 0.05)


def cut(folder, box):
    """Color, outline and slope of the one twig that fills most of the box."""
    color, alpha, normal = (Image.open(glob.glob(os.path.join(folder, f"twig_{kind}_1k.*"))[0]).convert("RGB") for kind in ("diff", "alpha", "nor_gl"))
    left, top, right, bottom = (int(value * color.size[0] / 1000) for value in box)
    here = slice(top, bottom), slice(left, right)
    color, mask, normal = to_linear(np.asarray(color, float)[here] / 255), np.asarray(alpha, float)[here][..., 0] / 255, np.asarray(normal, float)[here] / 127.5 - 1
    parts, count = ndimage.label(mask > 0.15, np.ones((3, 3)))
    largest = 1 + np.argmax(ndimage.sum(mask, parts, range(1, count + 1)))
    mask = mask * (parts == largest)
    mean = color[mask > 0.5].mean(0)
    return np.clip(color / mean, 0.25, 2.2) * GREEN, mask, normal[..., :2]


def branch(twigs, seed, sides=7):
    """Branch with flat twigs on both sides, the longest near the trunk."""
    t = Sheet(seed)
    main = t.stem(0.5, 0.0, math.pi / 2, 0.66, 0.013, 0.05, 10, tone=WOOD)
    places = []
    for i in range(sides):
        at = 0.6 + i * 8.6 / sides
        x, y = (main[int(at)][n] + (main[int(at) + 1][n] - main[int(at)][n]) * (at % 1) for n in (0, 1))
        for side in (-1, 1):
            places.append((x, y, math.pi / 2 + side * t.random.uniform(0.75, 1.1), 0.5 - 0.036 * i))
    places += [(*main[-1][:2], math.pi / 2 + t.random.normal(0, 0.1), 0.38), (*main[7][:2], math.pi / 2 + 0.3, 0.34), (*main[7][:2], math.pi / 2 - 0.3, 0.34)]
    for k in t.random.permutation(len(places)):
        t.leaf(twigs[t.random.integers(len(twigs))], *places[k], 0.66 + 0.5 * k / len(places), 0.2, 1.15)
    return t.result()


def noise(rng, size):
    return ndimage.gaussian_filter(rng.normal(size=(CELL, CELL)), size, mode="wrap") * size * 3.5


def snowed(picture, seed, amount):
    """Snow lies in cushions where many needles carry it, the tips look out."""
    color, mask, slope = picture
    rng = np.random.default_rng(seed)
    carried = ndimage.gaussian_filter(mask, 8) + 0.14 * noise(rng, 26) + 0.06 * noise(rng, 6)
    edge = 1 - amount
    share = np.clip((carried - edge) / 0.05, 0, 1)
    thick = ndimage.gaussian_filter(np.clip(carried - edge, 0, 0.4), 4)
    down, right = np.gradient(thick)
    lean = np.dstack([-right, down]) * 26 + 0.06 * np.dstack([noise(rng, 2), noise(rng, 2)])
    # Darker and bluer at the rim, where the cushion bends down
    rim = np.clip(thick / 0.16, 0, 1)[..., None]
    white = SNOW * (0.62 + 0.38 * rim) * (1 + 0.07 * noise(rng, 14)[..., None]) * (np.array((0.94, 0.97, 1.0)) * (1 - rim) + rim)
    # Single flakes hold on the needles too.
    dust = np.clip(noise(rng, 1.2) * 0.55 - 0.1, 0, 0.75)[..., None]
    color = color * (1 - dust) + SNOW * 0.8 * dust
    s = share[..., None]
    return color * (1 - s) + white * s, np.maximum(mask, share), slope * (1 - s) + lean * s


def bare(seed):
    """Twigs of a tree without leaves. Snow lies on them as a thin line."""
    t = Sheet(seed)
    todo = [(0.5, 0.0, math.pi / 2 + a, long, 0.013, 0) for a, long in ((0.05, 0.62), (0.5, 0.5), (-0.45, 0.52))]
    while todo:
        x, y, angle, length, width, depth = todo.pop()
        points = t.stem(x, y, angle, length, width, 0.12, 7, tone=np.array(WOOD) * t.random.uniform(0.8, 1.5))
        if depth < 3:
            for i, (px, py, way) in enumerate(points[1:], 1):
                side = 1 if (i + depth) % 2 else -1
                todo.append((px, py, way + side * t.random.uniform(0.45, 0.95), length * t.random.uniform(0.32, 0.55), max(width * 0.55, 0.0028), depth + 1))
    color, mask, slope = t.result()
    above = np.clip(mask - np.roll(mask, 4, 0), 0, 1) * (noise(np.random.default_rng(seed), 9) > -0.35)
    line = np.clip(np.maximum(above, np.roll(above, -2, 0)), 0, 1)
    s = line[..., None]
    return color * (1 - s) + SNOW * 0.92 * s, np.maximum(mask, line), slope


def main():
    source, target = sys.argv[1:3]
    twigs = [cut(source, box) for box in TWIGS]
    made = {"needle": branch(twigs, 81), "small": snowed(branch(twigs, 82), 5, 0.40), "bush": snowed(branch(twigs, 83, 6), 6, 0.52), "broad": bare(84)}
    sheet, relief = np.zeros((2 * CELL, 2 * CELL, 4)), np.full((2 * CELL, 2 * CELL, 3), 0.5)
    relief[..., 2] = 1
    for name, (column, row) in leaf_sheet.LEAVES.items():
        color, mask, slope = made[name]
        here = slice(row * CELL, (row + 1) * CELL), slice(column * CELL, (column + 1) * CELL)
        print(name, "covers", (mask > 0.4).mean().round(3))
        sheet[here] = np.dstack([to_srgb(np.clip(spread(color, mask), 0, 1)), mask])
        slope = np.clip(slope, -1.2, 1.2)
        relief[here] = np.dstack([slope, np.ones((CELL, CELL))]) / np.sqrt(1 + (slope ** 2).sum(-1))[..., None] / 2 + 0.5
    if len(sys.argv) > 3:
        shown = sheet[..., :3] * sheet[..., 3:] + np.array((0.45, 0.5, 0.65)) * (1 - sheet[..., 3:])
        Image.fromarray((np.hstack([shown, relief]) * 255).astype(np.uint8)).save(sys.argv[3])
        if target == "-":
            return
    with tempfile.TemporaryDirectory() as folder:
        encode(sheet, os.path.join(target, "leaves_winter_albedo.ktx2"), True, folder)
        encode(relief.reshape(CELL, 2, CELL, 2, 3).mean((1, 3)), os.path.join(target, "leaves_winter_normal.ktx2"), False, folder)


if __name__ == "__main__":
    main()
