"""Builds the map "Fischerdorf": a fishing village on three terraces above its small harbour.

Usage: python fischerdorf.py <mods/base> [rays] [--plan picture.png]
Layout: attackers land at the eastern end of the quay, defenders come from the upper street in the west.
Target B is the open market hall on the quay, target A the church square on the upper terrace. The lane half way up connects both:
three stairs lead down to the quay and three up to the church. In between stand a tavern with a view over the harbour,
the bakery and the boat shed, which can all be walked through. The harbour is shallow, steps lead out of it.
"""
import math
import sys

import numpy as np

import houses as surroundings
import map_edges as edges
import map_kit as kit
import rooms
import scars
import stones
from map_kit import CONCRETE, METAL, WOOD, Face, around, ground, mesh, random, shade
from map_plan import Plan
from map_finish import canopy, countryside, drop_empty, Weather, fractal, landscape, mix, tuft
from fischerdorf_rooms import ROOMS, STAIRCASE, inside
from geometry import quads, unit
from map_scenery import (ROOF, RUBBLE, SAND, SETTS, STUCCO, TILES, arch, bench, cloth, dome, gabled, leaf_cards, tree, water)

surroundings.CHIMNEY = STUCCO

CREAM, ROSE, CORAL, OCHRE, SKY, LEMON, WHITEWASH = (250, 238, 212), (244, 190, 168), (232, 142, 112), (236, 184, 108), (178, 208, 222), (248, 220, 150), (252, 250, 244)
SEA_GREEN, BLUE, WINE, OLIVE = (112, 168, 150), (92, 138, 186), (172, 82, 78), (140, 152, 100)
STONE, BEAM = (244, 236, 220), (232, 200, 168)
QUAY, LANE, UPPER, SEABED, SEA = 0.0, 1.6, 3.2, -1.1, -0.35
A, B = (5, -15.5), (-12, 12)
plan = Plan("fischerdorf", 32, 26, 15)


def land():
    rock = (RUBBLE, shade(STONE, 0.86))
    plan.ground([
        (-32, -26, 32, 26, UPPER, SETTS, STONE, rock),
        (-32, -6, 32, 6, LANE, SETTS, shade(STONE, 0.97), rock),
        (-32, 6, 32, 17, QUAY, SETTS, shade(STONE, 1.0), rock),
        (-32, 17, 32, 26, SEABED, SAND, (214, 214, 190), rock),
        (6.4, 9.9, 14.6, 15.1, QUAY, WOOD, (226, 200, 170), rock),
        # Floors of the rooms that fischerdorf_rooms.py builds: the staircase with its door to the lane, and the church
        (-8.2, -10.7, -4.7, -6.3, UPPER, TILES, (226, 168, 132), rock),
        (-4.7, -10.7, -0.3, -6.3, LANE, TILES, (226, 168, 132), (STUCCO, (206, 190, 150))),
        (STAIRCASE.openings[1][1], -6.3, STAIRCASE.openings[1][2], -6, LANE, CONCRETE, STONE, rock),
        (0.3, -25.7, 9.7, -21.3, UPPER, TILES, (236, 214, 184), rock),
    ])
    for x0, x1 in ((-21, -18), (0, 3), (19, 22)):
        plan.stairs(x0, 6, x1, 9.2, QUAY, LANE, "-z", CONCRETE, STONE)
    for x0, x1 in ((-22, -19.5), (8, 10.5), (24, 27)):
        plan.stairs(x0, -6, x1, -2.8, LANE, UPPER, "-z", CONCRETE, STONE)
    # Out of the water: the slipway of the boat shed and three flights of steps
    plan.stairs(8, 17, 13, 20.4, SEABED, QUAY, "-z", CONCRETE, (222, 220, 206), rise=0.14)
    for x0, x1 in ((-28, -25), (-4.5, -1.5), (25, 28)):
        plan.stairs(x0, 17, x1, 19.2, SEABED, QUAY, "-z", CONCRETE, STONE)
    water(-32, 17, 32, 24.6, SEA)
    for z0, z1 in ((16.5, 17.04),):
        for a, b in ((-32, -28), (-25, -4.5), (-1.5, 8), (13, 25), (28, 32)):
            mesh.box((a, QUAY - 0.25, z0), (b, QUAY + 0.012, z1), CONCRETE, (240, 234, 220), 0.01, 1.4, ("-y",))
    for x, z, size, y in ((-12, 12, 4, 0), (20, 13, 3.6, 0), (2, 12, 3.4, 0), (-26, 11, 3.4, 0), (-6, -1, 3, 1.6), (18, -1, 3, 1.6), (4, -14, 4, 3.2), (-18, -14, 4, 3.2), (22, -14, 3.6, 3.2)):
        ground("grime", x, z, size, size, random.uniform(0, 360), y, alpha=0.55)
    for x, z, size in ((-15.5, 13.4, 1.6), (-9, 10, 1.4), (4.6, 14, 1.8), (17, 15, 1.6), (-24, 14.6, 1.5)):
        ground("puddle", x, z, size, size * 0.75, random.uniform(0, 360), QUAY, alpha=0.8)
    for x, z in ((-22, 13), (16.6, 8), (5, -11.8), (-16, -1.6)):
        ground("manhole", x, z, 0.75, 0.75, 0, float(plan.height(np.array(x), np.array(z))), tint=(210, 206, 198))
    # The rain runs down the middle of the lane and along the quay in a channel of long stones.
    for x0, x1, z, y in ((-31.6, 31.6, 0.05, LANE), (-31.6, 6.3, 15.75, QUAY), (14.7, 31.6, 15.75, QUAY)):
        x = x0
        while x < x1 - 0.3:
            length = min(random.uniform(0.7, 1.15), x1 - x)
            tone = shade((214, 206, 192), random.uniform(0.84, 1.0))
            mesh.box((x + 0.004, y - 0.03, z - 0.17), (x + length - 0.004, y + 0.004, z + 0.17), CONCRETE, tone, 0.003, None, ("-y",))
            mesh.box((x + 0.004, y - 0.03, z - 0.06), (x + length - 0.004, y + 0.0055, z + 0.06), CONCRETE, shade(tone, 0.72), 0, None, ("-y",))
            x += length
    for x in (-6.5, 5, 16.6, 30):
        ground("drain", x, 16.1, 0.9, 0.4, 0, QUAY, tint=(215, 212, 206))


# ---------- Houses ----------

def climbable(place):
    """Beside the stairs one can jump on low walls and gets close to the windows above."""
    return any(math.hypot(place[0] - x, place[2] - z) < 3.4 for x, z in ((-19.5, 6), (1.5, 6), (20.5, 6), (0.5, -6.5)))


def shuttered(face, a, y, width=0.95, height=1.35, tint=SEA_GREEN, lit=False, shut=False, leak=True, reachable=False):
    """Window with a deep stone frame and wooden shutters. Out of reach the shutters stand open at any angle."""
    tint = shade(tint, random.uniform(0.82, 1.06))
    # Within reach everything stays closer to the wall, because players collide only with the wall itself.
    deep = 0.06 if reachable else 0.095
    for p, q, r_, t in ((a - width / 2 - 0.12, y - 0.1, a - width / 2, y + height + 0.12), (a + width / 2, y - 0.1, a + width / 2 + 0.12, y + height + 0.12), (a - width / 2, y + height, a + width / 2, y + height + 0.12)):
        face.box(p, q, r_, t, -0.02, deep, STUCCO, WHITEWASH, 0.012)
    face.box(a - width / 2 - 0.18, y - 0.16, a + width / 2 + 0.18, y - 0.06, -0.02, 0.1 if reachable else 0.145, CONCRETE, STONE, 0.015)
    if not shut:
        face.flat(a - width / 2, y - 0.06, a + width / 2, y + height, 0.006, "glow" if lit else "window", (255, 255, 255) if lit else shade((112, 126, 134), random.uniform(0.75, 1.15)))
        for p, q, r_, t in ((a - 0.025, y, a + 0.025, y + height), (a - width / 2, y + height * 0.62, a + width / 2, y + height * 0.62 + 0.04), (a - width / 2, y - 0.06, a - width / 2 + 0.05, y + height), (a + width / 2 - 0.05, y - 0.06, a + width / 2, y + height),
                            (a - width / 2, y - 0.06, a + width / 2, y - 0.01), (a - width / 2, y + height - 0.05, a + width / 2, y + height)):
            face.box(p, q, r_, t, 0.004, 0.035, WOOD, WHITEWASH, 0)
        if random.random() < 0.45:
            # A curtain behind the glass
            edge = a + random.choice((-1, 1)) * width * 0.46
            face.flat(edge, y, a + (edge - a) * random.uniform(0.1, 0.5), y + height, 0.0075, "cloth", (214, 208, 194))
        if random.random() < 0.14:
            face.decal("shatter", a + random.uniform(-0.1, 0.1) * width, y + height * random.uniform(0.3, 0.7), width * 0.85, height * 0.6, out=0.0085, flip=random.random() < 0.5, sheet="scars")
    lost = int(random.integers(0, 16)) if not shut else 9
    for side in (-1, 1):
        if lost == (side + 1) // 2:
            # Only the hinges are left, and the wall below was never painted.
            for h in (0.2, 0.8):
                face.box(a + side * (width / 2 + 0.03), y + height * h, a + side * (width / 2 + 0.12), y + height * h + 0.05, deep - 0.01, deep + 0.012, METAL, (96, 66, 48), 0)
            face.decal("blotch", a + side * (width * 0.78), y + height / 2, width * 0.7, height * 1.2, (240, 232, 214), 0.7, 0.004, sheet="wear")
            continue
        if shut:
            slab(face, a + side * width / 2, a, y, height, 0.05, 0.0, tint)
            continue
        angle = 0.0 if reachable else random.choice((0.0, 0.0, random.uniform(0.15, 1.2)))
        hinge = a + side * (width / 2 + 0.04)
        slab(face, hinge, hinge + side * width / 2, y, height, deep + 0.012 if angle == 0 else deep, angle, tint)
    if leak:
        for side in (-1, 1):
            face.decal(str(random.choice(["streak_1", "streak_2"])), a + side * (width / 2 + 0.1), y - 0.62, 0.3, random.uniform(0.7, 1.1), (220, 214, 200), random.uniform(0.35, 0.8), 0.005, sheet="wear")


def slab(face, hinge, end, y, height, out, angle, tint):
    """One wing of a shutter: a frame with slats. angle: how far it stands away from the wall."""
    way = 1 if end > hinge else -1
    wide = abs(end - hinge)
    c, s_ = math.cos(angle), math.sin(angle)

    def at(along, up, depth):
        return face.point(hinge + way * (along * c - depth * s_), up, out + along * s_ + depth * c)

    normal = face.normal * c - way * s_ * np.array([1.0 if i == face.along else 0.0 for i in range(3)])
    thick = 0.032

    def board(p, q, low, high, front, tone):
        points = [at(p, low, front), at(q, low, front), at(q, high, front), at(p, high, front)]
        mesh.add(WOOD, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], tone)

    for p, q, low, high in ((0, 0.055, y, y + height), (wide - 0.055, wide, y, y + height), (0.055, wide - 0.055, y, y + 0.07), (0.055, wide - 0.055, y + height - 0.07, y + height), (0.055, wide - 0.055, y + height * 0.5 - 0.03, y + height * 0.5 + 0.03)):
        board(p, q, low, high, thick, tint)
    count = 10
    for i in range(count):
        if random.random() < 0.05:
            continue
        low = y + 0.075 + i * (height - 0.15) / count
        high = low + (height - 0.15) / count * 0.92
        points = [at(0.055, low, thick - 0.006), at(wide - 0.055, low, thick - 0.006), at(wide - 0.055, high, 0.008), at(0.055, high, 0.008)]
        mesh.add(WOOD, points, [unit(normal + (0, 0.45, 0))] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, 0.93))
    # Back and edges. All sides are closed, from below one would look through a hollow wing into the sky.
    back = [at(0, y, 0), at(wide, y, 0), at(wide, y + height, 0), at(0, y + height, 0)]
    mesh.add(WOOD, back, [-normal] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, 0.8))
    front, middle = [p + normal * thick for p in back], sum(back) / 4
    outward = [unit(p - middle - np.array((0, (p - middle)[1] * (1 - wide / height), 0))) for p in back]
    around_it = [[i, (i + 1) % 4, 4 + (i + 1) % 4] for i in range(4)] + [[i, 4 + (i + 1) % 4, 4 + i] for i in range(4)]
    mesh.add(WOOD, back + front, outward * 2, around_it, shade(tint, 0.9))
    # Seen between the slats: a dark tray behind them
    mesh.add(WOOD, [p - o * 0.004 + normal * 0.003 for p, o in zip(back + front, outward * 2)], [unit(normal - o * 0.5) for o in outward] * 2, [[0, 1, 2], [0, 2, 3]] + around_it, shade(tint, 0.55))


def front_door(face, a, base, width=1.05, height=2.15, tint=BLUE):
    face.box(a - width / 2 - 0.16, base, a + width / 2 + 0.16, base + height + 0.18, -0.02, 0.05, CONCRETE, STONE, 0.01)
    for i in range(5):
        p, q = a - width / 2 + width * i / 5, a - width / 2 + width * (i + 1) / 5
        face.box(p + 0.005, base + 0.02, q - 0.005, base + height, 0.04, 0.075, WOOD, shade(tint, random.uniform(0.88, 1.05)), 0)
    face.box(a + width * 0.3, base + 1.0, a + width * 0.36, base + 1.16, 0.07, 0.11, METAL, (190, 160, 90), 0)
    face.box(a - width / 2, base, a + width / 2, base + 0.06, 0.05, 0.12, CONCRETE, STONE, 0)


