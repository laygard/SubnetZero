"""Surfaces, frames, pipes and lamps of the map "U-Boot", see uboot.py."""
import math

import numpy as np

import map_kit as kit
import uboot_parts as parts
from geometry import quads
from map_kit import BLACK, METAL, WHITE, Face, mesh, random, shade
from uboot_parts import BRASS, CHROME, GRAPHITE, HULL, IVORY, SCARLET, SEA, WOOD, bolts, drum, fine, ring, wheel

PLATE, TILES, RUBBER = "base:tread", "base:tiles", "base:lino"
STEELS = (150, 156, 164)
# Floor, bands of the walls from below: (up to, material, tint), ceiling
STYLES = {
    "dark": ((PLATE, STEELS), [(1.05, METAL, GRAPHITE), (1.11, METAL, CHROME), (99, METAL, HULL)], (METAL, (92, 98, 108))),
    "torpedo": ((PLATE, STEELS), [(1.05, METAL, (66, 84, 82)), (1.11, METAL, CHROME), (99, METAL, (172, 178, 170))], (METAL, (196, 200, 194))),
    "missile": ((PLATE, (176, 182, 190)), [(1.05, METAL, GRAPHITE), (1.11, METAL, CHROME), (99, METAL, (74, 80, 90))], (METAL, (112, 120, 132))),
    "crew": ((RUBBER, (132, 150, 142)), [(1.1, METAL, (92, 118, 116)), (1.16, METAL, CHROME), (99, METAL, (206, 204, 190))], (METAL, (214, 212, 202))),
    "wood": ((RUBBER, (150, 92, 74)), [(0.14, WOOD, (140, 104, 82)), (1.02, WOOD, (198, 152, 118)), (1.09, WOOD, (160, 120, 92)), (99, METAL, (206, 196, 170))], (METAL, (216, 208, 188))),
    "tiles": ((TILES, (206, 214, 214)), [(2.05, TILES, (222, 230, 230)), (2.12, METAL, CHROME), (99, METAL, (210, 216, 214))], (METAL, (206, 212, 210))),
    "pool": ((TILES, (214, 222, 220)), [(2.05, TILES, (132, 186, 194)), (2.15, TILES, (40, 84, 120)), (99, METAL, (206, 216, 216))], (METAL, (200, 212, 214))),
    "control": ((RUBBER, (84, 90, 98)), [(1.05, METAL, (48, 52, 58)), (1.12, METAL, CHROME), (99, METAL, (76, 82, 92))], (METAL, (96, 102, 112))),
    "reactor": ((PLATE, (168, 172, 170)), [(1.05, METAL, (150, 118, 40)), (1.13, METAL, BLACK), (99, METAL, (186, 190, 180))], (METAL, (196, 200, 194))),
    "engine": ((PLATE, (150, 154, 156)), [(1.05, METAL, (64, 92, 84)), (1.11, METAL, CHROME), (99, METAL, (168, 178, 168))], (METAL, (192, 200, 194))),
    "crawl": ((PLATE, (150, 150, 146)), [(99, METAL, (150, 138, 104))], (METAL, (128, 118, 92))),
}


def style_at(rooms, x, y, z):
    for x0, z0, x1, z1, y0, y1, name in rooms:
        if x0 - 0.02 <= x <= x1 + 0.02 and z0 - 0.02 <= z <= z1 + 0.02 and y0 - 0.02 <= y <= y1 + 0.02:
            return name, y0
    return "crawl", math.floor(y / 3.2 + 0.01) * 3.2 if y > -0.02 else -1.6


def skin(boxes, rooms):
    """Lays the surfaces of the rooms onto all structural boxes. Every side is cut where a room ends or a band changes."""
    xs, zs, ys = (sorted({v for r in rooms for v in (r[i], r[j])}) for i, j in ((0, 2), (1, 3), (4, 5)))
    for low, high, kind in boxes:
        for name, axis, sign in (("-x", 0, -1), ("+x", 0, 1), ("-z", 2, -1), ("+z", 2, 1), ("-y", 1, -1), ("+y", 1, 1)):
            plane = high[axis] if sign > 0 else low[axis]
            others = [i for i in range(3) if i != axis]
            cuts = [[low[i], *(v for v in (xs, ys, zs)[i] if low[i] + 0.01 < v < high[i] - 0.01), high[i]] for i in others]
            for a0, a1 in zip(cuts[0], cuts[0][1:]):
                for b0, b1 in zip(cuts[1], cuts[1][1:]):
                    p, q = np.zeros(3), np.zeros(3)
                    p[axis] = q[axis] = plane
                    p[others[0]], q[others[0]], p[others[1]], q[others[1]] = a0, a1, b0, b1
                    probe = (p + q) / 2
                    probe[axis] += sign * 0.06
                    look, base = style_at(rooms, *probe)
                    floor, bands, ceiling = STYLES[look]
                    if axis == 1:
                        material, tint = floor if sign > 0 else ceiling
                        if sign > 0:
                            mesh.sheet((p[0], plane, q[2]), (1, 0, 0), (0, 0, -1), q[0] - p[0], q[2] - p[2], material, tint, 3.2)
                        else:
                            mesh.sheet((p[0], plane, p[2]), (1, 0, 0), (0, 0, 1), q[0] - p[0], q[2] - p[2], material, tint, 3.2)
                        continue
                    face = Face(p, q, name)
                    level = p[1]
                    for top, material, tint in bands:
                        end = min(q[1], base + top)
                        if end > level + 0.002:
                            face.flat(face.start, level, face.end, end, 0, material, tint, 3.2)
                            level = end


