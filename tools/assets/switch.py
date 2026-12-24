"""Builds the map "Switch": the inside of an open network switch that stands on the table of a LAN party.

Usage: python switch.py <mods/base> [rays] [--plan picture.png]
Layout: a circuit board between the walls of the case. In the north two targets lie in the corners with the starting place of
the defenders between them, in the middle stand the big chip, a cooler and the capacitors, in the south eight sockets for
cables form a covered passage from one side to the other. The attackers start in the two sockets in the middle.
"""
import math
import sys

import numpy as np

import map_kit as kit
from map_finish import Weather, fractal, mix
from map_kit import BLACK, CONCRETE, DARK, FLOOR, GALVANIZED, METAL, STEEL, WOOD, Face, around, ground, line, mesh, random, shade
from map_plan import Plan
from map_scenery import colored

CIRCUIT, SMOOTH = "base:circuit", "base:plastic"
CASE, CASE_LIGHT, CHIP, SHIELD = (62, 76, 84), (112, 128, 136), (44, 50, 54), (238, 240, 236)
GOLD, COPPER, SILVER, CERAMIC, PRINT = (236, 190, 88), (206, 122, 74), (214, 220, 224), (190, 152, 108), (236, 240, 236)
SLEEVE, TEAL = (52, 84, 112), (30, 86, 97)
TOP, NORTH, FRONT, SOUTH, SIDE, LID = 7.0, -23.2, 17.4, 22.9, 31.0, 4.4
PITCH = 2 * SIDE / 8
plan = Plan("switch", 32, 24, 14)


def at(x, y):
    """From the drawing on the brochure, 24 x 15 units, to meters."""
    return (x - 12) * 2.7, NORTH + (y - 0.5) * 2.85


def board():
    ax0, az0 = -SIDE, NORTH
    _, az1 = at(0, 5.6)
    ax1, _ = at(7.75, 0)
    bx0, _ = at(15.75, 0)
    edge = (METAL, (150, 158, 160))
    plan.ground([
        (-32, -24, 32, 24, 0, CIRCUIT, (255, 255, 255)),
        (ax0, az0, ax1, az1, 0.2, FLOOR, (236, 238, 234), edge), (bx0, az0, SIDE, az1, 0.2, FLOOR, (236, 238, 234), edge),
        (ax1, az0, bx0, at(0, 3.4)[1], 0, FLOOR, (186, 200, 202)),
        (-SIDE, FRONT, SIDE, SOUTH, 0, FLOOR, (206, 214, 216)),
    ])


def case():
    """Dark metal around everything. The lid is missing, its screw holes are not."""
    for x0, z0, x1, z1 in ((-32, -24, 32, NORTH), (-32, NORTH, -SIDE, SOUTH), (SIDE, NORTH, 32, SOUTH)):
        plan.solid((x0, -1, z0), (x1, TOP, z1), METAL, CASE, 0.03, 1.6)
        mesh.box((x0 - 0.03, TOP, z0 - 0.03), (x1 + 0.03, TOP + 0.12, z1 + 0.03), METAL, CASE_LIGHT, 0.03, 2.5)
    north = Face(np.array((-SIDE, 0.0, -24.0)), np.array((SIDE, TOP, NORTH)), "+z")
    east = Face(np.array((SIDE, 0.0, NORTH)), np.array((32.0, TOP, SOUTH)), "-x")
    west = Face(np.array((-32.0, 0.0, NORTH)), np.array((-SIDE, TOP, SOUTH)), "+x")
    for face in (east, west):
        # Slots for the air, high enough that nobody hopes to get through
        for i in range(17):
            z = -20 + i * 2.1
            if face is west and -8 < z < 1:
                continue
            face.flat(z - 0.45, 3.4, z + 0.45, 6.2, 0.012, METAL, (10, 12, 13), 0.7)
            for side in (-0.5, 0.45):
                face.box(z + side, 3.35, z + side + 0.05, 6.25, 0, 0.05, METAL, CASE_LIGHT, 0)
    # The fan sits in the western wall.
    middle = west.point(-3.6, 5.05)
    mesh.lathe(middle, (1, 0, 0), [(0, 1.78), (0.2, 1.78), (0.24, 1.72), (0.24, 1.6), (0.02, 1.56)], METAL, DARK, 40)
    mesh.lathe(middle, (1, 0, 0), [(0.01, 1.58), (0.012, 0.02)], METAL, (12, 14, 15), 40)
    mesh.lathe(middle, (1, 0, 0), [(0, 0.5), (0.2, 0.5), (0.24, 0.44), (0.24, 0.02)], METAL, (30, 34, 36), 28)
    for i in range(9):
        t = i * 2 * math.pi / 9
        u, v = np.array((0, math.sin(t), math.cos(t))), np.array((0, math.cos(t), -math.sin(t)))
        out = np.array((1.0, 0, 0))
        p = [middle + u * 0.48 + out * 0.05 - v * 0.1, middle + u * 1.5 + out * 0.04 - v * 0.38, middle + u * 1.5 + out * 0.18 + v * 0.3, middle + u * 0.48 + out * 0.2 + v * 0.12]
        mesh.add(METAL, p, [(1, 0, 0)] * 4, [[0, 1, 2], [0, 2, 3]], (58, 64, 68))
    for y, z in ((3.35, -5.3), (3.35, -1.9), (6.75, -5.3), (6.75, -1.9)):
        mesh.lathe(west.point(z, y), (1, 0, 0), [(0, 0.17), (0.08, 0.17), (0.11, 0.1), (0.11, 0.02)], METAL, SILVER, 14)
    # Ribs and threads along the northern wall
    for x in np.arange(-28, 29, 8):
        north.box(x - 0.09, 0.2, x + 0.09, TOP, 0, 0.1, METAL, CASE_LIGHT, 0.02, 1.5)
        mesh.lathe((x, TOP + 0.12, -23.6), (0, 1, 0), [(0, 0.28), (0.02, 0.28), (0.02, 0.16), (-0.3, 0.15)], METAL, (24, 28, 30), 16)
    for x, name in ((-16, "voltage"), (16, "voltage"), (0, "warning")):
        north.box(x - 0.8, 3.5, x + 0.8, 5.1, 0, 0.03, SMOOTH, (246, 184, 0), 0)
        north.decal(name, x, 4.3, 1.4, 1.4, out=0.036)
    # Light at the foot of the walls, the board glows a little at its edge.
    for face, places in ((north, (-26, -14, -6, 6, 14, 26)), (east, (-18, -6, 6, 14)), (west, (-18, 6, 14))):
        for a in places:
            face.box(a - 0.35, 2.55, a + 0.35, 2.75, 0, 0.1, METAL, DARK, 0.01)
            face.box(a - 0.3, 2.5, a + 0.3, 2.56, 0.02, 0.09, "lamp", (255, 255, 255), 0)