def balcony(face, a, y, width=2.0, tint=(52, 56, 58)):
    """Only high above the ground."""
    face.box(a - width / 2, y - 0.12, a + width / 2, y, -0.05, 0.85, CONCRETE, STONE, 0.02)
    for s in (-1, 1):
        face.box(a + s * width * 0.36 - 0.06, y - 0.4, a + s * width * 0.36 + 0.06, y - 0.1, -0.02, 0.5, CONCRETE, STONE, 0.02)
    for h in (0.08, 0.92):
        face.tube([(a - width / 2 + 0.03, y + h, 0.02), (a - width / 2 + 0.03, y + h, 0.81), (a + width / 2 - 0.03, y + h, 0.81), (a + width / 2 - 0.03, y + h, 0.02)], 0.014, tint, sides=5, bend=0.02)
    for i in range(12):
        p = a - width / 2 + 0.03 + i * (width - 0.06) / 11
        mesh.rod(face.point(p, y + 0.08, 0.81), face.point(p, y + 0.92, 0.81), 0.008, METAL, tint, 4, False)


def flowers(face, a, y, width, height, tint=(214, 84, 150)):
    """Climbing plant on a wall."""
    count = round(width * height * 26)
    share = random.random(count) ** 0.6
    along = a + (random.random(count) - 0.5) * width * (0.25 + 0.75 * share)
    places = np.array([face.point(p, y + s * height, random.uniform(0.02, 0.09)) for p, s in zip(along, share)])
    facing = np.tile(face.normal * 3, (count, 1))
    start = len(mesh.pieces)
    green = random.random(count) < 0.55
    leaf_cards(places[green], facing[green], 0.3, (140, 176, 98), random.uniform(0.7, 1.05, green.sum()))
    leaf_cards(places[~green], facing[~green], 0.24, tint, random.uniform(0.8, 1.1, (~green).sum()))
    axis = face.axis
    for piece in mesh.pieces[start:]:
        out = (piece["positions"][:, axis] - face.plane) * face.sign
        piece["positions"][:, axis] = face.plane + np.clip(out, 0.01, 0.13) * face.sign


def pitched(x0, z0, x1, z1, y, tint=(255, 250, 244), wall=CREAM, over=0.32, rise=0.42):
    """Low roof of clay tiles on top of a house. The outer rows are single tiles, none of them lies quite straight."""
    along = "x" if x1 - x0 >= z1 - z0 else "z"
    half = min(x1 - x0, z1 - z0) / 2
    gabled(x0, z0, x1, z1, y - 0.06, y, y + half * rise, STUCCO, wall, roof_tint=tint, along=along, overhang=over, windows=False, step=2.5)
    middle = (z0 + z1) / 2 if along == "x" else (x0 + x1) / 2
    start, end = (x0, x1) if along == "x" else (z0, z1)
    slope = unit((1, -rise))

    def tile(position, out, down, radius, length, tone):
        """Half round tile that points down the roof."""
        way = np.array((0, down, out) if along == "x" else (out, down, 0), dtype=float)
        across = np.array((1, 0, 0) if along == "x" else (0, 0, 1), dtype=float)
        up = unit(np.cross(way, across)) * (1 if np.cross(way, across)[1] > 0 else -1)
        points, normals = [], []
        for t in (0, 1):
            for k in range(5):
                angle = math.pi * k / 4
                normal = across * math.cos(angle) + up * math.sin(angle)
                points.append(position + way * length * t + normal * radius * (1.0 + 0.12 * t))
                normals.append(normal)
        mesh.add(ROOF, points, normals, quads(np.arange(10).reshape(2, 5)), tone)
        # Mortar closes the end that one sees from the street.
        mesh.add(ROOF, points[5:], [unit(way)] * 5, [[0, 1, 2], [0, 2, 3], [0, 3, 4]], shade(tone, 0.55))
        # Closed below, because it reaches over the edge of the roof
        mesh.add(ROOF, [points[0], points[4], points[9], points[5]], [-up] * 4, [[0, 1, 2], [0, 2, 3]], shade(tone, 0.6))

    count = round((end - start + 2 * over) / 0.24)
    for side in (-1, 1):
        for i in range(count):
            if random.random() < 0.05:
                continue  # blown away in some winter
            place = start - over + (i + 0.5) * (end - start + 2 * over) / count
            edge = half + over - 0.34
            position = np.array((place, y + (half - edge) * rise + 0.13 + random.uniform(-0.012, 0.02), middle + side * edge) if along == "x" else (middle + side * edge, y + (half - edge) * rise + 0.13 + random.uniform(-0.012, 0.02), place))
            tile(position, side * slope[0], slope[1], 0.1, random.uniform(0.36, 0.44), shade(tint, random.uniform(0.72, 1.0)))
    # Ridge
    for i in range(round((end - start + 2 * over) / 0.4)):
        p = start - over + i * 0.4
        a_, b_ = (np.array((q, y + half * rise + 0.1 + random.uniform(-0.01, 0.02), middle) if along == "x" else (middle, y + half * rise + 0.1 + random.uniform(-0.01, 0.02), q)) for q in (p, p + 0.43))
        mesh.lathe(a_, b_ - a_, [(0, 0.12), (np.linalg.norm(b_ - a_), 0.135)], ROOF, shade(tint, random.uniform(0.75, 1.0)), 10, exact=True)
    # A chimney on most of the houses
    if half > 1.8 and random.random() < 0.7:
        x, z = (random.uniform(start + 1, end - 1), middle + random.uniform(-0.8, 0.8)) if along == "x" else (middle + random.uniform(-0.8, 0.8), random.uniform(start + 1, end - 1))
        top = y + half * rise + 0.75
        mesh.box((x - 0.3, y, z - 0.24), (x + 0.3, top, z + 0.24), STUCCO, WHITEWASH, 0.02, 1)
        mesh.box((x - 0.36, top, z - 0.3), (x + 0.36, top + 0.09, z + 0.3), CONCRETE, STONE, 0.015)
        for s_ in (-0.15, 0.15):
            mesh.box((x + s_ - 0.05, top + 0.09, z - 0.22), (x + s_ + 0.05, top + 0.34, z + 0.22), ROOF, WHITEWASH, 0)
        mesh.box((x - 0.36, top + 0.34, z - 0.3), (x + 0.36, top + 0.4, z + 0.3), ROOF, tint, 0.01)


def house(x0, z0, x1, z1, base, height, tint, shutters=SEA_GREEN, floor_doors=(), rows=None, sides="-x+x-z+z", roof=True, room=None):
    """Closed house. floor_doors: (side, along, height of the ground there, color). room: its openings take the place of windows."""
    low, high = np.array((x0, base - 0.05, z0), dtype=float), np.array((x1, base + height, z1), dtype=float)
    plan.solid(low, high, STUCCO, tint, 0.03, 1.0, skip=("-y",))
    for face in around(low, high):
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        if name not in sides:
            continue
        length = face.end - face.start
        # They reach behind the rounded corners of the wall.
        face.box(face.start, base - 0.03, face.end, base + 0.45, -0.07, 0.014, RUBBLE, shade(STONE, 0.95), 0.01, 1.2)
        face.box(face.start - 0.02, base + height - 0.22, face.end + 0.02, base + height, -0.07, 0.1, STUCCO, WHITEWASH, 0.02, 2)
        face.dirt(face.start, face.end, base + 0.44, 0.55, 0.45, 0.004)
        for _ in range(round(length / 2.2)):
            face.decal(str(random.choice(["leak_1", "leak_2"])), random.uniform(face.start + 0.4, face.end - 0.4), base + height - 0.95, random.uniform(0.6, 1.2), 1.4, alpha=random.uniform(0.2, 0.5), out=0.005)
        if random.random() < 0.5:
            face.decal("chips", random.uniform(face.start + 1, face.end - 1), base + random.uniform(1, height - 1), 1.8, 0.9, alpha=0.8, out=0.004)
        count = max(1, round(length / 2.4))
        doors = [d for d in floor_doors if d[0] == name]
        for _, a, y, color in doors:
            front_door(face, a, y, tint=color)
        for level in rows or np.arange(base + 1.15, base + height - 1.6, 2.6):
            for i in range(count):
                a = face.start + (i + 0.5) * length / count
                if any(abs(a - d[1]) < 1.35 and level < d[2] + 2.6 for d in doors):
                    continue
                first = len(mesh.pieces)
                shuttered(face, a, level, tint=shutters, lit=random.random() < 0.04, shut=random.random() < 0.18, reachable=level < base + 3.2 or climbable(face.point(a, level)))
                if room and any(o[0] == name and o[1] - 1 < a < o[2] + 1 and o[3] < level + 1.5 and o[4] > level - 0.2 for o in room.openings):
                    del mesh.pieces[first:]
    if roof:
        pitched(x0, z0, x1, z1, base + height, shade((255, 250, 244), random.uniform(0.9, 1)), tint)


def room(x0, z0, x1, z1, base, height, tint, doors, shutters=SEA_GREEN, light=None, thick=0.3, floor=None):
    """House with a room one can enter. doors: side -> openings of the wall. light: (x0, z0, x1, z1) open to the sky."""
    top = base + height
    plan.wall(x0, z0, x1, z0 + thick, base, top, STUCCO, tint, doors.get("-z", ()), 0.02)
    plan.wall(x0, z1 - thick, x1, z1, base, top, STUCCO, tint, doors.get("+z", ()), 0.02)
    plan.wall(x0, z0 + thick, x0 + thick, z1 - thick, base, top, STUCCO, tint, doors.get("-x", ()), 0.02)
    plan.wall(x1 - thick, z0 + thick, x1, z1 - thick, base, top, STUCCO, tint, doors.get("+x", ()), 0.02)
    a, b, c, d = light
    for p, q, r, s in ((x0, z0, a, z1), (c, z0, x1, z1), (a, z0, c, b), (a, d, c, z1)):
        plan.solid((p, top, q), (r, top + 0.25, s), STUCCO, WHITEWASH, 0, 1.0)
    for x in np.arange(x0 + 0.7, x1 - 0.4, 0.9):
        for q, s in ((z0 + thick, b), (d, z1 - thick)) if a < x < c else ((z0 + thick, z1 - thick),):
            mesh.rod((x, top - 0.06, q), (x, top - 0.06, s), 0.07, WOOD, shade(BEAM, random.uniform(0.85, 1.05)), 8, False)
    # Row of tiles along the edge of the roof
    for low, high in (((x0 - 0.06, z0 - 0.06), (x1 + 0.06, z0 + 0.25)), ((x0 - 0.06, z1 - 0.25), (x1 + 0.06, z1 + 0.06)), ((x0 - 0.06, z0 + 0.25), (x0 + 0.25, z1 - 0.25)), ((x1 - 0.25, z0 + 0.25), (x1 + 0.06, z1 - 0.25))):
        mesh.box((low[0], top + 0.24, low[1]), (high[0], top + 0.36, high[1]), ROOF, (255, 250, 244), 0.02, 1.2)
    outer = np.array((x0, base, z0), dtype=float), np.array((x1, top, z1), dtype=float)
    for face in around(*outer):
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        for p, q, bottom, up in doors.get(name, ()):
            for e in (p - 0.12, q):
                face.box(e, base + bottom, e + 0.12, base + up + 0.12, -0.05, 0.04, STUCCO if bottom else WOOD, WHITEWASH if bottom else shutters, 0)
            face.box(p, base + up, q, base + up + 0.12, -0.05, 0.04, STUCCO if bottom else WOOD, WHITEWASH if bottom else shutters, 0)
            if bottom:
                face.box(p - 0.16, base + bottom - 0.08, q + 0.16, base + bottom, -0.31, 0.08, STUCCO, WHITEWASH, 0)
        for _ in range(3):
            face.decal("leak_1", random.uniform(face.start + 0.4, face.end - 0.4), top - 0.42, 0.9, 0.75, alpha=0.35, out=0.004)
    return outer


# ---------- Quay ----------

def market():
    """Open hall for the fish market: columns, a tiled roof, stone tables with ice."""
    x0, x1, z0, z1, top = -17, -7, 8.8, 15.2, 3.5
    for x in (x0 + 0.2, x0 + 3.4, x1 - 3.4, x1 - 0.2):
        for z in (z0 + 0.2, z1 - 0.2):
            plan.solid((x - 0.17, 0, z - 0.17), (x + 0.17, top, z + 0.17), RUBBLE, STONE, 0.03, 0.8)
            mesh.box((x - 0.27, top - 0.3, z - 0.27), (x + 0.27, top - 0.02, z + 0.27), CONCRETE, STONE, 0.03)
            mesh.box((x - 0.24, 0, z - 0.24), (x + 0.24, 0.3, z + 0.24), CONCRETE, STONE, 0.03)
    plan.solid((x0 - 0.4, top, z0 - 0.4), (x1 + 0.4, top + 0.25, z1 + 0.4), WOOD, BEAM, 0.02, 1.1)
    for x in np.arange(x0, x1 + 0.1, 0.9):
        mesh.box((x - 0.06, top - 0.13, z0 - 0.3), (x + 0.06, top, z1 + 0.3), WOOD, shade(BEAM, random.uniform(0.85, 1.05)), 0, 2)
    pitched(x0 - 0.3, z0 - 0.3, x1 + 0.3, z1 + 0.3, top + 0.24, wall=CREAM, rise=0.36, over=0.14)
    for x, z in ((-15.2, 10.1), (-8.8, 10.1), (-15.2, 13.9), (-8.8, 13.9)):
        plan.solid((x - 1.05, 0.12, z - 0.45), (x + 1.05, 0.9, z + 0.45), TILES, (236, 244, 246), 0.02, 0.7)
        plan.hidden((x - 1.0, 0, z - 0.4), (x + 1.0, 0.12, z + 0.4), "round")
        mesh.box((x - 0.9, 0, z - 0.3), (x + 0.9, 0.12, z + 0.3), CONCRETE, STONE, 0)
        mesh.box((x - 0.95, 0.9, z - 0.36), (x + 0.95, 0.94, z + 0.36), STUCCO, (236, 246, 252), 0.01, 0.2)
        for i in range(11):
            fish(x - 0.82 + i * 0.165, 0.955, z + random.uniform(-0.06, 0.06), random.uniform(0.24, 0.32), [(150, 166, 178), (196, 124, 104), (120, 140, 150)][i % 3])
    for x, digit in ((-15.2, "1"), (-8.8, "2")):
        mesh.box((x - 0.35, 2.55, z0 - 0.02), (x + 0.35, 3.25, z0 + 0.03), WOOD, BLUE, 0.01)
        face = Face(np.array((x - 0.35, 2.55, z0 - 0.02)), np.array((x + 0.35, 3.25, z0 + 0.03)), "-z")
        face.mark(digit, x, 2.9, 0.3, 0.56, (255, 252, 244), 0.95, 0.006)
        plan.hidden((x - 0.35, 2.55, z0 - 0.1), (x + 0.35, 3.5, z0 + 0.1), "round")


