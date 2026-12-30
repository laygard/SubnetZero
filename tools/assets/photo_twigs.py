"""Sheet of twigs with real leaves of the right size, and the normals of every single leaf on it.

Usage: python photo_twigs.py <folder with the unpacked models of Poly Haven> <output folder> [preview.png]
Laid out as the sheet of leaf_sheet.py and just as dense, so a map only has to name the material base:leaves_fine for "leaves" in
its "looks". Compared to photo_leaves.py a twig carries many more and smaller leaves with sky between them, and every leaf has its
own light: from afar a crown no longer looks like a pile of large leaves. Needs the program ktx, as photo_textures.py.
"""
import math
import os
import sys
import tempfile

import numpy as np
from PIL import Image, ImageFilter

import leaf_sheet
from photo_leaves import spread
from photo_textures import encode, to_linear, to_srgb

CELL = 1024
LUMA = np.array((0.2126, 0.7152, 0.0722))
# Single leaves on the pictures, their tips at the top: left, top, right, bottom in thousandths
LIME = (("shrub_03", (317, 115, 510, 350)), ("shrub_03", (28, 310, 312, 605)), ("shrub_03", (455, 378, 592, 562)), ("shrub_03", (475, 600, 752, 897)),
        ("shrub_01", (440, 15, 685, 350)), ("shrub_01", (710, 395, 930, 710)), ("shrub_01", (745, 130, 885, 315)))
PRIVET = (("shrub_04", (232, 640, 335, 870)), ("shrub_04", (550, 680, 642, 850)), ("shrub_04", (604, 380, 698, 560)), ("shrub_01", (745, 130, 885, 315)), ("shrub_03", (455, 378, 592, 562)))
# Whole feathers of the jacaranda with the direction they grow in, in degrees
FEATHERS = ((160, 20, 1000, 470, 0), (270, 585, 1000, 1000, 180), (0, 320, 430, 700, 0))


def picture(folder, model, kind):
    for base, _, files in os.walk(os.path.join(folder, model)):
        for name in files:
            if f"_{kind}_" in name and not any(part in name for part in ("trunk", "branches")):
                return Image.open(os.path.join(base, name))
    raise FileNotFoundError(f"{model} {kind}")


def cut(folder, model, box):
    """Color around 1, outline and slope of what lies in the box."""
    color, alpha, normal = picture(folder, model, "diff").convert("RGB"), picture(folder, model, "alpha"), picture(folder, model, "nor_gl").convert("RGB")
    if normal.size != color.size:
        normal = normal.resize(color.size, Image.BOX)
    left, top, right, bottom = (int(value * color.size[0] / 1000) for value in box)
    here = slice(top, bottom), slice(left, right)
    mask = np.asarray(alpha, float)
    mask = (mask if mask.ndim == 2 else mask[..., 0]) / (65535 if mask.max() > 255 else 255 if mask.max() > 1 else 1)
    color, mask, normal = to_linear(np.asarray(color, float)[here] / 255), mask[here], np.asarray(normal, float)[here] / 127.5 - 1
    # Scans have thin threads between the leaves.
    soft = Image.fromarray((mask * 255).astype(np.uint8))
    mask = mask * np.asarray(soft.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(5)), float) / 255
    inside = mask > 0.5
    rows, columns = np.where(inside.any(1))[0], np.where(inside.any(0))[0]
    place = slice(rows[0], rows[-1] + 1), slice(columns[0], columns[-1] + 1)
    mean = color[inside].mean(0)
    grey = color @ LUMA / (mean @ LUMA)
    hue = 1 + 0.6 * (color / np.maximum(color @ LUMA, 1e-4)[..., None] / (mean / (mean @ LUMA)) - 1)
    return (np.clip(grey, 0.3, 2.0)[..., None] * np.clip(hue, 0.6, 1.6))[place], mask[place], normal[..., :2][place]


