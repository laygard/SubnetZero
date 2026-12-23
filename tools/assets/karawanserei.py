"""Builds the map "Karawanserei": a small desert town around an old inn for caravans.

Usage: python karawanserei.py <mods/base> [rays] [--plan picture.png]
Layout: attackers come from the lorry yard in the east, defenders from the upper town in the west.
Target A is the courtyard of the caravanserai in the north, with arcades, a dry well and a roof terrace. It has four entrances:
the great portal to the bazaar, the stables in the east, a vaulted passage in the west and stairs over the roof.
Target B is the sunken court of the cistern in the south, below its wind towers. Three ways connect everything: the lane behind the
inn in the north, the bazaar street in the middle, and the dry river bed with its embankment in the south.
"""
import math
import sys

import numpy as np

import map_kit as kit
from map_kit import CONCRETE, METAL, WOOD, Face, around, ground, line, mesh, random, shade
from map_plan import Plan
from geometry import unit
from map_finish import Weather, fractal, landscape, mix, rock_table
from map_scenery import PAVING, RUBBLE, SAND, STUCCO, TILES, TIMBER, arch, bench, cloth, dome, palm

MUD, PALE, ROSE, OCHRE = (222, 184, 136), (238, 214, 176), (214, 160, 124), (208, 162, 104)
BEAM, TURQUOISE, INDIGO, SAFFRON, CRIMSON = (236, 200, 164), (110, 214, 208), (110, 136, 206), (240, 186, 84), (206, 84, 72)
STONE = (255, 238, 208)
A, B = (-5, -14.5), (-9.5, 17.5)
plan = Plan("karawanserei", 40, 30, 13)
solids = []


def land():
    bank = (STUCCO, shade(MUD, 0.86))
    plan.ground([
        (-40, -30, 40, 30, 0, SAND, (255, 250, 238), bank),
        (-30, -4.5, 31, 0.8, 0, PAVING, STONE), (-11, -4.5, 9, 9, 0, PAVING, STONE), (-13.5, -19.5, 3.5, -9.5, 0, PAVING, shade(STONE, 0.97)), (-6.5, -9.5, -3.5, -4.5, 0, PAVING, STONE),
        (4, -19.2, 7.6, -9.8, 0, SAND, (232, 214, 184)), (-18, -13, -13.5, -11, 0, PAVING, STONE), (12.4, 1.4, 18.6, 8.6, 0, PAVING, PALE),
        (-4, 15, 33, 25.5, -1.0, SAND, (242, 228, 204), bank), (-19, 11.5, -4, 25.5, -1.0, PAVING, STONE, bank),
    ])
    # Ways down to the cistern and into the river bed
    plan.stairs(-12, 11.5, -5, 13.5, -1.0, 0, "-z", PAVING, STONE)
    plan.stairs(-19, 13, -17, 17, -1.0, 0, "-x", PAVING, STONE)
    plan.stairs(30, 17.5, 33, 22.5, -1.0, 0, "+x", PAVING, STONE, rise=0.17)
    plan.stairs(9, 15, 13, 17, -1.0, 0, "-z", PAVING, STONE)
    for x, z, size in ((-20, -2, 4), (18, -2, 3.6), (-4, 2.4, 3.4), (-9, 7, 3), (3, -14, 3), (-11, -17, 3), (-10, 20, 4), (24, -6, 4), (12, 20, 4), (-26, 14, 4), (34, 2, 4)):
        ground("grime", x, z, size, size, random.uniform(0, 360), -1.0 if z > 15 and -19 < x < 33 else 0, alpha=0.55)
    for x, z, size, yaw in ((-6, -2, 2.4, 0), (22, -1.8, 2.6, 60), (-9, -12, 2.4, 20), (-8, 16, 2.6, 90), (-24, -1.6, 2.2, 0)):
        ground("crack", x, z, size, size, yaw, -1.0 if z > 15 else 0, alpha=0.8)
    for x, z, length, yaw in ((34, -8, 9, 88), (35, 6, 8, 95), (24, -26, 9, 4), (10, -26.6, 8, 178), (-30, 12, 7, 80)):
        ground("tyres", x, z, length, 1.9, yaw, alpha=0.7)


# ---------- Parts of houses ----------

def beams(face, y, count=None, size=0.13, out=0.12):
    """Ends of the roof beams that look out of the wall."""
    length = face.end - face.start
    for i in range(count or max(2, round(length / 0.95))):
        a = face.start + (i + 0.5) * length / (count or max(2, round(length / 0.95))) + random.uniform(-0.05, 0.05)
        far = out if y - face.bottom < 3.1 else random.uniform(0.25, 0.42)
        mesh.rod(face.point(a, y, -0.05), face.point(a, y + random.uniform(-0.02, 0.02), far), size / 2, WOOD, shade(BEAM, random.uniform(0.8, 1.1)), 6)


def lattice(face, a, y, width=0.8, height=1.0, tint=BEAM, back=0.0):
    """Small window with a wooden grid in front of the dark."""
    face.box(a - width / 2 - 0.08, y - 0.08, a + width / 2 + 0.08, y + height + 0.08, -0.02 + back, 0.05 + back, WOOD, shade(tint, 0.85), 0)
    face.box(a - width / 2, y, a + width / 2, y + height, 0.03 + back, 0.055 + back, METAL, (24, 20, 18), 0)
    for i in range(1, 5):
        p = a - width / 2 + width * i / 5
        face.box(p - 0.014, y, p + 0.014, y + height, 0.05 + back, 0.075 + back, WOOD, tint, 0)
    for i in range(1, 6):
        q = y + height * i / 6
        face.box(a - width / 2, q - 0.014, a + width / 2, q + 0.014, 0.05 + back, 0.08 + back, WOOD, tint, 0)
    face.decal("leak_2", a, y - 0.5, width, 0.8, alpha=0.5, out=0.005)


def closed_door(face, a, width=1.1, height=2.1, tint=TURQUOISE, base=0.0):
    face.box(a - width / 2 - 0.14, base, a + width / 2 + 0.14, base + height + 0.16, -0.04, 0.05, WOOD, shade(BEAM, 0.9), 0.01)
    for i in range(6):
        p, q = a - width / 2 + width * i / 6, a - width / 2 + width * (i + 1) / 6
        face.box(p + 0.006, base + 0.02, q - 0.006, base + height, 0.04, 0.075, WOOD, shade(tint, random.uniform(0.82, 1.05)), 0)
    for y in (0.35, height - 0.35):
        face.box(a - width / 2, base + y - 0.05, a + width / 2, base + y + 0.05, 0.07, 0.095, METAL, (92, 78, 60), 0)
        for i in range(5):
            mesh.lathe(face.point(a - width / 2 + width * (i + 0.5) / 5, base + y, 0.09), face.normal, [(0, 0.022), (0.02, 0.005)], METAL, (140, 116, 76), 6)
    face.dirt(a - width / 2, a + width / 2, base, 0.4, 0.8, 0.078)


def house(x0, z0, x1, z1, height, tint=MUD, base=0.0, doors=(), windows=(), crown=True, sides="-x+x-z+z"):
    """Closed house of mud brick. doors: (side, along, color). windows: (side, along, height above the base)."""
    low, high = np.array((x0, base, z0), dtype=float), np.array((x1, base + height, z1), dtype=float)
    plan.solid(low, high, STUCCO, tint, 0.05, 0.95, skip=("-y",))
    for face in around(low, high):
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        if name not in sides:
            continue
        beams(face, base + height - 0.55)
        face.dirt(face.start, face.end, base, 0.7, 0.75)
        for _ in range(round((face.end - face.start) / 2.4)):
            face.decal(str(random.choice(["leak_1", "leak_2"])), random.uniform(face.start + 0.4, face.end - 0.4), base + height - 0.85, random.uniform(0.6, 1.3), 1.5, alpha=random.uniform(0.25, 0.55), out=0.004)
        if random.random() < 0.6:
            face.decal("crack", random.uniform(face.start + 1, face.end - 1), base + random.uniform(1.2, height - 1.4), 2, 2, alpha=0.7, out=0.005)
        # Places where the plaster is gone and the bricks show
        for _ in range(round((face.end - face.start) / 5)):
            a, y = random.uniform(face.start + 0.9, face.end - 0.9), base + random.uniform(0.5, height - 1.2)
            for row in range(4):
                for k in range(3 - row % 2):
                    p = a + (k - 1 + 0.5 * (row % 2)) * 0.36 + random.uniform(-0.03, 0.03)
                    face.box(p - 0.16, y + row * 0.13, p + 0.16, y + row * 0.13 + 0.11, -0.01, 0.012, STUCCO, shade(tint, random.uniform(0.66, 0.8)), 0)
        if crown:
            # Low parapet with small steps at the corners
            face.box(face.start + 0.02, base + height - 0.02, face.end - 0.02, base + height + 0.35, -0.3, -0.02, STUCCO, shade(tint, 0.97), 0.04, 1.5)
            for a in (face.start + 0.3, face.end - 0.3):
                face.box(a - 0.26, base + height + 0.3, a + 0.26, base + height + 0.75, -0.3, -0.03, STUCCO, shade(tint, 0.98), 0.05)
        for side, along, color in doors:
            if side == name:
                closed_door(face, along, tint=color, base=base)
        for side, along, y in windows:
            if side == name:
                lattice(face, along, base + y)
    solids.append((low, high))


