"""Draws the small pictures on maps: signs, stencilled letters, warning stripes, control panels, leaks, puddles and cracks.

Usage: python decals.py <folder> writes the sheets for a look at them. The maps get them through sheets().
Everything is drawn here, with generic symbols only. There is no writing except for letters and numbers.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from textures import SIZE, blur, noise, smoothstep  # noqa: E402

CELL = SIZE // 8
FINE = 4

# Name: (column, row, columns, rows) on a sheet of 8 x 8 cells.
MARKINGS = {
    "a": (0, 0, 4, 4), "b": (4, 0, 4, 4), "arrow": (0, 4, 2, 2), "hazard": (2, 4, 6, 1), "line": (2, 5, 6, 1),
    **{str(i + 1): (i, 6, 1, 2) for i in range(8)},
}
DECALS = {
    "panel": (0, 0, 2, 2), "oil": (2, 0, 2, 2), "puddle": (4, 0, 2, 2), "crack": (6, 0, 2, 2),
    "rust_1": (0, 2, 1, 2), "rust_2": (1, 2, 1, 2), "leak_1": (2, 2, 1, 2), "leak_2": (3, 2, 1, 2),
    "drain": (4, 2, 2, 1), "dirt": (4, 3, 2, 1), "louvre": (6, 2, 1, 1), "manhole": (7, 2, 1, 1), "gauge": (6, 3, 1, 1), "keypad": (7, 3, 1, 1),
    "voltage": (0, 4, 1, 1), "warning": (1, 4, 1, 1), "helmet": (2, 4, 1, 1), "no_fire": (3, 4, 1, 1),
    "exit": (4, 4, 1, 1), "extinguisher": (5, 4, 1, 1), "hot": (6, 4, 1, 1), "no_entry": (7, 4, 1, 1),
    "tyres": (0, 5, 4, 1), "scuffs": (4, 5, 2, 1), "patch": (6, 5, 2, 2), "grime": (0, 6, 2, 2), "screen": (2, 6, 2, 1), "switches": (2, 7, 2, 1),
    "moss": (4, 6, 2, 1), "chips": (4, 7, 2, 1),
}


def window(sheet, name, inset=0.004):
    """Texture coordinates (left, top, right, bottom) of a picture."""
    column, row, columns, rows = sheet[name]
    return (column / 8 + inset / 4, row / 8 + inset / 4, (column + columns) / 8 - inset / 4, (row + rows) / 8 - inset / 4)


class Canvas:
    """One picture, drawn larger and then reduced. Coordinates go from 0 to 1 on the shorter side."""

    def __init__(self, columns, rows, back=(0, 0, 0, 0)):
        self.size = (columns * CELL, rows * CELL)
        self.scale = min(self.size) * FINE
        self.image = Image.new("RGBA", (self.size[0] * FINE, self.size[1] * FINE), back)
        self.draw = ImageDraw.Draw(self.image)

    def points(self, points):
        return [(x * self.scale, y * self.scale) for x, y in points]

    def polygon(self, points, fill):
        self.draw.polygon(self.points(points), fill=fill)

    def line(self, points, width, fill, round_ends=False):
        pixels = self.points(points)
        self.draw.line(pixels, fill=fill, width=round(width * self.scale), joint="curve")
        if round_ends:
            for x, y in (pixels[0], pixels[-1]):
                r = width * self.scale / 2
                self.draw.ellipse((x - r, y - r, x + r, y + r), fill=fill)

    def rectangle(self, x0, y0, x1, y1, fill, radius=0.0, outline=None, width=0.0):
        self.draw.rounded_rectangle([v * self.scale for v in (x0, y0, x1, y1)], radius * self.scale, fill=fill, outline=outline, width=round(width * self.scale))

    def circle(self, x, y, r, fill, outline=None, width=0.0):
        self.draw.ellipse([v * self.scale for v in (x - r, y - r, x + r, y + r)], fill=fill, outline=outline, width=round(width * self.scale))

    def result(self):
        small = self.image.resize(self.size, Image.LANCZOS)
        return np.asarray(small, dtype=float) / 255


def crop(field, cell):
    column, row, columns, rows = cell
    return field[row * CELL:(row + rows) * CELL, column * CELL:(column + columns) * CELL]


class Sheet:
    def __init__(self, cells, seed):
        self.cells = cells
        self.color = np.zeros((SIZE, SIZE, 4))
        self.rough = np.full((SIZE, SIZE), 0.8)
        self.metal = np.zeros((SIZE, SIZE))
        # Paint comes off in flakes, more in some places than in others.
        self.flakes = noise(seed, 0.75, 8) + 0.55 * noise(seed + 1, 1.5, 2, 12)
        self.fine = noise(seed + 2, 0.5, 30)

    def put(self, name, picture, wear=0.0, rough=0.75, metal=0.0):
        cell = self.cells[name]
        picture = np.array(picture)
        flakes, fine = crop(self.flakes, cell), crop(self.fine, cell)
        if wear > 0:
            picture[..., 3] *= smoothstep(-0.95 + wear, -0.75 + wear, flakes + 0.25 * fine)
        picture[..., :3] *= (1 + 0.05 * fine)[..., None]
        for target, value in ((self.color, picture), (self.rough, rough), (self.metal, metal)):
            crop(target, cell)[...] = value

    def pictures(self):
        # The color goes on below transparent places, otherwise light edges appear at a distance.
        color, alpha = self.color[..., :3], self.color[..., 3]
        weight, spreaded = blur(alpha, 5), np.dstack([blur(color[..., i] * alpha, 5) for i in range(3)])
        around = spreaded / np.maximum(weight, 1e-3)[..., None]
        amount = np.clip(alpha * 4, 0, 1)[..., None]
        # One flat color where nothing can be seen, and slightly fewer steps: that makes the files a third smaller.
        far = (weight < 2e-3)[..., None]
        flat = np.where(far, 0.5, color * amount + around * (1 - amount))
        full = np.dstack([np.round(flat * 42) / 42, np.round(alpha * 51) / 51])
        orm = np.dstack([np.ones_like(alpha), self.rough, self.metal])
        def picture(data):
            return Image.fromarray((np.clip(data, 0, 1) * 255 + 0.5).astype(np.uint8))
        return picture(full), picture(orm)


PAINT = (255, 255, 255, 255)


def letter_a():
    c = Canvas(4, 4)
    c.polygon([(0.40, 0.06), (0.60, 0.06), (0.93, 0.94), (0.73, 0.94), (0.50, 0.30), (0.27, 0.94), (0.07, 0.94)], PAINT)
    c.polygon([(0.30, 0.60), (0.70, 0.60), (0.76, 0.76), (0.24, 0.76)], PAINT)
    # Bridges of the stencil
    for x0, x1 in ((0.476, 0.524),):
        c.rectangle(x0, 0.0, x1, 0.35, (0, 0, 0, 0))
        c.rectangle(x0, 0.55, x1, 0.8, (0, 0, 0, 0))
    return c.result()


def letter_b():
    c = Canvas(4, 4)
    clear = (0, 0, 0, 0)
    c.rectangle(0.16, 0.06, 0.80, 0.53, PAINT, 0.2)
    c.rectangle(0.16, 0.45, 0.86, 0.94, PAINT, 0.22)
    c.rectangle(0.16, 0.06, 0.40, 0.94, PAINT)
    c.rectangle(0.36, 0.21, 0.60, 0.40, clear, 0.09)
    c.rectangle(0.36, 0.58, 0.66, 0.79, clear, 0.1)
    c.rectangle(0.345, 0.21, 0.42, 0.40, clear)
    c.rectangle(0.345, 0.58, 0.42, 0.79, clear)
    for y in (0.13, 0.49, 0.865):
        c.rectangle(0.43, y - 0.09, 0.47, y + 0.09, clear)
    return c.result()


def digit(number):
    c = Canvas(1, 2)
    left, right, top, middle, bottom, w = 0.2, 0.8, 0.3, 1.0, 1.7, 0.2

    def arc(x, y, rx, ry, start, end):
        return [(x + rx * math.cos(math.radians(a)), y + ry * math.sin(math.radians(a))) for a in np.linspace(start, end, 24)]

    cx, r = 0.5, 0.3
    strokes = {
        1: [[(0.28, 0.52), (0.55, 0.3), (0.55, 1.7)]],
        2: [arc(cx, top + r, r, r, 190, 375) + [(left, bottom), (right + 0.05, bottom)]],
        3: [arc(cx, top + r, r, r, 200, 440), arc(cx, bottom - 0.36, r + 0.02, 0.36, -80, 160)],
        4: [[(0.62, bottom), (0.62, top), (0.14, 1.28), (0.9, 1.28)]],
        5: [[(right, top), (0.26, top), (0.24, 0.92)] + arc(cx, bottom - 0.4, r + 0.02, 0.4, -120, 155)],
        6: [arc(cx, top + r, r, r, -20, -180) + [(left, bottom - 0.4)], arc(cx, bottom - 0.4, r, 0.4, 0, 360)],
        7: [[(left - 0.04, top), (right, top), (0.42, bottom)]],
        8: [arc(cx, top + 0.33, 0.27, 0.33, 0, 360), arc(cx, bottom - 0.38, r + 0.02, 0.38, 0, 360)],
    }[number]
    for stroke in strokes:
        c.line(stroke, w, PAINT)
    return c.result()


def arrow():
    c = Canvas(2, 2)
    c.polygon([(0.04, 0.5), (0.46, 0.08), (0.46, 0.34), (0.96, 0.34), (0.96, 0.66), (0.46, 0.66), (0.46, 0.92)], PAINT)
    return c.result()


def hazard():
    c = Canvas(6, 1, (228, 176, 24, 255))
    for i in range(-1, 9):
        x = i * 0.75
        c.polygon([(x, 1), (x + 0.375, 1), (x + 1.375, 0), (x + 1.0, 0)], (26, 26, 26, 255))
    return c.result()


def triangle_sign(symbol):
    c = Canvas(1, 1)
    c.polygon([(0.5, 0.05), (0.97, 0.9), (0.03, 0.9)], (24, 24, 24, 255))
    c.polygon([(0.5, 0.135), (0.895, 0.855), (0.105, 0.855)], (240, 190, 20, 255))
    black = (20, 20, 20, 255)
    if symbol == "voltage":
        c.polygon([(0.56, 0.26), (0.38, 0.58), (0.5, 0.58), (0.42, 0.8), (0.64, 0.5), (0.52, 0.5)], black)
    elif symbol == "warning":
        c.polygon([(0.455, 0.32), (0.545, 0.32), (0.525, 0.64), (0.475, 0.64)], black)
        c.circle(0.5, 0.73, 0.045, black)
    else:
        for x in (0.36, 0.5, 0.64):
            c.line([(x + 0.025 * math.sin(t * 5), 0.42 + 0.26 * t) for t in np.linspace(0, 1, 12)], 0.035, black)
        c.rectangle(0.26, 0.73, 0.74, 0.775, black)
    return c.result()


def round_sign(kind):
    c = Canvas(1, 1)
    white, black = (238, 238, 234, 255), (24, 24, 24, 255)
    if kind == "helmet":
        c.circle(0.5, 0.5, 0.47, (22, 82, 160, 255))
        c.circle(0.5, 0.56, 0.17, white)
        c.draw.pieslice([v * c.scale for v in (0.27, 0.2, 0.73, 0.66)], 180, 360, fill=white)
        c.rectangle(0.22, 0.42, 0.78, 0.47, white, 0.02)
        c.rectangle(0.31, 0.465, 0.69, 0.49, (22, 82, 160, 255))
        c.polygon([(0.24, 0.9), (0.34, 0.74), (0.66, 0.74), (0.76, 0.9)], white)
    elif kind == "no_fire":
        c.circle(0.5, 0.5, 0.47, (186, 24, 28, 255))
        c.circle(0.5, 0.5, 0.37, white)
        c.polygon([(0.5, 0.24), (0.62, 0.42), (0.64, 0.56), (0.57, 0.68), (0.43, 0.68), (0.36, 0.56), (0.4, 0.44), (0.46, 0.46)], black)
        c.rectangle(0.47, 0.66, 0.53, 0.8, black)
        c.line([(0.24, 0.24), (0.76, 0.76)], 0.09, (186, 24, 28, 255))
    else:
        c.circle(0.5, 0.5, 0.47, (186, 24, 28, 255))
        c.rectangle(0.2, 0.42, 0.8, 0.58, white)
    return c.result()


def square_sign(kind):
    white = (238, 240, 236, 255)
    green, red = (16, 120, 70, 255), (184, 26, 28, 255)
    c = Canvas(1, 1)
    c.rectangle(0.03, 0.03, 0.97, 0.97, green if kind == "exit" else red, 0.05)
    c.rectangle(0.07, 0.07, 0.93, 0.93, None, 0.03, white, 0.02)
    if kind == "exit":
        c.rectangle(0.58, 0.2, 0.84, 0.82, white)
        c.circle(0.44, 0.26, 0.06, white)
        c.line([(0.42, 0.36), (0.37, 0.56)], 0.12, white, True)
        c.line([(0.37, 0.56), (0.49, 0.64), (0.47, 0.8)], 0.07, white, True)
        c.line([(0.36, 0.56), (0.3, 0.7), (0.17, 0.74)], 0.07, white, True)
        c.line([(0.42, 0.37), (0.54, 0.47), (0.62, 0.42)], 0.05, white, True)
        c.line([(0.4, 0.37), (0.27, 0.42), (0.22, 0.53)], 0.05, white, True)
    else:
        c.rectangle(0.34, 0.36, 0.56, 0.84, white, 0.06)
        c.rectangle(0.41, 0.24, 0.49, 0.38, white)
        c.line([(0.36, 0.2), (0.56, 0.26)], 0.05, white, True)
        c.line([(0.5, 0.3), (0.68, 0.36), (0.7, 0.62)], 0.045, white, True)
        c.polygon([(0.66, 0.6), (0.74, 0.6), (0.77, 0.74), (0.63, 0.74)], white)
    return c.result()


def gauge(c, x, y, r, needle):
    c.circle(x, y, r, (40, 42, 44, 255))
    c.circle(x, y, r * 0.84, (226, 224, 212, 255))
    for angle in np.linspace(150, 390, 9):
        a = math.radians(angle)
        c.line([(x + math.cos(a) * r * 0.6, y + math.sin(a) * r * 0.6), (x + math.cos(a) * r * 0.76, y + math.sin(a) * r * 0.76)], r * 0.06, (30, 30, 30, 255))
    for angle in np.linspace(330, 390, 10):
        a = math.radians(angle)
        c.circle(x + math.cos(a) * r * 0.5, y + math.sin(a) * r * 0.5, r * 0.05, (180, 30, 26, 255))
    a = math.radians(150 + 240 * needle)
    c.line([(x - math.cos(a) * r * 0.15, y - math.sin(a) * r * 0.15), (x + math.cos(a) * r * 0.66, y + math.sin(a) * r * 0.66)], r * 0.07, (24, 24, 24, 255))
    c.circle(x, y, r * 0.1, (24, 24, 24, 255))


def panel():
    c = Canvas(2, 2, (118, 124, 122, 255))
    c.rectangle(0.015, 0.015, 0.985, 0.985, (132, 138, 135, 255), 0.02, (74, 78, 78, 255), 0.012)
    for i, needle in enumerate((0.35, 0.62, 0.5)):
        gauge(c, 0.2 + i * 0.3, 0.2, 0.12, needle)
    colors = ((60, 200, 90), (60, 200, 90), (240, 180, 40), (60, 200, 90), (210, 40, 34), (60, 200, 90))
    for i, color in enumerate(colors):
        c.circle(0.14 + i * 0.145, 0.42, 0.036, (44, 46, 48, 255))
        c.circle(0.14 + i * 0.145, 0.42, 0.026, (*color, 255))
    for row in range(2):
        for i in range(5):
            x, y = 0.15 + i * 0.175, 0.575 + row * 0.16
            c.rectangle(x - 0.055, y - 0.055, x + 0.055, y + 0.055, (58, 61, 63, 255), 0.012)
            c.circle(x, y, 0.034, (28, 29, 30, 255))
            turn = 0.6 * ((i * 7 + row * 3) % 3 - 1)
            c.line([(x - 0.03 * math.sin(turn), y + 0.03 * math.cos(turn)), (x + 0.03 * math.sin(turn), y - 0.03 * math.cos(turn))], 0.016, (200, 200, 196, 255))
    c.rectangle(0.09, 0.85, 0.6, 0.925, (222, 219, 204, 255), 0.005)
    for i in range(3):
        c.line([(0.115, 0.87 + i * 0.018), (0.4 + 0.05 * i, 0.87 + i * 0.018)], 0.005, (120, 120, 116, 255))
    c.circle(0.82, 0.88, 0.062, (222, 180, 30, 255))
    c.circle(0.82, 0.88, 0.042, (182, 30, 26, 255))
    for x in (0.045, 0.955):
        for y in (0.045, 0.955):
            c.circle(x, y, 0.012, (70, 72, 72, 255))
    return c.result()


def switches():
    c = Canvas(2, 1, (150, 154, 150, 255))
    c.rectangle(0.02, 0.02, 1.98, 0.98, (166, 170, 165, 255), 0.03, (96, 100, 98, 255), 0.02)
    for i in range(9):
        x = 0.2 + i * 0.2
        c.rectangle(x - 0.075, 0.2, x + 0.075, 0.8, (38, 40, 42, 255), 0.02)
        up = (i * 5) % 4 != 0
        c.rectangle(x - 0.035, 0.32 if up else 0.5, x + 0.035, 0.5 if up else 0.68, (206, 204, 196, 255) if up else (176, 40, 34, 255), 0.01)
    return c.result()


def screen():
    c = Canvas(2, 1, (20, 24, 26, 255))
    c.rectangle(0.04, 0.05, 1.96, 0.95, (9, 26, 24, 255), 0.03)
    for i in range(1, 8):
        c.line([(i * 0.25, 0.05), (i * 0.25, 0.95)], 0.006, (24, 70, 62, 255))
    for i in range(1, 4):
        c.line([(0.04, i * 0.25), (1.96, i * 0.25)], 0.006, (24, 70, 62, 255))
    x = np.linspace(0.06, 1.94, 90)
    c.line(list(zip(x, 0.42 + 0.16 * np.sin(x * 5) * np.sin(x * 2.1))), 0.025, (90, 230, 150, 255))
    c.line(list(zip(x, 0.7 + 0.05 * np.sin(x * 11))), 0.018, (230, 180, 70, 255))
    return c.result()


def louvre():
    c = Canvas(1, 1, (88, 92, 94, 255))
    c.rectangle(0.0, 0.0, 1, 1, (120, 124, 125, 255), 0.02, (64, 66, 68, 255), 0.02)
    for i in range(9):
        y = 0.085 + i * 0.094
        c.rectangle(0.07, y, 0.93, y + 0.05, (16, 17, 18, 255))
        c.rectangle(0.07, y + 0.05, 0.93, y + 0.082, (152, 156, 157, 255))
    return c.result()


def drain():
    c = Canvas(2, 1, (52, 52, 52, 255))
    c.rectangle(0.0, 0.0, 2, 1, (74, 74, 73, 255), 0, (38, 38, 38, 255), 0.04)
    for i in range(20):
        x = 0.08 + i * 0.0935
        c.rectangle(x, 0.14, x + 0.05, 0.47, (8, 8, 8, 255), 0.015)
        c.rectangle(x, 0.53, x + 0.05, 0.86, (8, 8, 8, 255), 0.015)
    return c.result()


def manhole():
    c = Canvas(1, 1)
    c.circle(0.5, 0.5, 0.49, (42, 42, 41, 255))
    c.circle(0.5, 0.5, 0.45, (84, 83, 80, 255))
    for i in range(-4, 5):
        for j in range(-4, 5):
            x, y = 0.5 + i * 0.095, 0.5 + j * 0.095
            if math.hypot(x - 0.5, y - 0.5) < 0.4:
                c.rectangle(x - 0.032, y - 0.032, x + 0.032, y + 0.032, (56, 55, 53, 255), 0.006)
    return c.result()


def keypad():
    c = Canvas(1, 1)
    c.rectangle(0.2, 0.04, 0.8, 0.96, (52, 55, 58, 255), 0.05)
    c.rectangle(0.28, 0.12, 0.72, 0.28, (60, 110, 80, 255), 0.02)
    for row in range(4):
        for column in range(3):
            x, y = 0.35 + column * 0.15, 0.4 + row * 0.14
            c.rectangle(x - 0.05, y - 0.045, x + 0.05, y + 0.045, (168, 168, 162, 255), 0.012)
    return c.result()


def natural(sheet):
    """Dirt and damage come from noise instead of from lines."""
    y, x = np.mgrid[0:SIZE, 0:SIZE] / CELL
    soft, rough, long = noise(901, 1.6, 2), noise(902, 0.9, 8), noise(903, 0.9, 6, 400, (1, 14))

    def local(name):
        cell = sheet.cells[name]
        u, v = (crop(x, cell) - cell[0]) / cell[2], (crop(y, cell) - cell[1]) / cell[3]
        return cell, u, v, crop(soft, cell), crop(rough, cell), crop(long, cell)

    def flat(shape, value, alpha):
        return np.dstack([np.broadcast_to(np.array(value) / 255, (*shape, 3)), np.clip(alpha, 0, 1)])

    for name, value, limit, rough_value in (("oil", (24, 21, 18), 0.8, 0.3), ("puddle", (30, 29, 27), 0.86, 0.04), ("grime", (44, 38, 31), 0.55, 0.9)):
        cell, u, v, s, r, _ = local(name)
        distance = np.hypot(u - 0.5, v - 0.5) * 2 + 0.42 * s + 0.1 * r
        shape = 1 - smoothstep(0.5 if name != "grime" else 0.1, 0.62 if name == "puddle" else 0.85, distance)
        shape *= 1 - smoothstep(0.82, 0.98, np.maximum(np.abs(u - 0.5), np.abs(v - 0.5)) * 2)
        sheet.put(name, flat(u.shape, value, shape * limit * (1 + (0.25 * r if name != "puddle" else 0))), rough=1 - shape * (1 - rough_value))
    for name, value, limit in (("rust_1", (96, 48, 22), 0.85), ("rust_2", (84, 46, 26), 0.8), ("leak_1", (32, 29, 25), 0.7), ("leak_2", (46, 40, 32), 0.65)):
        cell, u, v, s, r, l = local(name)
        reach = 0.5 + 0.5 * l
        shape = smoothstep(v * 1.1 - 0.12, v * 1.1 + 0.35, reach) * smoothstep(0.0, 0.03, v)
        shape *= smoothstep(0.0, 0.3, u) * smoothstep(0.0, 0.3, 1 - u) * (1 - v) ** 0.5
        sheet.put(name, flat(u.shape, value, shape * limit * (1 + 0.2 * r)), rough=0.85)
    cell, u, v, s, r, l = local("dirt")
    fade = smoothstep(0.0, 0.03, u) * smoothstep(0.0, 0.03, 1 - u)
    sheet.put("dirt", flat(u.shape, (46, 40, 32), smoothstep(0.15, 1.0, v + 0.3 * r + 0.25 * s) * 0.85 * smoothstep(0, 0.2, v) * fade), rough=0.95)
    cell, u, v, s, r, l = local("moss")
    sheet.put("moss", flat(u.shape, (52, 62, 28), smoothstep(0.55, 0.95, v + 0.45 * r + 0.3 * s) * 0.8 * smoothstep(0.1, 0.4, v) * fade), rough=0.95)
    cell, u, v, s, r, l = local("crack")
    line = np.abs(crop(noise(911, 1.75, 3, 200), cell) + 0.6 * (u - v))
    inside = 1 - smoothstep(0.55, 0.95, np.hypot(u - 0.5, v - 0.5) * 2)
    sheet.put("crack", flat(u.shape, (20, 19, 18), (1 - smoothstep(0.006, 0.022, line)) * 0.85 * inside), rough=0.95)
    cell, u, v, s, r, l = local("tyres")
    bands = np.maximum(1 - smoothstep(0.1, 0.13, np.abs(v - 0.25)), 1 - smoothstep(0.1, 0.13, np.abs(v - 0.75)))
    grooves = 0.55 + 0.45 * smoothstep(-0.2, 0.2, np.sin(v * CELL * 0.9))
    sheet.put("tyres", flat(u.shape, (20, 20, 20), bands * grooves * (0.42 + 0.3 * s) * smoothstep(0, 0.2, u) * smoothstep(0, 0.2, 1 - u)), rough=0.8)
    cell, u, v, s, r, l = local("scuffs")
    marks = smoothstep(0.55, 0.8, crop(noise(912, 0.6, 6, 500, (12, 1)), cell))
    edge = smoothstep(0, 0.15, u) * smoothstep(0, 0.15, 1 - u) * smoothstep(0, 0.2, v) * smoothstep(0, 0.2, 1 - v)
    sheet.put("scuffs", flat(u.shape, (28, 27, 26), marks * 0.6 * edge), rough=0.8)
    cell, u, v, s, r, l = local("patch")
    border = np.maximum(np.abs(u - 0.5), np.abs(v - 0.5)) * 2 + 0.03 * r + 0.02 * s
    inside = 1 - smoothstep(0.90, 0.93, border)
    seam = inside * smoothstep(0.84, 0.88, border)
    patch = np.dstack([np.broadcast_to(np.array((58, 57, 55)) / 255, (*u.shape, 3)) * (1 + 0.22 * r - 0.5 * seam)[..., None], inside * 0.92])
    sheet.put("patch", patch, rough=0.9)
    cell, u, v, s, r, l = local("chips")
    holes = smoothstep(0.52, 0.6, r + 0.5 * s) * edge
    light = np.roll(holes, 2, 0) - holes
    chips = np.dstack([(np.array((116, 108, 98)) / 255) * (1 - 0.5 * np.clip(-light, 0, 1))[..., None] * np.ones((1, 1, 3)), np.clip(holes, 0, 1)])
    sheet.put("chips", chips, rough=0.95)


WEAR = {
    "edge_1": (0, 0, 1, 4), "edge_2": (1, 0, 1, 4), "loss_1": (2, 0, 2, 2), "loss_2": (4, 0, 2, 2), "litter": (6, 0, 2, 2),
    "crackle": (2, 2, 2, 2), "damp": (4, 2, 2, 2), "repair": (6, 2, 2, 2), "drift": (0, 4, 4, 1), "dust": (4, 4, 4, 1),
    "poster_1": (0, 5, 1, 2), "poster_2": (1, 5, 1, 2), "meter": (2, 5, 1, 1), "grille": (3, 5, 1, 1), "loss_3": (4, 5, 2, 2),
    "streak_1": (6, 5, 1, 3), "streak_2": (7, 5, 1, 3), "poster_3": (2, 6, 1, 2), "blotch": (3, 6, 1, 1), "joints": (3, 7, 3, 1),
}


def wear_sheet():
    """Traces of time. Most of them are light, so that every map can give them the color of its stone, sand or dust."""
    sheet = Sheet(WEAR, 930)
    y, x = np.mgrid[0:SIZE, 0:SIZE] / CELL
    soft, rough, crumbs = noise(931, 1.6, 2), noise(932, 0.9, 8), noise(933, 0.45, 30)
    long, tall = noise(934, 0.9, 6, 400, (1, 16)), noise(935, 1.1, 4, 200, (1, 5))

    def local(name):
        cell = sheet.cells[name]
        return cell, (crop(x, cell) - cell[0]) / cell[2], (crop(y, cell) - cell[1]) / cell[3], crop(soft, cell), crop(rough, cell), crop(crumbs, cell)

    def flat(value, alpha):
        value = np.asarray(value, dtype=float)
        value = np.broadcast_to(value / 255, (*alpha.shape, 3)) if value.ndim == 1 else value / 255
        return np.dstack([value, np.clip(alpha, 0, 1)])

    def rim(shape):
        """Light on the lower and shade on the upper edge of a hollow."""
        return np.clip(np.roll(shape, -3, 0) - np.roll(shape, 3, 0), -1, 1)

    # Broken corners: the corner of the wall is at the left side of the picture.
    for name, shift in (("edge_1", 0.0), ("edge_2", 0.35)):
        cell, u, v, s, r, c = local(name)
        reach = 0.16 + 0.34 * np.clip(crop(tall, cell) + shift * np.sin(v * 9), -0.6, 1) + 0.1 * r + 0.04 * c
        ends = smoothstep(0, 0.12, v) * smoothstep(0, 0.12, 1 - v)
        shape = 1 - smoothstep(-0.02, 0.03, u - reach * ends)
        tone = 206 + 22 * r + 14 * c + 46 * rim(shape)
        sheet.put(name, flat(np.dstack([tone, tone * 0.985, tone * 0.955]), shape * 0.97), rough=0.95)
    # Plaster that has come off, with courses of brick or rough stone behind it
    for name, seed, bricks in (("loss_1", 0.0, True), ("loss_2", 0.6, True), ("loss_3", 0.3, False)):
        cell, u, v, s, r, c = local(name)
        distance = np.hypot((u - 0.5) * (1 + seed * 0.5), v - 0.5) * 2 + 0.55 * s + 0.2 * r + 0.03 * c
        shape = (1 - smoothstep(0.6, 0.64, distance)) * (1 - smoothstep(0.86, 0.96, np.maximum(np.abs(u - 0.5), np.abs(v - 0.5)) * 2))
        if bricks:
            rows = 11
            row = np.floor(v * rows + 0.12 * s)
            fu, fv = (u * 4.2 + 0.5 * (row % 2) + 0.05 * r) % 1, (v * rows + 0.12 * s) % 1
            joint = np.minimum(np.minimum(fu, 1 - fu) * 1.0, np.minimum(fv, 1 - fv) * 0.42)
            body = smoothstep(0.03, 0.075, joint + 0.02 * c)
            number = np.floor(u * 4.2 + 0.5 * (row % 2)) * 7 + row * 13
            tone = 150 + 40 * np.modf(np.abs(np.sin(number * 12.9898) * 43758.5))[0] + 14 * r
            tone = tone * body + 118 * (1 - body) + 8 * c
        else:
            cells = np.abs(crop(noise(936, 0.9, 5, 26), cell))
            tone = 128 + 90 * smoothstep(0.03, 0.2, cells) + 18 * r + 8 * c
        inner = np.clip(blur(_wide(shape), 7)[:shape.shape[0], :shape.shape[1]], 0, 1)
        tone = tone * (0.62 + 0.38 * smoothstep(0.5, 1.0, inner)) + 40 * rim(shape)
        sheet.put(name, flat(np.dstack([tone, tone * 0.96, tone * 0.9]), shape), rough=0.95)
    cell, u, v, s, r, c = local("crackle")
    net = np.minimum(np.abs(crop(noise(937, 1.0, 5, 40), cell)), np.abs(crop(noise(938, 1.0, 5, 40), cell)))
    inside = 1 - smoothstep(0.5, 0.95, np.hypot(u - 0.5, v - 0.5) * 2 + 0.4 * s)
    sheet.put("crackle", flat((44, 36, 28), (1 - smoothstep(0.004, 0.018, net)) * 0.8 * inside), rough=0.95)
    cell, u, v, s, r, c = local("damp")
    distance = np.hypot(u - 0.5, v - 0.5) * 2 + 0.5 * s + 0.08 * r
    shape = 1 - smoothstep(0.25, 0.8, distance)
    sheet.put("damp", flat((34, 31, 27), shape * 0.62), rough=1 - 0.8 * smoothstep(0.2, 0.9, shape))
    # A place that was paved again, with smaller stones
    cell, u, v, s, r, c = local("repair")
    border = np.maximum(np.abs(u - 0.5), np.abs(v - 0.5)) * 2 + 0.08 * np.sin(np.floor(v * 9) * 2.4) + 0.02 * r
    row = np.floor(v * 9)
    fu, fv = (u * 9 + 0.5 * (row % 2) + 0.06 * r) % 1, (v * 9 + 0.05 * s) % 1
    body = smoothstep(0.05, 0.14, np.minimum(np.minimum(fu, 1 - fu), np.minimum(fv, 1 - fv)) + 0.02 * c)
    number = np.floor(u * 9 + 0.5 * (row % 2)) * 7 + row * 13
    tone = (138 + 60 * np.modf(np.abs(np.sin(number * 78.233) * 43758.5))[0] + 14 * r) * body + 84 * (1 - body)
    sheet.put("repair", flat(np.dstack([tone, tone * 0.97, tone * 0.91]), 1 - smoothstep(0.86, 0.9, border)), rough=0.85)
    for name, sharp in (("drift", 0.5), ("dust", 0.9)):
        cell, u, v, s, r, c = local(name)
        ends = smoothstep(0, 0.06, u) * smoothstep(0, 0.06, 1 - u)
        shape = smoothstep(0.25, 0.25 + sharp, v + 0.32 * s + 0.1 * r + 0.05 * c) * ends * smoothstep(0, 0.2, v)
        tone = 224 + 14 * r + 10 * c
        sheet.put(name, flat(np.dstack([tone, tone * 0.99, tone * 0.97]), shape * (1.0 if name == "drift" else 0.7)), rough=0.97)
    # Fallen leaves
    random = np.random.default_rng(94)
    canvas = Canvas(2, 2)
    for _ in range(120):
        a, b, turn, length = random.normal(0.5, 0.17), random.normal(0.5, 0.17), random.uniform(0, 6.28), random.uniform(0.025, 0.045)
        points = [(t * length, 0.3 * length * math.sin(math.pi * t)) for t in np.linspace(0, 1, 6)]
        points += [(p, -q) for p, q in reversed(points)]
        tone = random.uniform(0.65, 1.0)
        place = [(a + p * math.cos(turn) - q * math.sin(turn), b + p * math.sin(turn) + q * math.cos(turn)) for p, q in points]
        canvas.polygon(place, tuple(int(k * tone) for k in ((196, 150, 74), (168, 120, 58), (150, 146, 72))[int(random.integers(0, 3))]) + (255,))
    sheet.put("litter", canvas.result(), rough=0.9)
    posters(sheet)
    # Electricity meter and a small grille
    canvas = Canvas(1, 1)
    canvas.rectangle(0.14, 0.04, 0.86, 0.96, (150, 152, 148, 255), 0.05, (92, 94, 92, 255), 0.02)
    canvas.rectangle(0.24, 0.14, 0.76, 0.5, (34, 38, 40, 255), 0.03)
    canvas.rectangle(0.29, 0.2, 0.71, 0.32, (206, 204, 192, 255), 0.01)
    for i in range(5):
        canvas.rectangle(0.3 + i * 0.083, 0.215, 0.365 + i * 0.083, 0.305, (24, 26, 28, 255))
    canvas.circle(0.5, 0.41, 0.045, (170, 174, 176, 255))
    canvas.rectangle(0.3, 0.62, 0.44, 0.82, (62, 66, 68, 255), 0.02)
    canvas.rectangle(0.56, 0.62, 0.7, 0.82, (150, 48, 40, 255), 0.02)
    sheet.put("meter", canvas.result(), rough=0.45)
    canvas = Canvas(1, 1)
    canvas.rectangle(0.04, 0.04, 0.96, 0.96, (112, 108, 100, 255), 0.02)
    for i in range(6):
        for k in range(6):
            canvas.rectangle(0.11 + i * 0.135, 0.11 + k * 0.135, 0.2 + i * 0.135, 0.2 + k * 0.135, (18, 17, 16, 255), 0.01)
    sheet.put("grille", canvas.result(), rough=0.7, metal=0.4)
    for name in ("streak_1", "streak_2"):
        cell, u, v, s, r, c = local(name)
        reach = 0.52 + 0.48 * crop(long, cell)
        shape = smoothstep(v * 1.05 - 0.15, v * 1.05 + 0.4, reach) * smoothstep(0.0, 0.25, u) * smoothstep(0.0, 0.25, 1 - u) * (1 - v) ** 0.4
        sheet.put(name, flat((52, 45, 36), shape * (0.62 + 0.15 * r)), rough=0.9)
    cell, u, v, s, r, c = local("blotch")
    sheet.put("blotch", flat((215, 212, 205), (1 - smoothstep(0.35, 0.8, np.hypot(u - 0.5, v - 0.5) * 2 + 0.5 * s + 0.2 * r)) * 0.7), rough=0.95)
    # Weeds and moss along a joint
    cell, u, v, s, r, c = local("joints")
    shape = smoothstep(0.45, 0.8, 1 - np.abs(v - 0.6) * 2.4 + 0.5 * r + 0.3 * s + 0.1 * c) * smoothstep(0, 0.1, u) * smoothstep(0, 0.1, 1 - u) * smoothstep(0, 0.15, v) * smoothstep(0, 0.15, 1 - v)
    sheet.put("joints", flat(np.dstack([92 + 30 * c, 108 + 30 * c, 54 + 14 * c]), shape * 0.9), rough=0.95)
    return sheet.pictures()


def _wide(shape):
    """The blur works on whole sheets."""
    result = np.zeros((SIZE, SIZE))
    result[:shape.shape[0], :shape.shape[1]] = shape
    return result


def posters(sheet):
    """Faded pictures without any writing: a sun over the sea, a fish, a jar with a branch."""
    random = np.random.default_rng(95)
    for number, name in enumerate(("poster_1", "poster_2", "poster_3")):
        c = Canvas(1, 2, ((226, 214, 186, 255), (206, 220, 214, 255), (234, 222, 200, 255))[number])
        if number == 0:
            c.rectangle(0.08, 0.1, 0.92, 1.9, (238, 172, 96, 255))
            c.circle(0.5, 0.78, 0.27, (244, 226, 170, 255))
            for i in range(6):
                points = [(0.08 + 0.84 * t, 1.1 + i * 0.14 + 0.03 * math.sin(t * 9 + i)) for t in np.linspace(0, 1, 24)]
                c.polygon(points + [(0.92, 1.9), (0.08, 1.9)], ((64, 132, 150, 255), (48, 108, 132, 255))[i % 2])
        elif number == 1:
            c.rectangle(0.08, 0.1, 0.92, 1.9, (74, 124, 142, 255))
            for i, y in enumerate((0.5, 1.0, 1.5)):
                body = [(0.2 + 0.46 * t, y + 0.13 * math.sin(math.pi * t) * s) for s, way in ((1, 1), (-1, -1)) for t in np.linspace(0, 1, 12)[::way]]
                c.polygon(body, ((236, 214, 168, 255), (222, 120, 84, 255), (236, 214, 168, 255))[i])
                c.polygon([(0.63, y), (0.82, y - 0.12), (0.78, y), (0.82, y + 0.12)], ((236, 214, 168, 255), (222, 120, 84, 255), (236, 214, 168, 255))[i])
                c.circle(0.3, y - 0.03, 0.02, (40, 60, 70, 255))
        else:
            c.rectangle(0.08, 0.1, 0.92, 1.9, (204, 132, 92, 255))
            c.polygon([(0.4, 1.0), (0.6, 1.0), (0.74, 1.3), (0.62, 1.7), (0.38, 1.7), (0.26, 1.3)], (240, 224, 192, 255))
            for i in range(7):
                x, y = 0.5 + 0.2 * math.sin(i * 1.3), 0.95 - i * 0.1
                c.line([(0.5, 1.0), (x, y)], 0.014, (84, 92, 58, 255))
                c.circle(x, y, 0.045, (104, 116, 70, 255))
        picture = c.result()
        # Bleached by the sun, a corner torn off
        picture[..., :3] = picture[..., :3] * 0.72 + 0.2
        v, u = np.mgrid[0:picture.shape[0], 0:picture.shape[1]] / CELL
        tear = u + v * 0.9 - 0.35 - 0.12 * np.sin(u * 13 + number) + (number == 1) * 0.4
        picture[..., 3] *= smoothstep(0.0, 0.03, tear) * smoothstep(0, 0.03, 2.6 - (1 - u) - v * 0.9 - 0.1 * random.random())
        sheet.put(name, picture, 0.12, 0.85)


def twig():
    """Picture of a small branch with many leaves, cut out by its transparency. Almost white, the plants bring their color."""
    size = 512
    random = np.random.default_rng(77)
    image = Image.new("RGBA", (size * 2, size * 2), (150, 158, 120, 0))
    draw = ImageDraw.Draw(image)

    def leaf(x, y, angle, length, tone):
        side, points = length * 0.27, []
        for t in np.linspace(0, 1, 9):
            points.append((t * length, side * math.sin(math.pi * t ** 0.8)))
        outline = points + [(a, -b) for a, b in reversed(points)]
        c, s = math.cos(angle), math.sin(angle)
        turn = [(x + a * c - b * s, y + a * s + b * c) for a, b in outline]
        base = np.array((206, 226, 168)) * tone + np.array((14, 4, -10)) * random.uniform(-1, 1)
        draw.polygon(turn, fill=(*np.clip(base, 0, 255).astype(int), 255))
        # One half lies in the shade of the other
        half = points + [(length, 0), (0, 0)]
        draw.polygon([(x + a * c - b * s, y + a * s + b * c) for a, b in half], fill=(*np.clip(base * 0.86, 0, 255).astype(int), 255))
        draw.line([(x, y), (x + length * 0.94 * c, y + length * 0.94 * s)], fill=(*np.clip(base * 1.12, 0, 255).astype(int), 255), width=3)

    # A thin branch from the lower edge with side twigs. Between the leaves one looks through.
    def stem(x, y, angle, length, width, depth, tone):
        points = [(x, y)]
        for _ in range(8):
            angle += random.uniform(-0.13, 0.13)
            x, y = x + math.cos(angle) * length / 8, y + math.sin(angle) * length / 8
            points.append((x, y))
        draw.line(points, fill=(118, 100, 76, 255), width=width)
        for i, (px, py) in enumerate(points[1:], 1):
            if depth and i in (2, 3, 4, 5, 6, 7):
                side = 1 if i % 2 else -1
                stem(px, py, angle + side * random.uniform(0.6, 1.0), length * random.uniform(0.42, 0.6) * (1.1 - 0.06 * i), 4, depth - 1, tone)
            elif not depth or i > 6:
                for s in (-1, 1):
                    if random.random() < 0.86:
                        leaf(px, py, angle + s * random.uniform(0.35, 1.2), random.uniform(62, 98), tone * random.uniform(0.8, 1.1))
        leaf(x, y, angle, random.uniform(70, 100), tone)

    for angle, length, tone in ((-1.95, 640, 0.66), (-1.2, 640, 0.72), (-1.57, 860, 0.98)):
        stem(size, size * 1.93, angle, length, 9, 1, tone)
    return image.resize((size, size), Image.LANCZOS)


def sheets():
    """Returns color and orm of the markings, then color and orm of the decals."""
    markings = Sheet(MARKINGS, 700)
    markings.put("a", letter_a(), 0.42)
    markings.put("b", letter_b(), 0.42)
    markings.put("arrow", arrow(), 0.4)
    markings.put("hazard", hazard(), 0.35)
    markings.put("line", np.ones((CELL, CELL * 6, 4)), 0.5)
    for number in range(1, 9):
        markings.put(str(number), digit(number), 0.3)
    decals = Sheet(DECALS, 800)
    natural(decals)
    for name in ("voltage", "warning", "hot"):
        decals.put(name, triangle_sign(name), 0.05, 0.45)
    for name in ("helmet", "no_fire", "no_entry"):
        decals.put(name, round_sign(name), 0.05, 0.45)
    for name in ("exit", "extinguisher"):
        decals.put(name, square_sign(name), 0.05, 0.45)
    gauge_picture = Canvas(1, 1)
    gauge(gauge_picture, 0.5, 0.5, 0.48, 0.4)
    decals.put("gauge", gauge_picture.result(), rough=0.25)
    for name, picture, rough, metal in (("panel", panel(), 0.45, 0), ("switches", switches(), 0.45, 0), ("screen", screen(), 0.15, 0), ("keypad", keypad(), 0.4, 0),
                                        ("louvre", louvre(), 0.5, 0.3), ("drain", drain(), 0.55, 0.6), ("manhole", manhole(), 0.6, 0.6)):
        decals.put(name, picture, rough=rough, metal=metal)
    return (*markings.pictures(), *decals.pictures())


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for name, picture in zip(("markings", "markings_orm", "decals", "decals_orm"), sheets()):
        picture.save(os.path.join(sys.argv[1], f"{name}.png"))
