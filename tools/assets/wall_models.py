"""Builds what hangs on walls and makes them look used: radiators, pipes, cables, fuse boxes, switches, notice boards, dishes, plates.

Usage: python -I wall_models.py <folder with the unpacked models of Poly Haven> <folder mods/base>

All of it is one file, assets/rooms/fittings.glb, with one material for all parts. fittings.py hangs them up on the maps.
The wall is the plane z = 0, the front looks towards -Z, x = 0 is the middle. Parts that reach the ground start at y = 0 there, all
others at their lower edge. Units are metres, coordinates are (right, up, back) as in the game.
"""
import math
import os
import sys
import tempfile

import bpy  # isort: skip
import bmesh
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import room_models as kit  # noqa: E402
from room_models import Shape, metal, noise, normal_of, plain, sheet_material, stone, tube, wood  # noqa: E402

HEIGHTS = (2.4, 2.8, 3.4, 4.4, 5.4)
rng = np.random.default_rng(31)


# ---------- Surfaces ----------

def painted(tint, chips=0.03, rust=(96, 56, 34), rough=0.45, dirt=0.16):
    """Sheet steel with paint that is dull, dirty and has come off in places. Below it is rust."""
    def make(size):
        wide = noise((size, size), 90, 1.0) + noise((size, size), 34, 0.6)
        fine = noise((size, size), 12, 0.7) + noise((size, size), 5, 0.35)
        limit = np.quantile(wide + fine, 1 - chips) if chips else 9e9
        bare = np.clip((wide + fine - limit) * 6, 0, 1)
        rim = np.clip((wide + fine - limit) * 6 + 1.6, 0, 1) - bare
        color = np.array(tint, float) * (1 - dirt * np.clip(wide * 0.45 + 0.35, 0, 1) + noise((size, size), 3, 0.012))[..., None]
        color = color * (1 - 0.18 * rim)[..., None]
        color = color * (1 - bare)[..., None] + np.array(rust) * (0.8 + 0.35 * fine)[..., None] * bare[..., None]
        height = noise((size, size), 7, 0.10) - bare * 0.9
        return color, height, np.clip(rough + 0.1 * wide + 0.4 * bare, 0.2, 1), 0
    return make


def rusty(size):
    wide, fine = noise((size, size), 60, 1), noise((size, size), 9, 1) + noise((size, size), 4, 0.6)
    share = np.clip(0.5 + 0.35 * wide + 0.25 * fine, 0, 1)[..., None]
    color = np.array((74, 46, 34)) * (1 - share) + np.array((142, 84, 48)) * share
    return color * (1 + 0.1 * fine)[..., None], fine * 0.9, 0.9, 0


def copper(size):
    wide, fine = noise((size, size), 50, 1), noise((size, size), 10, 1)
    share = np.clip(wide * 0.8 + fine * 0.5 - 0.55, 0, 0.75)[..., None]
    color = np.array((132, 82, 58)) * (1 + 0.12 * wide)[..., None] * (1 - share) + np.array((104, 142, 126)) * share
    return color, fine * 0.5, 0.5 + 0.35 * share[..., 0], 0.55


def zinc(size):
    """Hot dip galvanized: crystals of different brightness."""
    spots = rng.uniform(0, size, (260, 2))
    y, x = np.mgrid[0:size, 0:size]
    near = np.full((size, size), 1e9)
    which = np.zeros((size, size), int)
    for i, (a, b) in enumerate(spots):
        far = (x - a) ** 2 + (y - b) ** 2
        which = np.where(far < near, i, which)
        near = np.minimum(far, near)
    tone = rng.uniform(0.86, 1.08, len(spots))[which] * (1 + noise((size, size), 60, 0.07))
    return np.array((158, 162, 164)) * tone[..., None], noise((size, size), 20, 0.2), 0.48 + 0.1 * (tone - 1), 0.75


def cork(size):
    grains = noise((size, size), 6, 0.6) + noise((size, size), 3, 0.5)
    return np.array((166, 122, 76)) * (0.94 + 0.13 * grains)[..., None], grains * 1.2, 0.95, 0


def drawn(draw, back, rough=0.6, relief=0.0):
    """A cell with a picture. draw gets a canvas of 4 x 4 cells for smooth edges and works in units from 0 to 1."""
    def make(size):
        canvas = Image.new("RGB", (size * 2, size * 2), back)
        pen = ImageDraw.Draw(canvas)
        draw(pen, size * 2)
        color = np.asarray(canvas.resize((size, size), Image.LANCZOS), float)
        color = color * (1 - 0.1 * np.clip(noise((size, size), 40, 0.8) + 0.4, 0, 1))[..., None]
        height = np.asarray(canvas.convert("L").filter(ImageFilter.GaussianBlur(2)).resize((size, size)), float) / 255 * relief
        return color, height, rough, 0
    return make