def wind_tower(x, z, width, height, base, tint=MUD):
    """Tower that catches the wind: slender slots on all sides near its top."""
    half = width / 2
    plan.solid((x - half, base, z - half), (x + half, base + height, z + half), STUCCO, tint, 0.05, 0.95, skip=("-y",))
    for face in around(np.array((x - half, base, z - half)), np.array((x + half, base + height, z + half))):
        top = base + height
        for i in range(4):
            a = face.start + 0.28 + i * (width - 0.56) / 3
            face.box(a - 0.09, top - 2.5, a + 0.09, top - 0.55, -0.02, 0.008, METAL, (30, 24, 20), 0)
        for i in range(5):
            a = face.start + 0.1 + i * (width - 0.2) / 4
            face.box(a - 0.08, top - 2.7, a + 0.08, top - 0.4, -0.02, 0.09, STUCCO, shade(tint, 0.94), 0.02)
        for y in (top - 2.8, top - 0.42):
            face.box(face.start - 0.1, y, face.end + 0.1, y + 0.16, -0.1, 0.13, STUCCO, shade(tint, 1.02), 0.03)
        for y in [v for v in (top - 3.6, top - 5.0) if v > 3.5]:
            for i in range(2):
                a = face.start + (i + 0.5) * width / 2
                mesh.rod(face.point(a, y, 0), face.point(a, y, 0.5), 0.05, WOOD, BEAM, 7)
        face.dirt(face.start, face.end, base, 0.6, 0.7)


def low_wall(x0, z0, x1, z1, height, base=0.0, tint=MUD):
    plan.solid((x0, base, z0), (x1, base + height, z1), STUCCO, tint, 0.06, 0.6, skip=("-y",))
    for face in around(np.array((x0, base, z0)), np.array((x1, base + height, z1))):
        face.dirt(face.start, face.end, base, min(0.5, height * 0.6), 0.8)


def crate(x, z, size, base=0.0, tone=1.0):
    half = size / 2
    low, high = np.array((x - half, base, z - half)), np.array((x + half, base + size, z + half))
    plan.hidden(low, high, WOOD)
    kit.wooden_crate(low, high, shade((236, 214, 186), tone), braces=size > 1)


def lamp(x, y, z):
    """Lantern of brass."""
    mesh.lathe((x, y, z), (0, -1, 0), [(0, 0.01), (0.12, 0.05), (0.16, 0.12), (0.18, 0.12)], METAL, (150, 120, 70), 8)
    mesh.lathe((x, y - 0.18, z), (0, -1, 0), [(0, 0.09), (0.2, 0.09)], "lamp", (255, 255, 255), 8)
    mesh.lathe((x, y - 0.38, z), (0, -1, 0), [(0, 0.12), (0.04, 0.12), (0.12, 0.03)], METAL, (150, 120, 70), 8)


# ---------- The caravanserai ----------

def inn():
    """Four wings around a courtyard."""
    x0, x1, z0, z1, h = -18, 8, -24, -5, 3.0
    # The other wings are too high to climb from the terrace.
    wing = 5.2
    cx0, cx1, cz0, cz1 = -13.5, 3.5, -19.5, -9.5
    wall = PALE
    # South wing with the great portal
    plan.solid((x0, 0, cz1 + 1.4), (-8.5, wing, z1), STUCCO, wall, 0.04, skip=("-y",))
    plan.solid((-1.5, 0, cz1 + 1.4), (x1, wing, z1), STUCCO, wall, 0.04, skip=("-y",))
    for p, q in ((-8.5, -6.5), (-3.5, -1.5)):
        plan.solid((p, 0, cz1), (q, 6.4, z1 + 0.5), STUCCO, shade(wall, 0.98), 0.04, skip=("-y",))
    plan.solid((-6.5, 3.4, cz1), (-3.5, 6.4, z1 + 0.5), STUCCO, shade(wall, 0.98), 0.02)
    for d0, d1 in ((cz1, cz1 + 0.6), (z1 - 0.1, z1 + 0.5)):
        arch(plan, 0, -6.5, -3.5, 2.1, 3.4, d0, d1, STUCCO, shade(wall, 0.98))
    # Arcades: niches between pillars on the south and west side of the courtyard
    arcade((cx0, cx1), cz1, 1.4, wing, "south", wall, [(-8.5, -1.5)])
    plan.solid((x0, 0, cz0), (cx0 - 1.4, wing, -13), STUCCO, wall, 0.04, skip=("-y",))
    plan.solid((x0, 0, z0), (cx0 - 1.4, h, cz0), STUCCO, wall, 0.04, skip=("-y",))
    plan.solid((x0, 0, -11), (cx0 - 1.4, wing, cz1 + 1.4), STUCCO, wall, 0.04, skip=("-y",))
    plan.solid((x0, 2.6, -13), (cx0 - 1.4, wing, -11), STUCCO, wall, 0.02)
    for d0, d1 in ((x0, x0 + 0.5), (-15.4, cx0 - 1.4)):
        arch(plan, 2, -13, -11, 1.7, 2.6, d0, d1, STUCCO, wall)
    arcade((cz0, cz1), cx0, 1.4, wing, "west", wall, [(-13, -11)])
    # North wing: a terrace on its roof
    plan.solid((cx0 - 1.4, 0, z0), (x1, h, cz0), STUCCO, wall, 0.04, skip=("-y",))
    ground("grime", -6, -21.6, 4, 3, 0, h, alpha=0.6)
    parapets = [((-13.5, cz0 - 0.3), (-10, cz0)), ((-8, cz0 - 0.3), (-3.4, cz0)), ((-2, cz0 - 0.3), (0.4, cz0)), ((x0, z0), (x1, z0 + 0.3)), ((x1 - 0.3, z0 + 0.3), (x1, cz0)), ]
    for (a, b), (c, d) in parapets:
        plan.solid((a, h, b), (c, h + 0.95, d), STUCCO, shade(wall, 0.98), 0.05, 1.0, skip=("-y",))
    plan.solid((3.5, h, cz0 - 0.3), (x1 - 0.3, wing, cz0), STUCCO, shade(wall, 0.98), 0.05, 1.0, skip=("-y",))
    # Stairs from the courtyard and from the western lane
    plan.stairs(-3.4, cz0, 1.7, cz0 + 1.5, 0, h, "+x", PAVING, STONE)
    plan.solid((1.7, 0, cz0), (cx1, h, cz0 + 1.5), STUCCO, wall, 0.03, skip=("-y",))
    plan.solid((3.2, h, cz0), (cx1, wing, cz0 + 1.5), STUCCO, wall, 0.05, skip=("-y",))
    plan.solid((1.7, h, cz0 + 1.2), (3.2, h + 0.95, cz0 + 1.5), STUCCO, wall, 0.05, skip=("-y",))
    plan.stairs(-19.6, -22.4, x0, -17, 0, h, "-z", PAVING, STONE)
    plan.solid((-19.6, 0, z0), (x0, h, -22.4), STUCCO, wall, 0.03, skip=("-y",))
    plan.solid((-19.6, h, z0), (x0, h + 0.95, z0 + 0.3), STUCCO, wall, 0.05, skip=("-y",))
    plan.solid((-19.9, 0, z0), (-19.6, h + 0.95, -21), STUCCO, wall, 0.05, skip=("-y",))
    # Stables in the east wing
    plan.wall(x1 - 0.4, cz0, x1, cz1 + 1.4, 0, h, STUCCO, wall, [(-18, -16, 0, 2.4), (-13.6, -12.6, 1.5, 2.3)], 0.02)
    plan.wall(cx1, cz0, cx1 + 0.4, cz1 + 1.4, 0, h, STUCCO, wall, [(-13, -11, 0, 2.4), (-16.6, -15.4, 1.4, 2.3)], 0.02)
    for p, q in ((cz0, -17), (-15.6, -13.6), (-12.2, cz1 + 1.4)):
        plan.solid((cx1, h, p), (x1, h + 0.25, q), STUCCO, shade(wall, 0.95), 0.01)
    for z in np.arange(-19, -8.4, 0.75):
        if -17.1 < z < -15.5 or -13.7 < z < -12.1:
            continue  # open to the sky
        mesh.rod((cx1 + 0.3, h - 0.05, z), (x1 - 0.3, h - 0.05, z), 0.07, WOOD, shade(BEAM, random.uniform(0.85, 1.1)), 8, False)
    for a, b in ((-15.6, -12.4), (-11.4, -9)):
        plan.solid((6.8, 0, a), (7.6, 0.75, b), STUCCO, shade(MUD, 0.9), 0.04, 0.8)
        mesh.box((6.92, 0.6, a + 0.12), (7.5, 0.765, b - 0.12), SAND, (222, 196, 120), 0)
    for z in (-14.2, -10.4):
        plan.solid((5.0, 0, z - 0.14), (5.28, h, z + 0.14), WOOD, BEAM, 0.02)
    # Outside: buttresses at the back and in the west, windows high above
    for face, places in ((Face(np.array((x0, 0, z0)), np.array((x1, h, z1)), "-z"), np.arange(-15, 7, 4.2)), (Face(np.array((x0, 0, z0)), np.array((x1, h, z1)), "+z"), (-16, -12, 1.5, 5))):
        for a in places:
            lattice(face, a, 1.6, 0.6, 0.8)
        face.dirt(face.start, -8.6 if face.sign > 0 else face.end, 0, 0.7, 0.7)
        beams(face, h - 0.25 + (1.1 if face.sign > 0 else 0))
    for z in (-15.6, -9.2):
        lattice(Face(np.array((x0, 0, z0)), np.array((x1, h, z1)), "-x"), z, 1.6, 0.6, 0.8)
    portal()
    well()