def shield(x, y, w, d, height=2.7):
    """Sheet of metal that keeps radio waves inside, used as a wall. x, y, w, d like on the brochure."""
    (x0, z0), (x1, z1) = at(x, y), at(x + w, y + d)
    if w > d:
        middle = (z0 + z1) / 2
        z0, z1 = middle - 0.22, middle + 0.22
    else:
        middle = (x0 + x1) / 2
        x0, x1 = middle - 0.22, middle + 0.22
    plan.hidden((x0, 0, z0), (x1, height, z1), METAL)
    mesh.box((x0 + 0.03, 0, z0 + 0.03), (x1 - 0.03, height - 0.02, z1 - 0.03), METAL, SHIELD, 0.01, 1.0)
    mesh.box((x0 - 0.02, height - 0.16, z0 - 0.02), (x1 + 0.02, height, z1 + 0.02), METAL, (250, 251, 248), 0.03, 1.4)
    for face in around(np.array((x0, 0, z0)), np.array((x1, height, z1))):
        length = face.end - face.start
        if length < 1:
            continue
        face.box(face.start, 0, face.end, 0.14, -0.03, 0.02, METAL, SILVER, 0.01, 1.4)
        # Round holes in a row and bent tongues that hold the sheet in the board
        for a in np.arange(face.start + 0.5, face.end - 0.3, 0.55):
            for level in (height - 0.42, height - 0.72):
                mesh.lathe(face.point(a, level, -0.028), face.normal, [(0, 0.1), (0.003, 0.1), (0.003, 0.0005)], METAL, (30, 36, 39), 16, False)
        for a in np.arange(face.start + 0.9, face.end - 0.5, 2.4):
            face.box(a - 0.22, 0.14, a + 0.22, 0.42, -0.03, 0.035, METAL, SILVER, 0.012)


def crate(x, y, size=1.0, base=0.0, height=None):
    (x0, z0), s = at(x, y), 1.32 * size
    height = height or s
    low, high = plan.hidden((x0, base, z0), (x0 + s, base + height, z0 + s), WOOD)
    kit.wooden_crate(low, high, shade((236, 190, 130), random.uniform(0.9, 1.05)))


def ceramic(x, z, length, width, height, along="x", tint=CERAMIC, y=0.0, digits=None):
    """Small part with silver ends, for somebody of this size a block to hide behind."""
    a, b = (length, width) if along == "x" else (width, length)
    low, high = plan.hidden((x - a / 2, y, z - b / 2), (x + a / 2, y + height, z + b / 2), SMOOTH)
    axis = 0 if along == "x" else 2
    cap = min(0.24 * length, 0.55)
    middle_low, middle_high = low.copy(), high.copy()
    middle_low[axis] += cap
    middle_high[axis] -= cap
    inset = np.array((0.03, 0, 0.03)) * (1 if height > 0.3 else 0)
    inset[axis] = 0
    mesh.box(middle_low + inset, middle_high - inset - (0, 0.02, 0), SMOOTH, tint, 0.02, 0.9)
    for p, q in ((low[axis], middle_low[axis]), (middle_high[axis], high[axis])):
        lower, upper = low.copy(), high.copy()
        lower[axis], upper[axis] = p, q
        mesh.box(lower, upper, METAL, SILVER, 0.05, 0.8)
    # Solder at both ends, flat enough to walk over
    for sign, edge in ((-1, low[axis]), (1, high[axis])):
        p, q = low - (0.05, 0, 0.05), high + (0.05, 0, 0.05)
        p[axis], q[axis] = min(edge, edge + sign * 0.12), max(edge, edge + sign * 0.12)
        p[1], q[1] = y, y + 0.05
        mesh.box(p, q, METAL, (176, 184, 188), 0.02)
    if digits:
        for i, digit in enumerate(digits):
            ground(digit, x + (i - (len(digits) - 1) / 2) * 0.42 if along == "x" else x, z if along == "x" else z + (i - (len(digits) - 1) / 2) * 0.42, 0.42, 0.75, 0 if along == "x" else 90, y + height - 0.02, PRINT, 0.95, "markings")


def chip(x0, z0, x1, z1, height, name="1", marks=True):
    """Black block with legs on both long sides. One can stand on the legs."""
    plan.solid((x0, 0.25, z0), (x1, height, z1), SMOOTH, CHIP, 0.06, 1.1)
    plan.hidden((x0 + 0.02, 0, z0 + 0.02), (x1 - 0.02, 0.25, z1 - 0.02), "bench")
    mesh.box((x0 + 0.25, 0, z0 + 0.25), (x1 - 0.25, 0.25, z1 - 0.25), METAL, (16, 18, 19), 0)
    count = round((x1 - x0) / 0.8)
    for side, edge in ((-1, z0), (1, z1)):
        a, b = sorted((edge, edge + side * 0.72))
        plan.hidden((x0 + 0.1, 0, a), (x1 - 0.1, 0.72, b), "bench")
        for i in range(count):
            x = x0 + (i + 0.5) * (x1 - x0) / count
            mesh.box((x - 0.17, 0.62, min(edge, edge + side * 0.4)), (x + 0.17, 0.72, max(edge, edge + side * 0.4)), METAL, GOLD, 0.02)
            mesh.beam((x, 0.68, edge + side * 0.36), (x, 0.08, edge + side * 0.52), 0.34, 0.1, METAL, GOLD)
            mesh.box((x - 0.17, 0, min(edge + side * 0.46, edge + side * 0.74)), (x + 0.17, 0.09, max(edge + side * 0.46, edge + side * 0.74)), METAL, SILVER, 0.02)
    if marks:
        # Dot for the first leg and lines like the writing on a chip
        mesh.lathe((x0 + 0.8, height + 0.001, z1 - 0.8), (0, 1, 0), [(0, 0.34), (0.004, 0.34), (0.004, 0.01)], SMOOTH, (24, 28, 30), 24, False)
        middle, z = (x0 + x1) / 2, (z0 + z1) / 2
        for i, digit in enumerate(name):
            ground(digit, middle + (i - (len(name) - 1) / 2) * 0.95, z - 0.3, 0.9, 1.6, 0, height, (190, 196, 198), 0.75, "markings")
        for k, w in enumerate((3.4, 2.4)):
            line((middle - w / 2, z + 0.95 + k * 0.4), (middle + w / 2, z + 0.95 + k * 0.4), 0.16, (170, 176, 178), height, 0.6)