def papers(pen, s):
    """Six sheets, three beside each other in two rows: lists, a plan and a drawing. No sheet has a readable word."""
    dice = np.random.default_rng(3)
    for number in range(6):
        x0, y0 = (number % 3) / 3 * s, (number // 3) / 2 * s
        w, h = s / 3, s / 2
        pen.rectangle((x0, y0, x0 + w, y0 + h), fill=((238, 234, 222), (232, 226, 200), (240, 240, 236), (222, 230, 236), (240, 232, 214), (236, 236, 230))[number])
        ink = (52, 54, 62)
        if number in (0, 4):
            pen.rectangle((x0 + w * 0.12, y0 + h * 0.08, x0 + w * 0.7, y0 + h * 0.115), fill=ink)
            for i in range(17):
                y = y0 + h * (0.18 + i * 0.043)
                x = x0 + w * 0.12
                while x < x0 + w * (0.88 if i % 6 != 5 else 0.45):
                    long = w * dice.uniform(0.04, 0.13)
                    pen.rectangle((x, y, min(x + long, x0 + w * 0.9), y + h * 0.012), fill=(92, 94, 100))
                    x += long + w * 0.025
        elif number in (1, 3):
            pen.rectangle((x0 + w * 0.1, y0 + h * 0.06, x0 + w * 0.9, y0 + h * 0.12), fill=(148, 48, 40) if number == 1 else (44, 84, 128))
            for i in range(12):
                y = y0 + h * (0.16 + i * 0.066)
                pen.line((x0 + w * 0.1, y, x0 + w * 0.9, y), fill=ink, width=2)
                for k in range(5):
                    if i < 11 and dice.random() < 0.6:
                        pen.rectangle((x0 + w * (0.13 + k * 0.16), y + h * 0.022, x0 + w * (0.13 + k * 0.16 + dice.uniform(0.04, 0.1)), y + h * 0.036), fill=(110, 112, 118))
            for k in range(6):
                pen.line((x0 + w * (0.1 + k * 0.16), y0 + h * 0.16, x0 + w * (0.1 + k * 0.16), y0 + h * 0.886), fill=ink, width=2)
        elif number == 2:
            # Plan of a building with escape routes
            pen.rectangle((x0 + w * 0.1, y0 + h * 0.15, x0 + w * 0.9, y0 + h * 0.8), outline=ink, width=7)
            for a, b, c, d in ((0.4, 0.15, 0.4, 0.45), (0.1, 0.45, 0.32, 0.45), (0.48, 0.45, 0.9, 0.45), (0.62, 0.45, 0.62, 0.8), (0.1, 0.62, 0.5, 0.62)):
                pen.line((x0 + w * a, y0 + h * b, x0 + w * c, y0 + h * d), fill=ink, width=5)
            pen.line((x0 + w * 0.2, y0 + h * 0.53, x0 + w * 0.55, y0 + h * 0.53, x0 + w * 0.55, y0 + h * 0.8), fill=(36, 132, 74), width=9)
            pen.rectangle((x0 + w * 0.1, y0 + h * 0.86, x0 + w * 0.5, y0 + h * 0.93), fill=(36, 132, 74))
        else:
            # Hand drawing of a gear
            cx, cy = x0 + w * 0.5, y0 + h * 0.42
            for r, line in ((0.3, 3), (0.24, 2), (0.09, 3)):
                pen.ellipse((cx - w * r, cy - w * r, cx + w * r, cy + w * r), outline=(70, 82, 120), width=line)
            for i in range(16):
                a = i * math.pi / 8
                pen.line((cx + math.cos(a) * w * 0.3, cy + math.sin(a) * w * 0.3, cx + math.cos(a) * w * 0.35, cy + math.sin(a) * w * 0.35), fill=(70, 82, 120), width=6)
            for i in range(5):
                pen.rectangle((x0 + w * 0.12, y0 + h * (0.72 + i * 0.04), x0 + w * dice.uniform(0.5, 0.88), y0 + h * (0.728 + i * 0.04)), fill=(92, 94, 100))
        pen.rectangle((x0, y0, x0 + w - 1, y0 + h - 1), outline=(206, 200, 184), width=3)


def signs(pen, s):
    """Three by three: gauge, warning of voltage, helmet, no smoking, first aid, extinguisher, dark glass, meter, screw."""
    h = s / 3

    def cell(c, r, color):
        pen.rectangle((c * h, r * h, (c + 1) * h, (r + 1) * h), fill=color)
        return (c + 0.5) * h, (r + 0.5) * h

    x, y = cell(0, 0, (236, 234, 226))
    for i in range(-5, 6):
        a = i * 0.46 - math.pi / 2
        pen.line((x + math.cos(a) * h * 0.33, y + math.sin(a) * h * 0.33, x + math.cos(a) * h * 0.43, y + math.sin(a) * h * 0.43), fill=(30, 30, 32), width=6 if i % 5 == 0 else 3)
    pen.arc((x - h * 0.45, y - h * 0.45, x + h * 0.45, y + h * 0.45), -20, 42, fill=(186, 40, 32), width=9)
    pen.line((x + h * 0.1, y + h * 0.12, x - h * 0.24, y - h * 0.26), fill=(20, 20, 22), width=8)
    pen.ellipse((x - h * 0.05, y - h * 0.05, x + h * 0.05, y + h * 0.05), fill=(20, 20, 22))
    x, y = cell(1, 0, (232, 184, 32))
    pen.polygon([(x, y - h * 0.4), (x + h * 0.44, y + h * 0.36), (x - h * 0.44, y + h * 0.36)], fill=(24, 24, 24))
    pen.polygon([(x, y - h * 0.31), (x + h * 0.365, y + h * 0.315), (x - h * 0.365, y + h * 0.315)], fill=(236, 190, 34))
    pen.polygon([(x + h * 0.05, y - h * 0.17), (x - h * 0.09, y + h * 0.08), (x - h * 0.01, y + h * 0.07), (x - h * 0.05, y + h * 0.27), (x + h * 0.1, y + h * 0.0), (x + h * 0.01, y + h * 0.01)], fill=(24, 24, 24))
    x, y = cell(2, 0, (236, 236, 232))
    pen.ellipse((x - h * 0.44, y - h * 0.44, x + h * 0.44, y + h * 0.44), fill=(28, 84, 156))
    pen.ellipse((x - h * 0.15, y - h * 0.16, x + h * 0.15, y + h * 0.26), fill=(240, 240, 238))
    pen.pieslice((x - h * 0.24, y - h * 0.3, x + h * 0.24, y + h * 0.18), 180, 360, fill=(240, 240, 238))
    pen.rectangle((x - h * 0.3, y - h * 0.07, x + h * 0.3, y - h * 0.02), fill=(28, 84, 156))
    pen.rectangle((x - h * 0.29, y - h * 0.09, x + h * 0.29, y - h * 0.045), fill=(240, 240, 238))
    x, y = cell(0, 1, (238, 238, 234))
    pen.rectangle((x - h * 0.27, y - h * 0.03, x + h * 0.14, y + h * 0.05), fill=(24, 24, 24))
    pen.rectangle((x + h * 0.17, y - h * 0.03, x + h * 0.27, y + h * 0.05), fill=(24, 24, 24))
    pen.line((x - h * 0.3, y - h * 0.3, x + h * 0.3, y + h * 0.3), fill=(186, 32, 28), width=int(h * 0.085))
    pen.ellipse((x - h * 0.44, y - h * 0.44, x + h * 0.44, y + h * 0.44), outline=(186, 32, 28), width=int(h * 0.09))
    x, y = cell(1, 1, (28, 122, 70))
    pen.rectangle((x - h * 0.09, y - h * 0.3, x + h * 0.09, y + h * 0.3), fill=(240, 240, 238))
    pen.rectangle((x - h * 0.3, y - h * 0.09, x + h * 0.3, y + h * 0.09), fill=(240, 240, 238))
    x, y = cell(2, 1, (178, 34, 28))
    pen.rounded_rectangle((x - h * 0.13, y - h * 0.18, x + h * 0.11, y + h * 0.34), h * 0.06, fill=(240, 240, 238))
    pen.rectangle((x - h * 0.06, y - h * 0.3, x + h * 0.04, y - h * 0.18), fill=(240, 240, 238))
    pen.line((x, y - h * 0.27, x + h * 0.24, y - h * 0.2, x + h * 0.27, y + h * 0.1), fill=(240, 240, 238), width=int(h * 0.045))
    cell(0, 2, (34, 40, 44))
    x, y = cell(1, 2, (206, 206, 200))
    pen.rectangle((x - h * 0.36, y - h * 0.22, x + h * 0.36, y + h * 0.02), fill=(26, 26, 28))
    for i in range(6):
        left = x - h * 0.33 + i * h * 0.113
        pen.rectangle((left, y - h * 0.18, left + h * 0.09, y - h * 0.02), fill=(232, 232, 226) if i < 5 else (196, 60, 48))
        pen.rectangle((left + h * 0.035, y - h * 0.15, left + h * 0.055, y - h * 0.05), fill=(26, 26, 28))
    pen.rectangle((x - h * 0.3, y + h * 0.14, x + h * 0.3, y + h * 0.18), fill=(80, 80, 84))
    pen.rectangle((x - h * 0.05, y + h * 0.13, x + h * 0.02, y + h * 0.19), fill=(176, 40, 32))
    x, y = cell(2, 2, (128, 130, 132))
    pen.ellipse((x - h * 0.3, y - h * 0.3, x + h * 0.3, y + h * 0.3), fill=(168, 170, 172), outline=(70, 72, 74), width=6)
    pen.line((x - h * 0.2, y - h * 0.12, x + h * 0.2, y + h * 0.12), fill=(48, 50, 52), width=12)


def glazed(pen, s):
    """Four painted plates."""
    for number, (one, two) in enumerate((((32, 70, 134), (208, 150, 52)), ((44, 116, 104), (168, 64, 42)), ((176, 88, 40), (40, 72, 126)), ((36, 66, 120), (36, 66, 120)))):
        x, y, r = (number % 2 + 0.5) * s / 2, (number // 2 + 0.5) * s / 2, s / 4
        pen.rectangle((x - r, y - r, x + r, y + r), fill=(232, 226, 208))
        for far, line in ((0.94, 10), (0.66, 5), (0.6, 3)):
            pen.ellipse((x - r * far, y - r * far, x + r * far, y + r * far), outline=one, width=line)
        for i in range(12):
            a = i * math.pi / 6
            px, py = x + math.cos(a) * r * 0.8, y + math.sin(a) * r * 0.8
            q = r * 0.1
            pen.polygon([(px + math.cos(a + k * math.pi / 2) * q * (1 if k % 2 else 0.55), py + math.sin(a + k * math.pi / 2) * q * (1 if k % 2 else 0.55)) for k in range(4)], fill=two if i % 2 else one)
        for i in range(8):
            a = i * math.pi / 4
            pen.polygon([(x, y), (x + math.cos(a - 0.22) * r * 0.3, y + math.sin(a - 0.22) * r * 0.3), (x + math.cos(a) * r * 0.5, y + math.sin(a) * r * 0.5), (x + math.cos(a + 0.22) * r * 0.3, y + math.sin(a + 0.22) * r * 0.3)], fill=one if i % 2 else two)
        pen.ellipse((x - r * 0.1, y - r * 0.1, x + r * 0.1, y + r * 0.1), fill=two)


def food(size):
    """Garlic, dried peppers, straw and leaves, one in every quarter."""
    half = size // 2
    color, height = np.zeros((size, size, 3)), np.zeros((size, size))
    y, x = np.mgrid[0:half, 0:half]
    for number, tint in enumerate(((226, 214, 196), (134, 26, 18), (176, 140, 82), (84, 98, 48))):
        r, c = number // 2 * half, number % 2 * half
        grain = np.sin(x * (0.35, 0.12, 0.9, 0.25)[number] + noise((half, half), 20, 1.0)) * 0.5
        tone = 1 + grain * (0.08, 0.12, 0.3, 0.12)[number] + noise((half, half), 14, 0.12)
        color[r:r + half, c:c + half] = np.array(tint) * tone[..., None]
        if number == 0:
            color[r:r + half, c:c + half] *= 1 - np.clip(grain, 0, 1)[..., None] * np.array((0.08, 0.2, 0.14))
        height[r:r + half, c:c + half] = grain * 0.6
    return color, height, np.where((np.mgrid[0:size, 0:size][1] >= half) & (np.mgrid[0:size, 0:size][0] < half), 0.35, 0.75), 0


CELLS = {
    "cream": painted((214, 206, 184), 0.006), "grey": painted((146, 150, 150), 0.008), "zinc": zinc, "iron": metal((58, 57, 56), 0.6),
    "copper": copper, "red": painted((158, 34, 28), 0.02), "rust": rusty, "plastic": plain((222, 218, 206), 0.4),
    "stone": stone((132, 122, 104), 0.85), "paper": drawn(papers, (240, 240, 236), 0.85), "cork": cork, "wood": wood("wooden_crate_01", "wooden_crate_01", (0.30, 0.335, 0.57, 0.62), (0.9, 0.88, 0.82)),
    "glazed": drawn(glazed, (232, 226, 208), 0.22, 0.5), "brass": metal((176, 138, 74), 0.38), "signs": drawn(signs, (200, 200, 196), 0.45), "food": food,
}


# ---------- Shapes ----------

def picture(shape, cell, middle, wide, high, z, part, parts, turn=0.0):
    """Flat picture that looks to the front. part: (column, row) of a cell that is divided into parts = (columns, rows)."""
    c, s = math.cos(turn), math.sin(turn)
    corners = [(-wide / 2, -high / 2), (-wide / 2, high / 2), (wide / 2, high / 2), (wide / 2, -high / 2)]
    points = [(middle[0] + x * c - y * s, middle[1] + x * s + y * c, z) for x, y in corners]
    # Seen from the front the right side is on the left.
    spots = [(1, 1), (1, 0), (0, 0), (0, 1)]
    shape.face(points, [shape.uv(cell, (part[0] + 0.02 + u * 0.96) / parts[0], (part[1] + 0.02 + v * 0.96) / parts[1]) for u, v in spots])


def disc(shape, cell, middle, radius, z, part, parts, dish=0.0, sides=20):
    """Round picture that looks to the front, with the rim further to the front by dish."""
    angle = np.linspace(0, 2 * math.pi, sides + 1)
    rows = (0.001, 0.55, 0.72, 1.0)
    points, uvs = np.empty((4, sides + 1, 3)), np.empty((4, sides + 1, 2))
    for r, share in enumerate(rows):
        points[r] = np.stack([middle[0] + np.cos(angle) * radius * share, middle[1] + np.sin(angle) * radius * share, np.full(sides + 1, z - dish * (0, 0, 0.45, 1)[r])], 1)
        for k, a in enumerate(angle):
            uvs[r, k] = shape.uv(cell, (part[0] + 0.5 - math.cos(a) * share * 0.47) / parts[0], (part[1] + 0.5 - math.sin(a) * share * 0.47) / parts[1])
    shape.grid(points, uvs)


def bend(points, radius=0.05, steps=4):
    """A way with round corners."""
    points = [np.array(p, float) for p in points]
    result = [points[0]]
    for before, corner, after in zip(points, points[1:], points[2:]):
        a, b = before - corner, after - corner
        r = min(radius, np.linalg.norm(a) * 0.45, np.linalg.norm(b) * 0.45)
        a, b = corner + a / np.linalg.norm(a) * r, corner + b / np.linalg.norm(b) * r
        for t in np.linspace(0, 1, steps):
            result.append((1 - t) ** 2 * a + 2 * t * (1 - t) * corner + t * t * b)
    return np.array(result + [points[-1]])


def pipe(shape, points, radius, cell, sides=9, corner=None):
    """A pipe with round bends. Straight parts have no more corners than they need."""
    way = bend(points, corner or radius * 3)
    # tube() turns its ring with the direction, which twists a pipe that runs into the wall. Here the ring is carried along.
    rows = len(way)
    ahead = np.gradient(way, axis=0)
    ahead[0], ahead[-1] = way[1] - way[0], way[-1] - way[-2]
    ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
    side = np.cross(ahead[0], (0.31, 0.2, 0.93))
    along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))])
    points_, uvs = np.empty((rows, sides + 1, 3)), np.empty((rows, sides + 1, 2))
    for r in range(rows):
        side = side - ahead[r] * np.dot(side, ahead[r])
        side /= np.linalg.norm(side)
        up = np.cross(side, ahead[r])
        for c in range(sides + 1):
            a = 2 * math.pi * c / sides
            points_[r, c] = way[r] + (side * math.cos(a) + up * math.sin(a)) * radius
            uvs[r, c] = shape.uv(cell, along[r] / 0.4, c / sides * 2)
    shape.grid(points_, uvs)