def fish(x, y, z, length, tint):
    """Fish that lies on ice, its head towards the customer."""
    outline = [(0, 0.0), (0.12, 0.09), (0.35, 0.14), (0.6, 0.1), (0.82, 0.035), (1.0, 0.11)]
    for side in (-1, 1):
        points = [(x, y + 0.022, z + (t - 0.5) * length) for t, _ in outline] + [(x + side * w * length, y, z + (t - 0.5) * length) for t, w in outline]
        n = len(outline)
        faces = [[i, i + 1, n + i + 1] for i in range(n - 1)] + [[i, n + i + 1, n + i] for i in range(n - 1)]
        mesh.add(METAL, points, [(side * 0.5, 0.85, 0)] * len(points), faces, shade(tint, random.uniform(0.85, 1.1)))


def boat_shed():
    """Wooden shed on the quay with a boat on trestles. Open to the slipway and at both ends."""
    x0, x1, z0, z1, top = 6, 15, 9.5, 15.5, 3.8
    boards = (255, 255, 255)
    plan.wall(x0, z0, x1, z0 + 0.2, 0, top, WOOD, boards, [(7.2, 8.8, 1.1, 2.2), (12.2, 13.8, 1.1, 2.2)], 0.01)
    plan.wall(x0, z1 - 0.2, x1, z1, 0, top, WOOD, boards, [(8.4, 12.6, 0, 3.0)], 0.01)
    plan.wall(x0, z0 + 0.2, x0 + 0.2, z1 - 0.2, 0, top, WOOD, boards, [(12.2, 14.2, 0, 2.5)], 0.01)
    plan.wall(x1 - 0.2, z0 + 0.2, x1, z1 - 0.2, 0, top, WOOD, boards, [(10.4, 12.2, 0, 2.5)], 0.01)
    for a, b, c, d in ((x0 - 0.3, z0 - 0.3, x1 + 0.3, 11.2), (x0 - 0.3, 13.2, x1 + 0.3, z1 + 0.3), (x0 - 0.3, 11.2, 7.4, 13.2), (13.6, 11.2, x1 + 0.3, 13.2)):
        plan.solid((a, top, b), (c, top + 0.2, d), WOOD, BEAM, 0, 1.0)
        mesh.box((a, top + 0.19, b), (c, top + 0.3, d), ROOF, (255, 250, 244), 0.02, 1.2)
    for x in (7.4, 10.5, 13.6):
        for z in (z0 + 0.28, z1 - 0.28):
            plan.solid((x - 0.09, 0, z - 0.09), (x + 0.09, top, z + 0.09), WOOD, BEAM, 0)
        plan.solid((x - 0.09, top - 0.22, z0 + 0.2), (x + 0.09, top - 0.02, z1 - 0.2), WOOD, BEAM, 0, 1.2)
    boat(10.5, 11.9, QUAY + 0.42, 4.2, 1.5, 0.75, BLUE, along="x", dry=True)
    for x in (9.4, 11.6):
        mesh.box((x - 0.08, 0, 11.3), (x + 0.08, 0.5, 12.5), WOOD, BEAM, 0.01)
    plan.solid((6.3, 0, 9.75), (8.3, 0.86, 10.35), WOOD, (240, 210, 176), 0.015)
    outer = Face(np.array((x0, 0, z0)), np.array((x1, top, z1)), "+z")
    outer.mark("3", 7.2, 2.6, 0.5, 0.9, (90, 120, 140), 0.85, 0.008)
    for face in around(np.array((x0, 0, z0)), np.array((x1, top, z1))):
        for i in range(round((face.end - face.start) / 0.5)):
            a = face.start + 0.25 + i * 0.5
            face.box(a - 0.025, 3.0, a + 0.025, top - 0.02, 0, 0.02, WOOD, shade(boards, 0.85), 0)
    # Oars and a net on the wall inside
    inner = Face(np.array((x0, 0, z0)), np.array((x0 + 0.2, top, z1)), "+x")
    for i in range(3):
        inner.tube([(10.6 + i * 0.3, 0.1, 0.05), (10.6 + i * 0.3, 2.7, 0.04)], 0.022, (240, 220, 180), sides=6)
        inner.box(10.52 + i * 0.3, 2.3, 10.68 + i * 0.3, 2.9, 0.02, 0.05, WOOD, (240, 220, 180), 0)


def boat(x, z, y, length, width, height, tint, along="x", dry=False, cabin=False, touched=True):
    """Wooden fishing boat. Its box is the collision, unless nobody gets there (touched)."""
    sides, rows = 14, 5
    grid = np.zeros((sides + 1, 2 * rows + 1, 3))
    for i in range(sides + 1):
        t = i / sides * 2 - 1
        beam = (1 - abs(t) ** 2.6) ** 0.62 if t > -0.86 else (1 - 0.86 ** 2.6) ** 0.62 * (0.8 + 0.2 * (t + 1) / 0.14)
        beam = max(beam, 0.03)
        lift = 0.18 * abs(t) ** 3
        for k in range(2 * rows + 1):
            s = k / rows - 1
            across = math.copysign(abs(s) ** 0.6, s) * beam
            down = (1 - abs(s) ** 2.4)
            grid[i, k] = (t * length / 2, y + height * (1 - down * (0.55 + 0.45 * beam)) + lift * height, across * width / 2)
    normal = np.cross(np.gradient(grid, axis=0), np.gradient(grid, axis=1))
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-6)
    normal *= np.where((normal * (0, -1, 0) + normal * np.array([0, 0, 1]) * np.sign(grid[..., 2:3])).sum(2, keepdims=True) < 0, -1, 1)

    def place(points):
        points = np.array(points, dtype=float).reshape(-1, 3)
        result = points.copy()
        if along == "x":
            result[:, 0] += x
            result[:, 2] += z
        else:
            result[:, 0], result[:, 2] = x + points[:, 2], z + points[:, 0]
        return result

    turned = normal if along == "x" else normal[..., [2, 1, 0]]
    index = quads(np.arange(grid.shape[0] * grid.shape[1]).reshape(grid.shape[:2]))
    mesh.add(WOOD, place(grid), turned.reshape(-1, 3), index, tint)
    mesh.add(WOOD, place(grid * (0.985, 1, 0.94) + (0, 0.03, 0)), -turned.reshape(-1, 3), index, (244, 226, 196))
    # Both ends are closed, outside and inside.
    for end, way in ((0, -1), (-1, 1)):
        for ring, out, tone in ((grid[end], way, tint), (grid[end] * (0.985, 1, 0.94) + (0, 0.03, 0), -way, (244, 226, 196))):
            facing = np.array((out, 0, 0) if along == "x" else (0, 0, out), dtype=float)
            mesh.add(WOOD, place(np.stack([ring[:rows + 1], ring[:rows - 1:-1]])), np.tile(facing, (2 * rows + 2, 1)), quads(np.arange(2 * rows + 2).reshape(2, rows + 1)), tone)
    for side in (0, -1):
        edge = place(grid[:, side])
        mesh.tube(list(edge), 0.035, WOOD, WHITEWASH, 6, 0.05)
    level = y + height * 0.72
    for t in (-0.45, 0.05, 0.5):
        w = (1 - abs(t) ** 2.6) ** 0.62 * width * 0.46
        corners = place([(t * length / 2 - 0.13, level, -w), (t * length / 2 + 0.13, level + 0.05, w)])
        mesh.box(corners[0], corners[1], WOOD, (240, 214, 180), 0.008)
    top = y + height * 1.12
    if cabin:
        corners = place([(-length * 0.28, y + height * 0.5, -width * 0.3), (-length * 0.02, y + height + 1.25, width * 0.3)])
        mesh.box(corners[0], corners[1], WOOD, WHITEWASH, 0.03, 0.8)
        low, high = corners.min(0), corners.max(0)
        for face in around(low, high):
            face.flat(face.start + 0.14, high[1] - 0.62, face.end - 0.14, high[1] - 0.18, 0.008, "window", (110, 128, 136))
        corners = place([(-length * 0.31, y + height + 1.25, -width * 0.36), (length * 0.01, y + height + 1.33, width * 0.36)])
        mesh.box(corners[0], corners[1], WOOD, tint, 0.015)
        mast = place([(-length * 0.05, y + height + 1.3, 0)])[0]
        mesh.rod(mast, mast + np.array((0, 1.9, 0)), 0.03, WOOD, (244, 226, 196), 7)
        plan.hidden(np.minimum(low, corners.min(0)), np.maximum(high, corners.max(0)), "round")
    if not touched:
        return
    corners = place([(-length / 2, min(y, SEABED + 0.05) if not dry else 0.0, -width / 2), (length / 2, top - 0.02, width / 2)])
    plan.hidden(corners.min(0), corners.max(0), "round")


def harbour():
    for args in ((-17, 21.6, SEA - 0.32, 6.0, 2.1, 1.05, SEA_GREEN), (-7.6, 22.8, SEA - 0.24, 4.2, 1.6, 0.8, WINE), (2.4, 21.4, SEA - 0.3, 5.4, 1.9, 1.0, BLUE), (18.6, 21.8, SEA - 0.34, 6.6, 2.3, 1.1, (236, 150, 92))):
        boat(*args, cabin=args[3] > 5.6)
    breakwater()
    # Bollards, rings and small ladders at the edge of the quay
    for x in (-22, -16, -9.5, 3.5, 16.5, 21.5):
        plan.solid((x - 0.2, 0, 16.2), (x + 0.2, 0.55, 16.6), METAL, (74, 78, 80), 0.06)
        mesh.lathe((x, 0.5, 16.4), (0, 1, 0), [(0, 0.2), (0.05, 0.25), (0.12, 0.24), (0.16, 0.1)], METAL, (74, 78, 80), 14)
    edge = Face(np.array((-32, SEABED, 16)), np.array((32, 0, 17)), "+z")
    for x in (-13, 5.6, 20):
        for s in (-0.22, 0.22):
            edge.tube([(x + s, SEABED + 0.1, 0.07), (x + s, -0.05, 0.07)], 0.02, (150, 110, 80), sides=6)
        for i in range(4):
            edge.box(x - 0.22, SEABED + 0.2 + i * 0.24, x + 0.22, SEABED + 0.23 + i * 0.24, 0.05, 0.09, METAL, (150, 110, 80), 0)
    for i in range(16):
        edge.decal("algae", -30 + i * 4, SEA - 0.1, 4, 0.75, (220, 235, 200), 0.95, 0.007, i % 2 == 0, "scars")
        edge.decal("lime", -30 + i * 4, -0.22, 4, 0.3, alpha=random.uniform(0.3, 0.7), out=0.008, sheet="scars")
    # Lobster cages and nets lie fixed in low heaps as cover
    for x, z, w, d, h in ((-3.4, 12.8, 1.8, 1.4, 1.3), (18, 11.8, 1.8, 1.4, 1.3), (-22.8, 10.4, 1.4, 1.8, 1.3)):
        cages(x, z, w, d, h)
    for x, z, size, tone in ((2.2, 14.4, 1.2, 1), (16.9, 13.6, 0.9, 0.9), (-25.4, 14.8, 1.2, 0.95), (4.6, 10.6, 0.9, 1)):
        crate(x, z, size, QUAY, tone)


def breakwater():
    """Mole of large blocks in front of the open sea. Storms have taken its upper part, so one sees the water behind it."""
    for i in range(16):
        a = -32 + i * 4
        plan.hidden((a + 0.02, SEABED, 24.6), (a + 3.98, 1.7, 26), RUBBLE if i in (0, 1, 14, 15) else "round")
        tone = shade(STONE, random.uniform(0.82, 0.95))
        if i in (0, 1, 14, 15):
            stones.block((a + 0.02, SEABED, 24.6), (a + 3.98, 1.7, 26), RUBBLE, tone, 0.16, 0.4, 0.03)
            continue
        cut = a + random.uniform(1.4, 2.6)
        for p, q in ((a + 0.02, cut - 0.03), (cut + 0.03, a + 3.98)):
            top = random.choice((-0.12, 0.05, 0.2, 0.42))
            stones.block((p, SEABED, 24.6 + random.uniform(0, 0.12)), (q, top, 26), RUBBLE, shade(tone, random.uniform(0.9, 1.05)), 0.15, 0.6, 0.03)
            for _ in range(int(random.integers(0, 3))):
                edges.chunk(np.array((random.uniform(p + 0.4, q - 0.3), top - 0.05, random.uniform(24.95, 25.7))), random.uniform(0.2, 0.42), tone, RUBBLE, 0.9)
    # Iron posts with a rope that still mark the mole
    posts = [(x, 25.1) for x in np.arange(-22, 23, 5.5)]
    for x, z in posts:
        mesh.rod((x, 0, z), (x + random.uniform(-0.06, 0.06), 1.35, z), 0.045, METAL, (120, 84, 60), 7)
    edges.hanging([(x, 1.25, z) for x, z in posts], 0.35, 0.018, (206, 190, 156), parts=8)
    wall = Face(np.array((-32, SEABED, 24.6)), np.array((32, 1.7, 26)), "-z")
    for i in range(21):
        wall.decal("algae", -30.4 + i * 3.04, SEA - 0.06, 3.04, 0.7, (220, 235, 200), 0.95, 0.012, i % 2 == 0, "scars")


