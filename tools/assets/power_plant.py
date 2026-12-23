"""Builds the model of the map "power plant": halls, machines, pipes, signs and the plant behind the walls.

Usage: python power_plant.py <mods/base/maps/power_plant.json> <output.glb>
Needs the Python module bpy, only for the shade in the corners.

The collision stays in the map file. This script puts a body around every box of it:
near the ground nothing may stand out more than REACH, and nothing may be missing. check() looks after that.
Only fixed parts belong here. Loose things such as chairs or barrels are objects of the game.
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decals  # noqa: E402
from geometry import WHITE, Mesh, linear, unit  # noqa: E402

REACH = 0.15  # how far a part may stand out from the collision where a player can get
HIGH = 3.1  # above this height parts may stand out, if there is nothing nearby to climb on

BRICK, CONCRETE, PLASTER, CLADDING, METAL = "base:brick", "base:concrete", "base:plaster", "base:cladding", "base:metal"
FLOOR, ASPHALT, WOOD = "base:floor", "base:asphalt", "base:crate"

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
        u0, v0, u1, v1 = decals.window(decals.DECALS if sheet == "decals" else decals.MARKINGS, name)
        origin = self.point(along, y - height / 2, out) - self.right * width / 2
        mesh.sheet(origin, self.right, (0, 1, 0), width, height, sheet, tint, uv=(u1, v0, u0, v1) if flip else (u0, v0, u1, v1), alpha=alpha)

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


def shade(tint, factor):
    return tuple(min(255, v * factor) for v in tint)


def around(low, high):
    return [Face(low, high, side) for side in ("-x", "+x", "-z", "+z")]


# ---------- Ground ----------

# Pictures on the ground lie on top of each other in this order.
LAYERS = {"patch": 0.002, "grime": 0.003, "tyres": 0.004, "dirt": 0.004, "oil": 0.005, "crack": 0.005, "manhole": 0.006, "drain": 0.006, "puddle": 0.006}


def ground(name, x, z, width, height, yaw=0.0, y=0.0, tint=WHITE, alpha=1.0, sheet="decals", flip=False, uv=None):
    """Picture on the ground. Without yaw its upper side points to the north (-z)."""
    angle = math.radians(yaw)
    right, up = np.array((math.cos(angle), 0, math.sin(angle))), np.array((math.sin(angle), 0, -math.cos(angle)))
    u0, v0, u1, v1 = uv or decals.window(decals.DECALS if sheet == "decals" else decals.MARKINGS, name)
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


# Later entries lie on top of earlier ones: x0, z0, x1, z1, material, tint.
SLAB, OLD_SLAB, CURB = (236, 234, 228), (212, 208, 200), (255, 252, 244)
GROUND = [
    (-38, -32, 38, 32, ASPHALT, WHITE),
    # Paths along the buildings
    (-31.5, 0.5, -12.5, 17.5, FLOOR, SLAB), (12.5, 1.5, 31.5, 17.5, FLOOR, SLAB), (-6.5, -4.5, 6.5, 9.5, FLOOR, SLAB),
    (-16.5, -23.5, -7.5, -4.5, FLOOR, SLAB), (7.5, -23.5, 16.5, -5.5, FLOOR, SLAB),
    # Target areas
    (-34, -20.5, -20, -7.5, FLOOR, OLD_SLAB), (18.5, -20.5, 33, -6.5, FLOOR, OLD_SLAB),
    # In front of the turbine hall and at the gate
    (-14, -32, 14, -29.0, FLOOR, SLAB), (-6, 29.5, 6, 32, FLOOR, OLD_SLAB),
]
GUTTERS = [((-38, 19.2), (38, 19.2)), ((-7.0, -30), (-7.0, 19)), ((-17.6, -24.4), (17.6, -24.4)), ((17.4, -24), (17.4, 1))]


def floor():
    xs, zs = {-38.0, 38.0}, {-32.0, 32.0}
    for x0, z0, x1, z1, *_ in GROUND:
        for x in (x0 - 0.16, x0, x1, x1 + 0.16):
            xs.add(min(max(x, -38.0), 38.0))
        for z in (z0 - 0.16, z0, z1, z1 + 0.16):
            zs.add(min(max(z, -32.0), 32.0))

    def split(values, step=0.95):
        values = sorted(values)
        return np.concatenate([np.linspace(a, b, max(1, round((b - a) / step)) + 1)[:-1] for a, b in zip(values, values[1:]) if b - a > 1e-6] + [[values[-1]]])

    xs, zs = split(xs), split(zs)
    cells = {}
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            x, z = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
            kind = None
            for x0, z0, x1, z1, material, tint in GROUND:
                if x0 <= x <= x1 and z0 <= z <= z1:
                    kind = (material, tint)
                elif x0 - 0.16 <= x <= x1 + 0.16 and z0 - 0.16 <= z <= z1 + 0.16:
                    kind = (CONCRETE, CURB)
            cells.setdefault((*kind, int((xs[i] + 38) // 25.4), int((zs[j] + 32) // 21.4)), []).append((i, j))
    for (material, tint, _, _), items in cells.items():
        numbers, points, faces = {}, [], []
        for i, j in items:
            corner = []
            for key in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)):
                if key not in numbers:
                    numbers[key] = len(points)
                    points.append((xs[key[0]], 0.0, zs[key[1]]))
                corner.append(numbers[key])
            faces += [corner[:3], [corner[0], corner[2], corner[3]]]
        mesh.add(material, points, np.tile((0, 1, 0), (len(points), 1)), faces, tint)


def floor_details(boxes):
    for a, b in GUTTERS:
        a, b = np.array(a, dtype=float), np.array(b, dtype=float)
        length = np.linalg.norm(b - a)
        count = round(length / 0.8)
        yaw = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
        for i in range(count):
            x, z = a + (b - a) * (i + 0.5) / count
            if any(low[0] - 0.1 < x < high[0] + 0.1 and low[2] - 0.1 < z < high[2] + 0.1 for low, high, _ in boxes):
                continue
            ground("drain", x, z, length / count, 0.36, yaw, tint=(205, 200, 195))
    # Dirt gathers where walls and boxes meet the ground.
    for low, high, kind in boxes:
        if low[1] > 0.05 or kind in ("floor", "platform"):
            continue
        for face in around(low, high):
            if max(abs(face.plane), 0) > 37.9 and face.axis == 0 or abs(face.plane) > 31.9 and face.axis == 2:
                continue
            length, width = face.end - face.start, 0.5 if high[1] > 2 else 0.35
            count = max(1, round(length / 2.4))
            for i in range(count):
                place = face.point(face.start + (i + 0.5) * length / count, 0, width / 2 - 0.02)
                yaw = math.degrees(math.atan2(face.right[2], face.right[0]))
                # The dense side of the picture has to touch the wall.
                ground("dirt", place[0], place[2], length / count + 0.1, width, yaw + 180, alpha=random.uniform(0.55, 0.9), flip=random.random() < 0.5)
    for x, z, size, yaw in ((-34.5, 14, 2.6, 20), (-33.8, 0.9, 2.0, 80), (34, 16, 2.4, 140), (34.4, -4, 3.0, 10), (-20, -1.6, 2.2, 45), (2, 13.6, 2.8, 100), (-2.8, -13.8, 2.6, 0),
                            (20, -26.5, 2.4, 60), (-22, 25, 3.0, 30), (24, 27, 2.8, 210), (-8.4, -27.5, 2.2, 0), (10.5, 20.8, 2.5, 75), (7.8, -2.0, 1.8, 15), (-26, -27.5, 2.6, 120), (-20.6, -11.5, 1.8, 0)):
        ground("oil", x, z, size, size, yaw, alpha=0.85)
    for x, z, size, yaw in ((-35.2, 24.6, 3.4, 40), (8.4, 11.4, 2.6, 100), (-9.0, 0.2, 2.8, 10), (35, -20, 3.2, 70), (-2.4, -20.6, 3.0, 0), (17.8, -9.6, 1.9, 90), (-18.2, -18.0, 2.6, 30), (18, 24.6, 3.6, 0), (-34.8, -3.8, 2.4, 0)):
        ground("puddle", x, z, size, size * 0.8, yaw, alpha=0.9)
    for x, z, size, yaw in ((-12, 21, 2.6, 0), (6, 22, 3, 50), (28, 22.5, 2.6, 100), (-34, 8, 2.6, 30), (34, 7.5, 2.8, 0), (-8.2, -8, 2.2, 70), (0, -6.6, 2.4, 0), (-28, -25, 2.8, 20), (10, -28, 2.6, 0),
                            (24, -28.6, 2.8, 45), (-24.5, -11, 2.2, 0), (31, -2.2, 2.2, 0), (-1.5, 11.6, 2.4, 60), (22.2, -4.6, 2, 0)):
        ground("crack", x, z, size, size, yaw, alpha=0.9)
    for x, z, w, h, yaw in ((-26, 22.8, 2.6, 2.0, 0), (13.5, 27.2, 3, 2.2, 0), (-34.6, -26.8, 2.4, 2.0, 90), (34.8, 0.9, 2.2, 1.9, 0), (0.4, 15.2, 2.6, 1.8, 0), (9.0, -25.8, 2.2, 1.7, 0), (-7.4, 16.6, 1.8, 1.6, 0), (22.8, -30.4, 2.4, 1.8, 0)):
        ground("patch", x, z, w, h, yaw, alpha=0.9)
    for x, z, yaw in ((-8.6, 21.6, 0), (33.8, 3.6, 0), (-34.6, -6.0, 0), (0.0, -21.8, 0), (20.4, -23.8, 0)):
        ground("manhole", x, z, 0.8, 0.8, yaw)
    for x, z, length, yaw in ((-1, 22.4, 9, 2), (3, 25.6, 8, 172), (-34.2, 19, 8, 88), (34.6, 20.5, 8, 95), (-33.5, 11.5, 7, 92), (35, -7.5, 6, 100), (0.6, -26.4, 9, 3), (-9.4, 11.5, 6, 85), (-20, -27.6, 8, 176)):
        ground("tyres", x, z, length, 1.9, yaw, alpha=0.9)
    for _ in range(46):
        x, z = random.uniform(-36, 36), random.uniform(-30, 30)
        size = random.uniform(1.8, 4.5)
        ground("grime", x, z, size, size, random.uniform(0, 360), alpha=random.uniform(0.35, 0.8))

    # Joints in the asphalt that were filled with tar
    for a, b in (((-37, 23.4), (-7, 23.1)), ((-7, 23.1), (12, 23.6)), ((12, 23.6), (37, 23.2)), ((-14.2, 18), (-13.6, 31.5)), ((14.4, 18), (14.1, 31)), ((-36, 13), (-33, 19)), ((-37, -2.2), (-20.5, -1.9)), ((-9.5, 9.8), (-9.2, -4.4)),
                 ((9.6, 9.6), (9.3, -4.5)), ((-6, -5.4), (6.4, -5.1)), ((-6.8, -20), (7, -19.6)), ((17.5, -3), (37, -2.6)), ((35.4, -6), (35.8, -9.5)), ((-19.6, -23), (-36, -23.4)), ((19.5, -25.6), (37, -25.2)), ((-28, 18), (-28.4, 31))):
        middle = (np.array(a) + np.array(b)) / 2 + random.uniform(-0.35, 0.35, 2)
        line(a, middle, 0.07, (24, 23, 22), alpha=0.9)
        line(middle, b, 0.07, (24, 23, 22), alpha=0.9)

    # Lanes, crossings and parking places
    for x in np.arange(-34, 34, 4.0):
        line((x, 21.9 if -23 < x < 23 else 20.2), (x + 2, 21.9 if -23 < x < 23 else 20.2), 0.14)
    for i in range(7):
        line((-34.6 + i * 0.75, 17.9), (-34.6 + i * 0.75, 15.7), 0.4)
        line((32.0 + i * 0.75, 18.1), (32.0 + i * 0.75, 15.9), 0.4)
    for side in (-1, 1):
        for i in range(5):
            x = side * (15.5 + i * 3.4)
            line((x, 24.4), (x, 29.4), 0.12)
            if i < 4:
                ground(str(i + 1 if side < 0 else i + 5), x + side * 1.7, 28.6, 0.7, 1.4, 0, tint=MARK_WHITE, alpha=0.8, sheet="markings")
    # Arrows to the targets
    for x, z, yaw, letter, dx in ((-34.4, 21.6, 90, "b", 0), (34.6, 21.8, 90, "a", 0), (-10.0, -1.2, 0, "b", 0), (10.2, 1.2, 180, "a", 0)):
        ground("arrow", x, z, 1.5, 1.3, yaw, tint=MARK_WHITE, alpha=0.85, sheet="markings")
        ground(letter, x + (0 if yaw == 90 else (1.4 if yaw == 0 else -1.4)), z + (1.6 if yaw == 90 else 0), 1.1, 1.2, 0, tint=MARK_WHITE, alpha=0.85, sheet="markings")


# ---------- Parts of buildings ----------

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


def window(face, along, width, y0, y1, columns=3, rows=3, lit=0.12, frame=DARK, back=0.0, sill=True):
    """Factory window with many small panes. back is how far the wall lies behind the edge of the collision."""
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
            if kind < lit:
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
        mesh.tube([face.point(*p) for p in points], 0.012, METAL, tint, sides=4, bend=None)
    for a in np.arange(a0 + 0.4, a1, 1.6):
        face.box(a - 0.02, y - 0.1, a + 0.02, y, out, out + 0.11, METAL, DARK, 0)


def wall_pipes(face, a0, a1, y, tints, radius=0.09, gap=0.28, out=0.16, flanges=4.0):
    """Row of pipes one above the other, on brackets. Only out of reach."""
    for i, tint in enumerate(tints):
        face.tube([(a0, y + i * gap, out), (a1, y + i * gap, out)], radius, tint, sides=12, flanges=flanges)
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


def railing(points, y):
    for h in (0.55, 1.05):
        mesh.tube([(x, y + h, z) for x, z in points], 0.022, METAL, YELLOW, sides=6, bend=0.05)
    for (x0, z0), (x1, z1) in zip(points, points[1:]):
        count = max(1, round(math.hypot(x1 - x0, z1 - z0) / 1.5))
        for i in range(count + 1):
            x, z = x0 + (x1 - x0) * i / count, z0 + (z1 - z0) * i / count
            mesh.rod((x, y, z), (x, y + 1.05, z), 0.022, METAL, YELLOW, 6, False)


def bridge(a, b, y, width=0.9, height=0.75, tints=(GALVANIZED, OCHRE, GALVANIZED)):
    """Steel truss with pipes from one building to the next, high above the way."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    way = b - a
    length = np.linalg.norm(way)
    way /= length
    side = np.array((-way[1], way[0]))

    def place(along, across, h):
        x, z = a + way * along + side * across
        return (x, y + h, z)

    count = max(2, round(length / 1.1))
    for across in (-width / 2, width / 2):
        for h in (0, height):
            mesh.beam(place(0, across, h), place(length, across, h), 0.09, 0.09, METAL, STEEL)
        for i in range(count):
            low, high = place(length * i / count, across, 0), place(length * (i + 1) / count, across, height)
            if i % 2:
                low, high = place(length * i / count, across, height), place(length * (i + 1) / count, across, 0)
            mesh.beam(low, high, 0.045, 0.045, METAL, STEEL)
    for i in range(count + 1):
        for h in (0, height):
            mesh.beam(place(length * i / count, -width / 2, h), place(length * i / count, width / 2, h), 0.05, 0.05, METAL, STEEL)
    for i, tint in enumerate(tints):
        across = (i - (len(tints) - 1) / 2) * width / len(tints)
        mesh.tube([place(0, across, 0.2), place(length, across, 0.2)], 0.1, METAL, tint, 12, flanges=3.4)
    for end in (0.06, length - 0.06):
        for across in (-width / 2, width / 2):
            mesh.beam(place(end, across, -0.5), place(end, across, height + 0.1), 0.12, 0.12, METAL, DARK)