def capacitor(x, y, radius, height, tint=SLEEVE):
    """Round tower with a sleeve, a stripe and a scored lid."""
    cx, cz = at(x, y)
    for a, b in ((1.0, 0.36), (0.36, 1.0), (0.9, 0.58), (0.58, 0.9), (0.76, 0.76)):
        plan.hidden((cx - radius * a, 0, cz - radius * b), (cx + radius * a, height, cz + radius * b), "round")
    r = radius
    mesh.lathe((cx, 0, cz), (0, 1, 0), [(0, r * 0.97), (0.12, r), (0.4, r), (0.5, r * 0.94), (0.62, r), (1.6, r), (2.6, r), (height - 0.18, r), (height - 0.05, r * 0.95), (height - 0.05, r * 0.9)], SMOOTH, tint, 40, False)
    mesh.lathe((cx, height - 0.05, cz), (0, 1, 0), [(0, r * 0.92), (0.05, r * 0.88), (0.05, 0.02)], METAL, SILVER, 40, False)
    for t in (0, math.pi / 2):
        s, c = math.sin(t) * r * 0.6, math.cos(t) * r * 0.6
        mesh.beam((cx - c, height + 0.002, cz - s), (cx + c, height + 0.002, cz + s), 0.07, 0.012, METAL, (92, 102, 108))
    # The stripe with the minus signs
    for i in range(6):
        angles = [0.9 + (i + k) * 0.1 for k in (0, 1)]
        points = [(cx + math.cos(t) * (r + 0.006), h, cz + math.sin(t) * (r + 0.006)) for t, h in ((angles[0], 0.66), (angles[1], 0.66), (angles[1], height - 0.2), (angles[0], height - 0.2))]
        normal = (math.cos(sum(angles) / 2), 0, math.sin(sum(angles) / 2))
        mesh.add(SMOOTH, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], (206, 214, 218))
    for h in np.arange(1.1, height - 0.4, 0.75):
        t = 1.2
        side = np.array((-math.sin(t), 0, math.cos(t)))
        p = np.array((cx + math.cos(t) * (r + 0.016), h, cz + math.sin(t) * (r + 0.016)))
        mesh.add(SMOOTH, [p - side * 0.2, p + side * 0.2, p + side * 0.2 + (0, 0.09, 0), p - side * 0.2 + (0, 0.09, 0)], [(math.cos(t), 0, math.sin(t))] * 4, [[0, 1, 2], [0, 2, 3]], tint)
    ring_print(cx, cz, r + 0.35)


def ring_print(cx, cz, radius):
    """White circle that is printed on the board around a round part."""
    count = 40
    for i in range(count):
        a, b = 2 * math.pi * i / count, 2 * math.pi * (i + 1) / count
        points = [(cx + math.cos(t) * q, 0.008, cz + math.sin(t) * q) for t, q in ((a, radius), (b, radius), (b, radius + 0.1), (a, radius + 0.1))]
        mesh.add(SMOOTH, points, [(0, 1, 0)] * 4, [[0, 1, 2], [0, 2, 3]], PRINT)


def printed(x0, z0, x1, z1, *digits, y=0.0):
    """Outline of a part and its number, as printed on every board."""
    kit.frame_lines(x0, z0, x1, z1, 0.1, PRINT, y)
    for i, digit in enumerate(digits):
        ground(digit, x0 + 0.35 + i * 0.4, z1 + 0.5, 0.4, 0.72, 0, y, PRINT, 0.9, "markings")


def cooler():
    """Plate with tall fins. The gaps are wide enough to run through, and nobody sees through all of them."""
    x0, z0 = at(18.3, 7.6)
    x1, z1 = x0 + 11.0, z0 + 7.4
    plan.solid((x0, 0, z0), (x1, 0.2, z1), METAL, (198, 206, 210), 0.03, 1.2)
    for i in range(6):
        x = x0 + 0.3 + i * 2.0
        plan.solid((x, 0.2, z0 + 0.35), (x + 0.4, 3.2, z1 - 0.35), METAL, (216, 222, 226), 0.04, 1.0)
        for z in np.arange(z0 + 1.1, z1 - 0.8, 1.1):
            for side, dx in ((-1, -0.02), (1, 0.4)):
                mesh.box((x + dx, 0.2, z - 0.06), (x + dx + 0.02, 3.15, z + 0.06), METAL, (178, 188, 194), 0, 1.4)
    for x, z in ((x0 + 0.05, z0 + 0.16), (x1 - 0.12, z0 + 0.16), (x0 + 0.05, z1 - 0.16), (x1 - 0.12, z1 - 0.16)):
        mesh.lathe((x, 0.2, z), (0, 1, 0), [(0, 0.13), (0.07, 0.13), (0.09, 0.08), (0.09, 0.01)], METAL, DARK, 12)
    printed(x0 - 0.5, z0 - 0.5, x1 + 0.5, z1 + 0.5, "6")


def coil(cx, cz):
    """Ring of iron powder with copper wire around it."""
    plan.solid((cx - 2.3, 0, cz - 2.3), (cx + 2.3, 0.3, cz + 2.3), SMOOTH, (34, 38, 40), 0.05, 1.0)
    for a, b in ((2.05, 0.8), (0.8, 2.05), (1.85, 1.25), (1.25, 1.85), (1.55, 1.55)):
        plan.hidden((cx - a, 0.3, cz - b), (cx + a, 1.75, cz + b), "round")
    ring, thick = 1.32, 0.62
    profile = [(1.02 + math.sin(t) * thick, ring + math.cos(t) * thick) for t in np.linspace(-math.pi, math.pi, 21)]
    mesh.lathe((cx, 0, cz), (0, 1, 0), profile, SMOOTH, (222, 196, 74), 40, False)
    for i in range(34):
        t = 2 * math.pi * i / 34
        if 1.3 < t < 1.75:
            continue
        out = np.array((math.cos(t), 0, math.sin(t)))
        middle = np.array((cx, 1.02, cz)) + out * ring
        # One turn of the wire: a thin ring around the thick one
        turns, sides, up = 14, 6, np.array((0, 1, 0))
        points, normals, faces = [], [], []
        for j in range(turns):
            a = 2 * math.pi * j / turns
            away = out * math.cos(a) + up * math.sin(a)
            for k in range(sides):
                b = 2 * math.pi * k / sides
                normal = away * math.cos(b) + np.cross(out, up) * math.sin(b)
                points.append(middle + away * (thick + 0.045) + normal * 0.075)
                normals.append(normal)
                p, q, r, s = j * sides + k, (j + 1) % turns * sides + k, (j + 1) % turns * sides + (k + 1) % sides, j * sides + (k + 1) % sides
                faces += [[p, q, r], [p, r, s]]
        mesh.add(METAL, points, normals, faces, shade(COPPER, random.uniform(0.92, 1.06)))
    ground("1", cx - 1.9, cz + 2.75, 0.4, 0.72, 0, 0, PRINT, 0.9, "markings")