def arcade(span, edge, depth, height, side, wall, gaps):
    """Row of niches with pointed arches. The wing behind it is closed."""
    axis = 0 if side == "south" else 2
    p, q = (edge, edge + depth) if side == "south" else (edge - depth, edge)
    pier, front = 0.55, (p, p + 0.55) if side == "south" else (q - 0.55, q)
    spans, start = [], span[0]
    for a, b in gaps:
        spans.append((start, a))
        start = b
    spans.append((start, span[1]))
    if side == "west":
        # The passage goes through the arcade
        spans = [(span[0], -13), (-11, span[1])]
    for a, b in spans:
        count = max(1, round((b - a - pier) / 2.9))
        pitch = (b - a - pier) / count

        def put(low_a, low_y, low_d, high_a, high_y, high_d, tint=wall, bevel=0.03):
            low, high = ((low_a, low_y, low_d), (high_a, high_y, high_d)) if axis == 0 else ((low_d, low_y, low_a), (high_d, high_y, high_a))
            plan.solid(low, high, STUCCO, tint, bevel, 0.9)

        for i in range(count + 1):
            put(a + i * pitch, 0, front[0], a + i * pitch + pier, height, front[1])
        for i in range(count):
            m, n = a + i * pitch + pier, a + (i + 1) * pitch
            put(m, 2.7, front[0], n, height, front[1], bevel=0)
            arch(kit_plan(), axis, m, n, 1.75, 2.7, front[0], front[1], STUCCO, wall)
        # Ceiling of the niches
        inner = (front[1], q) if side == "south" else (p, front[0])
        put(a, 2.7, inner[0], b, height, inner[1], shade(wall, 0.92), 0)


def kit_plan():
    return plan


def portal():
    """Colored tiles around the great arch, the landmark of the town."""
    face = Face(np.array((-8.5, 0, -9.5)), np.array((-1.5, 6.4, -4.5)), "+z")
    for a, b, c, d in ((-8.3, 0.5, -7.9, 6.0), (-2.1, 0.5, -1.7, 6.0), (-7.9, 5.6, -2.1, 6.0), (-6.95, 0.5, -6.7, 4.0), (-3.3, 0.5, -3.05, 4.0), (-6.7, 3.75, -3.3, 4.0)):
        face.box(a, b, c, d, -0.01, 0.03, TILES, TURQUOISE, 0, 1.2)
    # Star pattern of tiles above the arch
    for i in range(7):
        for k in range(2):
            a, y = -7.55 + i * 0.85, 4.4 + k * 0.75
            for turn in (0, math.pi / 4):
                corner = [(math.cos(turn + j * math.pi / 2) * 0.27, math.sin(turn + j * math.pi / 2) * 0.27) for j in range(4)]
                points = [face.point(a + u, y + v, 0.012 + 0.004 * (turn > 0)) for u, v in corner]
                mesh.add(TILES, points, [face.normal] * 4, [[0, 1, 2], [0, 2, 3]], (INDIGO, SAFFRON)[(i + k) % 2])
            mesh.lathe(face.point(a, y, 0.01), face.normal, [(0, 0.09), (0.02, 0.05)], TILES, (244, 238, 222), 10)
    for side in ("-x", "+x"):
        inner = Face(np.array((-3.5, 0, -9.5)), np.array((-6.5, 3.4, -4.5)), side)
        for y in (0.9,):
            plan_x = -6.5 if side == "+x" else -3.5
            inner.plane = plan_x
            inner.box(-9.3, y, -4.7, y + 0.18, -0.01, 0.025, TILES, INDIGO, 0, 1.2)
    for x in (-8.2, -1.8):
        mesh.box((x - 0.35, 6.4, -9.4), (x + 0.35, 7.0, -4.6), STUCCO, PALE, 0.08, 1.2)
        dome(x, -5.2, 7.0, 0.42, TILES, TURQUOISE, 1.1)
    mesh.box((-8.5, 6.38, -5.0), (-1.5, 6.75, -4.55), STUCCO, PALE, 0.05, 1.2)
    # Wings of the wooden gate stand open against the walls of the passage.
    for x, s in ((-6.49, 1), (-3.51, -1)):
        for i in range(6):
            mesh.box((x, 0.06, -7.6 + i * 0.22), (x + s * 0.06, 2.5, -7.4 + i * 0.22), WOOD, shade(BEAM, random.uniform(0.8, 1.05)), 0)
    lamp(-5, 3.38, -7)
    plan.hidden((-5.12, 2.86, -7.12), (-4.88, 3.4, -6.88), "round")


def well():
    """Dry well with its wooden frame. It is the cover next to the middle of target A."""
    x, z = A[0] + 2.4, A[1] - 1.6
    plan.solid((x - 1.1, 0, z - 1.1), (x + 1.1, 0.85, z + 1.1), RUBBLE, STONE, 0.06, 0.6, skip=("-y",))
    mesh.box((x - 0.7, 0.8, z - 0.7), (x + 0.7, 0.858, z + 0.7), METAL, (20, 17, 14), 0)
    for i in range(7):
        mesh.box((x - 0.78, 0.86, z - 0.75 + i * 0.22), (x + 0.78, 0.89, z - 0.6 + i * 0.22), WOOD, shade(BEAM, random.uniform(0.8, 1.1)), 0)
    for s in (-1, 1):
        plan.solid((x + s * 0.95 - 0.08, 0.85, z - 0.08), (x + s * 0.95 + 0.08, 2.6, z + 0.08), WOOD, BEAM, 0.015)
    plan.solid((x - 1.15, 2.5, z - 0.07), (x + 1.15, 2.64, z + 0.07), WOOD, BEAM, 0.015)
    plan.hidden((x - 0.35, 2.23, z - 0.13), (x + 0.35, 2.5, z + 0.13), "round")
    mesh.lathe((x - 0.35, 2.36, z), (1, 0, 0), [(0, 0.13), (0.03, 0.13), (0.03, 0.08), (0.67, 0.08), (0.67, 0.13), (0.7, 0.13)], WOOD, (176, 146, 110), 12)


# ---------- Bazaar, cistern, river bed ----------

def stall(x0, z0, x1, z1, wares, tint, second, front="+z", height=2.5):
    """Table of a trader with a cloth roof on four posts."""
    plan.solid((x0, 0, z0), (x1, 0.9, z1), WOOD, (206, 176, 142), 0.012, 1.0)
    for x in (x0 + 0.05, x1 - 0.05):
        for z in (z0 + 0.05, z1 - 0.05):
            plan.solid((x - 0.05, 0.9, z - 0.05), (x + 0.05, height, z + 0.05), WOOD, BEAM, 0)
    plan.hidden((x0 - 0.1, height - 0.2, z0 - 0.1), (x1 + 0.1, height + 0.08, z1 + 0.1), "canopy")
    cloth([(x0 - 0.1, height, z0 - 0.1), (x1 + 0.1, height, z0 - 0.1), (x1 + 0.1, height, z1 + 0.1), (x0 - 0.1, height, z1 + 0.1)], tint, second, 0.14, stripes=max(3, round((x1 - x0) * 1.6)))
    low, high = np.array((x0, 0, z0)), np.array((x1, 0.9, z1))
    for face in around(low, high):
        if face.end - face.start > 1.2:
            for i in range(round((face.end - face.start) / 0.3)):
                a = face.start + 0.15 + i * 0.3
                face.box(a - 0.14, 0.06, a + 0.14, 0.84, 0, 0.012, "cloth", shade(tint if i % 2 else second, 0.92), 0)
    # Goods in flat baskets, fixed to the table
    count = max(2, round((x1 - x0) / 0.62)) if x1 - x0 > z1 - z0 else max(2, round((z1 - z0) / 0.62))
    for i in range(count):
        share = (i + 0.5) / count
        x, z = (x0 + (x1 - x0) * share, (z0 + z1) / 2) if x1 - x0 > z1 - z0 else ((x0 + x1) / 2, z0 + (z1 - z0) * share)
        mesh.lathe((x, 0.9, z), (0, 1, 0), [(0, 0.2), (0.09, 0.25), (0.09, 0.23)], WOOD, (196, 160, 110), 14)
        mesh.lathe((x, 0.96, z), (0, 1, 0), [(0, 0.22), (0.03, 0.17), (0.065, 0.08), (0.075, 0.01)], SAND, wares[i % len(wares)], 14)


