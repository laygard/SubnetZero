"""Machines and furniture of the map "U-Boot", see uboot.py. Every part gets the box it has to fill: (low, high)."""
import math

import numpy as np

import map_kit as kit
from geometry import quads
from map_kit import BLACK, DARK, METAL, STEEL, WHITE, around, mesh, random, shade

HULL, CHROME, SCARLET, GRAPHITE = (84, 90, 98), (206, 210, 214), (158, 36, 28), (58, 62, 68)
SEA, IVORY, BRASS, OLIVE = (92, 124, 118), (214, 208, 188), (196, 158, 84), (104, 112, 84)
WOOD, LEATHER, LINEN, NAVY = "base:crate", (110, 46, 38), (208, 208, 200), (58, 72, 104)
SCREENS = {"-x": ("-x", "+z"), "+x": ("+x", "+z")}


def ring(center, axis, radius, thick, tint=CHROME):
    """Smooth ring around an axis."""
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0))
    other = np.cross(axis, side)
    n, m = (33, 7) if radius > 0.28 else (25, 6)
    a, b = np.linspace(0, 2 * math.pi, n), np.linspace(0, 2 * math.pi, m)
    out = np.cos(a)[:, None] * side + np.sin(a)[:, None] * other
    normals = (np.cos(b)[None, :, None] * out[:, None] + np.sin(b)[None, :, None] * axis).reshape(-1, 3)
    points = (center + np.repeat(out, m, 0) * radius) + normals * thick
    mesh.add(METAL, points, normals, quads(np.arange(n * m).reshape(n, m)), tint)


def wheel(center, axis, radius, tint=SCARLET):
    ring(center, axis, radius, 0.022, tint)
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 1, 0) if abs(axis[1]) < 0.9 else (1, 0, 0))
    for d in (side, np.cross(axis, side)):
        mesh.rod(center - d * radius, center + d * radius, 0.014, METAL, tint, 6, False)
    mesh.rod(center - axis * 0.08, center + axis * 0.04, 0.04, METAL, STEEL, 10)


def drum(center, axis, profile, tint, sides=36):
    mesh.lathe(center, axis, profile, METAL, tint, sides)


def bolts(center, axis, radius, count, size=0.028, tint=CHROME):
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0))
    other = np.cross(axis, side)
    for a in np.linspace(0, 2 * math.pi, count, endpoint=False):
        p = center + (side * math.cos(a) + other * math.sin(a)) * radius
        mesh.lathe(p, axis, [(0, size), (size * 1.2, size)], METAL, tint, 6, exact=True)


def tube(plan, x, z, number, top):
    """Missile tube through all decks."""
    for half, deep in ((1.18, 0.4), (0.4, 1.18), (1.08, 0.68), (0.68, 1.08), (0.89, 0.89)):
        plan.hidden((x - half, 0, z - deep), (x + half, top, z + deep), "round")
    drum((x, 0, z), (0, 1, 0), [(0, 1.23), (0.22, 1.23), (0.27, 1.2), (top, 1.2)], SCARLET, 48)
    for y in (1.55, 4.85, 7.9):
        drum((x, y, z), (0, 1, 0), [(0, 1.225), (0.13, 1.225)], shade(SCARLET, 0.72), 48)
        bolts((x, y + 0.13, z), (0, 1, 0), 1.205, 16, 0.016)
    drum((x, top - 0.5, z), (0, 1, 0), [(0, 1.2), (0.12, 1.34), (0.5, 1.34)], GRAPHITE, 48)
    side = -1 if z > 0 else 1
    # Towards the middle of the hall: hatch with a hand wheel, towards the hull the cables
    for y in (0.95, 4.1):
        c = np.array((x, y, z + side * 1.16))
        drum(c, (0, 0, side), [(0, 0.36), (0.1, 0.36), (0.12, 0.3)], shade(SCARLET, 0.8), 32)
        ring(c + (0, 0, side * 0.09), (0, 0, side), 0.335, 0.018)
        wheel(c + (0, 0, side * 0.13), (0, 0, side), 0.17, CHROME)
    for a in (-0.2, 0.0, 0.2):
        turn = math.pi / 2 * -side + a
        p = (x + 1.235 * math.cos(turn), z + 1.235 * math.sin(turn))
        mesh.rod((p[0], 0, p[1]), (p[0], top, p[1]), 0.035, METAL, (CHROME, BLACK, BRASS)[round((a + 0.2) / 0.2)], 10, False)
    for y in (2.35, 5.55):
        for turn in (0, math.pi):
            digits(number, (x, y, z), 1.2, turn, 0.62)