def battery(cx, cz):
    """Coin cell in its holder: a round platform, easy to climb and without any cover."""
    r = 2.5
    for a, b in ((1.0, 0.36), (0.36, 1.0), (0.9, 0.58), (0.58, 0.9), (0.76, 0.76)):
        plan.hidden((cx - r * a, 0, cz - r * b), (cx + r * a, 0.8, cz + r * b), "round")
    mesh.lathe((cx, 0, cz), (0, 1, 0), [(0, r), (0.3, r), (0.34, r * 0.97), (0.66, r * 0.97), (0.78, r * 0.93), (0.8, r * 0.9), (0.8, 0.02)], METAL, SILVER, 48, False)
    for a, b in ((-0.8, 0.8),):
        mesh.beam((cx + a, 0.806, cz), (cx + b, 0.806, cz), 0.2, 0.012, METAL, (120, 130, 136))
        mesh.beam((cx, 0.806, cz + a), (cx, 0.806, cz + b), 0.2, 0.012, METAL, (120, 130, 136))
    for side in (-1, 1):
        plan.solid((cx + side * 2.55 - 0.3, 0, cz - 0.7), (cx + side * 2.55 + 0.3, 1.1, cz + 0.7), METAL, GOLD, 0.04)
    ring_print(cx, cz, r + 0.5)


def header(x0, z, count, step=1.05):
    """Row of golden pins on a black foot. One sees through, but not much."""
    x1 = x0 + count * step
    plan.solid((x0, 0, z - 0.4), (x1, 0.75, z + 0.4), SMOOTH, (30, 34, 36), 0.04, 0.9)
    for i in range(count):
        x = x0 + (i + 0.5) * step
        plan.solid((x - 0.19, 0.75, z - 0.19), (x + 0.19, 2.3, z + 0.19), METAL, GOLD, 0.05)
    printed(x0 - 0.25, z - 0.7, x1 + 0.25, z + 0.7, "3")


def switches(x, z):
    """Small red block with eight sliders."""
    low, high = plan.solid((x - 2.2, 0, z - 0.8), (x + 2.2, 1.15, z + 0.8), SMOOTH, (196, 48, 38), 0.04, 0.9)
    for i in range(8):
        a = x - 1.93 + i * 0.55
        mesh.box((a - 0.17, 1.15, z - 0.45), (a + 0.17, 1.156, z + 0.45), SMOOTH, (26, 28, 30), 0)
        on = i in (0, 3, 4, 6)
        mesh.box((a - 0.15, 1.15, z - 0.42 if on else z + 0.02), (a + 0.15, 1.24, z - 0.02 if on else z + 0.42), SMOOTH, PRINT, 0.02)
        ground(str(i + 1), a, z + 0.62, 0.2, 0.3, 0, 1.151, PRINT, 0.9, "markings")
    for i in range(8):
        a = x - 1.93 + i * 0.55
        for side in (-1, 1):
            mesh.box((a - 0.1, 0, z + side * 0.8 - 0.1), (a + 0.1, 0.12, z + side * 0.8 + 0.1), METAL, SILVER, 0.01)


def relay(x, z, wide, deep, height, tint, digits):
    """Tall closed block, the best cover against long looks over the board."""
    low, high = plan.solid((x - wide / 2, 0, z - deep / 2), (x + wide / 2, height, z + deep / 2), SMOOTH, tint, 0.07, 1.0)
    mesh.box(low - (0.05, 0, 0.05), (high[0] + 0.05, 0.22, high[2] + 0.05), SMOOTH, shade(tint, 0.6), 0.02, 1.4)
    for face in around(low, high):
        length = face.end - face.start
        for a in np.arange(face.start + 0.35, face.end - 0.2, 0.5):
            face.box(a - 0.05, 0.3, a + 0.05, 0.95, 0, 0.03, SMOOTH, shade(tint, 0.86), 0)
        face.box(face.start + 0.25, 1.35, face.end - 0.25, height - 0.35, 0, 0.02, SMOOTH, PRINT, 0)
        for i, digit in enumerate(digits):
            if length > 2.1:
                face.mark(digit, (face.start + face.end) / 2 + (i - (len(digits) - 1) / 2) * 0.55 * face.way, (1.0 + height) / 2, 0.5, 0.86, (40, 48, 52), 0.95, 0.027)
    for sx in (-1, 1):
        for sz in (-1, 1):
            mesh.box((x + sx * (wide / 2 - 0.2) - 0.12, 0, z + sz * (deep / 2 + 0.05) - 0.08), (x + sx * (wide / 2 - 0.2) + 0.12, 0.16, z + sz * (deep / 2 + 0.05) + 0.08), METAL, SILVER, 0.01)
    printed(low[0] - 0.35, low[2] - 0.35, high[0] + 0.35, high[2] + 0.35, digits[0])


def crystal(x0, z0):
    """The part that gives the beat: a low metal box with round ends and a step in front."""
    x1, z1 = x0 + 5.6, z0 + 3.4
    plan.solid((x0, 0, z0), (x1, 0.75, z1), METAL, (206, 212, 214), 0.12, 1.0)
    plan.solid((x0 + 0.7, 0.75, z0 + 0.7), (x1 - 0.7, 1.15, z1 - 0.7), METAL, (222, 226, 228), 0.12, 1.0)
    plan.solid((x0, 0, z1), (x1, 0.38, z1 + 0.8), METAL, (176, 186, 190), 0.06, 1.0)
    for i, digit in enumerate("25"):
        ground(digit, (x0 + x1) / 2 - 0.4 + i * 0.75, (z0 + z1) / 2, 0.7, 1.2, 0, 1.15, (92, 102, 108), 0.8, "markings")
    printed(x0 - 0.4, z0 - 0.4, x1 + 0.4, z1 + 1.2, "2")


PLUGGED = {0: (226, 230, 232), 2: (216, 58, 44), 3: (62, 72, 78), 5: (46, 128, 208), 7: (226, 230, 232)}


