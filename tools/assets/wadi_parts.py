"""Parts of the houses of the map "Wadi": whitewashed walls with blue doors, shutters, lattices, awnings and flat roofs, and barrel vaults."""
import math

import numpy as np

import map_edges as edges
import map_kit as kit
import stones
import fischerdorf as harbour
from geometry import linear, quads, unit
from houses import PICTURES
from map_kit import METAL, WOOD, Face, around, mesh, random, shade
from map_scenery import RUBBLE, STUCCO, TILES, cloth
from plants import own_numbers

WHITE, OCHRE, STONE, SANDY = (255, 254, 251), (244, 222, 182), (242, 234, 218), (240, 232, 218)
BLUE, SKY, DEEP, FADED = (52, 104, 168), (112, 160, 204), (38, 74, 132), (138, 168, 188)
BEAM, IRON, LINEN = (206, 172, 134), (52, 50, 50), (238, 228, 206)
BLUES = (BLUE, SKY, DEEP, BLUE, FADED)
FLAGS, ROCK, SAND = "base:sandstone", "base:rock", "base:pale_sand"  # see wadi_textures.py
PAINT = STUCCO  # The wood of the game is so dark that no paint would show on it.
STRIPES = ((BLUE, LINEN), ((196, 84, 58), LINEN), ((222, 164, 74), LINEN), ((84, 134, 128), LINEN))


def slab(*args, near=True):
    """Wing of a shutter in bright paint. High above the street its slats are only drawn as shadows."""
    face, hinge, end, y, height, out, angle, tint = args
    if not near and angle == 0:
        a, b = sorted((hinge, end))
        face.box(a + 0.006, y, b - 0.006, y + height, 0.0, out + 0.03, PAINT, tint, 0)
        for i in range(6):
            low = y + 0.1 + (height - 0.2) * i / 6
            face.flat(a + 0.06, low, b - 0.06, low + (height - 0.2) * 0.07, out + 0.0325, "cloth", shade(tint, 0.38))
        return
    if angle:
        first = len(mesh.pieces)
        harbour.slab(*args)
        for piece in mesh.pieces[first:]:
            piece["material"] = PAINT
        return
    # Frame and slats that lean, each of them only as many sides as one can see
    a, b = sorted((hinge, end))
    a, b, front = a + 0.005, b - 0.005, out + 0.034
    for p, q, r, t in ((a, y, a + 0.05, y + height), (b - 0.05, y, b, y + height), (a + 0.05, y, b - 0.05, y + 0.07), (a + 0.05, y + height - 0.07, b - 0.05, y + height)):
        face.flat(p, q, r, t, front, PAINT, shade(tint, random.uniform(0.93, 1.05)))
    for p, way in ((a, -1), (b, 1)):
        side = np.zeros(3)
        side[face.along] = way
        mesh.add(PAINT, [face.point(p, y, 0), face.point(p, y, front), face.point(p, y + height, front), face.point(p, y + height, 0)], [side] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, 0.88))
    mesh.add(PAINT, [face.point(a, y + height, 0), face.point(b, y + height, 0), face.point(b, y + height, front), face.point(a, y + height, front)], [(0, 1, 0)] * 4, [[0, 1, 2], [0, 2, 3]], tint)
    face.flat(a + 0.05, y + 0.07, b - 0.05, y + height - 0.07, out + 0.006, "cloth", shade(tint, 0.3))
    count = 6
    for i in range(count):
        if random.random() < 0.05:
            continue
        low = y + 0.075 + i * (height - 0.15) / count
        high = low + (height - 0.15) / count * 0.86
        mesh.add(PAINT, [face.point(a + 0.05, low, front - 0.004), face.point(b - 0.05, low, front - 0.004), face.point(b - 0.05, high, out + 0.01), face.point(a + 0.05, high, out + 0.01)], [unit(face.normal + (0, 0.45, 0))] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, random.uniform(0.86, 0.98)))


class Fronts:
    """Knows which pieces of wall are free, so that nothing is hung behind another house or on top of something else."""

    def __init__(self, plan):
        boxes = [box for box in plan.boxes if box[2] != "border"]
        self.lows, self.highs = np.array([b[0] for b in boxes]), np.array([b[1] for b in boxes])
        self.plan, self.taken = plan, []

    def solid(self, points):
        points = np.atleast_2d(points)
        return ((self.lows[None] < points[:, None]) & (self.highs[None] > points[:, None])).all(2).any(1)

    def free(self, face, a, y, wide, high, out=0.3, room=0.06):
        """a: middle, y: lower edge. The wall has to go on behind it, and nothing may stand in front of it."""
        size = self.plan.size
        front = face.point(a, y, 0.1)
        if abs(front[0]) > size[0] or abs(front[2]) > size[1] or y + high > face.top - 0.02:
            return False
        key = (face.axis, round(face.plane, 1), face.sign)
        rows = [(p, h) for p in np.linspace(a - wide / 2, a + wide / 2, max(3, round(wide / 0.4) + 1)) for h in np.linspace(y + 0.06, y + high, max(3, round(high / 0.4) + 1))]
        if not self.solid([face.point(p, h, -0.05) for p, h in rows]).all():
            return False
        if self.solid([face.point(p, h, o) for p, h in rows for o in (0.05, out)]).any():
            return False
        rect = (a - wide / 2 - room, a + wide / 2 + room, y - room, y + high + room)
        if any(k == key and rect[0] < r[1] and rect[1] > r[0] and rect[2] < r[3] and rect[3] > r[2] for k, r in self.taken):
            return False
        return True

    def take(self, face, a, y, wide, high):
        self.taken.append(((face.axis, round(face.plane, 1), face.sign), (a - wide / 2, a + wide / 2, y, y + high)))

    def floor(self, face, a):
        x, _, z = face.point(a, 0, 0.35)
        return float(self.plan.height(np.array(x), np.array(z)))


def panel(face, outline, out0, out1, material, tint):
    """Upright board with any convex outline: (along, y)."""
    a, b = sorted((face.plane + out0 * face.sign, face.plane + out1 * face.sign))
    mesh.extrude(outline, a, b, face.axis, material, tint)