def digits(number, center, radius, turn, tall):
    """Number bent around a round body."""
    text = f"{number:02d}"
    for i, sign in enumerate(text):
        a0 = turn + (0.5 - i) * tall * 0.56 / radius
        u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["markings"], sign) if sign in kit.SHEETS["markings"] else kit.decals.window(kit.SHEETS["markings"], "line")
        columns = 7
        a = a0 + np.linspace(0.25, -0.25, columns) * tall * 1.0 / radius
        out = np.stack([np.cos(a), np.zeros(columns), np.sin(a)], 1)
        points, normals, uv = [], [], []
        for k in range(columns):
            for h in (0, 1):
                points.append(np.array(center) + out[k] * (radius + 0.006) + (0, (h - 0.5) * tall, 0))
                normals.append(out[k])
                uv.append((u0 + (u1 - u0) * k / (columns - 1), v1 + (v0 - v1) * h))
        mesh.add("markings", points, normals, quads(np.arange(columns * 2).reshape(columns, 2)), (236, 232, 220), np.array(uv), 0.95)


def rack(plan, low, high, tint=OLIVE):
    """Two torpedoes in a cradle, their noses towards the bow."""
    plan.boxes.append((low, high, "round"))
    y, deep = low[1], high[2] - low[2]
    for z in (low[2] + 0.06, high[2] - 0.06):
        mesh.box((low[0], y, z - 0.06), (high[0], y + 0.16, z + 0.06), METAL, GRAPHITE, 0.01)
    for x in np.linspace(low[0] + 0.35, high[0] - 0.35, 4):
        mesh.box((x - 0.07, y + 0.1, low[2]), (x + 0.07, y + 0.42, high[2]), METAL, GRAPHITE, 0.012)
        for z in (low[2] + 0.03, high[2] - 0.03, (low[2] + high[2]) / 2):
            mesh.box((x - 0.05, y + 0.4, z - 0.03), (x + 0.05, y + 0.86, z + 0.03), METAL, CHROME, 0.008)
    long, r = high[0] - low[0], deep / 4 - 0.02
    for z in (low[2] + deep / 4, high[2] - deep / 4):
        c = np.array((low[0], y + 0.44 + r, z))
        drum(c, (1, 0, 0), [(0.0, 0.03), (0.03, r * 0.5), (0.12, r * 0.8), (0.3, r)], SCARLET, 32)
        drum(c, (1, 0, 0), [(0.3, r), (long - 0.75, r), (long - 0.3, r * 0.45), (long - 0.1, r * 0.3)], tint, 32)
        for x in (0.32, 0.95, long - 0.85):
            drum(c + (x, 0, 0), (1, 0, 0), [(0, r + 0.006), (0.05, r + 0.006)], CHROME, 32)
        for a in range(4):
            d = np.array((0, math.cos(a * math.pi / 2 + 0.78), math.sin(a * math.pi / 2 + 0.78)))
            mesh.beam(c + (long - 0.62, 0, 0) + d * r * 0.62, c + (long - 0.3, 0, 0) + d * r * 0.62, 0.012, r * 0.72, METAL, GRAPHITE) if a % 2 else mesh.beam(c + (long - 0.62, 0, 0) + d * r * 0.62, c + (long - 0.3, 0, 0) + d * r * 0.62, r * 0.72, 0.012, METAL, GRAPHITE)
        for a in range(6):
            d = np.array((0, math.cos(a * math.pi / 3), math.sin(a * math.pi / 3)))
            mesh.beam(c + (long - 0.17, 0, 0), c + (long - 0.13, 0, 0) + d * r * 0.8, 0.07, 0.014, METAL, BRASS)


def torpedo_doors(x, y0=0.0):
    """Six breech doors in the wall at the bow."""
    for z in (-2.3, 2.3):
        for y in (0.94, 2.3, 3.75):
            for s in (-0.72, 0.72):
                c = np.array((x, y0 + y, z + s))
                drum(c, (1, 0, 0), [(0, 0.56), (0.06, 0.56), (0.06, 0.5), (0.1, 0.5), (0.12, 0.44)], IVORY, 40)
                ring(c + (0.065, 0, 0), (1, 0, 0), 0.535, 0.02)
                bolts(c + (0.1, 0, 0), (1, 0, 0), 0.46, 12, 0.02)
                wheel(c + (0.09, 0, 0), (1, 0, 0), 0.2, CHROME)
                mesh.box(c + (0, -0.12, 0.5), c + (0.12, 0.12, 0.62), METAL, GRAPHITE, 0.012)