def frames(openings):
    """Every way through a bulkhead gets a chrome frame with round corners, as in a ship."""
    for low, high in openings:
        low, high = np.array(low, dtype=float), np.array(high, dtype=float)
        axis = 0 if high[0] - low[0] < high[2] - low[2] else 2
        along, tall = 2 - axis, high[1] - low[1]
        middle = (low[along] + high[along]) / 2
        half, r = (high[along] - low[along]) / 2, 0.3 if tall > 1.8 else 0.22
        # Inner line of the frame: straight sides, round corners above, below as well where one has to climb through
        line = [(-half, 0.0), (-half, tall - r)] + [(-half + r - r * math.cos(t), tall - r + r * math.sin(t)) for t in np.linspace(0, math.pi / 2, 7)[1:]]
        line += [(-a, y) for a, y in reversed(line)]
        outer = [(a * (half + 0.13) / half if abs(a) > half - 0.001 else math.copysign(min(abs(a) + 0.13 * (abs(a) - (half - r)) / r + 0.0, half + 0.13), a) if abs(a) > half - r else a, y if y < tall - r else y + 0.13 * (y - tall + r) / r) for a, y in line]
        window = tall < 1.5 and low[1] % 3.2 > 0.5
        for sign, plane in ((-1, low[axis] - 0.03), (1, high[axis] + 0.03)):
            normal = np.zeros(3)
            normal[axis] = sign
            points = []
            for a, y in line + outer:
                p = np.zeros(3)
                p[axis], p[1], p[along] = plane, low[1] + y, middle + a
                points.append(p)
            n = len(line)
            mesh.add(METAL, points, np.tile(normal, (2 * n, 1)), quads(np.arange(2 * n).reshape(2, n)), CHROME if tall > 1.8 or window else (206, 164, 48))
            # Outer edge of the frame down to the wall
            side = []
            for a, y in outer:
                for depth in (0.03, 0.0):
                    p = np.zeros(3)
                    p[axis], p[1], p[along] = plane - sign * (0.03 - depth), low[1] + y, middle + a
                    side.append(p)
            out = np.array([(a / (abs(a) + 1e-6), 0.0) if y < tall - 0.01 else (0.3 * np.sign(a), 1.0) for a, y in outer])
            normals = np.zeros((2 * n, 3))
            normals[:, along], normals[:, 1] = np.repeat(out[:, 0], 2), np.repeat(out[:, 1], 2)
            mesh.add(METAL, side, normals / np.linalg.norm(normals, axis=1, keepdims=True), quads(np.arange(2 * n).reshape(n, 2)), CHROME)
        # Inside of the frame, with the filled corners
        points, normals = [], []
        for i, (a, y) in enumerate(line):
            before, after = line[max(i - 1, 0)], line[min(i + 1, len(line) - 1)]
            d = np.array((after[0] - before[0], after[1] - before[1]))
            d /= np.linalg.norm(d) + 1e-9
            for plane in (low[axis] - 0.03, high[axis] + 0.03):
                p, m = np.zeros(3), np.zeros(3)
                # A little in front of the wall, otherwise both flicker
                p[axis], p[1], p[along] = plane, low[1] + y - 0.006 * d[0], middle + a + 0.006 * d[1]
                m[along], m[1] = d[1], -d[0]
                points.append(p)
                normals.append(m)
        mesh.add(METAL, points, normals, quads(np.arange(len(points)).reshape(-1, 2)), GRAPHITE)
        kit.keep(-1)
        if low[1] % 3.2 < 0.1 and tall > 1.8:
            a, b = low.copy(), high.copy()
            b[1] = low[1] + 0.012
            a[1] = low[1] + 0.001
            mesh.box(a, b, METAL, (206, 164, 48), 0)