# ---------- Buildings ----------

def shell(low, high, material, tint, back=0.04, plinth=0.7, plinth_tint=(214, 210, 202), step=0.95):
    """Body, plinth and roof edge."""
    (x0, _, z0), (x1, top, z1) = low, high
    mesh.box((x0 + back, plinth - 0.1, z0 + back), (x1 - back, top - 0.02, z1 - back), material, tint, 0.0, step, skip=("-y",))
    mesh.box((x0 - 0.03, 0, z0 - 0.03), (x1 + 0.03, plinth, z1 + 0.03), CONCRETE, plinth_tint, 0.02, step, skip=("-y",))
    for face in around(low, high):
        # Roof edge of sheet metal and a gutter with its traces of water
        face.box(face.start - 0.096 - 0.002 * face.axis, top - 0.16, face.end + 0.096 + 0.002 * face.axis, top + 0.05 + 0.001 * face.axis, -0.5, 0.1, METAL, DARK, 0.012, 3)
        length = face.end - face.start
        for _ in range(round(length / 2.2)):
            face.decal(str(random.choice(["leak_1", "leak_2", "leak_1"])), random.uniform(face.start + 0.5, face.end - 0.5), top - 1.05, random.uniform(0.6, 1.3), 1.75, alpha=random.uniform(0.3, 0.7), out=-back + 0.004)
        face.dirt(face.start, face.end, 0, 0.6, 0.85, 0.034)


def pilasters(face, count, width=0.45, bottom=0.7, top=5.6, material=BRICK, tint=(222, 212, 206)):
    result = []
    for i in range(count + 1):
        a = face.start + (face.end - face.start) * i / count
        a = min(max(a, face.start + width / 2 - 0.03), face.end - width / 2 + 0.03)
        face.box(a - width / 2, bottom - 0.02, a + width / 2, top, -0.05, 0.05, material, tint, 0.015, 1.0)
        face.box(a - width / 2 - 0.04, bottom - 0.02, a + width / 2 + 0.04, bottom + 0.12, -0.05, 0.075, CONCRETE, (225, 222, 215), 0.015)
        result.append(a)
    return result


def bays(face, count):
    return [face.start + (face.end - face.start) * (i + 0.5) / count for i in range(count)]


def machine_hall(low, high):
    """Brick hall in the west with tall windows."""
    brick = (255, 248, 242)
    shell(low, high, BRICK, brick)
    west, east, north, south = around(low, high)
    for face, count in ((west, 4), (east, 4), (north, 4), (south, 4)):
        pilasters(face, count)
        face.box(face.start - 0.06, 5.55, face.end + 0.06, 5.78, -0.05, 0.075, CONCRETE, (232, 228, 220), 0.02, 1.2)
    for face in (west, north, south):
        for i, a in enumerate(bays(face, 4)):
            if face is south and i == 2:
                shutter(face, a, 2.9, 3.1, "1", GREEN)
                window(face, a, 2.4, 4.05, 5.2, 5, 2, 0.2, back=0.04)
            elif face is north and i == 1:
                door(face, a, 1.5, 2.15, tint=GREEN, double=True)
                window(face, a, 2.4, 3.7, 5.2, 5, 3, 0.2, back=0.04)
            elif face is west and i == 3:
                louvre(face, a, 1.3, 2.0, 1.7)
                window(face, a, 2.2, 3.7, 5.2, 5, 3, 0.1, back=0.04)
            else:
                window(face, a, 2.4 if face is not west else 2.2, 1.45, 5.15, 5, 7, 0.07, back=0.04)
    for i, a in enumerate(bays(east, 4)):
        if i == 0:
            door(east, a, 1.1, 2.15, tint=RED, sign="extinguisher")
            east.decal("voltage", a - 1.15, 1.7, 0.42, 0.42, out=-0.03)
        else:
            window(east, a, 2.2, 1.45, 5.15, 5, 7, 0.07, back=0.04)
    for face, a in ((west, 9.0), (south, -26), (north, -18), (east, 12.5)):
        downpipe(face, a + 0.36, 0, 6.2, 0.075)
    # Signs that show the way
    south.decal("helmet", -28.0 + 1.72, 1.9, 0.5, 0.5, out=0.056)
    sign_board(south, -29.2, 3.05, "b", None)
    # Roof: a long skylight and ventilators
    for z in (5.5, 12.0):
        mesh.extrude([(z - 1.3, 6.35), (z + 1.3, 6.35), (z + 1.3, 6.8), (z, 7.7), (z - 1.3, 6.8)], -27.5, -16.5, 0, METAL, STEEL)
        for x in np.arange(-26.9, -16.8, 1.1):
            for s in (-1, 1):
                a, b = np.array((x, 6.83, z + s * 1.24)), np.array((x, 7.62, z + s * 0.1))
                up = unit(b - a)
                mesh.sheet(a + (0, 0.03, 0) if s > 0 else a + (0.95, 0.03, 0), (s, 0, 0), up, 0.95, np.linalg.norm(b - a), "window", (120, 134, 142))
    for x in (-27, -22, -17):
        vent(x, 6.4, 8.75, 0.5, 0.9)


def boiler_house(low, high):
    """Hall of sheet metal in the east with roller doors, louvres and two short chimneys on its roof."""
    paint = (168, 186, 196)
    shell(low, high, CLADDING, paint, plinth=1.1, plinth_tint=(206, 202, 194))
    west, east, north, south = around(low, high)
    for face in (west, east, north, south):
        length = face.end - face.start
        for y in (1.1, 4.0):
            face.box(face.start - 0.05, y, face.end + 0.05, y + 0.1, -0.05, 0.06, METAL, shade(BLUE, 0.9), 0.012, 2.5)
        for a in (face.start + 0.06, face.end - 0.06):
            face.box(a - 0.12, 1.1, a + 0.12, 6.3, -0.05, 0.04, METAL, shade(BLUE, 0.9), 0.012, 1.2)
        count = 5 if length > 14 else 4
        for i, a in enumerate(bays(face, count)):
            window(face, a, 2.1, 4.5, 5.6, 4, 2, 0.14, back=0.04, sill=False)
            if face is south and i in (1, 3):
                shutter(face, a, 2.7, 3.0, "2" if i == 1 else "3", BLUE)
            elif face is south and i == 2:
                door(face, a, 1.1, 2.15, tint=BLUE, sign="helmet")
            elif face is north and i in (0, 3):
                louvre(face, a, 1.5, 2.2, 1.9)
            elif face is north and i == 1:
                door(face, a, 1.1, 2.15, tint=BLUE)
            elif face is west and i in (1, 2):
                louvre(face, a, 1.5, 2.0, 1.6)
            elif face is east and i == 1:
                shutter(face, a, 2.4, 2.9, "4", GREY)
            elif face is east and i == 2:
                door(face, a, 1.1, 2.15, tint=RED, sign="extinguisher")
            elif face is not west or i == 0:
                window(face, a, 2.0, 1.75, 3.35, 4, 3, 0.16, back=0.04, sill=False)
        downpipe(face, face.start + 0.45, 0, 6.2, 0.075, BLUE)
    sign_board(south, 28.9, 3.05, "a", None)
    west.decal("hot", 13.9, 1.8, 0.5, 0.5, out=-0.03)
    for x in (19, 22.4):
        stack(x, 6.4, 8.5, 0.55, 4.6, (190, 186, 178), DARK)
        mesh.tube([(x, 9.3, 8.5), (x, 9.3, 11.0), (x, 6.4, 11.0)], 0.3, METAL, GALVANIZED, 14)
    cooler((25, 6.42, 6), (28.4, 7.5, 7.8))
    cooler((25.4, 6.42, 12), (28, 7.4, 13.6))


