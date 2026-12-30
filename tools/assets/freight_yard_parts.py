"""Parts of the map "Freight yard": brick halls with steel windows and roof trusses, shelves full of goods, wagons, rails, a signal box
and a loading platform with its roof."""
import math

import numpy as np

import map_kit as kit
import wadi_parts
from map_kit import ASPHALT, BRICK, CONCRETE, DARK, GALVANIZED, METAL, PLASTER, WHITE, WOOD, Face, around, mesh, random, shade
from map_outskirts import stick

RED_BRICK, LIME, OLD_GREEN, SLAB = (250, 226, 212), (232, 228, 214), (138, 160, 142), (226, 222, 212)
FRAME, RACK_BLUE, RACK_ORANGE = (74, 92, 90), (62, 96, 146), (214, 112, 44)
CARD = ((206, 166, 118), (190, 150, 104), (216, 180, 134), (176, 138, 98))
WOODS = ((236, 214, 186), (214, 200, 178), (246, 216, 172), (204, 176, 142))
WAGON_BROWN, WAGON_GREY, RUST = (132, 76, 58), (150, 152, 146), (128, 78, 52)
HIGH, ROOF = 6.0, 6.22


def cuts(a0, a1, y0, y1, holes):
    """Rectangles that remain of a rectangle when holes (a0, a1, y0, y1) are taken away."""
    marks = sorted({a0, a1, *(min(max(v, a0), a1) for h in holes for v in h[:2])})
    for a, b in zip(marks, marks[1:]):
        if b - a < 0.02:
            continue
        middle, y = (a + b) / 2, y0
        for _, _, low, high in sorted((h for h in holes if h[0] < middle < h[1]), key=lambda h: h[2]):
            if min(low, y1) - y > 0.02:
                yield a, b, y, min(low, y1)
            y = max(y, high)
        if y1 - y > 0.02:
            yield a, b, y, y1


# ---------- Halls ----------

def glazing(axis, plane, a0, a1, y0, y1, wide=0.62, high=0.6, gone=0.07):
    """Steel window with many small panes that one can look through from both sides. A few are milky, a few are missing."""
    def at(a, y, out=0.0):
        return np.array((a, y, plane + out) if axis == 0 else (plane + out, y, a), dtype=float)

    columns, rows = max(1, round((a1 - a0) / wide)), max(1, round((y1 - y0) / high))
    for i in range(columns + 1):
        a, r = a0 + (a1 - a0) * i / columns, 0.035 if i in (0, columns) else 0.016
        mesh.box(at(max(a0, a - r), y0, -0.03), at(min(a1, a + r), y1, 0.03), METAL, FRAME, 0)
    for j in range(rows + 1):
        y, r = y0 + (y1 - y0) * j / rows, 0.035 if j in (0, rows) else 0.016
        mesh.box(at(a0, max(y0, y - r), -0.026), at(a1, min(y1, y + r), 0.026), METAL, FRAME, 0)
    for i in range(columns):
        for j in range(rows):
            luck = random.random()
            if luck < gone:
                continue
            a, b = (a0 + (a1 - a0) * k / columns for k in (i, i + 1))
            c, d = (y0 + (y1 - y0) * k / rows for k in (j, j + 1))
            milky = luck > 0.93
            points = [at(a, c), at(b, c), at(b, d), at(a, d)]
            normal = np.array((0, 0, 1.0) if axis == 0 else (1.0, 0, 0))
            stuff, tint = ("cloth", shade((168, 178, 170), random.uniform(0.8, 1.05))) if milky else ("pane", WHITE)
            mesh.add(stuff, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], tint)
            if not milky:
                mesh.add(stuff, points, [-normal] * 4, [[0, 1, 2], [0, 2, 3]], tint)


def hall_wall(plan, x0, z0, x1, z1, doors=(), windows=(), inside=(), high=HIGH, solid=True, bay=4.6):
    """Brick wall of a hall. doors: (from, to, bottom, top), windows: the same with glass. inside: sides with painted plaster."""
    first, bodies = len(plan.boxes), len(plan.bodies)
    holes = [*doors, *windows]
    plan.wall(x0, z0, x1, z1, 0, high, BRICK, RED_BRICK, holes)
    if not solid:
        del plan.boxes[first:], plan.bodies[bodies:]
    low, top = np.array((x0, 0.0, z0)), np.array((x1, high, z1))
    axis = 0 if x1 - x0 > z1 - z0 else 2
    for face in around(low, top):
        if face.along != axis:
            continue
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        painted = name in inside
        for a, b, y0, y1 in holes:
            # Frame of steel around the opening, and a beam of concrete above
            for p, q in ((a - 0.13, a), (b, b + 0.13)):
                if p > face.start and q < face.end:
                    face.box(p, y0, q, y1, -0.05, 0.035, METAL if y0 < 0.1 else CONCRETE, DARK if y0 < 0.1 else SLAB, 0)
            face.box(max(a - 0.35, face.start), y1, min(b + 0.35, face.end), y1 + 0.24, -0.05, 0.045, CONCRETE, SLAB, 0.01, 2.4)
            if y0 > 0.5:
                face.box(max(a - 0.12, face.start), y0 - 0.1, min(b + 0.12, face.end), y0, -0.05, 0.08, CONCRETE, SLAB, 0.01, 2.4)
                for _ in range(max(1, round((b - a) / 1.6))):
                    face.decal(str(random.choice(["leak_1", "leak_2"])), random.uniform(a, b), y0 - 0.75, 0.6, 1.2, alpha=random.uniform(0.35, 0.75), out=0.016)
            elif b - a > 3:
                for p in (a - 0.065, b + 0.065):
                    face.mark("hazard", p, 0.8, 0.13, 1.5, WHITE, 1, 0.04)
        if painted:
            for a, b, y0, y1 in cuts(face.start, face.end, 0.0, 1.5, holes):
                face.flat(a, y0, b, y1, 0.012, PLASTER, OLD_GREEN, 2.4)
            for a, b, y0, y1 in cuts(face.start, face.end, 1.5, high, holes):
                face.flat(a, y0, b, y1, 0.012, PLASTER, LIME, 2.4)
            for a, b, y0, y1 in cuts(face.start, face.end, 1.48, 1.54, holes):
                face.flat(a, y0, b, y1, 0.014, METAL, shade(OLD_GREEN, 0.6))
            for _ in range(round((face.end - face.start) / 2.6)):
                a, y = random.uniform(face.start + 0.8, face.end - 0.8), random.uniform(0.7, 5.0)
                if not any(h[0] - 0.8 < a < h[1] + 0.8 and h[2] - 0.8 < y < h[3] + 0.8 for h in holes):
                    face.decal("loss_3", a, y, random.uniform(0.7, 1.5), random.uniform(0.7, 1.4), (216, 170, 146), 1, 0.0165, random.random() < 0.5, "wear")
        else:
            for a, b, y0, y1 in cuts(face.start, face.end, 0.0, 0.55, holes):
                face.box(a, y0, b, y1, -0.03, 0.03, CONCRETE, shade(SLAB, 0.92), 0, 2.4)
            for a, b, y0, y1 in cuts(face.start, face.end, high - 0.42, high - 0.24, holes):
                face.box(a, y0, b, y1, -0.03, 0.05, BRICK, shade(RED_BRICK, 0.86), 0, 2.4)
            count = max(1, round((face.end - face.start) / bay))
            for i in range(count + 1):
                a = min(max(face.start + (face.end - face.start) * i / count, face.start + 0.25), face.end - 0.25)
                if not any(h[0] - 0.42 < a < h[1] + 0.42 for h in holes):
                    face.box(a - 0.25, 0.5, a + 0.25, high - 0.4, -0.03, 0.055, BRICK, shade(RED_BRICK, 0.93), 0, 2.4)
            for _ in range(round((face.end - face.start) / 2.4)):
                a = random.uniform(face.start + 0.5, face.end - 0.5)
                if not any(h[0] - 0.5 < a < h[1] + 0.5 and h[3] > 3.6 for h in holes):
                    face.decal(str(random.choice(["leak_1", "leak_2"])), a, high - 1.2, random.uniform(0.7, 1.3), 2.0, alpha=random.uniform(0.3, 0.7), out=0.008)
    for a, b, y0, y1 in windows:
        middle = (z0 + z1) / 2 if axis == 0 else (x0 + x1) / 2
        glazing(axis, middle, a, b, y0, y1)
        if solid:
            plan.hidden((a, y0, middle - 0.03) if axis == 0 else (middle - 0.03, y0, a), (b, y1, middle + 0.03) if axis == 0 else (middle + 0.03, y1, b), "canopy")