def sockets():
    """Eight sockets side by side. Inside they are one long room, light falls in where no cable is plugged in."""
    shell = (226, 232, 234)
    # The wall to the outside
    for i in range(8):
        x0, x1 = -SIDE + i * PITCH, -SIDE + (i + 1) * PITCH
        middle = (x0 + x1) / 2
        hole = [] if i in PLUGGED else [(middle - 2.2, middle + 2.2, 1.0, 3.7)]
        if hole:
            plan.wall(x0, SOUTH, x1, 24, 0, LID, METAL, CASE, hole, 0, 1.2)
            plan.boxes.append((np.array((x0, -1.0, SOUTH)), np.array((x1, 0.02, 24.0)), "ground"))
            for a in (middle - 2.2, middle + 2.12):
                mesh.box((a, 1.0, SOUTH - 0.03), (a + 0.08, 3.7, 24.03), METAL, SILVER, 0)
        else:
            plan.solid((x0, -1, SOUTH), (x1, LID, 24), METAL, CASE, 0, 1.2)
            plug(middle, PLUGGED[i])
    mesh.box((-32, LID, SOUTH), (32, TOP, 24), METAL, CASE, 0.02, 1.8)
    plan.hidden((-32, LID, SOUTH), (32, TOP, 24), METAL)
    mesh.box((-32.03, TOP, SOUTH - 0.03), (32.03, TOP + 0.12, 24.03), METAL, CASE_LIGHT, 0.03, 2.5)
    for x0, x1 in ((-32, -SIDE), (SIDE, 32)):
        plan.solid((x0, -1, SOUTH), (x1, LID, 24), METAL, CASE, 0, 1.6)
    # Front towards the board: wide doors in some of them, a slot to look through in the others
    for i in range(8):
        x0, x1 = -SIDE + i * PITCH, -SIDE + (i + 1) * PITCH
        middle = (x0 + x1) / 2
        gate = [(middle - 1.5, middle + 1.5, 0, 2.7)] if i in (0, 2, 3, 4, 6, 7) else [(middle - 1.8, middle + 1.8, 1.05, 1.95)]
        plan.wall(x0, FRONT, x1, FRONT + 0.3, 0, LID, METAL, shell, gate, 0, 1.0)
        front = Face(np.array((x0, 0, FRONT)), np.array((x1, LID, FRONT + 0.3)), "-z")
        front.mark(str(i + 1), middle + (2.5 if len(gate) and gate[0][2] == 0 else 0), 3.55 if gate[0][2] else 3.5, 0.62, 1.1, (40, 52, 58), 0.95)
        for a in (x0, x1):
            front.box(a - 0.1, 0, a + 0.1, LID, -0.05, 0.06, METAL, SILVER, 0.02, 1.4)
        a, b, bottom, top = gate[0]
        for p in (a - 0.12, b):
            front.box(p, bottom, p + 0.12, top + 0.12, -0.32, 0.05, METAL, (246, 184, 0) if bottom == 0 else DARK, 0)
        front.box(a - 0.12, top, b + 0.12, top + 0.12, -0.32, 0.05, METAL, (246, 184, 0) if bottom == 0 else DARK, 0)
        # Two lights per socket, green for the connection and yellow for the traffic
        for a, name in ((middle - 2.6, "led"), (middle - 1.9, "lamp")):
            front.box(a - 0.26, 3.3, a + 0.26, 3.72, 0, 0.05, METAL, DARK, 0)
            lit = i in PLUGGED or name == "led"
            front.box(a - 0.2, 3.35, a + 0.2, 3.67, 0.03, 0.07, name if lit else METAL, (255, 255, 255) if lit else (70, 76, 78), 0)
        if i:
            door = [(19.3, 21.1, 0, 2.5)] if i % 2 else [(18.6, 20.4, 0, 2.5)]
            plan.wall(x0 - 0.12, FRONT + 0.3, x0 + 0.12, SOUTH, 0, LID, METAL, shell, door, 0, 1.0)
        # Golden springs hang from the ceiling and end at the plug.
        for k in range(8):
            x = middle - 1.4 + k * 0.4
            mesh.tube([(x, LID - 0.05, FRONT + 0.5), (x, LID - 0.12, FRONT + 1.6), (x, 3.45, SOUTH - 0.9), (x, 3.6, SOUTH - 0.35)], 0.06, METAL, GOLD, 6, 0.2)
        mesh.box((middle - 0.6, LID - 0.07, FRONT + 0.7), (middle + 0.6, LID, FRONT + 0.95), METAL, DARK, 0)
        mesh.box((middle - 0.55, LID - 0.09, FRONT + 0.74), (middle + 0.55, LID - 0.06, FRONT + 0.91), "lamp")
        ground("grime", middle + random.uniform(-1, 1), FRONT + 2.8, 2.6, 2.2, random.uniform(0, 360), alpha=0.5)
    # The roof is open above every socket, or it would be dark in there.
    y0, y1, z0, z1 = LID, LID + 0.2, FRONT + 0.8, SOUTH - 1.4
    plan.solid((-SIDE, y0, FRONT - 0.25), (SIDE, y1, z0), METAL, shell, 0, 1.4)
    plan.solid((-SIDE, y0, z1), (SIDE, y1, SOUTH), METAL, shell, 0, 1.4)
    for i in range(9):
        x = -SIDE + i * PITCH
        plan.solid((max(x - 1.1, -SIDE), y0, z0), (min(x + 1.1, SIDE), y1, z1), METAL, shell, 0, 1.4)


def plug(x, tint):
    """What one sees of a plug from inside: clear plastic, eight contacts and colored wires."""
    face = Face(np.array((x - 2.2, 0.0, SOUTH - 0.6)), np.array((x + 2.2, 3.5, SOUTH)), "-z")
    plan.hidden((x - 2.2, 0.7, SOUTH - 0.6), (x + 2.2, 3.5, SOUTH), SMOOTH)
    plan.solid((x - 2.2, 0, SOUTH - 0.6), (x + 2.2, 0.7, SOUTH), SMOOTH, (58, 66, 70), 0.02, 1.0)
    mesh.box((x - 2.2, 0.7, SOUTH - 0.6), (x + 2.2, 3.5, SOUTH), SMOOTH, (226, 236, 238), 0.06, 0.9)
    wires = [(238, 150, 70), (232, 120, 30), (150, 214, 150), (40, 110, 200), (160, 190, 232), (50, 160, 80), (186, 150, 120), (120, 76, 44)]
    for k, wire in enumerate(wires):
        a = x - 1.4 + k * 0.4
        face.box(a - 0.09, 2.2, a + 0.09, 3.4, -0.02, 0.05, METAL, GOLD, 0)
        face.box(a - 0.13, 0.95, a + 0.13, 2.1, -0.02, 0.03, SMOOTH, wire, 0)
    face.box(x - 1.9, 0.75, x + 1.9, 0.9, -0.02, 0.04, SMOOTH, tint, 0)