def control_building(low, high):
    """The building in the middle: plaster, bands of windows and switch cabinets."""
    paint = (246, 236, 214)
    shell(low, high, PLASTER, paint, plinth=0.55)
    west, east, north, south = around(low, high)
    for face in (west, east, north, south):
        length = face.end - face.start
        for a in (face.start + 0.17, face.end - 0.17):
            face.box(a - 0.2, 0.5, a + 0.2, 5.05, -0.05, 0.05, CONCRETE, (232, 228, 220), 0.02, 1.0)
        face.box(face.start, 2.98, face.end, 3.16, -0.05, 0.06, CONCRETE, (232, 228, 220), 0.015, 1.2)
        width = length - 2.0
        for i in range(3):
            window(face, face.start + 1.0 + (i + 0.5) * width / 3, width / 3 - 0.35, 3.5, 4.6, 3, 1, 0.3, back=0.04)
    for face, a in ((west, -1.4), (east, 6.2), (south, 0.0)):
        door(face, a, 1.1 if face is not south else 1.7, 2.15, tint=GREY if face is south else GREEN, sign="exit", double=face is south)
    for face, places in ((west, (1.4, 6.3)), (east, (-1.4,)), (north, (-3.0, 3.0)), (south, (-3.1, 3.1))):
        for a in places:
            window(face, a, 1.7, 1.15, 2.5, 3, 2, 0.2, back=0.04)
    # Cabinets of the switchgear stand close to the wall.
    for face, a0, a1 in ((north, -1.6, 1.6), (east, 0.4, 3.6)):
        count = round((a1 - a0) / 0.8)
        for i in range(count):
            a = a0 + (i + 0.5) * (a1 - a0) / count
            face.box(a - 0.39, 0.1, a + 0.39, 2.2, -0.04, 0.1, METAL, GREY, 0.012)
            face.box(a - 0.34, 0.2, a + 0.34, 2.1, 0.09, 0.112, METAL, shade(GREY, 0.95), 0.008)
            face.decal(("panel", "switches", "screen", "panel")[i % 4], a, 1.55, 0.52, 0.52 if i % 4 in (0, 3) else 0.27, out=0.117)
            face.decal("voltage", a, 0.85, 0.2, 0.2, out=0.117)
        face.tube([(a0 + 0.3, 2.2, 0.05), (a0 + 0.3, 2.95, 0.05)], 0.035, DARK, sides=8)
    west.decal("warning", 3.9, 1.85, 0.45, 0.45, out=-0.03)
    cable_tray(west, -2.4, 7.4, 2.74)
    cable_tray(east, -2.4, 7.4, 2.74)
    north.mark("5", 4.35, 2.2, 0.35, 0.7, BLACK, out=-0.02)
    cooler((-3.5, 5.22, 3.5), (-0.4, 6.2, 5.2))
    cooler((1.4, 5.22, -1.6), (3.6, 6.1, 0.0))
    railing([(-4.7, -2.7), (4.7, -2.7), (4.7, 7.7), (-4.7, 7.7), (-4.7, -2.7)], 5.2)
    # Mast with aerials
    mesh.rod((3.6, 5.2, 6.2), (3.6, 10.5, 6.2), 0.05, METAL, GALVANIZED, 8)
    for h, turn in ((9.9, 0.4), (9.0, 2.0), (8.1, 1.2)):
        d = np.array((math.cos(turn), 0, math.sin(turn))) * 0.6
        mesh.rod(np.array((3.6, h, 6.2)) - d, np.array((3.6, h, 6.2)) + d, 0.018, METAL, GALVANIZED, 6)
    mesh.lathe((3.65, 7.4, 6.2), (1, 0.25, 0.3), [(0, 0.06), (0.12, 0.3), (0.22, 0.48)], METAL, GREY, 18, False)
    mesh.lathe((3.65, 7.4, 6.2), (1, 0.25, 0.3), [(0, 0.05), (0.12, 0.29), (0.22, 0.47)], METAL, GREY, 18, False, True)


def pump_house(low, high):
    """Narrow building next to target B with thick pipes on its walls and tanks on its roof."""
    paint = (226, 224, 214)
    shell(low, high, PLASTER, paint, plinth=0.7)
    west, east, north, south = around(low, high)
    for face, count in ((west, 4), (east, 4), (north, 2), (south, 2)):
        pilasters(face, count, 0.4, 0.7, 5.4, CONCRETE, (222, 218, 210))
        face.box(face.start, 5.2, face.end, 5.42, -0.05, 0.07, CONCRETE, (222, 218, 210), 0.015, 1.2)
        for i, a in enumerate(bays(face, count)):
            width = (face.end - face.start) / count - 1.0
            if face is west and i == 2:
                shutter(face, a, 2.4, 2.8, "7", OCHRE)
            elif face is east and i == 1 or face is south and i == 0:
                door(face, a, 1.1, 2.15, tint=OCHRE, sign="helmet" if face is east else "exit")
            elif face in (west, east) and i in (0, 3):
                louvre(face, a, 1.2, min(width, 2.0), 1.5)
            else:
                window(face, a, min(width, 2.2), 1.3, 2.7, 4, 3, 0.12, back=0.04)
            if not (face is west and i == 1):
                window(face, a, min(width, 2.2), 3.75, 4.85, 4, 2, 0.12, back=0.04)
    # Large letter towards the target area
    big_letter(west, -12.0, 4.0, 2.1, "b")
    for i, tint in enumerate((GALVANIZED, OCHRE)):
        east.tube([(-20.6 + i * 0.3, 0.05, 0.02), (-20.6 + i * 0.3, 0.05, 0.075), (-20.6 + i * 0.3, 5.7, 0.075)], 0.045, tint, clamps=1.5)
    for x in (-13.5, -10.5):
        tank((x, 7.0, -20.0), (x, 7.0, -14.5), 1.0, GALVANIZED if x < -12 else CREAM)
    mesh.tube([(-13.5, 8.0, -15.5), (-13.5, 8.7, -15.5), (-10.5, 8.7, -15.5), (-10.5, 8.0, -15.5)], 0.09, METAL, OCHRE, 10)
    vent(-12, 5.8, -8, 0.5, 0.8)
    vent(-12, 5.8, -10.5, 0.5, 0.8)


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


def switch_house(low, high):
    """Narrow building next to target A with transformers on its roof."""
    shell(low, high, CLADDING, (206, 200, 178), plinth=0.9)
    west, east, north, south = around(low, high)
    trim = (128, 92, 60)
    for face, count in ((west, 4), (east, 4), (north, 2), (south, 2)):
        for y in (0.9, 3.4, 5.35):
            face.box(face.start - 0.04, y, face.end + 0.04, y + 0.09, -0.05, 0.055, METAL, trim, 0.012, 2.5)
        for a in (face.start + 0.05, face.end - 0.05):
            face.box(a - 0.11, 0.9, a + 0.11, 5.7, -0.05, 0.04, METAL, trim, 0.012, 1.2)
        for i, a in enumerate(bays(face, count)):
            if face is east and i == 1:
                shutter(face, a, 2.4, 2.8, "8", RED)
            elif face is west and i == 2 or face is south and i == 1:
                door(face, a, 1.1, 2.15, tint=RED, sign="voltage")
            elif face in (west, east) and i in (0, 3):
                louvre(face, a, 1.2, 2.0, 1.6, GREY)
            else:
                window(face, a, 1.9, 1.45, 2.75, 4, 3, 0.15, back=0.04)
            if not (face is east and i in (1, 2)):
                window(face, a, 1.9, 3.9, 4.9, 4, 2, 0.15, back=0.04, sill=False)
    big_letter(east, -13.6, 4.35, 1.7, "a")
    cable_tray(west, -21.4, -7.6, 3.08)
    cable_tray(east, -21.4, -17.6, 3.08)
    for z in (-19.5, -15.5, -11.5):
        transformer((10.6, 5.8, z - 1.1), (13.4, 7.4, z + 1.1))


def transformer(low, high, tint=GREEN, insulators=True):
    """Transformer with cooling fins. Its outline fills the whole box."""
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    mesh.box(low + (0.35, 0.12, 0.25), high - (0.35, 0, 0.25), METAL, tint, 0.02, 1.0)
    mesh.box(low, (high[0], low[1] + 0.14, high[2]), METAL, DARK, 0.02, 1.0)
    for face in (Face(low, high, "-x"), Face(low, high, "+x")):
        count = round((face.end - face.start - 0.5) / 0.14)
        for i in range(count + 1):
            a = face.start + 0.25 + i * (face.end - face.start - 0.5) / count
            face.box(a - 0.02, low[1] + 0.25, a + 0.02, high[1] - 0.15, -0.4, 0, METAL, shade(tint, 0.95), 0.006)
        for y in (low[1] + 0.3, high[1] - 0.28):
            face.box(face.start + 0.2, y, face.end - 0.2, y + 0.07, -0.35, -0.03, METAL, tint, 0.01)
    if insulators:
        x = (low[0] + high[0]) / 2
        for z in np.linspace(low[2] + 0.55, high[2] - 0.55, 3):
            profile = [(0, 0.12)]
            for i in range(6):
                profile += [(0.1 + i * 0.12, 0.07), (0.13 + i * 0.12, 0.15), (0.17 + i * 0.12, 0.15), (0.2 + i * 0.12, 0.07)]
            mesh.lathe((x, high[1], z), (0, 1, 0), profile + [(0.95, 0.04)], METAL, (128, 70, 50), 12)


def big_letter(face, along, y, size, letter):
    """Letter of a target area on a painted square."""
    face.mark("line", along, y, size * 1.3, size * 1.3, MARK_YELLOW, 0.95, -0.022)
    face.mark(letter, along, y, size, size, (34, 34, 34), 0.95, -0.015)


def sign_board(face, along, y, letter, flip):
    """Yellow board with the letter of a target area, and an arrow if flip is not None. flip=True: to the right."""
    width = 0.95 if flip is None else 1.75
    face.box(along - width / 2, y - 0.43, along + width / 2, y + 0.43, -0.05, 0.075, METAL, YELLOW, 0.012)
    offset = 0 if flip is None else 0.42 * (-1 if flip else 1) * face.way
    face.mark(letter, along + offset, y, 0.66, 0.66, (30, 30, 30), 1, 0.08)
    if flip is not None:
        face.mark("arrow", along - offset, y, 0.66, 0.6, (30, 30, 30), 1, 0.08, flip)


# ---------- Cover ----------

