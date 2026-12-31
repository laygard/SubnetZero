"""Surfaces, frames, pipes and lamps of the map "U-Boot", see uboot.py."""
import math

import numpy as np

import map_kit as kit
from geometry import quads
from map_kit import BLACK, METAL, WHITE, Face, mesh, random, shade
from uboot_parts import BRASS, CHROME, GRAPHITE, HULL, IVORY, SCARLET, SEA, WOOD, bolts, drum, ring, wheel

PLATE, TILES, RUBBER = "base:tread", "base:tiles", "base:floor"
STEELS = (150, 156, 164)
# Floor, bands of the walls from below: (up to, material, tint), ceiling
STYLES = {
    "dark": ((PLATE, STEELS), [(1.05, METAL, GRAPHITE), (1.11, METAL, CHROME), (99, METAL, HULL)], (METAL, shade(HULL, 0.8))),
    "torpedo": ((PLATE, STEELS), [(1.05, METAL, (66, 84, 82)), (1.11, METAL, CHROME), (99, METAL, (172, 178, 170))], (METAL, (150, 156, 150))),
    "missile": ((PLATE, (132, 138, 146)), [(1.05, METAL, GRAPHITE), (1.11, METAL, CHROME), (99, METAL, (74, 80, 90))], (METAL, (62, 68, 78))),
    "crew": ((RUBBER, (112, 128, 124)), [(1.1, METAL, (92, 118, 116)), (1.16, METAL, CHROME), (99, METAL, (206, 204, 190))], (METAL, (214, 212, 202))),
    "wood": ((RUBBER, (120, 66, 56)), [(0.14, WOOD, (96, 56, 40)), (1.02, WOOD, (150, 92, 62)), (1.09, WOOD, (110, 64, 44)), (99, METAL, (206, 196, 170))], (METAL, (216, 208, 188))),
    "tiles": ((TILES, (206, 214, 214)), [(2.05, TILES, (222, 230, 230)), (2.12, METAL, CHROME), (99, METAL, (210, 216, 214))], (METAL, (206, 212, 210))),
    "pool": ((TILES, (214, 222, 220)), [(2.05, TILES, (132, 186, 194)), (2.15, TILES, (40, 84, 120)), (99, METAL, (206, 216, 216))], (METAL, (200, 212, 214))),
    "control": ((RUBBER, (84, 90, 98)), [(1.05, METAL, (48, 52, 58)), (1.12, METAL, CHROME), (99, METAL, (76, 82, 92))], (METAL, (60, 66, 74))),
    "reactor": ((PLATE, (168, 172, 170)), [(1.05, METAL, (150, 118, 40)), (1.13, METAL, BLACK), (99, METAL, (186, 190, 180))], (METAL, (150, 156, 150))),
    "engine": ((PLATE, (150, 154, 156)), [(1.05, METAL, (64, 92, 84)), (1.11, METAL, CHROME), (99, METAL, (168, 178, 168))], (METAL, (146, 154, 148))),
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
                            mesh.sheet((p[0], plane, q[2]), (1, 0, 0), (0, 0, -1), q[0] - p[0], q[2] - p[2], material, tint, 2.4)
                        else:
                            mesh.sheet((p[0], plane, p[2]), (1, 0, 0), (0, 0, 1), q[0] - p[0], q[2] - p[2], material, tint, 2.4)
                        continue
                    face = Face(p, q, name)
                    level = p[1]
                    for top, material, tint in bands:
                        end = min(q[1], base + top)
                        if end > level + 0.002:
                            face.flat(face.start, level, face.end, end, 0, material, tint, 2.4)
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
                p[axis], p[1], p[along] = plane, low[1] + y, middle + a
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


def cove(x0, x1, wall, y0, y1, reach, tint, ribs=2.4):
    """Round transition from the wall to the ceiling, along x, with frames of the hull below it. wall: its z, the room lies towards 0."""
    side = -1 if wall > 0 else 1
    turn = np.linspace(0, math.pi / 2, 11)
    across, up = wall + side * (reach - reach * np.cos(turn)), y0 + (y1 - y0) * np.sin(turn)
    normal = np.stack([np.zeros(11), -np.sin(turn) / (y1 - y0), side * np.cos(turn) / reach], 1)
    normal /= np.linalg.norm(normal, axis=1, keepdims=True)
    columns = np.linspace(x0, x1, max(2, round((x1 - x0) / 1.2) + 1))
    points = [(x, y, z) for x in columns for y, z in zip(up, across)]
    mesh.add(METAL, points, np.tile(normal, (len(columns), 1)), quads(np.arange(len(points)).reshape(len(columns), 11)), tint)
    for x in np.arange(x0 + ribs / 2, x1, ribs) if ribs else ():
        inner = np.stack([np.zeros(11), up, across], 1) + normal * 0.09
        rows = []
        for d, lift in ((-0.05, 0.0), (-0.05, 1.0), (0.05, 1.0), (0.05, 0.0)):
            rows.append(np.stack([np.full(11, x + d), up + normal[:, 1] * 0.09 * lift, across + normal[:, 2] * 0.09 * lift], 1))
        for a, b, m in ((0, 1, (-1, 0, 0)), (1, 2, None), (2, 3, (1, 0, 0))):
            pts = np.concatenate([rows[a], rows[b]])
            mesh.add(METAL, pts, np.tile(normal, (2, 1)) if m is None else np.tile(m, (22, 1)), quads(np.arange(22).reshape(2, 11)), shade(tint, 1.25))


def rib(face, along, y0, y1, tint):
    face.box(along - 0.05, y0, along + 0.05, y1, 0, 0.09, METAL, tint, 0.006, 1.2)


def end_cap(x, side, z0, z1, y0, y1, reach, tint):
    """Fills the gap that a round ceiling leaves at a flat end wall: nothing to do, the walls reach up to the ceiling."""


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
        drum(c, face.normal, [(0, 0.15), (0.04, 0.15), (0.05, 0.12)], GRAPHITE, 28)
        mesh.lathe(c + face.normal * 0.04, face.normal, [(0, 0.105), (0.04, 0.095), (0.07, 0.06), (0.08, 0.01)], material, WHITE, 24)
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
        mesh.tube([p, q], r, METAL, tint, 14, flanges=3.6 if r > 0.05 else 0)
        place += r + 0.025
    for d in np.arange(0.6, np.linalg.norm(b - a), 1.8):
        p = a + way * d
        size = np.abs(way) * 0.025 + np.abs(spread) * 0
        low = np.minimum(p - size, p - size + spread * place) - (0, 0.02 + up, 0)
        high = np.maximum(p + size, p + size + spread * place)
        mesh.box(low, high - (0, up * 0, 0), METAL, GRAPHITE, 0.004)
