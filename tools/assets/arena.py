"""Builds the map "Arena": the yard of a demolished factory, closed off for a building site.

Usage: python arena.py <mods/base> [rays] [--plan picture.png]
Layout: the same from all four sides. A loading ramp with two stairs in the middle, around it the rests of four walls that
form corners, partitions, low cover and crates. Every side has its own numbers, colors and surroundings: a street in the
north, a building site in the east, blocks of flats in the south and ruins in the west.
"""
import math
import sys

import numpy as np

import map_kit as kit
import map_outskirts as out
from map_finish import Weather, canopy, countryside, far_trees, fractal, landscape, mix
from map_kit import ASPHALT, BRICK, CLADDING, CONCRETE, DARK, FLOOR, GALVANIZED, METAL, MARK_WHITE, MARK_YELLOW, PLASTER, WOOD, Face, around, ground, hazard_ground, line, mesh, random, shade
from map_plan import Plan
from map_scenery import SETTS
from plants import conifer, tree
from power_plant import blast_wall, chimney, concrete_barrier, pylon, steel_barrier

COVER, CRATE, RAMP = "base:cover", "base:crate", "base:platform"
HALF, RAIL = 24, -21.5
# Sides of the map: north, east, south, west
PAINT = ((92, 126, 164), (206, 156, 60), (122, 150, 128), (172, 84, 66))
PLASTERS = ((214, 222, 226), (240, 226, 196), (206, 216, 196), (232, 206, 186))
plan = Plan("arena", HALF, HALF, 12)

# Places in the middle of a round, looked at from all directions
STARTS = [(-14, -15, 255), (-15.5, -15, 255), (-14, -16.5, 270), (-12.5, -15.5, 240), (-15.5, -16.5, 270), (-16, 10.5, 330), (-16, 12, 330), (-15, 9, 330), (-16, 13.5, 330), (-13.5, 8.5, 15),
          (0.5, -3.5, 135), (-1, -3.5, 225), (0.5, -5, 135), (0.5, -2, 135), (2, -3.5, 135), (0.5, 16, 330), (-1, 16, 330), (0.5, 17.5, 330), (2, 16, 330), (-1, 17.5, 330),
          (14.5, -14.5, 180), (14.5, -16, 180), (16, -14.5, 195), (15.5, -13, 150), (16, -16, 195), (17, 10.5, 0), (17, 9, 0), (17, 12, 0), (18.5, 10.5, 0)]
# A quarter of the places along the border, where everybody looks to the middle
QUARTER = [(-21, -21), (-12, -22), (-4, -22), (5, -22), (13, -22), (-15, -18), (9, -19.5), (-19, -14), (-3, -18.8)]


def turned(x, z, quarter):
    """The same place on another side of the map."""
    for _ in range(quarter % 4):
        x, z = -z, x
    return x, z


def block(x, z, width, depth, bottom, top, quarter, kind):
    """Collision of a part whose place is given for the northern side."""
    x, z = turned(x, z, quarter)
    if quarter % 2:
        width, depth = depth, width
    return plan.hidden((x - width / 2, bottom, z - depth / 2), (x + width / 2, top, z + depth / 2), kind)


def sides(low, high):
    """The two long sides of a wall."""
    long = 0 if high[0] - low[0] > high[2] - low[2] else 2
    return [face for face in around(low, high) if face.axis != long]


# ---------- Ground and ramp ----------

def land():
    plan.ground([
        (-HALF, -HALF, HALF, HALF, 0, ASPHALT, (255, 252, 246)),
        (RAIL - 1.5, -HALF, RAIL + 1.5, HALF, 0, SETTS, (212, 208, 202)),
        (-9.6, -10.4, 9.6, 10.4, 0, FLOOR, (226, 222, 212)),
        (12.4, 12.4, 22.6, 22.6, 0, FLOOR, (206, 202, 194)), (12.4, -22.6, 22.6, -12.4, 0, FLOOR, (212, 208, 200)),
    ])
    # An old siding crosses the yard, its rails lie level with the ground.
    for x in (RAIL - 0.7175, RAIL + 0.7175):
        mesh.sheet((x - 0.1, 0.006, HALF), (1, 0, 0), (0, 0, -1), 0.2, 2 * HALF, METAL, (34, 32, 31), 4)
        mesh.sheet((x - 0.035, 0.012, HALF), (1, 0, 0), (0, 0, -1), 0.07, 2 * HALF, METAL, (116, 100, 90), 4)
    for a, b in (((-9.6, -10.4), (9.6, -10.4)), ((-9.6, 10.4), (9.6, 10.4))):
        hazard_ground(a, b, 0.3)
    for a, b in (((-9.6, -10.2), (-9.6, 10.2)), ((9.6, -10.2), (9.6, 10.2))):
        line(a, b, 0.14, MARK_YELLOW)
    for quarter in range(4):
        x, z = turned(-7.0, -20.4, quarter)
        ground(str(quarter + 1), x, z, 1.5, 2.6, (0, 90, 180, 270)[quarter], tint=MARK_WHITE, alpha=0.75, sheet="markings")
        for i in range(5):
            (x0, z0), (x1, z1) = turned(7.0 + i * 2.6, -23.6, quarter), turned(7.0 + i * 2.6, -19.4, quarter)
            if quarter != 3:
                line((x0, z0), (x1, z1), 0.1, alpha=0.6)
    for i in range(30):
        a, b = -HALF + 1.6 * i, -HALF + 1.6 * (i + 1)
        if i % 2:
            line((a, 18.6), (b, 18.6), 0.1, alpha=0.5)