def hall_roof(plan, x0, z0, x1, z1, skylights, frames):
    """Flat roof on steel beams, with long skylights: (x0, z0, x1, z1)."""
    for a, b, c, d in cuts(x0, x1, z0, z1, [(s[0], s[2], s[1], s[3]) for s in skylights]):
        plan.solid((a, HIGH, c), (b, ROOF, d), kit.CLADDING, (206, 208, 202), 0, 2.4, "base:metal")
    for a, b, c, d in skylights:
        for low, high in (((a - 0.1, HIGH, b - 0.1), (a, 6.5, d + 0.1)), ((c, HIGH, b - 0.1), (c + 0.1, 6.5, d + 0.1)), ((a, HIGH, b - 0.1), (c, 6.5, b)), ((a, HIGH, d), (c, 6.5, d + 0.1))):
            mesh.box(low, high, METAL, (186, 188, 182), 0)
        count = max(1, round((d - b) / 1.1))
        for i in range(count + 1):
            z = b + (d - b) * i / count
            mesh.box((a, 6.38, z - 0.025), (c, 6.46, z + 0.025), METAL, FRAME, 0)
            if i < count and random.random() > 0.05:
                for normal in (1.0, -1.0):
                    y = 6.44
                    mesh.add("pane", [(a, y, z), (c, y, z), (c, y, z + (d - b) / count), (a, y, z + (d - b) / count)], [(0, normal, 0)] * 4, [[0, 1, 2], [0, 2, 3]], WHITE)
        plan.hidden((a, 6.4, b), (c, 6.46, d), "canopy")
    for x in frames:
        for y0, y1, r in ((5.52, 5.58, 0.13), (5.58, 5.94, 0.02), (5.94, 6.0, 0.13)):
            mesh.box((x - r, y0, z0 + 0.3), (x + r, y1, z1 - 0.3), METAL, (122, 74, 58), 0)
        for z, s in ((z0 + 0.4, 1), (z1 - 0.4, -1)):
            mesh.beam((x, 4.7, z), (x, 5.54, z + s * 0.9), 0.1, 0.1, METAL, (122, 74, 58))
    for z in np.linspace(z0 + 1.2, z1 - 1.2, 5):
        mesh.box((x0 + 0.2, 5.86, z - 0.05), (x1 - 0.2, 6.0, z + 0.05), METAL, (110, 68, 54), 0)


def tube_lamp(x, y, z, axis=0, length=1.5):
    """Lamp with two tubes that hangs on rods."""
    half = np.array((length / 2, 0, 0.1) if axis == 0 else (0.1, 0, length / 2))
    middle = np.array((x, y, z), dtype=float)
    mesh.box(middle - half + (0, 0.02, 0), middle + half + (0, 0.1, 0), METAL, (214, 214, 206), 0)
    inner = half * (0.96, 1, 0.55) if axis == 0 else half * (0.55, 1, 0.96)
    mesh.box(middle - inner - (0, 0.03, 0), middle + inner + (0, 0.02, 0), "lamp", WHITE, 0)
    for s in (-0.7, 0.7):
        p = middle + (half * (s, 0, 0) if axis == 0 else half * (0, 0, s))
        mesh.rod(p + (0, 0.1, 0), p + (0, max(0.2, HIGH - 0.45 - y), 0), 0.008, METAL, DARK, 4, False)


# ---------- Goods ----------

def carton(low, high, tint):
    """Box of cardboard with tape and a label."""
    mesh.box(low, high, PLASTER, tint, 0)
    middle = (low + high) / 2
    axis = 0 if high[0] - low[0] > high[2] - low[2] else 2
    p, q = low.copy(), high.copy()
    p[2 - axis], q[2 - axis], p[1] = middle[2 - axis] - 0.03, middle[2 - axis] + 0.03, high[1] - 0.01
    q[1] = high[1] + 0.003
    mesh.box(p, q, PLASTER, shade(tint, 0.8), 0, None, ("-y",))
    for face in around(low, high):
        if face.end - face.start > 0.35 and random.random() < 0.6:
            a = random.uniform(face.start + 0.14, face.end - 0.14)
            face.flat(a - 0.09, middle[1] - 0.05, a + 0.09, middle[1] + 0.07, 0.003, "cloth", (226, 224, 214))