def crate(x, z, size, base, tone=1.0):
    half = size / 2
    low, high = np.array((x - half, base, z - half)), np.array((x + half, base + size, z + half))
    plan.hidden(low, high, WOOD)
    kit.wooden_crate(low, high, shade((255, 236, 208), tone), braces=size > 1)


def cages(x, z, w, d, h, base=0.0):
    """Stack of cages made of slats, tied together."""
    plan.hidden((x - w / 2, base, z - d / 2), (x + w / 2, base + h, z + d / 2), "round")
    for level in range(2):
        for i in range(2):
            low = np.array((x - w / 2 + i * w / 2 + 0.01, base + level * h / 2, z - d / 2))
            high = low + (w / 2 - 0.02, h / 2 - 0.015, d)
            mesh.box(low + 0.05, high - 0.05, METAL, (66, 60, 52), 0)
            for face in around(low, high):
                n = max(4, round((face.end - face.start) / 0.13))
                for k in range(n):
                    a = face.start + (k + 0.5) * (face.end - face.start) / n
                    face.box(a - 0.03, low[1], a + 0.03, high[1], -0.05, 0, WOOD, shade(BEAM, random.uniform(0.85, 1.08)), 0)
            for k in range(6):
                q = low[2] + (k + 0.5) * d / 6
                mesh.box((low[0], high[1] - 0.03, q - 0.05), (high[0], high[1], q + 0.05), WOOD, shade(BEAM, random.uniform(0.85, 1.08)), 0)
    mesh.tube([(x - w * 0.3, base + h + 0.0, z - d / 2 - 0.01), (x - w * 0.3, base + h + 0.012, z), (x - w * 0.3, base + h, z + d / 2 + 0.01)], 0.018, "cloth", (220, 150, 60), 5, 0.02)


# ---------- Rows of houses ----------

def lower_row():
    """Between lane and quay. The fronts look over the harbour."""
    house(-32, 1, -22, 6, LANE, 5.6, ROSE, SEA_GREEN, [("-z", -27, LANE, BLUE)], sides="+x-z+z")
    tavern()
    house(-8, 1, -1, 6, LANE, 6.4, LEMON, BLUE, [("-z", -4.4, LANE, WINE)])
    house(4, 1, 11, 6, LANE, 5.8, CORAL, OLIVE, [("-z", 7.4, LANE, SEA_GREEN)])
    house(11, 1, 18, 6, LANE, 6.8, SKY, WINE, [("-z", 14.6, LANE, WINE)])
    house(23, 1, 32, 6, LANE, 5.6, CREAM, SEA_GREEN, [("-z", 27.6, LANE, OLIVE)], sides="-x-z+z")
    # Lower fronts at the level of the quay: cellars with round doors, closed
    front = Face(np.array((-32, 0, 0)), np.array((32, LANE, 6)), "+z")
    for a, tint in ((-29, BLUE), (-25, WINE), (-15, SEA_GREEN), (-10.4, BLUE), (-5.6, OLIVE), (6, WINE), (9.4, SEA_GREEN), (13.4, BLUE), (16.4, OLIVE), (25.4, SEA_GREEN), (29.4, WINE)):
        front.box(a - 0.75, 0, a + 0.75, 1.42, -0.02, 0.05, CONCRETE, STONE, 0.01)
        for i in range(6):
            p = a - 0.6 + i * 0.2
            front.box(p + 0.005, 0.03, p + 0.195, 1.28, 0.04, 0.07, WOOD, shade(tint, random.uniform(0.88, 1.05)), 0)
    for a, b in ((-32, -21), (-18, 0), (3, 19), (22, 32)):
        front.dirt(a, b, 0, 0.5, 0.6)
    for a, y, w, h, tint in ((-23.4, 1.7, 1.6, 3.6, (232, 90, 150)), (5.2, 1.7, 1.8, 3.4, (232, 90, 150)), (24.2, 1.7, 1.6, 3.0, (240, 160, 70))):
        flowers(front, a, y, w, h, tint)
    for a, y in ((-27, LANE + 2.8), (7.5, LANE + 2.9), (14.5, LANE + 2.9), (27.5, LANE + 2.8)):
        balcony(front, a, y)
    # Railings where the lane ends above the quay, next to the stairs
    for a, b in ((-22, -21), (-18, -17), (-1, 0), (3, 4), (18, 19), (22, 23)):
        plan.solid((a, LANE, 5.75), (b, LANE + 0.95, 6), STUCCO, WHITEWASH, 0.03, 1.0, skip=("-y",))


def tavern():
    """One can walk through it from the lane and jump out of its windows onto the quay."""
    x0, x1, z0, z1 = -17, -8, 0.5, 6
    room(x0, z0, x1, z1, LANE, 3.2, OCHRE, {"-z": [(-15, -13.2, 0, 2.3), (-11.6, -10, 1.0, 2.1)], "+z": [(-15.8, -13.8, 0.95, 2.2), (-12.8, -10.8, 0.95, 2.2)], "-x": [(2.2, 3.8, 0, 2.3)]}, BLUE, (-14.6, 2.2, -10, 4.4))
    plan.solid((-9.6, LANE, 1.4), (-8.9, LANE + 1.0, 4.6), WOOD, (240, 206, 168), 0.015, 0.8)
    mesh.box((-9.68, LANE + 1.0, 1.34), (-8.85, LANE + 1.05, 4.66), CONCRETE, STONE, 0.01)
    shelf = Face(np.array((-9, LANE, 0.8)), np.array((-8.3, LANE + 3, 5.7)), "-x")
    shelf.plane = -8.3
    for k in range(3):
        shelf.box(1.4, LANE + 1.35 + k * 0.45, 4.6, LANE + 1.39 + k * 0.45, 0, 0.14, WOOD, BEAM, 0)
        for i in range(14):
            c = shelf.point(1.56 + i * 0.22, LANE + 1.39 + k * 0.45, 0.07)
            mesh.lathe(c, (0, 1, 0), [(0, 0.035), (0.14, 0.035), (0.19, 0.014), (0.26, 0.014)], "window", [(70, 110, 70), (130, 80, 50), (150, 170, 160)][(i + k) % 3], 8)
    for x, z in ((-15.6, 4.8), (-12, 4.9)):
        plan.solid((x - 0.55, LANE, z - 0.4), (x + 0.55, LANE + 0.74, z + 0.4), WOOD, (240, 206, 168), 0.02)


def bakery():
    """House at the church square with doors to the street and to the square."""
    x0, x1, z0, z1 = -13, -5, -25.4, -17.6
    room(x0, z0, x1, z1, UPPER, 3.3, LEMON, {"+z": [(-11.8, -10.2, 0, 2.3), (-8.8, -6.8, 1.0, 2.1)], "+x": [(-21, -19.2, 0, 2.3), (-24, -22.8, 1.0, 2.1)]}, WINE, (-11, -23, -7, -19.6))
    plan.solid((x0 + 0.3, UPPER, z0 + 0.3), (-9.6, UPPER + 2.0, -23.6), STUCCO, WHITEWASH, 0.04, 0.8)
    oven = Face(np.array((x0 + 0.3, UPPER, z0 + 0.3)), np.array((-9.6, UPPER + 2.0, -23.6)), "+z")
    oven.box(-11.7, UPPER + 0.85, -10.6, UPPER + 1.45, -0.02, 0.012, METAL, (34, 28, 24), 0)
    oven.box(-11.85, UPPER + 0.75, -10.45, UPPER + 0.85, -0.02, 0.1, CONCRETE, STONE, 0)
    plan.solid((-9.2, UPPER, -19.0), (-6.4, UPPER + 0.95, -18.4), WOOD, (240, 206, 168), 0.015)
    for i in range(9):
        c = np.array((-9.0 + i * 0.3, UPPER + 0.98, -18.7))
        mesh.lathe(c - (0.11, 0, 0), (1, 0, 0), [(0, 0.02), (0.04, 0.06), (0.18, 0.06), (0.22, 0.02)], SAND, (236, 178, 112), 9)


def upper_row():
    """Between the lane and the upper street, and the houses in the north."""
    house(-32, -11, -22, -6, UPPER, 5.2, OCHRE, WINE, [("-z", -26, UPPER, SEA_GREEN)], sides="+x-z+z")
    house(-19.5, -11, -8.5, -6, UPPER, 6.0, CREAM, BLUE, [("-z", -15.4, UPPER, WINE)])
    house(-8.5, -11, 0, -6, UPPER, 5.4, ROSE, SEA_GREEN, [("-z", -4.4, UPPER, BLUE)], room=STAIRCASE)
    house(12, -11, 23, -6, UPPER, 5.8, LEMON, OLIVE, [("-z", 16.5, UPPER, WINE)])
    lane = Face(np.array((-32, LANE, -11)), np.array((32, UPPER, -6)), "+z")
    for a, tint in ((-28, SEA_GREEN), (-24.6, BLUE), (-16.4, WINE), (-6, BLUE), (14.6, WINE), (19.4, SEA_GREEN)):
        lane.box(a - 0.62, LANE, a + 0.62, LANE + 1.5, -0.02, 0.05, CONCRETE, STONE, 0.01)
        for i in range(5):
            p = a - 0.5 + i * 0.2
            lane.box(p + 0.005, LANE + 0.03, p + 0.195, LANE + 1.36, 0.04, 0.07, WOOD, shade(tint, random.uniform(0.88, 1.05)), 0)
    for a, b in ((-32, -22), (-19.5, 8), (10.5, 24), (27, 32)):
        lane.dirt(a, b, LANE, 0.5, 0.6)
    for a, w, h, tint in ((-11, 1.7, 3.0, (232, 90, 150)), (-3.9, 1.6, 2.6, (240, 160, 70)), (21, 1.7, 3.0, (232, 90, 150))):
        flowers(lane, a, UPPER + 0.1, w, h, tint)
    # Terrace of the church square above the lane, and parapets beside the stairs
    for a, b in ((0, 8), (10.5, 12), (23, 24), (27, 32)):
        plan.solid((a, UPPER, -6.3), (b, UPPER + 0.95, -6), STUCCO, WHITEWASH, 0.03, 1.0, skip=("-y",))
    bakery()
    house(-32, -26, -14, -18, UPPER, 5.4, SKY, WINE, [("+z", -28, UPPER, BLUE), ("+z", -19, UPPER, WINE)], sides="+x+z")
    house(16.5, -26, 32, -17.5, UPPER, 5.6, CORAL, SEA_GREEN, [("+z", 20, UPPER, BLUE), ("+z", 27, UPPER, SEA_GREEN)], sides="-x+z")
    # Houses over the lane with an arch below, so that nobody sees along all of it
    for x0, x1, p, q, tint in ((-5.6, -2.2, -5.6, -2.9, WHITEWASH), (14.2, 17.4, -2.1, 0.6, WHITEWASH)):
        for a, b in ((-6, p), (q, 1)):
            if b - a > 0.3:
                plan.solid((x0, LANE, a), (x1, LANE + 2.9, b), STUCCO, tint, 0.03, 1.0, skip=("-y",))
        plan.solid((x0, LANE + 2.9, -6), (x1, LANE + 5.4, 1), STUCCO, tint, 0.03, 1.0)
        for d0, d1 in ((x0, x0 + 0.4), (x1 - 0.4, x1)):
            arch(plan, 2, p, q, LANE + 1.9, LANE + 2.9, d0, d1, STUCCO, tint)
        for side in ("-x", "+x"):
            face = Face(np.array((x0, LANE, -6)), np.array((x1, LANE + 5.4, 1)), side)
            for a in (-4.4, -0.6):
                shuttered(face, a, LANE + 3.5, 0.9, 1.2, BLUE, leak=False)
            face.dirt(max(q, -6), 1, LANE, 0.5, 0.6) if q < 0 else face.dirt(-6, p, LANE, 0.5, 0.6)
        pitched(x0, -6, x1, 1, LANE + 5.4, wall=tint, rise=0.5)


# ---------- Church square ----------