def bazaar():
    spices = ((214, 110, 40), (188, 52, 40), (232, 188, 70), (126, 140, 66), (150, 96, 60))
    fruit = ((224, 138, 50), (150, 168, 70), (176, 54, 60), (226, 196, 92))
    stall(10.5, -4.4, 13.3, -3.4, spices, CRIMSON, (238, 226, 200))
    stall(17.5, -0.2, 20.5, 0.8, fruit, SAFFRON, (238, 226, 200))
    stall(22.0, -4.4, 24.6, -3.4, fruit, INDIGO, (238, 226, 200))
    stall(-14.4, -0.2, -11.6, 0.8, spices, TURQUOISE, (238, 226, 200))
    stall(-22.5, -4.4, -19.8, -3.4, fruit, CRIMSON, SAFFRON)
    stall(-26, -0.2, -23.4, 0.8, spices, INDIGO, (238, 226, 200))
    # Two gates across the street stand apart, so nobody can look along all of it.
    for x, p, q in ((8.5, -1.6, 0.9), (-11.5, -4.5, -2.0)):
        plan.wall(x - 0.35, -5, x + 0.35, 1.6 if x > 0 else 1, 0, 4.2, STUCCO, ROSE, [(p, q, 0, 3.0)], 0.04)
        arch(plan, 2, p, q, 1.9, 3.0, x - 0.35, x + 0.35, STUCCO, ROSE)
        for face in (Face(np.array((x - 0.35, 0, -5)), np.array((x + 0.35, 4.2, 1.0)), "-x"), Face(np.array((x - 0.35, 0, -5)), np.array((x + 0.35, 4.2, 1.0)), "+x")):
            face.box(p - 0.32, 0.4, p - 0.12, 3.35, -0.01, 0.025, TILES, INDIGO, 0, 1.2)
            face.box(q + 0.12, 0.4, q + 0.32, 3.35, -0.01, 0.025, TILES, INDIGO, 0, 1.2) if q < 0.7 else None
            face.box(-4.9, 3.35, 0.95, 3.55, -0.01, 0.025, TILES, INDIGO, 0, 1.2)
    # Cloth over the street, high above everybody
    for x0, x1, a, b, tint, second in ((9.4, 13.6, 4.5, 4.9, CRIMSON, None), (14.2, 18.4, 4.9, 4.5, (232, 214, 178), None), (19.4, 23.4, 4.6, 5.0, INDIGO, None), (24.4, 28, 4.9, 4.5, SAFFRON, (236, 224, 198)),
                                       (-16.6, -12.8, 4.5, 4.8, SAFFRON, None), (-21.6, -17.6, 4.8, 4.5, TURQUOISE, None), (-27.4, -23, 4.6, 4.9, (232, 214, 178), CRIMSON)):
        south = 1.0
        cloth([(x0, a, -4.9), (x1, b, -4.9), (x1, a, south), (x0, b, south)], tint, second, 0.55)
        for x, y in ((x0, a), (x1, b)):
            mesh.tube([(x, y + 0.02, -5.0), (x, y - 0.1, -2), (x, (a + b) / 2 + 0.02, south + 0.1)], 0.014, METAL, (120, 100, 76), 4)
    # The house with the dovecote stands in the middle of the square and closes the long view.
    house(-1.5, 1, 4, 6.5, 4.4, ROSE, doors=(("-z", 1.2, INDIGO),), windows=(("-z", -0.5, 2.4), ("-z", 3, 2.4), ("+z", 1.2, 2.2), ("-x", 3.8, 2.2), ("+x", 3.8, 2.2)))
    mesh.lathe((1.2, 4.4, 3.8), (0, 1, 0), [(0, 1.5), (3.2, 1.25), (3.2, 1.4), (3.4, 1.4)], STUCCO, PALE, 18)
    dome(1.2, 3.8, 7.75, 1.3, STUCCO, PALE, 0.7)
    for ring in range(4):
        for i in range(12):
            t = i * math.pi / 6 + ring * 0.26
            radius = 1.5 - 0.078 * (0.5 + ring * 0.7) + 0.005
            p = np.array((1.2 + math.cos(t) * radius, 4.9 + ring * 0.7, 3.8 + math.sin(t) * radius))
            mesh.lathe(p, (math.cos(t), 0, math.sin(t)), [(0, 0.11), (0.012, 0.11)], METAL, (34, 28, 24), 8)
            mesh.rod(p - (0, 0.17, 0), p + np.array((math.cos(t) * 0.16, -0.17, math.sin(t) * 0.16)), 0.018, WOOD, BEAM, 5)
    # Teahouse: a room one can walk through from the bazaar to the embankment
    tea = (240, 218, 182)
    plan.wall(12, 1, 19, 1.4, 0, 3.2, STUCCO, tea, [(14.6, 16.4, 0, 2.3), (12.7, 13.8, 1.0, 2.1), (17.2, 18.3, 1.0, 2.1)], 0.02)
    plan.wall(12, 8.6, 19, 9, 0, 3.2, STUCCO, tea, [(12.8, 14.2, 0, 2.3), (16, 17.6, 1.0, 2.1)], 0.02)
    plan.wall(12, 1.4, 12.4, 8.6, 0, 3.2, STUCCO, tea, [(4, 5.4, 1.0, 2.1)], 0.02)
    plan.solid((18.6, 0, 1.4), (19, 3.2, 8.6), STUCCO, tea, 0.02)
    for a, b, c, d in ((12, 1, 19, 3.4), (12, 6.4, 19, 9), (12, 3.4, 14, 6.4), (17, 3.4, 19, 6.4)):
        plan.solid((a, 3.2, b), (c, 3.5, d), STUCCO, shade(tea, 0.95), 0.01)
    for x in np.arange(12.8, 18.6, 0.8):
        for z0, z1 in ((1.3, 3.4), (6.4, 8.7)):
            mesh.rod((x, 3.12, z0), (x, 3.12, z1), 0.07, WOOD, shade(BEAM, random.uniform(0.85, 1.1)), 8, False)
    plan.solid((17.6, 0, 2.2), (18.6, 0.5, 7.8), STUCCO, shade(MUD, 0.95), 0.03)
    mesh.box((17.62, 0.5, 2.25), (18.58, 0.58, 7.75), "cloth", CRIMSON, 0.03, 0.8)
    plan.solid((15.6, 0, 5.4), (16.6, 0.42, 6.4), WOOD, (176, 132, 96), 0.02)
    for face, places in ((Face(np.array((12, 0, 1)), np.array((19, 3.2, 9)), "-z"), (15.5,)), (Face(np.array((12, 0, 1)), np.array((19, 3.2, 9)), "+z"), (13.5,))):
        for a in places:
            for p in (a - 0.98, a + 0.86) if face.sign < 0 else (a - 0.78, a + 0.68):
                face.box(p, 0, p + 0.12, 2.42, -0.03, 0.04, WOOD, TURQUOISE, 0)
            face.box(a - 1.0, 2.3, a + 1.0, 2.44, -0.03, 0.05, WOOD, TURQUOISE, 0)
        beams(face, 2.85)
        face.dirt(12, 12.7, 0, 0.6, 0.7)
    house(19, 1, 28, 9, 4.2, MUD, doors=(("-z", 21.4, CRIMSON), ("+z", 24, TURQUOISE)), windows=(("-z", 24, 1.9), ("-z", 26.4, 1.9), ("+z", 21, 1.8), ("+z", 26.4, 1.8), ("+x", 3.4, 1.9), ("+x", 6.6, 1.9)))
    house(-29, 1, -12, 8.6, 4.0, OCHRE, doors=(("-z", -18, INDIGO), ("+z", -24, TURQUOISE), ("+x", 5, CRIMSON)), windows=(("-z", -27, 1.9), ("-z", -21, 1.9), ("-z", -15.6, 1.9), ("+z", -27, 1.8), ("+z", -20, 1.8), ("+z", -15, 1.8), ("-x", 3.4, 1.9), ("-x", 6.4, 1.9)))