def clamp(shape, x, y, radius, away, upright=True):
    """Clip that holds a pipe at a distance from the wall."""
    if upright:
        shape.lathe((x, y - 0.012, -away), [(0, radius), (0, radius + 0.005), (0.024, radius + 0.005), (0.024, radius)], "zinc", 9)
    else:
        shape.lathe((x - 0.012, y, -away), [(0, radius), (0, radius + 0.005), (0.024, radius + 0.005), (0.024, radius)], "zinc", 9, axis=0)
    if away - radius > 0.012:
        shape.box((x - 0.008, y - 0.008, -away + radius), (x + 0.008, y + 0.008, 0), "zinc", bevel=0)
    shape.box((x - 0.022, y - 0.022, -0.004), (x + 0.022, y + 0.022, 0), "zinc", bevel=0)


def valve(shape, x, y, away, cell="red"):
    """Hand wheel that looks to the front."""
    shape.lathe((x, y - 0.045, -away), [(0, 0.024), (0.006, 0.034), (0.02, 0.034), (0.035, 0.03), (0.055, 0.03), (0.07, 0.034), (0.084, 0.034), (0.09, 0.024)], "brass", 10)
    shape.lathe((x, y, -away - 0.1), [(0, 0.006), (0.012, 0.008), (0.05, 0.012), (0.08, 0.018)], "brass", 8, axis=2)
    ring = np.linspace(0, 2 * math.pi, 15)
    tube(shape, np.array([(x + math.cos(a) * 0.045, y + math.sin(a) * 0.045, -away - 0.095) for a in ring]), 0.0065, cell, 6)
    for a in (0.5, 0.5 + 2 * math.pi / 3, 0.5 + 4 * math.pi / 3):
        tube(shape, np.array([(x, y, -away - 0.095), (x + math.cos(a) * 0.045, y + math.sin(a) * 0.045, -away - 0.095)]), 0.005, cell, 4)