def shelf(plan, x0, z0, x1, z1, high=2.8):
    """Rack for pallets, full of goods on both sides. A core of sheet metal closes it."""
    plan.hidden((x0, 0, z0), (x1, high, z1), "base:cover")
    mesh.box((x0 + 0.05, 0, z0 + 0.13), (x1 - 0.05, high - 0.1, z1 - 0.13), METAL, (92, 92, 88), 0, 2.4)
    count = max(1, round((x1 - x0) / 2.75))
    levels = (0.12, 1.02, 1.95)
    for i in range(count + 1):
        x = x0 + 0.045 + (x1 - x0 - 0.09) * i / count
        for z in (z0 + 0.045, z1 - 0.045):
            mesh.box((x - 0.045, 0, z - 0.04), (x + 0.045, high, z + 0.04), METAL, RACK_BLUE, 0)
        for y in (0.5, 1.5, 2.4):
            mesh.box((x - 0.02, y, z0 + 0.06), (x + 0.02, y + 0.04, z1 - 0.06), METAL, RACK_BLUE, 0)
    for y in levels:
        for z in (z0 + 0.03, z1 - 0.03):
            mesh.box((x0 + 0.05, y - 0.1, z - 0.025), (x1 - 0.05, y, z + 0.025), METAL, RACK_ORANGE, 0)
    for i in range(count):
        a, b = (x0 + 0.1 + (x1 - x0 - 0.1) * k / count for k in (i, i + 1))
        for level, y in enumerate(levels):
            room, x, luck = (0.76, 0.8, 0.8)[level], a, random.random()
            while x < b - 0.3:
                wide = min(random.uniform(0.42, 0.95 if luck < 0.66 else 0.72), b - 0.1 - x)
                if wide < 0.28:
                    break
                deep, tall = random.uniform(0.01, 0.06), room * random.uniform(0.55, 1.0)
                low, top = np.array((x, y, z0 + deep)), np.array((x + wide - 0.02, y + tall, z1 - random.uniform(0.01, 0.06)))
                if luck < 0.66:
                    carton(low, top, shade(CARD[int(random.integers(0, 4))], random.uniform(0.85, 1.05)))
                elif luck < 0.86:
                    wadi_parts.box_of_boards(low, top, shade(WOODS[int(random.integers(0, 4))], random.uniform(0.8, 1)), random)
                else:
                    # Steel boxes with a lid. Whole drums would need more depth than a rack that stops shots at its front may have
                    tint = shade(((58, 92, 128), (150, 66, 50), (88, 110, 84), (126, 128, 124))[int(random.integers(0, 4))], random.uniform(0.85, 1.1))
                    lid = np.array((low[0], top[1] - 0.05, low[2]))
                    mesh.box(low + (0.012, 0, 0.012), top - (0.012, 0.05, 0.012), METAL, tint, 0.012, 0.8)
                    mesh.box(lid, top, METAL, shade(tint, 0.82), 0.008, 0.8)
                    for z, out in ((low[2], -1), (top[2], 1)):
                        middle = (low[0] + top[0]) / 2
                        mesh.box((middle - 0.05, top[1] - 0.09, z - 0.008), (middle + 0.05, top[1] - 0.02, z + 0.008), METAL, (150, 152, 150), 0)
                x += wide + random.uniform(0.01, 0.07)


def pallet(x0, z0, x1, z1, y=0.0):
    for z in np.linspace(z0 + 0.05, z1 - 0.05, 3):
        mesh.box((x0 + 0.01, y, z - 0.05), (x1 - 0.01, y + 0.11, z + 0.05), WOOD, (196, 172, 142), 0)
    count = max(3, round((x1 - x0) / 0.2))
    for i in range(count):
        a = x0 + (x1 - x0) * i / count
        mesh.box((a + 0.01, y + 0.11, z0), (a + (x1 - x0) / count - 0.015, y + 0.14, z1), WOOD, shade((214, 188, 154), random.uniform(0.8, 1.05)), 0)


