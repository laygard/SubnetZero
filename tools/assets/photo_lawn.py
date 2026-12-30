"""Pictures of blades of grass for lawns, put together from scanned blades of Poly Haven (CC0).

Usage: python photo_lawn.py <folder with the unpacked models of Poly Haven> <output folder> [preview.png]
Two rows: mown lawn above, long grass from the edges below. 0.6 m wide and each 0.15 m high at full length. The average color is
that of the ground below, so the blades end nowhere abruptly. Needs the program ktx, as photo_textures.py.
"""
import math
import os
import sys
import tempfile

import numpy as np
from PIL import Image

from photo_leaves import spread
from photo_textures import encode, to_linear, to_srgb

WIDE, HIGH = 2048, 512
# Average color of the ground in linear light, see freibad.py
GROUND = np.array((0.105, 0.15, 0.042))
# left, top, right, bottom in thousandths, and turned so that the root is below
SHORT = [("grass_bermuda_01", box, 0) for box in ((350, 20, 480, 312), (530, 25, 670, 235), (45, 415, 195, 545), (280, 400, 460, 540), (535, 355, 720, 550), (780, 315, 940, 550))]
SEEDS = [("grass_bermuda_01", box, 0) for box in ((40, 675, 180, 990), (225, 625, 390, 990), (420, 680, 615, 992), (695, 660, 870, 992))]
DEAD = [("grass_bermuda_01", (40, 155, 310, 290), 0), ("grass_bermuda_01", (680, 105, 950, 235), 0)]
LONG = [("grass_medium_02", box, 0) for box in ((30, 10, 172, 965), (150, 165, 300, 815), (362, 230, 408, 727), (668, 165, 830, 895), (860, 20, 978, 1000))]
STRAW = [("grass_medium_02", (450, 55, 612, 762), 0), ("grass_medium_02", (550, 445, 635, 805), 0), ("grass_medium_02", (795, 260, 852, 620), 0)]


def cut(folder, model, box):
    base = os.path.join(folder, model, "textures", model)
    color = to_linear(np.asarray(Image.open(f"{base}_diff_1k.jpg").convert("RGB"), float) / 255)
    alpha = np.asarray(Image.open(f"{base}_alpha_1k.png"), float)
    alpha = alpha / alpha.max()
    left, top, right, bottom = (int(v * 1.024) for v in box)
    color, alpha = color[top:bottom, left:right], alpha[top:bottom, left:right]
    # Without a piece of a neighbour at the rim
    from scipy import ndimage
    parts, count = ndimage.label(alpha > 0.3)
    main = 1 + np.argmax(ndimage.sum(alpha, parts, range(1, count + 1)))
    alpha = alpha * ndimage.binary_dilation(parts == main, iterations=2)
    rows, columns = np.where((alpha > 0.3).any(1))[0], np.where((alpha > 0.3).any(0))[0]
    place = slice(rows[0], rows[-1] + 1), slice(columns[0], columns[-1] + 1)
    return color[place], alpha[place]


class Row:
    def __init__(self, seed):
        self.random, self.color, self.mask = np.random.default_rng(seed), np.zeros((HIGH, WIDE, 3)), np.zeros((HIGH, WIDE))

    def plant(self, blade, height, tone, lean, wide=1.0):
        color, mask = blade
        high = max(8, round(height * HIGH))
        broad = max(5, round(high * mask.shape[1] / mask.shape[0] * wide))
        layers = [Image.fromarray(np.ascontiguousarray(layer).astype(np.float32)).resize((broad, high), Image.BOX if high < len(mask) else Image.BICUBIC) for layer in (*np.moveaxis(color, -1, 0), mask)]
        if self.random.random() < 0.5:
            layers = [layer.transpose(Image.FLIP_LEFT_RIGHT) for layer in layers]
        layers = [np.asarray(layer.rotate(math.degrees(lean), Image.BICUBIC, expand=True)) for layer in layers]
        picture, shape = np.dstack(layers[:3]) * tone, np.clip(layers[3], 0, 1)
        # The picture goes on at its other end. Roots end a little below its lower edge.
        x, top = int(self.random.integers(0, WIDE)), HIGH - len(shape) + int(0.02 * HIGH + abs(math.sin(lean)) * broad / 2)
        first = max(0, -top)
        here = np.ix_(np.arange(max(top, 0), min(top + len(shape), HIGH)), (x + np.arange(shape.shape[1])) % WIDE)
        part = slice(first, first + here[0].shape[0])
        m = shape[part][..., None]
        self.color[here] = self.color[here] * (1 - 0.35 * m) * (1 - m) + picture[part] * m
        self.mask[here] = np.maximum(self.mask[here], shape[part])