def blast_wall(low, high, hazard=True):
    """Prefabricated concrete wall."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    count = max(2, round((high[x] - low[x]) / 1.25))
    for i in range(count):
        a, b = low.copy(), high.copy()
        a[x], b[x] = (low[x] + (high[x] - low[x]) * k / count for k in (i, i + 1))
        a[x] += 0.008
        b[x] -= 0.008
        mesh.box(a, b, CONCRETE, shade((236, 232, 224), random.uniform(0.86, 1.0)), 0.03, 0.8, skip=("-y",))
    for face in [f for f in around(low, high) if f.axis != x]:
        for i in range(count):
            a = low[x] + (high[x] - low[x]) * (i + 0.5) / count
            face.box(a - 0.36, 0.5, a + 0.36, high[1] - 0.45, 0, 0.018, CONCRETE, (214, 210, 202), 0.012, 0.9)
            if random.random() < 0.8:
                face.decal("rust_1", a + random.uniform(-0.4, 0.4), high[1] - 0.6, 0.5, 1.1, alpha=random.uniform(0.3, 0.7), out=0.024)
        for a in (low[x] + 0.35, high[x] - 0.35):
            face.box(a - 0.05, high[1] - 0.22, a + 0.05, high[1] - 0.12, -0.01, 0.03, METAL, DARK, 0.008)
        if hazard:
            face.stripes(low[x] + 0.04, high[x] - 0.04, 0.3, 0.24, 0.006)
        face.dirt(low[x], high[x], 0, 0.5, 0.9, 0.022)


def cabinet_row(low, high, tint=GREY):
    """Row of switch cabinets with controls on both sides."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    count = round((high[x] - low[x]) / 0.85)
    mesh.box(low, (high[0], 0.12, high[2]), METAL, BLACK, 0.01, skip=("-y",))
    for i in range(count):
        a, b = low.copy(), high.copy()
        a[x], b[x] = (low[x] + (high[x] - low[x]) * k / count for k in (i, i + 1))
        a[1] = 0.12
        a[x] += 0.006
        b[x] -= 0.006
        mesh.box(a, b, METAL, shade(tint, random.uniform(0.93, 1)), 0.015, 0.9)
        for face in [f for f in around(a, b) if f.axis != x]:
            middle, front = (a[x] + b[x]) / 2, face.sign > 0
            wide = b[x] - a[x]
            face.box(middle - wide / 2 + 0.05, 0.2, middle + wide / 2 - 0.05, high[1] - 0.1, 0, 0.018, METAL, shade(tint, 0.94), 0.008, 0.9)
            face.box(middle + wide / 2 - 0.13, 1.15, middle + wide / 2 - 0.09, 1.38, 0.01, 0.04, METAL, DARK, 0.005)
            kind = (i * 3 + (0 if front else 2)) % 5
            if kind == 0:
                face.decal("panel", middle, 1.7, 0.6, 0.6, out=0.023)
            elif kind == 1:
                face.decal("switches", middle, 1.75, 0.6, 0.3, out=0.023)
                face.decal("gauge", middle, 2.12, 0.24, 0.24, out=0.023)
            elif kind == 3:
                face.decal("screen", middle, 1.8, 0.56, 0.28, out=0.023)
            else:
                face.decal("louvre", middle, 1.95, 0.5, 0.5, out=0.023)
            face.decal("louvre", middle, 0.5, 0.5, 0.32, out=0.023)
            face.decal("voltage", middle - 0.02, 1.2, 0.2, 0.2, out=0.023)
            face.decal("dirt", middle, 0.36, wide - 0.1, 0.32, alpha=0.6, out=0.026)


def masonry(low, high):
    """Rest of a wall: brick with concrete at its ends and on top."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    inner, end = low.copy(), high.copy()
    inner[2 - x] += 0.03
    end[2 - x] -= 0.03
    inner[x] += 0.02
    end[x] -= 0.02
    mesh.box(inner, end - (0, 0.1, 0), PLASTER, (240, 232, 212), 0.01, 0.8, skip=("-y",))
    mesh.box((low[0], high[1] - 0.14, low[2]) - (np.array((0.03, 0, 0.03))), high + (0.03, 0, 0.03), CONCRETE, WHITE, 0.02, 0.9)
    mesh.box(low, (high[0], 0.3, high[2]), CONCRETE, (220, 216, 208), 0.02, 0.9, skip=("-y",))
    for a in (low[x] + 0.006, high[x] - 0.306):
        p, q = low.copy(), high.copy()
        p[x], q[x] = a, a + 0.3
        p[2 - x] += 0.006
        q[2 - x] -= 0.006
        mesh.box(p, q - (0, 0.1, 0), CONCRETE, (228, 224, 216), 0.02, 0.9, skip=("-y",))
    for face in [f for f in around(low, high) if f.axis != x]:
        for _ in range(3):
            face.decal(str(random.choice(["leak_1", "leak_2"])), random.uniform(low[x] + 0.6, high[x] - 0.6), high[1] - 0.75, 0.8, 1.2, alpha=random.uniform(0.4, 0.8), out=-0.024)
        face.decal("crack", (low[x] + high[x]) / 2 + random.uniform(-0.8, 0.8), 1.2, 1.5, 1.5, alpha=0.9, out=-0.026)
        face.dirt(low[x], high[x], 0, 0.55, 0.9, 0.005)


def steel_barrier(low, high, tint=GREEN):
    """Ribbed steel plates between two rails."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    inner = np.zeros(3)
    inner[2 - x] = 0.05
    ends = np.array((0.01, 0.02, 0.01))
    mesh.box(low + inner + ends, high - inner - ends, METAL, tint, 0.01, 0.8)
    for y in (low[1], high[1] - 0.1):
        mesh.box((low[0], y, low[2]), (high[0], y + 0.1, high[2]), METAL, DARK, 0.012, 1.2)
    count = max(3, round((high[x] - low[x]) / 0.42))
    for face in [f for f in around(low, high) if f.axis != x]:
        for i in range(count + 1):
            a = low[x] + 0.04 + (high[x] - low[x] - 0.08) * i / count
            face.box(a - 0.04, low[1] + 0.1, a + 0.04, high[1] - 0.1, -0.06, -0.004, METAL, shade(tint, 0.9), 0.01)
        face.stripes(low[x] + 0.02, high[x] - 0.02, high[1] - 0.05, 0.085, 0.004)
        for _ in range(2):
            face.decal(str(random.choice(["rust_1", "rust_2"])), random.uniform(low[x] + 0.4, high[x] - 0.4), low[1] + 0.68, 0.5, 0.8, alpha=0.6, out=-0.045)
        face.dirt(low[x], high[x], low[1] + 0.1, 0.35, 0.8, -0.044)


def concrete_barrier(low, high):
    """Heavy concrete block with recesses for the fork of a lift truck."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    count = max(1, round((high[x] - low[x]) / 1.7))
    for i in range(count):
        a, b = low.copy(), high.copy()
        a[x], b[x] = (low[x] + (high[x] - low[x]) * k / count for k in (i, i + 1))
        a[x] += 0.01
        b[x] -= 0.01
        mesh.box(a, b, CONCRETE, shade((240, 236, 228), random.uniform(0.85, 1)), 0.05, 0.6, skip=("-y",))
        for face in [f for f in around(a, b) if f.axis != x]:
            m = (a[x] + b[x]) / 2
            for s in (-0.42, 0.42):
                face.box(m + s - 0.16, low[1], m + s + 0.16, low[1] + 0.12, -0.02, 0.003, METAL, BLACK, 0)
            face.mark("hazard", m, high[1] - 0.24, b[x] - a[x] - 0.14, 0.26, WHITE, 1, 0.006)
            face.dirt(a[x], b[x], low[1], 0.45, 0.9, 0.007)
    for a in np.linspace(low[x] + 0.4, high[x] - 0.4, count * 2):
        p = (low + high) / 2
        p[x], p[1] = a, high[1]
        mesh.box(p - (0.09, 0.02, 0.09), p + (0.09, 0.008, 0.09), METAL, DARK, 0.004)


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
        face.decal("rust_2", (face.start + face.end) / 2 + random.uniform(-0.2, 0.2), high[1] - 0.14 - size[1] * 0.3, size[0] * 0.7, size[1] * 0.6, alpha=0.5, out=-0.003)


def liquid_tank(low, high):
    """Plastic tank in a cage of steel tubes on a pallet."""
    mesh.box(low + (0.04, 0.05, 0.04), high - (0.04, 0.04, 0.04), METAL, (214, 218, 208), 0.06, 0.6)
    mesh.box(low, (high[0], low[1] + 0.14, high[2]), METAL, DARK, 0.02)
    mesh.box((low[0] + 0.03, high[1] - 0.05, low[2] + 0.03), (high[0] - 0.03, high[1] - 0.03, high[2] - 0.03), METAL, (205, 210, 200), 0.005)
    for face in around(low, high):
        for i in range(6):
            a = face.start + 0.02 + (face.end - face.start - 0.04) * i / 5
            face.tube([(a, low[1] + 0.12, -0.016), (a, high[1] - 0.012, -0.016)], 0.014, GALVANIZED, sides=6)
        for y in np.linspace(low[1] + 0.3, high[1] - 0.014, 4):
            face.tube([(face.start + 0.01, y, -0.014), (face.end - 0.01, y, -0.014)], 0.014, GALVANIZED, sides=6)
    middle = (low + high) / 2
    mesh.lathe((middle[0], high[1] - 0.04, middle[2]), (0, 1, 0), [(0, 0.12), (0.035, 0.12)], METAL, RED, 14)
    face = Face(low, high, "+z")
    face.box(middle[0] - 0.22, low[1] + 0.5, middle[0] + 0.22, low[1] + 0.85, -0.045, -0.004, METAL, GREY, 0.004)
    face.decal("warning", middle[0], low[1] + 0.675, 0.28, 0.28, out=0.001)


def freight_container(low, high, tint, number):
    """Freight container with ribbed walls and doors at one end."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    height = high[1] - low[1]
    inner = np.array((0.05, 0.05, 0.05))
    mesh.box(low + inner, high - inner, METAL, tint, 0.01, 0.9)
    dark = shade(tint, 0.9)
    for y in (low[1], high[1] - 0.13):
        for face in around(low, high):
            face.box(face.start, y, face.end, y + 0.13, -0.13, 0, METAL, dark, 0.012, 1.6)
    for cx in (low[0], high[0] - 0.15):
        for cz in (low[2], high[2] - 0.15):
            mesh.box((cx, low[1], cz), (cx + 0.15, high[1], cz + 0.15), METAL, dark, 0.012, 0.9)
            for y in (low[1], high[1] - 0.13):
                mesh.box((cx - 0.006, y, cz - 0.006), (cx + 0.156, y + 0.13, cz + 0.156), METAL, DARK, 0.01)
    for face in around(low, high):
        if face.axis != x:
            count = round((face.end - face.start - 0.4) / 0.28)
            for i in range(count):
                a = face.start + 0.2 + (i + 0.5) * (face.end - face.start - 0.4) / count
                face.box(a - 0.075, low[1] + 0.12, a + 0.075, high[1] - 0.12, -0.05, -0.014, METAL, tint, 0.02, 0.9)
            face.mark(number, face.end - 0.75 * 1 if face.way > 0 else face.start + 0.75, high[1] - 0.65, 0.34, 0.68, MARK_WHITE, 0.9, -0.01)
            for _ in range(5):
                face.decal(str(random.choice(["rust_1", "rust_2", "leak_2"])), random.uniform(face.start + 0.5, face.end - 0.5), high[1] - 0.13 - 0.65, random.uniform(0.5, 1.0), 1.3, alpha=random.uniform(0.35, 0.8), out=-0.011)
            face.dirt(face.start + 0.15, face.end - 0.15, low[1] + 0.12, 0.5, 0.8, -0.0105)
        else:
            middle = (face.start + face.end) / 2
            for a in (face.start + 0.17, middle + 0.01):
                face.box(a, low[1] + 0.14, a + (face.end - face.start) / 2 - 0.18, high[1] - 0.14, -0.05, -0.012, METAL, tint, 0.015, 0.9)
                for y in (0.25, 0.5, 0.75):
                    face.box(a + 0.05, low[1] + height * y - 0.1, a + (face.end - face.start) / 2 - 0.23, low[1] + height * y + 0.1, -0.02, -0.006, METAL, dark, 0.01)
            for a in (face.start + 0.42, middle - 0.2, middle + 0.2, face.end - 0.42):
                face.tube([(a, low[1] + 0.08, 0.012), (a, high[1] - 0.08, 0.012)], 0.018, GALVANIZED, sides=8)
                face.box(a - 0.03, low[1] + 1.0, a + 0.2, low[1] + 1.05, 0.01, 0.04, METAL, GALVANIZED, 0.004)
            face.dirt(face.start + 0.15, face.end - 0.15, low[1] + 0.12, 0.5, 0.8, -0.004)
    for i in range(round((high[x] - low[x]) / 0.35)):
        p, q = low + 0.13, high - 0.13
        p[x] = low[x] + 0.2 + i * 0.35
        q[x] = p[x] + 0.17
        p[1], q[1] = high[1] - 0.06, high[1] - 0.03
        if q[x] < high[x] - 0.1:
            mesh.box(p, q, METAL, tint, 0.01)