def console(plan, low, high, side, screens="monitor"):
    """Desk with switches and a slanted board with screens behind it. side: where the crew sits, "-x" and so on."""
    plan.boxes.append((low, high, "round"))
    face = next(f for f in around(low, high) if f.sign == (1 if side[0] == "+" else -1) and f.axis == {"x": 0, "z": 2}[side[1]])
    deep = (high - low)[face.axis]
    y0, y1 = low[1], high[1]
    top, back = y0 + 0.74, max(deep * 0.45, 0.36)
    body = shade(SEA, 0.92)
    a0, a1 = face.start, face.end
    face.box(a0, y0, a1, y0 + 0.1, -deep, -0.06, METAL, BLACK, 0)
    face.box(a0, y0 + 0.1, a1, top - 0.04, -deep, -0.02, METAL, body, 0.012, 0.95)
    face.box(a0, top - 0.04, a1, top, -deep, 0, METAL, GRAPHITE, 0.012)
    face.box(a0, top, a1, y1, -deep, -deep + back * 0.5, METAL, body, 0.02, 0.95)
    # Slanted board from the desk up to the edge
    p, q = -deep + back, -deep + back * 0.5
    normal = kit.unit(face.normal * (y1 - top) + np.array((0, 1.0, 0)) * (p - q))
    right = face.right if face.way > 0 else -face.right
    mesh.add(METAL, [face.point(a0, top, p), face.point(a1, top, p), face.point(a1, y1, q), face.point(a0, y1, q)], np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], GRAPHITE)
    for a, way in ((a0, -1), (a1, 1)):
        flat = np.zeros(3)
        flat[face.along] = way
        mesh.add(METAL, [face.point(a, top, p), face.point(a, y1, q), face.point(a, top, q)], np.tile(flat, (3, 1)), [[0, 1, 2]], body)

    def on(a, h, half_a, half_h, material, tint, out=0.006):
        c = lambda u, v: face.point(a + u * half_a, top + (y1 - top) * (h + v * half_h), p + (q - p) * (h + v * half_h)) + normal * out
        mesh.add(material, [c(-1, -1), c(1, -1), c(1, 1), c(-1, 1)], np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], tint)

    count = max(1, round((a1 - a0) / 0.8))
    for i in range(count):
        a, half = a0 + (i + 0.5) * (a1 - a0) / count, (a1 - a0) / count / 2
        on(a, 0.56, half * 0.74, 0.36, METAL, CHROME, 0.004)
        on(a, 0.56, half * 0.66, 0.31, "scope" if (i + round(a0)) % 3 == 0 else "screen", (255, 255, 255), 0.008)
        for k in range(6):
            on(a + (k - 2.5) * half * 0.25, 0.09, half * 0.07, 0.035, "led" if random.random() < 0.5 else "lamp_red" if random.random() < 0.4 else METAL, WHITE, 0.008)
        # Keys and switches on the desk
        for r in range(3):
            for k in range(9):
                b = a + (k - 4) * half * 0.17
                d = -0.1 - r * 0.075
                if d - 0.05 > p:
                    face.box(b - half * 0.06, top, b + half * 0.06, top + 0.018, d - 0.05, d, METAL, ((210, 206, 190), (60, 64, 70), (180, 60, 44), (210, 206, 190))[(k * 7 + r * 3 + i) % 4], 0)
        face.box(a - half + 0.05, y0 + 0.16, a + half - 0.05, top - 0.1, -0.03, -0.004, METAL, shade(body, 0.88), 0.008)
        face.box(a + half - 0.14, y0 + 0.36, a + half - 0.09, y0 + 0.48, -0.01, 0.012, METAL, CHROME, 0.004)
    face.tube([(a0 + 0.06, top - 0.09, 0.035), (a1 - 0.06, top - 0.09, 0.035)], 0.014, CHROME, sides=8)


def table(plan, low, high, look=WOOD, tint=(176, 120, 84), cloth=None):
    """Table on chrome legs, bolted to the deck."""
    plan.boxes.append((low, high, "canopy"))
    y = high[1]
    mesh.box((low[0], y - 0.05, low[2]), high, look, tint, 0.015, 0.95)
    mesh.box((low[0] - 0.006, y - 0.045, low[2] - 0.006), (high[0] + 0.006, y - 0.012, high[2] + 0.006), METAL, CHROME, 0.004)
    along = 0 if high[0] - low[0] > high[2] - low[2] else 2
    middle = (low + high) / 2
    for share in (0.2, 0.8):
        p = middle.copy()
        p[along] = low[along] + (high[along] - low[along]) * share
        mesh.rod((p[0], low[1], p[2]), (p[0], y - 0.05, p[2]), 0.045, METAL, CHROME, 16, False)
        drum((p[0], low[1], p[2]), (0, 1, 0), [(0, 0.2), (0.02, 0.2), (0.05, 0.06)], GRAPHITE, 24)


def mess_table(plan, low, high):
    """Long table with two benches, all in one box."""
    plan.boxes.append((low, (high[0], low[1] + 0.8, high[2]), "canopy"))
    z = (low[2] + high[2]) / 2
    y = low[1]
    mesh.box((low[0], y + 0.75, z - 0.3), (high[0], y + 0.8, z + 0.3), WOOD, (184, 128, 92), 0.015, 0.95)
    mesh.box((low[0] - 0.005, y + 0.755, z - 0.305), (high[0] + 0.005, y + 0.788, z + 0.305), METAL, CHROME, 0.004)
    for x in (low[0] + 0.4, high[0] - 0.4):
        mesh.rod((x, y, z), (x, y + 0.75, z), 0.04, METAL, CHROME, 14, False)
    for s in (-1, 1):
        c = z + s * ((high[2] - low[2]) / 2 - 0.1)
        mesh.box((low[0], y + 0.4, c - 0.1), (high[0], y + 0.47, c + 0.1), "cloth", LEATHER, 0.03)
        for x in (low[0] + 0.25, high[0] - 0.25):
            mesh.rod((x, y, c), (x, y + 0.4, c), 0.022, METAL, CHROME, 10, False)


