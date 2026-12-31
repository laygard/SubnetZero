"""Parts that several maps share: walls with details, doors, windows, pipes, paint on the ground, dirt, shade and checks.

The scripts of the maps import everything from here. All of them add to the same mesh.
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decals  # noqa: E402
import window_sheet  # noqa: E402
from geometry import WHITE, Mesh, linear, unit  # noqa: E402,F401

REACH = 0.15  # how far a part may stand out from the collision where a player can get

HIGH = 3.1  # above this height parts may stand out, if there is nothing nearby to climb on

BRICK, CONCRETE, PLASTER, CLADDING, METAL = "base:brick", "base:concrete", "base:plaster", "base:cladding", "base:metal"

FLOOR, ASPHALT, WOOD, BOARDS = "base:floor", "base:asphalt", "base:crate", "base:boards"

STEEL, DARK, BLACK, GALVANIZED = (120, 124, 128), (70, 74, 78), (38, 40, 42), (176, 180, 182)

GREEN, BLUE, RED, YELLOW, OCHRE = (122, 150, 128), (92, 126, 164), (172, 74, 58), (222, 172, 40), (176, 132, 70)

CREAM, GREY = (222, 214, 192), (188, 190, 188)

MARK_YELLOW, MARK_WHITE = (232, 180, 40), (225, 225, 218)

random = np.random.default_rng(4)

mesh = Mesh()


class Face:
    """One upright side of a box. Places are given as (world coordinate along the wall, height, distance from the wall)."""

    def __init__(self, low, high, side):
        self.axis, self.sign = {"x": 0, "z": 2}[side[1]], 1 if side[0] == "+" else -1
        self.along = 2 - self.axis
        self.plane = high[self.axis] if self.sign > 0 else low[self.axis]
        self.start, self.end = low[self.along], high[self.along]
        self.bottom, self.top = low[1], high[1]
        self.normal = np.zeros(3)
        self.normal[self.axis] = self.sign
        self.right = np.cross((0, 1, 0), self.normal)
        # Points to the right on the screen when the world coordinate grows.
        self.way = 1 if self.right[self.along] > 0 else -1

    def point(self, along, y, out=0.0):
        result = np.zeros(3)
        result[self.axis], result[1], result[self.along] = self.plane + out * self.sign, y, along
        return result

    def box(self, a0, y0, a1, y1, out0, out1, material, tint=WHITE, bevel=0.01, step=None):
        # Nobody sees the cut edges of thin parts.
        bevel = bevel if bevel > 0.006 else 0
        mesh.box(self.point(a0, y0, out0), self.point(a1, y1, out1), material, tint, bevel, step, skip=(("-" if self.sign > 0 else "+") + "xyz"[self.axis],))

    def flat(self, a0, y0, a1, y1, out, material, tint=WHITE, step=None):
        a0, a1 = min(a0, a1), max(a0, a1)
        mesh.sheet(self.point(a0 if self.way > 0 else a1, y0, out), self.right, (0, 1, 0), a1 - a0, y1 - y0, material, tint, step)

    def decal(self, name, along, y, width, height, tint=WHITE, alpha=1.0, out=0.006, flip=False, sheet="decals"):
        """The middle of the picture is at (along, y)."""
        u0, v0, u1, v1 = decals.window(SHEETS[sheet], name)
        origin = self.point(along, y - height / 2, out) - self.right * width / 2
        mesh.sheet(origin, self.right, (0, 1, 0), width, height, sheet, tint, uv=(u1, v0, u0, v1) if flip else (u0, v0, u1, v1), alpha=alpha)

    def curtain(self, a0, y0, a1, y1, out, tint):
        """Curtain in a window, with folds and as dark as a room makes it. A bright and flat one looks like a white patch."""
        a0, a1 = min(a0, a1), max(a0, a1)
        count = max(2, round((a1 - a0) / 0.06))
        for i in range(count):
            self.flat(a0 + (a1 - a0) * i / count, y0, a0 + (a1 - a0) * (i + 1) / count, y1, out, "cloth", shade(tint, 0.34 if i % 2 else 0.46))

    def picture(self, name, along, y, width, height, tint=WHITE, out=0.03, flip=False):
        """Whole window, shutter or door as a picture, see window_sheet.py. y is the lower edge, and the size is the one of the opening."""
        if name in ("shutter", "closed", "door", "door_glass"):
            grow, below, above = 0, 0, 0
        elif name.startswith("flat"):
            grow, below, above = 0.0976 / 2, 0.0667, 0.0667
        else:
            grow, below, above = 0.1111, 0.0741, 0.1481
        a0, a1 = along - width * (0.5 + grow), along + width * (0.5 + grow)
        # Little opacity tells the game that this is a picture and no glass that breaks, and which windows are lit at night.
        light = 0 if name in ("shutter", "closed", "door", "door_glass") else 0.1 + 0.3 * float(np.modf(abs(math.sin(along * 12.9 + y * 78.2 + self.plane * 37.7)) * 43758.5)[0])
        mesh.sheet(self.point(a0 if self.way > 0 else a1, y - height * below, out), self.right, (0, 1, 0), a1 - a0, height * (1 + below + above), "window", tint, uv=window_sheet.place(name, flip), alpha=light)

    def shutter_wing(self, hinge, end, y, height, out, angle, tint, material, thick=0.034):
        """Wing of a shutter: a board whose front is the picture with slats and iron bands. angle: how far it stands away from the wall."""
        way, wide = 1 if end > hinge else -1, abs(end - hinge)
        c, s = math.cos(angle), math.sin(angle)
        side = np.array([1.0 if i == self.along else 0.0 for i in range(3)]) * way

        def at(along, up, depth):
            return self.point(hinge + way * (along * c - depth * s), y + up, out + along * s + depth * c)

        front, outer = self.normal * c - side * s, side * c + self.normal * s
        rim = [at(a, b, d) for d in (0, thick) for a, b in ((0, 0), (wide, 0), (wide, height), (0, height))]
        for i, normal in enumerate(((0, -1, 0), outer, (0, 1, 0), -outer)):
            k = (i + 1) % 4
            mesh.add(material, [rim[i], rim[k], rim[k + 4], rim[i + 4]], [normal] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, 0.88))
        if angle or out > 0.06:
            # Otherwise the wall or the window right behind it hides its back.
            mesh.add(material, rim[:4], [-front] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, 0.8))
        # The iron bands are at the left edge of the picture. No opacity: this is no glass.
        u0, v0, u1, v1 = window_sheet.place("shutter")
        mesh.add("window", rim[4:], [front] * 4, [[0, 1, 2], [0, 2, 3]], tint, uv=[(u0, v1), (u1, v1), (u1, v0), (u0, v0)], alpha=0)

    def picture_glass(self, name, along, y, width, height, tint, out=0.036, flip=False):
        """Real glass in front of the dark panes of a picture, so that they break like all others."""
        low, high = {"clear": (0.065, 0.955), "blind": (0.065, 0.4), "lace": (0.6, 0.955), "ajar": (0.065, 0.955)}[name]
        for side in (-1, 1) if name != "ajar" else (-1 if (self.way < 0) != flip else 1,):
            a, b = sorted((along + side * width * 0.05, along + side * width * 0.438))
            self.flat(a, y + height * low, b, y + height * high, out, "window", shade(tint, random.uniform(0.7, 1.3)))

    def mark(self, name, along, y, width, height, tint=MARK_WHITE, alpha=0.95, out=0.007, flip=False):
        self.decal(name, along, y, width, height, tint, alpha, out, flip, "markings")

    def stripes(self, a0, a1, y, height, out=0.007):
        """Warning stripes, as long as needed."""
        length = height * 6
        count = max(1, round((a1 - a0) / length))
        for i in range(count):
            self.mark("hazard", a0 + (i + 0.5) * (a1 - a0) / count, y, (a1 - a0) / count, height, WHITE, 1, out)

    def dirt(self, a0, a1, y, height=0.55, alpha=0.85, out=0.005):
        """Splashes from the ground."""
        count = max(1, round((a1 - a0) / 2.2))
        for i in range(count):
            self.decal("dirt", a0 + (i + 0.5) * (a1 - a0) / count, y + height / 2, (a1 - a0) / count, height, alpha=alpha * random.uniform(0.7, 1), out=out, flip=random.random() < 0.5)

    def tube(self, points, radius, tint=STEEL, clamps=0.0, **more):
        mesh.tube([self.point(*p) for p in points], radius, METAL, tint, **more)
        for (a, y, out), (b, z, _) in zip(points, points[1:]) if clamps else ():
            for h in np.arange(min(y, z) + clamps / 2, max(y, z), clamps) if abs(a - b) < 1e-6 else ():
                self.box(a - radius * 1.7, h, a + radius * 1.7, h + 0.045, 0, out + radius * 1.15, METAL, DARK, 0.004)

# Boxes that are not part of the model of the map: (low, high)
FURNISHED = []


def shade(tint, factor):
    return tuple(min(255, v * factor) for v in tint)


def keep(first=-1, hidden=False):
    """The pieces from this number on stay whole, although parts of them lie inside of a body: they close gaps one can look into.

    hidden: seen only through such a gap, so they need no fine net for light and stains.
    """
    for piece in mesh.pieces[first:]:
        piece["keep"], piece["coarse"] = True, hidden


def skirt(face, top, bottom, tints, random, steps=2):
    """Striped cloth in soft folds in front of a table, from its edge down to the ground."""
    count = max(2, round((face.end - face.start) / 0.32))
    for i in range(count):
        points, normals = [], []
        for j in range(steps + 1):
            share = j / steps
            a = face.start + (face.end - face.start) * (i + share) / count
            swing, slope = math.sin(math.pi * share), math.cos(math.pi * share) * 0.3
            for y, out in ((top, 0.012 + 0.018 * swing), (bottom - 0.03 * swing, 0.02 + 0.035 * swing)):
                points.append(face.point(a, y, out))
                normals.append(face.normal - face.right * slope * face.way)
        faces = [corner for j in range(0, 2 * steps, 2) for corner in ([j, j + 2, j + 3], [j, j + 3, j + 1])]
        mesh.add("cloth", points, normals, faces, shade(tints[i % 2], random.uniform(0.86, 0.98)))


def around(low, high):
    return [Face(low, high, side) for side in ("-x", "+x", "-z", "+z")]

# Pictures on the ground lie on top of each other in this order.
SHEETS = {"decals": decals.DECALS, "markings": decals.MARKINGS, "wear": decals.WEAR}
LAYERS = {"repair": 0.002, "damp": 0.003, "drift": 0.004, "dust": 0.004, "litter": 0.007, "joints": 0.005, "crackle": 0.003, "blotch": 0.003, "patch": 0.002, "grime": 0.003, "tyres": 0.004, "dirt": 0.004, "oil": 0.005, "crack": 0.005, "manhole": 0.006, "drain": 0.006, "puddle": 0.006}


def ground(name, x, z, width, height, yaw=0.0, y=0.0, tint=WHITE, alpha=1.0, sheet="decals", flip=False, uv=None):
    """Picture on the ground. Without yaw its upper side points to the north (-z)."""
    angle = math.radians(yaw)
    right, up = np.array((math.cos(angle), 0, math.sin(angle))), np.array((math.sin(angle), 0, -math.cos(angle)))
    u0, v0, u1, v1 = uv or decals.window(SHEETS[sheet], name)
    layer = LAYERS.get(name, 0.007) + 0.001 * random.random()
    mesh.sheet(np.array((x, y + layer, z)) - right * width / 2 - up * height / 2, right, up, width, height, sheet, tint,
               uv=(u1, v0, u0, v1) if flip else (u0, v0, u1, v1), alpha=alpha)


def line(a, b, width=0.12, tint=MARK_WHITE, y=0.0, alpha=0.9):
    """Painted line. Every piece shows another part of the worn paint."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    length = np.linalg.norm(b - a)
    count = max(1, math.ceil(length / 2.4))
    u0, v0, u1, v1 = decals.window(decals.MARKINGS, "line")
    share = min(1.0, width / 0.4)
    yaw = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
    for i in range(count):
        place = a + (b - a) * (i + 0.5) / count
        top = v0 + (v1 - v0) * (1 - share) * random.random()
        ground("line", place[0], place[1], length / count, width, yaw, y, tint, alpha, "markings", uv=(u0, top, u0 + (u1 - u0) * length / count / 2.4, top + (v1 - v0) * share))