def arch_ring(face, a, spring, radius, wide, out0, out1, material, tint, count=9, tone=0.1, rise=1.0):
    """Stones around an arch, each with its own shade. rise: height of the arch in relation to a round one."""
    for i in range(count):
        t0, t1 = math.pi * i / count, math.pi * (i + 1) / count
        points = [(a - math.cos(t) * r, spring + math.sin(t) * (radius * rise + r - radius)) for t, r in ((t0 + 0.008, radius), (t1 - 0.008, radius), (t1 - 0.008, radius + wide), (t0 + 0.008, radius + wide))]
        panel(face, points, out0, out1, material, shade(tint, random.uniform(1 - tone, 1.02)))
        # Mortar, otherwise the wall behind shows between the stones.
        points = [(a - math.cos(t) * r, spring + math.sin(t) * (radius * rise + r - radius)) for t, r in ((t1 - 0.012, radius + 0.012), (t1 + 0.012, radius + 0.012), (t1 + 0.012, radius + wide - 0.012), (t1 - 0.012, radius + wide - 0.012))]
        if i < count - 1:
            panel(face, points, out0, out1 - 0.012, material, shade(tint, 0.7))


# ---------- Doors and windows ----------

def door(face, a, base, width=1.15, height=2.25, tint=BLUE, frame=STONE, studs=True, step=True):
    """Arched door of boards with nails and rings, below an arch of hewn stones."""
    half, spring = width / 2, base + height - width / 2
    for s in (-1, 1):
        rows = 4
        for i in range(rows):
            y0, y1 = base + (spring - base) * i / rows, base + (spring - base) * (i + 1) / rows
            p, q = sorted((a + s * half, a + s * (half + (0.2 if i % 2 else 0.26))))
            face.box(p, y0 + 0.006, q, y1 - 0.006, -0.02, 0.085, STUCCO, shade(frame, random.uniform(0.9, 1.03)), 0.012)
    arch_ring(face, a, spring, half, 0.22, -0.02, 0.09, STUCCO, frame)
    count = 7
    for i in range(count):
        p, q = a - half + width * i / count, a - half + width * (i + 1) / count
        rise = [math.sqrt(max(half * half - (v - a) ** 2, 0)) for v in (p, (p + q) / 2, q)]
        panel(face, [(p + 0.004, base + 0.03), (q - 0.004, base + 0.03), (q - 0.004, spring + rise[2]), ((p + q) / 2, spring + rise[1]), (p + 0.004, spring + rise[0])], 0.0, 0.04, PAINT, shade(tint, random.uniform(0.84, 1.08)))
    face.box(a - 0.02, base + 0.03, a + 0.02, base + height - 0.02, 0.035, 0.052, PAINT, shade(tint, 0.72), 0)
    if studs:
        for level in (0.4, 1.45):
            for i in range(5):
                p = a - half + width * (i + 0.5) / 5
                mesh.lathe(face.point(p, base + level, 0.038), face.normal, [(0, 0.024), (0.018, 0.004)], METAL, (126, 104, 70), 5, False, exact=True)
        for s in (-1, 1):
            place = face.point(a + s * 0.14, base + 1.16, 0.055)
            turn = np.linspace(0, 2 * math.pi, 9)
            ring = [place + face.right * math.cos(t) * 0.05 + np.array((0, math.sin(t) * 0.05 - 0.04, 0)) for t in turn]
            edges.strand(ring, 0.009, METAL, (150, 122, 74), 4)
    if step:
        face.box(a - half - 0.2, base - 0.02, a + half + 0.2, base + 0.05, 0, 0.13, ROCK, shade(frame, 0.92), 0.015)
    face.dirt(a - half, a + half, base + 0.03, 0.45, 0.8, 0.044)


def window(face, a, y, width=0.85, height=1.15, tint=BLUE, near=True, state=None):
    """Deep window with a white frame. state: open, shut or barred."""
    state = state or str(random.choice(("open", "shut", "barred"), p=(0.45, 0.3, 0.25)))
    out, half = 0.09, width / 2
    for p, q, r, t in ((a - half - 0.12, y - 0.02, a - half, y + height + 0.13), (a + half, y - 0.02, a + half + 0.12, y + height + 0.13), (a - half, y + height, a + half, y + height + 0.13)):
        face.box(p, q, r, t, -0.02, out, STUCCO, WHITE, 0.014 if near else 0)
    # Not ROCK: the photo of rough stones makes ragged ends out of something this thin.
    face.box(a - half - 0.18, y - 0.1, a + half + 0.18, y, -0.02, 0.13, STUCCO, STONE, 0.02 if near else 0)
    tint = shade(tint, random.uniform(0.85, 1.08))
    if state == "shut":
        for s in (-1, 1):
            slab(face, a + s * half, a, y, height, 0.025, 0.0, tint, near=near)
    else:
        face.flat(a - half, y, a + half, y + height, 0.012, "window", shade((92, 104, 112), random.uniform(0.6, 1.2)))
        for p, q, r, t in ((a - 0.022, y, a + 0.022, y + height), (a - half, y + height * 0.6, a + half, y + height * 0.6 + 0.04), (a - half, y, a - half + 0.05, y + height), (a + half - 0.05, y, a + half, y + height), (a - half, y, a + half, y + 0.05), (a - half, y + height - 0.05, a + half, y + height)):
            face.box(p, q, r, t, 0.01, 0.04, PAINT, tint, 0)
        if random.random() < 0.4:
            edge = random.choice((-1, 1)) * half
            face.flat(a + edge, y + 0.05, a + edge * random.uniform(0.1, 0.5), y + height, 0.0145, "cloth", (206, 196, 176))
        elif random.random() < 0.25:
            face.decal("shatter", a, y + height * 0.4, width * 0.8, height * 0.6, out=0.0155, sheet="scars")
    if state == "barred":
        # Forged grille: upright bars, two bands and rings between them
        for i in range(1, 6):
            p = a - half + width * i / 6
            mesh.rod(face.point(p, y, 0.095), face.point(p, y + height, 0.095), 0.008, METAL, IRON, 5, False)
        for h in (0.3, 0.72):
            face.box(a - half, y + height * h, a + half, y + height * h + 0.022, 0.086, 0.104, METAL, IRON, 0)
    if state == "open":
        for s in (-1, 1):
            if random.random() < 0.06:
                continue
            hinge = a + s * (half + 0.02)
            slab(face, hinge, hinge + s * half, y, height, out + 0.005, 0.0 if near else float(random.choice((0.0, 0.0, 0.0, 0.7))), tint, near=near)
    for s in (-1, 1):
        if random.random() < 0.8:
            face.decal(str(random.choice(["streak_1", "streak_2"])), a + s * half, y - 0.6, 0.3, random.uniform(0.7, 1.0), (214, 196, 166), random.uniform(0.35, 0.8), 0.005, sheet="wear")