def bunks(plan, low, high, side):
    """Three beds one above the other, each with a mattress, blanket, pillow, curtain and lamp. Open towards side."""
    plan.boxes.append((low, high, "canopy"))
    face = next(f for f in around(low, high) if f.sign == (1 if side[0] == "+" else -1) and f.axis == {"x": 0, "z": 2}[side[1]])
    deep, y0 = (high - low)[face.axis], low[1]
    count = max(1, round((face.end - face.start) / 1.7))
    face.box(face.start, y0, face.end, high[1], -deep, -deep + 0.03, METAL, IVORY, 0, 0.95)
    face.box(face.start, high[1] - 0.05, face.end, high[1], -deep, 0, METAL, IVORY, 0.01, 0.95)
    for i in range(count + 1):
        a = min(max(face.start + i * (face.end - face.start) / count, face.start + 0.03), face.end - 0.03)
        face.box(a - 0.03, y0, a + 0.03, high[1] - 0.05, -deep, 0, METAL, IVORY, 0.01, 0.95)
    for i in range(count):
        a0, a1 = face.start + i * (face.end - face.start) / count + 0.03, face.start + (i + 1) * (face.end - face.start) / count - 0.03
        for k, y in enumerate((0.22, 0.98, 1.7)):
            y += y0
            blanket = shade(((58, 72, 104), (96, 64, 56), (70, 84, 72))[(i + k) % 3], random.uniform(0.85, 1.1))
            face.box(a0, y, a1, y + 0.05, -deep + 0.03, -0.01, METAL, GRAPHITE, 0.008)
            face.box(a0 + 0.02, y + 0.05, a1 - 0.02, y + 0.17, -deep + 0.05, -0.05, "cloth", LINEN, 0.045)
            face.box(a0 + 0.015, y + 0.06, a1 - 0.5, y + 0.2, -deep + 0.045, -0.04, "cloth", blanket, 0.05, 0.4)
            face.box(a1 - 0.42, y + 0.15, a1 - 0.06, y + 0.27, -deep + 0.12, -0.16, "cloth", (226, 226, 220), 0.055)
            face.tube([(a0 + 0.02, y + 0.26, -0.03), (a1 - 0.5, y + 0.26, -0.03)], 0.013, CHROME, sides=8)
            face.box(a1 - 0.3, y + 0.56, a1 - 0.14, y + 0.62, -deep + 0.03, -deep + 0.12, "lamp_warm" if (i + k) % 2 else METAL, WHITE, 0.01)
            if k < 2 and (i + k) % 2 == 0:
                # Curtain pushed to one side
                for j in range(9):
                    b = a0 + 0.02 + j * 0.055
                    face.flat(b, y + 0.2, b + 0.055, y + 0.7, -0.02 - 0.018 * (j % 2), "cloth", shade(NAVY, 0.8 + 0.3 * (j % 2)))
        for y in (0.02,):
            face.box(a0, y0 + y, a1, y0 + 0.21, -deep + 0.03, -0.02, METAL, shade(IVORY, 0.9), 0.008)
            for share in (0.3, 0.7):
                b = a0 + (a1 - a0) * share
                face.box(b - 0.07, y0 + 0.1, b + 0.07, y0 + 0.125, -0.02, 0.005, METAL, CHROME, 0.004)


def periscope(plan, low, high, top):
    """Chrome column with eyepiece and fold-out handles. Goes on up to the ceiling."""
    x, z, y = (low[0] + high[0]) / 2, (low[2] + high[2]) / 2, low[1]
    for half, deep in ((0.38, 0.2), (0.2, 0.38), (0.3, 0.3)):
        plan.hidden((x - half, y, z - deep), (x + half, high[1], z + deep), "round")
    drum((x, y, z), (0, 1, 0), [(0, 0.4), (0.06, 0.4), (0.12, 0.3), (0.5, 0.26)], GRAPHITE, 36)
    drum((x, y, z), (0, 1, 0), [(0.5, 0.17), (top - y, 0.17)], CHROME, 32)
    drum((x, y + 1.12, z), (0, 1, 0), [(0, 0.2), (0.05, 0.27), (0.62, 0.27), (0.68, 0.2)], GRAPHITE, 32)
    drum((x, y + 1.16, z), (0, 1, 0), [(0, 0.28), (0.04, 0.28)], CHROME, 32)
    drum((x, y + 1.7, z), (0, 1, 0), [(0, 0.28), (0.04, 0.28)], CHROME, 32)
    mesh.box((x - 0.36, y + 1.42, z - 0.12), (x - 0.18, y + 1.62, z + 0.12), METAL, BLACK, 0.03)
    drum((x - 0.34, y + 1.52, z), (-1, 0, 0), [(0, 0.075), (0.06, 0.09), (0.07, 0.06)], (30, 30, 32), 20)
    for s in (-1, 1):
        mesh.tube([(x, y + 1.24, z + s * 0.22), (x, y + 1.24, z + s * 0.36), (x - 0.1, y + 1.24, z + s * 0.44)], 0.024, METAL, BLACK, 12)
    drum((x, top - 0.25, z), (0, 1, 0), [(0, 0.24), (0.25, 0.34)], CHROME, 32)