def door_leaf(face, along, base, side, wide=1.0, tall=2.05, tint=HULL):
    """Heavy door that stands open, flat against the wall beside its frame. side: -1 or 1."""
    c = along + side * wide / 2
    face.box(c - wide / 2, base + 0.12, c + wide / 2, base + tall, 0.01, 0.1, METAL, tint, 0.05, 0.95)
    face.box(c - wide / 2 + 0.1, base + 0.24, c + wide / 2 - 0.1, base + tall - 0.12, 0.09, 0.115, METAL, shade(tint, 1.15), 0.02)
    wheel(face.point(c, base + 1.1, 0.13), face.normal, 0.2, CHROME)
    for y in (0.45, 1.75):
        face.box(c - side * (wide / 2 + 0.05) - 0.07, base + y - 0.09, c - side * (wide / 2 + 0.05) + 0.07, base + y + 0.09, 0, 0.09, METAL, CHROME, 0.012)
        for s in (-1, 1):
            face.box(c + s * (wide / 2 - 0.06) - 0.035, base + y - 0.02, c + s * (wide / 2 - 0.06) + 0.035, base + y + 0.02, 0.09, 0.135, METAL, CHROME, 0.006)


def cove(x0, x1, wall, y0, y1, reach, tint, ribs=2.4, plan=None):
    """Round transition from the wall to the ceiling, along x, with frames of the hull below it. wall: its z, the room lies towards 0."""
    side = -1 if wall > 0 else 1
    turn = np.linspace(0, math.pi / 2, 11)
    across, up = wall + side * (reach - reach * np.cos(turn)), y0 + (y1 - y0) * np.sin(turn)
    normal = np.stack([np.zeros(11), -np.sin(turn) / (y1 - y0), side * np.cos(turn) / reach], 1)
    normal /= np.linalg.norm(normal, axis=1, keepdims=True)
    columns = np.linspace(x0, x1, max(2, round((x1 - x0) / 1.2) + 1))
    points = [(x, y, z) for x in columns for y, z in zip(up, across)]
    mesh.add(METAL, points, np.tile(normal, (len(columns), 1)), quads(np.arange(len(points)).reshape(len(columns), 11)), tint)
    # Bodies in steps behind it, so that nobody jumps or shoots through
    count = math.ceil(max(reach, y1 - y0) / 0.36)
    for a, b in zip(np.linspace(0, math.pi / 2, count + 1), np.linspace(0, math.pi / 2, count + 1)[1:]):
        deep = reach - reach * math.cos((a + b) / 2)
        low, high = y0 + (y1 - y0) * math.sin(a), y0 + (y1 - y0) * math.sin(b)
        if deep > 0.06:
            plan.hidden((x0, low, min(wall, wall + side * deep)), (x1, high, max(wall, wall + side * deep)), "canopy")
    for x in np.arange(x0 + ribs / 2, x1, ribs) if ribs else ():
        inner = np.stack([np.zeros(11), up, across], 1) + normal * 0.09
        rows = []
        for d, lift in ((-0.05, 0.0), (-0.05, 1.0), (0.05, 1.0), (0.05, 0.0)):
            rows.append(np.stack([np.full(11, x + d), up + normal[:, 1] * 0.09 * lift, across + normal[:, 2] * 0.09 * lift], 1))
        for a, b, m in ((0, 1, (-1, 0, 0)), (1, 2, None), (2, 3, (1, 0, 0))):
            pts = np.concatenate([rows[a], rows[b]])
            mesh.add(METAL, pts, np.tile(normal, (2, 1)) if m is None else np.tile(m, (22, 1)), quads(np.arange(22).reshape(2, 11)), shade(tint, 1.25))
        # The frame goes on down the wall to the deck, unless there is a door.
        deck = max((h for h in (0.0, 3.2, 6.4, 9.6) if h < y0 - 1.0), default=0.0)
        face = Face((x0, deck, wall), (x1, y0, wall), "+z" if side > 0 else "-z")
        if ribs == 2.4 and x1 - x0 > 25:
            continue
        if free(plan, face, x, deck + 1.2, 0.3, 1.15):
            rib(face, x, deck, y0, shade(tint, 1.25))


def free(plan, face, along, y, half, tall):
    """Whether a wall goes on behind this place and nothing stands in front of it. Where a wall may break nothing hangs on it."""
    middle = face.point(along, y, 0)
    if any(abs(middle[1] - place[1]) < 1.6 and np.linalg.norm((middle - place)[[0, 2]]) < wide / 2 + half + 0.25 for place, wide in plan.weak):
        return False
    for a in np.linspace(along - half, along + half, 3 if half < 0.1 else 7):
        for h in (y - tall, y, y + tall):
            if not solid(plan, face.point(a, h, -0.06)) or solid(plan, face.point(a, h, 0.12)):
                return False
    return True