def gauge(shape, x, y, away):
    shape.lathe((x, y, -away - 0.075), [(0.0, 0.040), (-0.004, 0.045), (0.002, 0.048), (0.03, 0.048), (0.032, 0.001)], "brass", 16, axis=2)
    disc(shape, "signs", (x, y), 0.041, -away - 0.073, (0, 0), (3, 3), sides=16)
    shape.lathe((x, y - 0.0, -away - 0.045), [(0, 0.011), (0.05, 0.011)], "brass", 6, axis=2)


# ---------- Things ----------

def radiator(shape, count, high=0.58):
    """Cast iron: every member has two columns, which meet at the top and at the bottom."""
    step, foot = 0.06, 0.12
    wide = count * step
    for i in range(count):
        x = -wide / 2 + (i + 0.5) * step
        front, back = -0.175, -0.065
        loop = bend([(x, foot + 0.05, front), (x, foot + high - 0.04, front), (x, foot + high, (front + back) / 2), (x, foot + high - 0.04, back), (x, foot + 0.05, back), (x, foot, (front + back) / 2), (x, foot + 0.05, front)], 0.045, 3)
        tube(shape, loop, 0.0235, "cream", 7)
        shape.box((x - 0.012, foot + 0.05, back), (x + 0.012, foot + high - 0.05, front), "cream", bevel=0)
        for y in (foot + 0.06, foot + high - 0.06):
            shape.lathe((x - step / 2, y, (front + back) / 2), [(0, 0.028), (step, 0.028)], "cream", 8, axis=0)
    left, right = -wide / 2, wide / 2
    for x in (left + step * 0.5, right - step * 0.5):
        shape.box((x - 0.018, 0, -0.14), (x + 0.018, foot + 0.03, -0.1), "cream", bevel=0.004)
    # Valve at the top with a grip, both pipes go into the ground
    top, low = foot + high - 0.06, foot + 0.06
    pipe(shape, [(right, top, -0.12), (right + 0.09, top, -0.12), (right + 0.09, 0, -0.12)], 0.0125, "cream", 8)
    pipe(shape, [(right, low, -0.12), (right + 0.045, low, -0.12), (right + 0.045, 0, -0.12)], 0.0125, "cream", 8)
    shape.lathe((right + 0.03, top, -0.12), [(0, 0.019), (0.03, 0.019)], "brass", 8, axis=0)
    shape.lathe((right + 0.045, top, -0.215), [(0, 0.012), (0.004, 0.021), (0.05, 0.023), (0.06, 0.013), (0.095, 0.012)], "plastic", 12, axis=2)
    for x in (right + 0.045, right + 0.09):
        shape.lathe((x, 0, -0.12), [(0, 0.03), (0.006, 0.028), (0.012, 0.014)], "plastic", 10)


def flat_radiator(shape, wide):
    """Steel plate with grooves, as built in since the seventies."""
    low, high = 0.13, 0.67
    count = round(wide / 0.05)
    x = np.linspace(-wide / 2, wide / 2, count * 4 + 1)
    out = 0.006 * np.array([(0, 1, 1, 0)[i % 4] for i in range(len(x))])
    rows = [(low, 0.0), (low + 0.018, 0.4), (low + 0.045, 1.0), (high - 0.045, 1.0), (high - 0.018, 0.4), (high, 0.0)]
    points, uvs = np.empty((len(rows), len(x), 3)), np.empty((len(rows), len(x), 2))
    for r, (y, share) in enumerate(rows):
        points[r] = np.stack([x, np.full(len(x), y), -0.108 - out * share - (0 if r in (0, 5) else 0.004)], 1)
        for c in range(len(x)):
            uvs[r, c] = shape.uv("cream", x[c] / 0.7, y / 0.7)
    shape.grid(points[:, ::-1], uvs[:, ::-1])
    for side in (-1, 1):
        shape.box((side * wide / 2 - 0.004, low, -0.112), (side * wide / 2 + 0.004, high, -0.035), "cream", bevel=0.002)
        shape.box((side * wide * 0.32 - 0.02, low + 0.05, -0.04), (side * wide * 0.32 + 0.02, high - 0.05, 0), "zinc", bevel=0)
    # Grille at the top
    shape.box((-wide / 2, high - 0.012, -0.108), (wide / 2, high - 0.008, -0.036), "iron", bevel=0)
    for i in range(round(wide / 0.022)):
        a = -wide / 2 + (i + 0.5) * wide / round(wide / 0.022)
        shape.box((a - 0.004, high - 0.007, -0.108), (a + 0.004, high, -0.036), "cream", bevel=0)
    for z in (-0.108, -0.04):
        shape.box((-wide / 2, high - 0.008, z - 0.003), (wide / 2, high + 0.001, z + 0.003), "cream", bevel=0)
    right = wide / 2
    pipe(shape, [(right, high - 0.05, -0.075), (right + 0.05, high - 0.05, -0.075), (right + 0.05, 0, -0.075)], 0.009, "copper", 7)
    pipe(shape, [(right, low + 0.05, -0.075), (right + 0.025, low + 0.05, -0.075), (right + 0.025, 0, -0.075)], 0.009, "copper", 7)
    shape.lathe((right + 0.05, high - 0.05, -0.175), [(0, 0.014), (0.004, 0.022), (0.05, 0.024), (0.056, 0.015), (0.1, 0.012)], "plastic", 12, axis=2)


