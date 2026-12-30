"""The sheet of twigs for all trees, bushes and hedges once more, with photographed leaves on the same twigs.

Usage: python photo_leaves.py <folder with the unpacked models of Poly Haven> <output folder> [preview.png]
Every twig keeps its place, outline and average color from leaf_sheet.py, so the crowns of the maps stay as dense and as bright
as they were: nobody is seen better or worse behind them. Needs the program ktx, as photo_textures.py.
"""
import math
import os
import sys
import tempfile

import cv2
import numpy as np
from PIL import Image, ImageFilter

import leaf_sheet
from photo_textures import encode, to_linear, to_srgb

CELL = 1024
# Kind of twig: (model, single leaves on its picture as left, top, right, bottom in thousandths, how much wider than drawn)
PHOTOS = {
    "broad": ("shrub_01", ((440, 15, 685, 350), (200, 405, 480, 745), (710, 395, 930, 710), (745, 130, 885, 315)), 1.12),
    "small": ("shrub_04", ((232, 640, 335, 870), (550, 680, 642, 850), (604, 380, 698, 560), (428, 398, 538, 590)), 1.0),
    "bush": ("shrub_04", ((232, 640, 335, 870), (550, 680, 642, 850), (604, 380, 698, 560), (428, 398, 538, 590)), 1.05),
}


def largest(mask):
    """Only what hangs together with the middle, scans have thin threads between the leaves."""
    soft = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.MaxFilter(5)), float) / 255
    return mask * (np.asarray(Image.fromarray((soft * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)), float) / 255)


def cut(folder, model, boxes):
    """Leaves with their tip at the top: brightness around 1 with three colors, and the outline."""
    name = os.path.join(folder, model, "textures", model)
    size = "2k" if os.path.exists(f"{name}_diff_2k.jpg") else "1k"
    color = to_linear(np.asarray(Image.open(f"{name}_diff_{size}.jpg").convert("RGB"), float) / 255)
    alpha = np.asarray(Image.open(f"{name}_alpha_{size}.png"), float)
    alpha = (alpha if alpha.ndim == 2 else alpha[..., 0]) / (65535 if alpha.max() > 255 else 255)
    result = []
    for box in boxes:
        left, top, right, bottom = (int(value * len(color) / 1000) for value in box)
        mask, leaf = largest(alpha[top:bottom, left:right]), color[top:bottom, left:right]
        inside = mask > 0.5
        rows, columns = np.where(inside.any(1))[0], np.where(inside.any(0))[0]
        place = slice(rows[0], rows[-1] + 1), slice(columns[0], columns[-1] + 1)
        mean = leaf[inside].mean(0)
        grey = leaf @ (0.2126, 0.7152, 0.0722) / (mean @ (0.2126, 0.7152, 0.0722))
        hue = leaf / np.maximum(leaf @ (0.2126, 0.7152, 0.0722), 1e-4)[..., None]
        hue = 1 + 0.6 * (hue / (mean / (mean @ (0.2126, 0.7152, 0.0722))) - 1)
        result.append(((np.clip(grey, 0.25, 2.2)[..., None] * np.clip(hue, 0.5, 1.8))[place], mask[place]))
    return result