def solid(plan, point):
    if len(plan.boxes) != getattr(plan, "counted", 0):
        plan.counted = len(plan.boxes)
        plan.bounds = np.array([b[0] for b in plan.boxes]), np.array([b[1] for b in plan.boxes])
    lows, highs = plan.bounds
    return bool(((lows < point) & (highs > point)).all(1).any())


def rib(face, along, y0, y1, tint):
    face.box(along - 0.05, y0, along + 0.05, y1, 0, 0.09, METAL, tint, 0.006, 1.2)


def rail(low, high):
    """Breast-high plate with a chrome handrail. Shots do not pass, just as its collision says."""
    axis = 0 if high[0] - low[0] > high[2] - low[2] else 2
    middle = (low + high) / 2
    mesh.box(low + (0, 0.06, 0), (high[0], high[1] - 0.12, high[2]), METAL, shade(HULL, 0.9), 0.008, 1.2)
    a, b = middle.copy(), middle.copy()
    a[axis], b[axis], a[1], b[1] = low[axis], high[axis], high[1] - 0.03, high[1] - 0.03
    mesh.rod(a, b, 0.032, METAL, CHROME, 14)
    count = max(1, round((high[axis] - low[axis]) / 1.3))
    for i in range(count + 1):
        p = middle.copy()
        p[axis] = min(max(low[axis] + (high[axis] - low[axis]) * i / count, low[axis] + 0.03), high[axis] - 0.03)
        mesh.box((p[0] - 0.03, low[1], p[2] - 0.06), (p[0] + 0.03, high[1] - 0.05, p[2] + 0.06), METAL, CHROME, 0.008) if axis == 0 else mesh.box((p[0] - 0.06, low[1], p[2] - 0.03), (p[0] + 0.06, high[1] - 0.05, p[2] + 0.03), METAL, CHROME, 0.008)


class Lights:
    """Lamps that one sees, together with the light they give."""

    COLORS = {"white": ("lamp_white", "#e6f0ff"), "blue": ("lamp_blue", "#4f8dff"), "red": ("lamp_red", "#ff3a26"), "warm": ("lamp_warm", "#ffd2a0")}

    def __init__(self):
        self.lamps = []

    def tube(self, x, y, z, color, long=1.2, axis=0, light=None):
        """Lying tube in a housing below the ceiling. light: (reach, energy)."""
        material, tone = self.COLORS[color]
        half = np.array((long / 2, 0, 0.07)) if axis == 0 else np.array((0.07, 0, long / 2))
        c = np.array((x, y, z), dtype=float)
        mesh.box(c - half - (0.03, 0.05, 0.03), c + half + (0.03, 0, 0.03), METAL, GRAPHITE, 0.01)
        mesh.box(c - half - (0, 0.09, 0), c + half - (0, 0.045, 0), material, WHITE, 0.015)
        for s in (-1, 1):
            e = c + half * (s, 0, 0) if axis == 0 else c + half * (0, 0, s)
            mesh.box(e - (0.035, 0.105, 0.085), e + (0.035, 0, 0.085), METAL, CHROME, 0.008)
        if light:
            self.lamps.append({"position": [round(float(x), 2), round(float(y) - 0.35, 2), round(float(z), 2)], "color": tone, "range": light[0], "energy": light[1]})

    def bulkhead(self, face, along, y, color, light=None):
        """Round caged lamp on a wall."""
        material, tone = self.COLORS[color]
        c = face.point(along, y, 0)
        drum(c, face.normal, [(0, 0.15), (0.04, 0.15), (0.05, 0.12)], GRAPHITE, 20)
        mesh.lathe(c + face.normal * 0.04, face.normal, [(0, 0.105), (0.04, 0.095), (0.07, 0.06), (0.08, 0.01)], material, WHITE, 20)
        ring(c + face.normal * 0.05, face.normal, 0.125, 0.012)
        for turn in (0, 1):
            d = face.right * 0.12 if turn else np.array((0, 0.12, 0))
            mesh.tube([c - d + face.normal * 0.05, c - d * 0.5 + face.normal * 0.125, c + d * 0.5 + face.normal * 0.125, c + d + face.normal * 0.05], 0.008, METAL, CHROME, 6)
        if light:
            p = c + face.normal * 0.35
            self.lamps.append({"position": [round(float(v), 2) for v in p], "color": tone, "range": light[0], "energy": light[1]})