def upright_pipes(shape, high, cells, fittings=True):
    """Pipes from the ground to the ceiling with clamps, a valve and a gauge."""
    start = -0.075 * (len(cells) - 1)
    for i, (cell, radius) in enumerate(cells):
        x, away = start + i * 0.15, 0.035 + radius
        shape.lathe((x, 0, -away), [(0, radius), (high, radius)], cell, 10, meters=0.4)
        for y in np.arange(0.35, high - 0.1, 1.15):
            clamp(shape, x, y, radius, away)
        shape.lathe((x, 0, -away), [(0, radius + 0.03), (0.007, radius + 0.028), (0.012, radius)], "zinc", 12)
        if high > 3:
            shape.lathe((x, 2.02 + 0.2 * i, -away), [(0, radius), (0, radius + 0.022), (0.014, radius + 0.022), (0.016, radius + 0.022), (0.03, radius + 0.022), (0.03, radius)], cell, 10)
    if fittings:
        valve(shape, start, 1.18, 0.035 + cells[0][1], "red")
        gauge(shape, start, 1.5, 0.035 + cells[0][1])


def pipe_run(shape, long, cells):
    """Pipes below the ceiling. Both ends go through the wall."""
    for i, (cell, radius) in enumerate(cells):
        y, away, end = i * 0.12, 0.04 + radius, long / 2 - i * 0.12
        pipe(shape, [(-end, y, 0.01), (-end, y, -away), (end, y, -away), (end, y, 0.01)], radius, cell, 9, radius * 2.4)
        for x in np.arange(-long / 2 + 0.45, long / 2 - 0.3, 0.95):
            clamp(shape, x, y, radius, away, False)
        for x in (-end, end):
            shape.lathe((x, y, -0.008), [(0, radius), (0, radius + 0.026), (0.008, radius + 0.028)], "zinc", 11, axis=2)


def strip(shape, long, profile, cell):
    """Molding along a wall. profile: (height, distance from the wall) from one edge to the other. Every piece shows another part of the picture."""
    # The back reaches into walls that are not quite even.
    profile = [(y, z if z else -0.012) for y, z in profile]
    pieces = max(1, round(long))
    lengths = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(np.array(profile), axis=0).T))])
    for i in range(pieces):
        x0, x1 = -long / 2 + long * i / pieces, -long / 2 + long * (i + 1) / pieces
        at, side = rng.random(2)
        for k, ((y0, z0), (y1, z1)) in enumerate(zip(profile, profile[1:])):
            points = [(x0, y0, -z0), (x0, y1, -z1), (x1, y1, -z1), (x1, y0, -z0)]
            u0, u1, v0, v1 = at, at + (x1 - x0) / 1.1, side + lengths[k] / 0.8, side + lengths[k + 1] / 0.8
            shape.face(points, [shape.uv(cell, u, v) for u, v in ((u0, v0), (u0, v1), (u1, v1), (u1, v0))])
    for x, turn in ((-long / 2, 1), (long / 2, -1)):
        shape.face([(x, y, -z) for y, z in profile][::-turn], [shape.uv(cell, z / 0.8, y / 0.8) for y, z in profile])


# From the bottom to the top
SKIRTING = [(0, 0), (0, 0.016), (0.075, 0.016), (0.09, 0.011), (0.095, 0.006), (0.095, 0)]
STONE_SKIRTING = [(0, 0), (0, 0.022), (0.128, 0.022), (0.135, 0.016), (0.135, 0)]
CORNICE = [(-0.15, 0), (-0.15, 0.014), (-0.125, 0.018), (-0.118, 0.034), (-0.085, 0.042), (-0.055, 0.066), (-0.046, 0.09), (-0.012, 0.096), (0, 0.11), (0, 0)]
DUCT = [(0, 0), (0.002, 0.034), (0.006, 0.038), (0.054, 0.038), (0.058, 0.034), (0.06, 0)]


def switch(shape, high, double):
    """Light switch 1.1 m above the ground, a tube goes up to a junction box."""
    for i in range(2 if double else 1):
        y = 1.06 - i * 0.085
        shape.box((-0.04, y, -0.045), (0.04, y + 0.08, 0), "plastic", bevel=0.006)
        shape.box((-0.024, y + 0.014, -0.052), (0.024, y + 0.066, -0.044), "plastic", bevel=0.004, tilt=0.09)
    top = high - 0.28
    shape.lathe((0, 1.14, -0.016), [(0, 0.009), (top - 1.14, 0.009)], "plastic", 7)
    for y in np.arange(1.4, top - 0.1, 0.5):
        shape.box((-0.014, y, -0.027), (0.014, y + 0.02, 0), "plastic", bevel=0.003)
    shape.box((-0.045, top, -0.04), (0.045, top + 0.09, 0), "plastic", bevel=0.006)
    for x, y in ((-0.033, 0.012), (0.033, 0.078)):
        shape.lathe((x, top + y, -0.042), [(0, 0.001), (0, 0.005), (0.003, 0.005)], "iron", 6, axis=2)
    shape.lathe((0, top + 0.09, -0.016), [(0, 0.009), (high - top - 0.09, 0.009)], "plastic", 7)


def socket(shape):
    """Two sockets side by side."""
    shape.box((-0.075, 0, -0.04), (0.075, 0.08, 0), "plastic", bevel=0.006)
    for x in (-0.0365, 0.0365):
        shape.lathe((x, 0.04, -0.041), [(0.013, 0.001), (0.013, 0.02), (0, 0.022), (-0.001, 0.027), (0.001, 0.029)], "plastic", 14, axis=2)
        for k in (-1, 1):
            shape.lathe((x + k * 0.0095, 0.04, -0.0285), [(0, 0.001), (0, 0.003)], "iron", 6, axis=2)


def fuse_box(shape, high, wide=0.5, tall=0.72):
    """Cabinet of sheet steel with a door, at 1.05 m, with tubes that go up."""
    y = 1.05
    shape.box((-wide / 2, y, -0.17), (wide / 2, y + tall, 0), "grey", bevel=0.008)
    shape.box((-wide / 2 + 0.02, y + 0.02, -0.182), (wide / 2 - 0.02, y + tall - 0.02, -0.168), "grey", bevel=0.006)
    for k in (0.16, 0.84):
        shape.lathe((wide / 2 - 0.014, y + tall * k - 0.03, -0.178), [(0, 0.001), (0, 0.007), (0.06, 0.007), (0.06, 0.001)], "zinc", 7)
    shape.lathe((-wide / 2 + 0.055, y + tall / 2, -0.196), [(0, 0.001), (0, 0.012), (0.014, 0.014)], "iron", 10, axis=2)
    picture(shape, "signs", (0.0, y + tall * 0.74), 0.13, 0.13, -0.1835, (1, 0), (3, 3))
    picture(shape, "paper", (0.02, y + tall * 0.33), 0.11, 0.155, -0.1835, (1, 0), (3, 2), 0.02)
    for i in range(6):
        shape.box((-0.1 + 0.0 * i, y + 0.055 + i * 0.012, -0.1845), (0.1, y + 0.060 + i * 0.012, -0.182), "iron", bevel=0)
    for i, x in enumerate((-0.15, -0.09, 0.0, 0.12)):
        radius = (0.016, 0.0125, 0.02, 0.0125)[i]
        shape.lathe((x, y + tall, -0.05), [(0, radius + 0.008), (0.02, radius + 0.008), (0.022, radius)], "zinc", 9)
        shape.lathe((x, y + tall + 0.02, -0.05), [(0, radius), (high - y - tall - 0.02, radius)], ("zinc", "plastic", "zinc", "iron")[i], 8)
        for h in np.arange(y + tall + 0.3, high - 0.08, 0.7):
            clamp(shape, x, h, radius, 0.05)