def load(plan, x0, z0, x1, z1, y, high, kind="mixed"):
    """Goods that fill a box: crates, cartons on pallets, steel boxes, sacks, sleepers or pipes."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), {"pipes": "round", "wood": "base:crate", "steel": "base:crate"}.get(kind, "bench"))
    long, short = max(x1 - x0, z1 - z0), min(x1 - x0, z1 - z0)
    axis = 0 if x1 - x0 >= z1 - z0 else 2
    if kind == "sleepers":
        layers, tall = max(2, round(high / 0.22)), high / max(2, round(high / 0.22))
        for k in range(layers):
            count = max(2, round(short / 0.3))
            for i in range(count):
                p, q = low.copy(), top.copy()
                p[1], q[1] = y + tall * k, y + tall * (k + 1) - 0.02
                p[2 - axis], q[2 - axis] = low[2 - axis] + short * i / count + 0.012, low[2 - axis] + short * (i + 1) / count - 0.012
                p[axis] += random.uniform(0, 0.08)
                q[axis] -= random.uniform(0, 0.08)
                mesh.box(p, q, WOOD, shade((116, 98, 84), random.uniform(0.7, 1.05)), 0.01)
        return
    if kind == "pipes":
        rows = max(1, round(high / 0.36))
        r = high / (rows * 2)
        for k in range(rows):
            count = max(1, round(short / (2 * r)))
            for i in range(count):
                p = low.copy()
                p[1] += r + 2 * r * k
                p[2 - axis] += short * (i + 0.5) / count
                q = p.copy()
                q[axis] += long
                shift = random.uniform(0, 0.1)
                p[axis] += shift
                q[axis] -= 0.1 - shift
                tint = shade((150, 112, 88) if random.random() < 0.5 else (138, 128, 118), random.uniform(0.85, 1.05))
                mesh.rod(p, q, r * 0.97, METAL, tint, 14, False)
                for end, way in ((p, -1), (q, 1)):
                    direction = np.zeros(3)
                    direction[axis] = way
                    mesh.lathe(end, direction, [(0, r * 0.97), (0.002, r * 0.8)], METAL, shade(tint, 0.8), 14, False)
                    mesh.lathe(end - direction * 0.12, direction, [(0, r * 0.8), (0.12, r * 0.8)], METAL, shade(tint, 0.5), 14, False, True)
                    mesh.lathe(end - direction * 0.12, direction, [(0, r * 0.8), (0.002, 0.01)], "cloth", (20, 18, 17), 14, False)
        return
    if kind == "sacks":
        pallet(x0, z0, x1, z1, y)
        wadi_parts.sacks(low + (0.03, 0.14, 0.03), top - (0.03, 0, 0.03), random)
        return
    if kind == "covered":
        wadi_parts.covered(low, top, random)
        return
    parts = max(1, round(long / (1.25 if high > 0.95 else 1.0)))
    for i in range(parts):
        p, q = low.copy(), top.copy()
        p[axis], q[axis] = (low[axis] + long * k / parts for k in (i, i + 1))
        q[axis] -= 0.02 if i < parts - 1 else 0
        levels = 2 if high > 1.45 else 1
        for k in range(levels):
            a, b = p.copy(), q.copy()
            a[1], b[1] = y + high * k / levels, y + high * (k + 1) / levels
            luck = random.random() if kind == "mixed" else {"wood": 0.0, "steel": 0.5, "cartons": 0.9}[kind]
            if luck < 0.45:
                kit.wooden_crate(a, b, shade(WOODS[int(random.integers(0, 4))], random.uniform(0.85, 1.05)), braces=b[1] - a[1] > 0.7)
            elif luck < 0.6:
                kit.steel_crate(a, b, ((92, 112, 88), (84, 108, 134), (176, 132, 70))[int(random.integers(0, 3))])
            else:
                pallet(a[0], a[2], b[0], b[2], a[1])
                mesh.box(a + (0.08, 0.13, 0.08), b - (0.08, 0.05, 0.08), PLASTER, shade(CARD[1], 0.45), 0)
                rows = max(1, round((b[1] - a[1] - 0.14) / 0.42))
                columns, lines = max(2, round((b[0] - a[0]) / 0.5)), max(2, round((b[2] - a[2]) / 0.5))
                for r in range(rows):
                    for m in range(columns):
                        for n in range(lines):
                            tall = (b[1] - a[1] - 0.14) / rows
                            c = a + ((b[0] - a[0]) * m / columns, 0.14 + tall * r, (b[2] - a[2]) * n / lines)
                            d = a + ((b[0] - a[0]) * (m + 1) / columns, 0.14 + tall * (r + 1) - 0.006, (b[2] - a[2]) * (n + 1) / lines)
                            slack = random.uniform(0.004, 0.02, 2)
                            carton(c + (slack[0], 0, slack[1]), d - (slack[1], 0, slack[0]), shade(CARD[int(random.integers(0, 4))], random.uniform(0.88, 1.05)))


def drum(plan, x, z, radius=0.8, wide=0.9, y=0.0):
    """Large wooden drum for cables, lying on its side."""
    plan.hidden((x - radius, y, z - radius), (x + radius, y + wide, z + radius), "round")
    for h in (0.0, wide - 0.08):
        mesh.lathe((x, y + h, z), (0, 1, 0), [(0, radius), (0.08, radius)], WOOD, (206, 176, 138), 28)
        for k in range(8):
            t = k * math.pi / 4
            mesh.lathe((x + math.cos(t) * radius * 0.55, y + h + 0.079, z + math.sin(t) * radius * 0.55), (0, 1, 0), [(0, 0.03), (0.012, 0.025)], METAL, DARK, 6)
    mesh.lathe((x, y + 0.08, z), (0, 1, 0), [(0, radius * 0.86), *((wide * k / 14, radius * (0.88 if k % 2 else 0.84)) for k in range(1, 12)), (wide - 0.16, radius * 0.86)], METAL, (40, 42, 44), 26, False)
    mesh.lathe((x, y + wide + 0.001, z), (0, 1, 0), [(0, 0.07), (0.002, 0.01)], "cloth", (22, 20, 18), 12, False)


# ---------- Railway ----------

def rails(x, z0, z1, y=0.0, concrete=False):
    """Track along z whose sleepers lie flush in the gravel."""
    for z in np.arange(z0 + 0.3, z1, 0.66):
        tint = shade((206, 200, 190) if concrete else (112, 94, 80), random.uniform(0.78, 1.05))
        mesh.box((x - 1.25, y - 0.1, z - 0.13), (x + 1.25, y + 0.03 + random.uniform(-0.008, 0.012), z + 0.13), CONCRETE if concrete else WOOD, tint, 0, None, ("-y",))
        for s in (-0.75, 0.75):
            mesh.box((x + s - 0.13, y + 0.03, z - 0.08), (x + s + 0.13, y + 0.05, z + 0.08), METAL, (98, 66, 50), 0, None, ("-y",))
    for s in (-0.75, 0.75):
        for half, low, high, tint in ((0.065, 0.045, 0.062, RUST), (0.012, 0.06, 0.12, RUST), (0.035, 0.115, 0.143, (176, 170, 164))):
            mesh.box((x + s - half, y + low, z0), (x + s + half, y + high, z1), METAL, tint, 0, None, ("-y",))


def buffer_stop(plan, x, z, towards=1):
    """End of a track: a frame of old rails with a beam. Wagons come from the side towards."""
    plan.hidden((x - 1.25, 0, z - 0.45), (x + 1.25, 1.35, z + 0.45), "round")
    for s in (-0.75, 0.75):
        mesh.beam((x + s, 0, z + 0.3 * towards), (x + s, 1.25, z + 0.3 * towards), 0.12, 0.12, METAL, RUST)
        mesh.beam((x + s, 0.02, z - 0.42 * towards), (x + s, 1.1, z + 0.28 * towards), 0.1, 0.1, METAL, shade(RUST, 0.9))
    mesh.box((x - 1.25, 0.85, z + 0.18 * towards), (x + 1.25, 1.25, z + 0.44 * towards), WOOD, (156, 126, 98), 0.015)
    face = Face(np.array((x - 1.25, 0, z - 0.44)), np.array((x + 1.25, 1.3, z + 0.44)), "+z" if towards > 0 else "-z")
    for i in range(6):
        a = x - 1.25 + 2.5 * i / 6
        face.flat(a, 0.87, a + 2.5 / 6, 1.23, 0.004, METAL, (196, 48, 38) if i % 2 else (228, 226, 218))


def running_gear(x, z0, z1, near=True, y=0.14):
    """Frame, bogies with round wheels, springs, brakes and buffers of a wagon along z. Rails are 0.14 high."""
    length = z1 - z0
    for s in (-0.95, 0.95):
        mesh.box((x + s - 0.06, 0.98, z0 + 0.62), (x + s + 0.06, 1.2, z1 - 0.62), METAL, (62, 56, 52), 0, 2.4)
    mesh.box((x - 0.2, 0.92, z0 + 0.62), (x + 0.2, 1.16, z1 - 0.62), METAL, (54, 50, 48), 0)
    for end, way in ((z0, 1), (z1, -1)):
        mesh.box((x - 1.3, 0.96, end + way * 0.6), (x + 1.3, 1.26, end + way * 0.72), METAL, (62, 56, 52), 0.01)
        for s in (-0.87, 0.87):
            mesh.lathe((x + s, 1.1, end + way * 0.62), (0, 0, -way), [(0, 0.12), (0.3, 0.11), (0.3, 0.075), (0.52, 0.075), (0.52, 0.24), (0.57, 0.235), (0.6, 0.12), (0.605, 0.01)], METAL, (52, 48, 46), 18 if near else 12, False, exact=not near)
        mesh.box((x - 0.05, 1.0, end + way * 0.3), (x + 0.05, 1.12, end + way * 0.62), METAL, (48, 45, 43), 0)
        mesh.tube([(x + 0.3, 1.0, end + way * 0.6), (x + 0.32, 0.8, end + way * 0.4), (x + 0.3, 0.62, end + way * 0.52)], 0.03, METAL, (34, 34, 35), 6)
        middle = end + way * 2.15
        for s in (-1, 1):
            side = x + s * 0.98
            mesh.box((side - 0.05, 0.5, middle - 1.3), (side + 0.05, 0.74, middle + 1.3), METAL, (70, 60, 54), 0.02)
            mesh.box((side - 0.07, 0.42, middle - 0.3), (side + 0.07, 0.86, middle + 0.3), METAL, (64, 55, 50), 0.02)
            for k in range(3) if near else ():
                mesh.lathe((side + s * 0.08, 0.5, middle - 0.18 + 0.18 * k), (0, 1, 0), [(i * 0.028, 0.07 if i % 2 else 0.055) for i in range(11)], METAL, (84, 72, 64), 10, False)
            for dz in (-0.9, 0.9):
                mesh.lathe((x + s * 0.68, y + 0.46, middle + dz), (s, 0, 0), [(0, 0.49), (0.03, 0.46), (0.13, 0.46), (0.13, 0.4), (0.08, 0.36), (0.07, 0.18), (0.16, 0.14), (0.2, 0.02)] if near else [(0, 0.49), (0.03, 0.46), (0.13, 0.46), (0.07, 0.3), (0.08, 0.02)], METAL, (112, 92, 78), 26 if near else 16, False, exact=not near)
                mesh.lathe((x + s * 0.68, y + 0.46, middle + dz), (-s, 0, 0), [(0, 0.49), (0.01, 0.05)], METAL, (72, 58, 50), 26 if near else 12, False, exact=not near)
                mesh.box((side - 0.09, 0.44, middle + dz - 0.14), (side + 0.1, 0.76, middle + dz + 0.14), METAL, (58, 51, 47), 0.03)
        for dz in (-0.9, 0.9):
            mesh.rod((x - 0.7, y + 0.46, middle + dz), (x + 0.7, y + 0.46, middle + dz), 0.075, METAL, (60, 52, 48), 10, False)
        mesh.box((x - 0.95, 0.56, middle - 0.18), (x + 0.95, 0.92, middle + 0.18), METAL, (58, 52, 48), 0)
    middle = (z0 + z1) / 2
    mesh.lathe((x - 0.35, 0.72, middle - 0.7), (0, 0, 1), [(0, 0.02), (0.03, 0.17), (1.1, 0.17), (1.13, 0.02)], METAL, (74, 66, 60), 16, False)
    mesh.box((x + 0.1, 0.55, middle - 0.4), (x + 0.6, 0.94, middle + 0.5), METAL, (66, 60, 56), 0.02)


def gear_boxes(plan, x, z0, z1, half=1.4):
    """Collision below a wagon: only its bogies and the buffers, so one can look through in the middle."""
    for a, b in ((z0 + 0.72, z0 + 3.6), (z1 - 3.6, z1 - 0.72)):
        plan.hidden((x - 1.15, 0, a), (x + 1.15, 1.0, b), "round")
    for a, b in ((z0, z0 + 0.72), (z1 - 0.72, z1)):
        plan.hidden((x - 1.3, 0.6, a), (x + 1.3, 1.34, b), "round")
    plan.hidden((x - 0.6, 0.55, (z0 + z1) / 2 - 0.8), (x + 0.6, 1.0, (z0 + z1) / 2 + 0.8), "round")


def box_wagon(plan, x, z0, z1, tint=WAGON_BROWN, number="4", collide=True):
    """Covered goods wagon with boards between steel ribs, sliding doors, a round roof and steps."""
    low, high, half = 1.2, 3.55, 1.38
    if collide:
        gear_boxes(plan, x, z0, z1)
        plan.hidden((x - half, 1.0, z0 + 0.6), (x + half, 3.58, z1 - 0.6), "base:cover")
        plan.hidden((x - 0.9, 3.58, z0 + 0.6), (x + 0.9, 3.95, z1 - 0.6), "round")
    running_gear(x, z0, z1, collide)
    a, b, middle = z0 + 0.62, z1 - 0.62, (z0 + z1) / 2
    body_low, body_high = np.array((x - half + 0.06, low, a + 0.05)), np.array((x + half - 0.06, high, b - 0.05))
    mesh.box((x - half, low - 0.22, a), (x + half, low, b), METAL, shade(tint, 0.62), 0, 2.4)
    # A dark core behind the joints of the boards
    mesh.box(body_low + 0.03, body_high - (0.03, 0, 0.03), WOOD, shade(tint, 0.35), 0, None, ("-y",))
    for face in around(body_low, body_high):
        boards = 11
        for i in range(boards):
            y0, y1 = low + (high - low) * i / boards, low + (high - low) * (i + 1) / boards
            face.box(face.start, y0 + 0.006, face.end, y1 - 0.006, -0.04, 0.012, WOOD, shade(tint, random.uniform(0.82, 1.08)), 0)
        count = round((face.end - face.start) / 1.35)
        for i in range(count + 1):
            p = min(max(face.start + (face.end - face.start) * i / count, face.start + 0.05), face.end - 0.05)
            face.box(p - 0.05, low - 0.1, p + 0.05, high, -0.02, 0.06, METAL, shade(tint, 0.66), 0)
        face.box(face.start - 0.06, high - 0.08, face.end + 0.06, high + 0.04, -0.03, 0.065, METAL, shade(tint, 0.66), 0)
        if face.axis == 0:
            # Sliding door on its rail
            face.box(middle - 1.05, low - 0.02, middle + 1.05, high - 0.12, 0, 0.1, METAL, shade(tint, 0.94), 0.012, 2.4)
            for p in (-1.0, -0.34, 0.34, 1.0):
                face.box(middle + p - 0.04, low, middle + p + 0.04, high - 0.14, 0.09, 0.125, METAL, shade(tint, 0.7), 0)
            for y in (low + 0.1, (low + high) / 2, high - 0.3):
                face.box(middle - 1.03, y, middle + 1.03, y + 0.07, 0.09, 0.122, METAL, shade(tint, 0.7), 0)
            face.box(middle - 1.2, high - 0.14, middle + 3.0, high - 0.08, 0.05, 0.13, METAL, DARK, 0)
            face.box(middle + 0.8, low + 0.95, middle + 1.12, low + 1.03, 0.12, 0.15, METAL, GALVANIZED, 0)
            for k, letter in enumerate((number, "2", "7", "1")):
                face.mark(letter, middle - 3.4 * face.way + 0.24 * k * face.way, 2.3, 0.2, 0.36, out=0.02)
            for p in (middle - 2.6, middle + 2.6):
                face.box(p - 0.5, high - 0.55, p + 0.5, high - 0.2, 0, 0.03, METAL, shade(tint, 0.55), 0)
            for _ in range(5):
                face.decal(str(random.choice(["rust_1", "rust_2", "leak_2"])), random.uniform(face.start + 0.6, face.end - 0.6), random.uniform(1.9, 3.0), 0.9, 1.3, alpha=random.uniform(0.5, 0.9), out=0.0135)
            face.dirt(face.start, face.end, low - 0.1, 0.8, 0.9, 0.0145)
        else:
            for p in (-0.95, 0.95):
                for y in np.arange(1.5, 3.5, 0.33):
                    face.box(x + p - 0.17, y, x + p + 0.17, y + 0.03, 0.03, 0.1, METAL, DARK, 0)
    outline = [(x + math.sin(t) * (half + 0.06), high - 0.02 + math.cos(t) * 0.46) for t in np.linspace(-1.5, 1.5, 9)]
    mesh.extrude(outline, z0 + 0.52, z1 - 0.52, 2, METAL, (118, 114, 108))
    for z in np.arange(z0 + 1.6, z1 - 0.9, 1.5):
        points = [(p[0], p[1] + 0.012, z) for p in outline]
        for p, q in zip(points, points[1:]):
            mesh.beam(p, q, 0.05, 0.03, METAL, (98, 94, 90))


def tank_wagon(plan, x, z0, z1, tint=WAGON_GREY, collide=True):
    """Wagon with a round tank, a ladder, a walkway with a dome and valves."""
    r, y = 1.24, 2.5
    if collide:
        gear_boxes(plan, x, z0, z1)
        for wide, low, high in ((1.26, 1.9, 3.1), (0.98, 1.0, 3.55)):
            plan.hidden((x - wide, low, z0 + 0.62), (x + wide, high, z1 - 0.62), "round")
        plan.hidden((x - 0.5, 3.5, (z0 + z1) / 2 - 0.5), (x + 0.5, 4.0, (z0 + z1) / 2 + 0.5), "round")
        plan.hidden((x - 1.3, 0.6, (z0 + z1) / 2 - 0.65), (x + 1.3, 1.9, (z0 + z1) / 2 + 0.65), "round")
    running_gear(x, z0, z1, collide)
    a, b, middle = z0 + 0.66, z1 - 0.66, (z0 + z1) / 2
    ends = [(0, 0.02), (0.03, r * 0.42), (0.1, r * 0.74), (0.2, r * 0.93), (0.34, r)]
    mesh.lathe((x, y, a), (0, 0, 1), [*ends, *((v, r) for v in np.linspace(1.6, b - a - 1.6, 5)), *((b - a - v, w) for v, w in ends[::-1])], METAL, tint, 34, False)
    for z in np.linspace(a + 0.9, b - 0.9, 5):
        mesh.lathe((x, y, z - 0.05), (0, 0, 1), [(0, r + 0.02), (0.1, r + 0.02)], METAL, shade(tint, 0.72), 34)
    for z in (a + 1.3, middle, b - 1.3):
        for s in (-1, 1):
            mesh.extrude([(x + s * 0.45, 1.14), (x + s * 1.1, 1.14), (x + s * 1.02, 1.72), (x + s * 0.55, 1.42)], z - 0.12, z + 0.12, 2, METAL, (66, 60, 56))
    mesh.lathe((x, y + r - 0.06, middle), (0, 1, 0), [(0, 0.46), (0.22, 0.46), (0.24, 0.5), (0.3, 0.5), (0.34, 0.3), (0.35, 0.02)], METAL, shade(tint, 0.86), 22)
    for s in (-1, 1):
        mesh.box((x + s * 0.55 - 0.16, y + r - 0.12, a + 1.2), (x + s * 0.55 + 0.16, y + r - 0.08, b - 1.2), METAL, DARK, 0)
        # Ladder in the middle, warning signs beside it
        for dz in (-0.22, 0.22):
            mesh.tube([(x + s * 1.24, 1.05, middle + dz), (x + s * 1.29, 2.5, middle + dz), (x + s * 1.02, 3.35, middle + dz), (x + s * 0.6, 3.75, middle + dz)], 0.018, METAL, GALVANIZED, 6, 0.3)
        for k in np.arange(1.3, 3.2, 0.3):
            out = 1.27 + 0.02 * min(1, (k - 1.05) / 1.4) if k < 2.55 else 1.29 - 0.27 * (k - 2.5) / 0.85
            mesh.rod((x + s * out, k, middle - 0.22), (x + s * out, k, middle + 0.22), 0.013, METAL, GALVANIZED, 5, False)
        for name, dz, size in (("no_fire", 1.6, 0.42), ("warning", 2.1, 0.42), ("rust_1", -2.6, 1.0), ("leak_1", -1.4, 0.8), ("leak_2", 3.4, 0.9), ("rust_2", -3.7, 1.0)):
            if abs(dz) < (b - a) / 2 - 0.4:
                stick(name, (x + s * (r + 0.012), y, middle + dz * s), (s, 0, 0), size, size, alpha=0.9)
    mesh.tube([(x + 0.3, 1.3, middle + 0.5), (x + 0.3, 0.72, middle + 0.5), (x + 1.1, 0.72, middle + 0.5)], 0.06, METAL, (92, 84, 78), 10)
    mesh.lathe((x + 1.02, 0.72, middle + 0.5), (1, 0, 0), [(0, 0.11), (0.06, 0.11), (0.06, 0.08), (0.12, 0.08)], METAL, (160, 52, 40), 14)


# ---------- Small buildings ----------

def hut(plan, x0, z0, x1, z1, high, material, tint, sides):
    """Small closed house with a flat roof. sides: side -> list of (kind, place)."""
    low, top = plan.hidden((x0, 0, z0), (x1, high, z1))
    mesh.box(low + (0.02, 0, 0.02), top - (0.02, 0.02, 0.02), material, tint, 0, 2.4, ("-y",))
    mesh.box((x0 - 0.03, 0, z0 - 0.03), (x1 + 0.03, 0.4, z1 + 0.03), CONCRETE, shade(SLAB, 0.9), 0.01, 2.4, ("-y",))
    mesh.box((x0 - 0.13, high - 0.14, z0 - 0.13), (x1 + 0.13, high + 0.04, z1 + 0.13), CONCRETE, shade(SLAB, 0.96), 0.015, 2.4)
    mesh.box((x0 - 0.05, high + 0.03, z0 - 0.05), (x1 + 0.05, high + 0.06, z1 + 0.05), ASPHALT, (150, 148, 144), 0, 2.4)
    for face in around(low, top):
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        for kind, a in sides.get(name, ()):
            if kind == "door":
                kit.door(face, a, 1.0, 2.1, tint=(96, 116, 104), sign=None, lamp=True)
            elif kind == "double":
                kit.door(face, a, 1.7, 2.2, tint=(118, 124, 122), sign="voltage", lamp=False, double=True)
            elif kind == "window":
                kit.window(face, a, 1.1, 1.3, 2.3, 2, 2, 0.1, back=0.02, broken=0.1)
            elif kind == "louvre":
                kit.louvre(face, a, 0.7, 1.0, 1.3, (150, 154, 150), 0.02)
        for _ in range(max(1, round((face.end - face.start) / 1.6))):
            a = random.uniform(face.start + 0.4, face.end - 0.4)
            face.decal(str(random.choice(["leak_1", "leak_2"])), a, high - 0.8, 0.8, 1.3, alpha=random.uniform(0.4, 0.8), out=-0.013)


def signal_box(plan, x0=-6, z0=-3, x1=2, z1=5, floor=2.8):
    """Signal box: brick below, above it a room with windows all around, a row of levers and a wide roof."""
    low, top = plan.solid((x0, 0, z0), (x1, floor, z1), BRICK, RED_BRICK, 0, 2.4, "base:platform")
    mesh.sheet((x0, floor + 0.004, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, WOOD, (168, 142, 116), 2.4)
    faces = {("+" if f.sign > 0 else "-") + "xz"[f.axis // 2]: f for f in around(low, top)}
    for name, face in faces.items():
        face.box(face.start - 0.03, 0, face.end + 0.03, 0.5, -0.03, 0.03, CONCRETE, shade(SLAB, 0.92), 0, 2.4)
        face.box(face.start, 2.52, face.end, 2.76, -0.03, 0.06, CONCRETE, SLAB, 0, 2.4)
        face.dirt(face.start, face.end, 0.5, 0.5, 0.7, 0.007)
    kit.door(faces["-x"], 2.6, 1.0, 2.05, tint=(92, 118, 104), sign="no_entry", lamp=False)
    for a in (-1.4, 0.6):
        kit.window(faces["-x"], a, 1.2, 0.95, 2.2, 3, 3, 0.3, FRAME, 0, broken=0.15)
    for a in (-1.6, 1.0, 3.6):
        kit.window(faces["+x"], a, 1.2, 0.95, 2.2, 3, 3, 0.3, FRAME, 0, broken=0.15)
    kit.window(faces["-z"], -4.2, 1.2, 0.95, 2.2, 3, 3, 0.3, FRAME, 0, broken=0.15)
    kit.window(faces["-z"], -1.6, 1.2, 0.95, 2.2, 3, 3, 0.3, FRAME, 0, broken=0.15)
    kit.louvre(faces["+z"], -1.2, 0.8, 1.6, 1.2, (138, 144, 138), 0)
    faces["+z"].decal("voltage", 0.7, 1.7, 0.4, 0.4)
    green, cream = (102, 126, 108), (228, 220, 198)
    for a, b, c, d in ((x0, z0, x1 - 1.8, z0 + 0.2), (x0 + 1.8, z1 - 0.2, x1, z1), (x0, z0 + 0.2, x0 + 0.2, z1 - 0.2), (x1 - 0.2, z0 + 0.2, x1, z1 - 0.2)):
        plan.solid((a, floor, b), (c, floor + 1.0, d), WOOD, green, 0, 2.4, "base:cover")
        mesh.box((a - 0.04, floor + 0.98, b - 0.04), (c + 0.04, floor + 1.04, d + 0.04), WOOD, cream, 0.008, 2.4)
        axis = 0 if c - a > d - b else 2
        for p in np.arange((a if axis == 0 else b) + 0.12, (c if axis == 0 else d), 0.24):
            for q in ((b - 0.008, d + 0.008) if axis == 0 else (a - 0.008, c + 0.008)):
                m = np.array((p, floor + 0.5, q) if axis == 0 else (q, floor + 0.5, p))
                h = np.array((0.012, 0.47, 0.008) if axis == 0 else (0.008, 0.47, 0.012))
                mesh.box(m - h, m + h, WOOD, shade(green, 0.8), 0)
        # Slim bars of the windows, whose glass is gone
        ends = (a, c) if axis == 0 else (b, d)
        middle = (b + d) / 2 if axis == 0 else (a + c) / 2
        for i in range(1, round((ends[1] - ends[0]) / 1.5)):
            p = ends[0] + (ends[1] - ends[0]) * i / round((ends[1] - ends[0]) / 1.5)
            foot = np.array((p, floor + 1.0, middle) if axis == 0 else (middle, floor + 1.0, p))
            mesh.box(foot - (0.03, 0, 0.03), foot + (0.03, 1.82, 0.03), WOOD, cream, 0)
            plan.hidden(foot - (0.03, 0, 0.03), foot + (0.03, 1.8, 0.03), "round")
        rail = np.array((ends[0], floor + 1.0, middle) if axis == 0 else (middle, floor + 1.0, ends[0]))
        reach = np.array((ends[1] - ends[0], 0, 0) if axis == 0 else (0, 0, ends[1] - ends[0]))
        for i in range(round((ends[1] - ends[0]) * 2.2)):
            p = rail + reach * random.uniform(0.04, 0.96) + (0, 0.04, 0)
            way = np.array((1.0, 0, 0) if axis == 0 else (0, 0, 1.0))
            normal = np.array((0, 0, 1.0) if axis == 0 else (1.0, 0, 0))
            wide, high = random.uniform(0.06, 0.2), random.uniform(0.05, 0.16)
            for s in (1, -1):
                mesh.add("pane", [p, p + way * wide, p + way * wide * random.uniform(0.1, 0.9) + (0, high, 0)], [normal * s] * 3, [[0, 1, 2]], WHITE)
    for a, b in ((x0, z0), (x1 - 0.2, z0), (x0, z1 - 0.2), (x1 - 0.2, z1 - 0.2)):
        plan.solid((a, floor + 1.0, b), (a + 0.2, floor + 2.8, b + 0.2), WOOD, cream, 0)
    # Roof with rafters, boards below and a round lamp
    plan.hidden((x0 - 0.55, floor + 2.8, z0 - 0.55), (x1 + 0.55, floor + 2.98, z1 + 0.55))
    a0, b0, a1, b1, y = x0 - 0.55, z0 - 0.55, x1 + 0.55, z1 + 0.55, floor + 2.8
    mesh.box((a0, y, b0), (a1, y + 0.16, b1), WOOD, (186, 164, 134), 0, 2.4)
    mesh.box((a0 - 0.05, y + 0.08, b0 - 0.05), (a1 + 0.05, y + 0.2, b1 + 0.05), METAL, DARK, 0.01, 2.4)
    mx, mz, peak = (x0 + x1) / 2, (z0 + z1) / 2, y + 1.7
    corners = [(a0, y + 0.18, b1), (a1, y + 0.18, b1), (a1, y + 0.18, b0), (a0, y + 0.18, b0)]
    for i in range(4):
        p, q = np.array(corners[i]), np.array(corners[(i + 1) % 4])
        tip = np.array((mx, peak, mz))
        rows = 9
        for k in range(rows):
            t, u = k / rows, (k + 1) / rows
            lift = np.array((0, 0.03, 0))
            quad = [p + (tip - p) * t + lift, q + (tip - q) * t + lift, q + (tip - q) * u, p + (tip - p) * u]
            normal = kit.unit(np.cross(quad[1] - quad[0], tip - quad[0]))
            mesh.add(ASPHALT, quad, [normal] * 4, [[0, 1, 2], [0, 2, 3]], shade((112, 118, 128), 0.8 + 0.12 * (k % 2)))
            # Front edge of the row
            outward = kit.unit(normal * (1, 0, 1))
            mesh.add(ASPHALT, [quad[0] - lift, quad[1] - lift, quad[1], quad[0]], [outward] * 4, [[0, 1, 2], [0, 2, 3]], (78, 82, 90))
    mesh.lathe((mx, peak - 0.15, mz), (0, 1, 0), [(0, 0.12), (0.3, 0.08), (0.5, 0.02)], METAL, GALVANIZED, 12)
    mesh.box((x1 - 2.6, y + 0.4, z0 + 1.2), (x1 - 2.0, y + 1.9, z0 + 1.8), BRICK, RED_BRICK, 0)
    mesh.box((x1 - 2.66, y + 1.88, z0 + 1.14), (x1 - 1.94, y + 1.98, z0 + 1.86), CONCRETE, SLAB, 0)
    for z in (z0 + 2.4, z1 - 2.4):
        mesh.lathe((mx, y, z), (0, -1, 0), [(0, 0.06), (0.05, 0.06), (0.1, 0.24), (0.14, 0.25)], METAL, (92, 118, 104), 18, False)
        mesh.lathe((mx, y - 0.12, z), (0, -1, 0), [(0, 0.2), (0.03, 0.14), (0.04, 0.02)], "lamp", WHITE, 14)
    # Levers for points and signals
    a, b, z = x0 + 1.1, x0 + 4.9, z0 + 0.5
    plan.hidden((a, floor, z - 0.25), (b, floor + 1.3, z + 0.25), "round")
    mesh.box((a, floor, z - 0.24), (b, floor + 0.52, z + 0.24), METAL, (58, 74, 68), 0.02, 2.4)
    for i in range(16):
        p = a + 0.14 + (b - a - 0.28) * i / 15
        lean = 0.17 if random.random() < 0.25 else -0.1
        tint = ((178, 46, 36), (52, 82, 132), (178, 46, 36), (46, 46, 46), (226, 224, 214))[i % 5]
        mesh.beam((p, floor + 0.5, z), (p, floor + 1.12, z + lean), 0.03, 0.05, METAL, tint)
        mesh.rod((p, floor + 1.1, z + lean), (p, floor + 1.28, z + lean * 1.3), 0.017, METAL, (206, 206, 200), 7)
        mesh.box((p - 0.055, floor + 0.36, z + 0.24), (p + 0.055, floor + 0.46, z + 0.25), METAL, (226, 224, 214), 0)


def platform(plan, x0=21.4, z0=-20, x1=34.6, z1=-7, high=1.0):
    """Loading platform with an edge of stone, rubber buffers and a steel roof on six columns."""
    low, top = plan.solid((x0, 0, z0), (x1, high, z1), CONCRETE, (222, 216, 206), 0, 2.4, "base:platform")
    for a, b, c, d in ((x0, z0, x1, z0 + 0.4), (x0, z1 - 0.4, x1, z1), (x0, z0 + 0.4, x0 + 0.4, z1 - 0.4), (x1 - 0.4, z0 + 0.4, x1, z1 - 0.4)):
        mesh.box((a, high - 0.14, b), (c, high + 0.012, d), CONCRETE, (246, 240, 228), 0.02, 2.4)
    for face in around(low, top):
        for a in np.arange(face.start + 1.0, face.end - 0.4, 2.1):
            face.box(a - 0.2, 0.42, a + 0.2, 0.84, -0.02, 0.1, METAL, (36, 36, 37), 0.02)
        face.dirt(face.start, face.end, 0, 0.6, 0.9, 0.006)
    for a, b in (((x0 + 0.62, z0 + 0.6), (x0 + 0.62, z1 - 0.6)), ((x1 - 0.62, z0 + 0.6), (x1 - 0.62, z1 - 0.6)), ((x0 + 0.6, z1 - 0.62), (x1 - 0.6, z1 - 0.62)), ((x0 + 0.6, z0 + 0.62), (x1 - 0.6, z0 + 0.62))):
        kit.line(a, b, 0.14, kit.MARK_YELLOW, high)
    roof, iron = 4.75, (96, 116, 110)
    rows = (z0 + 0.7, (z0 + z1) / 2 - 1.2, z1 - 0.7)
    for z in rows:
        for x in (x0 + 0.45, x1 - 0.45):
            plan.hidden((x - 0.16, high, z - 0.16), (x + 0.16, roof, z + 0.16), "round")
            plan.hidden((x - 0.5, 3.75, z - 0.5), (x + 0.5, roof, z + 0.5), "canopy")
            mesh.lathe((x, high, z), (0, 1, 0), [(0, 0.2), (0.08, 0.2), (0.14, 0.13), (0.9, 0.12), (0.95, 0.15), (1.0, 0.12), (roof - high - 0.5, 0.1), (roof - high - 0.4, 0.17), (roof - high - 0.2, 0.2)], METAL, iron, 18)
            way = 1 if x < 28 else -1
            mesh.tube([(x, 3.7, z), (x + way * 0.4, 4.2, z), (x + way * 1.3, roof - 0.1, z)], 0.05, METAL, iron, 8, 0.5)
            for s in (-1, 1):
                mesh.tube([(x, 3.7, z), (x, 4.2, z + s * 0.4), (x, roof - 0.1, z + s * 1.2)], 0.05, METAL, iron, 8, 0.5)
        for y0, y1, r in ((roof - 0.24, roof - 0.19, 0.11), (roof - 0.19, roof - 0.04, 0.025), (roof - 0.04, roof, 0.11)):
            mesh.box((x0 - 0.5, y0, z - r), (x1 + 0.3, y1, z + r), METAL, iron, 0)
    for x in np.linspace(x0 - 0.3, x1 + 0.1, 7):
        mesh.box((x - 0.05, roof, z0 - 0.6), (x + 0.05, roof + 0.1, z1 + 0.6), WOOD, (170, 146, 118), 0)
    a, b, c, d = x0 - 0.7, z0 - 0.8, x1 + 0.4, z1 + 0.8
    # A band of glass in the middle lets the light in
    for p, q in ((a, 26.6), (29.4, c)):
        plan.solid((p, roof + 0.1, b), (q, roof + 0.18, d), kit.CLADDING, (188, 190, 182), 0, 2.4, "base:metal")
    plan.hidden((26.6, roof + 0.1, b), (29.4, roof + 0.18, d), "canopy")
    for z in np.linspace(b, d, 14):
        mesh.box((26.6, roof + 0.1, z - 0.025), (29.4, roof + 0.17, z + 0.025), METAL, FRAME, 0)
    for z, q in zip(np.linspace(b, d, 14), np.linspace(b, d, 14)[1:]):
        if random.random() > 0.12:
            for normal in (1.0, -1.0):
                mesh.add("pane", [(26.6, roof + 0.15, z), (29.4, roof + 0.15, z), (29.4, roof + 0.15, q), (26.6, roof + 0.15, q)], [(0, normal, 0)] * 4, [[0, 1, 2], [0, 2, 3]], WHITE)
    for p, q in (((a, b), (c, b)), ((a, d), (c, d)), ((a, b), (a, d)), ((c, b), (c, d))):
        mesh.box((p[0] - 0.04, roof + 0.02, p[1] - 0.04), (q[0] + 0.04, roof + 0.24, q[1] + 0.04), METAL, iron, 0)
    for x in (24.2, 31.8):
        for z in (z0 + 2.6, z1 - 4.4):
            tube_lamp(x, roof - 0.35, z, 0, 1.5)