def reactor(plan, low, high):
    """Pressure vessel with a bolted lid and control rods."""
    x, z, y = (low[0] + high[0]) / 2, (low[2] + high[2]) / 2, low[1]
    r, tall = min(high[0] - low[0], high[2] - low[2]) / 2, high[1] - low[1]
    for half, deep in ((0.97 * r, 0.38 * r), (0.38 * r, 0.97 * r), (0.74 * r, 0.74 * r), (0.88 * r, 0.56 * r), (0.56 * r, 0.88 * r)):
        plan.hidden((x - half, y, z - deep), (x + half, high[1], z + deep), "round")
    neck = tall - 0.55
    drum((x, y, z), (0, 1, 0), [(0, r), (0.3, r), (0.34, r * 0.94), (neck - 0.36, r * 0.94), (neck - 0.34, r), (neck - 0.04, r)], IVORY, 64)
    drum((x, y + neck - 0.04, z), (0, 1, 0), [(0, r), (0.16, r * 0.98), (0.24, r * 0.86), (0.4, r * 0.66), (0.48, r * 0.3)], SCARLET, 64)
    bolts((x, y + neck + 0.1, z), (0, 1, 0), r * 0.92, 28, 0.045)
    for h in np.arange(0.75, neck - 0.6, 0.72):
        drum((x, y + h, z), (0, 1, 0), [(0, r * 0.97), (0.1, r * 0.97)], CHROME, 64)
    for a in np.linspace(0, 2 * math.pi, 7)[:-1]:
        p = (x + math.cos(a) * r * 0.4, z + math.sin(a) * r * 0.4)
        mesh.rod((p[0], y + neck + 0.2, p[1]), (p[0], y + tall, p[1]), 0.06, METAL, CHROME, 14)
    for a in np.linspace(0, 2 * math.pi, 4, endpoint=False) + 0.4:
        d = np.array((math.cos(a), 0, math.sin(a)))
        c = np.array((x, y + min(1.5, neck * 0.55), z)) + d * r * 0.9
        drum(c, d, [(0, 0.3), (0.06, 0.3), (0.06, 0.24), (0.13, 0.24)], GRAPHITE, 32)
        bolts(c + d * 0.06, d, 0.27, 8, 0.018)
    for turn in (0.0, math.pi / 2, math.pi, -math.pi / 2):
        out = np.array((math.cos(turn), 0, math.sin(turn)))
        right = np.cross((0, 1, 0), out)
        u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["decals"], "warning")
        mesh.sheet(np.array((x, y + neck - 0.95, z)) + out * (r * 0.97 + 0.012) - right * 0.19, right, (0, 1, 0), 0.38, 0.38, "decals", WHITE, uv=(u0, v0, u1, v1))


def turbine(plan, low, high):
    """Steam turbine in its casing, lying along x, on a foundation."""
    y, z = low[1], (low[2] + high[2]) / 2
    wide, tall, long = high[2] - low[2], high[1] - low[1], high[0] - low[0]
    r = min(wide / 2, (tall - 0.35) / 2) - 0.02
    base = y + tall - 2 * r - 0.03
    plan.solid(low, (high[0], base + r * 0.55, high[2]), METAL, GRAPHITE, 0.03, 0.95)
    plan.hidden((low[0], base + r * 0.5, z - r), (high[0], base + r * 1.55, z + r), "round")
    plan.hidden((low[0], base + r * 1.5, z - r * 0.74), (high[0], high[1], z + r * 0.74), "round")
    c = np.array((low[0], base + r, z))
    parts = [(0.0, 0.5), (0.08, 0.72), (0.2, 0.72), (0.24, 0.96), (0.46, 1.0), (0.5, 0.8), (0.55, 0.8), (0.58, 0.96), (0.94, 0.96), (0.97, 0.7), (1.0, 0.4)]
    drum(c, (1, 0, 0), [(a * long, b * r) for a, b in parts], SEA, 48)
    for a in (0.12, 0.35, 0.525, 0.7, 0.83):
        size = np.interp(a, [p[0] for p in parts], [p[1] for p in parts]) * r
        drum(c + (a * long - 0.05, 0, 0), (1, 0, 0), [(0, size + 0.025), (0.1, size + 0.025)], CHROME, 48)
        bolts(c + (a * long + 0.05, 0, 0), (1, 0, 0), size + 0.005, 26, 0.016)
    for s in (-1, 1):
        mesh.box((low[0] + 0.24 * long, base + r - 0.07, z + s * r * 0.9 - 0.05), (low[0] + 0.94 * long, base + r + 0.07, z + s * r * 0.9 + 0.05), METAL, shade(SEA, 0.75), 0.012)
        for a in np.arange(0.28, 0.93, 0.06):
            mesh.lathe((low[0] + a * long, base + r + 0.07, z + s * (r * 0.9 + 0.015)), (0, 1, 0), [(0, 0.022), (0.04, 0.022)], METAL, CHROME, 6, exact=True)
    for face in around(low, np.array((high[0], base + r * 0.55, high[2]))):
        if face.axis == 2:
            for i, a in enumerate(np.arange(face.start + 0.5, face.end - 0.3, 0.9)):
                face.decal(("gauge", "louvre", "switches")[i % 3], a, y + 0.42, 0.32, 0.32, out=0.012)