def niche_window(face, a, y, size=0.5):
    """Small vent of tiles with a pattern of holes."""
    face.box(a - size / 2 - 0.05, y - 0.05, a + size / 2 + 0.05, y + size + 0.05, -0.02, 0.03, STUCCO, WHITE, 0.01)
    face.flat(a - size / 2, y, a + size / 2, y + size, 0.032, "cloth", (30, 28, 28))
    for i in range(1, 4):
        p = a - size / 2 + size * i / 4
        face.box(p - 0.02, y, p + 0.02, y + size, 0.03, 0.05, STUCCO, WHITE, 0)
        q = y + size * i / 4
        face.box(a - size / 2, q - 0.02, a + size / 2, q + 0.02, 0.03, 0.05, STUCCO, WHITE, 0)


def bay(face, a, y, width=1.5, height=1.6, deep=0.6, tint=BLUE):
    """Wooden oriel with lattices, high above the street."""
    half = width / 2
    face.box(a - half, y - 0.1, a + half, y, 0, deep, PAINT, shade(tint, 0.9), 0.012)
    for s in (-1, 0, 1):
        p = a + s * (half - 0.12)
        panel_side = [face.point(p, y - 0.55, 0), face.point(p, y - 0.1, 0), face.point(p, y - 0.1, deep * 0.85)]
        mesh.tube([panel_side[0], (panel_side[0] + panel_side[2]) / 2 + face.normal * 0.04 - (0, 0.08, 0), panel_side[2]], 0.045, PAINT, shade(tint, 0.8), 6, 0.1)
    face.box(a - half - 0.08, y + height, a + half + 0.08, y + height + 0.09, 0, deep + 0.1, PAINT, shade(tint, 0.85), 0.015)
    face.box(a - half - 0.02, y + height + 0.09, a + half + 0.02, y + height + 0.17, 0, deep, STUCCO, WHITE, 0.03)
    # Dark core behind the grid
    face.box(a - half + 0.05, y, a + half - 0.05, y + height, 0, deep - 0.05, "cloth", (36, 40, 48), 0)
    for p in (a - half, a - half / 3 - 0.03, a + half / 3 - 0.03, a + half - 0.06):
        face.box(p, y, p + 0.06, y + height, deep - 0.06, deep, PAINT, tint, 0)
    for h in (0, 0.42, height - 0.42, height - 0.06):
        face.box(a - half, y + h, a + half, y + h + 0.06, deep - 0.06, deep - 0.004, PAINT, tint, 0)
    for i in range(1, 11):
        p = a - half + width * i / 11
        face.box(p - 0.012, y + 0.48, p + 0.012, y + height - 0.42, deep - 0.05, deep - 0.02, PAINT, shade(tint, 1.1), 0)
    for i in range(1, 6):
        h = y + 0.48 + (height - 0.9) * i / 6
        face.box(a - half, h - 0.012, a + half, h + 0.012, deep - 0.04, deep - 0.012, PAINT, shade(tint, 1.1), 0)
    for s in (-1, 1):
        low, high = face.point(a + s * half, y, 0), face.point(a + s * (half - 0.05), y + height, deep)
        mesh.box(low, high, PAINT, shade(tint, 0.92), 0)