def middle():
    # The big chip with a way up over two small parts
    x0, z0 = at(13.3, 9.0)
    chip(x0, z0, x0 + 8.4, z0 + 7.0, 3.0, "8215")
    printed(x0 - 0.4, z0 - 1.1, x0 + 8.8, z0 + 8.1, "1")
    ceramic(x0 - 1.3, z0 + 5.4, 2.6, 1.7, 0.85, "z")
    ceramic(x0 - 1.3, z0 + 3.0, 2.0, 1.7, 1.65, "z", (150, 116, 84))
    ceramic(x0 - 0.95, z0 + 1.0, 1.8, 1.7, 2.4, "z")
    cooler()
    for x, y, radius, height, tint in ((1.7, 7.4, 1.9, 5.0, SLEEVE), (9.9, 1.5, 1.45, 4.4, SLEEVE), (11.3, 6.4, 1.5, 4.2, (40, 44, 48)), (22.2, 13.0, 1.9, 4.9, SLEEVE)):
        capacitor(x, y, radius, height, tint)
    cx, cz = at(5.4, 9.2)
    crystal(cx, cz)
    coil(*at(2.0, 12.4))
    battery(*at(18.7, 13.0))
    header(at(8.6, 0)[0], at(0, 7.0)[1], 5)
    switches(*at(15.6, 6.6))
    relay(*at(10.5, 8.7), 4.2, 2.2, 2.9, (44, 112, 186), "24")
    relay(*at(17.4, 9.9), 2.2, 3.4, 2.9, (226, 128, 42), "58")
    # Without these two everybody would shoot from one starting place into the other.
    relay(0, 13.4, 8.0, 1.8, 3.0, (52, 60, 64), "3614")
    relay(-1.4, -11.5, 7.0, 1.6, 3.0, (52, 60, 64), "72")


def walls():
    for x, y, w, d, *h in ((0.55, 5.6, 3.2, 0.35), (5.9, 5.6, 2.2, 0.35), (7.75, 0.5, 0.35, 3.3), (7.75, 5.0, 0.35, 0.75), (15.4, 0.5, 0.35, 3.3), (15.4, 5.0, 0.35, 0.7), (15.75, 5.35, 3, 0.35), (21.0, 5.35, 2.45, 0.35),
                          (8.1, 3.4, 2.4, 0.35), (12.7, 3.4, 2.7, 0.35), (3.2, 8, 0.35, 3.9), (3.55, 8, 1.8, 0.35), (7, 8, 1.6, 0.35), (8.25, 8.35, 0.35, 2.2)):
        shield(x, y, w, d, *h)


def blocks():
    """Crates that somebody forgot in here, and parts of the board that work just as well as cover."""
    for x, y, size, base in ((1.0, 0.9, 1.15, 0.2), (0.75, 4.2, 1.0, 0.2), (6.3, 0.75, 1.2, 0.2), (6.4, 4.4, 1.0, 0.2), (16.1, 0.8, 1.2, 0.2), (17.8, 4.2, 0.95, 0.2), (22.7, 0.7, 1.15, 0.2), (22.85, 2.6, 0.95, 0.2),
                             (13.9, 0.8, 1.1, 0), (8.6, 5.0, 1.05, 0), (9.4, 13.3, 1.15, 0), (14.4, 13.0, 0.95, 0), (6.6, 12.9, 1.05, 0), (17.3, 8.2, 1.0, 0)):
        crate(x, y, size, base)
    crate(6.35, 0.8, 0.85, 0.2 + 1.32 * 1.2)
    for x, y, length, width, height, along, tint, digits in (
            (5.0, 13.4, 3.2, 1.6, 1.25, "x", CERAMIC, None), (9.8, 11.4, 2.6, 1.4, 1.15, "z", (36, 42, 46), "472"), (1.6, 9.9, 2.4, 1.3, 1.1, "x", (36, 42, 46), "113"),
            (22.6, 7.2, 2.6, 1.4, 1.2, "z", CERAMIC, None), (13.9, 6.4, 1.8, 1.1, 0.95, "z", (150, 116, 84), None), (16.4, 13.4, 1.8, 1.2, 1.0, "z", (36, 42, 46), "151"),
            (6.7, 6.8, 2.2, 1.2, 1.1, "x", (150, 116, 84), None)):
        x, z = at(x, y)
        ceramic(x, z, length, width, height, along, tint, 0, digits)
    # Low resistors in rows, only something to trip over
    for i in range(5):
        x, z = at(20.0 + i * 0.5, 14.2)
        ceramic(x, z, 1.1, 0.5, 0.22, "z", (36, 42, 46))
    for i in range(4):
        x, z = at(7.9, 11.6 + i * 0.3)
        ceramic(x, z, 1.1, 0.5, 0.22, "x", CERAMIC)
    # Lights on the board show that it is alive.
    for x, y, name in ((3.4, 7.0, "led"), (10.0, 10.2, "led"), (12.6, 6.8, "lamp"), (17.4, 7.0, "led"), (17.6, 11.6, "lamp"), (8.9, 13.6, "led"), (14.9, 4.7, "led"), (23.2, 10.2, "led"), (2.6, 13.9, "lamp")):
        x, z = at(x, y)
        mesh.box((x - 0.3, 0, z - 0.2), (x + 0.3, 0.1, z + 0.2), SMOOTH, PRINT, 0.02)
        mesh.box((x - 0.17, 0.09, z - 0.15), (x + 0.17, 0.135, z + 0.15), name, (255, 255, 255), 0)


def marks():
    for letter, (cx, cy) in (("a", (3.95, 3.0)), ("b", (19.6, 3.0))):
        x, z = at(cx, cy)
        plan.zone(f"site_{letter}", (x, 1.2, z), (8, 2.2, 8))
        for a, b in (((x - 4, z - 3.75), (x + 4, z - 3.75)), ((x - 4, z + 3.75), (x + 4, z + 3.75)), ((x - 3.75, z - 3.5), (x - 3.75, z + 3.5)), ((x + 3.75, z - 3.5), (x + 3.75, z + 3.5))):
            kit.hazard_ground(a, b, 0.5, 0.2)
        ground(letter, x, z, 2.6, 2.6, 0, 0.2, (40, 52, 58), 0.9, "markings")
    # Arrows and letters at the ways to the targets, painted on the sheets
    for x, y, w, letter in ((5.9, 5.6, 2.2, "a"), (0.55, 5.6, 3.2, "a"), (15.75, 5.35, 3.0, "b"), (21.0, 5.35, 2.45, "b")):
        (x0, z), (x1, _) = at(x, y + 0.175), at(x + w, y)
        face = Face(np.array((x0, 0, z - 0.22)), np.array((x1, 2.7, z + 0.22)), "+z")
        face.mark(letter, (x0 + x1) / 2, 1.15, 1.1, 1.1, (196, 58, 44) if letter == "a" else (44, 116, 196), 0.95, -0.02)
    plan.zone("buy_attack", (0, 1.5, 19.0), (15.4, 3, 7.8))
    plan.zone("buy_defend", (at(11.8, 0)[0], 1.5, -19.2), (19, 3, 8))
    for middle_x in (-PITCH / 2, PITCH / 2):
        for i in range(4):
            for k in range(3):
                plan.spawn(middle_x - 2.4 + i * 1.6, 18.7 + k * 1.45, 0, "attack")
    for i in range(6):
        for k in range(4):
            x = -3.3 + i * 1.45
            plan.spawn(round(x, 2), round(-21.6 + k * 1.5, 2), 180, "defend")