def pipes(a, b, up, rows, spread=(0, 0, 1)):
    """Bundle of pipes side by side below a ceiling. rows: (radius, tint)."""
    a, b, spread = np.array(a, dtype=float), np.array(b, dtype=float), np.array(spread, dtype=float)
    place = 0.0
    way = (b - a) / np.linalg.norm(b - a)
    start = place
    for r, tint in rows:
        place += r
        p, q = a + spread * place - (0, r + up, 0), b + spread * place - (0, r + up, 0)
        length = float(np.linalg.norm(q - p))
        mesh.lathe(p, way, [(0, r), (length, r)], METAL, tint, 14 if r > 0.05 else 9, exact=True)
        mesh.keep_ends(p, q, -way, way, r, length)
        for at in np.arange(1.8, length - 0.2, 3.6) if r > 0.05 else ():
            mesh.lathe(p + way * (at - 0.03), way, [(0, r), (0, r * 1.4), (0.06, r * 1.4), (0.06, r)], METAL, tint, 14, caps=False, exact=True)
        place += r + 0.025
    # Both ends leave through a block that hangs from the ceiling
    deep = 2 * max(r for r, _ in rows) + up + 0.015
    for end, inwards in ((a, way), (b, -way)):
        p, q = end - inwards * 0.01 - spread * 0.02, end + inwards * 0.05 + spread * (place + 0.005)
        mesh.box(np.minimum(p, q) - (0, deep, 0), np.maximum(p, q), METAL, (150, 74, 52), 0)
    for d in np.arange(0.6, np.linalg.norm(b - a), 1.8):
        p = a + way * d
        size = np.abs(way) * 0.025 + np.abs(spread) * 0
        low = np.minimum(p - size, p - size + spread * place) - (0, 0.02 + up, 0)
        high = np.maximum(p + size, p + size + spread * place)
        mesh.box(low, high - (0, up * 0, 0), METAL, GRAPHITE, 0)


# ---------- What is mounted on the walls ----------

def gland(face, a, y, half, tint):
    """Flat box on the wall through which pipes or cables leave the room. y: its middle."""
    face.box(a - half, y - 0.05, a + half, y + 0.05, 0, 0.092, METAL, shade(tint, 0.9), 0)
    face.box(a - half - 0.025, y - 0.075, a + half + 0.025, y + 0.075, 0, 0.014, METAL, shade(tint, 0.75), 0)


def turn_of(face):
    return round(math.degrees(math.atan2(face.normal[0], face.normal[2])))


def switch_box(face, a, y, tint):
    kind = int(a * 7) % 3
    with fine(f"switch_box_{tint[0]}", face.point(a, y, 0), turn_of(face)):
        face.box(a - 0.24, y - 0.32, a + 0.24, y + 0.32, 0, 0.1, METAL, tint, 0.008)
        face.box(a - 0.2, y - 0.28, a + 0.2, y + 0.28, 0.09, 0.115, METAL, shade(tint, 1.12), 0.006)
        for i in range(3):
            c = face.point(a - 0.11 + i * 0.11, y + 0.145, 0.115)
            turned(c, face.normal, [(0, 0.034), (0.012, 0.03), (0.03, 0.022), (0.034, 0.0)], BLACK, 18)
            turned(face.point(a - 0.11 + i * 0.11, y + 0.23, 0.115), face.normal, [(0, 0.016), (0.012, 0.012), (0.016, 0.0)], WHITE, 14)
        for s in (-0.12, 0.0, 0.12):
            turned(face.point(a + s, y + 0.32, 0.045), (0, 1, 0), [(0, 0.024), (0.03, 0.022), (0.035, 0.014)], CHROME, 12)
            face.tube([(a + s, y + 0.32, 0.045), (a + s, y + 0.75, 0.045)], 0.014, (BLACK, BRASS, GRAPHITE)[int(s * 8 + 1)], sides=8)
        gland(face, a, y + 0.79, 0.18, tint)
    face.decal(("voltage", "switches", "warning")[kind], a, y - 0.1, 0.22, 0.22, out=0.118)


def gauges(face, a, y, tint):
    """Board with round dials."""
    with fine(f"gauges_{tint[0]}", face.point(a, y, 0), turn_of(face)):
        face.box(a - 0.36, y - 0.22, a + 0.36, y + 0.22, 0, 0.035, METAL, tint, 0.012)
        for i in range(3):
            spot = a - 0.23 + i * 0.23
            parts.dial(face, spot, y + 0.05, 0.085, -70 + 60 * i, 0.035)
            face.box(spot - 0.06, y - 0.15, spot + 0.06, y - 0.1, 0.03, 0.042, METAL, IVORY, 0)
        for s in (-0.2, 0.2):
            face.tube([(a + s, y - 0.22, 0.03), (a + s, y - 0.7, 0.03)], 0.012, BRASS, sides=8)
            gland(face, a + s, y - 0.74, 0.055, tint)


def turned(center, axis, profile, tint, sides):
    """Small round part with no more sides than named and no back."""
    mesh.lathe(center, axis, profile, METAL, tint, sides, caps=False, exact=True)


def valve(face, a, y, tint):
    """Upright pipe with a shut-off wheel."""
    with fine(f"valve_{tint[0]}_{tint[2]}", face.point(a, y, 0), turn_of(face)):
        shut_off(face, a, y, tint)


