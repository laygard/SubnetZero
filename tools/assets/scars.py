"""Draws the damage on maps: bullet holes, broken glass and tiles, algae, lime, long cracks, soot, rust, and wire mesh to look through.

Usage: python scars.py <folder> writes the sheet for a look at it.
Only maps that use it carry this sheet, see use(). The pictures are light where a map gives them the color of its stone.
"""
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import map_kit as kit  # noqa: E402
from decals import CELL, FINE, Canvas, Sheet, crop  # noqa: E402
from textures import SIZE, noise, smoothstep  # noqa: E402

# Name: (column, row, columns, rows) on a sheet of 8 x 8 cells.
SCARS = {
    "wire": (0, 0, 2, 2), "net": (2, 0, 2, 2), "shatter": (4, 0, 2, 2), "lost_tiles": (6, 0, 2, 2),
    "algae": (0, 2, 4, 1), "lime": (0, 3, 4, 1), "bullet": (4, 2, 1, 1), "chip": (5, 2, 1, 1), "burst": (4, 3, 2, 1), "rubbish": (6, 2, 2, 2),
    "split_1": (0, 4, 1, 4), "split_2": (1, 4, 1, 4), "soot": (2, 4, 2, 2), "gravel": (4, 4, 2, 2), "flakes": (6, 4, 2, 2),
    "rust_run": (2, 6, 1, 2), "wet_run": (3, 6, 1, 2), "sand_run": (4, 6, 4, 1), "roots": (4, 7, 4, 1),
}


def hole(canvas, x, y, size, random):
    """Hole of a shot: a light, broken rim around a dark middle."""
    def outline(radius, rough, count=15):
        return [(x + math.cos(t) * r, y + math.sin(t) * r) for t in np.linspace(0, 2 * math.pi, count)[:-1] for r in (radius * random.uniform(1 - rough, 1 + rough),)]
    canvas.polygon(outline(size, 0.32), (188, 180, 168, 255))
    canvas.polygon(outline(size * 0.66, 0.2), (138, 130, 120, 255))
    canvas.polygon(outline(size * 0.36, 0.15), (24, 21, 19, 255))
    for _ in range(4):
        t, far = random.uniform(0, 6.28), size * random.uniform(1.3, 2.0)
        canvas.line([(x + math.cos(t) * size * 0.8, y + math.sin(t) * size * 0.8), (x + math.cos(t + 0.2) * far, y + math.sin(t + 0.2) * far)], 0.01, (40, 36, 32, 190))


def mesh_picture(count, width, light, dark, knots=0.0):
    """Diagonal wires that go on in the next picture without a seam."""
    c = Canvas(2, 2)
    step = 1 / count
    for i in range(-count, 2 * count + 1):
        for shift, tone in ((width * 0.35, dark), (0, light)):
            c.line([(i * step + shift - 0.1, -0.1 + shift), (i * step + 1.1 + shift, 1.1 + shift)], width, tone)
            c.line([(i * step + shift + 0.1, -0.1 + shift), (i * step - 1.1 + shift, 1.1 + shift)], width, tone)
    for i in range(2 * count + 1) if knots else ():
        for k in range(2 * count + 1):
            if (i + k) % 2 == 0:
                c.circle(i * step / 2, k * step / 2, knots, light)
    return c.result()


def shatter(random):
    """Pane with a hole. Around it lie long cracks and a white bloom."""
    c = Canvas(2, 2)
    x, y = 0.46, 0.44
    c.circle(x, y, 0.2, (226, 234, 236, 60))
    rays = np.sort(random.uniform(0, 6.28, 17))
    ends = []
    for t in rays:
        far, points = random.uniform(0.3, 0.62), [(x, y)]
        for k in range(1, 5):
            bent = t + random.uniform(-0.09, 0.09)
            points.append((x + math.cos(bent) * far * k / 4, y + math.sin(bent) * far * k / 4))
        c.line(points, 0.007, (232, 238, 240, 235))
        ends.append(points)
    for level in (1, 2, 3):
        for a, b in zip(ends, ends[1:] + ends[:1]):
            if random.random() < 0.62:
                c.line([a[level], b[level]], 0.005, (226, 232, 236, 200))
    gap = [(x + math.cos(t) * r, y + math.sin(t) * r) for t in np.linspace(0, 6.28, 14)[:-1] for r in (random.uniform(0.07, 0.2),)]
    c.polygon(gap, (12, 13, 15, 255))
    c.line(gap + gap[:1], 0.008, (236, 242, 244, 255))
    picture = c.result()
    v, u = np.mgrid[0:picture.shape[0], 0:picture.shape[1]] / picture.shape[0]
    picture[..., 3] *= smoothstep(0, 0.05, u) * smoothstep(0, 0.05, 1 - u) * smoothstep(0, 0.05, v) * smoothstep(0, 0.05, 1 - v)
    return picture