def dust():
    """Nobody has cleaned the switch for years: grey fluff in the corners, finger marks on the metal."""
    time = Weather(plan.boxes, plan.size)
    inside = lambda x, z, y: abs(y) < 0.25 and abs(x) < SIDE - 1 and NORTH + 1 < z < FRONT - 0.6
    time.scatter("dust", 16, (1.2, 2.6), (150, 156, 154), 0.35, where=inside)
    time.scatter("litter", 5, (1.0, 1.6), (170, 172, 168), 0.35, where=inside)
    time.scatter("crackle", 6, (1.2, 2.2), alpha=0.25, where=inside)
    rng = np.random.default_rng(12)
    for x, z in ((-30.3, -6.9), (30.3, -6.9), (-30.2, 16.6), (30.3, 16.6), (-30.3, 3.4), (30.3, 4.6), (7.4, -22.6), (-8.0, -22.7)):
        for _ in range(26):
            p = np.array((x, 0.03, z)) + rng.normal(0, 1, 3) * (0.32, 0.03, 0.32)
            base = 0.2 if z < -8.7 and abs(x) > 12 else 0
            p[1] = base + min(abs(p[1]), 0.08) + 0.01
            q = p + rng.normal(0, 1, 3) * (0.35, 0.05, 0.35)
            q[1] = min(max(q[1], base + 0.01), base + 0.1)
            mesh.tube([p, (p + q) / 2 + (0, 0.03, 0), q], 0.008, "cloth", shade((176, 178, 174), rng.uniform(0.8, 1.1)), 4, 0.1)


def decoration():
    d = plan.decor
    kinds = ("carton", "crate_small", "barrel", "bucket", "canister", "cone")
    places = []
    # In front of every wall, on both sides, where there is room
    for low, high, kind in plan.boxes:
        if kind != METAL or high[1] < 1.4 or low[1] > 0.3 or high[1] > 5:
            continue
        for face in around(low, high):
            for a in np.arange(face.start + 0.9, face.end - 0.7, 1.7):
                places.append((*face.point(a, 0, 0.55), {"+z": 0, "-z": 180, "+x": 90, "-x": 270}[("+" if face.sign > 0 else "-") + ("x" if face.axis == 0 else "z")]))
    for x in np.arange(-29, 30, 2.4):
        places.append((x, 0, NORTH + 0.6, 0))
    for z in np.arange(-21, 17, 2.4):
        places += [(-SIDE + 0.6, 0, z, 90), (SIDE - 0.6, 0, z, 270)]
    for i in range(8):
        middle_x = -SIDE + (i + 0.5) * PITCH
        places += [(middle_x - 2.7, 0, FRONT + 0.9, 0), (middle_x + 2.7, 0, FRONT + 0.9, 0), (middle_x - 2.8, 0, SOUTH - 1.2, 180), (middle_x + 2.8, 0, SOUTH - 1.2, 180)]
    x0, z0 = at(13.3, 9.0)
    places += [(x0 + 9.2, 0, z0 + 2 * k, 90) for k in range(4)] + [(x0 + 1.4 + 1.9 * k, 0, z0 + 8.4, 0) for k in range(4)]
    for x, _, z, yaw in places:
        y = float(plan.height(np.array(x), np.array(z)))
        d(x, y, z, yaw, *kinds)