class Sheet:
    """One twig. Coordinates go from 0 to 1, y from the lower edge upwards."""

    def __init__(self, seed):
        self.random = np.random.default_rng(seed)
        self.color, self.mask, self.slope = np.zeros((CELL, CELL, 3)), np.zeros((CELL, CELL)), np.zeros((CELL, CELL, 2))

    def lay(self, color, mask, slope, x, y, shadow=0.45):
        high, wide = mask.shape
        top, left = round((1 - y) * CELL - high / 2), round(x * CELL - wide / 2)
        y0, x0, y1, x1 = max(top, 0), max(left, 0), min(top + high, CELL), min(left + wide, CELL)
        if y0 >= y1 or x0 >= x1:
            return
        part, here = (slice(y0 - top, y1 - top), slice(x0 - left, x1 - left)), (slice(y0, y1), slice(x0, x1))
        dark = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5)), float)[part] / 255
        self.color[here] *= 1 - shadow * dark[..., None]
        m = mask[part][..., None]
        self.color[here] = self.color[here] * (1 - m) + color[part] * m
        self.slope[here] = self.slope[here] * (1 - m) + slope[part] * m
        self.mask[here] = np.maximum(self.mask[here], mask[part])

    def leaf(self, photo, x, y, angle, length, tone, lean=0.38, wide=1.0):
        """Leaf that grows from x, y. It is turned and tilted, so one sees most of them shortened."""
        color, mask, slope = photo
        high = max(5, round(length * CELL * self.random.uniform(0.72, 1.0)))
        broad = max(4, round(length * CELL * mask.shape[1] / mask.shape[0] * wide * self.random.uniform(0.6, 1.0)))
        if self.random.random() < 0.5:
            color, mask, slope = color[:, ::-1], mask[:, ::-1], slope[:, ::-1] * (-1, 1)
        turn = math.degrees(angle) - 90
        fit = Image.BOX if high < len(mask) else Image.BICUBIC
        layers = [np.asarray(Image.fromarray(np.ascontiguousarray(layer).astype(np.float32)).resize((broad, high), fit).rotate(turn, Image.BICUBIC, expand=True)) for layer in (*np.moveaxis(color, -1, 0), mask, *np.moveaxis(slope, -1, 0))]
        u = np.tile((np.arange(broad) + 0.5) / broad * 2 - 1, (high, 1))
        fold = np.asarray(Image.fromarray(np.tanh(u * 5).astype(np.float32)).rotate(turn, Image.BICUBIC, expand=True))
        tilt = self.random.normal(0, lean, 2)
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        a, b = layers[4] * 0.8 + 0.28 * fold, layers[5] * 0.8
        slope = np.dstack([a * c - b * s + tilt[0], a * s + b * c + tilt[1]])
        warm = np.array((1.0, 1.0, 1.0)) + np.array((0.16, 0.03, -0.14)) * self.random.normal(0, 0.5)
        self.lay(np.dstack(layers[:3]) * tone * warm, np.clip(layers[3], 0, 1), slope, x + math.cos(angle) * length / 2, y + math.sin(angle) * length / 2)

    def stem(self, x, y, angle, length, width, bends=0.1, parts=8, droop=0.0, tone=(0.2, 0.15, 0.1)):
        result = [(x, y, angle)]
        for i in range(parts):
            angle += self.random.normal(0, bends) + droop * -math.cos(angle) / parts
            nx, ny = x + math.cos(angle) * length / parts, y + math.sin(angle) * length / parts
            thick, long = max(2, round(width * CELL * (1 - 0.7 * i / parts))), round(length / parts * CELL) + 3
            across = np.linspace(-1, 1, thick)
            wood = np.tile(np.sqrt(np.maximum(1 - across ** 2, 0.15)), (long, 1)).astype(np.float32)
            turn = math.degrees(angle) - 90
            light, shape = (np.asarray(Image.fromarray(layer).rotate(turn, Image.BILINEAR, expand=True)) for layer in (wood, np.ones_like(wood)))
            self.lay(light[..., None] * tone, np.clip(shape, 0, 1), np.zeros((*shape.shape, 2)), (x + nx) / 2, (y + ny) / 2, 0.2)
            x, y = nx, ny
            result.append((x, y, angle))
        return result

    def result(self):
        y, x = np.mgrid[0:CELL, 0:CELL]
        rim = np.minimum(np.minimum(x, CELL - 1 - x), np.minimum(y, CELL - 1 - y))
        return self.color, self.mask * np.clip((rim - 5) / 5, 0, 1), self.slope


def fan(photos, seed, shoots, leaves, size, sideways, droop, long, wide=1.0):
    """Twig that branches twice. The leaves sit alternately on the thin shoots and hang a little."""
    t = Sheet(seed)
    todo = []
    for x, angle, length in shoots:
        main = t.stem(x, 0.01, angle, length, 0.011, 0.07, 10, droop * 0.4)
        for i, (px, py, way) in enumerate(main[2:], 2):
            side = 1 if i % 2 else -1
            todo.append((px, py, way + side * t.random.uniform(*sideways), long * t.random.uniform(0.7, 1.1) * (1.15 - 0.06 * i), i / 10))
        todo.append((*main[-1], long * 0.6, 1.0))
    for k in t.random.permutation(len(todo)):
        px, py, way, length, far = todo[k]
        shoot = t.stem(px, py, way, length, 0.0045, 0.14, 6, droop)
        depth = 0.62 + 0.42 * k / len(todo)
        for j in range(leaves):
            place = (j + t.random.uniform(0.2, 1)) / leaves * 6
            at = min(int(place), 5)
            qx, qy = (shoot[at][n] + (shoot[at + 1][n] - shoot[at][n]) * (place - at) for n in (0, 1))
            turn = shoot[at][2] + (1 if j % 2 else -1) * t.random.uniform(0.35, 1.15) - droop * 0.35 * math.cos(shoot[at][2])
            t.leaf(photos[t.random.integers(len(photos))], qx, qy, turn, size * t.random.uniform(0.65, 1.1), depth * t.random.uniform(0.78, 1.16), wide=wide)
        t.leaf(photos[t.random.integers(len(photos))], *shoot[-1], size * 0.8, depth * 1.12, wide=wide)
    return t.result()