def lost_tiles(random):
    """Fields where tiles have come off, with traces of the comb in the mortar, and halves that still hold."""
    c, count = Canvas(2, 2), 8
    for i in range(count):
        for k in range(count):
            far = math.hypot(i - 3.4, k - 3.6) + random.uniform(-1.3, 1.3)
            if far > 2.9:
                continue
            x, y, s = i / count, k / count, 1 / count
            tone = int(random.integers(150, 176))
            c.rectangle(x, y, x + s, y + s, (tone, tone - 6, tone - 16, 255))
            for line in range(4):
                c.line([(x + 0.006, y + s * (line + 0.6) / 4), (x + s - 0.006, y + s * (line + 0.4) / 4)], 0.006, (tone - 44, tone - 48, tone - 54, 255))
            c.line([(x, y + 0.003), (x + s, y + 0.003)], 0.01, (60, 56, 50, 255))
            c.line([(x + 0.003, y), (x + 0.003, y + s)], 0.01, (72, 68, 62, 255))
            if random.random() < 0.2:
                c.polygon([(x + s, y), (x + s, y + s), (x + s * random.uniform(0.1, 0.5), y + s)], (226, 232, 232, 255))
    for _ in range(9):
        t = random.uniform(0, 6.28)
        a = (0.44 + math.cos(t) * 0.33, 0.46 + math.sin(t) * 0.33)
        c.line([a, (a[0] + math.cos(t + 0.4) * 0.07, a[1] + math.sin(t + 0.4) * 0.07), (a[0] + math.cos(t) * 0.15, a[1] + math.sin(t) * 0.15)], 0.005, (50, 48, 46, 220))
    return c.result()


def rubbish(random):
    """Paper, bottle caps, a flat can and a straw. Nothing is written on them."""
    c = Canvas(2, 2)

    def turned(x, y, angle, points):
        return [(x + a * math.cos(angle) - b * math.sin(angle), y + a * math.sin(angle) + b * math.cos(angle)) for a, b in points]

    for _ in range(11):
        x, y, t = random.uniform(0.12, 0.88), random.uniform(0.12, 0.88), random.uniform(0, 6.28)
        kind = random.random()
        if kind < 0.45:
            w, h = random.uniform(0.03, 0.07), random.uniform(0.03, 0.05)
            tone = int(random.integers(196, 236))
            c.polygon(turned(x + 0.008, y + 0.01, t, [(-w, -h), (w, -h * 0.8), (w * 0.9, h), (-w * 0.8, h * 0.9)]), (30, 28, 24, 120))
            c.polygon(turned(x, y, t, [(-w, -h), (w, -h * 0.8), (w * 0.9, h), (-w * 0.8, h * 0.9)]), (tone, tone - 4, tone - 16, 255))
            c.line(turned(x, y, t, [(-w * 0.8, -h * 0.2), (w * 0.9, h * 0.1)]), 0.005, (tone - 50, tone - 52, tone - 60, 255))
        elif kind < 0.7:
            c.circle(x, y, 0.014, ((176, 60, 46, 255), (196, 170, 80, 255), (120, 130, 136, 255))[int(random.integers(0, 3))], (70, 66, 60, 255), 0.004)
        elif kind < 0.86:
            c.polygon(turned(x, y, t, [(-0.045, -0.024), (0.045, -0.024), (0.05, 0.02), (-0.04, 0.026)]), (150, 156, 158, 255))
            c.polygon(turned(x, y, t, [(-0.02, -0.024), (0.028, -0.024), (0.03, 0.021), (-0.018, 0.024)]), (64, 116, 138, 255))
        else:
            c.line(turned(x, y, t, [(-0.06, 0), (0.02, 0), (0.05, 0.025)]), 0.01, (222, 108, 84, 255))
    return c.result()