def church():
    """White church with a tiled dome, a porch on two columns and a bell tower of its own."""
    x0, x1, z0, z1 = 0, 10, -26, -21
    y = UPPER
    plan.solid((x0, y, z0), (x1, y + 7, z1), STUCCO, WHITEWASH, 0.05, 1.0, skip=("-y",))
    front = Face(np.array((x0, y, z0)), np.array((x1, y + 7, z1)), "+z")
    # Gable that rises towards the middle in curves
    outline = [(x0, y + 7), (x1, y + 7), (x1 - 0.2, y + 7.6), (x1 - 2.2, y + 8.0), (x1 - 3.2, y + 9.2), (5, y + 9.7), (x0 + 3.2, y + 9.2), (x0 + 2.2, y + 8.0), (x0 + 0.2, y + 7.6)]
    middle = (5, y + 7)
    for a, b in zip(outline[1:], outline[2:]):
        mesh.extrude([middle, a, b], -21.6, -21, 2, STUCCO, WHITEWASH)
    for a in (0.35, 9.65):
        front.box(a - 0.35, y, a + 0.35, y + 7.1, -0.12, 0.1, STUCCO, LEMON, 0.02, 1.2)
    front.box(0, y + 6.8, 10, y + 7.05, -0.12, 0.12, STUCCO, LEMON, 0.02, 2)
    mesh.lathe((5, y + 7.9, -21.02), (0, 0, 1), [(0, 0.95), (0.06, 0.95), (0.06, 0.75), (0.02, 0.72)], STUCCO, LEMON, 24)
    mesh.lathe((5, y + 7.9, -20.99), (0, 0, 1), [(0, 0.72), (0.01, 0.72)], "window", (110, 130, 160), 24)
    for i in range(8):
        t = i * math.pi / 8
        mesh.beam((5 - math.cos(t) * 0.72, y + 7.9 - math.sin(t) * 0.72, -20.96), (5 + math.cos(t) * 0.72, y + 7.9 + math.sin(t) * 0.72, -20.96), 0.04, 0.03, STUCCO, WHITEWASH)
    # Portal and porch
    for i in range(8):
        a = 4.1 + i * 0.225
        front.box(a + 0.005, y + 0.02, a + 0.22, y + 2.9, 0.0, 0.05, WOOD, shade(WINE, random.uniform(0.9, 1.08)), 0)
    front.box(3.85, y, 4.08, y + 3.1, -0.02, 0.1, CONCRETE, STONE, 0.01)
    front.box(5.92, y, 6.15, y + 3.1, -0.02, 0.1, CONCRETE, STONE, 0.01)
    front.box(3.85, y + 2.9, 6.15, y + 3.15, -0.02, 0.1, CONCRETE, STONE, 0.01)
    for x in (2.6, 7.4):
        plan.hidden((x - 0.26, y, -19.6), (x + 0.26, y + 3.6, -19.08), "round")
        mesh.lathe((x, y, -19.34), (0, 1, 0), [(0, 0.3), (0.18, 0.3), (0.22, 0.24), (3.3, 0.2), (3.35, 0.27), (3.6, 0.3)], CONCRETE, STONE, 18)
    plan.solid((2.1, y + 3.6, -21), (7.9, y + 3.95, -18.9), STUCCO, WHITEWASH, 0.03)
    mesh.extrude([(2.0, y + 3.95), (8.0, y + 3.95), (5, y + 5.1)], -21, -18.85, 2, STUCCO, LEMON)
    for s in (-1, 1):
        points = [(5 + s * 3.2, y + 3.93, -18.7), (5, y + 5.2, -18.7), (5, y + 5.2, -21), (5 + s * 3.2, y + 3.93, -21)]
        up = np.array((0, 0.1, 0))
        mesh.add(ROOF, np.array(points) + up, [(s * 0.37, 0.93, 0)] * 4, [[0, 1, 2], [0, 2, 3]], (255, 250, 244))
        mesh.add(WOOD, points, [(-s * 0.37, -0.93, 0)] * 4, [[0, 1, 2], [0, 2, 3]], BEAM)
        for i, out in ((0, (0, 0, 1)), (2, (0, 0, -1)), (3, (s, 0, 0))):
            p, q = np.array(points[i]), np.array(points[(i + 1) % 4])
            mesh.add(ROOF, [p, q, q + up, p + up], [out] * 4, [[0, 1, 2], [0, 2, 3]], (190, 180, 170))
    for a in (1.6, 8.4):
        front.box(a - 0.4, y + 2.2, a + 0.4, y + 4.4, -0.02, 0.05, STUCCO, LEMON, 0)
        front.flat(a - 0.28, y + 2.32, a + 0.28, y + 4.28, 0.056, "window", (110, 130, 170))
    front.dirt(0, 10, y, 0.6, 0.5)
    # Drum and dome further back
    mesh.lathe((5, y + 7, -30), (0, 1, 0), [(0, 3.4), (2.6, 3.4), (2.6, 3.7), (2.9, 3.7)], STUCCO, WHITEWASH, 28)
    dome(5, -30, y + 9.9, 3.5, TILES, BLUE, 0.95)
    mesh.box((0.2, y, -36), (9.8, y + 7, -26), STUCCO, WHITEWASH, 0, 2.5, ("-y",))
    # Bell tower
    plan.solid((10.8, y, -25.6), (14, y + 9.5, -22.4), STUCCO, WHITEWASH, 0.04, 1.0, skip=("-y",))
    for face in around(np.array((10.8, y, -25.6)), np.array((14, y + 9.5, -22.4))):
        m = (face.start + face.end) / 2
        for h in (3.2, 6.4, 9.3):
            face.box(face.start - 0.06, y + h, face.end + 0.06, y + h + 0.2, -0.05, 0.12, STUCCO, LEMON, 0.02)
        face.box(m - 0.22, y + 4.1, m + 0.22, y + 5.4, -0.02, 0.02, METAL, (40, 38, 40), 0)
        face.dirt(face.start, face.end, y, 0.6, 0.5)
    for sx in (-1, 1):
        for sz in (-1, 1):
            mesh.box((12.4 + sx * 1.25 - 0.3, y + 9.5, -24 + sz * 1.25 - 0.3), (12.4 + sx * 1.25 + 0.3, y + 12, -24 + sz * 1.25 + 0.3), STUCCO, WHITEWASH, 0.03)
    mesh.box((10.7, y + 12, -25.7), (14.1, y + 12.4, -22.3), STUCCO, LEMON, 0.03)
    mesh.lathe((12.4, y + 12.4, -24), (0, 1, 0), [(0, 1.7), (0.5, 1.6), (2.6, 0.12), (3.4, 0.05)], ROOF, (255, 250, 244), 8)
    mesh.lathe((12.4, y + 11.5, -24), (0, -1, 0), [(0, 0.08), (0.1, 0.3), (0.55, 0.38), (0.8, 0.55), (0.84, 0.5)], METAL, (176, 140, 80), 18)
    clock = Face(np.array((10.8, y, -25.6)), np.array((14, y + 9.5, -22.4)), "+z")
    mesh.lathe(clock.point(12.4, y + 7.9, 0), (0, 0, 1), [(0, 0.8), (0.05, 0.8), (0.05, 0.72)], STUCCO, (244, 240, 226), 24)
    for turn, length in ((0.6, 0.6), (2.4, 0.42)):
        p = clock.point(12.4, y + 7.9, 0.07)
        mesh.beam(p, p + np.array((math.sin(turn) * length, math.cos(turn) * length, 0)), 0.06, 0.02, METAL, (40, 40, 42))


def fountain(x, z, y):
    """Round basin, a turned column with two bowls and spouts. Its collision follows the circles in small steps."""

    def round_box(radius, bottom, top, steps):
        for i in range(steps):
            t = math.pi / 2 * (i + 0.5) / steps
            a, b = radius * math.cos(t), radius * math.sin(t)
            plan.hidden((x - a, bottom, z - b), (x + a, top, z + b), "round")

    first = len(mesh.pieces)
    round_box(1.31, y, y + 0.75, 10)
    round_box(0.41, y + 0.75, y + 1.4, 5)
    round_box(0.5, y + 1.36, y + 1.52, 5)
    round_box(0.14, y + 1.52, y + 2.05, 2)
    up = (0, 1, 0)
    mesh.lathe((x, y, z), up, [(-0.02, 1.42), (0.055, 1.42), (0.075, 1.405), (0.08, 1.38)], CONCRETE, shade(STONE, 0.86), 72, False)
    # Foot, hollow, belly and rounded rim of the basin, then its inside
    basin = stones.moulded([(0.07, 1.36), (0.12, 1.35), (0.16, 1.27), (0.24, 1.215), (0.36, 1.205), (0.48, 1.225), (0.55, 1.27), (0.59, 1.31), (0.64, 1.335), (0.7, 1.33), (0.742, 1.29), (0.752, 1.22), (0.742, 1.15), (0.7, 1.11), (0.55, 1.09), (0.3, 1.02)], 3)
    mesh.lathe((x, y, z), up, basin, CONCRETE, STONE, 72, False)
    mesh.lathe((x, y, z), up, [(0.62, 1.1), (0.621, 0.02)], "water", (255, 255, 255), 72, False)
    column = stones.moulded([(0.3, 0.36), (0.6, 0.35), (0.66, 0.3), (0.7, 0.235), (0.78, 0.19), (0.9, 0.17), (1.02, 0.19), (1.12, 0.235), (1.18, 0.24), (1.24, 0.2), (1.29, 0.17), (1.34, 0.24), (1.39, 0.36), (1.44, 0.455), (1.49, 0.49), (1.52, 0.485), (1.527, 0.455), (1.5, 0.42), (1.46, 0.36)], 3)
    mesh.lathe((x, y, z), up, column, CONCRETE, STONE, 48, False)
    mesh.lathe((x, y, z), up, [(1.49, 0.435), (1.491, 0.02)], "water", (255, 255, 255), 48, False)
    top = stones.moulded([(1.44, 0.13), (1.52, 0.12), (1.58, 0.085), (1.68, 0.07), (1.76, 0.095), (1.8, 0.12), (1.83, 0.085), (1.87, 0.075), (1.92, 0.115), (1.98, 0.13), (2.04, 0.108), (2.09, 0.05), (2.11, 0.002)], 3)
    mesh.lathe((x, y, z), up, top, CONCRETE, shade(STONE, 1.03), 40, False)
    stones.weather(first, 0.5, y + 0.5)
    # Thin jets from the edge of the bowl into the basin
    for i in range(4):
        way = np.array((math.cos(i * math.pi / 2 + 0.6), 0, math.sin(i * math.pi / 2 + 0.6)))
        side, count = np.array((-way[2], 0, way[0])), 9
        line = [np.array((x, y + 1.13, z)) + way * (0.475 + 0.06 * t ** 0.6) + (0, 0.36 - 0.86 * t ** 1.4, 0) for t in np.linspace(0, 1, count)]
        for across, wide in ((side, 0.013), (np.cross(way, side), 0.011)):
            points = np.stack([np.array(line) - across * wide, np.array(line) + across * wide], 1).reshape(-1, 3)
            for face in (1, -1):
                normal = unit(np.cross(across, way) + (0, 0.2, 0)) * face
                mesh.add("pane", points, np.tile(normal, (2 * count, 1)), quads(np.arange(2 * count).reshape(count, 2)), (235, 245, 250), alpha=0.8)
    # Four bronze spouts below the upper bowl
    for i in range(4):
        way = np.array((math.cos(i * math.pi / 2 + 0.6), 0, math.sin(i * math.pi / 2 + 0.6)))
        root = np.array((x, y + 1.12, z)) + way * 0.21
        mesh.tube([root, root + way * 0.08 + (0, 0.015, 0), root + way * 0.13 - (0, 0.03, 0)], 0.022, METAL, (132, 104, 62), 14, 0.06)
        mesh.lathe(root + way * 0.01, way, [(0, 0.05), (0.012, 0.045), (0.02, 0.025)], METAL, (118, 92, 56), 20)


def square():
    """Fountain, plane trees and benches."""
    y = UPPER
    fountain(11.4, -14.4, y)
    for px, pz in ((-1.5, -15), (14.5, -19.5), (28.5, -14.5)):
        tree(px, pz, y, 7.4, 2.4, (156, 184, 100), 0.2, 1000, plan)
    for px, pz, yaw in ((-1.5, -13.4, 0), (4, -7.2, 0), (15.6, -14.4, 90), (-24, -11.6, 0), (22, -16.8, 0)):
        bench(plan, px, pz, yaw, float(plan.height(np.array(px), np.array(pz))))
    crate(1.4, -17.0, 1.2, y)
    crate(8.2, -12.0, 1.2, y, 0.95)
    crate(-15.6, -11.8 - 0.4, 1.2, y)
    crate(20, -12.0, 1.2, y, 0.95)
    # Low walls with plants on the lane
    for a, b, c, d in ((-18.6, -3.4, -16.4, -2.9), (4.2, -3.0, 6.6, -2.5), (20, -0.4, 22.2, 0.1)):
        plan.solid((a, LANE, b), (c, LANE + 1.05, d), STUCCO, WHITEWASH, 0.05, 0.8, skip=("-y",))
        for face in around(np.array((a, LANE, b)), np.array((c, LANE + 1.05, d))):
            face.dirt(face.start, face.end, LANE, 0.4, 0.7)
    crate(-29.4, -1.0, 1.2, LANE)
    crate(29.8, -4.9, 1.2, LANE)
    crate(-26.6, -4.9, 0.9, LANE)
    # Laundry over the lane and the upper street
    for x, z0, z1, h in ((-14.2, -6, 0.5, LANE + 4.6), (-9.4, -6, 0.5, LANE + 4.7), (12.4, -6, 1, LANE + 4.7), (18.8, -6, 1, LANE + 4.6), (-19, -18, -11, UPPER + 4.4)):
        mesh.tube([(x, h + 0.25, z0), (x, h, (z0 + z1) / 2), (x, h + 0.25, z1)], 0.009, METAL, (220, 220, 214), 4, 1.5)
        place = z0 + 0.8
        while place < z1 - 1.2:
            w, long = random.uniform(0.5, 1.0), random.uniform(0.6, 0.95)
            top = h + 0.25 * abs((place + w / 2 - (z0 + z1) / 2) / ((z1 - z0) / 2)) ** 1.4 - 0.02
            tint = [WHITEWASH, (178, 206, 226), (236, 176, 160), (246, 226, 160), (150, 178, 160)][int(random.integers(0, 5))]
            cloth([(x, top, place), (x, top, place + w), (x + random.uniform(-0.12, 0.12), top - long, place + w), (x + random.uniform(-0.12, 0.12), top - long, place)], tint, None, 0.02, 5, 4)
            place += w + random.uniform(0.12, 0.5)
    lamps()


def lamps():
    for low, high, side, places, y in (((-32, 0, -11), (32, 5, -6), "+z", (-30, -14.8, -7.4, 13.2, 21.8), LANE + 3.35), ((-32, 0, 1), (32, 5, 6), "+z", (-24, -5, 9.6, 17.2, 31), QUAY + 3.6), ((-32, 0, -26), (-14, 9, -18), "+z", (-30, -23), UPPER + 3.45)):
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        for a in places:
            face.tube([(a, y, 0.01), (a, y + 0.25, 0.3), (a, y + 0.1, 0.5)], 0.016, (48, 50, 52), sides=5)
            p = face.point(a, y + 0.1, 0.5)
            mesh.lathe(p, (0, -1, 0), [(0, 0.02), (0.06, 0.16), (0.09, 0.17)], METAL, (48, 50, 52), 8)
            mesh.lathe(p - (0, 0.09, 0), (0, -1, 0), [(0, 0.12), (0.22, 0.08)], "lamp", (255, 255, 255), 8)