def cistern():
    """Sunken court: the domed cistern, two wind towers and a basin that has long been dry."""
    y = -1.0
    plan.solid((-19, y, 19.5), (-14.6, 2.2, 25.5), STUCCO, PALE, 0.05, skip=("-y",))
    dome(-16.8, 22.5, 2.15, 2.2, STUCCO, PALE, 0.85)
    for i in range(5):
        mesh.lathe((-16.8, 2.2 + i * 0.36, 22.5), (0, 1, 0), [(0, 2.2 * math.cos(i * 0.2) + 0.04), (0.08, 2.2 * math.cos(i * 0.2 + 0.04) + 0.04)], STUCCO, shade(PALE, 0.94), 24, False)
    front = Face(np.array((-19, y, 19.5)), np.array((-14.6, 2.2, 25.5)), "+x")
    closed_door(front, 22.5, 1.3, 2.2, TURQUOISE, y)
    front.box(21.4, y + 2.5, 23.6, y + 2.9, -0.01, 0.03, TILES, INDIGO, 0)
    front.dirt(19.5, 25.5, y, 0.7, 0.8)
    north = Face(np.array((-19, y, 19.5)), np.array((-14.6, 2.2, 25.5)), "-z")
    lattice(north, -16.8, y + 1.5, 0.9, 1.0)
    north.dirt(-19, -14.6, y, 0.7, 0.8)
    wind_tower(-15.6, 27, 2.2, 6.2, 2.6)
    wind_tower(-20.2, 20.6, 2.0, 7.6, 0, shade(MUD, 0.96))
    # Dry basin in the middle, a low wall and stone benches as cover
    x, z = B
    plan.solid((x - 1.4, y, z + 1.0), (x + 1.4, y + 0.7, z + 1.35), RUBBLE, STONE, 0.04, 0.7)
    plan.solid((x - 1.4, y, z - 1.35), (x + 1.4, y + 0.7, z - 1.0), RUBBLE, STONE, 0.04, 0.7)
    mesh.sheet((x - 1.05, y + 0.012, z + 1.0), (1, 0, 0), (0, 0, -1), 2.1, 2.0, TILES, TURQUOISE, 0.7)
    low_wall(-13.4, 14.6, -12.9, 17.4, 1.2, y, STONE)
    crate(-5.2, 21.6, 1.2, y)
    crate(-5.0, 14.4, 0.9, y, 0.9)
    # Wall between the court and the river bed with two openings
    plan.wall(-4.4, 11.5, -4, 25.5, y, 2.0, STUCCO, MUD, [(15.6, 18.4, 0, 3.0), (22, 24, 0, 2.5)], 0.03)
    arch(plan, 2, 22, 24, 0.7, 1.5, -4.4, -4, STUCCO, MUD)
    # Southern edge
    plan.solid((-24, 0, 25.5), (34, 2.6, 29.4), STUCCO, MUD, 0.04, 1.4, skip=("-y",))
    edge = Face(np.array((-24, 0, 25.5)), np.array((34, 2.6, 29.4)), "-z")
    beams(edge, 2.2, 30)
    low = Face(np.array((-19, y, 25.5)), np.array((33, 0, 26.1)), "-z")
    low.dirt(-14, 32, y, 0.7, 0.8)


def river_bed():
    """Dry river bed: boulders and the potter's workshop on its bank."""
    y = -1.0
    # Potter's workshop, open to both sides of the river bed
    x0, x1, z0, z1 = 0, 7, 18, 25.5
    clay = (226, 170, 124)
    plan.wall(x0, z0, x0 + 0.4, z1, y, 2.0, STUCCO, clay, [(20, 22, 0, 2.3), (23, 24.4, 1.1, 2.1)], 0.02)
    plan.wall(x1 - 0.4, z0, x1, z1, y, 2.0, STUCCO, clay, [(22.4, 24.4, 0, 2.3), (19.4, 21, 1.1, 2.1)], 0.02)
    plan.wall(x0 + 0.4, z0, x1 - 0.4, z0 + 0.4, y, 2.0, STUCCO, clay, [(2.2, 4.8, 1.0, 2.1)], 0.02)
    for a, b, c, d in ((x0, z0, x1, 20.4), (x0, 23.4, x1, z1), (x0, 20.4, 2, 23.4), (5, 20.4, x1, 23.4)):
        plan.solid((a, 2.0, b), (c, 2.3, d), STUCCO, shade(clay, 0.95), 0.01)
    for x in np.arange(0.8, 6.6, 0.8):
        for p, q in ((18.2, 20.4), (23.4, 25.4)):
            mesh.rod((x, 1.93, p), (x, 1.93, q), 0.07, WOOD, shade(BEAM, random.uniform(0.85, 1.1)), 8, False)
    plan.solid((3, y, 24.4), (5.4, y + 0.9, 25.5), STUCCO, shade(clay, 0.9), 0.04)
    kiln = Face(np.array((3, y, 24.4)), np.array((5.4, y + 0.9, 25.5)), "-z")
    kiln.box(3.8, y + 0.15, 4.6, y + 0.65, -0.02, 0.012, METAL, (26, 20, 18), 0)
    plan.solid((0.4, y, 18.4), (1.0, y + 1.6, 19.8), WOOD, (190, 156, 120), 0.012)
    shelf = Face(np.array((0.4, y, 18.4)), np.array((1.0, y + 1.6, 19.8)), "+x")
    for k in range(3):
        for i in range(3):
            c = shelf.point(18.7 + i * 0.4, y + 0.1 + k * 0.5, 0.0)
            mesh.lathe(c - np.array((0.02, 0, 0)), (0, 1, 0), [(0, 0.06), (0.1, 0.13), (0.22, 0.1), (0.3, 0.05), (0.34, 0.07)], STUCCO, shade(clay, 0.8 + 0.1 * ((i + k) % 3)), 12)
    # Boulders
    for x, z, w, d, h in ((9.6, 20.2, 1.6, 1.3, 1.1), (15, 23.2, 2.0, 1.6, 1.4), (18.4, 18.8, 1.5, 1.5, 1.2), (24.6, 21.2, 1.8, 1.4, 1.25), (27.6, 17.2, 1.4, 1.2, 1.0), (-1.4, 16.4, 1.3, 1.1, 0.9)):
        boulder(x, z, w, d, h, y)
    # Wooden steps up to the embankment
    plan.stairs(20, 15, 22, 17, y, 0.0, "-z", WOOD, (236, 204, 170))
    low_wall(3.2, 12.6, 7.4, 13.1, 1.1)
    low_wall(17.4, 13.4, 19.6, 13.9, 1.1)
    low_wall(25.4, 12.4, 25.9, 15, 1.1)
    # Edge of the embankment: a few stones, so that nobody walks over it by mistake
    for x in np.arange(-3, 31, 1.7):
        if 8.4 < x < 13.6 or 19.4 < x < 22.6:
            continue
        mesh.box((x - 0.24, -0.02, 14.72), (x + 0.24, 0.1, 14.98), PAVING, shade(STONE, random.uniform(0.85, 1)), 0.03)