def generator_set(low, high, tint=YELLOW):
    """Emergency generator in its housing: louvres, a control panel, doors and an exhaust on the roof."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    mesh.box(low, (high[0], 0.22, high[2]), METAL, BLACK, 0.02, 1.2, skip=("-y",))
    mesh.box((low[0] + 0.03, 0.2, low[2] + 0.03), (high[0] - 0.03, high[1] - 0.12, high[2] - 0.03), METAL, tint, 0.03, 0.9)
    mesh.box((low[0], high[1] - 0.14, low[2]), high, METAL, shade(tint, 0.82), 0.03, 0.9)
    for face in around(low, high):
        length = face.end - face.start
        if face.axis != x:
            count = 4
            for i in range(count):
                a = face.start + (i + 0.5) * length / count
                wide = length / count - 0.14
                if i in (0, 3):
                    louvre(face, a, 0.4, wide, 1.8, shade(tint, 0.9), 0.035)
                else:
                    face.box(a - wide / 2, 0.36, a + wide / 2, 2.3, -0.035, 0.006, METAL, shade(tint, 0.95), 0.012, 0.8)
                    face.box(a + wide / 2 - 0.14, 1.15, a + wide / 2 - 0.07, 1.4, 0, 0.035, METAL, BLACK, 0.006)
                    if i == 1:
                        face.decal("panel", a - 0.1, 1.65, 0.75, 0.75, out=0.011)
                    else:
                        face.decal("warning", a - 0.25, 1.75, 0.34, 0.34, out=0.011)
                        face.decal("hot", a + 0.2, 1.75, 0.34, 0.34, out=0.011)
        else:
            louvre(face, (face.start + face.end) / 2, 0.45, length - 0.5, 1.75, shade(tint, 0.9), 0.035)
        face.stripes(face.start + 0.05, face.end - 0.05, 0.11, 0.18, 0.005)
        face.dirt(face.start + 0.05, face.end - 0.05, 0.22, 0.4, 0.8, 0.013)
    middle = (low + high) / 2
    for shift in (-1.6, 1.7):
        p = middle.copy()
        p[x] += shift
        p[1] = high[1]
        mesh.lathe(p - (0, 0.03, 0), (0, 1, 0), [(0, 0.62), (0.05, 0.62), (0.05, 0.54), (0.032, 0.53)], METAL, DARK, 20)


def oil_transformer(low, high):
    """Large transformer that fills its box: fins on the long sides, a control box at the front."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    tint = (128, 148, 138)
    mesh.box(low, (high[0], 0.2, high[2]), CONCRETE, (210, 206, 198), 0.02, 1.0, skip=("-y",))
    inner = np.full(3, 0.14)
    inner[1] = 0
    inner[x] = 0.06
    mesh.box(low + inner + (0, 0.18, 0), high - inner - (0, 0.05, 0), METAL, tint, 0.02, 0.8)
    mesh.box((low[0], high[1] - 0.16, low[2]), high, METAL, shade(tint, 0.9), 0.03, 0.8)
    for face in around(low, high):
        if face.axis != x:
            groups = 4
            length = (face.end - face.start - 0.3) / groups
            for g in range(groups):
                start = face.start + 0.15 + g * length + 0.12
                for i in range(9):
                    a = start + i * (length - 0.24) / 8
                    face.box(a - 0.018, 0.34, a + 0.018, high[1] - 0.3, -0.16, 0, METAL, tint, 0.006, 1.1)
                for y in (0.36, high[1] - 0.4):
                    face.tube([(start - 0.05, y, -0.07), (start + length - 0.19, y, -0.07)], 0.05, shade(tint, 0.9), sides=8)
        else:
            m = (face.start + face.end) / 2
            face.box(m - 0.95, 0.4, m + 0.95, 2.3, -0.07, 0.02, METAL, shade(tint, 1.05), 0.012, 0.9)
            face.decal("panel", m - 0.4, 1.6, 0.75, 0.75, out=0.026)
            face.decal("voltage", m + 0.5, 1.65, 0.6, 0.6, out=0.026)
            face.box(m + 0.3, 0.6, m + 0.75, 1.1, 0, 0.05, METAL, GREY, 0.01)
            face.stripes(face.start + 0.05, face.end - 0.05, 0.1, 0.16, 0.005)


def target_platform(boxes):
    """Loading ramp of target A with its stairs."""
    low, high = boxes[0]
    mesh.box(low, high, CONCRETE, (238, 234, 226), 0.02, 0.75, skip=("-y",))
    for face in around(low, high):
        face.box(face.start - 0.008, high[1] - 0.12, face.end + 0.008, high[1] + 0.004, -0.09, 0.012, METAL, DARK, 0.006, 1.5)
        steps = [b for b in boxes[1:] if abs(((b[0] + b[1]) / 2)[face.axis] - face.plane) < 1.2]
        place = [(b[0][face.along], b[1][face.along]) for b in steps]
        spans = [(face.start, face.end)] if not place else [(face.start, place[0][0]), (place[0][1], face.end)]
        for a, b in spans:
            face.stripes(a + 0.02, b - 0.02, high[1] - 0.21, 0.16, 0.007)
            face.dirt(a, b, 0, 0.45, 0.9)
            for m in np.linspace(a, b, max(2, round((b - a) / 2.2)) + 1)[1:-1]:
                face.box(m - 0.28, 0.25, m + 0.28, 0.6, -0.02, 0.012, METAL, DARK, 0.006)
                face.decal("louvre", m, 0.425, 0.46, 0.28, out=0.016)
                face.decal("leak_1", m + 0.6, 0.45, 0.6, 0.6, alpha=0.5)
    for low, high in boxes[1:]:
        mesh.box(low, high, CONCRETE, (226, 222, 214), 0.012, 0.8, skip=("-y",))
        for face in around(low, high):
            if face.end - face.start > 1 and abs(face.plane) < abs(25.5 if face.axis == 0 else 100):
                face.box(face.start + 0.02, high[1] - 0.05, face.end - 0.02, high[1] + 0.003, -0.05, 0.004, METAL, YELLOW, 0.003)


def light_mast(low, high):
    """Concrete foot with a steel mast and four lamps far above."""
    inner = np.array((0.04, 0, 0.04))
    mesh.box(low + inner, high - inner, CONCRETE, WHITE, 0.03, 0.8, skip=("-y",))
    mesh.box(low, (high[0], 0.5, high[2]), CONCRETE, (220, 216, 208), 0.03, skip=("-y",))
    mesh.box((low[0], high[1] - 0.25, low[2]), high, CONCRETE, (228, 224, 216), 0.03)
    for face in around(low, high):
        face.mark("hazard", (face.start + face.end) / 2, 1.05, 0.7, 0.3, WHITE, 1, -0.034)
        face.dirt(face.start, face.end, 0, 0.45, 0.9)
    x, z = (low[0] + high[0]) / 2, (low[2] + high[2]) / 2
    top = high[1]
    mesh.lathe((x, top, z), (0, 1, 0), [(0, 0.3), (0.04, 0.3), (0.05, 0.14), (6.5, 0.08)], METAL, GALVANIZED, 12)
    mesh.beam((x - 1.1, top + 6.5, z), (x + 1.1, top + 6.5, z), 0.09, 0.09, METAL, GALVANIZED)
    face = Face((x - 1, 0, z), (x + 1, 1, z), "+z")
    for i in range(4):
        a = x - 0.95 + i * 0.63
        face.box(a - 0.2, top + 6.55, a + 0.2, top + 6.95, 0.0, 0.16, METAL, DARK, 0.02)
        face.box(a - 0.16, top + 6.59, a + 0.16, top + 6.91, 0.15, 0.175, "lamp", WHITE, 0.004)


# ---------- Outer walls ----------

def outer_wall(face, bay, body, body_tint, frame, frame_tint, holes=()):
    """Inner side of a wall around the area. holes: parts (from, to) that are built separately."""
    count = round((face.end - face.start) / bay)
    edges = [face.start + (face.end - face.start) * i / count for i in range(count + 1)]
    free = []
    for a, b in zip(edges, edges[1:]):
        middle = (a + b) / 2
        if any(h0 < middle < h1 for h0, h1 in holes):
            continue
        free.append((a, b))
        face.box(a, 0.85, b, 6.8, -0.4, -0.03, body, shade(body_tint, random.uniform(0.95, 1.0)), 0, 0.95)
        face.box(a, 0, b, 0.95, -0.4, 0.03, CONCRETE, shade((216, 212, 204), random.uniform(0.92, 1.0)), 0.015, 0.9)
        face.box(a, 6.75, b, 7.0, -0.55, 0.09, CONCRETE, (228, 224, 216), 0.02, 1.2)
        face.box(a, 3.55, b, 3.72, -0.05, 0.05, CONCRETE if body != CLADDING else METAL, (228, 224, 216) if body != CLADDING else frame_tint, 0.015, 1.2)
        face.dirt(a, b, 0, 0.75, 0.9, 0.034)
        for _ in range(3):
            face.decal(str(random.choice(["leak_1", "leak_2"])), random.uniform(a + 0.6, b - 0.6), 5.75, random.uniform(0.7, 1.5), 1.95, alpha=random.uniform(0.35, 0.75), out=-0.025)
        if random.random() < 0.4:
            face.decal("moss", middle + random.uniform(-1, 1), 0.25, 2.4, 0.5, alpha=0.7, out=0.036)
        if random.random() < 0.35:
            face.decal("crack", middle + random.uniform(-1, 1), 2.2, 2.0, 2.0, alpha=0.8, out=-0.024)
        # The ground next to the wall
        place = face.point(middle, 0, 0.3)
        yaw = math.degrees(math.atan2(face.right[2], face.right[0]))
        for part in (-0.25, 0.25):
            shift = face.point(middle + part * (b - a), 0, 0.3)
            ground("dirt", shift[0], shift[2], (b - a) / 2 + 0.05, 0.6, yaw + 180, alpha=random.uniform(0.6, 0.95), flip=random.random() < 0.5)
        del place
    for a in edges:
        if any(h0 + 0.1 < a < h1 - 0.1 for h0, h1 in holes):
            continue
        face.box(a - 0.26, 0, a + 0.26, 6.8, -0.1, 0.09, frame, frame_tint, 0.02, 1.0)
        face.box(a - 0.32, 0, a + 0.32, 0.45, -0.1, 0.12, CONCRETE, (214, 210, 202), 0.02)
    return free


def west_wall(face):
    """Old brick wall behind target B."""
    outer_wall(face, 5.4, BRICK, (255, 246, 240), CONCRETE, (232, 228, 220))
    wall_pipes(face, -32, 32, 5.75, (GALVANIZED, OCHRE, GREEN))
    big_letter(face, -13.55, 4.55, 1.75, "b")
    for z in (27.1, 5.4, -27.1):
        door(face, z + 0.2, 1.1, 2.15, tint=GREEN)
    for z in (21.6, 16.2, 0.0, -5.4, -21.6):
        flood_light(face, z + 1.2, 4.75)
        downpipe(face, z + 0.5, 0, 5.2)
    for z, name in ((13.2, "no_fire"), (-2.7, "helmet"), (-24.6, "warning"), (24.0, "extinguisher")):
        face.decal(name, z, 2.0, 0.55, 0.55, out=-0.02)
    for z in (18.9, 8.1, 2.4, -18.9):
        window(face, z, 2.4, 4.05, 5.2, 5, 2, 0.12, back=0.03)
    cable_tray(face, 14.0, 31.5, 3.2, 0.05)
    cabinet_wall(face, 10.6, 3)


def cabinet_wall(face, along, count):
    """Flat fuse boxes on a wall."""
    for i in range(count):
        a = along + i * 0.62
        face.box(a - 0.27, 1.0, a + 0.27, 1.9, -0.03, 0.09, METAL, GREY, 0.012)
        face.box(a - 0.23, 1.05, a + 0.23, 1.85, 0.08, 0.1, METAL, shade(GREY, 0.94), 0.006)
        face.decal("voltage", a, 1.6, 0.2, 0.2, out=0.104)
        face.decal("switches" if i % 2 else "gauge", a, 1.28, 0.3 if i % 2 else 0.22, 0.15 if i % 2 else 0.22, out=0.104)
        face.tube([(a, 1.9, 0.045), (a, 3.5, 0.045)], 0.022, DARK, clamps=0.8, sides=6)