def battery(plan, low, high):
    """Block of accumulator cells in two layers, with copper bars on top of each."""
    plan.boxes.append((low, high, "round"))
    size, y = high - low, low[1]
    nx, nz = max(1, round(size[0] / 0.44)), max(1, round(size[2] / 0.4))
    mesh.box((low[0], y, low[2]), (high[0], y + 0.12, high[2]), METAL, GRAPHITE, 0.01)
    for k, y0 in enumerate((0.12, 1.26)):
        mesh.box((low[0], y + y0 + 0.98, low[2]), (high[0], y + y0 + 1.02, high[2]), METAL, GRAPHITE, 0) if k == 0 else None
        for i in range(nx):
            for j in range(nz):
                a = low + (size[0] * i / nx + 0.015, y0, size[2] * j / nz + 0.015)
                b = np.array((low[0] + size[0] * (i + 1) / nx - 0.015, y + y0 + 0.84, low[2] + size[2] * (j + 1) / nz - 0.015))
                edge = i in (0, nx - 1) or j in (0, nz - 1)
                if not edge and k == 0:
                    continue
                mesh.box(a, b, METAL, shade((52, 60, 66), random.uniform(0.9, 1.15)), 0.012, None, ("-y",))
                m = (a + b) / 2
                for s, tint in ((-0.1, SCARLET), (0.1, (50, 80, 130))):
                    mesh.rod((m[0] + s, b[1], m[2]), (m[0] + s, b[1] + 0.05, m[2]), 0.022, METAL, tint, 10)
        for j in range(nz):
            z = low[2] + size[2] * (j + 0.5) / nz
            mesh.box((low[0] + 0.1, y + y0 + 0.88, z - 0.025), (high[0] - 0.1, y + y0 + 0.9, z + 0.025), METAL, (204, 122, 74), 0)
    for x in (low[0], high[0] - 0.05):
        for z in (low[2], high[2] - 0.05):
            mesh.box((x, y, z), (x + 0.05, high[1], z + 0.05), METAL, (206, 164, 48), 0.006)
    for z in (low[2], high[2] - 0.04):
        mesh.box((low[0], high[1] - 0.05, z), (high[0], high[1], z + 0.04), METAL, (206, 164, 48), 0.006)
    for x in (low[0], high[0] - 0.04):
        mesh.box((x, high[1] - 0.05, low[2]), (x + 0.04, high[1], high[2]), METAL, (206, 164, 48), 0.006)


def pump(plan, low, high, tint=SEA):
    """Motor and pump on one shaft, lying along the longer side."""
    plan.boxes.append((low, high, "round"))
    size, axis = high - low, 0 if high[0] - low[0] >= high[2] - low[2] else 2
    way, y = np.eye(3)[axis], low[1]
    long, deep = size[axis], size[2 - axis]
    mesh.box(low, (high[0], y + 0.24, high[2]), METAL, GRAPHITE, 0.02, 0.95)
    r = min(deep / 2 - 0.05, (size[1] - 0.3) / 2)
    c = (low + high) / 2
    c[1], c[axis] = y + 0.26 + r, low[axis]
    drum(c, way, [(0.05 * long, r * 0.5), (0.08 * long, r * 0.86), (0.5 * long, r * 0.86), (0.53 * long, r * 0.45), (0.6 * long, r * 0.3)], tint, 40)
    for a in np.linspace(0, 2 * math.pi, 24, endpoint=False):
        side = np.eye(3)[2 - axis]
        d = side * math.cos(a) + np.array((0, 1, 0)) * math.sin(a)
        mesh.beam(c + way * 0.1 * long + d * r * 0.88, c + way * 0.48 * long + d * r * 0.88, 0.014, r * 0.1, METAL, shade(tint, 0.85)) if abs(math.cos(a)) < 0.7 else mesh.beam(c + way * 0.1 * long + d * r * 0.88, c + way * 0.48 * long + d * r * 0.88, r * 0.1, 0.014, METAL, shade(tint, 0.85))
    drum(c, way, [(0.6 * long, r * 0.4), (0.62 * long, r), (0.86 * long, r), (0.9 * long, r * 0.6), (0.99 * long, r * 0.5)], SCARLET, 40)
    drum(c, way, [(0.93 * long, r * 0.66), (0.98 * long, r * 0.66)], CHROME, 32)
    top = c + way * 0.74 * long
    mesh.rod(top, (top[0], high[1], top[2]), r * 0.34, METAL, CHROME, 20)