def frame_lines(x0, z0, x1, z1, width, tint, y=0.0):
    half = width / 2
    for a, b in (((x0, z0 + half), (x1, z0 + half)), ((x0, z1 - half), (x1, z1 - half)), ((x0 + half, z0 + width), (x0 + half, z1 - width)), ((x1 - half, z0 + width), (x1 - half, z1 - width))):
        line(a, b, width, tint, y)


def hazard_ground(a, b, width, y=0.0):
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    length = np.linalg.norm(b - a)
    count = max(1, round(length / (width * 6)))
    for i in range(count):
        place = a + (b - a) * (i + 0.5) / count
        ground("hazard", place[0], place[1], length / count, width, math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])), y, sheet="markings")


def door(face, along, width=1.1, height=2.15, base=0.0, tint=GREEN, sign="exit", lamp=True, double=False):
    face.box(along - width / 2 - 0.09, base, along + width / 2 + 0.09, base + height + 0.09, -0.05, 0.05, METAL, DARK, 0.008)
    leaves = [(along - width / 2, along), (along, along + width / 2)] if double else [(along - width / 2, along + width / 2)]
    for i, (a, b) in enumerate(leaves):
        face.box(a + 0.008, base + 0.02, b - 0.008, base + height, 0.0, 0.066, METAL, tint, 0.006)
        face.box(a + 0.08, base + 0.12, b - 0.08, base + 0.42, 0.05, 0.072, METAL, GALVANIZED, 0.003)
        for y0, y1 in ((0.55, 0.95), (1.3, height - 0.15)):
            face.box(a + 0.12, base + y0, b - 0.12, base + y1, 0.05, 0.073, METAL, shade(tint, 0.86), 0.006)
        handle = b - 0.1 if i == 0 else a + 0.1
        face.box(handle - 0.025, base + 0.98, handle + 0.025, base + 1.18, 0.05, 0.078, METAL, DARK, 0.004)
        face.box(handle - (0.13 if i == 0 else -0.02), base + 1.09, handle + (0.02 if i == 0 else 0.13), base + 1.115, 0.08, 0.1, METAL, GALVANIZED, 0.004)
    if sign:
        face.decal(sign, along, base + height + 0.36, 0.38, 0.38)
    if lamp:
        wall_lamp(face, along, base + height + 0.75, 0.1)
    face.decal("dirt", along, base + 0.2, width, 0.4, alpha=0.6, out=0.0735)