def splits(random):
    """Long crack that goes down a wall and branches."""
    c = Canvas(1, 4)
    x, y, way = random.uniform(0.4, 0.6), 0.05, []
    while y < 3.95:
        way.append((x, y))
        x, y = float(np.clip(x + random.uniform(-0.13, 0.13), 0.22, 0.78)), y + random.uniform(0.07, 0.2)
    for (a, b), (p, q) in zip(way, way[1:]):
        wide = 0.012 + 0.028 * math.sin(math.pi * b / 4) ** 2 * random.uniform(0.5, 1.2)
        c.line([(a + 0.02, b), (p + 0.02, q)], wide, (214, 206, 194, 150))
        c.line([(a, b), (p, q)], wide, (26, 23, 21, 245))
    for x, y in way[2:-2:3]:
        side, points = random.choice((-1, 1)), [(x, y)]
        for _ in range(int(random.integers(2, 5))):
            x, y = x + side * random.uniform(0.03, 0.09), y + random.uniform(-0.03, 0.12)
            points.append((x, y))
        c.line(points, 0.009, (30, 27, 24, 215))
    return c.result()


def gravel(random):
    """Crumbs of plaster and stone, most of them on one side."""
    c = Canvas(2, 2)
    for _ in range(330):
        x, y = random.normal(0.5, 0.17), random.normal(0.5, 0.17)
        size = random.uniform(0.004, 0.012) if random.random() < 0.8 else random.uniform(0.012, 0.028)
        t = random.uniform(0, 6.28)
        points = [(x + math.cos(t + k * 1.25) * size * random.uniform(0.6, 1.1), y + math.sin(t + k * 1.25) * size * random.uniform(0.6, 1.1)) for k in range(5)]
        tone = int(random.integers(150, 232))
        c.polygon([(a + size * 0.4, b + size * 0.5) for a, b in points], (26, 24, 20, 130))
        c.polygon(points, (tone, int(tone * 0.97), int(tone * 0.92), 255))
    return c.result()


def roots(random):
    """Dry twigs and needles that the wind has gathered in a line."""
    c = Canvas(4, 1)
    for _ in range(210):
        x, y = random.uniform(0.15, 3.85), 0.62 + random.normal(0, 0.13)
        t, long = random.normal(0, 0.8), random.uniform(0.03, 0.14)
        tone = random.uniform(0.6, 1.1)
        c.line([(x, y), (x + math.cos(t) * long, y + math.sin(t) * long)], random.uniform(0.008, 0.02), (int(146 * tone), int(112 * tone), int(70 * tone), 255))
    return c.result()