def shut_off(face, a, y, tint):
    base, top = y - 1.35, y + 1.2
    face.tube([(a, base, 0.0), (a, base, 0.075), (a, top, 0.075), (a, top, 0.0)], 0.045, tint, sides=14, bend=0.07)
    for h in (base, top):
        turned(face.point(a, h, 0), face.normal, [(0, 0.085), (0.014, 0.085), (0.014, 0.045)], tint, 16)
    for h in (y - 0.3, y + 0.3):
        turned(face.point(a, h, 0.075), (0, 1, 0), [(0, 0.045), (0, 0.075), (0.05, 0.075), (0.05, 0.045)], CHROME, 10)
    turned(face.point(a, y - 0.12, 0.075), (0, 1, 0), [(0, 0.04), (0.04, 0.078), (0.2, 0.078), (0.24, 0.04)], tint, 12)
    wheel(face.point(a, y, 0.11), face.normal, 0.12)


def conduits(face, a, y, tint):
    base, top = y - 1.35, y + 1.25
    for i, (r, tone) in enumerate(((0.03, CHROME), (0.022, BRASS), (0.035, tint), (0.018, BLACK), (0.026, SCARLET))):
        p = a - 0.17 + i * 0.085
        face.tube([(p, base, r + 0.015), (p, top, r + 0.015)], r, tone, sides=10)
    for h in (y - 0.9, y, y + 0.8):
        face.box(a - 0.23, h, a + 0.23, h + 0.035, 0, 0.085, METAL, GRAPHITE, 0)
    for h in (base, top):
        gland(face, a, h, 0.23, tint)


def intercom(face, a, y, tint):
    face.box(a - 0.1, y - 0.17, a + 0.1, y + 0.17, 0, 0.07, METAL, GRAPHITE, 0)
    face.box(a - 0.07, y - 0.12, a - 0.02, y + 0.12, 0.06, 0.115, METAL, BLACK, 0)
    for i in range(3):
        face.box(a + 0.02, y - 0.09 + i * 0.07, a + 0.07, y - 0.05 + i * 0.07, 0.065, 0.078, "led" if i == 2 else METAL, IVORY, 0)
    face.tube([(a - 0.045, y - 0.12, 0.09), (a - 0.03, y - 0.34, 0.06), (a + 0.05, y - 0.3, 0.04), (a + 0.05, y - 0.15, 0.04)], 0.008, BLACK, sides=4)


def alarm_button(face, a, y):
    """Large red button in a box with black and yellow edges, a red lamp above it and a cable that leaves upwards."""
    face.box(a - 0.17, y - 0.19, a + 0.17, y + 0.19, 0, 0.075, METAL, (214, 172, 40), 0.012)
    for i in range(4):
        for h in (y - 0.175, y + 0.145):
            face.box(a - 0.15 + i * 0.08, h, a - 0.11 + i * 0.08, h + 0.03, 0.07, 0.077, METAL, BLACK, 0)
    face.box(a - 0.125, y - 0.125, a + 0.125, y + 0.125, 0.07, 0.085, METAL, (226, 224, 214), 0.006)
    turned(face.point(a, y, 0.08), face.normal, [(0, 0.075), (0.02, 0.075), (0.02, 0.04), (0.04, 0.04)], CHROME, 24)
    turned(face.point(a, y, 0.11), face.normal, [(0, 0.066), (0.012, 0.074), (0.025, 0.066), (0.036, 0.03)], (206, 26, 20), 28)
    face.box(a - 0.05, y + 0.22, a + 0.05, y + 0.29, 0, 0.05, METAL, GRAPHITE, 0.006)
    face.box(a - 0.04, y + 0.23, a + 0.04, y + 0.28, 0.045, 0.085, "lamp_red", WHITE, 0.012)
    face.tube([(a, y + 0.29, 0.03), (a, y + 0.85, 0.03)], 0.014, BLACK, sides=8)
    gland(face, a, y + 0.89, 0.06, (150, 156, 156))


def cooling(face, a, y, tint):
    """Outlet of the air conditioning."""
    y += 0.38
    face.box(a - 0.3, y - 0.16, a + 0.3, y + 0.16, 0, 0.012, METAL, (26, 28, 30), 0)
    for u0, v0, u1, v1 in ((-0.33, -0.19, 0.33, -0.15), (-0.33, 0.15, 0.33, 0.19), (-0.33, -0.15, -0.29, 0.15), (0.29, -0.15, 0.33, 0.15)):
        face.box(a + u0, y + v0, a + u1, y + v1, 0, 0.034, METAL, shade(tint, 1.1), 0)
    for k in range(7):
        face.box(a - 0.29, y - 0.135 + k * 0.042, a + 0.29, y - 0.113 + k * 0.042, 0.01, 0.028, METAL, tint, 0)