def ends():
    """Ends of the terraces. The streets go on behind chains, nets and low walls."""
    # Everything stands right behind the invisible border, so that it alone stops everybody.
    for side in (1, -1):
        # The way from one end of a barrier to the other, so that its front looks into the village
        def across(p, q):
            x = -side * 32.19
            return ((x, q), (x, p)) if side > 0 else ((x, p), (x, q))
        if side > 0:
            low_end(*across(-18, -15.0), UPPER, 51)
            chains(*across(-15.0, -11), UPPER)
            net_fence(*across(-6, 1), LANE)
            chains(*across(6, 13.2), QUAY)
            edges.rails(*across(13.2, 16.9), 1.05, QUAY, (92, 100, 104), (0.5, 0.96), radius=0.026, post=1.3, material=METAL)
        else:
            chains(*across(-17.5, -11.4), UPPER)
            low_end(*across(-11.4, -6.3), UPPER, 52)
            edges.picket_fence(*across(-5.9, 1), 1.1, LANE, tint=(200, 206, 210), missing=0.12, broken=0.16, paint=(120, 160, 176))
            net_fence(*across(6, 12.2), QUAY)
            edges.rails(*across(12.2, 16.9), 1.05, QUAY, (92, 100, 104), (0.5, 0.96), broken=(2,), radius=0.026, post=1.2, material=METAL)
        mesh.group = "far"
        # On the water a rope with floats, from the quay to the mole
        x = -side * 32.14
        for z in (17.2, 24.4):
            mesh.rod((x, SEABED, z), (x, 1.0, z), 0.11, WOOD, shade(BEAM, 0.6), 9)
        edges.strand([(x + 0.03 * math.sin(z * 2), SEA + 0.05 if 17.9 < z < 23.8 else SEA + 0.6, z) for z in np.linspace(17.2, 24.4, 15)], 0.016, "cloth", (206, 190, 156))
        for i, z in enumerate(np.linspace(18.2, 23.5, 7)):
            mesh.lathe((x, SEA - 0.1, z), (0.1, 1, 0.05), [(0, 0.05), (0.06, 0.12), (0.16, 0.13), (0.23, 0.07), (0.25, 0.02)], METAL, ((222, 108, 66), (236, 230, 214))[i % 2], 9, False)
        mesh.group = "map"
    # North: an alley with steps goes up between bakery and church, a wall closes the corner behind the bell tower.
    edges.ragged_wall((-5, -26.22), (0, -26.22), ((0, 1.9), (0.12, 1.5), (0.2, 0.95), (0.8, 0.85), (0.9, 1.2), (1, 1.4)), 0.4, STUCCO, WHITEWASH, (236, 214, 190), UPPER, seed=53, inside=RUBBLE)
    plan.solid((10, UPPER, -26), (16.5, UPPER + 3.2, -25.6), STUCCO, WHITEWASH, 0.03, skip=("-y",))
    plan.solid((-14, UPPER, -26), (-13, UPPER + 5, -17.8), STUCCO, SKY, 0.02, skip=("-y",))
    plan.solid((-13, UPPER, -26), (-5, UPPER + 3.55, -25.4), STUCCO, LEMON, 0.02, skip=("-y",))


def low_end(a, b, y, seed):
    """Low wall of field stones with plants on it."""
    edges.ragged_wall(a, b, ((0, 1.25), (0.1, 1.05), (0.5, 0.95), (0.62, 0.72), (0.8, 1.0), (1, 1.2)), 0.34, STUCCO, WHITEWASH, (240, 226, 206), y, seed=seed, rough=0.05, inside=RUBBLE)
    mesh.group = "far"
    for share in (0.2, 0.34, 0.88):
        place = edges.between((a[0], y + 0.9, a[1]), (b[0], y + 0.9, b[1]), share)
        mesh.lathe(place, (0, 1, 0), [(0, 0.08), (0.2, 0.13), (0.22, 0.15), (0.25, 0.14)], ROOF, (240, 214, 200), 9)
        for _ in range(3):
            tuft(place + (random.uniform(-0.04, 0.04), 0.22, random.uniform(-0.04, 0.04)), 0.34, (112, 148, 78), random)
    mesh.group = "map"


def chains(a, b, y):
    """Iron bollards with chains between them, and a sign that nobody may pass."""
    count = max(2, round(abs(b[1] - a[1]) / 1.7))
    places = [edges.between((a[0], y, a[1]), (b[0], y, b[1]), (i + 0.12) / (count - 0.76)) for i in range(count)]
    for place in places:
        mesh.lathe(place - (0, 0.02, 0), (random.uniform(-0.03, 0.03), 1, 0), [(0, 0.13), (0.06, 0.13), (0.09, 0.085), (0.78, 0.07), (0.8, 0.1), (0.9, 0.1), (0.96, 0.04)], METAL, (74, 78, 80), 10)
    for p, q in zip(places, places[1:]):
        edges.chain(p + (0, 0.78, 0), q + (0, 0.78, 0), 0.24, 0.05)
    p, q = places[len(places) // 2 - 1], places[len(places) // 2]
    middle, right = (p + q) / 2 + (0, 0.2, 0), np.array((0, 0, 1 if b[1] > a[1] else -1))
    out = np.cross(right, (0, 1, 0))
    u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["decals"], "no_entry")
    mesh.sheet(middle - right * 0.2 + out * 0.05, right, (0, 1, 0), 0.4, 0.4, "decals", uv=(u0, v0, u1, v1))


def net_fence(a, b, y):
    """Net that dries on poles, with floats on its upper rope and old crates behind it."""
    count = max(2, round(abs(b[1] - a[1]) / 2.3))
    posts = [edges.between((a[0], y, a[1]), (b[0], y, b[1]), (i + 0.05) / (count + 0.1)) for i in range(count + 1)]
    for place in posts:
        mesh.rod(place - (0, 0.05, 0), place + (random.uniform(-0.04, 0.04), 1.55, random.uniform(-0.06, 0.06)), 0.05, WOOD, shade(BEAM, random.uniform(0.6, 0.85)), 7)
    way = edges.unit(np.array((b[0] - a[0], 0, b[1] - a[1])))
    for p, q in zip(posts, posts[1:]):
        wide, parts = np.linalg.norm(q - p), 2
        for k in range(parts):
            edges.card(p + way * wide * k / parts + (0, 0.12 + 0.05 * k, 0), way, (0, 1, 0), wide / parts, 1.2, "net", (158, 186, 172))
        edges.hanging([p + (0, 1.38, 0), q + (0, 1.38, 0)], 0.1, 0.014, (214, 196, 160))
        for t in (0.2, 0.4, 0.6, 0.8):
            place = p + (q - p) * t + (0, 1.38 - 0.4 * t * (1 - t), 0)
            mesh.lathe(place - way * 0.07, way, [(0, 0.02), (0.03, 0.055), (0.11, 0.055), (0.14, 0.02)], METAL, (222, 128, 70), 7)


def neighbours():
    """The streets behind both ends of the village, the beach, and the alley that goes up beside the church."""
    levels = ((-26, -6, UPPER), (-6, 6, LANE))
    for side in (-1, 1):
        def span(p, q):
            return tuple(sorted((side * p, side * q)))
        for z0, z1, y in levels:
            a, b = span(32, 74)
            mesh.box((a, -3, z0), (b, y - 0.03, z1), RUBBLE, shade(STONE, 0.86), 0, 3, ("-y",))
        a, b = span(32, 47)
        mesh.box((a, -3, 6), (b, QUAY - 0.03, 17), RUBBLE, shade(STONE, 0.9), 0, 3, ("-y",))
        edges.patch(a, 6, b, 17, QUAY - 0.012, SETTS, shade(STONE, 0.95), 3)
        mesh.box((a, -0.3, 16.55), (b, 0.012, 17.05), CONCRETE, (240, 234, 220), 0, 3, ("-y",))
        a, b = span(32, 74)
        edges.patch(a, -18.6, b, -10.6, UPPER - 0.012, SETTS, shade(STONE, 0.95), 3)
        edges.patch(a, -6.3, b, 1.4, LANE - 0.012, SETTS, shade(STONE, 0.92), 3)
    rows = [(-43, -27, 10.4, 8.6, UPPER, 5.6, SKY), (-55.5, -26, 11.6, 9.2, UPPER, 6.4, CREAM), (-42.4, -11.2, 9.9, 5.0, LANE, 6.6, LEMON), (-54, -12.4, 10.8, 6.4, LANE, 7.4, ROSE), (-43.2, 1.3, 10.7, 4.7, QUAY, 7.0, CORAL),
            (-55, 0.4, 11, 5.8, QUAY, 7.8, WHITEWASH), (-70, -17.6, 11, 8, UPPER, 6, OCHRE), (-67, -6, 10, 8, LANE, 6, ROSE),
            (32.6, -26.8, 10.6, 9.2, UPPER, 5.8, CREAM), (43.9, -25.8, 11, 9.4, UPPER, 6.6, ROSE), (32.6, -11.1, 9.4, 4.8, LANE, 6.8, SKY), (43.4, -12.2, 10.8, 6.4, LANE, 7.6, OCHRE), (32.6, 1.3, 10.2, 4.6, QUAY, 7.2, LEMON),
            (43.6, 0.3, 10.6, 5.9, QUAY, 7.8, CORAL), (59, -17, 11, 9, UPPER, 6, WHITEWASH), (57, -6, 10, 8.4, LANE, 6, SKY)]
    for x, z, w, d, y, h, tint in rows:
        gabled(x, z, x + w, z + d, y - 0.1, y + h, y + h + min(w, d) * 0.24, STUCCO, tint, along="x" if w > d else "z", shutters=(SEA_GREEN, OLIVE, BLUE, WINE)[int(abs(x * 3 + z)) % 4])
        # The fronts that one sees from the village get doors, stains and holes.
        for name in ("+z", "-z"):
            face = Face(np.array((x, y, z)), np.array((x + w, y + h, z + d)), name)
            if x < -56 or x > 56 or (name == "-z" and (z < -20 or z > 0 and y == QUAY)):
                continue
            front_door(face, x + w * random.uniform(0.3, 0.7), LANE if name == "-z" and y == QUAY else y, tint=(BLUE, WINE, SEA_GREEN, OLIVE)[int(random.integers(0, 4))])
            face.dirt(face.start, face.end, y, 0.6, 0.6)
            for _ in range(3):
                wide = random.uniform(0.8, 1.7)
                face.decal(str(random.choice(["loss_1", "loss_2", "loss_3"])), random.uniform(x + 1, x + w - 1), y + random.uniform(0.8, h - 1), wide, wide * 0.8, (226, 190, 158), 1, 0.008, random.random() < 0.5, "wear")
                face.decal(str(random.choice(["streak_1", "streak_2"])), random.uniform(x + 1, x + w - 1), y + h - 1.0, 0.8, 1.9, (226, 220, 206), 0.7, 0.006, False, "wear")
    # Things that stand in the way right behind the barriers
    for x, z, size, y in ((-33.4, -4.6, 1.2, LANE), (-33.2, -3.4, 0.9, LANE), (33.2, 7.2, 1.2, QUAY)):
        kit.wooden_crate(np.array((x - size / 2, y, z - size / 2)), np.array((x + size / 2, y + size, z + size / 2)), (255, 236, 208), braces=False)
    for x, z, y, tint in ((-33.0, -1.2, LANE, (92, 138, 186)), (-33.7, -0.7, LANE, (150, 84, 60)), (33.3, -4.8, LANE, (150, 84, 60)), (34, 8.4, QUAY, (92, 138, 186)), (-33.4, 7.0, QUAY, (112, 168, 150))):
        mesh.lathe((x, y, z), (0, 1, 0), [(0, 0.28), (0.28, 0.3), (0.3, 0.315), (0.34, 0.3), (0.58, 0.3), (0.6, 0.315), (0.64, 0.3), (0.88, 0.29), (0.88, 0.26), (0.85, 0.25)], METAL, tint, 12)
    edges.cart(-35.2, -14.6, 70, UPPER)
    edges.cart(36.2, -1.6, 190, LANE)
    for x, z, tint, width in ((-38, 14.0, BLUE, 1.6), (-52, 20.5, WINE, 1.7), (39.5, 13.6, SEA_GREEN, 1.6), (53, 19.5, (236, 150, 92), 1.8)):
        boat(x, z, -0.02 if abs(x) < 47 else -0.25, 4.6, width, 0.85, tint, along="x" if x < 0 else "z", dry=True, touched=False)
    # The bottom of the harbour rises to the beach, and the water goes on there.
    for side in (-1, 1):
        rows = [(z, -0.3 - 0.02 * (i % 2)) for i, z in enumerate((16.4, 18.5, 20.5, 22, 23.5, 25, 27.1))]
        for (z0, y0), (z1, y1) in zip(rows, rows[1:]):
            points = [(side * 31.9, SEABED - 0.02, z0), (side * 33.4, y0, z0), (side * 33.4, y1, z1), (side * 31.9, SEABED - 0.02, z1)]
            mesh.add(SAND, points, [(-side * 0.5, 0.86, 0)] * 4, [[0, 1, 2], [0, 2, 3]], (222, 214, 184))
        a, b = sorted((side * 32, side * 74))
        water(a, 17.05, b, 26, SEA, 90)
    # Alley beside the church: steps, a lamp, laundry and houses at its end
    edges.patch(-5, -29.2, 0.2, -26, UPPER - 0.012, SETTS, shade(STONE, 0.95), 3)
    for i in range(9):
        mesh.box((-5, UPPER - 0.2, -26.6 - (i + 1) * 0.28), (0.2, UPPER + 0.2 * (i + 1), -26.6 - i * 0.28), CONCRETE, shade(STONE, random.uniform(0.85, 1.0)), 0, 3, ("-y", "-z"))
    edges.patch(-7, -46, 0.4, -29.0, 5.01, SETTS, shade(STONE, 0.95), 3)
    gabled(-15.2, -40, -5.2, -29.6, 3.2, 10.4, 12.6, STUCCO, ROSE, along="z", shutters=SEA_GREEN)
    gabled(-6.5, -47, 3, -40.4, 5, 10.6, 12.6, STUCCO, OCHRE, along="x", shutters=BLUE)
    front_door(Face(np.array((-6.5, 5, -47)), np.array((3, 10.6, -40.4)), "+z"), -2.4, 5, tint=SEA_GREEN)
    for z, h in ((-30.5, 8.0), (-35, 8.6)):
        edges.hanging(((-5.2, h, z), (0.2, h - 0.2, z)), 0.2, 0.012, (220, 220, 214))
        for k in range(4):
            x = -4.6 + k * 1.15
            tint = (WHITEWASH, (178, 206, 226), (236, 176, 160), (246, 226, 160))[k]
            mesh.add("cloth", [(x, h - 0.2, z), (x + 0.8, h - 0.22, z), (x + 0.78, h - 1.0, z + 0.05), (x + 0.02, h - 1.05, z - 0.04)], [(0, 0.1, 1)] * 4, [[0, 1, 2], [0, 2, 3]], tint)
    # Poles with lines above the houses
    tops = [edges.pole(x, z, 6.5, y, (0,)) for x, z, y in ((-48, -10.0, UPPER), (47.5, -15.8, UPPER), (57.5, -9.6, UPPER))]
    for p, q in zip(tops[1], tops[2]):
        edges.hanging((p, q), 0.5, 0.012, (52, 50, 48), METAL)