def wall_lamp(face, along, y, depth=0.12, width=0.5):
    face.box(along - width / 2, y - 0.06, along + width / 2, y + 0.08, -0.01, depth, METAL, DARK, 0.012)
    face.box(along - width / 2 + 0.03, y - 0.085, along + width / 2 - 0.03, y - 0.055, 0.015, depth - 0.02, "lamp", WHITE, 0.008)


def flood_light(face, along, y):
    """Large lamp on an arm, only for places out of reach."""
    face.box(along - 0.09, y - 0.12, along + 0.09, y + 0.3, -0.01, 0.03, METAL, DARK, 0.006)
    face.tube([(along, y + 0.2, 0.02), (along, y + 0.35, 0.35), (along, y + 0.18, 0.7)], 0.03, DARK, sides=6)
    face.box(along - 0.26, y + 0.04, along + 0.26, y + 0.18, 0.42, 0.92, METAL, DARK, 0.02)
    face.box(along - 0.21, y + 0.015, along + 0.21, y + 0.045, 0.47, 0.87, "lamp", WHITE, 0.006)


def broken_pane(face, a0, y0, a1, y1, out):
    """Dark hole with a few sharp pieces of glass left in the frame."""
    face.flat(a0, y0, a1, y1, out, "cloth", (13, 13, 14))
    wide, high = a1 - a0, y1 - y0
    for a, y, u, v in ((a0, y0, 1, 1), (a1, y0, -1, 1), (a1, y1, -1, -1), (a0, y1, 1, -1)):
        if random.random() < 0.7:
            p, q = random.uniform(0.25, 0.75), random.uniform(0.2, 0.7)
            points = [face.point(a, y, out + 0.004), face.point(a + u * wide * p, y, out + 0.004), face.point(a, y + v * high * q, out + 0.004)]
            mesh.add("window", points, np.tile(face.normal, (3, 1)), [[0, 1, 2]], shade((128, 142, 148), random.uniform(0.7, 1.4)))