def cupboard(face, a, y, tint):
    """Locker above the heads, with two flaps."""
    face.box(a - 0.6, y + 0.58, a + 0.6, y + 1.04, 0, 0.3, WOOD, (196, 150, 116), 0.012)
    for s in (-1, 1):
        face.box(a + s * 0.3 - 0.285, y + 0.6, a + s * 0.3 + 0.285, y + 1.02, 0.3, 0.316, WOOD, (214, 166, 128), 0.006)
        face.box(a + s * 0.3 - 0.06, y + 0.63, a + s * 0.3 + 0.06, y + 0.648, 0.316, 0.336, METAL, BRASS, 0)
    face.box(a - 0.6, y + 0.55, a + 0.6, y + 0.58, 0, 0.3, METAL, CHROME, 0)


def notices(face, a, y, tint):
    """Board with papers held by pins."""
    face.box(a - 0.42, y - 0.24, a + 0.42, y + 0.3, 0, 0.02, WOOD, (150, 112, 84), 0.006)
    face.box(a - 0.39, y - 0.21, a + 0.39, y + 0.27, 0.02, 0.023, "cloth", (120, 92, 66), 0)
    for k, (u, v, w, h, tone) in enumerate(((-0.24, 0.08, 0.21, 0.297, (232, 230, 220)), (0.02, 0.1, 0.21, 0.297, (226, 218, 190)), (0.26, 0.12, 0.18, 0.24, (232, 230, 220)), (0.27, -0.12, 0.2, 0.13, (206, 214, 222)), (-0.2, -0.14, 0.15, 0.1, (238, 220, 150)))):
        face.box(a + u - w / 2, y + v - h / 2, a + u + w / 2, y + v + h / 2, 0.022, 0.0245, METAL, tone, 0)
        for r in range(2 if h < 0.2 else 7):
            face.box(a + u - w * 0.38, y + v + h * 0.3 - r * 0.03, a + u + w * (0.38 if r % 3 else 0.1), y + v + h * 0.3 - r * 0.03 + 0.008, 0.024, 0.0252, METAL, (70, 72, 80), 0)
        turned(face.point(a + u, y + v + h / 2 - 0.015, 0.024), face.normal, [(0, 0.008), (0.012, 0.006)], SCARLET if k % 2 else BRASS, 8)


def sign(face, a, y, tint):
    face.box(a - 0.16, y - 0.16, a + 0.16, y + 0.16, 0, 0.012, METAL, (226, 224, 214), 0)
    face.decal(str(random.choice(["extinguisher", "helmet", "no_fire", "hot", "exit"])), a, y, 0.27, 0.27, out=0.016)


def handhold(face, a, y, tint):
    face.tube([(a - 0.45, y - 0.1, 0.0), (a - 0.45, y - 0.1, 0.075), (a + 0.45, y - 0.1, 0.075), (a + 0.45, y - 0.1, 0.0)], 0.018, CHROME, sides=8)


MACHINE = (switch_box, gauges, valve, conduits, conduits, valve, switch_box, sign, intercom, cooling, gauges)
CREW = (sign, intercom, cooling, conduits, handhold, cupboard, cupboard, notices)
MOST = {"intercom": 1, "sign": 1, "notices": 1, "cooling": 2}  # on one wall of a room people live in
KINDS = {"torpedo": MACHINE, "missile": MACHINE, "engine": MACHINE, "reactor": MACHINE, "control": (switch_box, gauges, gauges, conduits, intercom, cooling, switch_box), "dark": (valve, conduits, gauges, handhold, switch_box), "crew": CREW,
         "wood": (intercom, cooling, handhold, sign, cupboard, cupboard, cupboard, notices), "tiles": (cooling, sign, handhold, valve), "pool": (cooling, handhold, sign, valve)}


