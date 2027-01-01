"""Builds the model of the map "power plant": halls, machines, pipes, signs, the barriers around it and the plant behind them.

Usage: python power_plant.py <mods/base/maps/power_plant.json> <output.glb> [samples]
Needs the Python module bpy for the light in the corners. samples = 0 leaves it out, for quick tests.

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
from map_kit import *  # noqa: E402,F403
from map_kit import decals  # noqa: E402
from map_finish import Weather, canopy, complete, countryside, drop_empty, far_trees, fractal, landscape, mix  # noqa: E402
import map_outskirts as out  # noqa: E402
import scenery  # noqa: E402
import stones  # noqa: E402
from power_plant_rooms import ROOMS, inside  # noqa: E402
from plants import tree  # noqa: E402


# ---------- Ground ----------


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

BROKEN = 0.16  # share of the panes that are missing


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
                window(face, a, 2.4, 4.05, 5.2, 5, 2, 0.2, back=0.04, broken=BROKEN)
            elif face is north and i == 1:
                door(face, a, 1.5, 2.15, tint=GREEN, double=True)
                window(face, a, 2.4, 3.7, 5.2, 5, 3, 0.2, back=0.04, broken=BROKEN)
            elif face is west and i == 3:
                louvre(face, a, 1.3, 2.0, 1.7)
                window(face, a, 2.2, 3.7, 5.2, 5, 3, 0.1, back=0.04, broken=BROKEN)
            else:
                window(face, a, 2.4 if face is not west else 2.2, 1.45, 5.15, 5, 7, 0.07, back=0.04, broken=BROKEN)
    for i, a in enumerate(bays(east, 4)):
        if i == 0:
            door(east, a, 1.1, 2.15, tint=RED, sign="extinguisher")
            east.decal("voltage", a - 1.15, 1.7, 0.42, 0.42, out=-0.03)
        else:
            window(east, a, 2.2, 1.45, 5.15, 5, 7, 0.07, back=0.04, broken=BROKEN)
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
            window(face, a, 2.1, 4.5, 5.6, 4, 2, 0.14, back=0.04, sill=False, broken=BROKEN)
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
                window(face, a, 2.0, 1.75, 3.35, 4, 3, 0.16, back=0.04, sill=False, broken=BROKEN)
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
            window(face, face.start + 1.0 + (i + 0.5) * width / 3, width / 3 - 0.35, 3.5, 4.6, 3, 1, 0.3, back=0.04, broken=BROKEN)
    for face, a in ((west, -1.4), (east, 6.2), (south, 0.0)):
        door(face, a, 1.1 if face is not south else 1.7, 2.15, tint=GREY if face is south else GREEN, sign="exit", double=face is south)
    for face, places in ((west, (1.4, 6.3)), (east, (-1.4,)), (north, (-3.0, 3.0)), (south, (-3.1, 3.1))):
        for a in places:
            window(face, a, 1.7, 1.15, 2.5, 3, 2, 0.2, back=0.04, broken=BROKEN)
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
    railing([(-4.7, -2.7), (4.7, -2.7), (4.7, 7.7), (-4.7, 7.7), (-4.7, -2.7)], 5.2, 4)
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
                window(face, a, min(width, 2.2), 1.3, 2.7, 4, 3, 0.12, back=0.04, broken=BROKEN)
            if not (face is west and i == 1):
                window(face, a, min(width, 2.2), 3.75, 4.85, 4, 2, 0.12, back=0.04, broken=BROKEN)
    # Large letter towards the target area
    big_letter(west, -12.0, 4.0, 2.1, "b")
    for i, tint in enumerate((GALVANIZED, OCHRE)):
        east.tube([(-20.6 + i * 0.3, 0.05, 0.02), (-20.6 + i * 0.3, 0.05, 0.075), (-20.6 + i * 0.3, 5.7, 0.075)], 0.045, tint, clamps=1.5)
    for x in (-13.5, -10.5):
        tank((x, 7.0, -20.0), (x, 7.0, -14.5), 1.0, GALVANIZED if x < -12 else CREAM)
    mesh.tube([(-13.5, 8.0, -15.5), (-13.5, 8.7, -15.5), (-10.5, 8.7, -15.5), (-10.5, 8.0, -15.5)], 0.09, METAL, OCHRE, 10)
    vent(-12, 5.8, -8, 0.5, 0.8)
    vent(-12, 5.8, -10.5, 0.5, 0.8)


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
                window(face, a, 1.9, 1.45, 2.75, 4, 3, 0.15, back=0.04, broken=BROKEN)
            if not (face is east and i in (1, 2)):
                window(face, a, 1.9, 3.9, 4.9, 4, 2, 0.15, back=0.04, sill=False, broken=BROKEN)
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
            for i in range(5):
                profile += [(0.1 + i * 0.15, 0.07), (0.15 + i * 0.15, 0.15), (0.2 + i * 0.15, 0.07)]
            mesh.lathe((x, high[1], z), (0, 1, 0), profile + [(0.95, 0.04)], METAL, (128, 70, 50), 8)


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
    # Closes the joints between the plates.
    mesh.box(low + 0.05 * np.array((1, 0, 1)), high - 0.05, CONCRETE, (120, 116, 110), 0, 2, skip=("-y",))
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
    height, first = high[1] - low[1], len(mesh.pieces)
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
    keep(first)
    for face in around(low, high):
        if face.axis != x:
            count = round((face.end - face.start - 0.4) / 0.28)
            for i in range(count):
                a = face.start + 0.2 + (i + 0.5) * (face.end - face.start - 0.4) / count
                face.box(a - 0.075, low[1] + 0.12, a + 0.075, high[1] - 0.12, -0.05, -0.014, METAL, tint, 0.02, 1.3)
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
    mesh.box((low[0] + 0.03, 0.15, low[2] + 0.03), (high[0] - 0.03, high[1] - 0.06, high[2] - 0.03), METAL, tint, 0.03, 0.9)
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
    tint, first = (128, 148, 138), len(mesh.pieces)
    mesh.box(low, (high[0], 0.2, high[2]), CONCRETE, (210, 206, 198), 0.02, 1.0, skip=("-y",))
    inner = np.full(3, 0.14)
    inner[1] = 0
    inner[x] = 0.06
    mesh.box(low + inner + (0, 0.18, 0), high - inner - (0, 0.05, 0), METAL, tint, 0.02, 0.8)
    mesh.box((low[0], high[1] - 0.16, low[2]), high, METAL, shade(tint, 0.9), 0.03, 0.8)
    keep(first)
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

def outer_wall(face, start, end, count, body, body_tint, frame, frame_tint, holes=()):
    """Front of a hall that closes the area. holes: parts (from, to) that are built separately."""
    edges = [start + (end - start) * i / count for i in range(count + 1)]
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
        yaw = math.degrees(math.atan2(face.right[2], face.right[0]))
        for part in (-0.25, 0.25):
            shift = face.point(middle + part * (b - a), 0, 0.3)
            ground("dirt", shift[0], shift[2], (b - a) / 2 + 0.05, 0.6, yaw + 180, alpha=random.uniform(0.6, 0.95), flip=random.random() < 0.5)
    for a in edges:
        if any(h0 + 0.1 < a < h1 - 0.1 for h0, h1 in holes):
            continue
        face.box(a - 0.26, 0, a + 0.26, 6.8, -0.1, 0.09, frame, frame_tint, 0.02, 1.0)
        face.box(a - 0.32, 0, a + 0.32, 0.45, -0.1, 0.12, CONCRETE, (214, 210, 202), 0.02)
    return free


HALL = 27.2  # half of the width of the turbine hall


def north_wall(face):
    """Front of the turbine hall behind the defenders, with a large window."""
    paint, frame = (176, 192, 200), (84, 104, 124)
    outer_wall(face, -HALL, HALL, 10, CLADDING, paint, METAL, frame, [(-10.9, 10.9)])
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
    for x in (-19.1, 19.1):
        window(face, x, 2.6, 4.15, 5.4, 5, 2, 0.2, back=0.03, broken=BROKEN)
    for x in (-13.6, 13.6):
        louvre(face, x, 1.4, 2.6, 1.7, GREY, 0.03)
        flood_light(face, x, 4.75)
    for x, name in ((-11.6, "helmet"), (11.6, "hot"), (-16.8, "exit"), (17.0, "extinguisher")):
        face.decal(name, x, 2.35 if abs(x) < 12 else 2.0, 0.55, 0.55, out=-0.02 if abs(x) > 12 else 0.05)


# ---------- Barriers around the area ----------

SIZE = (38, 32)


def target_sign(edge, along, letter):
    """Large board on two posts that shows a target area from far away."""
    with edge.prop(along, 1.25):
        for x in (-1.05, 1.05):
            mesh.rod((x, 0, -0.1), (x, 4.9, -0.1), 0.05, METAL, GALVANIZED, 8, False)
        mesh.box((-1.25, 3.0, -0.06), (1.25, 4.85, 0.0), METAL, DARK, 0.02)
        out.stick("line", (0, 3.925, 0.004), (0, 0, 1), 2.4, 1.75, MARK_YELLOW, 0.95, "markings")
        out.stick(letter, (0, 3.925, 0.009), (0, 0, 1), 1.6, 1.6, (34, 34, 34), 0.95, "markings")
        out.stick("rust_1", (0.7, 3.9, 0.012), (0, 0, 1), 0.7, 1.5, alpha=0.6)


def south_border(edge):
    """The gate, where the attackers have come in, and the street behind it."""
    with edge.prop(5.3, 0.35):
        out.boom(5.0)
    with edge.prop(-5.3, 0.95, 180):
        out.boom(5.0, 7)
    for along, far, turn in ((-3.3, 2.2, 20), (0.2, 2.7, 75), (3.6, 2.1, -15)):
        with edge.prop(along, far, turn):
            out.hedgehog()
    for along, far, turn in ((-2.6, 6.2, 8), (2.4, 9.4, -6)):
        for i in range(2):
            with edge.prop(along + (i - 0.5) * 2, far, turn):
                out.leitwand(2.0)
    with edge.prop(7.4, 1.75):
        out.booth()
    out.barrier_row(edge, 8.8, 21.0, skip=(2,))
    out.barrier_row(edge, -6.0, -15.8)
    # One panel has fallen over, and a car has pushed two barriers aside.
    with edge.prop(16.6, 1.9, 8, lean=-84, y=0.1):
        out.site_fence(3.45, hole=True)
    for i, along in enumerate((22.4, 24.8, 27.2)):
        with edge.prop(along, 0.45, (4, -6, 3)[i]):
            out.crowd_barrier()
    with edge.prop(24.6, 2.9, 24):
        out.car(burnt=True)
    out.burnt_ground(24.6, 35.0, 4.6)
    with edge.prop(31.9, 1.32):
        out.container((166, 84, 62), number="4")
    with edge.prop(36.9, 0.3, 4):
        out.leitwand(2.0)
    for i, along in enumerate((-17.2, -19.6, -22.0)):
        with edge.prop(along, 0.5, (-3, 5, -8)[i]):
            out.crowd_barrier()
    for along, turn in ((-18.6, 40), (-21.4, 10)):
        with edge.prop(along, 1.9, turn):
            out.hedgehog()
    # What is left of the old wall
    with edge.prop(-32.4, 0.02):
        out.ruined_wall(11.8, 2.7, seed=1.0)
    x, _, z = edge.point(-26.0, 0, 1.7)
    out.heap(x, z, 5.4, 2.8, 0.75, stones=34, bars=4)
    x, _, z = edge.point(-33.5, 0, 2.2)
    out.heap(x, z, 5.0, 3.0, 0.9, stones=20, bars=2)
    x, _, z = edge.point(20.8, 0, 1.6)
    out.heap(x, z, 2.6, 1.6, 0.45, stones=12)


def west_border(edge):
    """Fence along the railway. A wagon has torn it open, the gap is blocked."""
    for along, length in (*edge.row(-19.2, 4.8, 3.0), *edge.row(12.0, 32.9, 3.0)):
        with edge.prop(along, 0.36):
            out.plant_fence(length, 2.3, sag=0.08)
    for start, end in ((-19.2, -7.2), (18.0, 32.9)):
        with edge.prop((start + end) / 2, 0.36):
            out.razor_wire(end - start, 0.23, 2.3, -0.12)
    for along, far, turn in ((5.9, 0.05, 4), (8.0, 0.25, -5), (10.2, 0.05, 6)):
        with edge.prop(along, far, turn):
            out.leitwand(2.0)
    with edge.prop(8.6, 1.35, 12):
        out.razor_wire(5.4, 0.42, 0.0)
    # The torn piece lies on the ground behind it.
    with edge.prop(8.4, 2.1, 9, lean=-80, y=0.12):
        out.plant_fence(3.0, 2.2, curb=0, arms=False)
    target_sign(edge, -13.55, "b")
    with edge.prop(-26.0, 0.02):
        out.ruined_wall(12.6, 4.2, seed=2.2, window=True)
    for along, far, wide, high in ((-29.5, 1.7, 6.0, 0.95), (-23.4, 1.9, 4.0, 0.6), (11.4, 1.5, 2.6, 0.45)):
        x, _, z = edge.point(along, 0, far)
        out.heap(x, z, 2.7, wide, high, stones=26, bars=3)
    for along in (-3.0, 21.0):
        with edge.prop(along, 1.4, 90):
            out.lamp_post(7.0, broken=along < 0)


def east_border(edge):
    """Concrete barriers in front of the pipes and tanks behind target A."""
    out.barrier_row(edge, -32.9, -15.8, tarps=0.25, skip=(1,))
    with edge.prop(-27.6, 2.0, 100):
        out.hedgehog()
    target_sign(edge, -13.55, "a")
    for along, length in edge.row(-15.8, 6.4, 2.02):
        with edge.prop(along, 0.0, out.rng.uniform(-1.5, 1.5)):
            out.leitwand(length)
    for start, end in ((-11.6, -4.0), (-3.6, 6.2)):
        with edge.prop((start + end) / 2, 0.3):
            out.razor_wire(end - start, 0.26, 0.82)
    with edge.prop(10.0, 1.3):
        out.container((86, 122, 152), number="7")
    with edge.prop(9.7, 1.34, 1.5, y=2.6):
        out.container((186, 168, 128), number="2")
    for along, length in edge.row(13.4, 32.9, 3.0):
        with edge.prop(along, 0.36):
            out.plant_fence(length, 2.3, sag=0.1)
    with edge.prop(23.0, 0.36):
        out.razor_wire(12.0, 0.23, 2.3, -0.12)
    for along, far, wide, high in ((14.0, 1.5, 3.0, 0.5), (-22.4, 1.9, 4.4, 0.6)):
        x, _, z = edge.point(along, 0, far)
        out.heap(x, z, 2.4, wide, high, stones=18, bars=2)
    with edge.prop(26.0, 1.3, -90):
        out.lamp_post(7.0)


def north_border(edge):
    """On both sides of the turbine hall one looks along it to the boiler house and the bunkers."""
    for side in (-1, 1):
        start, end = side * 27.6, side * 38.9
        out.barrier_row(edge, start, end, tarps=0.3, skip=(1,) if side < 0 else ())
        with edge.prop(side * 33.4, 2.6, 30):
            out.hedgehog()
        x, _, z = edge.point(side * 29.0, 0, 2.0)
        out.heap(x, z, 3.0, 2.4, 0.55, stones=14)


# ---------- Behind the barriers ----------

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


def tank_yard():
    """Storage tanks and a pipe rack behind the eastern barriers."""
    for x, z, r, h, tint in ((56, -20, 8.5, 15, (228, 226, 216)), (57, 4, 9.5, 13, (214, 216, 212)), (55, 27, 7, 12, (206, 190, 158))):
        mesh.lathe((x, 0, z), (0, 1, 0), [(0, r + 0.5), (0.4, r + 0.5), (0.4, r)], CONCRETE, (206, 200, 190), 32, False)
        mesh.lathe((x, 0, z), (0, 1, 0), [(0.3, r), (h, r), (h + 1.8, 0.4)], METAL, tint, 32, False)
        for y in np.arange(2.5, h, 2.5):
            mesh.lathe((x, y, z), (0, 1, 0), [(0, r + 0.1), (0.14, r + 0.1)], METAL, shade(tint, 0.82), 32, False)
        ring = [(x + math.cos(t) * (r - 0.1), z + math.sin(t) * (r - 0.1)) for t in np.linspace(0, 2 * math.pi, 17)]
        for h2 in (0.55, 1.1):
            mesh.tube([(p, h + h2, q) for p, q in ring], 0.04, METAL, YELLOW, 4, 0.1)
        for p, q in ring[:-1]:
            mesh.rod((p, h, q), (p, h + 1.1, q), 0.04, METAL, YELLOW, 4, False)
        # Rust that runs down on the side of the players, a stair and a pipe with a valve
        for _ in range(9):
            t = math.pi + out.rng.uniform(-1.2, 1.2)
            way = np.array((math.cos(t), 0, math.sin(t)))
            out.stick(str(out.rng.choice(["rust_1", "rust_2", "leak_1"])), np.array((x, out.rng.uniform(3, h - 2), z)) + way * (r + 0.09), way, 1.8, 3.6, alpha=0.75)
        for i in range(22):
            t = math.pi - 0.9 + i * 0.075
            way = np.array((math.cos(t), 0, math.sin(t)))
            place = np.array((x, 0.6 + i * (h - 0.6) / 22, z)) + way * (r + 0.5)
            mesh.box(place - (0.35, 0.04, 0.35), place + (0.35, 0.04, 0.35), METAL, DARK, 0)
        mesh.tube([(x - r, 0.9, z + 2), (x - r - 2.2, 0.9, z + 2), (x - r - 2.2, 0.9, z + 6)], 0.22, METAL, OCHRE, 10, 0.5, 1.6)
        mesh.lathe((x - r - 1.0, 1.1, z + 2), (0, 1, 0), [(0, 0.06), (0.5, 0.06), (0.5, 0.3), (0.56, 0.3), (0.56, 0.05)], METAL, RED, 12)
    for y, tint in ((5.6, GALVANIZED), (6.4, OCHRE), (7.2, GALVANIZED)):
        mesh.tube([(43.0, y, -60), (43.0, y, 60)], 0.35, METAL, tint, 10, flanges=8)
    for z in range(-54, 55, 12):
        for x in (42.0, 44.0):
            mesh.box((x - 0.4, 0, z - 0.4), (x + 0.4, 0.5, z + 0.4), CONCRETE, (206, 200, 190), 0)
            mesh.beam((x, 0, z), (x, 7.9, z), 0.3, 0.3, METAL, STEEL)
        for y in (5.1, 5.95, 7.8):
            mesh.beam((42, y, z), (44, y, z), 0.25, 0.2, METAL, STEEL)


def coal_silos(x=-58.0, places=(-14.0, -3.5, 7.0), radius=4.6, high=19.2):
    """Three silos of concrete, poured ring by ring, with the gallery of the conveyor on top and chutes that fill the wagons."""
    rng = np.random.default_rng(44)
    concrete, frame = (255, 251, 242), (104, 112, 116)

    def bar(a, b, thick=0.085, tint=YELLOW):
        # Thinner ones would flicker from so far away.
        mesh.beam(np.array(a, dtype=float), np.array(b, dtype=float), thick, thick, METAL, tint)

    def railing(points):
        for a, b in zip(points, points[1:]):
            for h in (0.55, 1.1):
                bar(np.array(a) + (0, h, 0), np.array(b) + (0, h, 0))
        for a in points:
            bar(a, np.array(a) + (0, 1.1, 0))

    for index, z in enumerate(places):
        mesh.lathe((x, 0, z), (0, 1, 0), [(0, radius + 0.35), (0.9, radius + 0.35), (1.0, radius + 0.25), (1.0, radius)], CONCRETE, shade(concrete, 0.86), 40, False, exact=True)
        rings = 14
        for k in range(rings):
            low, up = 1.0 + (high - 1.0) * k / rings, 1.0 + (high - 1.0) * (k + 1) / rings
            # With the edge that the form has left. Corners behind it would get no light, so it is one piece with the wall.
            mesh.lathe((x, 0, z), (0, 1, 0), [(low, radius + 0.03), (low + 0.1, radius), (up - 0.06, radius), (up, radius + 0.03)], CONCRETE, shade(concrete, rng.uniform(0.93, 1.0)), 40, False, exact=True)
        mesh.lathe((x, 0, z), (0, 1, 0), [(high - 0.35, radius), (high, radius + 0.4), (high + 0.4, radius + 0.4), (high + 0.4, 0.05)], CONCRETE, shade(concrete, 0.94), 40, False, exact=True)
        top = high + 0.4
        # Rail around the roof, open where the gallery stands
        for a0, a1 in ((-1.05, 1.05), (math.pi - 1.05, math.pi + 1.05)):
            railing([(x + math.cos(t) * (radius + 0.25), top, z + math.sin(t) * (radius + 0.25)) for t in np.linspace(a0, a1, 7)])
        # Rain runs down from the edge of the roof, coal dust gathers around the chute.
        for _ in range(8):
            t = rng.uniform(-1.25, 1.25)
            way, tall = np.array((math.cos(t), 0, math.sin(t))), rng.uniform(4.5, 9.0)
            out.stick(str(rng.choice(["streak_1", "streak_2"])), np.array((x, high - 0.3 - tall / 2, z)) + way * (radius + 0.06), way, rng.uniform(1.0, 1.7), tall, (128, 122, 114), rng.uniform(0.35, 0.7), "wear")
        for t in (-0.75, 0.62):
            way = np.array((math.cos(t), 0, math.sin(t)))
            out.stick(str(rng.choice(["leak_1", "leak_2"])), np.array((x, 3.6, z)) + way * (radius + 0.06), way, 1.8, 4.4, alpha=0.6)
        # Steel bin on the wall, a slide, and the chute above the track
        side = x + radius
        mesh.box((side - 0.4, 8.2, z - 0.9), (side + 1.5, 10.4, z + 0.9), METAL, (118, 122, 118), 0.03)
        for h in (8.3, 9.25, 10.2):
            mesh.box((side - 0.3, h, z - 0.97), (side + 1.57, h + 0.12, z + 0.97), METAL, frame, 0)
        mesh.beam((side + 0.9, 8.3, z), (side + 4.2, 5.4, z), 1.0, 0.8, METAL, (118, 122, 118))
        mesh.box((side + 3.75, 4.5, z - 0.6), (side + 4.75, 5.5, z + 0.6), METAL, frame, 0.02)
        mesh.lathe((side + 1.5, 9.3, z + 0.35), (1, 0, 0), [(0, 0.3), (0.7, 0.3), (0.75, 0.22)], METAL, (74, 98, 112), 12, exact=True)
        # Door of the level below the bin
        face = Face(np.array((x - 1, 0.0, z - 1)), np.array((side + 0.18, 4.0, z + 1)), "+x")
        face.box(z - 1.25, 0, z + 1.25, 3.4, -0.6, 0.0, CONCRETE, shade(concrete, 0.9), 0.03)
        face.box(z - 0.95, 0.1, z + 0.95, 3.0, 0, 0.05, METAL, (92, 108, 104), 0)
        for h in np.arange(0.4, 3.0, 0.32):
            face.box(z - 0.95, h, z + 0.95, h + 0.05, 0.05, 0.08, METAL, (74, 88, 86), 0)
        out.stick(str(index + 1), (side + 0.11, 13.4, z), (1, 0, 0), 1.9, 2.6, (236, 232, 222), 0.85, "markings")
    # Platform along the chutes
    x0, x1, z0, z1, deck = x + radius + 0.55, x + radius + 2.1, places[0] - 3.2, places[-1] + 3.2, 6.8
    mesh.box((x0, deck - 0.1, z0), (x1, deck, z1), METAL, GALVANIZED, 0)
    for edge in (x0, x1):
        mesh.box((edge - 0.08, deck - 0.36, z0), (edge + 0.08, deck - 0.1, z1), METAL, frame, 0)
    railing([(x1, deck, z) for z in np.linspace(z0, z1, 11)])
    railing([(x0, deck, z0), (x1, deck, z0)])
    for z in np.linspace(z0 + 0.3, z1 - 0.3, 6):
        mesh.box((x1 - 0.13, 0, z - 0.13), (x1 + 0.13, deck - 0.3, z + 0.13), METAL, frame, 0)
        mesh.box((x1 - 0.3, 0, z - 0.3), (x1 + 0.3, 0.35, z + 0.3), CONCRETE, concrete, 0)
        mesh.beam((x1, deck - 1.5, z), (x0, deck - 0.3, z), 0.12, 0.12, METAL, frame)
    # Ladders with hoops, from the ground to the platform and up to the roof
    for ladder, low, up, out_ in ((places[0] - 2.4, 0.2, deck, x1 + 0.12), (places[1] + 3.1, deck, high + 0.4, x + math.sqrt(radius ** 2 - 3.1 ** 2) + 0.42)):
        for dz in (-0.25, 0.25):
            bar((out_, low, ladder + dz), (out_, up + 1.0, ladder + dz), 0.07, GALVANIZED)
        for h in np.arange(low + 0.3, up + 0.9, 0.45):
            bar((out_, h, ladder - 0.25), (out_, h, ladder + 0.25), 0.045, GALVANIZED)
        for h in np.arange(low + 2.4, up + 0.8, 1.3):
            hoop = [(out_ + 0.7 * math.sin(a), h, ladder - 0.38 * math.cos(a)) for a in np.linspace(0, math.pi, 7)]
            for a, b in zip(hoop, hoop[1:]):
                bar(a, b, 0.06)
        for t in (0, math.pi / 2, math.pi):
            a = (out_ + 0.7 * math.sin(t), low + 2.4, ladder - 0.38 * math.cos(t))
            bar(a, (a[0], up + 0.7, a[2]), 0.05)
    # Gallery with a row of windows, and the house of the drive above the first silo
    base, roof = high + 0.4, high + 3.6
    g0, g1 = np.array((x - 1.9, base + 0.3, places[0] - 3.4)), np.array((x + 1.9, roof, places[-1] + 4.4))
    mesh.box(g0 - (0.1, 0.3, 0.1), (g1[0] + 0.1, base + 0.3, g1[2] + 0.1), METAL, frame, 0)
    mesh.box(g0, g1, CLADDING, (186, 178, 156), 0, 4)
    h0, h1 = np.array((x - 2.5, base + 0.3, places[0] - 3.0)), np.array((x + 2.5, high + 8.2, places[0] + 3.0))
    mesh.box(h0, h1, CLADDING, (172, 176, 170), 0, 4)
    for low, up in ((g0, g1), (h0, h1)):
        wide, ridge = (up[0] - low[0]) / 2 + 0.3, up[1] + 0.75
        a, b = low[2] - 0.3, up[2] + 0.3
        for sign in (-1, 1):
            corner = [(x, ridge, a), (x, ridge, b), (x + sign * wide, up[1] - 0.05, b), (x + sign * wide, up[1] - 0.05, a)]
            n = np.array((sign * 0.8, wide, 0)) / math.hypot(0.8, wide)
            mesh.add(CLADDING, corner, [n] * 4, [[0, 1, 2], [0, 2, 3]], (118, 122, 122))
            mesh.add(CLADDING, corner, [-n] * 4, [[0, 1, 2], [0, 2, 3]], (92, 96, 96))
            mesh.box((x + sign * wide - 0.07, up[1] - 0.17, a), (x + sign * wide + 0.07, up[1] - 0.03, b), METAL, frame, 0)
        for end, way in ((low[2] - 0.01, -1), (up[2] + 0.01, 1)):
            mesh.add(CLADDING, [(low[0], up[1] - 0.02, end), (up[0], up[1] - 0.02, end), (x, ridge - 0.02, end)], [(0, 0, way)] * 3, [[0, 1, 2]], (180, 176, 160))
    front = Face(g0, g1, "+x")
    for a in np.arange(places[0] + 4.4, g1[2] - 1.0, 2.35):
        front.box(a - 0.75, base + 1.35, a + 0.75, base + 2.5, 0, 0.07, METAL, frame, 0)
        for k in range(3):
            front.box(a - 0.68 + k * 0.47, base + 1.42, a - 0.26 + k * 0.47, base + 2.43, 0.05, 0.08, "cloth" if rng.random() < 0.2 else METAL, (20, 21, 22) if rng.random() < 0.3 else (58, 70, 78), 0)
        front.decal(str(rng.choice(["leak_1", "leak_2", "rust_1"])), a + 0.3, base + 0.85, 1.0, 1.1, alpha=0.7, out=0.01)
    tall = Face(h0, h1, "+x")
    for a in (-1.5, 1.5):
        tall.box(places[0] + a - 0.8, high + 5.0, places[0] + a + 0.8, high + 6.6, 0, 0.07, METAL, frame, 0)
        for k in range(6):
            tall.box(places[0] + a - 0.7, high + 5.1 + k * 0.24, places[0] + a + 0.7, high + 5.2 + k * 0.24, 0.07, 0.12, METAL, (70, 76, 78), 0)
        tall.decal("rust_1", places[0] + a, high + 3.9, 1.6, 2.0, alpha=0.7, out=0.01)
    # Filter for the dust, with its pipe
    mesh.box((x + 2.5, high + 2.1, places[0] - 1.0), (x + 3.7, high + 4.0, places[0] + 1.0), METAL, (150, 156, 156), 0.03)
    mesh.tube([(x + 3.1, high + 4.0, places[0]), (x + 3.1, high + 9.6, places[0])], 0.24, METAL, GALVANIZED, 12, flanges=1.8, exact=True)
    # Sloping conveyor that comes from the heap of coal
    a, b = np.array((x, 1.6, places[-1] + 38.0)), np.array((x, base + 1.7, g1[2] - 0.2))
    mesh.beam(a, b, 2.5, 2.3, CLADDING, (178, 172, 154))
    way = (b - a) / np.linalg.norm(b - a)
    up = np.array((0, way[1] * 0 + math.hypot(way[0], way[2]), -way[1] * np.sign(way[2])))
    for sign in (-1, 1):
        for level in (-1.2, 1.2):
            mesh.beam(a + up * level + (sign * 1.27, 0, 0), b + up * level + (sign * 1.27, 0, 0), 0.14, 0.2, METAL, frame)
    for t in np.linspace(0.06, 0.97, 13):
        p = a + (b - a) * t
        for sign in (-1, 1):
            mesh.beam(p - up * 1.2 + (sign * 1.29, 0, 0), p + up * 1.2 + (sign * 1.29, 0, 0), 0.12, 0.1, METAL, frame)
    for t in (0.3, 0.55, 0.8):
        p = a + (b - a) * t - up * 1.25
        for sign in (-1, 1):
            mesh.beam((x + sign * 2.2, 0, p[2]), (x + sign * 1.1, p[1], p[2]), 0.35, 0.35, METAL, frame)
        for h in np.arange(3.0, p[1] - 1.5, 3.6):
            s0, s1 = 2.2 - 1.1 * h / p[1], 2.2 - 1.1 * min(h + 3.0, p[1]) / p[1]
            mesh.beam((x - s0, h, p[2]), (x + s0, h, p[2]), 0.18, 0.18, METAL, frame)
            mesh.beam((x - s0, h, p[2]), (x + s1, min(h + 3.0, p[1]), p[2]), 0.13, 0.13, METAL, frame)


def railway():
    """Siding with coal wagons in the west, silos and a heap of coal behind it."""
    for x, middle, length in ((-43.2, 4, 190), (-48.4, -6, 210)):
        with out.placed(x, middle, 90):
            out.track(length, sleepers=False)
    for x, z0, z1 in ((-43.2, -36, 38), (-48.4, -30, 20)):
        for z in np.arange(z0, z1, 0.75):
            mesh.box((x - 1.25, 0.1, z - 0.12), (x + 1.25, 0.2, z + 0.12), WOOD, shade((112, 96, 84), out.rng.uniform(0.75, 1)), 0, None, ("-y",))
    for x, z, kind, tint in ((-43.2, -30.5, "hopper", (112, 78, 62)), (-43.2, -18.6, "hopper", (92, 84, 80)), (-48.4, 16.0, "box", (136, 84, 66)), (-48.4, 28.2, "hopper", (104, 78, 64)), (-48.4, 40.4, "flat", (90, 90, 88))):
        with out.placed(x, z, 90):
            out.wagon(kind, tint)
    with out.placed(-43.2, 24.5, 90):
        # Stop at the end of the siding
        mesh.box((-0.4, 0.3, -1.3), (0.2, 1.5, 1.3), CONCRETE, (206, 200, 190), 0.03)
        out.stick("hazard", (0.206, 1.05, 0), (1, 0, 0), 2.5, 0.5, sheet="markings")
    coal_silos()
    for _ in range(12):
        # As many numbers as the silos took before, so that everything after them stays where it is
        out.rng.uniform(-0.9, 0.9), out.rng.choice(3), out.rng.uniform(3, 14)
    out.heap(-60, 27, 15, 22, 5.5, (44, 43, 46), 0, bars=0)
    out.heap(-62, 46, 12, 15, 4.0, (50, 48, 50), 0, bars=0)


def street():
    """South of the gate: a crossing, a car park and old works. The sun comes from there, so tall things stand far back."""
    out.yard(-70, 32, 72, 58, ASPHALT, (238, 236, 232), seed=5)
    out.yard(-5, 58, 5, 150, ASPHALT, (238, 236, 232), 0.02, seed=6)
    for x in np.arange(-66, 66, 5.0):
        if abs(x) > 7:
            line((x, 45.4), (x + 2.4, 45.4), 0.16)
    for z in np.arange(50, 110, 5.0):
        line((0, z), (0, z + 2.4), 0.16, y=0.02)
    for x0, x1 in ((-66, -6), (6, 66)):
        line((x0, 41.2), (x1, 41.2), 0.12)
        mesh.box((x0, 0, 49.4), (x1, 0.14, 49.7), CONCRETE, (214, 208, 198), 0)
    out.works_hall(-60, 56, -12, 76, 7.5, BRICK, (240, 226, 216), "-z+x", 5.3, "saw", 0.3, 0.2, doors=(2, 6))
    out.works_hall(13, 60, 50, 80, 6.4, CLADDING, (186, 196, 196), "-z-x", 6.2, "flat", 0.25, 0.1, doors=(1, 3))
    for i, (x, tint) in enumerate(((16.5, (134, 58, 50)), (19.6, (196, 198, 194)), (25.8, (70, 88, 108)), (32.0, None), (35.2, (150, 146, 128)), (44.4, (64, 70, 74)))):
        with out.placed(x, 53.4, 90 + out.rng.uniform(-4, 4)):
            out.car(tint or (90, 90, 90), tint is None, i == 1)
    for x in np.arange(15, 49, 3.1):
        line((x, 50.4), (x, 55.6), 0.12)
    with out.placed(-23, 43.2, 176):
        out.lorry()
    with out.placed(-9.5, 38.0, 28):
        out.car((116, 128, 118))
    for x, yaw in ((-34, -90), (-8, -90), (12, -90), (38, -90)):
        with out.placed(x, 50.4, yaw + 180):
            out.lamp_post(8.0, 2.0, broken=x == 12)
    out.pole_line([(-70, 40), (-46, 39.6), (-20, 40), (9.5, 40), (36, 39.6), (64, 40)])
    for x, z, size, yaw in ((-14, 43, 3.6, 20), (9, 44, 3.0, 70), (30, 42, 3.4, 0), (1.5, 37, 2.6, 45), (-30, 38, 3.2, 90)):
        ground("puddle", x, z, size, size * 0.8, yaw)
    for x, z, size in ((-3, 41, 3.4), (18, 45, 3), (-26, 46, 3.4), (40, 38, 3.4), (3, 52, 3)):
        ground("crack", x, z, size, size, out.rng.uniform(0, 360))
        ground("patch", x + 3, z - 2, 2.6, 2.0, 0)
    for x, z, yaw in ((-1.6, 38, 88), (2.4, 40, 95), (-14, 47, 4), (22, 46.6, 178)):
        ground("tyres", x, z, 9, 1.9, yaw)


def surroundings():
    """What can be seen behind the barriers. The sun comes from the south west, so nothing tall stands there."""
    mesh.group = "far"
    out.seam(*SIZE)
    # Upper part of the turbine hall
    low, high = np.array((-HALL, 6.9, -56.0)), np.array((HALL, 13.5, -32.55))
    mesh.box(low, high, CLADDING, (176, 192, 200), 0, 3, skip=("-y",))
    front = Face(low, high, "+z")
    for y in (7.0, 9.0, 12.9):
        front.box(-27.3, y, 27.3, y + (0.6 if y > 12 else 0.18), -0.1, 0.12, METAL, (84, 104, 124), 0.02, 4)
    for i in range(10):
        a = -27.2 + 54.4 * (i + 0.5) / 10
        window(front, a, 4.0, 9.7, 12.2, 8, 3, 0.1, back=0, sill=False, broken=0.1)
        front.box(a - 2.72 - 0.15, 7, a - 2.72 + 0.15, 13.4, -0.1, 0.14, METAL, (84, 104, 124), 0.02, 3)
    # Its sides, seen from the corners of the area
    for side in ("-x", "+x"):
        face = Face(np.array((-HALL, 0.0, -56.0)), np.array((HALL, 13.5, -32.4)), side)
        face.flat(face.start, 0, face.end, 7, 0, CLADDING, (176, 192, 200), 3)
        # Behind the joint between this side and the end of the front, which is not quite straight
        face.flat(-32.9, 0, -32.1, 7, -0.03, CLADDING, (140, 152, 160))
        face.box(face.start, 0, face.end, 1.0, 0, 0.1, CONCRETE, (206, 200, 190), 0, 6)
        for y in (3.6, 6.9, 12.9):
            face.box(face.start, y, face.end, y + 0.2, 0, 0.12, METAL, (84, 104, 124), 0, 6)
        for i in range(4):
            a = face.start + (i + 0.5) * (face.end - face.start) / 4
            out.panes(face, a, 1.7, 3.6, 1.6, 4, 2, 0.2, (84, 104, 124))
            out.panes(face, a, 8.6, 3.6, 2.6, 4, 2, 0.2, (84, 104, 124))
            face.decal(str(out.rng.choice(["leak_1", "leak_2"])), a + 2.2, 5.2, 1.6, 3.0, alpha=0.7, out=0.01)
    for x in range(-22, 23, 11):
        vent(x, 13.5, -36, 1.0, 1.5)
        cooler((x + 3, 13.5, -38), (x + 7, 15.3, -34.5))
    # Boiler house with its steel frame
    mesh.box((-44, 0, -96), (-6, 46, -64), CLADDING, (190, 184, 170), 0, 6)
    mesh.box((-40, 46, -92), (-18, 54, -70), CLADDING, (168, 178, 184), 0, 6)
    boiler = Face((-44, 0, -96), (-6, 46, -64), "+z")
    for x in np.arange(-44, -5.9, 6.33):
        boiler.box(x - 0.4, 0, x + 0.4, 46, 0, 0.6, METAL, (116, 88, 70), 0.05)
    for y in (6, 16, 24, 32, 40):
        boiler.box(-44, y, -6, y + 0.8, 0, 0.5, METAL, (116, 88, 70), 0.05)
        for x in np.arange(-41, -8, 6.33):
            boiler.flat(x - 1.6, y + 2.5, x + 1.9, y + 5, 0.1, "cloth" if out.rng.random() < 0.15 else "window", (13, 13, 14) if out.rng.random() < 0.15 else (120, 134, 142))
            if out.rng.random() < 0.6:
                boiler.decal(str(out.rng.choice(["leak_1", "leak_2", "rust_1"])), x, y - 1.4, 3.4, 5.5, alpha=0.7, out=0.05)
    # Fire has eaten a hole into the sheets of its front.
    boiler.decal("blotch", -31.0, 27.5, 13, 15, out.SOOT, 1, 0.12, False, "wear")
    for i in range(7):
        a, y = -31 + (i % 3 - 1) * 2.0, 22.6 + (i // 3) * 2.2
        boiler.flat(a - 0.95, y, a + 0.95, y + out.rng.uniform(1.2, 2.1), 0.13, "cloth", (16, 15, 15))
        mesh.beam(boiler.point(a - 1, y, 0.16), boiler.point(a + 1, y + 1.4, 0.16), 0.14, 0.1, METAL, out.RUST)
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
    # Yards beside the turbine hall
    out.yard(-72, -66, -HALL, -32, ASPHALT, (232, 230, 226), seed=7)
    out.yard(HALL, -66, 74, -32, ASPHALT, (232, 230, 226), seed=8)
    out.yard(-72, -32, -38, 32, out.GRAVEL, (128, 134, 142), seed=9)
    out.yard(38, -32, 74, 32, FLOOR, OLD_SLAB, seed=10)
    for x, z, yaw, y, tint in ((-34.6, -45.0, 90, 0, (74, 112, 138)), (-34.4, -45.2, 92, 2.6, (178, 96, 58)), (-37.6, -47.5, 88, 0, (150, 146, 134)), (33.4, -50.0, 0, 0, (96, 118, 88)), (35.0, -53.0, 5, 0, (176, 138, 62)), (34.0, -51.6, 2, 2.6, (92, 104, 116))):
        with out.placed(x, z, yaw, y):
            out.container(tint)
    with out.placed(35.6, -41.0, 78):
        out.lorry((92, 116, 140))
    with out.placed(-32.4, -38.4, 60):
        out.car((150, 140, 116), van=True)
    tank_yard()
    railway()
    street()
    # Ground outside, seen by those who watch from above
    gravel, soil, grass, scrub = (124, 120, 110), (132, 118, 94), (122, 128, 82), (82, 96, 58)

    def height(x, z, r):
        flat = np.clip((np.abs(x) - 9) / 14, 0, 1) if np.ndim(x) else 1
        flat = np.where(z > 0, flat, 1)
        return -0.08 + 0.4 * fractal(x, z, 26, 91, 3) * np.clip((r - 74) / 40, 0, 1) * flat + np.clip((r - 190) / 260, 0, 1) ** 1.4 * (26 + 24 * fractal(x, z, 130, 92, 5)) + canopy(x, z, 422) * np.clip((r - 170) / 25, 0, 1)

    def color(x, z, y, slope):
        far = np.hypot(x, z)
        base = mix(gravel, soil, np.clip(0.4 + 0.9 * fractal(x, z, 30, 93, 4), 0, 1))
        base = mix(base, grass, np.clip((far - 70) / 60 + 1.4 * fractal(x, z, 34, 94, 4), 0, 0.95))
        base = mix(base, scrub, np.clip(1.8 * fractal(x, z, 55, 95, 4) + (far - 200) / 200, 0, 0.85) * np.clip((far - 90) / 50, 0, 1))
        base = countryside(base, x, z, 125, 420)
        return base * (1 + 0.09 * fractal(x, z, 5, 96, 3))[..., None]

    landscape((71.8, 57.8), 480, height, color, 190, 50, 1.5)
    rng, places = np.random.default_rng(97), []
    for _ in range(6000):
        if len(places) >= 85:
            break
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(100, 260)
        x, z = np.array([math.cos(turn) * far]), np.array([math.sin(turn) * far])
        if fractal(x, z, 55, 95, 4)[0] > 0.1 and abs(x[0]) > 12 and (z[0] > -40 or far > 190):
            places.append((x[0], height(x, z, np.array([far]))[0], z[0], rng.uniform(6, 10)))
    far_trees(places, [(86, 100, 58), (102, 112, 66), (74, 88, 52)], rng, 0.3)
    for i, (x, z) in enumerate(((-66, 34), (-70, 20), (-9, 66), (9, 72), (8.6, 90), (56, 52), (66, -38))):
        tint = (random.uniform(126, 150), random.uniform(146, 170), random.uniform(80, 100))
        tree(x, z, 0, random.uniform(7, 10), random.uniform(2.6, 3.6), tint, 0.24, 280, size=1.1, kind=("broad", "small")[i % 2])
    out.wild([(-40.4, 14.6, 1.3), (-41.0, 28.6, 1.6), (-40.6, -8.4, 1.1), (-51.6, 20.4, 1.8), (-37.6, 35.6, 1.5), (-22.4, 36.0, 1.2), (20.4, 35.4, 1.2), (40.4, 30.2, 1.6)], 5)
    # Power lines
    masts = [pylon(130, -60, 44, 0.2), pylon(150, 60, 44, 0.0), pylon(-120, -130, 44, 1.2)]
    for start, end in zip(masts[0], masts[1]):
        points = [start + (end - start) * t - np.array((0, 26 * t * (1 - t), 0)) for t in np.linspace(0, 1, 9)]
        mesh.tube(points, 0.07, METAL, BLACK, 4, 0.5)
    mesh.group = "map"


# ---------- Damage ----------

def damage(boxes):
    """Traces of fights and of years without repairs."""
    box = {(round((low[0] + high[0]) / 2, 2), round((low[2] + high[2]) / 2, 2)): (low, high) for low, high, _ in boxes}

    def side(x, z, name):
        return Face(*box[x, z], name)

    middle, pumps, switches, brick, boilers = (0.0, 2.5), (-12.0, -14.0), (12.0, -14.5), (-22.0, 9.0), (22.0, 9.5)
    # Plaster that has come off. Windows and doors keep their edges.
    for place, name, along, y, width, high in (
            (middle, "-x", 4.7, 1.45, 1.5, 1.7), (middle, "-x", 0.0, 2.2, 0.85, 1.2), (middle, "+z", 1.62, 1.9, 1.0, 1.5), (middle, "+z", -1.7, 1.1, 0.9, 1.0), (middle, "+x", 4.65, 1.6, 1.3, 1.9), (middle, "+x", -2.4, 3.4, 0.9, 0.7),
            (middle, "-z", 2.0, 1.4, 0.6, 1.2), (pumps, "-x", -18.6, 3.2, 1.1, 0.9), (pumps, "-x", -9.4, 1.0, 1.4, 0.8), (pumps, "-x", -14.7, 4.8, 1.0, 1.0), (pumps, "+x", -12.6, 3.2, 1.2, 0.9), (pumps, "+x", -18.0, 1.0, 1.5, 0.8),
            (pumps, "+z", -13.6, 3.2, 1.3, 0.9), (pumps, "+z", -10.4, 3.25, 1.3, 1.0), (pumps, "-z", -12.2, 1.1, 1.3, 0.9)):
        out.fallen_plaster(side(*place, name), along, y, width, high, out=-0.0345)
    # Fire behind some windows
    for place, name, along, y, width, high in ((middle, "+z", 2.35, 4.75, 2.6, 0.9), (middle, "-x", 6.3, 2.75, 2.2, 1.1), (pumps, "+z", -10.5, 5.2, 2.4, 1.2), (switches, "-z", 13.5, 3.45, 2.6, 2.0), (switches, "+z", 10.5, 3.4, 2.6, 1.8),
                                                (boilers, "-z", 15.6, 4.2, 2.8, 2.2), (boilers, "+x", 14.3, 3.9, 2.8, 2.4), (brick, "+x", 4.0, 3.4, 2.4, 2.2)):
        out.scorch(side(*place, name), along, y, width, high, -0.03)
    # Rust and long stains on the sheets
    for place, name, spots in ((boilers, "+z", (15.0, 20.2, 24.3, 29.2)), (boilers, "-x", (4.2, 9.3, 15.2)), (boilers, "-z", (17.4, 21.5, 27.6)), (boilers, "+x", (4.4, 11.6)), (switches, "-x", (-20.8, -13.7, -8.2)), (switches, "+x", (-18.6, -10.7)), (switches, "+z", (9.6, 12.0)), (switches, "-z", (10.5, 14.4))):
        for along in spots:
            face = side(*place, name)
            face.decal(str(out.rng.choice(["rust_1", "rust_2"])), along, out.rng.uniform(1.9, 2.4), out.rng.uniform(1.0, 1.5), 2.0, alpha=0.9, out=-0.0342)
            face.decal(str(out.rng.choice(["rust_1", "rust_2", "leak_1"])), along + out.rng.uniform(-0.6, 0.6), 4.35, 1.2, 1.6, alpha=0.9, out=-0.0342)
    # Bullet holes where people take cover
    for place, name, along, y, count, spread in (
            (middle, "+z", -1.7, 1.5, 9, 0.35), (middle, "-z", -4.3, 1.5, 10, 0.4), (middle, "+x", -0.1, 1.7, 7, 0.3), (middle, "-x", 3.6, 1.2, 9, 0.5), (pumps, "+x", -13.9, 1.2, 8, 0.5), (pumps, "-z", -12.0, 1.6, 9, 0.5),
            (pumps, "-x", -10.0, 1.4, 8, 0.4), (brick, "+z", -26.0, 1.5, 9, 0.35), (brick, "+z", -18.0, 1.3, 8, 0.35), (brick, "+x", 6.0, 1.5, 8, 0.35), (brick, "-z", -26.0, 1.6, 8, 0.35), (brick, "-x", 6.0, 1.4, 7, 0.35)):
        out.holes(side(*place, name), along, y, count, spread, 0.056 if place == brick else -0.0335)
    for place, name, along, y, count, spread in (
            (switches, "+x", -9.0, 1.3, 10, 0.5), (switches, "-x", -20.6, 1.4, 8, 0.4), (switches, "+z", 9.4, 1.5, 9, 0.3), (switches, "-z", 12.0, 1.5, 9, 0.5), (boilers, "+z", 15.6, 1.4, 9, 0.4), (boilers, "-x", 6.6, 1.6, 10, 0.6),
            (boilers, "-z", 24.0, 1.5, 9, 0.5), (boilers, "+z", 28.5, 1.7, 8, 0.5), (boilers, "+x", 5.0, 1.6, 8, 0.5)):
        out.holes(side(*place, name), along, y, count, spread, -0.034, 0.03, (22, 22, 23), (188, 190, 190))
    for place, name, count in (((-19.5, 20.75), "+z", 14), ((-19.5, 20.75), "-z", 7), ((0.0, 17.65), "+z", 12), ((0.0, 17.65), "-z", 8), ((6.2, -11.75), "+z", 10), ((6.2, -11.75), "-z", 10), ((24.0, -3.95), "+z", 14), ((24.0, -3.95), "-z", 7)):
        face = side(*place, name)
        out.holes(face, (face.start + face.end) / 2, 1.35, count, 1.1, 0.0195)
        out.fallen_plaster(face, face.start + 0.5, 2.0, 0.8, 0.9, (206, 200, 190), 0.0205, False)
    for place, name in (((32.1, -0.15), "+z"), ((32.1, -0.15), "-z"), ((-4.25, -23.35), "+z"), ((-4.25, -23.35), "-z"), ((4.25, -23.35), "+z"), ((4.25, -23.35), "-z")):
        face = side(*place, name)
        a = out.rng.uniform(face.start + 1.0, face.end - 1.0)
        out.fallen_plaster(face, a, out.rng.uniform(1.0, 1.8), 1.3, 1.4, out=-0.0225)
        out.holes(face, a + 0.6, 1.4, 9, 0.6, -0.021)
    for place, name, count in (((-36.35, -10.9), "+x", 12), ((-19.15, -6.5), "-x", 9), ((-19.15, -6.5), "+x", 8), ((-23.4, -21.35), "+z", 12), ((19.5, 20.75), "+z", 9), ((-32.1, -1.35), "-z", 9), ((27.0, -22.95), "+z", 9), ((-6.2, -10.75), "+z", 8)):
        face = side(*place, name)
        out.holes(face, (face.start + face.end) / 2, 1.4, count, 1.0, 0.02 if abs(place[1]) in (20.75, 1.35, 22.95, 10.75) else 0.007 if place == (-19.15, -6.5) else -0.013, 0.028, (20, 20, 21), (196, 198, 198))
    # Bars stick out of the broken upper edges of the concrete.
    for x, z, count in ((-21.6, 20.75, 3), (-17.4, 20.75, 2), (2.6, 17.65, 3), (-2.2, 17.65, 2), (3.9, -11.75, 3), (8.4, -11.75, 2), (25.6, -3.95, 3), (22.3, -3.95, 2)):
        top = box[min(box, key=lambda key: math.hypot(key[0] - x, key[1] - z))][1][1]
        out.rebar((x, top - 0.02, z), count, 0.09, (0, 1, 0), 0.08, 0.5)
    # Crumbs below all of that
    for x, z, size in ((-5.8, 4.8, 1.7), (1.7, 8.7, 1.5), (-1.7, 8.6, 1.2), (5.7, 4.6, 1.5), (-15.7, -9.4, 1.6), (-15.6, -18.4, 1.4), (-8.4, -12.6, 1.4), (-8.4, -18.0, 1.6), (-13.4, -5.3, 1.5), (-10.4, -5.2, 1.3), (-12.2, -22.7, 1.4),
                       (-21.7, 20.1, 1.5), (-17.4, 21.4, 1.3), (2.3, 17.0, 1.4), (-2.4, 18.3, 1.2), (4.1, -11.1, 1.4), (8.5, -12.4, 1.3), (22.2, -4.6, 1.3), (25.5, -3.2, 1.4), (-29.9, 16.8, 1.5), (-13.3, 1.4, 1.5), (30.6, 16.7, 1.4), (13.3, 2.4, 1.4),
                       (37.0, -30.8, 2.2), (-37.0, -28.0, 2.4), (-37.1, -22.0, 2.0), (-37.2, 9.0, 1.6), (-36.8, 30.6, 2.2), (-27.0, 31.2, 2.4), (21.4, 31.2, 1.8), (36.8, 13.4, 1.8), (-29.2, -31.2, 1.8), (30.4, -0.8, 1.2), (-5.6, -22.6, 1.3), (5.8, -24.1, 1.3)):
        out.debris(x, z, size, 8 if size < 1.6 else 11)
    for x, z, size in ((13.6, -6.0, 3.0), (10.4, -4.6, 2.2), (-24.6, 25.6, 3.4), (30.6, 2.0, 3.0), (-3.8, -20.4, 2.6), (2.6, 13.0, 2.8), (32.0, 27.6, 3.2)):
        out.burnt_ground(x, z, size)
    spots = [(x + out.rng.normal(0, 1.3), 0.0, z + out.rng.normal(0, 1.3)) for x, z in ((-8, 9.6), (7.6, 9.6), (-20, 18.4), (17, 18.6), (-7.6, -25.6), (6, -21), (30, -24.6), (-34, -3.4), (34.6, 5), (0, 28), (-33, 26), (20, 25)) for _ in range(6)]
    out.papers([p for p in spots if abs(p[0]) < 37 and abs(p[2]) < 31 and not any((low[0] - 0.3 < p[0] < high[0] + 0.3) and (low[2] - 0.3 < p[2] < high[2] + 0.3) for low, high, kind in boxes if kind not in ("floor", "border"))])
    # Cables that have come loose, all of them out of reach
    for points in (((-14, 5.9, 4.4), (-11.6, 4.5, 4.0), (-8.2, 4.2, 3.6), (-5, 5.0, 3.4)), ((5, 5.0, 4.4), (8.4, 4.1, 4.8), (11.6, 4.5, 5.0), (14, 5.9, 5.2)), ((-9, 5.5, -9.5), (-4.4, 4.2, -9.1), (2.5, 4.0, -8.8), (9, 5.4, -8.6)),
                   ((-9.4, 6.5, 6.6), (-9.3, 4.4, 6.5), (-9.0, 3.5, 6.7)), ((9.8, 6.0, 6.0), (9.9, 4.2, 6.1), (10.3, 3.45, 5.9)), ((0.6, 6.2, -14.6), (0.7, 4.2, -14.5), (0.4, 3.4, -14.4))):
        points = [(x, min(y, 4.5) if len(points) == 3 and i == 0 else y, z) for i, (x, y, z) in enumerate(points)]
        out.loose_cable(points)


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
    for entry in data["boxes"] + [{"center": (room.low + room.high) / 2, "size": room.high - room.low, "material": "base:building"} for room in ROOMS]:
        center, size = np.array(entry["center"], dtype=float), np.array(entry["size"], dtype=float)
        kind = entry["material"].split(":")[1]
        boxes.append((center - size / 2, center + size / 2, "border" if kind == "wall" else kind))
    # The outside of a building with a room is built as if it was closed, see power_plant_rooms.py.
    count = len(data["boxes"])
    parts, closed = boxes[:count], boxes[count:]
    boxes = [box for box in parts if not any(room.holds(*box[:2]) for room in ROOMS)]
    boxes[5:5] = closed
    floor()
    floor_details(boxes)
    platforms = []
    for low, high, kind in boxes:
        center = (low + high) / 2
        if kind == "border":
            side = ("-x" if center[0] < 0 else "+x") if abs(center[0]) > 30 else ("-z" if center[2] < 0 else "+z")
            {"-x": west_border, "+x": east_border, "+z": south_border, "-z": north_border}[side](out.Edge(side, SIZE))
            if side == "-z":
                north_wall(Face(low, high, "+z"))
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
    bridge((-40.0, 10.8), (-30, 10.8), 4.5, tints=(GALVANIZED, GREEN))
    bridge((30, 13.2), (41.8, 13.2), 4.5, tints=(GALVANIZED, RED))
    for z in (10.3, 11.3):
        mesh.beam((-40.0, 0, z), (-40.0, 5.4, z), 0.18, 0.18, METAL, STEEL)
    mesh.beam((-40.0, 0.3, 10.3), (-40.0, 4.4, 11.3), 0.08, 0.08, METAL, STEEL)
    damage(boxes)
    turbine_hall()
    surroundings()
    return boxes, parts


# ---------- Traces of weather ----------

def weather(boxes):
    """Rain, oil and thirty years of work: broken concrete, weeds in the joints, dirt below everything that drips."""
    time = Weather(boxes, (38, 32))
    core = {"building": (190, 184, 174)}
    time.edges(lambda kind: core[kind], core, 0.7)
    time.dirt((255, 255, 255), 0.7, 0.8, 0.6, wall=0.45)
    time.weeds(0.13, (132, 142, 78), 0.2)
    time.scatter("damp", 26, (1.6, 3.6), alpha=0.9)
    time.scatter("repair", 9, (1.4, 2.4), (156, 154, 148), 1)
    time.scatter("joints", 24, (0.9, 1.9), (178, 160, 128), 0.55)
    time.scatter("litter", 18, (1.0, 1.9), alpha=0.9)
    time.scatter("crackle", 16, (1.4, 2.8), alpha=0.75)
    time.scatter("dust", 14, (1.6, 3.2), (206, 196, 176), 0.6)
    for low, high, kind in boxes:
        if kind != "building":
            continue
        for face in around(low, high):
            for _ in range(round((face.end - face.start) / 1.7)):
                a = random.uniform(face.start + 0.4, face.end - 0.4)
                face.decal(str(random.choice(["streak_1", "streak_2"])), a, high[1] - 1.5, random.uniform(0.35, 0.9), random.uniform(1.4, 2.4), (214, 208, 198), random.uniform(0.3, 0.7), 0.0055, random.random() < 0.5, "wear")


def main():
    source, target = sys.argv[1], os.path.abspath(sys.argv[2])
    samples = int(sys.argv[3]) if len(sys.argv) > 3 else 48
    with open(source, encoding="utf-8") as file:
        data = json.load(file)
    stones.SAVING = True
    closed, boxes = build(data)
    weather(closed)
    inside()
    drop_empty()
    mesh.weld = True
    import bpy  # noqa: F401
    check([(low, high, "wall" if kind == "border" else kind) for low, high, kind in boxes], ground=lambda x, z: np.zeros(np.shape(x)))
    complete(boxes, samples, large=1.45, narrow=8.0, amount=0.008, high=0.012, things=data.get("things", []))
    split_groups()
    from map_plan import pictures, put_forest
    mesh.write(target, materials(), pictures())
    import rounder
    rounder.finish_map(target)
    scenery.save(source)
    put_forest(source)
    print(target, mesh.triangle_count(), "triangles,", round(os.path.getsize(target) / 1e6, 1), "MB")
    for group in sorted({p["group"] for p in mesh.pieces}):
        print(" ", group, sum(len(p["faces"]) for p in mesh.pieces if p["group"] == group))


if __name__ == "__main__":
    main()