def surroundings():
    """The open sea in the south, more houses on the slope in the north, a lighthouse and sails."""
    mesh.group = "far"
    water(-700, 26, 700, 900, SEA, 90)
    mesh.sheet((-700, -6, 900), (1, 0, 0), (0, 0, -1), 1400, 960, "far", (52, 104, 116), 200)
    meadow, scrub, bare, wood = (150, 152, 96), (104, 116, 66), (176, 162, 126), (74, 92, 56)

    def height(x, z, r):
        # A bay: the coast runs from west to east, hills rise in the north and embrace the village.
        inland = np.clip((22 - z + 0.16 * np.abs(x) - 0.0009 * x * x) / 46, -1, 1)
        rise = np.clip((r - 70) / 190, 0, 1) ** 1.25
        ridge = 54 + 34 * fractal(x, z, 120, 71, 5) + 26 * np.abs(fractal(x, z, 60, 72, 4))
        return np.where(inland > 0, UPPER - 3.4 + 5 * np.clip(inland, 0, 1) * np.clip((r - 40) / 30, 0, 1) + rise * ridge * np.clip(inland * 1.6, 0, 1) + 1.2 * fractal(x, z, 14, 73, 3) * np.clip((r - 45) / 20, 0, 1), np.maximum(UPPER - 3.4 + inland * 24, -5.0))

    def color(x, z, y, slope):
        base = mix(meadow, scrub, 0.5 + 0.9 * fractal(x, z, 38, 74, 4))
        base = mix(base, wood, np.clip(1.6 * fractal(x, z, 52, 75, 4) + 0.1, 0, 0.9))
        base = mix(base, bare, np.clip(slope * 3.2 - 0.25, 0, 0.85) + 0.5 * np.clip(fractal(x, z, 17, 76, 4) - 0.25, 0, 1))
        # Terraces with olives and vines, bare stubble, woods higher up
        olive = ((150, 146, 96), (112, 122, 70), (176, 158, 104), (132, 116, 78), (96, 112, 62), (166, 150, 110))
        base = np.where((np.clip((14 - z) / 10, 0, 1) > 0)[..., None], countryside(base, x, z, 100, 410, -0.06, olive, 34.0, 0.75), base)
        base = mix(base, bare, np.clip(1.4 - np.abs(y - SEA) * 0.7, 0, 1))
        base = mix(base, (198, 182, 146), np.clip((z - 4) / 3, 0, 1) * np.clip((88 - np.hypot(x, z)) / 20, 0, 1))
        base = mix(base, (58, 112, 122), np.clip((-0.9 - y) / 1.6, 0, 1))
        return base * (1 + 0.1 * fractal(x, z, 6, 77, 3))[..., None]

    landscape((32.5, 27), 460, height, color, 190, 48, 1.6)
    edges.turf(86, SAND, (0.5213, 0.3621, 0.1927))
    neighbours()
    slope_trees = []
    for _ in range(4000):
        if len(slope_trees) >= 200:
            break
        turn, far = random.uniform(math.pi, 2 * math.pi), random.uniform(75, 215)
        x, z = np.array([math.cos(turn) * far]), np.array([math.sin(turn) * far])
        if fractal(x, z, 52, 75, 4)[0] > -0.05 or random.random() < 0.12:
            slope_trees.append((x[0], height(x, z, np.array([far]))[0], z[0], random.uniform(4.5, 8.5)))
    edges.thin_far_trees(slope_trees, [(92, 110, 62), (112, 124, 74), (78, 96, 58)], random, 0.25)
    tints = [CREAM, ROSE, CORAL, OCHRE, SKY, LEMON, WHITEWASH]
    spots = []
    for row, (z, y, n) in enumerate(((-40, 5, 9), (-53, 9.5, 8), (-66, 14.5, 7), (-79, 20, 5))):
        mesh.box((-70 + row * 6, -2, z - 14), (70 - row * 6, y, z + 11), RUBBLE, shade(STONE, 0.9), 0, 6, ("-y",))
        for i in range(n):
            x = -52 + row * 4 + i * (104 - row * 8) / n + random.uniform(-1.5, 1.5)
            if row == 0 and -25 < x < 14:
                continue
            spots.append((x, z, random.uniform(7, 10), random.uniform(6.5, 8.5), y))
    for i, (x, z, w, d, y) in enumerate(spots):
        h = random.uniform(5, 7.6)
        gabled(x, z, x + w, z + d, y - 1.5, y + h, y + h + 1.7, STUCCO, tints[int(random.integers(0, 7))], along="x" if w > d else "z", shutters=(SEA_GREEN, OLIVE, BLUE, WINE)[i % 4])
    for i in range(16):
        x, z = random.uniform(-64, 64), random.choice([-46, -59, -72])
        y = {-46: 5, -59: 9.5, -72: 14.5}[int(z)]
        mesh.lathe((x, y, z), (0, 1, 0), [(0, 0.2), (1.0, 0.2), (1.0, 0.75), (3.5, 0.95), (7.5, 0.45), (9.2, 0.03)], "base:grass", (110, 128, 88), 7)
    # Lighthouse at the end of a mole in the east
    mesh.box((60, -4, 28), (92, 1.6, 34), RUBBLE, shade(STONE, 0.85), 0.2, 4)
    mesh.lathe((86, 1.6, 31), (0, 1, 0), [(0, 2.5), (1, 2.5), (1, 2.1), (14, 1.5), (14, 2.1), (14.5, 2.1), (14.5, 1.1), (16.6, 1.1), (16.6, 1.4), (17.8, 0.1)], STUCCO, WHITEWASH, 22)
    for h, r in ((4.4, 1.96), (9.2, 1.74)):
        mesh.lathe((86, 1.6 + h, 31), (0, 1, 0), [(0, r + 0.02), (2.2, r - 0.08)], STUCCO, WINE, 22, False)
    for x, z, s, tint in ((-90, 170, 1.0, WHITEWASH), (40, 240, 1.2, (236, 176, 150)), (150, 200, 1.1, WHITEWASH), (-30, 330, 1.3, WHITEWASH)):
        mesh.lathe((x - 4 * s, SEA + 0.5, z), (1, 0, 0), [(0, 0.1), (1.5 * s, 0.9 * s), (6 * s, 1.0 * s), (8 * s, 0.1)], WOOD, BLUE, 10)
        mesh.add("cloth", [(x, 1.5, z), (x + 3.4 * s, 1.5, z), (x, 11 * s, z)], [(0, 0, -1)] * 3, [[0, 1, 2]], tint)
        mesh.add("cloth", [(x - 0.4, 1.8, z), (x - 3 * s, 1.8, z), (x - 0.4, 9 * s, z)], [(0, 0, -1)] * 3, [[0, 1, 2]], tint)
    mesh.group = "map"


def marks():
    for (x, z), y, letter in ((A, UPPER, "a"), (B, QUAY, "b")):
        plan.zone(f"site_{letter}", (x, y + 1, z), (8, 2.2, 8))
        kit.frame_lines(x - 4, z - 4, x + 4, z + 4, 0.14, (92, 138, 186), y)
        ground(letter, x, z, 1.9, 1.9, 0, y, (92, 138, 186), 0.95, "markings")
    boards = (((-32, 0, 1), (-22, 7, 6), "+z", -23.6, QUAY + 2.0, "b"), ((-19.5, 0, -11), (-8.5, 9, -6), "+z", -18.7, LANE + 2.1, "a"), ((4, 0, 1), (11, 7, 6), "+z", 4.7, QUAY + 2.0, "a"), ((12, 0, -11), (23, 9, -6), "+z", 12.8, LANE + 2.1, "a"),
              ((23, 0, 1), (32, 7, 6), "+z", 23.8, QUAY + 2.0, "a"), ((-8.5, 0, -11), (0, 9, -6), "+z", -7.6, LANE + 2.1, "b"), ((16.5, 0, -26), (32, 9, -17.5), "+z", 17.6, UPPER + 1.9, "a"))
    for low, high, side, along, y, letter in boards:
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        face.box(along - 0.42, y - 0.42, along + 0.42, y + 0.42, -0.02, 0.09, TILES, WHITEWASH, 0.01)
        face.mark(letter, along, y, 0.66, 0.66, (62, 108, 160), 0.98, 0.095)
    plan.zone("buy_attack", (26.6, 1.5, 11.5), (10.8, 3, 10.8))
    # Chickens live on the church square and at the western end of the quay.
    plan.zone("chickens", (21.4, UPPER + 0.6, -14.2), (18.8, 1.6, 5.6))
    plan.zone("chickens", (-23.9, QUAY + 0.6, 11.6), (11.4, 1.6, 8.8))  # not where the cars stand
    plan.zone("buy_defend", (-25.5, UPPER + 1.5, -14.5), (13, 3, 7))
    for i in range(4):
        for k in range(6):
            plan.spawn(24.6 + i * 1.9, 7.2 + k * 1.72, 90, "attack")
    for i in range(6):
        for k in range(4):
            plan.spawn(-30.6 + i * 2.0, -17.1 + k * 1.55, 270, "defend")


def decoration():
    d = plan.decor
    groups = [
        (QUAY, ("crate_small", "barrel", "bucket", "pallet"), [(-30.6, 7), (-26.8, 7), (-23, 7), (-16, 7), (-12.6, 7), (-9, 7), (-6.8, 7), (-2, 7), (4.4, 7), (8, 7), (11.6, 7), (15, 7), (17.6, 7), (23, 7)]),
        (QUAY, ("cable_drum", "barrel", "canister", "crate_small"), [(-30.6, 13), (-30.4, 15.8), (-20, 15.6), (-18.4, 9.6), (-18.2, 13.6), (-5.8, 9.6), (-5.6, 14.4), (0.4, 11.2), (1, 15.8), (5.2, 12.6), (15.8, 9.8), (15.8, 15.8), (20.6, 15.8), (20.4, 10.4)]),
        (QUAY, ("toolbox", "canister", "bucket", "stool", "oil_can"), [(6.8, 11.2), (6.7, 14.8), (8, 14.8), (13.8, 14.8), (14.3, 13.2), (14.2, 10.1), (11, 10.1)]),
        (QUAY, ("carton", "bucket", "crate_small"), [(-16.4, 12), (-7.6, 12), (-12, 9.6), (-12, 14.6), (-13.4, 13.8), (-10.6, 10.2)]),
        (LANE, ("plant", "plant_tall", "stool", "bucket"), [(-31, 0.5), (-25, 0.5), (-22.6, 0.4), (-18.8, 5), (-20.8, 5.2), (-17.4, -5.6), (-13, -5.6), (-8.8, -5.6), (-6.4, 0.5), (-1.4, 0.5), (0.4, 5), (2.6, 5), (4.6, 0.5), (10.4, 0.5), (12, 0.4), (18.4, 0.5), (19.4, 5), (21.6, 5), (24, 0.4), (30.8, 0.4), (1, -5.6), (5, -5.6), (12, -5.6), (18.4, -5.6), (22.8, -5.6), (28, -5.6), (-31, -5.4), (-23.2, -5.6)]),
        (LANE, ("chair", "stool", "bottle", "table_small"), [(-16.2, 1.6), (-12.6, 1.3), (-16.4, 5.4), (-14.4, 5.2), (-10.8, 5.3), (-13.2, 5.2), (-10.4, 1.4), (-8.7, 5.3)]),
        (LANE + 0.74, ("bottle", "mug", "plant"), [(-15.8, 4.8), (-15.3, 4.7), (-12.2, 4.9), (-11.7, 5)]),
        (UPPER, ("plant", "plant_tall", "chair", "table_small", "bucket"), [(-31, -11.6), (-23.4, -11.6), (-18, -11.6), (-14, -11.7), (-5.7, -11.6), (-2.8, -11.6), (-1, -11.7), (-0.4, -9), (0.6, -6.9), (7.2, -6.9), (11.3, -8), (11.3, -10.4), (12.6, -11.7), (18.4, -11.7), (22.4, -11.7), (23.6, -7), (28, -6.9), (31, -8), (31, -16.8), (25, -16.8), (18.2, -16.8), (-15.6, -17.4), (-24, -17.4), (-30, -17.4)]),
        (UPPER, ("plant_tall", "bucket", "carton_stack", "pallet"), [(-4.4, -18), (-4.4, -22), (-4.2, -24.8), (-0.6, -24.6), (-0.5, -21.6), (14.6, -21.8), (15.4, -24.8), (15.8, -21), (1, -20.4), (9.2, -20.4), (3.6, -20.4), (6.4, -20.4)]),
        (UPPER, ("carton_stack", "bucket", "crate_small", "stool"), [(-12.3, -18.3), (-12.3, -20.6), (-12.3, -22.6), (-9, -24.6), (-7, -24.8), (-5.7, -21.8), (-5.8, -18.4)]),
    ]
    for y, kinds, places in groups:
        for x, z in places:
            d(x, y, z, int(random.integers(0, 4)) * 90, *kinds)