def east_wall(face):
    """Concrete wall with large pipes behind target A."""
    outer_wall(face, 5.4, CONCRETE, (240, 236, 228), METAL, (92, 110, 128))
    wall_pipes(face, -32, 32, 5.6, (GALVANIZED, GALVANIZED, RED), 0.12, 0.34, 0.2)
    big_letter(face, -13.55, 4.5, 1.7, "a")
    for z in (27.1, 0.0, -21.6):
        door(face, z + 2.7, 1.1, 2.15, tint=BLUE, sign="exit" if z else "extinguisher")
    for z in (21.6, 10.8, -5.4, -27.0):
        flood_light(face, z + 1.0, 4.65)
        for i, tint in enumerate((OCHRE, GALVANIZED)):
            face.tube([(z + 2.0 + i * 0.22, 0.0, 0.06), (z + 2.0 + i * 0.22, 5.4, 0.06)], 0.045, tint, clamps=1.4)
    for z, name in ((16.6, "helmet"), (5.6, "hot"), (-8.6, "voltage"), (-24.9, "no_fire")):
        face.decal(name, z, 2.0, 0.55, 0.55, out=-0.02)
    for z in (18.9, -29.7):
        louvre(face, z, 1.4, 2.6, 1.7, GREY, 0.03)
    cabinet_wall(face, 7.4, 4)
    cable_tray(face, -8.0, 14.0, 3.2, 0.05)


def south_wall(face):
    """Wall with the main gate behind the attackers."""
    outer_wall(face, 5.43, BRICK, (255, 246, 240), CONCRETE, (232, 228, 220), [(-5.4, 5.4)])
    # Gate of two sliding wings
    face.box(-5.43, 5.1, 5.43, 6.8, -0.4, -0.02, BRICK, (255, 246, 240), 0, 0.95)
    face.box(-5.43, 6.75, 5.43, 7.0, -0.55, 0.09, CONCRETE, (228, 224, 216), 0.02, 1.2)
    face.box(-5.45, 4.8, 5.45, 5.15, -0.3, 0.12, METAL, DARK, 0.02, 1.5)
    for a in (-5.43, 5.43):
        face.box(a - 0.35, 0, a + 0.35, 6.8, -0.1, 0.1, CONCRETE, (232, 228, 220), 0.03, 1.0)
        for y in (0.45, 1.35, 2.25):
            face.mark("hazard", a, y, 0.62, 0.3, WHITE, 1, 0.105)
    for a, b in ((-5.1, -0.015), (0.015, 5.1)):
        face.box(a, 0, b, 4.8, -0.3, -0.02, METAL, GREEN, 0.01, 0.9)
        for i in range(5):
            p = a + (b - a - 0.14) * i / 4
            face.box(p, 0.04, p + 0.14, 4.8, -0.05, 0.045, METAL, shade(GREEN, 0.85), 0.012, 1.0)
        for y in (0.04, 1.6, 3.2, 4.62):
            face.box(a, y, b, y + 0.16, -0.05, 0.05, METAL, shade(GREEN, 0.85), 0.012, 1.2)
        for i in range(3):
            face.decal(str(random.choice(["rust_1", "rust_2"])), a + 0.9 + i * 1.6, 2.3, 0.9, 1.5, alpha=0.55, out=-0.014)
        face.stripes(a, b, 0.13, 0.14, 0.055)
        face.dirt(a, b, 0.2, 0.6, 0.9, -0.013)
    face.mark("1", -2.55, 2.5, 0.8, 1.55, MARK_WHITE, 0.9, -0.012)
    face.mark("2", 2.55, 2.5, 0.8, 1.55, MARK_WHITE, 0.9, -0.012)
    for x in (-3.5, 3.5):
        flood_light(face, x, 5.25)
    for x in (-24.5, 23.6):
        door(face, x, 1.5, 2.15, tint=GREEN, double=True)
    for x in (-32.5, -13.6, 13.6, 32.5):
        flood_light(face, x, 4.75)
    for x in (-18.9, 18.9, 29.8, -29.8, 8.2, -8.2):
        window(face, x, 2.6, 4.05, 5.2, 5, 2, 0.15, back=0.03)
    cable_tray(face, -37, -6, 3.2, 0.05)
    cable_tray(face, 6, 37, 3.2, 0.05)
    for x, name in ((-9.3, "helmet"), (9.3, "no_entry"), (-16, "extinguisher")):
        face.decal(name, x, 2.0, 0.6, 0.6, out=-0.02)


def north_wall(face):
    """Front of the turbine hall behind the defenders, with a large window."""
    paint, frame = (176, 192, 200), (84, 104, 124)
    outer_wall(face, 5.43, CLADDING, paint, METAL, frame, [(-10.9, 10.9)])
    low, high, half = 0.95, 5.2, 10.86
    face.box(-half, 0, half, low, -0.45, 0.04, CONCRETE, (216, 212, 204), 0.015, 0.9)
    face.box(-half, high, half, 6.8, -0.4, -0.03, CLADDING, paint, 0, 0.95)
    face.box(-half, 6.75, half, 7.0, -0.55, 0.09, CONCRETE, (228, 224, 216), 0.02, 1.2)
    face.dirt(-half, half, 0, 0.6, 0.85, 0.045)
    face.box(-half, high - 0.02, half, high + 0.28, -0.2, 0.08, METAL, frame, 0.015, 1.5)
    face.box(-half, low - 0.02, half, low + 0.1, -0.2, 0.07, METAL, frame, 0.015, 1.5)
    count = 14
    for i in range(count + 1):
        a = -half + 2 * half * i / count
        thick = 0.12 if i % 2 == 0 else 0.05
        face.box(a - thick / 2, low, a + thick / 2, high, -0.15, 0.05 if i % 2 == 0 else 0.0, METAL, frame, 0.008)
    for y in (2.3, 3.75):
        face.box(-half, y - 0.03, half, y + 0.03, -0.12, 0.0, METAL, frame, 0.008)
    for i in range(count):
        a, b = (-half + 2 * half * k / count for k in (i, i + 1))
        face.flat(a, low, b, high, -0.045, "pane", WHITE)
    for x in (-24.4, 24.4):
        door(face, x, 1.5, 2.15, tint=BLUE, double=True)
        flood_light(face, x, 4.75)
    for x in (-19.1, 19.1, -29.8, 29.8, -35.4, 35.4):
        window(face, x, 2.6, 4.15, 5.4, 5, 2, 0.2, back=0.03)
    for x in (-13.6, 13.6):
        louvre(face, x, 1.4, 2.6, 1.7, GREY, 0.03)
        flood_light(face, x, 4.75)
    for x, name in ((-11.6, "helmet"), (11.6, "hot"), (-16.8, "exit"), (17.0, "extinguisher")):
        face.decal(name, x, 2.35 if abs(x) < 12 else 2.0, 0.55, 0.55, out=-0.02 if abs(x) > 12 else 0.05)


# ---------- Behind the walls ----------

def turbine_hall():
    """Room behind the large window in the north."""
    mesh.group = "hall"
    back, side, top = -44.0, 13.5, 8.0
    mesh.box((-side, -0.1, back), (side, 0.02, -32.5), FLOOR, (225, 215, 200), 0, 1.4, skip=("-y", "-x", "+x", "-z", "+z"))
    mesh.sheet((-side, 0, back), (1, 0, 0), (0, 1, 0), 2 * side, top, CLADDING, (206, 208, 200), 1.4)
    mesh.sheet((-side, 0, -32.45), (0, 0, -1), (0, 1, 0), 11.6, top, CONCRETE, WHITE, 1.4)
    mesh.sheet((side, 0, back), (0, 0, 1), (0, 1, 0), 11.6, top, CONCRETE, WHITE, 1.4)
    mesh.sheet((-side, top, back), (1, 0, 0), (0, 0, 1), 2 * side, 11.6, CLADDING, (150, 152, 150), 1.4)
    axis, z = 2.55, -35.75
    # Foundation, turbine with its stages, coupling, generator
    mesh.box((-9.5, 0, z - 1.9), (9.5, 0.9, z + 1.9), CONCRETE, (232, 228, 220), 0.04, 1.2)
    casing = [(0, 0.5), (0.25, 0.5), (0.25, 0.95), (0.4, 0.95), (0.4, 0.8), (1.6, 0.95), (1.6, 1.15), (1.78, 1.15), (1.78, 1.0), (3.4, 1.35), (3.4, 1.55), (3.6, 1.55), (3.6, 1.4), (5.6, 1.62), (5.6, 1.78), (5.8, 1.78), (5.8, 1.6), (7.4, 1.2), (7.4, 0.5), (8.2, 0.5)]
    mesh.lathe((-9.0, axis, z), (1, 0, 0), casing, METAL, (128, 176, 184), 30)
    for at, radius in ((1.69, 1.15), (3.5, 1.55), (5.7, 1.78)):
        for i in range(24):
            angle = 2 * math.pi * i / 24
            p = np.array((-9.0 + at, axis + math.sin(angle) * (radius - 0.07), z + math.cos(angle) * (radius - 0.07)))
            mesh.rod(p - (0.13, 0, 0), p + (0.13, 0, 0), 0.032, METAL, DARK, 6)
    mesh.rod((-1.2, axis, z), (0.8, axis, z), 0.28, METAL, GALVANIZED, 18)
    mesh.lathe((-0.4, axis, z), (1, 0, 0), [(0, 0.55), (0.25, 0.55), (0.25, 0.45), (0.35, 0.45), (0.35, 0.55), (0.6, 0.55)], METAL, YELLOW, 24)
    mesh.lathe((0.7, axis, z), (1, 0, 0), [(0, 0.7), (0.2, 1.3), (0.5, 1.45), (5.6, 1.45), (5.9, 1.3), (6.1, 0.7)], METAL, (134, 156, 188), 30)
    for i in range(9):
        mesh.lathe((1.5 + i * 0.52, axis, z), (1, 0, 0), [(0, 1.45), (0, 1.53), (0.12, 1.53), (0.12, 1.45)], METAL, (84, 102, 128), 30, False)
    mesh.box((1.4, 0.9, z - 1.2), (6.0, 1.6, z + 1.2), METAL, (84, 102, 128), 0.03, 1.2)
    mesh.box((6.8, 0.9, z - 0.7), (8.6, 3.0, z + 0.7), METAL, GREY, 0.03, 1.0)
    panel = Face((6.8, 0.9, z - 0.7), (8.6, 3.0, z + 0.7), "+z")
    panel.decal("panel", 7.3, 2.2, 0.8, 0.8)
    panel.decal("screen", 8.15, 2.3, 0.7, 0.35)
    # Steam pipes
    for x, reach in ((-8.0, 2.6), (-5.6, 3.0)):
        mesh.tube([(x, axis + 0.7, z), (x, 6.2, z), (x, 6.2, z - reach), (x, 6.2, back)], 0.32, METAL, GALVANIZED, 16, 0.7, 2.2)
    mesh.tube([(-3.4, axis + 1.2, z), (-3.4, 5.4, z), (3.0, 5.4, z), (3.0, 5.4, back)], 0.42, METAL, (190, 178, 150), 16, 0.8, 2.6)
    for y in (3.9, 4.5):
        mesh.tube([(-13.4, y, back + 0.5), (13.4, y, back + 0.5)], 0.14, METAL, OCHRE if y > 4 else GREEN, 12, flanges=4)
    # Walkway behind the machine and a crane under the roof
    railing([(-9.3, z + 1.75), (9.3, z + 1.75)], 0.9)
    mesh.box((-13.4, 3.0, back), (13.4, 3.12, back + 1.6), METAL, STEEL, 0.02, 2.5)
    railing([(-13.3, back + 1.55), (13.3, back + 1.55)], 3.12)
    for rail in (-33.3, back + 1.2):
        mesh.box((-13.4, 6.9, rail - 0.12), (13.4, 7.25, rail + 0.12), METAL, YELLOW, 0.02, 2.5)
    mesh.box((3.6, 7.1, back + 1), (4.3, 7.75, -33.2), METAL, YELLOW, 0.02, 2.0)
    mesh.box((3.4, 6.7, z - 0.5), (4.5, 7.2, z + 0.4), METAL, DARK, 0.03)
    mesh.rod((3.95, 5.7, z), (3.95, 6.8, z), 0.03, METAL, BLACK, 6)
    for x in np.arange(-11, 11.1, 4.4):
        for lamp in (-34.2, -38.2, -42.0):
            mesh.box((x - 0.75, 7.78, lamp - 0.12), (x + 0.75, 7.95, lamp + 0.12), METAL, GREY, 0.01)
            mesh.box((x - 0.7, 7.74, lamp - 0.08), (x + 0.7, 7.79, lamp + 0.08), "lamp", WHITE, 0.005)
    wall = Face((-side, 0, back - 1), (side, top, back), "+z")
    for a in (-10, -5, 0, 5, 10):
        wall.box(a - 1.6, 5.0, a + 1.6, 6.6, 0, 0.05, METAL, DARK, 0.01)
        wall.flat(a - 1.5, 5.1, a + 1.5, 6.5, 0.055, "glow")
    for a in np.arange(-12, 12.1, 1.0):
        wall.box(a - 0.45, 0, a + 0.45, 2.2, 0, 0.5, METAL, GREY, 0.015)
        wall.decal(str(random.choice(["panel", "switches", "screen"])), a, 1.6, 0.6, 0.5, out=0.505)
    mesh.group = "map"