def meter_box(shape):
    """Cabinet outside of a house at 0.9 m, with a counter behind a small window. Tubes come out of the ground."""
    y = 0.9
    shape.box((-0.2, y, -0.16), (0.2, y + 0.5, 0), "grey", bevel=0.008)
    shape.box((-0.185, y + 0.015, -0.171), (0.185, y + 0.485, -0.158), "grey", bevel=0.005)
    shape.box((-0.215, y + 0.498, -0.185), (0.215, y + 0.512, 0), "grey", bevel=0.004)
    shape.box((-0.095, y + 0.27, -0.177), (0.095, y + 0.42, -0.169), "zinc", bevel=0.003)
    picture(shape, "signs", (0, y + 0.345), 0.165, 0.125, -0.1776, (1, 2), (3, 3))
    picture(shape, "signs", (0.02, y + 0.13), 0.09, 0.09, -0.1718, (1, 0), (3, 3))
    shape.lathe((0.15, y + 0.2, -0.184), [(0, 0.001), (0, 0.009), (0.012, 0.011)], "iron", 9, axis=2)
    for x, radius, cell in ((-0.11, 0.022, "zinc"), (-0.04, 0.015, "iron"), (0.1, 0.018, "zinc")):
        shape.lathe((x, 0, -0.05), [(0, radius), (y, radius)], cell, 8)
        for h in (0.25, 0.68):
            clamp(shape, x, h, radius, 0.05)
    pipe(shape, [(0.08, y + 0.51, -0.05), (0.08, y + 0.86, -0.05), (0.08, y + 0.86, 0.01)], 0.013, "zinc", 7, 0.05)


def notice_board(shape):
    wide, high = 1.1, 0.75
    shape.box((-wide / 2, 0, -0.012), (wide / 2, high, 0), "cork", bevel=0)
    for a, b, c, d in ((-wide / 2 - 0.02, -0.02, wide / 2 + 0.02, 0.015), (-wide / 2 - 0.02, high - 0.015, wide / 2 + 0.02, high + 0.02), (-wide / 2 - 0.02, 0.015, -wide / 2 + 0.015, high - 0.015), (wide / 2 - 0.015, 0.015, wide / 2 + 0.02, high - 0.015)):
        shape.box((a, b, -0.026), (c, d, 0), "wood", bevel=0.004)
    for i, (x, y, part, size, turn) in enumerate(((-0.38, 0.5, (0, 0), 1, 0.03), (-0.13, 0.52, (2, 0), 1.05, -0.02), (0.13, 0.47, (1, 0), 1, 0.05), (0.38, 0.52, (0, 1), 1, -0.03), (-0.33, 0.17, (2, 1), 0.85, -0.06), (-0.08, 0.2, (1, 1), 0.8, 0.02), (0.27, 0.17, (0, 1), 0.8, 0.07), (0.41, 0.21, (1, 0), 0.6, -0.1))):
        z = -0.0145 - 0.0012 * i
        picture(shape, "paper", (x, y), 0.21 * size, 0.297 * size, z, part, (3, 2), turn)
        shape.lathe((x, y + 0.13 * size, z - 0.009), [(0, 0.001), (0.001, 0.0055), (0.004, 0.0055), (0.009, 0.002)], ("red", "brass", "plastic")[i % 3], 7, axis=2)


def sign(shape, part, wide=0.22):
    shape.box((-wide / 2, 0, -0.005), (wide / 2, wide, -0.001), "zinc", bevel=0)
    picture(shape, "signs", (0, wide / 2), wide * 0.985, wide * 0.985, -0.0056, part, (3, 3))
    for x in (-1, 1):
        for y in (0, 1):
            shape.lathe((x * wide * 0.44, wide * (0.06 + 0.88 * y), -0.009), [(0, 0.001), (0.001, 0.005), (0.004, 0.006)], "zinc", 6, axis=2)


def bell(shape):
    """Red bell for alarms."""
    shape.box((-0.045, 0.03, -0.045), (0.045, 0.13, 0), "red", bevel=0.005)
    shape.lathe((0, 0.08, -0.095), [(0.0, 0.001), (0.0, 0.012), (0.004, 0.02), (0.01, 0.055), (0.024, 0.074), (0.045, 0.08), (0.047, 0.077), (0.03, 0.06)], "red", 18, axis=2)
    pipe(shape, [(0.0, 0.13, -0.02), (0.0, 0.34, -0.02), (0.0, 0.34, 0.01)], 0.007, "zinc", 6, 0.03)


def tools(shape):
    """Board with tools on hooks, 1.3 x 0.8 m."""
    shape.box((-0.65, 0, -0.018), (0.65, 0.8, 0), "wood", bevel=0.004)
    for y in (0.04, 0.76):
        shape.box((-0.63, y - 0.02, -0.03), (0.63, y + 0.02, -0.016), "wood", bevel=0.004)

    def slab(outline, z0, z1, cell):
        """Flat thing with a cut outline (x, y)."""
        offset = rng.random(2)
        front = [shape.uv(cell, offset[0] + x / 0.4, offset[1] + y / 0.4) for x, y in outline]
        shape.face([(x, y, z0) for x, y in outline][::-1], front[::-1])
        for (a, b), (c, d) in zip(outline, outline[1:] + outline[:1]):
            shape.face([(a, b, z0), (c, d, z0), (c, d, z1), (a, b, z1)], [shape.uv(cell, *offset)] * 4)

    # Open spanners, from large to small. Outlines run counterclockwise, seen from the front x grows to the left.
    for i in range(7):
        x, long = -0.55 + i * 0.075, 0.33 - i * 0.03
        w, top, h = 0.0085 - i * 0.0006, 0.68, (0.026 - i * 0.002)
        slab([(x - w, top - long), (x + w, top - long), (x + w, top - h * 1.6), (x + h, top - h * 0.5), (x + h * 0.9, top + h * 0.7), (x + h * 0.38, top + h * 0.9), (x + h * 0.34, top), (x - h * 0.34, top), (x - h * 0.38, top + h * 0.9), (x - h * 0.9, top + h * 0.7), (x - h, top - h * 0.5), (x - w, top - h * 1.6)], -0.034, -0.026, "zinc")
        shape.lathe((x, top - long, -0.034), [(0, 0.004), (0.001, h * 0.75), (0.008, h * 0.75)], "zinc", 10, axis=2)
        shape.lathe((x, top - h * 0.2, -0.045), [(0, 0.003), (0.03, 0.003)], "iron", 5, axis=2)
    # Hammers
    for x, size in ((0.05, 1.0), (0.18, 0.8)):
        tube(shape, np.array([(x, 0.7, -0.045), (x, 0.55, -0.045), (x, 0.7 - 0.34 * size, -0.045)]), 0.013 * size, "wood", 7)
        shape.box((x - 0.055 * size, 0.685, -0.045 - 0.014 * size), (x + 0.045 * size, 0.685 + 0.03 * size, -0.045 + 0.014 * size), "iron", bevel=0.004)
        shape.box((x - 0.03, 0.655, -0.05), (x - 0.02, 0.665, -0.016), "iron", bevel=0)
        shape.box((x + 0.02, 0.655, -0.05), (x + 0.03, 0.665, -0.016), "iron", bevel=0)
    # Saw
    slab([(0.60, 0.52), (0.60, 0.66), (0.52, 0.67), (0.28, 0.60), (0.28, 0.565)], -0.031, -0.0285, "zinc")
    slab([(0.62, 0.50), (0.62, 0.68), (0.585, 0.69), (0.54, 0.66), (0.555, 0.63), (0.59, 0.62), (0.59, 0.56), (0.55, 0.55), (0.545, 0.52), (0.585, 0.495)], -0.041, -0.02, "wood")
    # Screwdrivers in a rail
    shape.box((0.02, 0.25, -0.07), (0.6, 0.275, -0.016), "wood", bevel=0.004)
    for i in range(8):
        x = 0.06 + i * 0.07
        shape.lathe((x, 0.275, -0.045), [(-0.12 + 0.005 * i, 0.001), (-0.115, 0.0035), (0.0, 0.0035), (0.0, 0.009), (0.01, 0.0135), (0.075, 0.0125), (0.085, 0.004), (0.085, 0.001)], "red" if i % 3 == 0 else "iron" if i % 3 == 1 else "wood", 8)
    # Coil of cable and a roll of tape
    for k in range(4):
        ring = np.linspace(0, 2 * math.pi, 19)
        tube(shape, np.array([(-0.36 + math.cos(a) * (0.115 + 0.006 * k), 0.17 + math.sin(a) * (0.12 + 0.005 * (k % 2)), -0.03 - 0.009 * k) for a in ring]), 0.006, "iron", 5)
    shape.lathe((-0.36, 0.285, -0.075), [(0, 0.004), (0.058, 0.004)], "iron", 5, axis=2)
    shape.lathe((-0.12, 0.15, -0.045), [(0, 0.026), (0, 0.045), (0.028, 0.045), (0.028, 0.026), (0, 0.026)], "plastic", 14, axis=2)