def boulder(x, z, w, d, h, y=0.0):
    """Weathered rock with flat faces. It fills its box almost completely."""
    sides = 9
    turns = np.linspace(0, 2 * math.pi, sides + 1)[:-1] + random.uniform(-0.12, 0.12, sides)
    rings = []
    for share, size in ((-0.05, 1.0), (0.45, 1.02), (0.8, 0.9), (1.0, 0.62)):
        # Between a circle and a square, so that the corners of the box are not empty
        flat = (np.abs(np.cos(turns)) ** 5 + np.abs(np.sin(turns)) ** 5) ** (1 / 5)
        reach = size * random.uniform(0.92, 1.02, sides) / flat
        rings.append(np.stack([x + np.cos(turns) * reach * w / 2, y + h * (share + random.uniform(-0.05, 0.03, sides) * (0 < share < 1)), z + np.sin(turns) * reach * d / 2], 1))
    top = np.array((x + random.uniform(-0.1, 0.1), y + h * 1.0, z + random.uniform(-0.1, 0.1)))
    middle = np.array((x, y + h * 0.3, z))

    def facet(points):
        points = np.array(points)
        normal = unit(np.cross(points[1] - points[0], points[2] - points[0]))
        normal = normal if normal @ (points.mean(0) - middle) > 0 else -normal
        # A little rounding, so that the edges do not look like glass
        soft = [unit(normal * 1.6 + unit(p - middle)) for p in points]
        mesh.add(STUCCO, points, soft, [[0, 1, 2]], shade((196, 172, 140), random.uniform(0.92, 1.0)))

    for low, high in zip(rings, rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            facet([low[i], low[j], high[j]])
            facet([low[i], high[j], high[i]])
    for i in range(sides):
        facet([rings[-1][i], rings[-1][(i + 1) % sides], top])
    plan.hidden((x - w / 2, y, z - d / 2), (x + w / 2, y + h, z + d / 2), "round")


# ---------- Surroundings of the play area ----------

def lorry(x, z):
    """Old lorry without a maker, its load covered by a cloth. It fills its box."""
    body, rust = (112, 142, 134), (150, 96, 62)
    plan.hidden((x - 1.1, 0, z - 3.3), (x + 1.1, 2.5, z + 3.3), "round")
    mesh.box((x - 1.0, 0.55, z - 3.3), (x + 1.0, 0.75, z + 3.2), METAL, (58, 54, 50), 0.02, 1.2)
    # Cab and bonnet at the southern end
    mesh.box((x - 1.0, 0.7, z + 1.2), (x + 1.0, 1.5, z + 3.1), METAL, body, 0.1, 0.6)
    mesh.box((x - 0.96, 1.45, z + 1.1), (x + 0.96, 2.4, z + 2.3), METAL, body, 0.14, 0.6)
    for s in (-1, 1):
        side = Face(np.array((x - 0.96, 1.45, z + 1.1)), np.array((x + 0.96, 2.4, z + 2.3)), "+x" if s > 0 else "-x")
        side.flat(z + 1.3, 1.62, z + 2.1, 2.22, 0.008, "window", (110, 126, 130))
        mesh.box((x + s * 1.0 - 0.02, 0.85, z + 2.9), (x + s * 0.7, 1.15, z + 3.16), METAL, (206, 204, 190), 0.04)
    front = Face(np.array((x - 0.96, 1.45, z + 1.1)), np.array((x + 0.96, 2.4, z + 2.3)), "+z")
    front.flat(x - 0.8, 1.66, x + 0.8, 2.24, 0.008, "window", (110, 126, 130))
    grill = Face(np.array((x - 1.0, 0.7, z + 1.2)), np.array((x + 1.0, 1.5, z + 3.1)), "+z")
    grill.decal("louvre", x, 1.12, 1.0, 0.55, out=0.012)
    grill.box(x - 1.08, 0.5, x + 1.08, 0.68, -0.05, 0.16, METAL, (120, 112, 100), 0.02)
    # Wooden sides and the covered load
    mesh.box((x - 1.08, 0.78, z - 3.3), (x + 1.08, 0.86, z + 1.0), WOOD, BEAM, 0, 1)
    for s in (-1, 1):
        for i in range(3):
            mesh.box((x + s * 1.04 - 0.03, 0.9 + i * 0.22, z - 3.3), (x + s * 1.04 + 0.03, 1.08 + i * 0.22, z + 1.0), WOOD, shade((176, 134, 96), random.uniform(0.85, 1.05)), 0, 1.4)
    mesh.box((x - 0.98, 0.86, z - 3.22), (x + 0.98, 2.3, z + 0.94), "cloth", (178, 168, 128), 0.22, 0.5)
    for i in range(3):
        p = z - 2.6 + i * 1.4
        mesh.tube([(x - 1.0, 1.5, p), (x - 0.99, 2.2, p), (x - 0.75, 2.34, p), (x + 0.75, 2.34, p), (x + 0.99, 2.2, p), (x + 1.0, 1.5, p)], 0.016, METAL, (120, 100, 70), 5, 0.1)
    for s in (-1, 1):
        for p in (z + 2.35, z - 1.4, z - 2.4):
            mesh.lathe((x + s * 0.76, 0.46, p), (s, 0, 0), [(0, 0.3), (0.0, 0.46), (0.05, 0.47), (0.27, 0.47), (0.31, 0.42), (0.31, 0.25), (0.26, 0.22), (0.26, 0.04)], METAL, (44, 42, 40), 20, False)
            mesh.lathe((x + s * 0.98, 0.46, p), (s, 0, 0), [(0, 0.24), (0.05, 0.2), (0.07, 0.05)], METAL, rust, 12)
    side = Face(np.array((x - 1.0, 0.7, z + 1.2)), np.array((x + 1.0, 1.5, z + 3.1)), "+x")
    side.decal("rust_1", z + 2.4, 1.15, 0.7, 0.6, alpha=0.9, out=0.01)


def town():
    """Houses that shape the ways, and walls along the border."""
    # East: between the lorry yard and the inn
    house(14, -22, 28, -9.4, 4.6, MUD, doors=(("+z", 20, TURQUOISE), ("-x", -15, INDIGO), ("+x", -13, CRIMSON)),
          windows=(("+z", 16.4, 2.0), ("+z", 24.4, 2.0), ("-x", -19, 2.0), ("-x", -11.4, 2.0), ("-z", 17, 2.0), ("-z", 21, 2.0), ("-z", 25, 2.0), ("+x", -19, 2.0), ("+x", -16, 2.0)))
    house(17, -18.5, 23, -12.5, 3.0, PALE, 4.6, sides="-x+z+x")
    house(9, -9.4 + 0.0, 14, -5, 3.4, ROSE, doors=(("+z", 11.4, SAFFRON),), windows=(("-z", 11.6, 1.7), ("-x", -7.2, 1.7)))
    house(20, -9.4, 28, -5, 3.8, PALE, doors=(("+z", 26, INDIGO),), windows=(("+z", 21.6, 1.9), ("+z", 23.8, 1.9), ("-x", -7.4, 1.8), ("+x", -7.4, 1.8)))
    # The wall of the lorry yard with three exits
    for z0, z1 in ((-24.6, -9.4), (-5, -3.6), (1.2, 9)):
        plan.solid((28, 0, z0), (28.5, 2.6, z1), STUCCO, MUD, 0.05, skip=("-y",))
    for face, a, b in ((Face(np.array((28, 0, -24)), np.array((28.5, 2.6, 9)), "+x"), -24.6, -9.4), (Face(np.array((28, 0, -24)), np.array((28.5, 2.6, 9)), "+x"), 1.2, 9)):
        face.dirt(a, b, 0, 0.7, 0.8)
    lorry(37.4, -17)
    crate(29.4, -13.4, 1.2)
    crate(29.3, -12.2, 0.9)
    low_wall(31, 9.5, 35, 10, 1.1)
    # West: the upper town
    for z0, z1 in ((-24, -14.6), (-11.6, -5.2), (-0.6, 1), (8.6, 14)):
        plan.solid((-30, 0, z0), (-29.5, 2.6, z1), STUCCO, OCHRE, 0.05, skip=("-y",))
    house(-29.5, -24, -23.4, -15.4, 4.2, ROSE, doors=(("+x", -18, TURQUOISE),), windows=(("+x", -21.6, 1.9), ("+z", -26.4, 1.9), ("-z", -26.4, 1.9)))
    house(-29.5, -10, -22.6, -5, 3.6, PALE, doors=(("+z", -25, CRIMSON),), windows=(("+z", -28, 1.8), ("+x", -7.4, 1.8), ("-z", -26, 1.8)))
    crate(-21, -9.4, 1.2)
    crate(-20.2, -8.2, 0.9)
    low_wall(-24.4, 12, -21.6, 12.5, 1.1)
    house(-30, 18, -24, 25.5, 3.8, MUD, doors=(("-z", -27, INDIGO),), windows=(("-z", -25, 1.8), ("+x", 21, 1.8), ("-x", 21, 1.8)))
    # North lane: garden walls and trees keep the view short
    low_wall(10, -30, 10.5, -26.6, 2.4)
    low_wall(-4, -27.2, -3.5, -24, 2.4)
    low_wall(-14, -30, -13.5, -26.8, 2.4)
    crate(3, -29.2, 1.2)
    crate(22, -28.8, 1.8)
    # Cover in the courtyard and on the squares
    crate(-11.6, -11.2 - 6.9, 1.2)
    crate(1.8, -14.9, 1.2)
    low_wall(-9.6, -11.6, -7.2, -11.1, 1.0, 0, STONE)
    crate(-9.6, 3.4, 1.2)
    crate(7.6, 5.6, 1.2)
    crate(6.4, -4.1 + 8.6, 0.9)
    low_wall(8.6, 10.2, 9.1, 12.8, 1.1)
    crate(-17.8, 9.8, 1.2)
    bench(plan, 5.6, -4.6, 0)
    bench(plan, -10.4, -4.2, 0)
    # Border
    for low, high in (((-40, 0, -30), (40, 3.2, -29.6)), ((-40, 0, 29.4), (40, 3.2, 30)), ((-40, 0, -29.6), (-39.6, 3.2, 29.4)), ((39.6, 0, -29.6), (40, 3.2, 29.4))):
        plan.solid(low, high, STUCCO, shade(MUD, 0.97), 0.03, 1.0, skip=("-y",))
    for side, face in (("n", Face(np.array((-40, 0, -30)), np.array((40, 3.2, -29.6)), "+z")), ("w", Face(np.array((-40, 0, -29.6)), np.array((-39.6, 3.2, 29.4)), "+x")), ("e", Face(np.array((39.6, 0, -29.6)), np.array((40, 3.2, 29.4)), "-x"))):
        face.dirt(face.start, face.end, 0, 0.8, 0.8)
        for a in np.arange(face.start + 3, face.end - 2, 4.6):
            face.box(a - 0.3, 0, a + 0.3, 3.45, -0.1, 0.1, STUCCO, MUD, 0.05, 1.1)
        beams(face, 2.75, round((face.end - face.start) / 2.2))
    # Closed ground south of the river bed and beside the spawn
    house(-40 + 0.4, 14, -30, 29.4, 3.6, OCHRE, windows=(("-z", -36, 1.8),), doors=(("-z", -33, TURQUOISE),))
    house(34, 13, 39.6, 29.4, 4.0, MUD, windows=(("-z", 36.4, 1.9),), doors=(("-x", 16, CRIMSON),))
    for x, z, height in ((-34, -20, 6.5), (-36.5, -15.5, 5.6), (-26, 13, 6.2), (-22, 16, 5.4), (-27.5, 11, 5.8), (12, -26, 5.8), (-9, -27.5, 6.2), (-21.5, -27, 5.6), (24.5, -26, 5.6), (36, 7.5, 6.4), (30.5, 11.5, 5.8), (6.5, 11, 5.6), (-3, 9.5, 6), (23, 12, 5.8), (10.5, -12.5, 5.4), (-1, -11.5, 5.2)):
        palm(x, z, 0, height, plan=plan)


def surroundings():
    """More houses, a caravan road, rocks and dunes. The sun comes from the south west, so tall things stand elsewhere."""
    mesh.group = "far"
    land, rubble, path = (212, 178, 130), (186, 146, 106), (224, 194, 148)

    def height(x, z, r):
        dunes = 1.5 * fractal(x, z * 0.45, 46, 61, 4) + 5 * np.clip(fractal(x, z, 150, 62, 3), 0, 1)
        rise = np.clip((r - 150) / 240, 0, 1) ** 1.4 * (16 + 16 * fractal(x, z, 130, 63, 5))
        return -0.12 + np.clip((r - 52) / 60, 0, 1) * dunes + rise

    def color(x, z, y, slope):
        base = mix(land, path, 0.5 + 0.7 * fractal(x, z, 60, 64, 4))
        base = mix(base, rubble, np.clip(slope * 9, 0, 0.7) + 0.35 * np.clip(fractal(x, z, 24, 65, 4), 0, 1))
        return base * (1 + 0.07 * fractal(x, z, 7, 66, 3))[..., None]

    landscape((39.7, 29.7), 420, height, color, 170, 40, 2.1)
    for x0, z0, w, d, h, tint in ((-38, -46, 12, 10, 5, MUD), (-22, -44, 9, 9, 6.2, PALE), (-8, -48, 14, 11, 5, ROSE), (10, -44, 10, 9, 5.6, MUD), (24, -47, 12, 11, 6.6, OCHRE), (40, -42, 9, 10, 5, PALE),
                                  (45, -22, 9, 12, 5.4, MUD), (46, -4, 10, 10, 6, ROSE), (45, 12, 9, 13, 5, PALE), (-54, -24, 9, 12, 5, ROSE), (-55, -6, 10, 11, 5.6, MUD), (-54, 11, 9, 12, 4.6, PALE),
                                  (-30, 36, 12, 9, 4.4, MUD), (-10, 37, 11, 9, 4.8, OCHRE), (8, 36, 13, 10, 4.4, PALE), (28, 37, 10, 9, 4.8, MUD)):
        mesh.box((x0, 0, z0), (x0 + w, h, z0 + d), STUCCO, tint, 0, 2.5, ("-y",))
        mesh.box((x0 + 0.1, h, z0 + 0.1), (x0 + w - 0.1, h + 0.4, z0 + d - 0.1), STUCCO, shade(tint, 0.96), 0.05, 3)
        for face in around(np.array((x0, 0, z0)), np.array((x0 + w, h, z0 + d))):
            beams(face, h - 0.5, max(3, round((face.end - face.start) / 1.6)))
            for a in np.arange(face.start + 1.6, face.end - 1, 2.6):
                face.box(a - 0.35, h - 2.2, a + 0.35, h - 1.2, 0, 0.03, METAL, (44, 34, 28), 0)
    for x, z, r, y in ((-17, -40, 2.6, 6.2), (30, -41, 3.2, 6.8), (51, 2, 2.6, 6.2), (-50, 0, 2.6, 5.8)):
        dome(x, z, y, r, STUCCO, PALE, 0.85)
    for x, z, h in ((-29, -40, 12), (4, -52, 13), (20, -40, 11), (49, -30, 12), (-49, -16, 11)):
        mesh.box((x - 1.4, 0, z - 1.4), (x + 1.4, h, z + 1.4), STUCCO, MUD, 0.05, 2)
        for face in around(np.array((x - 1.4, 0, z - 1.4)), np.array((x + 1.4, h, z + 1.4))):
            for i in range(4):
                a = face.start + 0.4 + i * 0.67
                face.box(a - 0.14, h - 3.4, a + 0.14, h - 0.7, 0, 0.02, METAL, (38, 30, 26), 0)
            face.box(face.start - 0.15, h - 0.3, face.end + 0.15, h, -0.2, 0.15, STUCCO, PALE, 0)
    for x, z in ((-46, -36), (-42, 4), (43, -32), (44, 28), (-44, 26), (0, -40), (36, -36), (18, 34), (-20, 34), (60, 20), (62, -14), (-64, -10)):
        palm(x, z, 0, random.uniform(7, 10), fronds=12, dates=False)
    # Table mountains in the north and east
    for i, (x, z, r, h) in enumerate(((-120, -225, 52, 44), (40, -275, 74, 58), (205, -160, 50, 40), (255, 30, 54, 34), (140, -262, 36, 50), (-230, -140, 46, 30))):
        rock_table(x, z, r, h, 100 + 7 * i)
    mesh.group = "map"


def marks():
    for (x, z), y, letter in ((A, 0, "a"), (B, -1.0, "b")):
        plan.zone(f"site_{letter}", (x, y + 1, z), (8, 2.2, 8))
        kit.frame_lines(x - 4, z - 4, x + 4, z + 4, 0.14, (246, 236, 214), y)
    ground("a", A[0], A[1] + 2.6, 1.9, 1.9, 0, 0, (246, 236, 214), 0.95, "markings")
    ground("b", B[0] - 2.6, B[1], 1.9, 1.9, 0, -1.0, (246, 236, 214), 0.95, "markings")
    # Painted signs on walls: letter and arrow
    for low, high, side, along, y, letter, flip in (((14, 0, -22), (28, 4.6, -9.4), "-x", -13, 2.4, "a", None), ((-1.5, 0, 1), (4, 4.4, 6.5), "+x", 2.0, 2.3, "b", None), ((-29, 0, 1), (-12, 4, 8.6), "+z", -17.6, 2.3, "b", None),
                                                    ((-18, 0, -24), (8, 3, -5), "+z", 3.6, 2.2, "a", None), ((-18, 0, -24), (8, 3, -5), "-x", -14.4, 2.2, "a", None), ((19, 0, 1), (28, 4.2, 9), "+z", 22.4, 2.2, "b", None)):
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        face.mark("line", along, y, 1.15, 1.15, (246, 236, 214), 0.95, 0.007)
        face.mark(letter, along, y, 0.9, 0.9, (150, 58, 44), 0.95, 0.011)
    plan.zone("buy_attack", (34, 1.5, -2), (11, 3, 24))
    plan.zone("buy_defend", (-34.7, 1.5, -3), (9.4, 3, 24))
    for i in range(4):
        for k in range(6):
            plan.spawn(31.5 + i * 1.8, -9 + k * 2.6 - 1.4 * (k == 0) * 0, 90, "attack")
            plan.spawn(-37.5 + i * 1.8, -10 + k * 2.6, 270, "defend")


def decoration():
    d = plan.decor
    groups = [
        # lorry yard
        (0, 180, ("crate", "barrel", "pallet", "canister", "tires"), [(29.4, -22), (29.4, -18), (29.4, -15.4), (33, -28.8), (36.6, -28.8), (38.8, -10), (38.8, -4), (38.8, 2), (32, 8.6), (36.6, 11.8), (30, 7)]),
        # north lane
        (0, 0, ("carton_stack", "crate_small", "bucket", "barrel", "plant_tall"), [(27, -23), (18, -23), (15, -29), (7.4, -29), (5, -25), (0, -25), (-6.4, -29), (-11.4, -25), (-16.6, -29), (-16, -25), (-27, -29), (-22, -25)]),
        # square of the stables
        (0, 90, ("bucket", "crate_small", "canister", "stool"), [(13.2, -20.6), (13.2, -17.4), (8.8, -19.4), (8.8, -14.4), (8.8, -11), (13.3, -10.4)]),
        # stables and arcades
        (0, 90, ("bucket", "pallet", "crate_small", "stool", "plant"), [(4.6, -18.8), (4.6, -14.4), (4.6, -9), (7.2, -18.9), (6.2, -8.8), (-14.2, -18.2), (-14.2, -15.2), (-14.2, -10.2), (-11.8, -8.8), (0, -8.8), (2.6, -8.8)]),
        # courtyard
        (0, 0, ("plant_tall", "carton", "barrel", "table_small", "stool"), [(-13, -19), (-7.6, -18.9), (2.9, -10.2), (-12.9, -10.1), (-1.8, -17.3), (2.8, -17)]),
        # terrace
        (3.0, 0, ("chair", "table_small", "plant", "carton", "stool"), [(-16.6, -23.2), (-11.6, -23.2), (-6.4, -23.2), (-1.4, -23.2), (3.4, -23.2), (7, -21), (-9, -20.4), (5, -20.3)]),
        # bazaar, in front of the houses
        (0, 0, ("carton", "crate_small", "bucket", "carton_stack", "stool", "plant"), [(10, 0.3), (12, 0.3), (17, 0.3), (21.6, 0.4), (24.6, 0.4), (27.4, 0.4), (14.6, -4.3), (18.6, -4.3), (26.8, -4.4), (9.6, -4.2), (-13.4, -4.3), (-16.4, -4.3), (-24.6, -4.3), (-28.6, -4.3), (-16.4, 0.4), (-19.4, 0.4), (-21.8, 0.4), (-28.2, 0.4)]),
        # on the stalls
        (0.9, 0, ("bottle", "mug", "carton"), [(10.8, -3.6), (13, -3.6), (17.8, 0.6), (20.2, 0.6), (22.3, -3.6), (-14.1, 0.6), (-22.2, -3.6), (-23.7, 0.6)]),
        # teahouse
        (0, 0, ("table_small", "stool", "chair", "plant", "mug"), [(13, 2.2), (13, 7.6), (16.8, 7.9), (17, 2), (14.6, 7), (13.2, 5.6), (16, 3.2)]),
        # square and embankment
        (0, 0, ("barrel", "plant_tall", "crate_small", "bucket", "pallet"), [(-2.2, 2), (-2.2, 5.6), (4.7, 2.4), (4.8, 6), (-10.8, 5.6), (-11, 8), (0, 7.4), (3.2, 7.4), (10, 8.4), (11.2, 3), (11.2, 7), (15, 9.8), (19.6, 9.8), (24.8, 9.8), (27.4, 9.8), (-7, 9.6), (1.6, 14), (29.4, 13.6)]),
        # cistern and river bed
        (-1.0, 0, ("barrel", "bucket", "crate_small", "canister", "plant"), [(-13.8, 21.4), (-13.8, 24.6), (-10, 24.8), (-7, 24.8), (-5, 24.6), (-5, 19.4), (-16.6, 18.6), (-13, 12.2), (-3.2, 19.6), (-3.2, 21.2), (-3.2, 24.8), (7.8, 19), (7.8, 21.6), (12, 24.8), (18, 24.8), (22, 24.8), (27, 24.8), (29, 24.6), (15.4, 15.8), (25, 15.8), (28.6, 15.9), (7.6, 15.8)]),
        # potter
        (-1.0, 0, ("plant", "bucket", "stool", "crate_small"), [(1.6, 19.2), (5.8, 18.9), (6, 21.4), (1, 24.8), (2.2, 24.8), (1, 22.6)]),
        # grove and upper town
        (0, 0, ("crate_small", "barrel", "pallet", "plant_tall", "bucket", "sign_stand"), [(-23.3, 9.6), (-28, 9.6), (-29, 14), (-23.4, 18), (-23.4, 23), (-20.6, 14.6), (-20.8, 23.6), (-31, -21), (-38.8, -27), (-34, -28.8), (-38.8, -13), (-38.8, 5), (-38.8, 11), (-33, 13), (-31, 3), (-31, 8), (-22, -14.4), (-21.8, -6), (-18.9, -7), (-18.8, -10.2)]),
    ]
    for y, yaw, kinds, places in groups:
        for x, z in places:
            d(x, y, z, yaw, *kinds)


def weather():
    """Sand in all corners, washed out earth below the walls, broken edges."""
    time = Weather(plan.boxes, plan.size)
    core = {STUCCO: (206, 164, 116), PAVING: (232, 214, 184), RUBBLE: (232, 214, 184)}
    time.edges(lambda kind: core[kind], (STUCCO,))
    time.dirt((255, 255, 255), 0.55, 0.7, 0.6)
    time.dirt((246, 214, 164), 0.95, 0.75, 0.9, "wear", "drift", 0.5)
    time.drifts((246, 230, 202), 0.42)
    time.weeds(0.1, (176, 164, 98), 0.2)
    time.scatter("drift", 60, (1.6, 3.4), (240, 208, 158), 0.8, where=lambda x, z, y: y < 0.5)
    time.scatter("crackle", 14, (1.4, 2.6), alpha=0.7, where=lambda x, z, y: y < 0.5)
    time.scatter("repair", 6, (1.3, 1.9), (238, 214, 178), 1, where=lambda x, z, y: -11 < x < 9 and -4 < z < 9 or z < -9 and -13 < x < 3)
    # Plaster that has come off the houses, close to the ground and below the roofs
    faces = [(face, low, high) for low, high in solids for face in around(low, high) if face.end - face.start > 3]
    for face, low, high in faces:
        for _ in range(round((face.end - face.start) / 4.5)):
            a, y = random.uniform(face.start + 0.9, face.end - 0.9), random.uniform(low[1] + 0.6, high[1] - 0.9)
            wide = random.uniform(0.9, 1.7)
            face.decal(str(random.choice(["loss_1", "loss_2", "loss_3"])), a, y, wide, wide * random.uniform(0.7, 1), (222, 178, 128), 1, 0.0045, random.random() < 0.5, "wear")
        for _ in range(round((face.end - face.start) / 3)):
            face.decal(str(random.choice(["streak_1", "streak_2"])), random.uniform(face.start + 0.5, face.end - 0.5), high[1] - 0.95, random.uniform(0.35, 0.8), 1.9, (255, 235, 205), random.uniform(0.3, 0.75), 0.005, False, "wear")
    wires()


def wires():
    """Power came late to this town: loose lines from house to house, with meters beside the doors."""
    for points in ([(14, 4.3, -9.3), (12.4, 4.0, -4.9), (12.2, 3.9, 0.9)], [(-12.2, 3.8, 1.0), (-11.6, 4.0, -1.8), (-8.4, 5.4, -4.4)], [(4.05, 4.2, 2), (8.4, 4.05, 1.0), (12, 3.5, 1.2)], [(-23.4, 3.9, -15.6), (-21, 3.5, -12.4), (-18.1, 4.7, -9.4)]):
        for shift in (0, 0.07):
            line3 = []
            for a, b in zip(points, points[1:]):
                a, b = np.array(a), np.array(b)
                length = np.linalg.norm(b - a)
                line3 += [a + (b - a) * t - (0, (0.32 + shift) * length / 6 * 4 * t * (1 - t), 0) for t in np.linspace(0, 1, 7)[:-1]]
            mesh.tube(line3 + [np.array(points[-1])], 0.011, METAL, (44, 40, 38), 4, 0.02)
    for low, high, side, along, y in (((14, 0, -22), (28, 4.6, -9.4), "+z", 19, 1.7), ((-29, 0, 1), (-12, 4, 8.6), "-z", -19.2, 1.7), ((19, 0, 1), (28, 4.2, 9), "-z", 22.5, 1.7), ((-1.5, 0, 1), (4, 4.4, 6.5), "-z", 0.3, 1.7)):
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        face.box(along - 0.17, y - 0.2, along + 0.17, y + 0.2, -0.01, 0.1, METAL, (196, 196, 188), 0.012)
        face.decal("meter", along, y, 0.34, 0.4, out=0.102, sheet="wear")
        face.tube([(along, y + 0.2, 0.03), (along + 0.05, high[1] - 0.2, 0.03)], 0.012, (48, 44, 42), sides=5)


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    for part in (land, inn, bazaar, cistern, river_bed, town, marks, decoration):
        part()
    weather()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 16)
        return
    surroundings()
    plan.finish(folder, rays, large=1.02, amount=0.026, high=0.04)


if __name__ == "__main__":
    main()