def window(face, along, width, y0, y1, columns=3, rows=3, lit=0.12, frame=DARK, back=0.0, sill=True, broken=0.0):
    """Factory window with many small panes. back is how far the wall lies behind the edge of the collision, broken the share of missing panes."""
    base = -back
    face.box(along - width / 2 - 0.1, y1, along + width / 2 + 0.1, y1 + 0.22, base, 0.03, CONCRETE, (225, 222, 215), 0.012)
    if sill:
        face.box(along - width / 2 - 0.1, y0 - 0.1, along + width / 2 + 0.1, y0, base, 0.07, CONCRETE, (225, 222, 215), 0.012)
        for _ in range(2):
            face.decal(str(random.choice(["leak_1", "leak_2"])), along + random.uniform(-0.5, 0.5) * width, y0 - 0.65, 0.6, 1.1, alpha=random.uniform(0.4, 0.8), out=base + 0.006)
    for a in (along - width / 2, along + width / 2 - 0.06):
        face.box(a, y0, a + 0.06, y1, base, 0.03, METAL, frame, 0.006)
    for y in (y0, y1 - 0.06):
        face.box(along - width / 2, y, along + width / 2, y + 0.06, base, 0.028, METAL, frame, 0.006)
    lit = 0.8 if random.random() < lit else 0
    for i in range(columns):
        for j in range(rows):
            a, b = (along - width / 2 + width * k / columns for k in (i, i + 1))
            c, d = (y0 + (y1 - y0) * k / rows for k in (j, j + 1))
            kind = random.random()
            if broken and random.random() < broken:
                broken_pane(face, a, c, b, d, base + 0.008)
            elif kind < lit:
                face.flat(a, c, b, d, base + 0.008, "glow", WHITE)
            else:
                value = random.uniform(0.55, 1.0) if kind < 0.93 else 1.7
                face.flat(a, c, b, d, base + 0.008, "window", tuple(np.clip(np.array((128, 142, 148)) * value, 0, 255)))
    for i in range(1, columns):
        a = along - width / 2 + width * i / columns
        face.box(a - 0.018, y0, a + 0.018, y1, base, base + 0.05, METAL, frame, 0)
    for j in range(1, rows):
        y = y0 + (y1 - y0) * j / rows
        face.box(along - width / 2, y - 0.018, along + width / 2, y + 0.018, base, base + 0.045, METAL, frame, 0)


def shutter(face, along, width, height, number=None, tint=BLUE, base=0.0, back=0.04):
    """Roller door made of narrow slats."""
    for a in (along - width / 2 - 0.16, along + width / 2):
        face.box(a, base, a + 0.16, base + height, -back, 0.07, METAL, DARK, 0.01)
        face.mark("hazard", a + 0.08, base + 0.75, 0.15, 1.5, WHITE, 1, 0.075)
    count = round(height / 0.13)
    for i in range(count):
        y = base + height * i / count
        face.box(along - width / 2, y + 0.006, along + width / 2, y + height / count - 0.008, -back, 0.012, METAL, shade(tint, random.uniform(0.94, 1.0)), 0.012, 1.6)
    face.box(along - width / 2, base, along + width / 2, base + 0.12, -back, 0.035, METAL, DARK, 0.01)
    face.box(along - width / 2 - 0.2, base + height, along + width / 2 + 0.2, base + height + 0.42, -back, 0.12, METAL, shade(tint, 0.8), 0.03)
    if number:
        face.mark(number, along, base + height * 0.6, 0.75, 1.5, out=0.02)
    face.dirt(along - width / 2, along + width / 2, base + 0.12, 0.7, 0.8, 0.018)
    face.decal("keypad", along + width / 2 + 0.42, base + 1.35, 0.24, 0.24, out=0.02)