def main():
    source, target = sys.argv[1:3]
    short, seeds, dead, long, straw = ([cut(source, model, box) for model, box, _ in group] for group in (SHORT, SEEDS, DEAD, LONG, STRAW))
    # All green blades get the same average green, scans of two plants would look like two lawns.
    even = lambda group, goal: [(color * (goal / color[mask > 0.5].mean(0)) ** 0.75, mask) for color, mask in group]
    short, seeds, long = even(short, GROUND), even(seeds, GROUND), even(long, GROUND * (1.05, 1.0, 1.0))
    dry = np.array((0.24, 0.19, 0.09))
    dead, straw = even(dead, dry), even(straw, dry)
    lawn, wild = Row(5), Row(6)
    for k in range(230):
        depth, luck = 0.55 + 0.6 * k / 230, lawn.random.random()
        tone = depth * lawn.random.uniform(0.75, 1.25)
        if luck < 0.5:
            lawn.plant(short[lawn.random.integers(len(short))], lawn.random.uniform(0.4, 0.8), tone, lawn.random.normal(0, 0.16), 0.8)
        elif luck < 0.9:
            # Cut off by the mower, only their lower part
            color, mask = long[lawn.random.integers(1, len(long))]
            size = lawn.random.uniform(0.35, 0.6)
            half = slice(int(len(mask) * (1 - size)), len(mask))
            lawn.plant((color[half], mask[half]), lawn.random.uniform(0.6, 0.95), tone, lawn.random.normal(0, 0.2), 0.42)
        else:
            lawn.plant(dead[lawn.random.integers(len(dead))], lawn.random.uniform(0.18, 0.32), tone, lawn.random.normal(0, 0.1))
    for k in range(150):
        depth, luck = 0.55 + 0.6 * k / 150, wild.random.random()
        group, low, high = (long, 0.5, 0.95) if luck < 0.62 else (seeds, 0.45, 0.8) if luck < 0.76 else (straw, 0.4, 0.8) if luck < 0.86 else (short, 0.25, 0.5)
        wild.plant(group[wild.random.integers(len(group))], wild.random.uniform(low, high), depth * wild.random.uniform(0.75, 1.25), wild.random.normal(0, 0.14), 0.7 if group is long else 1)
    sheet = np.zeros((2 * HIGH, WIDE, 4))
    for i, row in enumerate((lawn, wild)):
        color = row.color * (GROUND * 1.12 / row.color[row.mask > 0.5].mean(0))
        mask = row.mask.copy()
        mask[:4] = 0
        sheet[i * HIGH:(i + 1) * HIGH] = np.dstack([to_srgb(np.clip(spread(color, mask), 0, 1)), mask])
        print("covers", (mask > 0.4).mean().round(2))
    if len(sys.argv) > 3:
        Image.fromarray(((sheet[..., :3] * sheet[..., 3:] + np.array((0.5, 0.5, 0.65)) * (1 - sheet[..., 3:])) * 255).astype(np.uint8)).save(sys.argv[3])
    with tempfile.TemporaryDirectory() as folder:
        encode(sheet, os.path.join(target, "lawn_albedo.ktx2"), True, folder)


if __name__ == "__main__":
    main()
