"""Pictures of twigs for all trees, bushes and hedges, cut out by their transparency.

Every picture is a twig that grows from the middle of its lower edge upwards. They are almost white, the plants bring their color.
"""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

# Column and row on the sheet
LEAVES = {"broad": (0, 0), "small": (1, 0), "needle": (0, 1), "bush": (1, 1)}
CELL, FINER = 512, 3
BASE, STEM = np.array((206.0, 226.0, 168.0)), (124, 104, 78)


def window(name):
    """Texture coordinates (left, top, right, bottom)."""
    column, row = LEAVES[name]
    edge = 0.004
    return column / 2 + edge, row / 2 + edge, (column + 1) / 2 - edge, (row + 1) / 2 - edge


class Twig:
    """One picture, drawn larger and then reduced. Coordinates go from 0 to 1, y from the lower edge upwards."""

    def __init__(self, seed):
        self.size = CELL * FINER
        # What is transparent has the color of the leaves too, so that no pale rim shows from far away.
        self.image = Image.new("RGBA", (self.size, self.size), (150, 162, 120, 0))
        self.draw, self.random = ImageDraw.Draw(self.image), np.random.default_rng(seed)

    def points(self, points):
        return [(x * self.size, (1 - y) * self.size) for x, y in points]

    def line(self, points, width, color):
        self.draw.line(self.points(points), fill=(*(int(np.clip(v, 0, 255)) for v in color), 255), width=max(1, round(width * self.size)), joint="curve")

    def polygon(self, points, color):
        self.draw.polygon(self.points(points), fill=(*(int(np.clip(v, 0, 255)) for v in color), 255))

    def color(self, tone):
        """Every leaf has its own shade between yellow and blue green."""
        return BASE * tone + np.array((20, 5, -20)) * self.random.normal(0, 0.36)

    def leaf(self, x, y, angle, length, wide, tone, veins=5, teeth=0.0, blunt=0.75):
        """Leaf with two halves, a midrib and side veins."""
        c, s = math.cos(angle), math.sin(angle)
        bend = self.random.uniform(-0.18, 0.18)

        def place(along, across):
            across = across + bend * length * math.sin(math.pi * along) * 0.5
            return x + (along * length) * c - across * s, y + (along * length) * s + across * c

        def edge(t):
            return length * wide * math.sin(math.pi * t ** blunt) ** 0.85 if 0 < t < 1 else 0.0

        steps = np.linspace(0, 1, 17)
        saw = [1 + teeth * (1 if i % 2 else -1) for i in range(len(steps))]
        base = self.color(tone)
        light = self.random.choice((-1, 1))
        for side in (-1, 1):
            half = [place(t, side * edge(t) * k) for t, k in zip(steps, saw)] + [place(t, 0) for t in steps[::-1]]
            self.polygon(half, base * (1.06 if side == light else 0.84))
        for i in range(veins):
            t = 0.12 + 0.66 * i / max(veins - 1, 1)
            for side in (-1, 1):
                reach = min(t + 0.17, 0.96)
                self.line([place(t, 0), place(reach, side * edge(reach) * 0.86)], 0.0016, base * 1.22)
        self.line([place(-0.12, 0), place(0.5, 0), place(0.96, 0)], 0.0034, base * 1.28 + 6)

    def stem(self, x, y, angle, length, width, bends=0.1, parts=8):
        """Thin branch. Returns its points with their directions."""
        result = [(x, y, angle)]
        for i in range(parts):
            angle += self.random.normal(0, bends)
            nx, ny = x + math.cos(angle) * length / parts, y + math.sin(angle) * length / parts
            self.line([(x, y), (nx, ny)], width * (1 - 0.6 * i / parts), STEM)
            x, y = nx, ny
            result.append((x, y, angle))
        return result

    def result(self):
        small = self.image.resize((CELL, CELL), Image.LANCZOS)
        pixels = np.asarray(small).astype(float)
        # Nothing may touch the edge of the picture, its neighbour would show there.
        y, x = np.mgrid[0:CELL, 0:CELL]
        rim = np.minimum(np.minimum(x, CELL - 1 - x), np.minimum(y, CELL - 1 - y))
        pixels[..., 3] *= np.clip((rim - 3) / 3, 0, 1)
        return Image.fromarray(pixels.astype(np.uint8), "RGBA")


def broad():
    """Twig of a lime or beech with single toothed leaves."""
    t = Twig(501)
    for x, angle, length, tone in ((0.5, 1.95, 0.62, 0.74), (0.5, 1.2, 0.66, 0.8), (0.5, 1.57, 0.8, 1.0)):
        main = t.stem(x, 0.02, angle, length, 0.013, 0.07)
        for i, (px, py, way) in enumerate(main[2:], 2):
            side = 1 if i % 2 else -1
            if i < 8:
                twig = t.stem(px, py, way + side * t.random.uniform(0.6, 0.95), length * 0.3 * (1.15 - 0.07 * i), 0.006, 0.12, 3)
                for qx, qy, turn in twig[1:]:
                    for s in (-1, 1):
                        if t.random.random() < 0.8:
                            t.leaf(qx, qy, turn + s * t.random.uniform(0.4, 1.0), t.random.uniform(0.1, 0.145), 0.31, tone * t.random.uniform(0.76, 1.1), 5, 0.05)
            t.leaf(px, py, way - side * t.random.uniform(0.5, 1.0), t.random.uniform(0.1, 0.15), 0.31, tone * t.random.uniform(0.8, 1.12), 5, 0.05)
        t.leaf(*main[-1][:2], main[-1][2], 0.15, 0.31, tone * 1.1, 5, 0.05)
    return t.result()