def ramp():
    """Loading ramp in the middle. Its concrete has come off in many places."""
    low, high = plan.hidden((-5, 0, -5), (5, 2, 5), RAMP)
    mesh.box(low, high, CONCRETE, (226, 220, 210), 0.02, 0.95, ("-y",))
    for face in around(low, high):
        number = {"-z": 0, "+x": 1, "+z": 2, "-x": 3}[("+" if face.sign > 0 else "-") + ("x" if face.axis == 0 else "z")]
        face.box(face.start - 0.01, 1.86, face.end + 0.01, 2.004, -0.1, 0.014, METAL, DARK, 0.006, 1.5)
        spans = ((-4.98, -1.52), (1.52, 4.98)) if face.axis == 2 else ((-4.98, 4.98),)
        for a, b in spans:
            face.stripes(a, b, 1.76, 0.17, 0.008)
            face.dirt(a, b, 0, 0.55, 0.95)
            face.box(a, 0, b, 0.22, -0.02, 0.05, CONCRETE, (188, 182, 172), 0.015, 1.5)
        for a in ((-3.25, 3.25) if face.axis == 2 else (-3.4, 0.0, 3.4)):
            face.box(a - 0.5, 0.55, a + 0.5, 1.15, -0.02, 0.035, METAL, DARK, 0.01)
            face.decal("louvre", a, 0.85, 0.9, 0.5, out=0.04)
        for a in (-4.3, 4.3):
            face.mark(str(number + 1), a, 1.2, 0.42, 0.75, PAINT[number], 0.95, 0.008)
        out.fallen_plaster(face, 2.2 if face.axis == 2 else -1.7, 1.05, 1.1, 1.0, (214, 206, 194), 0.0075, False)
        out.fallen_plaster(face, -2.2 if face.axis == 2 else 1.75, 1.2, 1.0, 0.9, (214, 206, 194), 0.0075, False)
        out.holes(face, 4.0, 1.1, 10, 0.7, 0.009)
        out.holes(face, -3.8, 1.2, 8, 0.6, 0.009)
        for a in (2.2, -1.9):
            for i in range(3):
                place = face.point(a - 0.25 + i * 0.22, 0.8 + 0.1 * i, -0.02)
                mesh.tube([place, place + face.normal * 0.07, place + face.normal * 0.11 + (0.0, 0.16, 0.0)], 0.009, METAL, out.RUST, 4, 0.03)
    for z in (-1, 1):
        for i in range(8):
            height, far = 0.25 * (i + 1), 7.625 - 0.35 * i
            low, high = plan.hidden((-1.5, 0, z * far - 0.175), (1.5, height, z * far + 0.175), RAMP)
            mesh.box(low, high, CONCRETE, shade((222, 216, 206), random.uniform(0.9, 1)), 0.012, 0.95, ("-y",))
            edge = high[2] if z > 0 else low[2]
            mesh.box((-1.48, height - 0.045, edge - 0.05), (1.48, height + 0.003, edge + 0.004), METAL, MARK_YELLOW if i in (0, 7) else DARK, 0)
    # Rests on the ramp: oil, soot, a hatch
    ground("manhole", -2.6, 1.6, 0.9, 0.9, 0, 2.0)
    ground("oil", 2.4, 1.8, 2.2, 2.2, 40, 2.0)
    ground("crack", -2.2, -2.4, 2.6, 2.6, 10, 2.0)
    ground("crackle", 3.0, -2.4, 2.4, 2.4, 0, 2.0, sheet="wear")
    out.burnt_ground(1.8, 3.2, 2.0, 2.0)
    out.debris(-4.3, 1.2, 1.1, 8, y=2.0)
    out.debris(4.3, -0.6, 1.1, 8, y=2.0)


# ---------- Walls ----------