def tanks(plan, low, high, tint=(70, 110, 150)):
    """Upright bottles for compressed air, side by side, held by straps."""
    plan.boxes.append((low, high, "round"))
    size, y = high - low, low[1]
    r = 0.24
    nx, nz = max(1, int(size[0] / (2 * r))), max(1, int(size[2] / (2 * r)))
    mesh.box(low, (high[0], y + 0.1, high[2]), METAL, GRAPHITE, 0.01)
    for i in range(nx):
        for j in range(nz):
            x, z = low[0] + size[0] * (i + 0.5) / nx, low[2] + size[2] * (j + 0.5) / nz
            w = min(size[0] / nx, size[2] / nz) / 2 - 0.008
            drum((x, y + 0.1, z), (0, 1, 0), [(0, w * 0.9), (0.04, w), (size[1] - 0.62, w), (size[1] - 0.45, w * 0.8), (size[1] - 0.35, w * 0.35), (size[1] - 0.28, w * 0.3)], shade(tint, random.uniform(0.9, 1.08)), 32)
            mesh.rod((x, y + size[1] - 0.2, z), (x, y + size[1] - 0.06, z), 0.03, METAL, BRASS, 12)
    for h in (0.6, size[1] - 0.9):
        for z in (low[2], high[2] - 0.03):
            mesh.box((low[0], y + h, z), (high[0], y + h + 0.07, z + 0.03), METAL, CHROME, 0.006)
        for x in (low[0], high[0] - 0.03):
            mesh.box((x, y + h, low[2]), (x + 0.03, y + h + 0.07, high[2]), METAL, CHROME, 0.006)


def galley(plan, low, high, side):
    """Steel counter with a stove, a sink and drawers."""
    plan.boxes.append((low, high, "base:metal"))
    face = next(f for f in around(low, high) if f.sign == (1 if side[0] == "+" else -1) and f.axis == {"x": 0, "z": 2}[side[1]])
    deep, y0, y1 = (high - low)[face.axis], low[1], high[1]
    face.box(face.start, y0, face.end, y0 + 0.1, -deep, -0.05, METAL, BLACK, 0)
    face.box(face.start, y0 + 0.1, face.end, y1 - 0.04, -deep, -0.02, METAL, (184, 188, 190), 0.01, 0.95)
    face.box(face.start, y1 - 0.04, face.end, y1, -deep, 0, METAL, CHROME, 0.01, 0.95)
    count = max(2, round((face.end - face.start) / 0.62))
    for i in range(count):
        a, half = face.start + (i + 0.5) * (face.end - face.start) / count, (face.end - face.start) / count / 2
        face.box(a - half + 0.02, y0 + 0.14, a + half - 0.02, y1 - 0.08, -0.03, -0.002, METAL, (196, 200, 202), 0.008)
        face.box(a - half * 0.6, y1 - 0.18, a + half * 0.6, y1 - 0.155, -0.01, 0.022, METAL, GRAPHITE, 0.005)
        p = face.point(a, y1, -deep / 2)
        if i < 2:
            for s in (-0.13, 0.13):
                q = face.point(a, y1, -deep / 2 + s)
                drum(q, (0, 1, 0), [(0, 0.11), (0.012, 0.11), (0.014, 0.09)], BLACK, 28)
            for k in range(3):
                drum(face.point(a + (k - 1) * 0.12, y1 - 0.12, -0.004), face.normal, [(0, 0.022), (0.03, 0.018)], BLACK, 14)
        elif i == count - 1:
            face.box(a - half * 0.7, y1 + 0.001, a + half * 0.7, y1 + 0.006, -deep + 0.1, -0.1, METAL, GRAPHITE, 0)
            mesh.tube([face.point(a, y1, -deep + 0.07), face.point(a, y1 + 0.28, -deep + 0.07), face.point(a, y1 + 0.28, -deep + 0.25)], 0.014, METAL, CHROME, 10)


def bed(plan, low, high):
    """Bed of the captain, wood with a blanket."""
    plan.boxes.append((low, high, "canopy"))
    mesh.box(low, (high[0], low[1] + 0.34, high[2]), WOOD, (150, 92, 62), 0.02, 0.95)
    mesh.box((low[0] + 0.03, low[1] + 0.3, low[2] + 0.03), (high[0] - 0.03, high[1] - 0.06, high[2] - 0.03), "cloth", LINEN, 0.07)
    mesh.box((low[0] + 0.6, low[1] + 0.36, low[2] + 0.01), (high[0] - 0.02, high[1] - 0.015, high[2] - 0.01), "cloth", (88, 34, 36), 0.08, 0.5)
    for z in (0.3, 0.72):
        c = low[2] + (high[2] - low[2]) * z
        mesh.box((low[0] + 0.08, high[1] - 0.09, c - 0.36), (low[0] + 0.5, high[1] + 0.05, c + 0.36), "cloth", (230, 228, 220), 0.06)