def tower(x, z, height, radius):
    """Cooling tower."""
    profile = []
    for t in np.linspace(0, 1, 15):
        waist = 0.72
        profile.append((5 + t * (height - 5), radius * (0.58 + 0.42 * ((abs(t - waist) / waist) ** 1.7))))
    mesh.lathe((x, 0, z), (0, 1, 0), profile, METAL, (190, 186, 178), 40, False)
    mesh.lathe((x, 0, z), (0, 1, 0), [(height - 2, profile[-1][1] - 0.6), (height, profile[-1][1] - 0.5)], CONCRETE, (150, 148, 144), 40, False, True)
    mesh.lathe((x, 0, z), (0, 1, 0), [(height - 1.2, profile[-1][1] + 0.1), (height - 1.2, profile[-1][1] + 0.7), (height + 0.2, profile[-1][1] + 0.7), (height + 0.2, profile[-1][1] - 0.6)], CONCRETE, (235, 230, 222), 40, False)


def chimney(x, z, height, radius):
    bands = 9
    for i in range(bands):
        r0, r1 = (radius * (1 - 0.35 * k / bands) for k in (i, i + 1))
        low, high = height * i / bands, height * (i + 1) / bands
        red = i >= bands - 5 and (bands - i) % 2 == 1
        mesh.lathe((x, 0, z), (0, 1, 0), [(low, r0), (high, r1)], METAL, (170, 62, 48) if red else (200, 197, 190), 20, i == bands - 1)
    for t in (0.55, 0.8, 0.97):
        mesh.lathe((x, 0, z), (0, 1, 0), [(height * t, radius * (1 - 0.35 * t)), (height * t, radius * 1.25), (height * t + 0.5, radius * 1.25), (height * t + 0.5, radius * (1 - 0.35 * t))], METAL, DARK, 20, False)


def pylon(x, z, height, yaw):
    side = np.array((math.cos(yaw), 0, math.sin(yaw)))
    front = np.array((-side[2], 0, side[0]))
    base = np.array((x, 0, z), dtype=float)

    def corner(s, f, h):
        w = 4.2 * (1 - h / height) + 0.5
        return base + side * s * w + front * f * w + (0, h, 0)

    levels = np.linspace(0, height, 8)
    for s, f in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        mesh.beam(corner(s, f, 0), corner(s, f, height), 0.3, 0.3, METAL, STEEL)
    for a, b in zip(levels, levels[1:]):
        for (s0, f0), (s1, f1) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            mesh.beam(corner(s0, f0, a), corner(s1, f1, b), 0.16, 0.16, METAL, STEEL)
    ends = []
    for h, w in ((height * 0.72, 9), (height * 0.86, 7), (height * 0.98, 5)):
        for s in (-1, 1):
            tip = base + side * s * w + (0, h, 0)
            mesh.beam(base + (0, h + 1.4, 0), tip, 0.2, 0.2, METAL, STEEL)
            mesh.beam(base + (0, h - 0.4, 0), tip, 0.2, 0.2, METAL, STEEL)
            ends.append(tip - (0, 1.8, 0))
            mesh.beam(tip, tip - (0, 1.8, 0), 0.14, 0.14, METAL, (110, 70, 56))
    return ends


def surroundings():
    """What can be seen above the walls. The sun comes from the south west, so nothing tall stands there."""
    mesh.group = "far"
    # Upper part of the turbine hall
    low, high = np.array((-27.2, 6.9, -56.0)), np.array((27.2, 13.5, -32.55))
    mesh.box(low, high, CLADDING, (176, 192, 200), 0, 3, skip=("-y",))
    front = Face(low, high, "+z")
    for y in (7.0, 9.0, 12.9):
        front.box(-27.3, y, 27.3, y + (0.6 if y > 12 else 0.18), -0.1, 0.12, METAL, (84, 104, 124), 0.02, 4)
    for i in range(10):
        a = -27.2 + 54.4 * (i + 0.5) / 10
        window(front, a, 4.0, 9.7, 12.2, 8, 3, 0.1, back=0, sill=False)
        front.box(a - 2.72 - 0.15, 7, a - 2.72 + 0.15, 13.4, -0.1, 0.14, METAL, (84, 104, 124), 0.02, 3)
    for x in range(-22, 23, 11):
        vent(x, 13.5, -36, 1.0, 1.5)
        cooler((x + 3, 13.5, -38), (x + 7, 15.3, -34.5))
    # Boiler house with its steel frame
    mesh.box((-44, 0, -96), (-6, 46, -64), CLADDING, (190, 184, 170), 0, 6)
    mesh.box((-40, 46, -92), (-18, 54, -70), CLADDING, (168, 178, 184), 0, 6)
    boiler = Face((-44, 0, -96), (-6, 46, -64), "+z")
    for x in np.arange(-44, -5.9, 6.33):
        boiler.box(x - 0.4, 0, x + 0.4, 46, 0, 0.6, METAL, (116, 88, 70), 0.05)
    for y in (16, 24, 32, 40):
        boiler.box(-44, y, -6, y + 0.8, 0, 0.5, METAL, (116, 88, 70), 0.05)
        for x in np.arange(-41, -8, 6.33):
            boiler.flat(x - 1.6, y + 2.5, x + 1.9, y + 5, 0.1, "window", (120, 134, 142))
    mesh.box((-4, 0, -88), (22, 26, -66), CLADDING, (172, 188, 196), 0, 6)
    mesh.tube([(-6, 34, -72), (4, 34, -72), (4, 26, -72)], 1.6, METAL, GALVANIZED, 14, 3.5)
    mesh.tube([(-6, 28, -78), (12, 28, -78), (12, 24, -78)], 1.8, METAL, GALVANIZED, 14, 3.5)
    # Sloping conveyor to the bunker
    a, b = np.array((62.0, 6.0, -84.0)), np.array((-6.0, 42.0, -84.0))
    mesh.beam(a, b, 3.4, 3.2, CLADDING, (186, 176, 150))
    for t in (0.25, 0.5, 0.75):
        p = a + (b - a) * t
        for s in (-1.4, 1.4):
            mesh.beam((p[0] - 2.4, 0, p[2] + s), (p[0], p[1] - 1.6, p[2] + s), 0.5, 0.5, METAL, STEEL)
            mesh.beam((p[0] + 2.4, 0, p[2] + s), (p[0], p[1] - 1.6, p[2] + s), 0.5, 0.5, METAL, STEEL)
    tower(92, -150, 92, 36)
    tower(24, -190, 92, 36)
    chimney(-62, -92, 104, 4.4)
    chimney(-2, -112, 86, 3.6)
    # Storage tanks and a pipe rack behind the eastern wall
    for x, z, r, h, tint in ((54, -20, 8.5, 15, (228, 226, 216)), (56, 4, 9.5, 13, (214, 216, 212)), (53, 25, 7, 12, (206, 190, 158))):
        mesh.lathe((x, 0, z), (0, 1, 0), [(0, r), (h, r), (h + 1.8, 0.4)], METAL, tint, 40, False)
        for y in np.arange(2.5, h, 2.5):
            mesh.lathe((x, y, z), (0, 1, 0), [(0, r), (0, r + 0.12), (0.12, r + 0.12), (0.12, r)], METAL, shade(tint, 0.85), 40, False)
        ring = [(x + math.cos(t) * (r - 0.1), z + math.sin(t) * (r - 0.1)) for t in np.linspace(0, 2 * math.pi, 25)]
        for h2 in (0.55, 1.1):
            mesh.tube([(p, h + h2, q) for p, q in ring], 0.04, METAL, YELLOW, 5, 0.1)
        for p, q in ring[:-1]:
            mesh.rod((p, h, q), (p, h + 1.1, q), 0.04, METAL, YELLOW, 5, False)
    for y, tint in ((8.6, GALVANIZED), (9.5, OCHRE), (10.4, GALVANIZED)):
        mesh.tube([(43.0, y, -60), (43.0, y, 60)], 0.35, METAL, tint, 12, flanges=8)
    for z in range(-54, 55, 12):
        for x in (42.0, 44.0):
            mesh.beam((x, 0, z), (x, 11, z), 0.3, 0.3, METAL, STEEL)
        for y in (8.1, 9.05, 11):
            mesh.beam((42, y, z), (44, y, z), 0.25, 0.2, METAL, STEEL)
    # Ground outside, seen by those who watch from above
    mesh.sheet((-300, -0.06, 300), (1, 0, 0), (0, 0, -1), 600, 600, ASPHALT, (225, 220, 208), 40)
    # Low halls and silos in the south and west: their shadows end at the walls
    saw = (-34, 26)
    mesh.box((saw[0], 0, 46), (saw[1], 9.5, 66), BRICK, (240, 226, 216), 0, 3, skip=("-y",))
    for x in np.arange(saw[0], saw[1], 7.5):
        mesh.extrude([(x, 9.5), (x + 7.5, 9.5), (x + 7.5, 14.0)], 46, 66, 2, METAL, (120, 118, 114))
        mesh.sheet((x + 7.52, 9.9, 65), (0, 0, -1), (0, 1, 0), 18, 3.6, "window", (120, 134, 142))
    works = Face((saw[0], 0, 46), (saw[1], 9.5, 66), "-z")
    for i in range(12):
        works.box(saw[0] + 5 * i + 0.6, 6.4, saw[0] + 5 * i + 4.2, 9.0, 0, 0.12, METAL, DARK, 0)
        works.flat(saw[0] + 5 * i + 0.75, 6.55, saw[0] + 5 * i + 4.05, 8.85, 0.13, "window", (120, 134, 142))
    for z in (-14, -3.5, 7):
        mesh.lathe((-55, 0, z), (0, 1, 0), [(0, 4.6), (17, 4.6), (20.5, 0.8), (20.5, 0.6), (21.3, 0.6)], CONCRETE, (236, 230, 220), 28)
    mesh.box((-57, 20.8, -16), (-53, 23.4, 9), CLADDING, (186, 176, 150), 0, 5)
    # Power lines
    masts = [pylon(130, -60, 44, 0.2), pylon(150, 60, 44, 0.0), pylon(-120, -130, 44, 1.2)]
    for start, end in zip(masts[0], masts[1]):
        points = [start + (end - start) * t - np.array((0, 26 * t * (1 - t), 0)) for t in np.linspace(0, 1, 9)]
        mesh.tube(points, 0.07, METAL, BLACK, 4, 0.5)
    mesh.group = "map"