def surroundings():
    """The table of the LAN party, seen by somebody who is as tall as a grain of rice."""
    mesh.group = "far"
    table = -3.4
    # Table with a grain that runs along it
    xs, zs = np.linspace(-190, 190, 96), np.linspace(-120, 150, 76)
    gx, gz = np.meshgrid(xs, zs, indexing="ij")
    grain = fractal(gx * 0.12, gz * 1.6, 26, 71, 4) + 0.5 * fractal(gx * 0.05, gz * 0.7, 40, 72, 3)
    tints = mix((150, 104, 66), (92, 60, 38), np.clip(0.5 + 0.8 * grain, 0, 1)).reshape(-1, 3)
    index = np.arange(gx.size).reshape(gx.shape)
    a, b, c, e = index[:-1, :-1].ravel(), index[1:, :-1].ravel(), index[1:, 1:].ravel(), index[:-1, 1:].ravel()
    colored("far", np.stack([gx, np.full_like(gx, table), gz], -1).reshape(-1, 3), np.tile((0, 1, 0), (gx.size, 1)), np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, e], 1)]), tints)
    mesh.box((-190, table - 9, -120), (190, table - 0.05, 150), "far", (104, 70, 44), 0, None, ("+y",))
    # Feet of the switch and the bottom of its case
    mesh.box((-32, -2.2, -24), (32, -1, 24), METAL, CASE, 0.1, 4)
    for x in (-26, 26):
        for z in (-18, 18):
            mesh.lathe((x, table, z), (0, 1, 0), [(0, 2.4), (1.2, 2.2)], "far", (24, 26, 28), 20)
    for i in range(8):
        x = -SIDE + (i + 0.5) * PITCH
        # The cables leave to the front and get lost between the things on the table.
        if i in PLUGGED:
            tint = PLUGGED[i]
            mesh.box((x - 2.1, 0.8, 24), (x + 2.1, 3.6, 29), SMOOTH, (222, 232, 234), 0.15, 2)
            mesh.box((x - 1.1, 1.1, 29), (x + 1.1, 3.2, 32), SMOOTH, tint, 0.3, 2)
            bend = (i - 3.5) * 16
            way = [(x, 2.2, 31), (x, 1.6, 42), (x + bend * 0.15, table + 0.9, 56), (x + bend * 0.5, table + 0.9, 80), (x + bend, table + 0.9, 108), (x + bend * 1.6, table + 0.9, 149), (x + bend * 1.7, table - 30, 156)]
            mesh.tube(way, 0.85, SMOOTH, tint, 12, 12)
    # Screen with the sign of the game, keyboard, mouse
    z = -96
    mesh.box((-88, 14, z - 5), (88, 112, z), "far", (22, 25, 28), 0.8)
    mesh.sheet((-85, 17, z + 0.1), (1, 0, 0), (0, 1, 0), 170, 92, "monitor")
    letters = {"S": [(0, 4, 3, 5), (0, 2, 1, 5), (0, 2, 3, 3), (2, 0, 3, 3), (0, 0, 3, 1)], "Z": [(0, 4, 3, 5), (2, 2.5, 3, 5), (1, 1.6, 2.6, 3.4), (0, 0, 1, 2.5), (0, 0, 3, 1)]}
    for left, name in ((-52, "S"), (8, "Z")):
        for x0, y0, x1, y1 in letters[name]:
            mesh.box((left + x0 * 14, 30 + y0 * 13, z + 0.15), (left + x1 * 14, 30 + y1 * 13, z + 0.6), "far", (20, 24, 27), 0)
    mesh.box((-10, table, z - 14), (10, 18, z - 6), "far", (30, 33, 36), 0.6)
    mesh.box((-34, table, z - 22), (34, table + 1.6, z + 4), "far", (30, 33, 36), 0.6)
    keys = np.random.default_rng(5)
    mesh.box((-86, table, -74), (30, table + 4, -34), "far", (38, 42, 46), 1.2)
    for row in range(5):
        x = -83.5
        while x < 25:
            wide = 6.4 if keys.random() < 0.86 else 11.0
            wide = 40 if row == 4 and -50 < x < -40 else wide
            wide = min(wide, 28 - x)
            mesh.box((x, table + 4, -72 + row * 7.4), (x + wide, table + 6.6, -66 + row * 7.4), "far", (246, 184, 0) if (row, round(x / 7)) in ((1, -9), (2, -10), (2, -9), (2, -8)) else (66, 72, 78), 0.6)
            x += wide + 1.0
    mesh.lathe((66, table, -48), (0, 1, 0), [(0, 9.0), (4, 9.4), (7.5, 7.6), (9.5, 4), (10, 0.1)], "far", (52, 58, 63), 26)
    # Mug, can, a slice of pizza on its box, dice
    mesh.lathe((-82, table, 8), (0, 1, 0), [(0, 13), (1, 14), (29, 14.4), (30, 14), (30, 12.8), (24, 12.6)], "far", (216, 60, 46), 40)
    mesh.lathe((-82, table + 24, 8), (0, 1, 0), [(0, 12.7), (0.02, 0.1)], "far", (44, 26, 16), 30)
    mesh.tube([(-95, table + 24, 8), (-104, table + 24, 8), (-107, table + 15, 8), (-104, table + 7, 8), (-95, table + 6, 8)], 1.9, "far", (216, 60, 46), 12, 6)
    mesh.lathe((86, table, 34), (0, 1, 0), [(0, 6.5), (2, 9), (38, 9), (41, 7.4), (42, 7.4), (42, 6.8), (41.4, 6.6), (41.4, 0.1)], "far", (40, 126, 206), 36)
    mesh.lathe((86, table + 13, 34), (0, 1, 0), [(0, 9.06), (12, 9.06)], "far", (238, 240, 240), 36, False)
    mesh.box((70, table, -26), (128, table + 5, 18), "far", (190, 156, 112), 0.5)
    mesh.box((74, table + 5, -22), (124, table + 5.6, 14), "far", (224, 196, 150), 0.3)
    mesh.lathe((99, table + 5.6, -4), (0, 1, 0), [(0, 17), (1.2, 17.4), (2.2, 16.6), (1.4, 15.4), (1.4, 0.1)], "far", (206, 138, 62), 40)
    mesh.lathe((99, table + 6.9, -4), (0, 1, 0), [(0, 15.4), (0.25, 15.2), (0.25, 0.1)], "far", (224, 168, 62), 40)
    for i in range(11):
        t, r = i * 2.4, 3.8 + 9.5 * ((i * 0.37) % 1)
        mesh.lathe((99 + math.cos(t) * r, table + 7.1, -4 + math.sin(t) * r), (0, 1, 0), [(0, 2.2), (0.35, 2.1), (0.35, 0.1)], "far", (172, 48, 36), 18)
    for x, y, z, side in ((-54, table, 58, 6), (-46, table, 66, 6)):
        mesh.box((x, y, z), (x + side, y + side, z + side), "far", (240, 238, 230), 0.8)
        for u, v in ((1.5, 1.5), (4.5, 4.5), (3, 3)):
            mesh.lathe((x + u, y + side, z + v), (0, 1, 0), [(0, 0.55), (0.03, 0.55), (0.03, 0.02)], "far", (26, 28, 30), 12, False)
    # The lid of the switch and its screws lie beside it.
    mesh.box((-70, table, 82), (-8, table + 1.2, 128), METAL, CASE, 0.3, 6)
    for x, z in ((44, 48), (49, 43), (40, 40), (54, 52)):
        mesh.lathe((x, table, z), (0, 1, 0), [(0, 1.9), (0.6, 1.9), (1.2, 1.1), (1.2, 0.05)], METAL, SILVER, 18)
        mesh.beam((x - 1, table + 1.2, z), (x + 1, table + 1.2, z), 0.3, 0.1, "far", (40, 44, 46))
    # The room behind the table, dark and out of focus
    wall, far = (104, 110, 128), 300
    for origin, right, w in (((-far, -90, -far), (1, 0, 0), 2 * far), ((far, -90, far), (-1, 0, 0), 2 * far), ((-far, -90, far), (0, 0, -1), 2 * far), ((far, -90, -far), (0, 0, 1), 2 * far)):
        mesh.sheet(origin, right, (0, 1, 0), w, 330, "far", wall, 60)
    mesh.sheet((-far, -90, far), (1, 0, 0), (0, 0, -1), 2 * far, 2 * far, "far", (52, 46, 44), 60)
    for x, y, w, h, tint in ((-190, 70, 70, 96, (196, 74, 52)), (-96, 126, 60, 44, (52, 118, 138)), (120, 88, 96, 64, (222, 178, 60))):
        mesh.box((x, y, -far + 0.5), (x + w, y + h, -far + 2), "far", tint, 0)
        mesh.box((x + 5, y + 5, -far + 2), (x + w - 5, y + h - 5, -far + 2.4), "far", shade(tint, 0.72), 0)
    # Shelf with boxes of games and an old computer
    for y in (20, 70, 120):
        mesh.box((-far + 1, y, -150), (-far + 46, y + 4, 130), "far", (120, 84, 54), 0)
        place = -146
        while place < 116:
            wide, tall = keys.uniform(6, 16), keys.uniform(20, 38)
            tone = [(182, 70, 52), (56, 110, 140), (214, 176, 72), (90, 128, 84), (206, 204, 196), (86, 74, 110)][int(keys.integers(0, 6))]
            mesh.box((-far + 6, y + 4, place), (-far + 40, y + 4 + tall, place + wide), "far", tone, 0)
            place += wide + (keys.uniform(8, 30) if keys.random() < 0.2 else 0.8)
    mesh.group = "map"


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    for part in (board, case, sockets, walls, middle, blocks, marks, decoration):
        part()
    dust()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    surroundings()
    plan.finish(folder, rays, large=1.2, narrow=3.4, amount=0.0, high=0.0, dark=0.6)


if __name__ == "__main__":
    main()