def natural(sheet):
    """Growth, lime, soot and rust come from noise."""
    y, x = np.mgrid[0:SIZE, 0:SIZE] / CELL
    soft, rough, crumbs = noise(961, 1.6, 2), noise(962, 0.9, 8), noise(963, 0.45, 30)
    tall = noise(964, 0.9, 6, 400, (1, 14))

    def local(name):
        cell = sheet.cells[name]
        return (crop(x, cell) - cell[0]) / cell[2], (crop(y, cell) - cell[1]) / cell[3], crop(soft, cell), crop(rough, cell), crop(crumbs, cell), crop(tall, cell)

    def flat(value, alpha):
        value = np.asarray(value, dtype=float)
        value = np.broadcast_to(value / 255, (*alpha.shape, 3)) if value.ndim == 1 else value / 255
        return np.dstack([value, np.clip(alpha, 0, 1)])

    # A green line where the water ends, threads below it
    u, v, s, r, c, t = local("algae")
    shape = smoothstep(0.02, 0.2, v) * smoothstep(0, 0.35, 0.55 + 0.4 * t + 0.3 * s - v * 1.05) * (0.75 + 0.3 * r)
    sheet.put("algae", flat(np.dstack([70 + 22 * c + 20 * r, 92 + 24 * c + 16 * r, 44 + 12 * c]), shape * 0.92), rough=0.9)
    u, v, s, r, c, t = local("lime")
    shape = smoothstep(0, 0.12, v) * smoothstep(-0.05, 0.3, 0.42 + 0.6 * t + 0.25 * r - v) * (0.7 + 0.35 * c)
    sheet.put("lime", flat(np.dstack([232 + 10 * c, 232 + 8 * c, 222 + 8 * c]), shape * 0.85), rough=0.9)
    u, v, s, r, c, t = local("soot")
    far = np.hypot(u - 0.5, v - 0.5) * 2 + 0.35 * s + 0.12 * r
    sheet.put("soot", flat((22, 20, 18), (1 - smoothstep(0.1, 0.86, far)) * 0.85 * (1 - smoothstep(0.86, 0.98, np.maximum(np.abs(u - 0.5), np.abs(v - 0.5)) * 2))), rough=0.95)
    # Paint that comes off in many small flakes. Below it is lighter or darker, as the map wants it.
    u, v, s, r, c, t = local("flakes")
    inside = 1 - smoothstep(0.45, 0.95, np.hypot(u - 0.5, v - 0.5) * 2 + 0.3 * s)
    shape = smoothstep(0.1, 0.16, r + 0.5 * s + 0.12 * c - 0.62 + 0.85 * inside) * smoothstep(0, 0.1, inside)
    light = np.clip(np.roll(shape, 2, 0) - np.roll(shape, -2, 0), -1, 1)
    tone = 206 + 14 * r + 10 * c - 60 * light
    sheet.put("flakes", flat(np.dstack([tone, tone * 0.98, tone * 0.94]), shape), rough=0.95)
    for name, value, most in (("rust_run", (128, 66, 30), 0.9), ("wet_run", (30, 30, 27), 0.55)):
        u, v, s, r, c, t = local(name)
        shape = smoothstep(v * 1.05 - 0.12, v * 1.05 + 0.3, 0.55 + 0.5 * t) * smoothstep(0, 0.3, u) * smoothstep(0, 0.3, 1 - u) * (1 - v) ** 0.35 * smoothstep(0, 0.04, v)
        sheet.put(name, flat(np.array(value) * (1 + 0.16 * r[..., None]), shape * most), rough=0.9)
    # Loose sand that has been blown over an edge, thicker below
    u, v, s, r, c, t = local("sand_run")
    shape = smoothstep(0.35, 0.8, v + 0.3 * s + 0.12 * r + 0.06 * c) * smoothstep(0, 0.12, u) * smoothstep(0, 0.12, 1 - u) * (1 - smoothstep(0.9, 1, v))
    tone = 226 + 12 * r + 12 * c
    sheet.put("sand_run", flat(np.dstack([tone, tone * 0.99, tone * 0.96]), shape), rough=0.97)


def sheet():
    """Color of all pictures. They are all dull, so there is no second picture for their roughness."""
    random, result = np.random.default_rng(971), Sheet(SCARS, 972)
    natural(result)
    result.put("wire", mesh_picture(13, 0.0066, (176, 180, 178, 255), (84, 86, 84, 255)))
    result.put("net", mesh_picture(9, 0.012, (226, 226, 218, 255), (120, 118, 108, 255), 0.013))
    result.put("shatter", shatter(random))
    result.put("lost_tiles", lost_tiles(random))
    result.put("rubbish", rubbish(random))
    for name, places in (("bullet", [(0.5, 0.5, 0.19)]), ("chip", [(0.36, 0.4, 0.13), (0.68, 0.64, 0.1)])):
        canvas = Canvas(1, 1)
        for x, y, size in places:
            hole(canvas, x, y, size, random)
        result.put(name, canvas.result())
    canvas = Canvas(2, 1)
    for i in range(6):
        hole(canvas, 0.2 + i * 0.32 + random.uniform(-0.05, 0.05), 0.72 - 0.09 * i + random.uniform(-0.07, 0.07), random.uniform(0.075, 0.11), random)
    result.put("burst", canvas.result())
    result.put("split_1", splits(random))
    result.put("split_2", splits(random))
    result.put("gravel", gravel(random))
    result.put("roots", roots(random))
    # A palette is enough for these few colors and makes the file much smaller.
    return result.pictures()[0].quantize(256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)


def use(plan):
    """Gives a map this sheet: pictures of "scars" on faces and on the ground from now on."""
    kit.SHEETS["scars"] = SCARS
    kit.LAYERS.update({"gravel": 0.006, "rubbish": 0.007, "roots": 0.006, "sand_run": 0.004, "lost_tiles": 0.004, "soot": 0.003})
    plan.pictures.append((sheet(), "png"))
    plan.materials["scars"] = {"pbrMetallicRoughness": {"baseColorTexture": {"index": 6 + len(plan.pictures)}, "metallicFactor": 0, "roughnessFactor": 0.92}, "alphaMode": "BLEND", "doubleSided": True}


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    sheet().save(os.path.join(sys.argv[1], "scars.png"), optimize=True)