def weather():
    """Salt and rain: washed out plaster, moss in the joints, wet places at the harbour."""
    time = Weather(plan.boxes, plan.size)
    core = {STUCCO: (226, 208, 178), RUBBLE: (244, 236, 220)}
    # Field stones have no paint that could come off.
    time.edges(lambda kind: core[kind], (STUCCO,), 0.75)
    time.dirt((255, 255, 255), 0.75, 0.9, 0.5, wall=0.45)
    time.weeds(0.3, (134, 152, 84), 0.22)
    time.scatter("joints", 46, (0.8, 1.7), alpha=0.95)
    time.scatter("repair", 7, (1.2, 2.0), (142, 138, 130), 0.95)
    time.scatter("litter", 16, (1.0, 1.8), alpha=0.95, where=lambda x, z, y: y > 1)
    time.scatter("damp", 16, (1.4, 3.2), alpha=0.9, where=lambda x, z, y: abs(y) < 0.1)
    time.scatter("crackle", 8, (1.2, 2.2), alpha=0.5)
    # Plaster that has come off, long traces below the roofs, posters, meters
    quay_wall = Face(np.array((-32, 0, 1)), np.array((32, 8, 6)), "+z")
    houses = [(low, high) for low, high, kind in plan.boxes if kind == STUCCO and high[1] - low[1] > 4.5 and min(high[0] - low[0], high[2] - low[2]) > 3]
    for low, high in houses:
        for face in around(low, high):
            length = face.end - face.start
            if abs(face.plane) > (31 if face.axis == 0 else 25):
                continue
            for _ in range(max(1, round(length / 4.5))):
                a, y = random.uniform(face.start + 0.8, face.end - 0.8), random.uniform(low[1] + 0.7, high[1] - 1.0)
                wide = random.uniform(0.7, 1.5)
                face.decal(str(random.choice(["loss_1", "loss_2", "loss_3"])), a, y, wide, wide * random.uniform(0.7, 1), (226, 190, 158), 1, 0.0035, random.random() < 0.5, "wear")
            for _ in range(round(length / 1.6)):
                face.decal(str(random.choice(["streak_1", "streak_2"])), random.uniform(face.start + 0.4, face.end - 0.4), high[1] - 1.15, random.uniform(0.3, 0.9), random.uniform(1.3, 2.2), (226, 220, 206), random.uniform(0.25, 0.65), 0.004, random.random() < 0.5, "wear")
            for _ in range(round(length / 5)):
                face.decal("blotch", random.uniform(face.start + 1, face.end - 1), random.uniform(low[1] + 1, high[1] - 1), random.uniform(1, 2.2), random.uniform(0.8, 1.6), (240, 232, 214), 0.4, 0.003, False, "wear")
    for face, a, y, name in ((Face(np.array((-19.5, 0, -11)), np.array((-8.5, 9, -6)), "+z"), -12.9, LANE + 1.55, "poster_1"), (Face(np.array((-8.5, 0, -11)), np.array((0, 9, -6)), "+z"), -1.0, LANE + 1.45, "poster_3"),
                             (Face(np.array((12, 0, -11)), np.array((23, 9, -6)), "+z"), 17.0, LANE + 1.5, "poster_2"), (quay_wall, -7.4, QUAY + 0.95, "poster_2"), (quay_wall, 11.6, QUAY + 0.95, "poster_1"), (quay_wall, 27.4, QUAY + 0.95, "poster_3")):
        for shift in (0, 0.52) if name == "poster_1" else (0,):
            face.decal(name, a + shift, y, 0.48, 0.9, alpha=0.95, out=0.009, sheet="wear")
    for low, high, side, a, y in (((-22, 0, -11), (-19.5, 9, -6), "+z", 0, 0), ((-19.5, 0, -11), (-8.5, 9, -6), "+z", -9.2, LANE + 1.6), ((12, 0, -11), (23, 9, -6), "+z", 22.3, LANE + 1.6), ((4, 0, 1), (11, 8, 6), "-z", 10.2, LANE + 1.6), ((-8, 0, 1), (-1, 8, 6), "-z", -7.2, LANE + 1.6)):
        if y == 0:
            continue
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        face.box(a - 0.17, y - 0.2, a + 0.17, y + 0.2, -0.01, 0.1, METAL, (196, 196, 188), 0.012)
        face.decal("meter", a, y, 0.34, 0.4, out=0.102, sheet="wear")
        face.tube([(a, y + 0.2, 0.03), (a, y + 2.2, 0.03)], 0.012, (58, 56, 54), sides=5)
    # Gutters with pipes that lead down
    for x0, x1, base, high, faces in ((-32, -22, LANE, 5.6, "+-"), (-8, -1, LANE, 6.4, "+-"), (4, 11, LANE, 5.8, "+-"), (11, 18, LANE, 6.8, "+-"), (23, 32, LANE, 5.6, "+-")):
        for side in faces:
            face = Face(np.array((x0, 0, 1)), np.array((x1, base + high, 6)), side + "z")
            top = base + high - 0.08
            face.tube([(x0 - 0.2, top, 0.3), (x1 + 0.2, top - 0.05, 0.3)], 0.055, (150, 118, 92), sides=7)
            a = x0 + 0.22
            foot = QUAY if side == "+" else LANE
            face.tube([(a, top - 0.03, 0.28), (a, top - 0.4, 0.07), (a, foot + 0.25, 0.07)], 0.04, (150, 118, 92), sides=7, clamps=1.9)
    # Cables between the houses
    for points in (((-10, 7.2, -5.9), (-6, 7.0, 1.0)), ((2, 8.4, -6), (6, 6.6, 1.0)), ((20, 8.2, -5.9), (17.6, 7.6, 1.0)), ((-24, 7.6, -6), (-25, 6.6, 1.0)), ((-14, 7.2, -17.9), (-16, 8.4, -11.0)), ((16.6, 8.0, -18), (15, 8.4, -11.0))):
        a, b = (np.array(p) for p in points)
        for shift in (0, 0.09):
            edges.hanging((a, b), 0.35 + shift, 0.01, (48, 46, 46), METAL, 7)
    damage(time)


def damage(time):
    """Salt, frost and old shots: cracks, holes, fallen plaster, rust below all iron, nets and ropes that nobody has put away."""
    harm = edges.Damage(time)
    walls = [(low, high) for low, high, kind in plan.boxes if kind == STUCCO and high[1] - low[1] > 1.2 and max(high[0] - low[0], high[2] - low[2]) > 1.0]
    stone = lambda face: abs(face.plane) < (31.5 if face.axis == 0 else 25.3)
    faces = [face for low, high in walls for face in around(low, high) if stone(face)]
    # Windows and doors are in the way in the middle of the fronts, so the damage sits low, high and at the corners.
    harm.walls(faces, ("split_1", "split_2"), 0.13, (0.35, 0.55), 3.4, (1.1, 5.0), (255, 250, 240))
    harm.walls(faces, ("bullet", "chip"), 0.3, (0.13, 0.24), 1.0, (0.6, 2.6), (244, 234, 218))
    harm.walls(faces, "burst", 0.07, (0.9, 1.4), 0.5, (0.8, 2.4), (244, 234, 218))
    harm.walls(faces, "flakes", 0.13, (0.9, 1.7), 0.9, (0.7, 4.5), (238, 226, 206))
    harm.walls(faces, "wet_run", 0.1, (0.4, 0.8), (1.0, 1.8), (1.6, 5.0), alpha=(0.5, 0.9))
    harm.rubble([(236, 220, 194), (206, 128, 96), (214, 204, 186)], 0.22, (3, 8), 0.085, STUCCO, (STUCCO,), True)
    # Rust below balconies, rings and gutters
    front = Face(np.array((-32, 0, 0)), np.array((32, LANE, 6)), "+z")
    for a, y in ((-27, LANE + 2.8), (7.5, LANE + 2.9), (14.5, LANE + 2.9), (27.5, LANE + 2.8)):
        for shift in (-0.7, 0.7):
            front.decal("rust_run", a + shift, y - 0.75, 0.3, 1.1, alpha=0.85, out=0.009, sheet="scars")
    edge = Face(np.array((-32, SEABED, 16)), np.array((32, 0, 17)), "+z")
    for x in (-22, -16, -13.2, -9.5, 3.5, 5.4, 16.5, 20.2, 21.5):
        edge.decal("rust_run", x, -0.42, 0.42, 0.8, alpha=0.9, out=0.0095, sheet="scars")
    # The church: a long crack, old shots around the portal, plaster that has come down
    church_front = Face(np.array((0, UPPER, -26)), np.array((10, UPPER + 7, -21)), "+z")
    for name, a, y, wide, high, sheet, tint in (("split_1", 3.2, 4.6, 0.8, 3.6, "scars", (255, 255, 255)), ("split_2", 7.3, 5.4, 0.7, 2.8, "scars", (255, 255, 255)), ("burst", 2.4, 1.6, 1.5, 0.75, "scars", (250, 244, 232)), ("burst", 7.4, 1.9, 1.4, 0.7, "scars", (250, 244, 232)),
                                                ("loss_1", 9.0, 0.95, 1.6, 1.3, "wear", (226, 190, 158)), ("loss_3", 0.95, 1.2, 1.3, 1.2, "wear", (226, 190, 158)), ("flakes", 6.9, 6.2, 1.8, 1.5, "scars", (214, 204, 186))):
        church_front.decal(name, a, UPPER + y, wide, high, tint, 1, 0.0095, sheet=sheet)
    edges.crumbs(church_front, 8.0, 9.8, UPPER, [WHITEWASH, (206, 128, 96), (214, 204, 186)], 14, 0.1, STUCCO)
    for x, z in ((8.9, -20.3), (-3.4, -24.6), (-1.6, -24.7)):
        ground("gravel", x, z, 1.7, 1.2, 0, UPPER, (240, 230, 212), sheet="scars")
    oven = Face(np.array((-12.7, UPPER, -25.1)), np.array((-9.6, UPPER + 2.0, -23.6)), "+z")
    oven.decal("soot", -11.15, UPPER + 1.45, 1.8, 1.0, out=0.014, sheet="scars")
    # Boards of the boat shed that were mended, a net on its wall
    shed = Face(np.array((6, 0, 9.5)), np.array((15, 3.8, 15.5)), "+z")
    for a, y, turn in ((6.9, 1.1, 0.12), (13.9, 0.8, -0.1), (14.1, 1.9, 0.05)):
        p, q = shed.point(a - 0.55, y, 0.02), shed.point(a + 0.55, y + turn, 0.02)
        mesh.beam(p, q, 0.03, 0.16, WOOD, shade((206, 214, 220), random.uniform(0.8, 1.05)))
    for low, high, side, a, y in (((6, 0, 9.5), (15, 3.8, 15.5), "-z", 10.5, 1.5), ((-22.8 - 9.2, 0, 1), (-22, 7, 6), "+z", -27.0, 0.95)):
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        for k in range(2):
            face.decal("net", a - 0.7 + k * 1.4, y, 1.4, 1.35, (176, 196, 176), 1, 0.085, sheet="scars")
        edges.strand([face.point(p, y + 0.72 - 0.12 * math.sin((p - a + 1.4) / 2.8 * math.pi), 0.09) for p in np.linspace(a - 1.45, a + 1.45, 9)], 0.014, "cloth", (214, 196, 160))
    # Coils of rope on the quay, so flat that nobody stumbles
    for x, z, tint in ((-21.0, 15.2, (214, 190, 146)), (-8.6, 15.95, (150, 176, 190)), (4.4, 15.6, (214, 190, 146)), (17.5, 15.6, (206, 120, 80))):
        turns = np.linspace(0, 7 * 2 * math.pi, 78)
        edges.strand([(x + math.cos(t) * (0.09 + 0.0075 * t), 0.012, z + math.sin(t) * (0.09 + 0.0075 * t)) for t in turns] + [(x + 0.8, 0.012, z + 0.35)], 0.011, "cloth", tint, 3)
    harm.ground("rubbish", 16, (0.8, 1.3))
    harm.ground("roots", 14, (1.2, 2.2), where=lambda x, z, y: y > -0.5)
    harm.ground("gravel", 14, (0.7, 1.3), (226, 214, 194), 1, lambda x, z, y: y > -0.5)
    for x, z, yaw, y, long in ((-3.8, 14.3, 20, QUAY, 0.9), (19.4, 13.0, 70, QUAY, 1.0), (5.4, 11.6, 100, QUAY, 0.8), (-24.2, 12.6, 40, QUAY, 1.1), (29.0, -3.4, 15, LANE, 0.8), (-28.2, -0.6, 60, LANE, 0.9), (2.4, -17.8, 10, UPPER, 0.9)):
        edges.lying_board(x, z, yaw, y, long, 0.11, shade(BEAM, random.uniform(0.7, 1.0)))


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    mesh.weld = True
    stones.SAVING = True
    for part in (land, market, boat_shed, harbour, lower_row, upper_row, church, square, ends, marks, decoration):
        part()
    plan.joints()
    weather()
    rooms.open_boxes(plan, ROOMS)
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    surroundings()
    inside()
    drop_empty()
    edges.drop_unseen(plan)
    plan.finish(folder, rays, large=1.8, narrow=5.0, amount=0.018, high=0.03)
    rooms.save_lamps(f"{folder}/maps/fischerdorf.json", ROOMS)


if __name__ == "__main__":
    main()