def broad(photos):
    return fan(photos, 71, ((0.5, 1.95, 0.64), (0.48, 1.2, 0.64), (0.5, 1.57, 0.78)), 8, 0.09, (0.55, 1.0), 0.5, 0.21)


def bush(photos):
    return fan(photos, 74, ((0.38, 1.9, 0.6), (0.62, 1.22, 0.6), (0.46, 1.7, 0.78), (0.55, 1.42, 0.78)), 8, 0.085, (0.4, 0.95), 0.0, 0.17, 1.15)


def small(feathers):
    t = Sheet(72)
    main = t.stem(0.5, 0.01, 1.57, 0.62, 0.011, 0.08)
    places = [(*main[i][:2], main[i][2] + side * t.random.uniform(0.5, 1.1), 0.46 - 0.02 * i) for i in range(1, 9) for side in (-1, 1)] + [(*main[-1], 0.4)]
    for k in t.random.permutation(len(places)):
        x, y, angle, length = places[k]
        t.leaf(feathers[t.random.integers(len(feathers))], x, y, angle, length, 0.7 + 0.4 * k / len(places), 0.2)
    return t.result()


def upright(photo, turn):
    """Feather that lies on its side, turned so that it grows upwards."""
    times = 1 if turn == 0 else 3
    color, mask, slope = (np.rot90(layer, times) for layer in photo)
    x, y = slope[..., 0], slope[..., 1]
    return color, mask, np.dstack([-y, x] if times == 1 else [y, -x])


def main():
    source, target = sys.argv[1:3]
    lime, privet = [cut(source, *entry) for entry in LIME], [cut(source, *entry) for entry in PRIVET]
    feathers = [upright(cut(source, "jacaranda_tree", box[:4]), box[4]) for box in FEATHERS]
    made = {"broad": broad(lime), "bush": bush(privet), "small": small(feathers)}
    sheet, relief = np.zeros((2 * CELL, 2 * CELL, 4)), np.full((2 * CELL, 2 * CELL, 3), 0.5)
    relief[..., 2] = 1
    for name, (column, row) in leaf_sheet.LEAVES.items():
        old = np.asarray(getattr(leaf_sheet, name)(), float) / 255
        solid = old[..., 3] > 0.4
        goal = to_linear(old[..., :3])[solid].mean(0)
        here = slice(row * CELL, (row + 1) * CELL), slice(column * CELL, (column + 1) * CELL)
        if name in made:
            color, mask, slope = made[name]
        else:
            # The spruce stays as it was drawn, its needles are fine enough.
            larger = np.asarray(Image.fromarray((old * 255).astype(np.uint8), "RGBA").resize((CELL, CELL), Image.BICUBIC), float) / 255
            color, mask, slope = to_linear(larger[..., :3]), larger[..., 3], np.zeros((CELL, CELL, 2))
        color = color * (goal / color[mask > 0.4].mean(0))
        print(name, "covers", solid.mean().round(3), "now", (mask > 0.4).mean().round(3))
        sheet[here] = np.dstack([to_srgb(np.clip(spread(color, mask), 0, 1)), mask])
        slope = np.clip(slope, -1.2, 1.2)
        relief[here] = np.dstack([slope, np.ones((CELL, CELL))]) / np.sqrt(1 + (slope ** 2).sum(-1))[..., None] / 2 + 0.5
    if len(sys.argv) > 3:
        shown = sheet[..., :3] * sheet[..., 3:] + np.array((0.45, 0.5, 0.65)) * (1 - sheet[..., 3:])
        Image.fromarray((np.hstack([shown, relief]) * 255).astype(np.uint8)).save(sys.argv[3])
        if target == "-":
            return
    with tempfile.TemporaryDirectory() as folder:
        encode(sheet, os.path.join(target, "leaves_fine_albedo.ktx2"), True, folder)
        encode(relief.reshape(CELL, 2, CELL, 2, 3).mean((1, 3)), os.path.join(target, "leaves_fine_normal.ktx2"), False, folder)


if __name__ == "__main__":
    main()