def cables(shape, long, seed):
    """Three cables along a front, held by insulators. Between them they hang through a little."""
    dice = np.random.default_rng(seed)
    count = max(2, round(long / 1.1))
    holds = np.linspace(-long / 2 + 0.06, long / 2 - 0.06, count + 1)
    for i, (radius, cell) in enumerate(((0.009, "iron"), (0.0065, "iron"), (0.0055, "plastic"))):
        y0 = 0.055 - i * 0.024
        way = [(holds[0], y0, 0.01), (holds[0], y0, -0.018)]
        for a, b in zip(holds, holds[1:]):
            sag = dice.uniform(0.012, 0.05) * (1 + 0.5 * i)
            way += [(a + (b - a) * t, y0 - sag * 4 * t * (1 - t), -0.026) for t in (0.0 if a == holds[0] else 0.02, 0.25, 0.5, 0.75, 0.98)]
        way += [(holds[-1], y0, -0.018), (holds[-1], y0, 0.01)]
        tube(shape, np.array(way), radius, cell, 5)
    for x in holds[1:-1]:
        shape.box((x - 0.012, -0.012, -0.042), (x + 0.012, 0.078, 0), "zinc", bevel=0.002)


def downpipe(shape, high, cell):
    """Rain pipe that comes out of the wall below the roof, with clamps, joints and a shoe at the bottom."""
    away, radius = 0.085, 0.043
    pipe(shape, [(0, high, 0.01), (0, high, -away), (0, 0.22, -away), (0, 0.09, -away - 0.12)], radius, cell, 11, 0.09)
    shape.lathe((0, high, -0.01), [(0, radius), (0, radius + 0.03), (0.01, radius + 0.032)], cell, 12, axis=2)
    for y in np.arange(0.7, high - 0.2, 1.7):
        clamp(shape, 0, y, radius, away)
    for y in np.arange(1.9, high - 0.3, 2.0):
        shape.lathe((0, y, -away), [(0, radius), (0.002, radius + 0.005), (0.055, radius + 0.005), (0.06, radius + 0.001)], cell, 11)


def dish(shape):
    """Satellite dish, 0.75 m, on an arm. It looks up to the south, here simply to the front."""
    pipe(shape, [(0, 0.12, 0), (0, 0.12, -0.24), (0, 0.44, -0.24)], 0.019, "zinc", 8, 0.06)
    shape.box((-0.05, 0.05, -0.008), (0.05, 0.19, 0), "zinc", bevel=0.002)
    lean = math.radians(27)
    c, s = math.cos(lean), math.sin(lean)
    middle = np.array((0, 0.47, -0.31))

    def place(p):
        return middle + np.array((p[0], p[1] * c - p[2] * s, p[1] * s + p[2] * c))

    angle = np.linspace(0, 2 * math.pi, 25)
    for side in (1, -1):
        rows = (0.001, 0.12, 0.24, 0.345, 0.375, 0.38)
        points, uvs = np.empty((len(rows), 25, 3)), np.empty((len(rows), 25, 2))
        for r, far in enumerate(rows):
            for k, a in enumerate(angle):
                z = -0.62 * far * far + (0.004 if side < 0 else 0) + (0.012 if r == 5 else 0)
                points[r, k] = place((math.cos(a) * far, math.sin(a) * far * 1.06, z))
                uvs[r, k] = shape.uv("cream", 0.5 + math.cos(a) * far, 0.5 + math.sin(a) * far)
        shape.grid(points if side > 0 else points[:, ::-1], uvs if side > 0 else uvs[:, ::-1])
    arm = [place((0, -0.37, -0.08)), place((0, -0.33, -0.3)), place((0, -0.12, -0.42))]
    tube(shape, np.array(arm), 0.011, "zinc", 6)
    shape.box(place((0, -0.1, -0.44)) - 0.028, place((0, -0.1, -0.44)) + 0.028, "plastic", bevel=0.006)
    pipe(shape, [place((0.02, -0.13, -0.42)), place((0.02, -0.36, -0.1)), (0.03, 0.06, -0.2), (0.03, -0.12, -0.03), (0.03, -0.3, 0.01)], 0.004, "iron", 5, 0.05)


def mailbox(shape):
    shape.box((-0.17, 0, -0.1), (0.17, 0.36, 0), "grey", bevel=0.006)
    shape.box((-0.182, 0.352, -0.122), (0.182, 0.366, 0), "grey", bevel=0.004, tilt=-0.12)
    shape.box((-0.125, 0.27, -0.107), (0.125, 0.305, -0.098), "zinc", bevel=0.003)
    shape.box((-0.112, 0.282, -0.1085), (0.112, 0.293, -0.106), "iron", bevel=0)
    shape.box((-0.15, 0.02, -0.105), (0.15, 0.245, -0.098), "grey", bevel=0.003)
    shape.lathe((0.0, 0.2, -0.111), [(0, 0.001), (0, 0.009), (0.008, 0.01)], "brass", 9, axis=2)


def vent(shape, wide=0.34, high=0.26, cell="zinc"):
    for a, b, c, d in ((-wide / 2, 0, wide / 2, 0.024), (-wide / 2, high - 0.024, wide / 2, high), (-wide / 2, 0.024, -wide / 2 + 0.024, high - 0.024), (wide / 2 - 0.024, 0.024, wide / 2, high - 0.024)):
        shape.box((a, b, -0.022), (c, d, 0), cell, bevel=0.003)
    shape.box((-wide / 2 + 0.01, 0.01, -0.003), (wide / 2 - 0.01, high - 0.01, 0), "iron", bevel=0)
    for i in range(round((high - 0.05) / 0.026)):
        y = 0.036 + i * 0.026
        shape.box((-wide / 2 + 0.02, y - 0.002, -0.022), (wide / 2 - 0.02, y + 0.001, -0.002), cell, bevel=0, tilt=0.7)