def small():
    """Feathered leaves of an ash or acacia: many small leaflets in pairs."""
    t = Twig(502)
    main = t.stem(0.5, 0.02, 1.57, 0.7, 0.012, 0.09)
    feathers = [(*main[i], side * t.random.uniform(0.55, 1.05), 0.44 - 0.026 * i) for i in range(1, 9) for side in (-1, 1)] + [(*main[-1], 0.0, 0.26)]
    for px, py, way, turn, length in feathers:
        rib = t.stem(px, py, way + turn, length, 0.0045, 0.05, 8)
        tone = t.random.uniform(0.76, 1.06)
        for k, (qx, qy, angle) in enumerate(rib[1:], 1):
            for s in (-1, 1):
                t.leaf(qx, qy, angle + s * t.random.uniform(0.95, 1.25), 0.07 * (1.1 - 0.05 * k), 0.24, tone * t.random.uniform(0.86, 1.1), 0, 0, 0.85)
        t.leaf(*rib[-1][:2], rib[-1][2], 0.065, 0.24, tone, 0, 0, 0.85)
    return t.result()


def needle():
    """Branch of a spruce."""
    t = Twig(503)
    main = t.stem(0.5, 0.01, 1.57, 0.92, 0.014, 0.025, 14)
    twigs = [(main, 1.0)]
    for i in range(1, 14):
        for side in (-1, 1):
            px, py, way = main[i]
            twigs.append((t.stem(px, py, way + side * t.random.uniform(0.75, 0.95), 0.42 * (1.06 - 0.066 * i), 0.006, 0.05, 6), t.random.uniform(0.72, 0.98)))
    for points, tone in twigs[1:] + twigs[:1]:
        for (ax, ay, way), (bx, by, _) in zip(points, points[1:]):
            count = max(3, round(math.hypot(bx - ax, by - ay) / 0.0052))
            for k in range(count):
                x, y = ax + (bx - ax) * k / count, ay + (by - ay) * k / count
                for s in (-1, 1):
                    angle, length = way + s * t.random.uniform(0.5, 0.95), t.random.uniform(0.026, 0.042)
                    t.line([(x, y), (x + math.cos(angle) * length, y + math.sin(angle) * length)], 0.0036, t.color(tone * t.random.uniform(0.66, 1.1)))
    return t.result()


def bush():
    """Dense shoots with small round leaves, for hedges and bushes."""
    t = Twig(504)
    for x, angle, length, tone in ((0.42, 1.98, 0.58, 0.7), (0.58, 1.16, 0.58, 0.72), (0.46, 1.78, 0.78, 0.84), (0.55, 1.36, 0.8, 0.88), (0.5, 1.57, 0.86, 1.0)):
        main = t.stem(x, 0.02, angle, length, 0.008, 0.08, 12)
        for i, (px, py, way) in enumerate(main[1:], 1):
            for s in (-1, 1):
                t.leaf(px, py, way + s * t.random.uniform(0.55, 1.15), t.random.uniform(0.085, 0.125), 0.36, tone * t.random.uniform(0.74, 1.1) * (0.86 + 0.02 * i), 3, 0, 0.7)
        t.leaf(*main[-1][:2], main[-1][2], 0.095, 0.34, tone * 1.14, 3, 0, 0.7)
    return t.result()


def leaves():
    """The whole sheet."""
    sheet = Image.new("RGBA", (2 * CELL, 2 * CELL))
    for name, build in (("broad", broad), ("small", small), ("needle", needle), ("bush", bush)):
        column, row = LEAVES[name]
        sheet.paste(build(), (column * CELL, row * CELL))
    pixels = np.asarray(sheet).copy()
    # Transparent pixels take the color of what is next to them, and a table of colors makes the file much smaller.
    solid = pixels[..., 3:4] > 100
    spread = Image.fromarray((pixels[..., :3] * solid).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9))
    share = Image.fromarray((solid[..., 0] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9))
    near = np.asarray(spread).astype(float) / np.maximum(np.asarray(share).astype(float)[..., None] / 255, 0.02)
    pixels[..., :3] = np.where(solid, pixels[..., :3], np.clip(np.where(np.asarray(share)[..., None] > 5, near, (150, 162, 120)), 0, 255)) // 8 * 8 + 4
    pixels[..., 3] = np.round(pixels[..., 3] / 51.0) * 51
    return Image.fromarray(pixels, "RGBA").quantize(224, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