def rest_of_wall(low, high, number, seed):
    """What is left of a wall of the factory: brick below plaster, posts of concrete, a crumbling top."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    y = 2 - x
    inner, end = low.copy(), high.copy()
    inner[y] += 0.03
    end[y] -= 0.03
    end[1] -= 0.1
    brick = number == 3
    mesh.box(inner, end, BRICK if brick else PLASTER, (255, 240, 230) if brick else PLASTERS[number], 0.0, 0.9, ("-y",))
    mesh.box(low, (high[0], 0.4, high[2]), CONCRETE, (206, 200, 190), 0.02, 1.1, ("-y",))
    posts = max(2, round((high[x] - low[x]) / 3.4)) + 1
    for i in range(posts):
        a = low[x] + 0.004 + (high[x] - low[x] - 0.308) * i / (posts - 1)
        p, q = low.copy(), high.copy()
        p[x], q[x] = a, a + 0.3
        p[y] += 0.004
        q[y] -= 0.004
        q[1] -= 0.02 + 0.05 * (i % 2)
        mesh.box(p, q, CONCRETE, (218, 212, 202), 0.02, 1.1, ("-y",))
        middle = (p + q) / 2
        out.rebar((middle[0], q[1] - 0.02, middle[2]), 3, 0.09, (0, 1, 0), 0.09, 0.5)
    # Courses of loose bricks on top
    a = low[x] + 0.05
    while a < high[x] - 0.3:
        wide = 0.24
        p, q = low.copy(), high.copy()
        p[x], q[x] = a, a + wide - 0.012
        p[y] += 0.05 + 0.03 * random.random()
        q[y] -= 0.05 + 0.03 * random.random()
        p[1], q[1] = high[1] - 0.11, high[1] - random.uniform(0.0, 0.075)
        mesh.box(p, q, BRICK, shade((255, 236, 224), random.uniform(0.8, 1)), 0.008, None, ("-y",))
        a += wide
    rng = np.random.default_rng(seed)
    for face in sides(low, high):
        length = face.end - face.start
        for share in (0.2, 0.52, 0.82):
            along = face.start + length * (share + rng.uniform(-0.06, 0.06))
            size = rng.uniform(1.1, 1.9)
            up = rng.uniform(0.5 + size / 2, 2.75 - size / 2)
            if brick:
                face.decal("loss_3", along, up, size, size * 0.8, (222, 212, 200), 1, -0.0245, rng.random() < 0.5, "wear")
            else:
                out.fallen_plaster(face, along, up, size * 1.15, size, (255, 226, 210), -0.0245)
        for _ in range(3):
            along = rng.uniform(face.start + 0.7, face.end - 0.7)
            face.decal(str(rng.choice(["leak_1", "leak_2", "rust_2"])), along, 2.05, 0.9, 1.5, alpha=0.75, out=-0.0225)
        out.holes(face, rng.uniform(face.start + 1.2, face.end - 1.2), rng.uniform(1.2, 1.7), 11, 0.8, -0.021)
        face.dirt(face.start, face.end, 0.0, 0.5, 0.95, 0.006)
        if rng.random() < 0.6:
            along = rng.uniform(face.start + 0.8, face.end - 0.8)
            face.decal(str(rng.choice(["poster_1", "poster_2", "poster_3"])), along, 1.5, 0.5, 1.0, (220, 214, 200), 1, -0.0195, False, "wear")


def hoarding(low, high, tint):
    """Screen of corrugated steel between posts, full of dents, rust and holes."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    y = 2 - x
    for face in sides(low, high):
        a, b = face.point(face.start + 0.05, 0, -0.05), face.point(face.end - 0.05, 0, -0.05)
        out.ribbed((a[0], 0, a[2]), (b[0], 0, b[2]), 0.1, high[1] - 0.06, face.normal, METAL, tint, 0.24, 0.05)
        for along in (face.start + 0.06, (face.start + face.end) / 2, face.end - 0.06):
            face.box(along - 0.06, 0, along + 0.06, high[1], -0.12, -0.012, METAL, GALVANIZED, 0.01, 1.2)
        for h in (0.45, 1.95):
            face.box(face.start, h, face.end, h + 0.07, -0.06, -0.03, METAL, shade(tint, 0.8), 0.006, 1.6)
        for _ in range(4):
            along = random.uniform(face.start + 0.5, face.end - 0.5)
            face.decal(str(random.choice(["rust_1", "rust_2"])), along, random.uniform(0.9, 1.8), 0.9, 1.4, alpha=0.9, out=-0.046)
        out.holes(face, (face.start + face.end) / 2 + random.uniform(-1, 1), 1.4, 12, 0.8, -0.045, 0.03, (16, 15, 15), (196, 192, 186))
        face.stripes(face.start + 0.02, face.end - 0.02, 0.2, 0.2, -0.026)
        face.dirt(face.start, face.end, 0.05, 0.5, 0.9, -0.02)
    mesh.box((low[0], high[1] - 0.08, low[2]), high, METAL, DARK, 0.012, 1.6)
    mesh.box(low, (high[0], 0.1, high[2]), CONCRETE, (196, 190, 180), 0.012, 1.6, ("-y",))
    ends = [face for face in around(low, high) if face.axis == x]
    for face in ends:
        face.box(face.start, 0.1, face.end, high[1] - 0.08, -0.04, 0, METAL, GALVANIZED, 0.01)