def fittings(plan, rooms):
    """Fills the walls of every room with boards, valves and cables, wherever a wall is free."""
    tints = {"torpedo": (150, 162, 156), "missile": (96, 104, 116), "control": (92, 100, 112), "dark": (96, 104, 114), "reactor": (170, 172, 160), "engine": (120, 144, 132)}
    placed = 0
    for x0, z0, x1, z1, y0, y1, name in rooms:
        for deck in (0.0, 3.2, 6.4, 9.6):
            if not (y0 - 0.02 <= deck or deck - y0 < 0.3) or deck < y0 - 0.02 or deck > y1 - 2:
                continue
            for low, high, side in (((x0, deck, z0), (x0, y1, z1), "+x"), ((x1, deck, z0), (x1, y1, z1), "-x"), ((x0, deck, z0), (x1, y1, z0), "+z"), ((x0, deck, z1), (x1, y1, z1), "-z")):
                face, last, names, over, taken = Face(low, high, side), [], [], [], []
                for a in np.arange(face.start + 0.6, face.end - 0.4, 0.42):
                    build = KINDS[name][int(random.integers(len(KINDS[name])))]
                    half = {"gauges": 0.46, "handhold": 0.55, "cooling": 0.42, "switch_box": 0.34, "cupboard": 0.64, "notices": 0.46}.get(build.__name__, 0.3)
                    if last and a - half < last[-1] + 0.12:
                        continue
                    if not free(plan, face, a, deck + 1.35, half, 1.2) or random.random() < (0.32 if KINDS[name] is MACHINE else 0.45):
                        continue
                    # A deck must be below, not just the next wall.
                    if not solid(plan, face.point(a, deck - 0.05, 0.3)):
                        continue
                    if name in ("wood", "crew"):
                        names.append(build.__name__)
                        if names.count(build.__name__) > MOST.get(build.__name__, 9) or (build is cupboard and y1 - deck < 2.6):
                            continue
                    if build is cupboard:
                        p, q = face.point(a - 0.6, deck + 2.0, 0), face.point(a + 0.6, deck + 2.49, 0.316)
                        over.append((np.minimum(p, q), np.maximum(p, q)))
                    # The shelves of the galley stand here
                    if not (build is handhold and x0 < -17 and abs(face.point(a, 0, 0)[2] + 9.6) < 1.4 and side == "+x" and deck == 3.2):
                        build(face, a, deck + 1.45, tints.get(name, (190, 192, 184)))
                    last.append(a + half)
                    taken.append((a - half, a + half))
                    placed += 1
                for a in np.arange(face.start + 0.85, face.end - 0.4, 1.5) if name in ("wood", "crew") else ():
                    # Strips over the joints of the wall panels
                    if not any(p - 0.04 < a < q + 0.04 for p, q in taken) and free(plan, face, a, deck + 1.35, 0.03, 1.2):
                        face.box(a - 0.022, deck + 1.16, a + 0.022, min(y1, deck + 2.6), 0, 0.012, METAL, shade((206, 204, 190), 0.84), 0)
                for box in over:
                    plan.hidden(*box, "canopy")
    print(f"   {placed} fittings on the walls")


# ---------- What hangs below the decks ----------

def overhead(plan, rooms):
    """Beams across the ceiling of every room and pipes through them, as far as a deck is above. All of it is flat, so nobody bumps into it."""
    count = 0
    for x0, z0, x1, z1, y0, y1, name in rooms:
        if name in ("tiles", "pool") or (name == "missile" and y1 > 9):
            continue
        tint = shade(STYLES[name][2][1], 0.72)
        size = (x1 - x0, z1 - z0)
        along = 0 if size[0] >= size[1] else 1
        starts, ends = (x0, z0), (x1, z1)

        def place(a, c, y):
            return np.array((a, y, c) if along == 0 else (c, y, a))

        def runs(line, fixed):
            """Pieces of a line below the deck: whether something is above and nothing in the way."""
            piece = []
            for value in line:
                spot = place(fixed, value, y1) if line is across else place(value, fixed, y1)
                if solid(plan, spot + (0, 0.06, 0)) and not solid(plan, spot - (0, 0.07, 0)):
                    piece.append(value)
                    continue
                if len(piece) > 4:
                    yield piece[0], piece[-1]
                piece = []
            if len(piece) > 4:
                yield piece[0], piece[-1]

        across = np.arange(starts[1 - along] + 0.02, ends[1 - along], 0.2)
        length = np.arange(starts[along] + 0.02, ends[along], 0.2)
        for a in np.arange(starts[along] + 1.0, ends[along] - 0.3, 1.9):
            for c0, c1 in runs(across, a):
                for deep, half in ((0.105, 0.022), (0.12, 0.06)):
                    p, q = place(a - half, c0, y1 - deep), place(a + half, c1, y1 - (0 if half < 0.05 else 0.105))
                    mesh.box(np.minimum(p, q), np.maximum(p, q), METAL, tint, 0)
                count += 1
        wide = size[1 - along]
        for share in ((0.3, 0.72) if wide > 4 else (0.3,)):
            c = starts[1 - along] + wide * share
            for a0, a1 in runs(length, c):
                tones = ((0.036, CHROME), (0.026, SCARLET if share < 0.5 else BRASS), (0.032, SEA), (0.018, BLACK), (0.018, BLACK))
                for r, tone in tones:
                    mesh.lathe(place(a0, c, y1 - 0.055), place(a1, c, 0) - place(a0, c, 0), [(0, r), (a1 - a0, r)], METAL, tone, 8 if r < 0.03 else 10, caps=False, exact=True)
                    c += r + 0.045
    print(f"   {count} beams below the decks")