def louvre(face, along, y0, width, height, tint=GREY, back=0.04):
    face.box(along - width / 2 + 0.03, y0 + 0.03, along + width / 2 - 0.03, y0 + height - 0.03, -back, -0.01, METAL, BLACK, 0)
    for a0, z0, a1, z1 in ((along - width / 2, y0, along - width / 2 + 0.07, y0 + height), (along + width / 2 - 0.07, y0, along + width / 2, y0 + height),
                           (along - width / 2 + 0.07, y0, along + width / 2 - 0.07, y0 + 0.07), (along - width / 2 + 0.07, y0 + height - 0.07, along + width / 2 - 0.07, y0 + height)):
        face.box(a0, z0, a1, z1, -back, 0.05, METAL, tint, 0.008)
    count = round((height - 0.14) / 0.11)
    for i in range(count):
        y = y0 + 0.07 + (i + 0.5) * (height - 0.14) / count
        a, b = face.point(along - width / 2 + 0.07, y, 0.0), face.point(along + width / 2 - 0.07, y, 0.0)
        up, out = np.array((0, 0.05, 0)), face.normal * 0.022
        normal = unit(np.array((0, 0.45, 0)) + face.normal)
        mesh.add(METAL, [a - up + out, b - up + out, b + up - out, a + up - out], np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], shade(tint, 0.92))


def downpipe(face, along, bottom, top, out=0.07, tint=DARK):
    face.tube([(along, top, out), (along, bottom + 0.12, out)], 0.05, tint, clamps=1.7)
    face.box(along - 0.13, top - 0.02, along + 0.13, top + 0.22, -0.01, 0.12, METAL, tint, 0.01)


def cable_tray(face, a0, a1, y, out=0.0, cables=4):
    """Tray with cables on brackets. Fits below 13 cm."""
    face.box(a0, y, a1, y + 0.012, out, out + 0.12, METAL, GALVANIZED, 0)
    face.box(a0, y, a1, y + 0.06, out + 0.112, out + 0.12, METAL, GALVANIZED, 0)
    for i in range(cables):
        tint = ((52, 52, 54), (62, 60, 58), (150, 90, 40), (52, 52, 54), (70, 82, 100))[i % 5]
        d = out + 0.022 + i * 0.024
        points = [(a, y + 0.026 + 0.006 * math.sin(a * 1.7 + i), d) for a in np.linspace(a0, a1, max(2, round(abs(a1 - a0) / 2.4)))]
        mesh.tube([face.point(*p) for p in points], 0.012, METAL, tint, sides=4, bend=0)
    for a in np.arange(a0 + 0.4, a1, 1.6):
        face.box(a - 0.02, y - 0.1, a + 0.02, y, out, out + 0.11, METAL, DARK, 0)


def wall_pipes(face, a0, a1, y, tints, radius=0.09, gap=0.28, out=0.16, flanges=4.0):
    """Row of pipes one above the other, on brackets. Only out of reach."""
    for i, tint in enumerate(tints):
        face.tube([(a0, y + i * gap, out), (a1, y + i * gap, out)], radius, tint, sides=14, flanges=flanges, exact=True)
    for a in np.arange(a0 + 0.8, a1, 3.0):
        face.box(a - 0.04, y - 0.2, a + 0.04, y + gap * (len(tints) - 1) + 0.2, 0, 0.05, METAL, DARK, 0.006)
        for i in range(len(tints)):
            face.box(a - 0.035, y + i * gap - radius - 0.035, a + 0.035, y + i * gap - radius, 0, out + radius, METAL, DARK, 0.004)


def vent(x, y, z, radius=0.45, height=1.0, tint=GALVANIZED):
    mesh.lathe((x, y - 0.05, z), (0, 1, 0), [(0, radius), (height, radius), (height, radius * 1.5), (height + 0.12, radius * 1.55), (height + 0.4, radius * 0.5), (height + 0.42, 0.02)], METAL, tint, 16)


def stack(x, y, z, radius, height, tint=GALVANIZED, bands=None):
    mesh.lathe((x, y - 0.1, z), (0, 1, 0), [(0, radius * 1.25), (0.3, radius * 1.25), (0.5, radius), (height, radius), (height, radius * 1.08), (height + 0.15, radius * 1.08), (height + 0.15, radius * 0.85), (height - 0.3, radius * 0.8)], METAL, tint, 18)
    for h in np.arange(1.6, height, 1.8):
        mesh.lathe((x, y + h, z), (0, 1, 0), [(-0.05, radius * 1.06), (0.05, radius * 1.06)], METAL, bands or shade(tint, 0.75), 18)


def cooler(low, high, tint=GREY):
    """Air conditioner for a roof."""
    mesh.box(low, high, METAL, tint, 0.02, 1.0)
    for face in around(low, high):
        length = face.end - face.start
        for i in range(max(1, round(length / 1.0))):
            face.decal("louvre", face.start + (i + 0.5) * length / max(1, round(length / 1.0)), (low[1] + high[1]) / 2, 0.8, min(0.8, high[1] - low[1] - 0.2))
    count = max(1, round((high[0] - low[0]) / 1.3))
    for i in range(count):
        x = low[0] + (i + 0.5) * (high[0] - low[0]) / count
        mesh.lathe((x, high[1], (low[2] + high[2]) / 2), (0, 1, 0), [(0, 0.45), (0.16, 0.45), (0.16, 0.38), (0.02, 0.36)], METAL, DARK, 16)


def railing(points, y, sides=6):
    for h in (0.55, 1.05):
        mesh.tube([(x, y + h, z) for x, z in points], 0.022, METAL, YELLOW, sides=sides, bend=0.05)
    for (x0, z0), (x1, z1) in zip(points, points[1:]):
        count = max(1, round(math.hypot(x1 - x0, z1 - z0) / 1.5))
        for i in range(count + 1):
            x, z = x0 + (x1 - x0) * i / count, z0 + (z1 - z0) * i / count
            mesh.rod((x, y, z), (x, y + 1.05, z), 0.022, METAL, YELLOW, sides, False)