def tap(shape):
    """Tap for the garden, with a pipe out of the wall."""
    pipe(shape, [(0, 0.5, 0.01), (0, 0.5, -0.04), (0, 0.1, -0.04)], 0.0125, "copper", 8)
    clamp(shape, 0, 0.32, 0.0125, 0.04)
    shape.lathe((0, 0.06, -0.04), [(0, 0.001), (0, 0.018), (0.05, 0.018), (0.055, 0.013)], "brass", 9)
    pipe(shape, [(0, 0.085, -0.045), (0, 0.085, -0.115), (0, 0.02, -0.125)], 0.011, "brass", 8, 0.03)
    shape.lathe((0, 0.095, -0.085), [(0, 0.008), (0.03, 0.007)], "brass", 7)
    shape.box((-0.035, 0.124, -0.092), (0.035, 0.132, -0.078), "brass", bevel=0.003)


def quarter(shape, number, u, v):
    return shape.uv("food", (number % 2 + 0.04 + 0.92 * (u % 1)) / 2, (number // 2 + 0.04 + 0.92 * (v % 1)) / 2)


def ball(shape, at, radius, number, stretch=(1, 1, 1), sides=8, rows=5, axis=None):
    """Small round fruit. axis: direction of its long side."""
    turn, up = np.meshgrid(np.linspace(0, 2 * math.pi, sides + 1), np.linspace(-math.pi / 2, math.pi / 2, rows))
    way = np.dstack([np.cos(up) * np.cos(turn), np.sin(up), np.cos(up) * np.sin(turn)]) * radius * np.array(stretch)
    if axis is not None:
        y = np.array(axis, float) / np.linalg.norm(axis)
        x = np.cross(y, (0.2, 0.1, 1))
        x /= np.linalg.norm(x)
        way = way @ np.array([x, y, np.cross(x, y)])
    uvs = np.array([[quarter(shape, number, c / (sides + 0.01), r / (rows - 0.99)) for c in range(sides + 1)] for r in range(rows)])
    shape.grid((way + np.array(at))[::-1], uvs[::-1])


def strings(shape):
    """Garlic and dried peppers on strings, 0.7 m, from a nail."""
    dice = np.random.default_rng(8)
    for x, kind in ((-0.13, 0), (0.12, 1)):
        shape.lathe((x, 0.76, -0.045), [(0, 0.004), (0.05, 0.004)], "iron", 5, axis=2)
        tube(shape, np.array([(x, 0.76, -0.035), (x, 0.55, -0.045), (x, 0.08, -0.045)]), 0.006 if kind == 0 else 0.003, "wood", 5)
        for i in range(15 if kind == 0 else 30):
            y = 0.62 - i * (0.036 if kind == 0 else 0.018)
            a = i * 2.3 + dice.uniform(-0.3, 0.3)
            out = np.array((math.cos(a), 0, -abs(math.sin(a)) * 0.8 - 0.15))
            if kind == 0:
                at = np.array((x, y, -0.045)) + out * 0.032
                ball(shape, at, dice.uniform(0.024, 0.03), 0, (1, 0.88, 1), 8, 5)
                ball(shape, at + (0, 0.03, 0), 0.006, 0, (1, 3, 1), 5, 3)
            else:
                way = out + (0, -1.1, 0)
                ball(shape, np.array((x, y, -0.035)) + way * 0.03, 0.009, 1, (1, dice.uniform(3.8, 5.2), 1), 6, 5, way)


def plates(shape):
    """Three painted plates."""
    for x, y, radius, number in ((-0.24, 0.14, 0.13, 0), (0.05, 0.34, 0.16, 1), (0.31, 0.12, 0.115, 2)):
        disc(shape, "glazed", (x, y), radius, -0.012, (number % 2, number // 2), (2, 2), 0.022, 24)
        shape.lathe((x, y, -0.034), [(0, radius), (0.003, radius + 0.001), (0.024, radius * 0.6), (0.034, radius * 0.55)], "plastic", 24, axis=2)


def build(folder):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    made = sheet_material("fittings", CELLS, folder, 2048)

    def part(name, make, *values):
        shape = Shape(CELLS)
        make(shape, *values)
        item = shape.object(name, [made])
        # Outlines with more than four corners need triangles, or the exporter cannot calculate how their pictures lie.
        mesh = bmesh.new()
        mesh.from_mesh(item.data)
        bmesh.ops.triangulate(mesh, faces=[face for face in mesh.faces if len(face.verts) > 4])
        mesh.to_mesh(item.data)
        mesh.free()

    part("radiator_small", radiator, 10)
    part("radiator_large", radiator, 17)
    part("radiator_flat", flat_radiator, 1.2)
    for high in HEIGHTS:
        name = f"{round(high * 10)}"
        part(f"pipes_{name}", upright_pipes, high, (("grey", 0.03), ("red", 0.022)))
        part(f"heating_{name}", upright_pipes, high, (("cream", 0.017), ("cream", 0.017)), False)
        part(f"switch_{name}", switch, high, False)
        part(f"fuses_{name}", fuse_box, high)
    part("switch_double_28", switch, 2.8, True)
    part("socket", socket)
    part("pipe_run_3", pipe_run, 3.0, (("grey", 0.03), ("zinc", 0.02)))
    part("pipe_run_2", pipe_run, 2.0, (("copper", 0.014), ("copper", 0.011)))
    part("pipe_run_5", pipe_run, 5.0, (("grey", 0.03), ("zinc", 0.02), ("red", 0.024)))
    part("pipe_run_8", pipe_run, 8.0, (("grey", 0.036), ("zinc", 0.024), ("zinc", 0.024), ("red", 0.024)))
    for long in (1, 2, 4):
        part(f"skirting_wood_{long}", strip, long, SKIRTING, "wood")
        part(f"skirting_paint_{long}", strip, long, SKIRTING, "iron")
        part(f"skirting_stone_{long}", strip, long, STONE_SKIRTING, "stone")
        part(f"cornice_{long}", strip, long, CORNICE, "stone")
        part(f"duct_{long}", strip, long, DUCT, "grey")
    part("meter", meter_box)
    part("board", notice_board)
    for number, name in ((1, "voltage"), (2, "helmet"), (3, "smoking"), (4, "aid"), (5, "fire")):
        part(f"sign_{name}", sign, (number % 3, number // 3))
    part("bell", bell)
    part("tools", tools)
    for number, long in enumerate((2.2, 3.3, 4.4)):
        part(f"cables_{number + 1}", cables, long, number)
    for high in (3.0, 4.2, 5.4):
        part(f"downpipe_{round(high * 10)}", downpipe, high, "zinc")
        part(f"downpipe_copper_{round(high * 10)}", downpipe, high, "copper")
    part("dish", dish)
    part("mailbox", mailbox)
    part("vent", vent)
    part("vent_old", vent, 0.24, 0.2, "rust")
    part("tap", tap)
    part("strings", strings)
    part("plates", plates)


def main():
    kit.SOURCE, kit.OUT = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    with tempfile.TemporaryDirectory() as folder:
        build(folder)
        path = os.path.join(kit.OUT, "assets", "rooms", "fittings.glb")
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_tangents=True, export_animations=False)
        print(os.path.getsize(path) // 1024, "KB")


if __name__ == "__main__":
    main()