def twig(leaves, wider):
    class PhotoTwig(leaf_sheet.Twig):
        def __init__(self, seed):
            super().__init__(seed)
            self.size = CELL
            self.color = np.zeros((CELL, CELL, 3))
            self.mask = np.zeros((CELL, CELL))
            self.own = np.random.default_rng(seed)

        def shade(self, tone):
            return to_linear(np.clip(leaf_sheet.BASE * tone + np.array((20, 5, -20)) * self.random.normal(0, 0.36), 0, 255) / 255)

        def lay(self, picture, mask, x, y):
            """Lays a picture down with its middle at x, y in pixels. What is below it gets its soft shadow."""
            high, wide = mask.shape
            top, left = round(y - high / 2), round(x - wide / 2)
            y0, x0, y1, x1 = max(top, 0), max(left, 0), min(top + high, CELL), min(left + wide, CELL)
            if y0 >= y1 or x0 >= x1:
                return
            part = slice(y0 - top, y1 - top), slice(x0 - left, x1 - left)
            here = slice(y0, y1), slice(x0, x1)
            dark = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(CELL / 130)), float)[part] / 255
            self.color[here] *= 1 - 0.5 * dark[..., None]
            m = mask[part][..., None]
            self.color[here] = self.color[here] * (1 - m) + picture[part] * m
            self.mask[here] = np.maximum(self.mask[here], mask[part])

        def leaf(self, x, y, angle, length, wide, tone, veins=5, teeth=0.0, blunt=0.75):
            photo, outline = leaves[self.own.integers(len(leaves))]
            if self.own.random() < 0.5:
                photo, outline = photo[:, ::-1], outline[:, ::-1]
            # The same numbers in the same order as in leaf_sheet.py, so that all twigs grow as they did.
            self.random.uniform(-0.18, 0.18)
            tone = self.shade(tone)
            self.random.choice((-1, 1))
            high, broad = max(6, round(length * CELL)), max(4, round(2 * length * wide * wider * CELL * 0.98))
            layers = [Image.fromarray(photo[..., i].astype(np.float32)).resize((broad, high), Image.BOX if high < len(photo) else Image.BICUBIC) for i in range(3)]
            shape = Image.fromarray(outline.astype(np.float32)).resize((broad, high), Image.BOX if high < len(photo) else Image.BICUBIC)
            turn = math.degrees(angle) - 90
            around = [np.asarray(layer.rotate(turn, Image.BICUBIC, expand=True)) for layer in (*layers, shape)]
            # One half of a leaf faces the light, as it is folded along its midrib.
            v, u = np.mgrid[0:high, 0:broad]
            fold = Image.fromarray((1 + 0.16 * self.own.choice((-1, 1)) * np.tanh((u - broad / 2) / (0.08 * broad)) + 0.12 * (0.5 - v / high)).astype(np.float32))
            fold = np.asarray(fold.rotate(turn, Image.BICUBIC, expand=True))
            picture = np.dstack(around[:3]) * fold[..., None] * tone
            middle = x + math.cos(angle) * length / 2, y + math.sin(angle) * length / 2
            self.lay(np.clip(picture, 0, 1), np.clip(around[3], 0, 1), middle[0] * CELL, (1 - middle[1]) * CELL)

        def line(self, points, width, color):
            """Round wood, bright on one side."""
            for (ax, ay), (bx, by) in zip(points, points[1:]):
                length = math.hypot(bx - ax, by - ay) * CELL
                thick = max(2, round(width * CELL * 1.1))
                across = np.linspace(-1, 1, thick)[None, :]
                grain = 1 + 0.25 * self.own.normal(0, 1, (max(2, round(length) + 2), 1)) * (1 - abs(across)) * 0.5
                wood = np.clip(np.sqrt(np.maximum(1 - across ** 2, 0.08)) * (1 + 0.3 * across) * grain, 0.15, 1.5).astype(np.float32)
                turn = math.degrees(math.atan2(by - ay, bx - ax)) - 90
                light = np.asarray(Image.fromarray(wood).rotate(turn, Image.BILINEAR, expand=True))
                shape = np.asarray(Image.fromarray(np.ones_like(wood)).rotate(turn, Image.BILINEAR, expand=True))
                wood = light[..., None] * to_linear(np.array(color, float) / 255)
                self.lay(wood, np.clip(shape, 0, 1), (ax + bx) / 2 * CELL, (1 - (ay + by) / 2) * CELL)

        def result(self):
            y, x = np.mgrid[0:CELL, 0:CELL]
            rim = np.minimum(np.minimum(x, CELL - 1 - x), np.minimum(y, CELL - 1 - y))
            return np.dstack([self.color, self.mask * np.clip((rim - 5) / 5, 0, 1)])

    return PhotoTwig


def spread(color, mask):
    """What is transparent has the color of what is next to it, so that no rim shows from far away."""
    total, share = color * mask[..., None], mask.copy()
    result, known = np.where(mask[..., None] > 0.5, color, 0), mask > 0.5
    for radius in (2, 6, 18, 60, 200):
        def soft(layer):
            return cv2.blur(layer.astype(np.float32), (2 * radius + 1, 2 * radius + 1))
        weight = soft(share)
        near = np.dstack([soft(total[..., i]) for i in range(3)]) / np.maximum(weight, 1e-6)[..., None]
        fresh = ~known & (weight > 1e-3)
        result[fresh], known = near[fresh], known | fresh
    return result


def main():
    source, target = sys.argv[1:3]
    sheet = np.zeros((2 * CELL, 2 * CELL, 4))
    for name, (column, row) in leaf_sheet.LEAVES.items():
        old = np.asarray(getattr(leaf_sheet, name)(), float) / 255
        solid = old[..., 3] > 0.4
        goal = to_linear(old[..., :3])[solid].mean(0)
        if name in PHOTOS:
            model, boxes, wider = PHOTOS[name]
            usual, leaf_sheet.Twig = leaf_sheet.Twig, twig(cut(source, model, boxes), wider)
            made = getattr(leaf_sheet, name)()
            leaf_sheet.Twig = usual
        else:
            larger = Image.fromarray((old * 255).astype(np.uint8), "RGBA").resize((CELL, CELL), Image.BICUBIC)
            made = np.asarray(larger, float) / 255
            made = np.dstack([to_linear(made[..., :3]), made[..., 3]])
        color, mask = made[..., :3], made[..., 3]
        color = color * (goal / color[mask > 0.4].mean(0))
        print(name, "covers", solid.mean().round(3), "now", (mask > 0.4).mean().round(3))
        sheet[row * CELL:(row + 1) * CELL, column * CELL:(column + 1) * CELL] = np.dstack([to_srgb(np.clip(spread(color, mask), 0, 1)), mask])
    if len(sys.argv) > 3:
        shown = sheet[..., :3] * sheet[..., 3:] + np.array((0.27, 0.27, 0.35)) * (1 - sheet[..., 3:])
        Image.fromarray((shown * 255).astype(np.uint8)).save(sys.argv[3])
    with tempfile.TemporaryDirectory() as folder:
        encode(sheet, os.path.join(target, "leaves_photo_albedo.ktx2"), True, folder)


if __name__ == "__main__":
    main()