def sandbags(low, high):
    """Two rows of filled bags, one course on the other."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    y = 2 - x
    rows = max(1, round((high[1] - low[1]) / 0.165))
    count = round((high[x] - low[x]) / 0.5)
    tone = (214, 208, 190)
    # The filling closes the joints.
    mesh.box(low + 0.12 * np.array((1, 0, 1)), high - (0.12, 0.09, 0.12), out.GRAVEL, shade(tone, 0.45), 0, None, ("-y",))
    middle = (low[y] + high[y]) / 2
    for row in range(rows):
        h0, h1 = (low[1] + (high[1] - low[1]) * k / rows for k in (row, row + 1))
        shift = 0.25 if row % 2 else 0.0
        for side in (-1, 1):
            for i in range(count + (1 if shift else 0)):
                a0 = max(low[x], low[x] + (i * 0.5 - shift) * (high[x] - low[x]) / (count * 0.5))
                a1 = min(high[x], low[x] + ((i + 1) * 0.5 - shift) * (high[x] - low[x]) / (count * 0.5))
                p, q = np.zeros(3), np.zeros(3)
                p[x], q[x] = a0 + 0.004, a1 - 0.004
                p[1], q[1] = h0 - 0.012, h1 + (0.008 if row < rows - 1 else -random.uniform(0, 0.03))
                edge = (low if side < 0 else high)[y] - side * random.uniform(0.0, 0.035)
                p[y], q[y] = min(edge, middle), max(edge, middle)
                mesh.box(p, q, out.GRAVEL, shade(tone, random.uniform(0.74, 1.0)), 0.065, None, ("-y", ("+" if side < 0 else "-") + "xyz"[y]))
                # From below one looks between two bags into the upper one.
                mesh.add(out.GRAVEL, [(p[0], p[1], p[2]), (q[0], p[1], p[2]), (q[0], p[1], q[2]), (p[0], p[1], q[2])], [(0, -1, 0)] * 4, [[0, 1, 2], [0, 2, 3]], shade(tone, 0.45))
                kit.keep()
    for face in sides(low, high):
        face.dirt(face.start, face.end, low[1], 0.3, 0.9, 0.004)


def walls():
    for quarter in range(4):
        # The long arm lies along the side of its quarter.
        rest_of_wall(*block(-13, -13, 7, 0.5, 0, 3, quarter, COVER), quarter, 10 + quarter)
        rest_of_wall(*block(-16.25 if quarter % 2 == 0 else -16.25, -9.75, 0.5, 6, 0, 3, quarter, COVER), quarter, 20 + quarter)
        screen = block(-12, -8, 5, 0.5, 0, 2.5, quarter, COVER)
        if quarter % 2:
            blast_wall(*screen)
            for face in sides(*screen):
                out.holes(face, (face.start + face.end) / 2, 1.4, 12, 1.1, 0.0195)
                out.fallen_plaster(face, face.start + 0.55, 1.9, 0.9, 1.0, (206, 200, 190), 0.0205, False)
        else:
            hoarding(*screen, PAINT[quarter])


def cover():
    for quarter in range(4):
        low = block(0, -15, 3.6, 0.6, 0, 1.2, quarter, COVER)
        if quarter % 2:
            concrete_barrier(*low)
        else:
            sandbags(*low)
        low = block(-12, -3.5, 2.4, 0.6, 0, 1.0, quarter, COVER)
        if quarter % 2:
            steel_barrier(*low, PAINT[quarter])
        else:
            concrete_barrier(*low)
        for x in (-3.6, 3.6):
            low, high = block(x, -4.75, 2.8, 0.5, 2, 3, quarter, COVER)
            if (x > 0) == (quarter % 2 == 0):
                sandbags(low, high)
            else:
                concrete_barrier(low, high)
        # Crates: large and small next to each other
        for x, z, size, steel in ((-9, -17, 1.2, quarter % 2 == 0), (-10.3, -17.1, 0.9, False), (3, -19.5, 1.8, quarter % 2 == 1), (1.2, -20, 0.9, quarter == 0)):
            low, high = block(x, z, size, size, 0, size, quarter, CRATE)
            if steel:
                kit.steel_crate(low, high, PAINT[quarter])
            else:
                kit.wooden_crate(low, high, shade((250, 240, 226), random.uniform(0.8, 1.0)))
            if size > 1:
                for face in around(low, high):
                    out.holes(face, (face.start + face.end) / 2, size * 0.6, 4, 0.3, 0.004, 0.026)
    kit.steel_crate(*plan.hidden((-0.6, 2, -0.6), (0.6, 2.9, 0.6), CRATE), (150, 152, 146))


def starts():
    for x, z, yaw in STARTS:
        plan.spawns.append({"position": [x, 2.02 if abs(x) < 5 and abs(z) < 5.5 else 0.02, z], "yaw": yaw})
    for quarter in range(4):
        for x, z in QUARTER:
            x, z = turned(x, z, quarter)
            plan.spawns.append({"position": [x, 0.01, z], "yaw": round(math.degrees(math.atan2(x, z)), 1)})


# ---------- Traces ----------

def damage():
    for quarter in range(4):
        for x, z, size in ((-9.8, -12.4, 1.8), (-15.6, -13.6, 1.7), (-16.9, -7.2, 1.6), (-12.6, -8.7, 1.4), (-10.0, -7.4, 1.2), (-5.7, -3.4, 1.3), (2.6, -14.4, 1.2), (-22.6, -22.4, 2.2), (9.0, -23.2, 1.9), (-13.6, -12.3, 1.5)):
            out.debris(*turned(x, z, quarter), size, 8 if size < 1.6 else 12)
    for x, z, size in ((12.6, 1.0, 3.4), (-6.8, 13.2, 3.0), (-19.0, -18.6, 3.6), (7.6, -9.6, 2.8), (19.8, 18.6, 3.2)):
        out.burnt_ground(x, z, size)
    for x, z, size, yaw in ((-13.8, 4.4, 3.4, 20), (6.0, 13.6, 3.0, 80), (18.6, -6.2, 3.2, 10), (2.6, -12.8, 2.6, 130), (-18.8, 17.4, 2.8, 60), (20.8, 7.4, 2.4, 0)):
        ground("puddle", x, z, size, size * 0.8, yaw, alpha=0.95)
    for x, z, length, yaw in ((-8.6, 21.0, 9, 4), (8.4, 20.6, 9, 176), (20.8, -2.0, 8, 92), (-17.6, 1.0, 8, 86), (12.0, -21.2, 9, 2), (0.6, 21.8, 8, 40)):
        ground("tyres", x, z, length, 1.9, yaw, alpha=0.95)
    for x, z, size, yaw in ((10.6, 10.8, 2.8, 0), (-10.8, -10.6, 2.6, 60), (11.4, -4.6, 2.4, 20), (-7.8, 7.6, 2.4, 0), (19.6, 14.6, 3.0, 40), (-3.0, 17.4, 2.6, 100), (6.8, -17.0, 3.0, 10), (-17.8, -2.8, 2.4, 200)):
        ground("crack", x, z, size, size, yaw, alpha=0.95)
    for x, z, w, h in ((16.8, 2.6, 3.0, 2.2), (-6.4, -16.4, 2.6, 2.0), (6.0, 18.4, 3.0, 2.0), (-12.8, 16.8, 2.4, 1.8)):
        ground("patch", x, z, w, h, 0, alpha=0.9)
    for x, z, yaw in ((10.8, -10.6, 0), (-10.6, 10.8, 0), (18.4, 5.8, 0), (-4.8, -21.4, 0)):
        ground("manhole", x, z, 0.8, 0.8, yaw)
    for x, z, size in ((7.4, 6.4, 2.2), (-7.2, -6.8, 2.0), (14.6, 15.6, 2.6), (15.6, -18.4, 2.6), (-2.6, 9.0, 1.8)):
        ground("oil", x, z, size, size, 0, alpha=0.9)
    rng = np.random.default_rng(8)
    spots = [(x + rng.normal(0, 1.4), 0.0, z + rng.normal(0, 1.4)) for x, z in ((8, 8.6), (-8, -8.8), (18.4, -18), (-18, 18), (0, -17.4), (19.6, 1), (-7, 17)) for _ in range(7)]
    out.papers([p for p in spots if max(abs(p[0]), abs(p[2])) < 23 and not any(low[0] - 0.3 < p[0] < high[0] + 0.3 and low[2] - 0.3 < p[2] < high[2] + 0.3 for low, high, kind in plan.boxes if kind != "ground")])


def weather():
    # Only the high walls and the ramp have corners that crumble.
    time = Weather([(low, high, "rest" if kind == COVER and high[1] - low[1] > 2.9 else kind) for low, high, kind in plan.boxes], plan.size)
    time.edges((196, 190, 180), ("rest", RAMP), 0.6)
    time.dirt((255, 255, 255), 0.75, 0.85, 0.6)
    time.weeds(0.2, (132, 142, 78), 0.2)
    tints = {"joints": (178, 160, 128), "repair": (150, 148, 142)}
    for name, number, sizes, alpha in (("damp", 18, (1.6, 3.4), 0.9), ("repair", 6, (1.4, 2.4), 1), ("crackle", 18, (1.4, 2.8), 0.8), ("litter", 12, (1.0, 1.8), 0.9), ("joints", 26, (0.9, 1.9), 0.55), ("dust", 12, (1.6, 3.0), 0.6)):
        time.scatter(name, number, sizes, tints.get(name, (255, 255, 255)), alpha)


# ---------- The border ----------

def north_border(edge):
    """The gate to the street. A wagon stands on the siding."""
    for along, turn in ((-23.6, 3), (RAIL, -4), (-19.4, 2)):
        with edge.prop(along, 0.02, turn):
            out.leitwand(2.0)
    out.barrier_row(edge, -18.2, -4.4, skip=(1,))
    with edge.prop(-4.0, 0.4):
        out.boom(7.0)
    for along, far, turn in ((-1.8, 2.0, 30), (1.6, 2.6, 70), (4.2, 1.9, 5)):
        with edge.prop(along, far, turn):
            out.hedgehog()
    with edge.prop(5.6, 1.9):
        out.booth(tint=(206, 200, 176))
    for i, along in enumerate((7.9, 10.3, 12.7)):
        with edge.prop(along, 0.45, (3, -7, 5)[i]):
            out.crowd_barrier()
    with edge.prop(10.4, 3.0, -28):
        out.car(burnt=True)
    out.burnt_ground(10.6, -27.0, 4.6)
    out.barrier_row(edge, 14.2, 25.0)
    x, _, z = edge.point(14.4, 0, 1.9)
    out.heap(x, z, 3.0, 1.8, 0.5, stones=16)


def east_border(edge):
    """Fence of the building site behind it."""
    for along, length in (*edge.row(-25.0, -7.2, 2.97), *edge.row(4.2, 10.2, 3.0), *edge.row(16.2, 25.0, 2.95)):
        with edge.prop(along, 0.36):
            out.plant_fence(length, 2.3, sag=0.08)
    for along, y, turn, tint, number in ((-4.0, 0, 0, (74, 112, 138), "2"), (-3.7, 2.6, -2, (196, 150, 62), None), (2.6, 0, 0, None, None)):
        if tint:
            with edge.prop(along, 1.42, turn, y=y):
                out.container(tint, number=number)
    for along, turn in ((0.2, 4), (2.4, -3), (11.3, 3), (13.3, -5), (15.3, 2)):
        with edge.prop(along, 0.03, turn):
            out.leitwand(2.0)
    with edge.prop(1.3, 1.0):
        out.site_fence(4.4, tarp=(206, 128, 52))
    with edge.prop(13.2, 1.3):
        out.razor_wire(6.0, 0.42)
    for along, wide, high in ((13.6, 4.6, 0.8), (3.2, 3.0, 0.5)):
        x, _, z = edge.point(along, 0, 2.6)
        out.heap(x, z, 2.6, wide, high, stones=20, bars=3)


def south_border(edge):
    """Rests of the old wall with concrete barriers in its gaps."""
    with edge.prop(17.6, 0.02):
        out.ruined_wall(14.6, 3.2, seed=0.6, window=True)
    with edge.prop(-7.0, 0.02, 180):
        # From the other side: the high end stands at the gap in the middle.
        with out.placed(0, 0.36, 0):
            out.ruined_wall(9.0, 3.0, BRICK, (255, 236, 222), seed=2.0)
    out.barrier_row(edge, -1.8, 9.9, tarps=0.5, skip=(1,))
    for i, along in enumerate((-13.0, -15.4)):
        with edge.prop(along, 0.45, (4, -6)[i]):
            out.crowd_barrier()
    for along, far, turn in ((-13.6, 2.2, 20), (-17.0, 1.6, 70)):
        with edge.prop(along, far, turn):
            out.hedgehog()
    out.barrier_row(edge, -16.8, -25.0, fence=False)
    with edge.prop(-20.8, 0.4):
        out.razor_wire(7.6, 0.26, 0.82)
    for along, far, wide, high in ((13.6, 1.8, 6.0, 0.9), (20.8, 2.2, 5.0, 0.7), (-9.6, 1.9, 4.6, 0.7)):
        x, _, z = edge.point(along, 0, far)
        out.heap(x, z, wide, 2.7, high, stones=24, bars=3)


def west_border(edge):
    """Barriers for vehicles in front of the ruins."""
    out.barrier_row(edge, -25.0, -9.0, tarps=0.2, skip=(2, 3))
    out.barrier_row(edge, 7.0, 25.0, fence=False)
    with edge.prop(13.0, 0.4):
        out.razor_wire(11.6, 0.26, 0.82)
    for i, along in enumerate((-7.6, -5.2, -2.8)):
        with edge.prop(along, 0.45, (-3, 6, -4)[i]):
            out.crowd_barrier()
    for along, far, turn in ((-6.8, 2.0, 15), (-3.6, 2.3, 60), (-0.4, 1.0, 35), (2.2, 1.2, 80), (4.9, 1.0, 10)):
        with edge.prop(along, far, turn):
            out.hedgehog()
    for along, far, wide, high in ((1.6, 3.2, 7.0, 1.1), (-13.6, 2.6, 4.0, 0.7), (16.0, 2.8, 5.0, 0.8)):
        x, _, z = edge.point(along, 0, far)
        out.heap(x, z, 3.2, wide, high, stones=28, bars=4)


def border():
    for side, build in (("-z", north_border), ("+x", east_border), ("+z", south_border), ("-x", west_border)):
        build(out.Edge(side, plan.size))


# ---------- Behind it ----------

def street():
    """North: a street with old works on its other side."""
    out.yard(-90, -40, 90, -24, ASPHALT, (238, 236, 232), seed=11)
    for x in np.arange(-86, 86, 5.0):
        line((x, -33.4), (x + 2.4, -33.4), 0.16)
    for z in (-28.6, -38.4):
        mesh.box((-90, 0, z - 0.15), (-4 if z > -30 else 90, 0.14, z + 0.15), CONCRETE, (214, 208, 198), 0)
        if z > -30:
            mesh.box((8, 0, z - 0.15), (90, 0.14, z + 0.15), CONCRETE, (214, 208, 198), 0)
    out.yard(-90, -44, 90, -38.4, FLOOR, (206, 200, 190), 0.12, seed=12)
    out.works_hall(-15, -62, 21, -44, 8.4, BRICK, (246, 232, 222), "+z", 5.2, "saw", 0.35, 0.3, doors=(1, 4))
    out.works_hall(27, -60, 58, -44.5, 6.6, CLADDING, (176, 190, 194), "+z-x", 5.4, "gable", 0.3, 0.15, doors=(2,))
    out.works_hall(-60, -58, -27, -44, 10.2, PLASTER, (214, 204, 184), "+z+x", 5.4, "flat", 0.35, 0.25, doors=(0, 3))
    chimney(9, -70, 38, 1.9)
    for x, z, yaw, tint in ((-12.5, -37.0, 2, (150, 60, 50)), (16.5, -36.8, 180, (190, 194, 192)), (24.0, -37.0, 0, (76, 92, 112)), (-34.0, -30.2, 3, (134, 138, 118))):
        with out.placed(x, z, yaw):
            out.car(tint, van=x == 24.0)
    with out.placed(37, -30.6, 4):
        out.lorry((92, 116, 140), (128, 118, 92))
    out.pole_line([(-66, -39.6), (-40, -39.4), (-14, -39.6), (12, -39.4), (38, -39.6), (64, -39.4)])
    for x in (-25, 2, 29):
        with out.placed(x, -28.2, 90):
            out.lamp_post(7.5, 1.8, broken=x == 2)
    for x, z, size in ((-6, -31, 3.4), (5, -35, 3.0), (18, -31.5, 3.4), (-20, -35.6, 3)):
        ground("puddle", x, z, size, size * 0.8, 30 * x)
        ground("crack", x + 4, z - 1, 2.6, 2.6, 20 * x)
    # The siding with a wagon between the yard and the street
    with out.placed(RAIL, -58, 90):
        out.track(68, sleepers=False, ballast=False)
    with out.placed(RAIL, -32.4, 90):
        out.wagon("box", (142, 88, 68))


def building_site():
    """East: a building that was never finished, with its crane."""
    out.yard(24, -24, 92, 46, out.GRAVEL, (142, 146, 150), seed=13)
    out.bare_frame(40, -14, 62, 6, 4)
    with out.placed(70, -19):
        out.crane()
    for x, z, w, d, h, tint in ((34, 14, 8, 7, 2.2, (156, 146, 130)), (47, 17, 11, 9, 3.2, (150, 132, 112)), (33, -16, 6, 5, 1.5, (166, 160, 150))):
        out.heap(x, z, w, d, h, tint, 12, 0.6, 0.1, 1)
    for x, z, yaw, y, tint in ((36.5, 26.5, 80, 0, (182, 176, 160)), (36.5, 26.5, 80, 2.6, (196, 190, 172)), (33.4, 26.0, 80, 0, (96, 122, 92))):
        with out.placed(x, z, yaw, y):
            out.container(tint)
    with out.placed(32.5, -3.5, 82):
        out.lorry((206, 160, 52), (112, 104, 92))
    # Stacks of blocks, bars and pipes
    for x, z in ((31.0, 7.6), (32.6, 7.8), (31.2, 9.8)):
        mesh.box((x - 0.6, 0, z - 0.6), (x + 0.6, 0.12, z + 0.6), WOOD, (196, 170, 136), 0)
        mesh.box((x - 0.55, 0.12, z - 0.55), (x + 0.55, 1.15, z + 0.55), BRICK, (255, 232, 216), 0.01)
    for i in range(6):
        row, k = (0, i) if i < 3 else (1, i - 3) if i < 5 else (2, 0)
        mesh.lathe((29.6 + 0.62 * k + 0.31 * row, 0.31 + 0.54 * row, -13.2), (0, 0, 1), [(0, 0.24), (0, 0.31), (4.0, 0.31), (4.0, 0.24)], CONCRETE, (204, 198, 188), 14, False)
        mesh.lathe((29.6 + 0.62 * k + 0.31 * row, 0.31 + 0.54 * row, -13.2), (0, 0, 1), [(0.01, 0.24), (3.99, 0.24)], CONCRETE, (120, 116, 110), 14, False, True)
    for i in range(14):
        mesh.rod((36 + 0.07 * (i % 7), 0.1 + 0.06 * (i // 7), -9), (36 + 0.07 * (i % 7) + out.rng.uniform(-0.2, 0.2), 0.1 + 0.06 * (i // 7), -1), 0.02, METAL, out.RUST, 4)
    with out.placed(26.8, 20.4, 180):
        out.lamp_post(7.0)


def quarter_of_flats():
    """South: blocks of flats that nobody lives in any more."""
    out.yard(-60, 24, 24, 48, ASPHALT, (234, 232, 228), seed=14)
    out.yard(24, 46, 70, 58, ASPHALT, (234, 232, 228), seed=15)
    out.flats(-42, 52, -12, 62, 5, (212, 204, 188), "-z+x")
    out.flats(-2, 54, 26, 64, 4, (196, 204, 206), "-z-x+x")
    out.flats(36, 60, 62, 70, 5, (214, 196, 172), "-z-x")
    for x, z, yaw, tint, burnt, van in ((-16, 45.4, 90, (72, 92, 116), False, False), (-12.8, 45.2, 92, (168, 162, 148), False, False), (-6.0, 45.4, 88, (96, 90, 84), True, True), (4.4, 45.2, 91, (132, 62, 52), False, False), (12.0, 33.0, 14, (88, 102, 84), False, False), (-22.4, 33.6, 160, None, True, False)):
        with out.placed(x, z, yaw):
            out.car(tint or (90, 90, 90), burnt, van)
    out.burnt_ground(-22.4, 33.6, 5.0)
    for i in range(9):
        line((-20.6 + i * 3.2, 42.8), (-20.6 + i * 3.2, 47.4), 0.12)
    for x in np.arange(-56, 22, 5.0):
        line((x, 37.6), (x + 2.4, 37.6), 0.16)
    for x, broken in ((-18, False), (6, True)):
        with out.placed(x, 49.0, 90):
            out.lamp_post(7.5, 1.8, broken=broken)
    with out.placed(-32, 30.6, 100):
        out.container((116, 128, 96))
    # Climbing frame and bins between the houses
    for x in (-6.8, -5.8, -4.8):
        mesh.tube([(x, 0, 51), (x, 2.2, 51), (x, 2.2, 53), (x, 0, 53)], 0.035, METAL, (182, 74, 58), 6, 0.3)
    for i in range(4):
        mesh.box((28.4 + i * 1.3, 0.12, 49.4), (29.5 + i * 1.3, 1.25, 50.3), METAL, (72, 92, 76), 0.05)
    for x, z, size in ((-10, 36, 3.4), (3, 41, 3), (-30, 40, 3.4), (12, 28, 2.8)):
        ground("puddle", x, z, size, size * 0.8, 40 * x)
        ground("crack", x + 3.6, z + 1, 3, 3, 25 * x)


def ruins():
    """West: the halls of the factory lie in rubble, only some walls and frames still stand."""
    out.yard(-90, -28.6, -24, 48, out.GRAVEL, (146, 148, 150), -0.01, seed=16)
    out.yard(-52, -20, -30, 22, FLOOR, (186, 180, 170), 0.01, seed=17)
    for x, z, yaw, length, height, window in ((-52, -8, 90, 22, 8.5, True), (-41, -21, 0, 19, 6.5, True), (-39, 23, 180, 17, 5.0, True), (-34, 1, 90, 9, 2.6, False), (-44.6, 6, 0, 11, 3.6, False)):
        with out.placed(x, z, yaw):
            out.ruined_wall(length, height, BRICK, (250, 232, 220), 0.45, seed=x * 0.7, window=window)
            with out.placed(0, -0.45, 180):
                out.stick("dirt", (0, 0.4, 0.01), (0, 0, 1), length, 0.8)
    for x, z, w, d, h in ((-33, -9, 9, 7, 1.9), (-42, -13, 12, 9, 2.6), (-38, 12, 12, 8, 2.4), (-47, 2, 9, 9, 2.0), (-33, 17, 7, 6, 1.4), (-30.6, 3.6, 5, 7, 1.0)):
        out.heap(x, z, w, d, h, (168, 154, 140), 34, 0.75, 0.45, 6)
    # Steel frames of the hall, two of them bent
    for i, z in enumerate((-15, -7.5, 0, 7.5, 15)):
        lean = (0, 0.6, 2.6, 0.2, 1.4)[i]
        for x in (-50.5, -31.5):
            if (i, x) != (2, -31.5):
                mesh.beam((x, 0, z), (x + lean, 7.4, z), 0.24, 0.32, METAL, out.RUST)
        if i != 2:
            mesh.beam((-50.5 + lean, 7.4, z), (-41 + lean, 9.2, z), 0.22, 0.34, METAL, out.RUST)
            mesh.beam((-41 + lean, 9.2, z), (-31.5 + lean, 7.4, z), 0.22, 0.34, METAL, out.RUST)
        else:
            mesh.beam((-48, 7.3, z), (-40.5, 1.0, z + 1.4), 0.22, 0.34, METAL, out.RUST)
    for x in (-50.5, -45.7):
        mesh.beam((x, 7.4 + (x + 50.5) * 0.19, -15), (x + 0.6, 7.4 + (x + 50.5) * 0.19, -7.5), 0.12, 0.16, METAL, out.RUST)
    mesh.lathe((-60, 0, 14), (0, 1, 0), [(0, 2.6), (3, 2.3), (30, 1.5), (30, 1.7), (31, 1.7)], BRICK, (250, 232, 222), 22)
    for y in (9, 17, 25):
        mesh.lathe((-60, y, 14), (0, 1, 0), [(0, 2.45 - y * 0.026), (0.12, 2.45 - y * 0.026)], METAL, DARK, 22, False)
    with out.placed(-28.4, 30, 80):
        out.lamp_post(7.0, broken=True)


def surroundings():
    """What can be seen behind the barriers. The sun comes from the south west, so the ruins there are low."""
    mesh.group = "far"
    out.seam(HALF, HALF)
    street()
    building_site()
    quarter_of_flats()
    ruins()
    with out.placed(RAIL, 40, 90):
        out.track(32, sleepers=False, ballast=False)
    gravel, grass, meadow, wood = (128, 124, 114), (112, 124, 76), (140, 142, 92), (78, 92, 56)

    def height(x, z, r):
        return -0.1 + 0.5 * fractal(x, z, 28, 71, 3) * np.clip((r - 100) / 40, 0, 1) + np.clip((r - 190) / 230, 0, 1) ** 1.3 * (34 + 26 * fractal(x, z, 120, 72, 5)) + canopy(x, z, 432) * np.clip((r - 200) / 20, 0, 1)

    def color(x, z, y, slope):
        far = np.hypot(x, z)
        base = mix(gravel, grass, np.clip(0.2 + (far - 80) / 60 + 1.3 * fractal(x, z, 26, 73, 4), 0, 1))
        base = mix(base, meadow, np.clip(1.6 * fractal(x, z, 60, 74, 3), 0, 0.9))
        base = mix(base, wood, np.clip(2.0 * fractal(x, z, 58, 75, 4) + (far - 210) / 160, 0, 0.9) * np.clip((far - 100) / 40, 0, 1))
        base = countryside(base, x, z, 185, 430)
        return base * (1 + 0.09 * fractal(x, z, 5, 76, 3))[..., None]

    landscape((58, 46), 460, height, color, 200, 56, 1.5)
    rng = np.random.default_rng(78)
    # The town goes on: roofs and blocks that get lost in the haze
    for _ in range(420):
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(88, 190)
        x, z = math.cos(turn) * far, math.sin(turn) * far
        if abs(x) < 95 and -66 < z < 74:
            continue
        w, d, h = rng.uniform(9, 24), rng.uniform(9, 18), rng.choice((5, 6, 8, 11, 14)) * rng.uniform(0.9, 1.1)
        tint = ((150, 142, 130), (136, 130, 124), (152, 128, 112), (126, 134, 138), (124, 92, 80))[int(rng.integers(0, 5))]
        mesh.box((x - w / 2, -2, z - d / 2), (x + w / 2, h, z + d / 2), "far", tint, 0, None, ("-y",))
        if h < 9:
            mesh.extrude([(z - d / 2 - 0.5, h), (z + d / 2 + 0.5, h), (z, h + d * 0.3)], x - w / 2 - 0.4, x + w / 2 + 0.4, 0, "far", ((104, 74, 62), (88, 86, 84), (112, 82, 66))[int(rng.integers(0, 3))])
        else:
            mesh.box((x - w / 2 - 0.2, h, z - d / 2 - 0.2), (x + w / 2 + 0.2, h + 0.5, z + d / 2 + 0.2), "far", shade(tint, 0.72), 0, None, ("-y",))
            mesh.box((x - 1.5, h, z - 1.2), (x + 1.5, h + 2.2, z + 1.2), "far", shade(tint, 0.85), 0, None, ("-y",))
        # Single windows on the two sides that look to the players, a few of them with blinds
        for name, reach in ((("-z" if z > 0 else "+z"), w), (("-x" if x > 0 else "+x"), d)):
            face = Face(np.array((x - w / 2, 0.0, z - d / 2)), np.array((x + w / 2, h, z + d / 2)), name)
            count = max(2, round(reach / 3.0))
            for level in np.arange(1.4, h - 1.5, 2.9):
                for i in range(count):
                    a, luck = face.start + (i + 0.5) * reach / count, rng.random()
                    if luck < 0.05:
                        continue
                    face.flat(a - 0.75, level - 0.12, a + 0.75, level + 1.5, 0.04, "far", shade(tint, 1.16 if i % 2 else 1.1))
                    face.flat(a - 0.6, level, a + 0.6, level + 1.36, 0.08, "far", shade((46, 52, 58), rng.uniform(0.6, 1.2)) if luck > 0.2 else shade(tint, 0.8))
            face.flat(face.start, 0, face.end, 0.9, 0.05, "far", shade(tint, 0.62))
    places = []
    for _ in range(130):
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(195, 250)
        x, z = np.array([math.cos(turn) * far]), np.array([math.sin(turn) * far])
        places.append((x[0], height(x, z, np.array([far]))[0], z[0], rng.uniform(6, 10)))
    far_trees(places, [(86, 104, 58), (104, 118, 68), (76, 92, 54)], rng, 0.2)
    for i, (x, z) in enumerate(((-22, -42), (24, -42.4), (-8.6, 50.6), (30, 53), (-46, 40), (-56, -26), (-27, -27.4), (31, 38), (-37, 33), (66, 20))):
        tint = (random.uniform(126, 152), random.uniform(146, 172), random.uniform(80, 100))
        tree(x, z, 0, random.uniform(6.5, 9.5), random.uniform(2.6, 3.5), tint, 0.22, 330, size=1.0, kind=("broad", "small")[i % 2])
    for x, z, high in ((-62, 30, 11), (-66, 26, 9), (-59, 35, 10), (58, 44, 12), (63, 41, 9)):
        conifer(x, z, 0, high, high * 0.24, leaves=230)
    out.wild([(-29.4, -24.2, 1.7), (-27.2, -12.4, 1.3), (-29.8, 9.6, 1.8), (-36.4, 5.4, 1.2), (-28.0, 22.6, 1.6), (-26.4, 27.6, 1.1), (-44, 27, 2.0), (-36, -26.4, 1.8),
              (28.6, 12.4, 1.5), (27.0, 23.6, 1.7), (29.4, 3.8, 1.2), (37, 9.4, 1.5), (27.2, -18.6, 1.3), (30.8, 20.2, 1.1), (44, 26, 2.1), (27.4, -8.6, 1.0),
              (16.6, 27.4, 1.3), (23.0, 26.6, 1.6), (-8.2, 27.0, 1.2), (-2, 52.4, 1.2), (24.6, 52.6, 1.3), (-30, 50.4, 1.4)])
    masts = [pylon(-130, -110, 40, 0.9), pylon(-150, 20, 40, 1.5), pylon(-120, 130, 40, 2.1)]
    for first, second in zip(masts, masts[1:]):
        for start, end in zip(first, second):
            mesh.tube([start + (end - start) * t - np.array((0, 24 * t * (1 - t), 0)) for t in np.linspace(0, 1, 9)], 0.07, METAL, kit.BLACK, 3, 0.5)
    mesh.group = "map"


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    for part in (land, ramp, walls, cover, starts, damage):
        part()
    plan.joints()
    weather()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 20)
        return
    border()
    surroundings()
    plan.finish(folder, rays, large=1.36, narrow=8.0, amount=0.008, high=0.012)


if __name__ == "__main__":
    main()