def tank(a, b, radius, tint):
    """Lying tank with round ends on saddles."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    length = np.linalg.norm(b - a)
    profile = [(-radius * 0.35, 0.02), (-radius * 0.28, radius * 0.45), (-radius * 0.12, radius * 0.82), (0, radius), (length, radius), (length + radius * 0.12, radius * 0.82), (length + radius * 0.28, radius * 0.45), (length + radius * 0.35, 0.02)]
    mesh.lathe(a, b - a, profile, METAL, tint, 22)
    for share in (0.2, 0.8):
        c = a + (b - a) * share
        mesh.box(c - (radius * 0.8, radius * 1.25, 0.15), c + (radius * 0.8, -radius * 0.55, 0.15), CONCRETE)
        mesh.lathe(c, b - a, [(-0.05, radius * 1.02), (0.05, radius * 1.02)], METAL, DARK, 22)


def wooden_crate(low, high, tint=(240, 232, 220), braces=True):
    """Crate made of boards with a frame and diagonal braces."""
    size = high - low
    board = 0.03
    mesh.box(low + board, high - board, WOOD, tint, 0.004, 0.7)
    beam = 0.085 if size.min() < 1.0 else 0.11
    dark = shade(tint, 0.9)
    for face in around(low, high):
        # A little shorter, so that no two boards share a surface
        a0, a1 = face.start + 0.004, face.end - 0.004
        for a in (a0, a1 - beam):
            face.box(a, low[1], a + beam, high[1] - 0.004, -board, 0, WOOD, dark, 0.006)
        for y in (low[1], high[1] - beam - 0.004):
            face.box(a0 + beam, y, a1 - beam, y + beam, -board, 0, WOOD, dark, 0.006)
        if braces:
            p, q = face.point(a0 + beam * 0.8, low[1] + beam * 0.8, -0.01), face.point(a1 - beam * 0.8, high[1] - beam * 0.8, -0.01)
            across = unit(np.cross(q - p, face.normal)) * beam / 2
            points = [p - across, q - across, q + across, p + across]
            mesh.add(WOOD, points, np.tile(face.normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], shade(tint, 0.76))
            for side in (-1, 1):
                edge = [p + across * side, q + across * side, q + across * side - face.normal * 0.02, p + across * side - face.normal * 0.02]
                mesh.add(WOOD, edge, np.tile(unit(across) * side, (4, 1)), [[0, 1, 2], [0, 2, 3]], shade(tint, 0.6))
        for a in (a0 + 0.05, a1 - 0.05):
            for y in (low[1] + 0.05, high[1] - 0.05):
                face.box(a - 0.05, y - 0.05, a + 0.05, y + 0.05, 0, 0.006, METAL, STEEL, 0)
        face.decal("grime", (a0 + a1) / 2, (low[1] + high[1]) / 2, size.min() * 0.95, size.min() * 0.95, alpha=0.35, out=-0.004)
    for z in (low[2], high[2] - beam):
        mesh.box((low[0], high[1] - board, z), (high[0], high[1], z + beam), WOOD, dark, 0.006)
    for x in (low[0], high[0] - beam):
        mesh.box((x, high[1] - board, low[2] + beam), (x + beam, high[1], high[2] - beam), WOOD, dark, 0.006)


def steel_crate(low, high, tint=BLUE):
    """Transport box of steel with ribs and a lid."""
    size = high - low
    mesh.box(low + 0.03, high - (0.03, 0.02, 0.03), METAL, tint, 0.01, 0.7)
    mesh.box((low[0], high[1] - 0.14, low[2]), high, METAL, shade(tint, 0.88), 0.02, 0.7)
    mesh.box(low, (high[0], low[1] + 0.1, high[2]), METAL, DARK, 0.015)
    for face in around(low, high):
        for a in (face.start + 0.004, face.end - 0.084):
            face.box(a, low[1] + 0.1, a + 0.08, high[1] - 0.14, -0.03, 0, METAL, shade(tint, 0.88), 0.01)
        count = max(1, round((face.end - face.start) / 0.45))
        for i in range(1, count):
            a = face.start + (face.end - face.start) * i / count
            face.box(a - 0.04, low[1] + 0.1, a + 0.04, high[1] - 0.14, -0.03, -0.006, METAL, shade(tint, 0.94), 0.01)
        if face.axis == 2:
            for a in (face.start + size[0] * 0.3, face.start + size[0] * 0.7):
                face.box(a - 0.04, high[1] - 0.26, a + 0.04, high[1] - 0.06, -0.01, 0.012, METAL, GALVANIZED, 0.004)
        face.decal("rust_2", (face.start + face.end) / 2 + random.uniform(-0.2, 0.2), high[1] - 0.14 - size[1] * 0.3, (face.end - face.start) * 0.7, size[1] * 0.6, alpha=0.5, out=-0.003)


def soft_noise(points, size, seed):
    """Smooth random values from -1 to 1 in space."""
    table = np.random.default_rng(seed).random((32, 32, 32)) * 2 - 1
    p = points / size
    cell = np.floor(p).astype(int)
    t = p - cell
    t = t * t * (3 - 2 * t)
    result = 0
    for x in (0, 1):
        for y in (0, 1):
            for z in (0, 1):
                weight = np.prod(np.where((x, y, z), t, 1 - t), axis=1)
                result = result + weight * table[(cell[:, 0] + x) % 32, (cell[:, 1] + y) % 32, (cell[:, 2] + z) % 32]
    return result

FLAT = ("decals", "markings", "wear", "scars", "pane", "lamp", "glow", "led", "monitor", "window", "water")


def shade_corners(rays=28, distance=2.2):
    """Darkens every vertex by what stands around it, and adds large, soft differences in color."""
    import bpy  # noqa: F401  (makes mathutils available)
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    solid = [p for p in mesh.pieces if p["material"] not in FLAT]
    offsets = np.cumsum([0] + [len(p["positions"]) for p in solid])
    tree = BVHTree.FromPolygons(np.concatenate([p["positions"] for p in solid]).tolist(), np.concatenate([p["faces"] + o for p, o in zip(solid, offsets)]).tolist())
    numbers = np.arange(rays) + 0.5
    height, turn = np.sqrt(1 - numbers / rays), numbers * math.pi * (3 - math.sqrt(5))
    flat = np.sqrt(numbers / rays)
    directions = np.stack([flat * np.cos(turn), flat * np.sin(turn), height], 1)
    known = {}
    for piece in mesh.pieces:
        if piece["material"] in ("pane", "lamp", "glow", "led", "monitor", "water"):
            continue
        reach = distance * (3 if piece["group"] == "far" else 1)
        light = np.empty(len(piece["positions"]))
        for i, (position, normal) in enumerate(zip(piece["positions"], piece["normals"])):
            key = (*np.round(position, 3), *np.round(normal, 1))
            value = known.get(key)
            if value is None:
                normal = unit(normal)
                side = unit(np.cross(normal, (0, 1, 0) if abs(normal[1]) < 0.9 else (1, 0, 0)))
                start = Vector(position + normal * 0.03)
                hidden = 0.0
                for ray in directions @ np.stack([side, np.cross(normal, side), normal]):
                    hit = tree.ray_cast(start, Vector(ray), reach)[3]
                    if hit is not None:
                        hidden += 1 - hit / reach
                hidden *= 0.4 if piece["group"] == "hall" else 1
                value = known[key] = max(1 - 0.65 * hidden / rays, 0.5)
            light[i] = value
        if piece["material"] in ("decals", "markings"):
            light = 0.3 + 0.7 * light
        positions = piece["positions"]
        if piece["material"] not in FLAT:
            large, small = soft_noise(positions, 5.5, 1), soft_noise(positions, 1.4, 2)
            tone = 0.95 + 0.09 * large + 0.05 * small
            warm = np.clip(0.5 + soft_noise(positions, 8, 3), 0, 1)[:, None]
            piece["tint"] = piece["tint"] * tone[:, None] * (1 - warm * np.array((0.0, 0.035, 0.08)))
        piece["tint"] = piece["tint"] * light[:, None]


def split_groups(size=(38, 32)):
    """The engine only draws the parts that are in view, so the map is cut into fields."""
    for piece in mesh.pieces:
        if piece["group"] == "map":
            x, _, z = piece["positions"].mean(0)
            piece["group"] = f"field_{int(np.clip((x + size[0]) * 1.5 // size[0], 0, 2))}_{int(np.clip((z + size[1]) * 1.5 // size[1], 0, 2))}"


def check(boxes, size=(38, 32), ground=None):
    """Nothing may stand out where a player can get, and every box must have a body.

    size: half of the area inside the walls. ground: height of the ground at many (x, z), for maps with several levels.
    """
    lows, highs = np.array([b[0] for b in boxes]), np.array([b[1] for b in boxes])
    far, problems = 0.0, []
    for piece in mesh.pieces:
        if piece["group"] == "hall" and piece["positions"][:, 2].max() > -32.4:
            problems.append(f"{piece['material']} of the turbine hall stands outside at {np.round(piece['positions'][piece['positions'][:, 2].argmax()], 2)}")
        if piece["group"] in ("far", "hall") or piece["material"] == "pane":
            continue  # nobody gets there, or one can break it and climb through
        # Only the triangles near the ground, with a few points on each.
        corners = piece["positions"][piece["faces"]]
        weights = np.array([(1, 0, 0), (0, 1, 0), (0, 0, 1), (0.5, 0.5, 0), (0, 0.5, 0.5), (0.5, 0, 0.5), (1 / 3, 1 / 3, 1 / 3)])
        points = np.einsum("wc,tcx->twx", weights, corners).reshape(-1, 3)
        if piece["material"] in FLAT and abs(piece["normals"][0][1]) > 0.99:
            continue  # painted on the ground
        over = points[:, 1] - (0 if ground is None else ground(points[:, 0], points[:, 2]))
        points = points[(over < (2.4 if piece["material"] in ("leaves", "fronds") else HIGH)) & (over > 0.02) & (np.abs(points[:, 0]) < size[0]) & (np.abs(points[:, 2]) < size[1])]
        if len(points) == 0:
            continue
        gap = np.linalg.norm(np.maximum(np.maximum(lows[None] - points[:, None], points[:, None] - highs[None]), 0), axis=2).min(1)
        if gap.max() > REACH:
            problems.append(f"{piece['material']} stands out by {gap.max():.2f} m at {np.round(points[gap.argmax()], 2)}")
        far = max(far, gap.max())
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    solid = [p for p in mesh.pieces if p["material"] not in ("decals", "markings", "wear")]
    offsets = np.cumsum([0] + [len(p["positions"]) for p in solid])
    tree = BVHTree.FromPolygons(np.concatenate([p["positions"] for p in solid]).tolist(), np.concatenate([p["faces"] + o for p, o in zip(solid, offsets)]).tolist())
    deepest = 0.0
    for low, high, kind in boxes:
        if kind in ("bench", "canopy", "round", "rim"):
            continue  # open below, thinner than they feel, or without corners
        if any(np.allclose(low, a) and np.allclose(high, b) for a, b in FURNISHED):
            continue  # furnish.py puts an own model there
        for name, (axis, sign) in {"-x": (0, -1), "+x": (0, 1), "+y": (1, 1), "-z": (2, -1), "+z": (2, 1)}.items():
            a, b = (axis + 1) % 3, (axis + 2) % 3
            # Edges may be cut or rounded.
            edge_a, edge_b = (min(0.15 / (high[i] - low[i]), 0.3 if ground is not None else 9) for i in (a, b))
            for s in np.linspace(0, 1, 12) * (1 - 2 * edge_a) + edge_a:
                for t in np.linspace(0, 1, 12) * (1 - 2 * edge_b) + edge_b:
                    point = low + (high - low) * 0.5
                    point[axis] = high[axis] if sign > 0 else low[axis]
                    point[a], point[b] = low[a] + (high[a] - low[a]) * s, low[b] + (high[b] - low[b]) * t
                    if not (abs(point[0]) <= size[0] + 0.01 and abs(point[2]) <= size[1] + 0.01 and (point[1] >= 0 or ground is not None)):
                        continue
                    direction = np.zeros(3)
                    direction[axis] = -sign
                    if ground is not None:
                        # Several levels: sides that touch another box or the border cannot be seen.
                        seen = point - direction * 0.03
                        if abs(seen[0]) >= size[0] or abs(seen[2]) >= size[1] or ((lows < seen) & (highs > seen)).all(1).any():
                            continue
                    hit = tree.ray_cast(Vector(point - direction * REACH), Vector(direction), 1.0)[3]
                    depth = 1.0 if hit is None else hit - REACH
                    if depth > REACH and kind != "wall":
                        problems.append(f"{kind} at {np.round((low + high) / 2, 2)} has a hole at {np.round(point, 2)} ({depth:.2f} m)")
                    deepest = max(deepest, depth)
    if problems:
        raise SystemExit("\n".join(problems))
    print(f"stands out by {far:.3f} m at most, lies back by {deepest:.3f} m at most")


def materials():
    def surface(color, orm, mode):
        return {"pbrMetallicRoughness": {"baseColorTexture": {"index": color}, "metallicRoughnessTexture": {"index": orm}}, "alphaMode": mode}
    return {
        "markings": surface(0, 1, "BLEND"), "decals": surface(2, 3, "BLEND"),
        "window": {"pbrMetallicRoughness": {"metallicFactor": 0.55, "roughnessFactor": 0.14}},
        "pane": {"pbrMetallicRoughness": {"baseColorFactor": [0.55, 0.7, 0.72, 0.07], "metallicFactor": 0.2, "roughnessFactor": 0.06}, "alphaMode": "BLEND"},
        "wear": surface(5, 6, "BLEND"),
        # Landscape far away: colors of the corners only, so no picture can repeat
        "far": {"pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 1.0}},
        "leaves": {"pbrMetallicRoughness": {"baseColorTexture": {"index": 4}, "metallicFactor": 0, "roughnessFactor": 1.0}, "alphaMode": "MASK", "alphaCutoff": 0.35, "doubleSided": True},
        "fronds": {"pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 1.0}, "doubleSided": True},
        "wire": {"pbrMetallicRoughness": {"metallicFactor": 0.4, "roughnessFactor": 0.6}, "doubleSided": True},
        "cloth": {"pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 0.95}, "doubleSided": True},
        "water": {"pbrMetallicRoughness": {"baseColorFactor": [0.10, 0.42, 0.52, 0.42], "metallicFactor": 0.1, "roughnessFactor": 0.05}, "alphaMode": "BLEND"},
        "lamp": {"pbrMetallicRoughness": {"metallicFactor": 0}, "emissiveFactor": [1.0, 0.9, 0.72], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 3.0}}},
        "led": {"pbrMetallicRoughness": {"baseColorFactor": [0.2, 0.9, 0.35, 1], "metallicFactor": 0, "roughnessFactor": 0.3}, "emissiveFactor": [0.12, 1.0, 0.3], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 2.2}}},
        "monitor": {"pbrMetallicRoughness": {"baseColorFactor": [0.9, 0.62, 0.02, 1], "metallicFactor": 0, "roughnessFactor": 0.4}, "emissiveFactor": [0.95, 0.6, 0.0], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 0.9}}},
        "glow": {"pbrMetallicRoughness": {"baseColorFactor": [0.34, 0.29, 0.22, 1], "metallicFactor": 0, "roughnessFactor": 0.3}, "emissiveFactor": [1.0, 0.72, 0.4], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 0.28}}},
    }