# ---------- The whole map ----------

STYLES = {  # (x, z) of a box -> how it looks
    (-19.5, 20.75): ("blast",), (19.5, 20.75): ("cabinets", GREY), (0.0, 17.65): ("blast",), (-32.1, -1.35): ("cabinets", (150, 172, 160)), (32.1, -0.15): ("masonry",),
    (-6.2, -10.75): ("cabinets", GREY), (6.2, -11.75): ("blast",), (24.0, -3.95): ("blast",), (27.0, -22.95): ("cabinets", CREAM), (-4.25, -23.35): ("masonry",), (4.25, -23.35): ("masonry",),
    (-36.2, 9.8): ("steel", GREEN), (36.1, 11.1): ("concrete",), (-9.75, 4.9): ("concrete",), (9.75, 5.7): ("steel", BLUE), (0.0, -17.0): ("concrete",), (-29.8, -6.1): ("steel", OCHRE), (27.6, -11.1): ("steel", RED),
    (-36.35, -10.9): ("container", (104, 142, 176), "3"), (-19.15, -6.5): ("generator", YELLOW), (35.15, -13.4): ("transformer",),
    (-10.0, 13.8): ("tank",), (10.4, 14.6): ("wood",), (-31.0, 5.0): ("wood",), (-37.2, 3.2): ("steel_crate", GREEN), (31.0, 6.6): ("steel_crate", BLUE), (31.05, 6.5): ("wood",), (37.1, 2.2): ("tank",),
    (-6.2, -5.4): ("steel_crate", GREEN), (6.4, -5.6): ("wood",), (12.6, -3.4): ("steel_crate", OCHRE), (-12.8, -3.6): ("wood",), (-28.6, -12.0): ("steel_crate", GREEN), (-27.4, -12.1): ("wood",),
    (-31.0, -19.9): ("tank",), (28.8, -16.8): ("wood",), (23.3, -14.6): ("steel_crate", BLUE), (19.6, -4.7): ("wood",), (33.0, -5.4): ("tank",), (18.0, -20.6): ("steel_crate", GREEN), (-15.9, -30.2): ("steel_crate", BLUE),
}


def cover(center, low, high, kind):
    style = STYLES.get((round(center[0], 2), round(center[2], 2)), ("wood",))
    if kind == "container" and style[0] == "wood":
        # Two containers on top of each other
        upper = low[1] > 1
        style = ("container", (182, 88, 70) if not upper else (126, 146, 120), "4" if upper else "6")
    name, more = style[0], style[1:]
    tone = shade((255, 252, 244), random.uniform(0.88, 1.0))
    {"blast": blast_wall, "cabinets": cabinet_row, "masonry": masonry, "steel": steel_barrier, "concrete": concrete_barrier, "container": freight_container,
     "generator": generator_set, "transformer": oil_transformer, "tank": liquid_tank, "steel_crate": steel_crate, "wood": lambda a, b: wooden_crate(a, b, tone)}[name](low, high, *more)


def build(data):
    boxes = []
    for entry in data["boxes"]:
        center, size = np.array(entry["center"], dtype=float), np.array(entry["size"], dtype=float)
        boxes.append((center - size / 2, center + size / 2, entry["material"].split(":")[1]))
    floor()
    floor_details(boxes)
    platforms = []
    for (low, high, kind), entry in zip(boxes, data["boxes"]):
        center = entry["center"]
        if kind == "wall":
            side = ("+x" if center[0] < 0 else "-x") if abs(center[0]) > 30 else ("+z" if center[2] < 0 else "-z")
            {"+x": west_wall, "-x": east_wall, "-z": south_wall, "+z": north_wall}[side](Face(low, high, side))
        elif kind == "building":
            {-22: machine_hall, 22: boiler_house, 0: control_building, -12: pump_house, 12: switch_house}[round(center[0])](low, high)
        elif kind == "platform":
            platforms.append((low, high))
        elif kind == "pillar":
            light_mast(low, high)
        elif kind != "floor":
            cover(center, low, high, kind)
    target_platform(platforms)

    # Target areas: border exactly as the zone, letter in the middle
    for label in data["labels"]:
        zone = next(z for z in data["zones"] if z["name"] == f"site_{label['text'].lower()}")
        (x, _, z), (w, _, d), y = zone["center"], zone["size"], label["position"][1]
        frame_lines(x - w / 2, z - d / 2, x + w / 2, z + d / 2, 0.16, MARK_YELLOW, y)
        ground(label["text"].lower(), label["position"][0], label["position"][2], 3.2, 3.2, 0, y, MARK_YELLOW, 0.95, "markings")
    hazard_ground((-31.3, -9.2), (-22.7, -9.2), 0.3)
    hazard_ground((-31.3, -17.8), (-22.7, -17.8), 0.3)
    for x, z, size in ((22.6, -16.6, 2.2), (29, -14.0, 1.8)):
        ground("oil", x, z, size, size, 0, 1.0, alpha=0.7)
    ground("crack", 26.8, -15.6, 2.4, 2.4, 0, 1.0)

    # Signs on the wall in the middle show both ways
    middle = next((low, high) for low, high, _ in boxes if abs(low[2] - 17.4) < 0.01)
    south = Face(*middle, "+z")
    for along, letter, flip in ((-1.75, "b", False), (1.75, "a", True)):
        south.mark("arrow", along - 0.75 * (1 if not flip else -1), 1.6, 1.15, 1.0, MARK_YELLOW, 0.95, 0.03, flip)
        south.mark(letter, along + 0.55 * (1 if not flip else -1), 1.6, 1.0, 1.1, MARK_YELLOW, 0.95, 0.03)
    for center, letter, side in (((24.0, -3.95), "a", "+z"),):
        low, high = next((low, high) for low, high, _ in boxes if abs((low[0] + high[0]) / 2 - center[0]) < 0.01 and abs((low[2] + high[2]) / 2 - center[1]) < 0.01)
        Face(low, high, side).mark(letter, center[0], 1.55, 1.3, 1.4, MARK_YELLOW, 0.95, 0.03)

    bridge((-14, 6.4), (-5, 6.4), 4.45, tints=(GALVANIZED, OCHRE, RED))
    bridge((5, 6.2), (14, 6.2), 4.45, tints=(GALVANIZED, GREEN, GALVANIZED))
    bridge((-9, -14.8), (9, -14.8), 4.75, tints=(GALVANIZED, OCHRE, GALVANIZED))
    bridge((-38, 10.8), (-30, 10.8), 4.5, tints=(GALVANIZED, GREEN))
    bridge((30, 13.2), (38, 13.2), 4.5, tints=(GALVANIZED, RED))
    turbine_hall()
    surroundings()
    return boxes


# ---------- Dirt, shade, checks ----------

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


FLAT = ("decals", "markings", "pane", "lamp", "glow", "window")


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
        if piece["material"] in ("pane", "lamp", "glow"):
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


def split_groups():
    """The engine only draws the parts that are in view, so the map is cut into fields."""
    for piece in mesh.pieces:
        if piece["group"] == "map":
            x, _, z = piece["positions"].mean(0)
            piece["group"] = f"field_{int(np.clip((x + 38) // 25.4, 0, 2))}_{int(np.clip((z + 32) // 21.4, 0, 2))}"


def check(boxes):
    """Nothing may stand out where a player can get, and every box must have a body."""
    lows, highs = np.array([b[0] for b in boxes]), np.array([b[1] for b in boxes])
    far, problems = 0.0, []
    for piece in mesh.pieces:
        if piece["group"] == "hall" and piece["positions"][:, 2].max() > -32.4:
            problems.append(f"{piece['material']} of the turbine hall stands outside at {np.round(piece['positions'][piece['positions'][:, 2].argmax()], 2)}")
        if piece["group"] in ("far", "hall"):
            continue
        # Only the triangles near the ground, with a few points on each.
        corners = piece["positions"][piece["faces"]]
        weights = np.array([(1, 0, 0), (0, 1, 0), (0, 0, 1), (0.5, 0.5, 0), (0, 0.5, 0.5), (0.5, 0, 0.5), (1 / 3, 1 / 3, 1 / 3)])
        points = np.einsum("wc,tcx->twx", weights, corners).reshape(-1, 3)
        if piece["material"] in FLAT and abs(piece["normals"][0][1]) > 0.99:
            continue  # painted on the ground
        points = points[(points[:, 1] < HIGH) & (points[:, 1] > 0.02) & (np.abs(points[:, 0]) < 38) & (np.abs(points[:, 2]) < 32)]
        if len(points) == 0:
            continue
        gap = np.linalg.norm(np.maximum(np.maximum(lows[None] - points[:, None], points[:, None] - highs[None]), 0), axis=2).min(1)
        if gap.max() > REACH:
            problems.append(f"{piece['material']} stands out by {gap.max():.2f} m at {np.round(points[gap.argmax()], 2)}")
        far = max(far, gap.max())
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    solid = [p for p in mesh.pieces if p["material"] not in ("decals", "markings")]
    offsets = np.cumsum([0] + [len(p["positions"]) for p in solid])
    tree = BVHTree.FromPolygons(np.concatenate([p["positions"] for p in solid]).tolist(), np.concatenate([p["faces"] + o for p, o in zip(solid, offsets)]).tolist())
    deepest = 0.0
    for low, high, kind in boxes:
        for name, (axis, sign) in {"-x": (0, -1), "+x": (0, 1), "+y": (1, 1), "-z": (2, -1), "+z": (2, 1)}.items():
            a, b = (axis + 1) % 3, (axis + 2) % 3
            # Edges may be cut or rounded.
            for s in np.linspace(0, 1, 12) * (1 - 0.3 / (high[a] - low[a])) + 0.15 / (high[a] - low[a]):
                for t in np.linspace(0, 1, 12) * (1 - 0.3 / (high[b] - low[b])) + 0.15 / (high[b] - low[b]):
                    point = low + (high - low) * 0.5
                    point[axis] = high[axis] if sign > 0 else low[axis]
                    point[a], point[b] = low[a] + (high[a] - low[a]) * s, low[b] + (high[b] - low[b]) * t
                    if not (abs(point[0]) <= 38.01 and abs(point[2]) <= 32.01 and point[1] >= 0):
                        continue
                    direction = np.zeros(3)
                    direction[axis] = -sign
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
        "lamp": {"pbrMetallicRoughness": {"metallicFactor": 0}, "emissiveFactor": [1.0, 0.9, 0.72], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 3.0}}},
        "glow": {"pbrMetallicRoughness": {"baseColorFactor": [0.34, 0.29, 0.22, 1], "metallicFactor": 0, "roughnessFactor": 0.3}, "emissiveFactor": [1.0, 0.72, 0.4], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 0.28}}},
    }


def main():
    source, target = sys.argv[1], os.path.abspath(sys.argv[2])
    with open(source, encoding="utf-8") as file:
        data = json.load(file)
    boxes = build(data)
    import bpy  # noqa: F401
    check(boxes)
    shade_corners(*(int(v) for v in sys.argv[3:4]))
    split_groups()
    pictures = decals.sheets()
    mesh.write(target, materials(), list(zip(pictures, ("png", "jpeg", "png", "jpeg"))))
    print(target, mesh.triangle_count(), "triangles,", round(os.path.getsize(target) / 1e6, 1), "MB")
    for group in sorted({p["group"] for p in mesh.pieces}):
        print(" ", group, sum(len(p["faces"]) for p in mesh.pieces if p["group"] == group))


if __name__ == "__main__":
    main()