def wood_cabinet(plan, low, high, side, tint=(142, 84, 56)):
    """Wardrobe or bookshelf made of dark wood with brass fittings."""
    plan.boxes.append((low, high, "base:crate"))
    mesh.box(low, high, WOOD, tint, 0.015, 0.95)
    face = next(f for f in around(low, high) if f.sign == (1 if side[0] == "+" else -1) and f.axis == {"x": 0, "z": 2}[side[1]])
    count = max(1, round((face.end - face.start) / 0.5))
    for i in range(count):
        a0, a1 = face.start + i * (face.end - face.start) / count + 0.02, face.start + (i + 1) * (face.end - face.start) / count - 0.02
        for y0, y1 in ((0.06, 0.78), (0.82, high[1] - low[1] - 0.06)):
            face.box(a0, low[1] + y0, a1, low[1] + y1, 0, 0.022, WOOD, shade(tint, 1.12), 0.008)
            face.box(a0 + 0.07, low[1] + y0 + 0.07, a1 - 0.07, low[1] + y1 - 0.07, 0.015, 0.03, WOOD, shade(tint, 0.92), 0.008)
        h = a1 - 0.045 if i % 2 == 0 else a0 + 0.045
        face.box(h - 0.012, low[1] + 0.95, h + 0.012, low[1] + 1.1, 0.02, 0.05, METAL, BRASS, 0.005)
        face.box(h - 0.012, low[1] + 0.6, h + 0.012, low[1] + 0.7, 0.02, 0.05, METAL, BRASS, 0.005)


def workbench(plan, low, high, side):
    plan.boxes.append((low, high, "base:metal"))
    face = next(f for f in around(low, high) if f.sign == (1 if side[0] == "+" else -1) and f.axis == {"x": 0, "z": 2}[side[1]])
    deep, y0, y1 = (high - low)[face.axis], low[1], high[1]
    back = face.normal * 0.04
    mesh.box(np.maximum(low, low - back), np.minimum(high, high - back) - (0, 0.08, 0), METAL, (60, 84, 112), 0.012, 0.95)
    face.box(face.start, y1 - 0.08, face.end, y1, -deep, 0, WOOD, (196, 158, 120), 0.012, 0.95)
    count = max(2, round((face.end - face.start) / 0.6))
    for i in range(count):
        a0, a1 = face.start + (face.end - face.start) * i / count + 0.02, face.start + (face.end - face.start) * (i + 1) / count - 0.02
        for k in range(4):
            y = y0 + 0.08 + k * (y1 - y0 - 0.2) / 4
            face.box(a0, y, a1, y + (y1 - y0 - 0.2) / 4 - 0.02, -0.05, -0.02, METAL, (74, 100, 130), 0.006)
            face.box((a0 + a1) / 2 - 0.1, y + 0.11, (a0 + a1) / 2 + 0.1, y + 0.13, -0.03, 0.004, METAL, CHROME, 0.004)


def bench_press(plan, low, high):
    """Weights on a stand above a padded bench."""
    plan.boxes.append((low, high, "canopy"))
    y, z = low[1], (low[2] + high[2]) / 2
    mesh.box((low[0] + 0.3, y + 0.42, z - 0.15), (high[0], y + 0.52, z + 0.15), "cloth", (40, 40, 44), 0.03)
    for x in (low[0] + 0.45, high[0] - 0.2):
        mesh.box((x - 0.03, y, z - 0.2), (x + 0.03, y + 0.42, z + 0.2), METAL, SCARLET, 0.008)
    for s in (-1, 1):
        mesh.box((low[0] + 0.22, y, z + s * 0.36 - 0.03), (low[0] + 0.28, y + 0.95, z + s * 0.36 + 0.03), METAL, SCARLET, 0.008)
        for k, r in enumerate((0.22, 0.2, 0.15)):
            drum((low[0] + 0.25, y + 0.88, z + s * (0.4 + k * 0.035)), (0, 0, s), [(0, r), (0.03, r)], BLACK, 32)
    mesh.rod((low[0] + 0.25, y + 0.88, low[2]), (low[0] + 0.25, y + 0.88, high[2]), 0.014, METAL, CHROME, 12)


def sauna(plan, low, high):
    """Wooden steps to sit on."""
    plan.boxes.append((low, high, "canopy"))
    y = low[1]
    count = 9
    for k in range(count):
        x0 = low[0] + (high[0] - low[0]) * k / count
        mesh.box((x0 + 0.012, y + 0.9, low[2]), (x0 + (high[0] - low[0]) / count - 0.012, high[1] - 0.15, high[2]), WOOD, (222, 184, 142), 0.008, 0.95)
    mesh.box((low[0], y, low[2] + 0.05), (high[0], y + 0.9, high[2]), WOOD, (190, 150, 112), 0.01, 0.95)