def awning(face, a, y, width, deep=1.5, tint=BLUE, second=LINEN, drop=0.42):
    """Striped cloth on two iron arms above a shop."""
    p, q = a - width / 2, a + width / 2
    corners = [face.point(p, y, 0.03), face.point(q, y, 0.03), face.point(q, y - drop, deep), face.point(p, y - drop, deep)]
    cloth(corners, tint, second, 0.07, 9, 5, max(3, round(width / 0.42)))
    # Edge that hangs down in scallops
    count = max(6, round(width / 0.21))
    for i in range(count):
        u, v = p + width * i / count, p + width * (i + 1) / count
        lift = [0.07 * (4 * t * (1 - t)) ** 0.8 * 0.55 for t in (i / count, (i + 1) / count)]
        top = [face.point(u, y - drop - lift[0], deep), face.point(v, y - drop - lift[1], deep)]
        low = [top[1] - (0, 0.13, 0), (top[0] + top[1]) / 2 - (0, 0.19, 0), top[0] - (0, 0.13, 0)]
        mesh.add("cloth", [*top, *low], [face.normal] * 5, [[0, 1, 2], [0, 2, 3], [0, 3, 4]], tint if (i // 2) % 2 == 0 else second)
    for side in (p + 0.05, q - 0.05):
        mesh.rod(face.point(side, y - 0.5, 0), face.point(side, y - drop - 0.03, deep - 0.04), 0.014, METAL, IRON, 6)
    mesh.rod(face.point(p, y - drop - 0.005, deep), face.point(q, y - drop - 0.005, deep), 0.016, METAL, IRON, 6)


def spout(face, a, y):
    """Half pipe that leads the rain from the roof, with the trace it has left."""
    mesh.lathe(face.point(a, y, -0.05), face.normal - (0, 0.12, 0), [(0, 0.055), (0.42, 0.06), (0.421, 0.03)], STUCCO, (206, 150, 110), 10, False, exact=True)
    face.decal(str(random.choice(["leak_1", "leak_2"])), a, y - 0.75, 0.6, 1.4, alpha=0.7, out=0.006)


def lantern(face, a, y):
    """Forged lamp on an arm, out of reach."""
    mesh.tube([face.point(a, y, 0), face.point(a, y + 0.22, 0.2), face.point(a, y + 0.14, 0.42)], 0.013, METAL, IRON, 6, 0.1)
    lamp_body(face.point(a, y + 0.13, 0.42))


def lamp_body(place):
    down = (0, -1, 0)
    mesh.lathe(place, down, [(0, 0.012), (0.05, 0.03), (0.1, 0.1), (0.12, 0.1)], METAL, IRON, 6, exact=True)
    mesh.lathe(place - (0, 0.12, 0), down, [(0, 0.075), (0.2, 0.06)], "lamp", (255, 226, 176), 6, exact=True)
    mesh.lathe(place - (0, 0.32, 0), down, [(0, 0.075), (0.03, 0.07), (0.06, 0.02)], METAL, IRON, 6, exact=True)


def ceiling_lamp(x, y, z):
    """Flat lamp with a wire cage below a low ceiling."""
    mesh.lathe((x, y, z), (0, -1, 0), [(0, 0.15), (0.025, 0.15), (0.03, 0.12)], METAL, (86, 88, 88), 20, exact=True)
    mesh.lathe((x, y - 0.03, z), (0, -1, 0), stones_dome(0.115, 0.075), "lamp", (255, 224, 170), 16, False, exact=True)
    for i in range(4):
        t = math.pi * i / 4
        way = np.array((math.cos(t), 0, math.sin(t)))
        edges.strand([np.array((x, y - 0.02, z)) + way * s * 0.135 - (0, 0.1 * math.sqrt(max(1 - s * s, 0)), 0) for s in np.linspace(-1, 1, 7)], 0.0045, METAL, (70, 70, 70), 3)


def stones_dome(radius, height, parts=5):
    return [(height * math.sin(t), radius * math.cos(t)) for t in np.linspace(0, math.pi / 2 - 0.03, parts)]


# ---------- Vaults ----------

def vault(plan, axis, a0, a1, spring, top, d0, d1, tint, ribs=2.2, wall=STUCCO, ends=(True, True)):
    """Smooth barrel vault below a flat ceiling. axis: 0 if the way below it runs along z, 2 if it runs along x. a0..a1: its width, d0..d1: its length."""
    half, middle, rise = (a1 - a0) / 2, (a0 + a1) / 2, top - spring
    turns = np.linspace(0, math.pi, 21)

    def at(t, d, radius=1.0):
        a, y = middle - math.cos(t) * half * radius, spring + math.sin(t) * rise * radius
        return (a, y, d) if axis == 0 else (d, y, a)

    def inwards(t):
        n = np.array((math.cos(t) / half, -math.sin(t) / rise))
        n /= np.linalg.norm(n)
        return (n[0], n[1], 0) if axis == 0 else (0, n[1], n[0])

    lengths = np.linspace(d0, d1, max(2, round((d1 - d0) / 0.8) + 1))
    points = np.array([at(t, d, 0.997) for t in turns for d in lengths])
    mesh.add(wall, points, [inwards(t) for t in turns for _ in lengths], quads(np.arange(len(points)).reshape(len(turns), -1)), tint)
    out = np.array((0, 0, 1.0) if axis == 0 else (1.0, 0, 0))
    for d, sign, wanted in ((d0, -1, ends[0]), (d1, 1, ends[1])):
        if wanted:
            for s in (0, 1):
                part = turns[:11] if s == 0 else turns[10:]
                corner = at(0 if s == 0 else math.pi, d)
                corner = (corner[0], top, corner[2])
                rows = [corner] + [at(t, d, 0.997) for t in part]
                mesh.add(wall, rows, [out * sign] * len(rows), [[0, i, i + 1] for i in range(1, len(rows) - 1)], tint)
    count = max(1, round((d1 - d0) / ribs)) if ribs else 0
    for i in range(count + 1 if ribs else 0):
        # Ribs of stone carry the vault.
        d = min(max(d0 + (d1 - d0) * i / count, d0 + 0.17), d1 - 0.17)
        for k in range(20):
            t0, t1 = turns[k], turns[k + 1]
            inner, outer = (at(t0, 0, 0.955), at(t1, 0, 0.955)), (at(t0, 0), at(t1, 0))
            depth = 2 if axis == 0 else 0
            for side in (-1, 1):
                rows = [np.array(p, dtype=float) for p in (*inner, outer[1], outer[0])]
                for p in rows:
                    p[depth] = d + side * 0.15
                mesh.add(RUBBLE, rows, [out * side] * 4, [[0, 1, 2], [0, 2, 3]], shade(STONE, 0.86))
            rows = []
            for p, e in ((inner[0], -1), (inner[1], -1), (inner[1], 1), (inner[0], 1)):
                p = np.array(p, dtype=float)
                p[depth] = d + e * 0.15
                rows.append(p)
            mesh.add(RUBBLE, rows, [inwards(t0), inwards(t1), inwards(t1), inwards(t0)], [[0, 1, 2], [0, 2, 3]], shade(STONE, 0.9 + 0.08 * ((k * 7 + i) % 3) / 2))
    for i in range(6):
        # The collision follows the curve in steps, too high for a head.
        t = math.pi / 2 * (i + 0.5) / 6
        a, y = half * (1 - math.cos(t)), spring + math.sin(t) * rise
        for p, q in ((a0, a0 + a), (a1 - a, a1)):
            if a > 0.03 and top - y > 0.02:
                plan.hidden((p, y, d0) if axis == 0 else (d0, y, p), (q, top, d1) if axis == 0 else (d1, top, q), "round")


# ---------- Roofs ----------

def parapet(x0, z0, x1, z1, y, tint, rng, high=0.45):
    """Edge of a flat roof with a coping that is not quite even, and rounded knobs at the corners."""
    for a, b, c, d in ((x0, z0, x1, z0 + 0.24), (x0, z1 - 0.24, x1, z1), (x0, z0 + 0.24, x0 + 0.24, z1 - 0.24), (x1 - 0.24, z0 + 0.24, x1, z1 - 0.24)):
        # The walls below have rounded edges. It reaches down behind them and is closed from below, or the sky would shine through a slit.
        mesh.box((a - 0.003, y - 0.06, b - 0.003), (c + 0.003, y + high + 0.04, d + 0.003), STUCCO, tint, 0.0, 2.4, ("+y",))
        mesh.box((a - 0.05, y + high, b - 0.05), (c + 0.05, y + high + 0.09, d + 0.05), STUCCO, shade(WHITE, rng.uniform(0.93, 1.0)), 0, 2.4)
    for x in (x0 + 0.12, x1 - 0.12):
        for z in (z0 + 0.12, z1 - 0.12):
            mesh.lathe((x, y + high + 0.05, z), (0, 1, 0), [(0, 0.17), (0.16, 0.15), (0.3, 0.02)], STUCCO, WHITE, 9, False, exact=True)


def roof(x0, z0, x1, z1, y, tint, seed=0):
    """What stands on a flat roof: a small room for the stairs, tanks, a dish, laundry, an aerial."""
    rng = own_numbers((x0 + x1) / 2, (z0 + z1) / 2, seed + 11)
    parapet(x0, z0, x1, z1, y, tint, rng)
    wide, deep = x1 - x0, z1 - z0
    if wide < 3 or deep < 3:
        return
    spots = [(x0 + wide * (i + 0.5) / 3, z0 + deep * (k + 0.5) / 2) for i in range(3) for k in range(2)]
    rng.shuffle(spots)
    x, z = spots[0]
    if wide > 5 and deep > 5:
        # Not over the edge of the roof
        x, z = min(max(x, x0 + 1.5), x1 - 1.5), min(max(z, z0 + 1.3), z1 - 1.3)
        low, high = np.array((x - 1.2, y, z - 1.0)), np.array((x + 1.2, y + 2.2, z + 1.0))
        mesh.box(low, high, STUCCO, tint, 0.03, 1.5, ("-y",))
        mesh.box(low + (-0.08, 2.2, -0.08), high + (0.08, 0.1, 0.08), STUCCO, WHITE, 0.03, 1.5)
        faces = around(low, high)
        face = faces[int(rng.integers(0, 4))]
        middle = (face.start + face.end) / 2
        face.box(middle - 0.42, y, middle + 0.42, y + 1.85, 0, 0.04, PAINT, BLUES[int(rng.integers(0, 5))], 0)
    if rng.random() < 0.55:
        x, z = spots[1]
        mesh.lathe((x, y + 0.45, z), (0, 1, 0), [(0, 0.02), (0, 0.5), (0.06, 0.55), (1.0, 0.55), (1.1, 0.48), (1.2, 0.2), (1.26, 0.18), (1.27, 0.01)], METAL, ((196, 200, 200), (62, 72, 84), (176, 150, 128))[int(rng.integers(0, 3))], 15, exact=True)
        for s in (-1, 1):
            for t in (-1, 1):
                mesh.rod((x + s * 0.4, y, z + t * 0.4), (x + s * 0.35, y + 0.46, z + t * 0.35), 0.03, METAL, (120, 92, 70), 4)
    if rng.random() < 0.5:
        x, z = spots[2]
        mesh.rod((x, y, z), (x, y + 0.75, z), 0.025, METAL, (150, 150, 146), 6)
        way = unit((rng.uniform(-0.4, 0.4), 0.7, 1))
        mesh.lathe(np.array((x, y + 0.75, z)), way, [(0, 0.02), (0.02, 0.2), (0.07, 0.34), (0.12, 0.42), (0.125, 0.42), (0.075, 0.33), (0.03, 0.2), (0.012, 0.02)], METAL, (206, 206, 200), 18, False, exact=True)
    if rng.random() < 0.5:
        x, z = spots[3]
        a, b = np.array((x - min(1.7, wide / 3), y, z)), np.array((x + min(1.7, wide / 3), y, z))
        for p in (a, b):
            mesh.rod(p, p + (0, 1.9, 0), 0.03, WOOD, BEAM, 6)
        for k in range(4):
            u = a + (b - a) * (k + 0.12) / 4 + (0, 1.8, 0)
            v = u + (b - a) * 0.19
            fall = rng.uniform(0.6, 1.0)
            cloth([u, v, v - (0, fall, -0.08), u - (0, fall, -0.05)], (LINEN, SKY, (206, 108, 80), (228, 190, 110))[int(rng.integers(0, 4))], None, 0.02, 4, 4)
        mesh.rod(a + (0, 1.82, 0), b + (0, 1.82, 0), 0.008, METAL, LINEN, 4)
    if rng.random() < 0.5:
        x, z = spots[4]
        mesh.rod((x, y, z), (x, y + 2.6, z), 0.018, METAL, (120, 118, 112), 5)
        for k in range(5):
            mesh.rod((x - 0.34 + k * 0.03, y + 2.0 + k * 0.13, z), (x + 0.34 - k * 0.03, y + 2.0 + k * 0.13, z), 0.008, METAL, (170, 168, 160), 4)


def far_house(x, z, w, d, y, h, tint, dome=False, near=False):
    """House of the surroundings: a white cube with a coping, blue windows and a second floor on some."""
    rng = own_numbers(x, z, 3)
    blocks = [(x, z, w, d, h)]
    if rng.random() < 0.55 and w > 6:
        part = rng.uniform(0.4, 0.6)
        blocks.append((x if rng.random() < 0.5 else x + w * (1 - part), z + d * 0.1, w * part, d * 0.8, h + rng.uniform(2.2, 3.0)))
    for number, (a, b, wide, deep, top) in enumerate(blocks):
        base = y if number == 0 else y + h
        low, high = np.array((a, base - (0.6 if number == 0 else 0), b)), np.array((a + wide, y + top, b + deep))
        mesh.box(low, high, STUCCO, tint, 0, 3, ("-y",))
        mesh.box((a - 0.07, y + top, b - 0.07), (a + wide + 0.07, y + top + 0.12, b + deep + 0.07), STUCCO, WHITE, 0, 4)
        low[1] = base
        for face in around(low, high):
            # Only the sides that look to the area
            middle = face.point((face.start + face.end) / 2, 0)
            if middle[0] * face.normal[0] + middle[2] * face.normal[2] > 0 and abs(middle[face.axis]) > 8:
                continue
            count = max(1, round((face.end - face.start) / 2.8))
            blue = BLUES[int(rng.integers(0, 5))]
            gate = int(rng.integers(0, count)) if number == 0 else -1
            for level in np.arange(base + 1.1, y + top - 1.4, 2.7):
                for i in range(count):
                    p = face.start + (i + 0.5) * (face.end - face.start) / count
                    if i == gate and level < base + 2:
                        if near:
                            door(face, p, base, tint=blue, studs=False, step=False)
                        else:
                            face.picture("door", p, base, 1.2, 2.25, shade(blue, 1.1))
                        continue
                    if rng.random() < 0.2:
                        continue
                    if near:
                        window(face, p, level, 0.85, 1.15, blue, False)
                        continue
                    face.flat(p - 0.52, level - 0.1, p + 0.52, level + 1.25, 0.04, STUCCO, WHITE)
                    if rng.random() < 0.6:
                        face.picture("closed", p, level, 0.84, 1.15, shade(blue, rng.uniform(0.8, 1.1)), 0.055)
                    else:
                        face.picture(str(rng.choice(PICTURES)), p, level, 0.84, 1.15, shade((255, 255, 255), rng.uniform(0.9, 1.05)), 0.055)
            for _ in range(max(2, round((face.end - face.start) / 3))):
                size = rng.uniform(0.9, 1.9)
                face.decal(str(rng.choice(["loss_1", "loss_2", "loss_3"])), rng.uniform(face.start + 1, face.end - 1), rng.uniform(base + 0.7, y + top - 0.8), size, size * 0.8, (226, 200, 164), 1, 0.008, rng.random() < 0.5, "wear")
                face.decal(str(rng.choice(["streak_1", "streak_2"])), rng.uniform(face.start + 0.6, face.end - 0.6), y + top - 1.0, 0.8, 1.9, (226, 206, 176), 0.7, 0.006, False, "wear")
            if number == 0:
                face.dirt(face.start, face.end, base, 0.7, 0.8)
    if dome:
        a, b, wide, deep, top = blocks[-1]
        radius = min(wide, deep) * 0.36
        profile = [(math.sin(t) * radius * 0.85, math.cos(t) * radius) for t in np.linspace(0, math.pi / 2 - 0.02, 12)]
        mesh.lathe((a + wide / 2, y + top + 0.1, b + deep / 2), (0, 1, 0), [(0, radius + 0.12), (0.35, radius + 0.12)] + [(0.4 + p, r) for p, r in profile], STUCCO, WHITE, 32, False)


def tile_band(face, a0, a1, y, high, seed=0):
    """Band of small tiles in white and blues that form a pattern. Some have fallen off."""
    rng = np.random.default_rng(seed + 900)
    size = high / 3
    count = max(1, round((a1 - a0) / size))
    size_a = (a1 - a0) / count
    face.box(a0, y - 0.03, a1, y, -0.01, 0.03, STUCCO, DEEP, 0)
    face.box(a0, y + high, a1, y + high + 0.03, -0.01, 0.03, STUCCO, DEEP, 0)
    # Runs of the same color become one piece, so that a long band stays cheap.
    for row in range(3):
        for i in range(count):
            if rng.random() < 0.035:
                continue
            p, q = a0 + i * size_a, y + row * high / 3
            tint = (LINEN, BLUE, SKY, DEEP)[(i + row * (1 if (i // 3) % 2 else -1)) % 4 if row != 1 else (0 if i % 3 else 3)]
            face.flat(p + 0.004, q + 0.004, p + size_a - 0.004, q + high / 3 - 0.004, 0.012, TILES, shade(tint, rng.uniform(0.9, 1.05)))
    face.flat(a0, y, a1, y + high, 0.0055, STUCCO, (206, 190, 166))


def lay_face(low, high, side):
    return Face(np.array(low, dtype=float), np.array(high, dtype=float), side)


def opening(plan, axis, a0, a1, base, top, d0, d1, tint=WHITE, frame=STONE, rise=0.8, sides=(True, True)):
    """Turns a square opening of a wall into an arch with hewn stones on both sides. axis: 0 if the wall runs along x, 2 along z."""
    half = (a1 - a0) / 2
    spring = top - half * rise
    vault(plan, axis, a0, a1, spring, top, d0, d1, tint, 0)
    for number, plane in enumerate((d0, d1)):
        if not sides[number]:
            continue
        side = ("-" if number == 0 else "+") + ("z" if axis == 0 else "x")
        low, high = ((a0, base, d0), (a1, top, d1)) if axis == 0 else ((d0, base, a0), (d1, top, a1))
        face = lay_face(low, high, side)
        arch_ring(face, (a0 + a1) / 2, spring, half, 0.26, -0.04, 0.06, STUCCO, frame, 13, rise=rise)
        rows = max(3, round((spring - base) / 0.36))
        for s, edge in ((-1, a0), (1, a1)):
            for i in range(rows):
                p, q = sorted((edge, edge + s * (0.26 if i % 2 else 0.34)))
                face.box(p, base + (spring - base) * i / rows + 0.005, q, base + (spring - base) * (i + 1) / rows - 0.005, -0.04, 0.055, STUCCO, shade(frame, random.uniform(0.88, 1.02)), 0.014)


def curved(center, radius, turn, y, wide, high, name, tint=(255, 255, 255), alpha=1.0, sheet="wear", out=0.008):
    """Picture on a round wall. turn: direction from the middle in radians, y: middle of the picture."""
    u0, v0, u1, v1 = kit.decals.window(kit.SHEETS[sheet], name)
    across = np.linspace(-0.5, 0.5, 9)
    points, normals, uv = [], [], []
    for s in across:
        t = turn - s * wide / radius
        way = np.array((math.cos(t), 0, math.sin(t)))
        for k in (0, 1):
            points.append(np.array((center[0], y + (k - 0.5) * high, center[1])) + way * (radius + out))
            normals.append(way)
            uv.append((u0 + (u1 - u0) * (s + 0.5), v1 + (v0 - v1) * k))
    mesh.add(sheet, points, normals, quads(np.arange(18).reshape(9, 2)), tint, uv, alpha)


def fruit(x, y, z, radius, tint, rng, count=7):
    """Flat basket full of round fruit."""
    mesh.lathe((x, y, z), (0, 1, 0), [(0, radius * 0.75), (0.05, radius * 0.95), (0.1, radius), (0.105, radius * 0.94), (0.06, radius * 0.9)], WOOD, (196, 160, 112), 16, False, exact=True)
    turn, up = np.meshgrid(np.linspace(0, 2 * math.pi, 9), np.linspace(-math.pi / 2, math.pi / 2, 5), indexing="ij")
    way = np.stack([np.cos(up) * np.cos(turn), np.sin(up), np.cos(up) * np.sin(turn)], -1).reshape(-1, 3)
    faces = quads(np.arange(45).reshape(9, 5))
    for i in range(count):
        far, angle = radius * 0.82 * math.sqrt((i + 0.4) / count), i * 2.4
        place = np.array((x + math.cos(angle) * far, y + 0.1 + 0.075 * (1 - far / radius) + rng.uniform(-0.01, 0.01), z + math.sin(angle) * far))
        mesh.add(STUCCO, place + way * 0.05, way, faces, shade(tint, rng.uniform(0.82, 1.1)))


def cone_of_spice(x, y, z, radius, tint):
    mesh.lathe((x, y, z), (0, 1, 0), [(0, radius * 0.8), (0.07, radius), (0.12, radius * 1.02), (0.125, radius * 0.94)], METAL, (176, 134, 82), 18, False, exact=True)
    mesh.lathe((x, y + 0.11, z), (0, 1, 0), [(0, radius * 0.95), (0.05, radius * 0.72), (0.13, radius * 0.32), (0.18, radius * 0.08), (0.185, 0.002)], SAND, tint, 18, False, exact=True)


# ---------- Rocks ----------

def layered_rock(x, z, w, d, h, y, rng, light=(236, 220, 194), dark=(200, 180, 152), sides=64):
    """Rock of level layers that the wind has worn to different depths, with broken faces and a wide foot that is sunk into the sand."""
    seed, turn = rng.uniform(0, 60), np.linspace(0, 2 * math.pi, sides + 1)
    count = max(3, round(h / 0.42))
    cuts = np.cumsum(rng.uniform(0.6, 1.4, count))
    cuts = np.concatenate([[0], cuts / cuts[-1]])
    # Every layer: undercut below, a face, and a worn upper edge
    levels, layer = [], []
    for i, (p, q) in enumerate(zip(cuts, cuts[1:])):
        for t in (0.0, 0.1, 0.8, 0.96):
            levels.append(p + (q - p) * t)
            layer.append((i, (0.055, 0.0, 0.01, 0.045)[(0.0, 0.1, 0.8, 0.96).index(t)]))
    levels.append(1.0)
    layer.append((count - 1, 0.1))
    u, v = np.meshgrid(turn, np.array(levels), indexing="ij")
    number, inset = np.array([n for n, _ in layer])[None], np.array([k for _, k in layer])[None]
    square = rng.uniform(3.2, 5.0)
    flat = (np.abs(np.cos(u)) ** square + np.abs(np.sin(u)) ** square) ** (1 / square)
    circle = np.stack([np.cos(u), np.zeros_like(u), np.sin(u)], -1) * 1.3
    depth = np.zeros_like(u)
    for i in range(count):
        # How far a layer stands back changes slowly around the rock.
        here = kit.soft_noise((circle + (seed + i * 7.3, 0, seed)).reshape(-1, 3), 0.9, 70 + i).reshape(u.shape)
        depth = np.where(number == i, np.clip(0.05 + 0.09 * here, 0, 0.16), depth)
    rough = kit.soft_noise((circle * 1.6 + np.stack([np.zeros_like(u), v * h * 1.3 + seed, np.zeros_like(u)], -1)).reshape(-1, 3), 0.35, 95).reshape(u.shape)
    taper = 1.07 - 0.17 * v ** 1.6 - 0.05 * np.clip(v - 0.8, 0, 1) * 5
    wide = taper / flat * (1 - depth - inset * (0.7 + 0.6 * rough) + 0.022 * rough)
    body = np.stack([np.cos(u) * wide, v * 2 - 1, np.sin(u) * wide], -1)
    for _ in range(7):
        # Pieces have broken off along flat faces.
        way = unit(np.array((rng.normal(), rng.uniform(-0.1, 0.55), rng.normal())))
        over = body @ way - ((body @ way).max() - rng.uniform(0.08, 0.26))
        body = body - np.clip(over, 0, None)[..., None] * way
    body[-1] = body[0]
    places = body * (w / 2, h / 2, d / 2) + (x, y + h / 2, z)
    places[:, 0, 1] = y - 0.06
    # The top is closed by rings that rise and fall a little.
    top, rings = places[:, -1], []
    middle = top[:-1].mean(0)
    for k, share in enumerate((0.72, 0.4, 0.0)):
        ring = middle + (top - middle) * share
        ring[:, 1] = y + h * (0.985 + 0.02 * k) + 0.03 * np.sin(turn * 3 + seed + k) * share
        rings.append(ring)
    places = np.concatenate([places, np.stack(rings, 1)], 1)
    across = np.roll(places[:-1], -1, 0) - np.roll(places[:-1], 1, 0)
    normal = np.cross(np.concatenate([across, across[:1]]), np.gradient(places, axis=1))
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    # All or none of them have to be turned around. Below an overhang the way from the middle is no help, there would be holes.
    around_it = quads(np.arange(places.shape[0] * places.shape[1]).reshape(places.shape[:2]))
    corner = places.reshape(-1, 3)[around_it] - (x, y, z)
    if (np.cross(corner[:, 0], corner[:, 1]) * corner[:, 2]).sum() < 0:
        around_it = around_it[:, ::-1]
    if (normal * (places - (x, y + h * 0.4, z))).sum() < 0:
        normal = -normal
    normal[:, -1] = (0, 1, 0)
    tones = rng.uniform(0, 1, count)
    share = np.concatenate([tones[number[0]], [tones[-1]] * 3])[None, :, None] * np.ones((sides + 1, 1, 1))
    tone = np.array(light) * share + np.array(dark) * (1 - share)
    tone = tone * (0.93 + 0.1 * kit.soft_noise(places.reshape(-1, 3), 0.7, 96).reshape(*places.shape[:2], 1))
    tone = tone + (np.array((240, 228, 204)) - tone) * np.clip((normal[..., 1:2] - 0.6) * 1.5, 0, 0.6)
    mesh.add(ROCK, places.reshape(-1, 3), normal.reshape(-1, 3), around_it)
    mesh.pieces[-1]["faces"] = around_it
    mesh.pieces[-1]["tint"] = linear(np.clip(tone.reshape(-1, 3), 0, 255))
    # Its layers fold over each other, and at some folds there are hairlines. A coarse core closes them.
    core = (places[::max(1, sides // 12), 1:-3:3] - (x, 0, z)) * (0.86, 1, 0.86) + (x, 0, z)
    mesh.add(ROCK, core.reshape(-1, 3), unit_rows((core - (x, y + h * 0.4, z)).reshape(-1, 3)), quads(np.arange(core.shape[0] * core.shape[1]).reshape(core.shape[:2])), shade(dark, 0.7))
    kit.keep(hidden=True)
    # Sand has gathered around its foot, most of it on the side away from the wind.
    edge = places[:, 1]
    out = unit_rows(edge - (x, y, z))
    out[:, 1] = 0
    lee = 0.5 + 0.5 * np.cos(turn - 0.6)
    rows = [edge * (1, 0, 1) - out * 0.12 + np.stack([0 * turn, y + 0.05 + 0.085 * lee, 0 * turn], 1), edge * (1, 0, 1) + out * (0.16 + 0.12 * lee)[:, None] + np.stack([0 * turn, y + 0.03 + 0.03 * lee, 0 * turn], 1), edge * (1, 0, 1) + out * (0.4 + 0.45 * lee)[:, None] + np.stack([0 * turn, np.full_like(turn, y + 0.003), 0 * turn], 1)]
    slope = unit_rows(out * 0.25 + (0, 1, 0))
    mesh.add(SAND, np.stack(rows, 1).reshape(-1, 3), np.repeat(slope, 3, 0), quads(np.arange((sides + 1) * 3).reshape(sides + 1, 3)), SANDY)


def unit_rows(values):
    return values / np.maximum(np.linalg.norm(values, axis=1, keepdims=True), 1e-9)


# ---------- Goods that fill the box of a crate ----------

def goods(low, high, rng):
    """Crate, pile of smaller crates, bales below a cloth or a stack of sacks. All of them fill the same box."""
    size, luck = high - low, rng.random()
    wood = ((236, 214, 186), (214, 206, 190), (255, 224, 180), (226, 190, 150))
    if size[1] < 1.0 or luck < 0.3:
        if luck < 0.45 and size[1] < 1.0:
            sacks(low, high, rng)
        else:
            kit.wooden_crate(low, high, shade(wood[int(rng.integers(0, 4))], rng.uniform(0.85, 1.05)), braces=size[1] > 1)
    elif luck < 0.55:
        middle = low[1] + size[1] * rng.uniform(0.5, 0.58)
        cut = low[0] + size[0] * rng.uniform(0.42, 0.58)
        mesh.box((cut - 0.1, middle - 0.02, low[2] + 0.09), (cut + 0.1, high[1] - 0.09, high[2] - 0.09), "cloth", (58, 50, 42), 0)
        for number, (a, b) in enumerate(((low, (high[0], middle, high[2])), ((low[0] + 0.03, middle, low[2] + 0.02), (cut - 0.02, high[1], high[2] - 0.05)), ((cut + 0.02, middle, low[2] + 0.05), (high[0] - 0.03, high[1] - 0.03, high[2] - 0.02)))):
            box_of_boards(np.array(a, dtype=float), np.array(b, dtype=float), shade(wood[int(rng.integers(0, 4))], rng.uniform(0.85, 1.05)), rng)
    elif luck < 0.86:
        covered(low, high, rng)
    else:
        sacks(low, high, rng)


def box_of_boards(low, high, tint, rng):
    """Simple crate: boards with gaps on a dark core and two battens on every side."""
    mesh.box(low + (0.02, 0, 0.02), high - (0.02, 0.002, 0.02), WOOD, (70, 58, 46), 0, None, ("-y",))
    for face in around(low, high):
        count = max(2, round((high[1] - low[1]) / 0.15))
        for i in range(count):
            a, b = low[1] + (high[1] - low[1]) * i / count, low[1] + (high[1] - low[1]) * (i + 1) / count
            face.flat(face.start, a + 0.007, face.end, b - 0.007, -0.004, WOOD, shade(tint, rng.uniform(0.82, 1.05)))
        for p in (face.start + 0.05, face.end - 0.05):
            face.box(p - 0.035, low[1], p + 0.035, high[1], -0.004, 0.008, WOOD, shade(tint, 0.9), 0)
    count = max(2, round((high[2] - low[2]) / 0.17))
    for i in range(count):
        a, b = low[2] + (high[2] - low[2]) * i / count, low[2] + (high[2] - low[2]) * (i + 1) / count
        mesh.sheet((low[0], high[1], b - 0.006), (1, 0, 0), (0, 0, -1), high[0] - low[0], b - a - 0.012, WOOD, shade(tint, rng.uniform(0.82, 1.05)))


def covered(low, high, rng):
    """Goods below a cloth that is tied with ropes. Its edge hangs in folds."""
    tint = ((206, 190, 152), (112, 140, 160), (176, 104, 74), (150, 146, 110))[int(rng.integers(0, 4))]
    stones.block(low + 0.015, high - (0.015, 0.0, 0.015), "cloth", tint, 0.13, 0.36, 0.05)
    for axis in (0, 2):
        for share in (0.3, 0.72):
            p = low[2 - axis] + (high[2 - axis] - low[2 - axis]) * (share + rng.uniform(-0.05, 0.05))
            line = []
            for a, y in ((low[axis], low[1] + 0.02), (low[axis] - 0.004, low[1] + 0.5 * (high[1] - low[1])), (low[axis] + 0.03, high[1] - 0.05), (low[axis] + 0.13, high[1] + 0.008), ((low[axis] + high[axis]) / 2, high[1] + 0.014), (high[axis] - 0.13, high[1] + 0.008), (high[axis] - 0.03, high[1] - 0.05), (high[axis] + 0.004, low[1] + 0.5 * (high[1] - low[1])), (high[axis], low[1] + 0.02)):
                point = np.zeros(3)
                point[axis], point[1], point[2 - axis] = a, y, p
                line.append(point)
            edges.strand(line, 0.011, "cloth", (206, 180, 132), 5)
    for face in around(low, high):
        count = max(4, round((face.end - face.start) / 0.14))
        rows = []
        for i in range(count + 1):
            a = face.start + 0.05 + (face.end - face.start - 0.1) * i / count
            rows += [face.point(a, low[1] + 0.24, 0.0), face.point(a, low[1] + 0.02 + 0.02 * (i % 3), 0.045 if i % 2 else 0.012)]
        turned = [unit(face.normal + face.right * (0.5 if (i // 2) % 2 else -0.5)) for i in range(len(rows))]
        mesh.add("cloth", rows, turned, quads(np.arange(len(rows)).reshape(-1, 2)), shade(tint, 0.94))


def sacks(low, high, rng):
    """Filled sacks that lie side by side in layers and sag into each other, every layer turned against the one below."""
    size = high - low
    layers = max(2, round(size[1] / 0.27))
    tall = size[1] / layers
    mesh.box(low + 0.1, high - 0.1, "cloth", (92, 80, 62), 0, None, ("-y",))
    turn, along = np.meshgrid(np.linspace(0, 2 * math.pi, 10), np.linspace(-1, 1, 6), indexing="ij")
    for k in range(layers):
        axis = 0 if k % 2 else 2
        across, number = 2 - axis, max(1, round(size[axis] / 0.62))
        count = max(2, round(size[across] / 0.42))
        for i in range(count * number):
            row, place = i % number, i // number
            half = np.zeros(3)
            half[axis], half[1], half[across] = size[axis] / number / 2, tall * 0.6, size[across] / count * 0.56
            middle = low.copy()
            middle[axis] += size[axis] * (row + 0.5) / number
            middle[across] += size[across] * (place + 0.5) / count
            middle[1] += tall * (k + 0.5) + rng.uniform(-0.01, 0.01)
            # Full in the middle, flat and pinched at both ends, with folds that run along
            full = (1 - np.abs(along) ** 3.2) ** 0.5 * 0.985 + 0.015
            folds = 1 + 0.05 * np.sin(turn * 5 + rng.uniform(0, 6)) * np.abs(along)
            points = np.zeros((*turn.shape, 3))
            points[..., axis] = along
            points[..., 1], points[..., across] = np.sin(turn) * full * folds * (1 - 0.35 * np.abs(along) ** 4), np.cos(turn) * full ** 0.6 * folds
            normal = points / half
            normal[..., axis] *= np.abs(along) ** 3
            grid = middle + points * half
            grid[..., 1] = np.clip(grid[..., 1], low[1], high[1] + 0.02)
            grid[..., (0, 2)] = np.clip(grid[..., (0, 2)], (low - 0.04)[[0, 2]], (high + 0.04)[[0, 2]])
            mesh.add("cloth", grid.reshape(-1, 3), unit_rows(normal.reshape(-1, 3)), quads(np.arange(turn.size).reshape(turn.shape)), shade(((222, 206, 172), (206, 184, 146), (228, 220, 200))[int(rng.integers(0, 3))], rng.uniform(0.86, 1.04)))
