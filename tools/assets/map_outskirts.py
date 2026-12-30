"""What closes a map without a wall: fences, concrete barriers, gates and rubble, and the world that goes on behind them.

Everything stands just outside of the area, behind the invisible border, so nothing here needs a collision. Props are built
around the origin along x and then put into place with placed(). The last part has traces of damage for the area itself.
"""
import math
from contextlib import contextmanager

import numpy as np

import decals
import map_kit as kit
import scenery
from geometry import linear, quads, unit
from map_finish import fractal
from stones import lump
from plants import bush, tuft
from map_kit import ASPHALT, BRICK, CONCRETE, DARK, GALVANIZED, METAL, WOOD, Face, around, mesh, shade

WIRE, CLOTH, GRAVEL = "wire", "cloth", "base:sand"
RUST, CHALK, SOOT = (128, 78, 52), (214, 208, 196), (30, 27, 25)
rng = np.random.default_rng(63)


# ---------- Places ----------

@contextmanager
def placed(x, z, yaw=0.0, y=0.0, lean=0.0, roll=0.0):
    """Moves everything that is built inside of the block. yaw turns like in the game, lean tips over to +z, roll along x."""
    start, things = len(mesh.pieces), len(scenery.THINGS)
    yield
    a, b, c = math.radians(yaw), math.radians(lean), math.radians(roll)
    turn = np.array(((math.cos(a), 0, math.sin(a)), (0, 1, 0), (-math.sin(a), 0, math.cos(a))))
    tip = np.array(((1, 0, 0), (0, math.cos(b), -math.sin(b)), (0, math.sin(b), math.cos(b))))
    over = np.array(((math.cos(c), -math.sin(c), 0), (math.sin(c), math.cos(c), 0), (0, 0, 1)))
    whole = turn @ tip @ over
    scenery.move(things, whole, (x, y, z))
    for piece in mesh.pieces[start:]:
        piece["positions"] = piece["positions"] @ whole.T + (x, y, z)
        piece["normals"] = piece["normals"] @ whole.T


class Edge:
    """One side of the area. Places are given as (world coordinate along the side, height, distance outside of the border)."""

    def __init__(self, side, size):
        self.axis, self.sign = {"x": 0, "z": 2}[side[1]], 1 if side[0] == "+" else -1
        self.plane = size[self.axis // 2] * self.sign
        # Props are built along x with +z towards the players.
        self.yaw = {"-z": 0, "+z": 180, "-x": 90, "+x": -90}[side]

    def point(self, along, y=0.0, out=0.0):
        result = np.zeros(3)
        result[self.axis], result[1], result[2 - self.axis] = self.plane + out * self.sign, y, along
        return result

    def prop(self, along, out, turn=0.0, **more):
        x, _, z = self.point(along, 0, out)
        return placed(x, z, self.yaw + turn, **more)

    def row(self, start, end, length):
        """Middles of parts that fill a stretch, and how long each of them is."""
        count = max(1, round(abs(end - start) / length))
        return [(start + (end - start) * (i + 0.5) / count, abs(end - start) / count) for i in range(count)]


# ---------- Small helpers ----------

def strips(lines, width, tint, material=WIRE):
    """Thin flat wires, seen from both sides: (from, to) with the flat side to z, or (from, to, direction of the width)."""
    positions, normals, faces = [], [], []
    for a, b, *across in lines:
        a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
        side = unit(across[0]) if across else unit(np.cross(b - a, (0, 0, 1)))
        normal, start = unit(np.cross(side, b - a)), len(positions)
        positions += [a - side * width / 2, a + side * width / 2, b + side * width / 2, b - side * width / 2]
        normals += [normal] * 4
        faces += [[start, start + 1, start + 2], [start, start + 2, start + 3]]
    if positions:
        mesh.add(material, positions, normals, faces, tint)


def stick(name, place, normal, width, height, tint=(255, 255, 255), alpha=1.0, sheet="decals", up=(0, 1, 0), flip=False):
    """Picture on a surface of any direction."""
    normal = unit(normal)
    right = unit(np.cross(up, normal))
    up = np.cross(normal, right)
    u0, v0, u1, v1 = decals.window(kit.SHEETS[sheet], name)
    mesh.sheet(np.asarray(place) - right * width / 2 - up * height / 2, right, up, width, height, sheet, tint, uv=(u1, v0, u0, v1) if flip else (u0, v0, u1, v1), alpha=alpha)


def rebar(place, count=3, length=0.5, way=(0, 1, 0), spread=0.15, bend=0.35):
    """Bent rusty bars that stick out of broken concrete."""
    for _ in range(count):
        a = np.asarray(place) + rng.uniform(-1, 1, 3) * spread * (1 - np.abs(unit(way)))
        b = a + unit(np.asarray(way) + rng.normal(0, 0.12, 3)) * length * rng.uniform(0.5, 1)
        c = b + unit(np.asarray(way) + rng.normal(0, bend, 3)) * length * rng.uniform(0.2, 0.6)
        mesh.tube([a, b, c], 0.009, METAL, shade(RUST, rng.uniform(0.7, 1.05)), 4, 0.05)


def chunk(place, size, material=CONCRETE, tint=CHALK):
    """Broken stone or brick. The place is its middle."""
    lump(place, np.asarray(size, dtype=float) * rng.uniform(0.78, 1.0, 3), material, tint, rng, 5.5 if material == BRICK else 3.2, tip=0.35)


def heap(x, z, wide, deep, height, tint=(172, 164, 152), stones=14, size=0.4, bricks=0.35, bars=2, y=0.0, yaw=0.0):
    """Rubble: a mound of dust with broken concrete, bricks and bars on it."""
    turns, rows = (15, 5) if wide < 6 else (25, 8)
    t, r = np.meshgrid(np.linspace(0, 2 * math.pi, turns), np.linspace(1, 0, rows), indexing="ij")
    seed = rng.uniform(0, 6.28)
    rim = 1 + 0.16 * np.sin(2 * t + seed) + 0.1 * np.sin(5 * t + 2 * seed)

    def up(px, pz):
        far = np.hypot(px / wide, pz / deep) * 2
        return height * np.clip(1 - far ** 1.5, 0, 1) * (1 + 0.22 * np.sin(px * 3.1 / wide * 2 + seed) * np.cos(pz * 2.7 / deep * 2 - seed))

    px, pz = np.cos(t) * r * rim * wide / 2, np.sin(t) * r * rim * deep / 2
    rough = 1 + (rng.uniform(-0.16, 0.16, t.shape) if height > 0.4 else 0)
    points = np.stack([px, up(px, pz) * rough - 0.02 * (r > 0.99), pz], -1)
    # The seam and the tip have to meet.
    points[-1], points[:, -1, 1] = points[0], up(0.0, 0.0)
    normal = np.cross(np.gradient(points, axis=0), np.gradient(points, axis=1) + 1e-6)
    normal[:, -1] = (0, 1, 0)
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    normal *= np.where(normal[..., 1:2] < 0, -1, 1)
    with placed(x, z, yaw, y):
        mesh.add(CONCRETE, points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(t.size).reshape(t.shape)), tint)
        for _ in range(stones):
            turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(0, 1.08) ** 0.7
            a, b = math.cos(turn) * far * wide / 2, math.sin(turn) * far * deep / 2
            if rng.random() < bricks:
                part, kind, color = np.array((0.24, 0.075, 0.115)), BRICK, (255, 238, 226)
            else:
                part, kind, color = size * rng.uniform(0.4, 1.1, 3) * (1, 0.6, 0.85), CONCRETE, CHALK
            low = min(part[1] * 0.35, max(height - part[1] * 0.5, part[1] * 0.35)) if height < 0.2 else part[1] * 0.25
            chunk((a, float(up(a, b)) + low if height >= 0.2 else min(float(up(a, b)) + low, 0.142 - part[1] * 0.66), b), part, kind, color)
        for _ in range(bars):
            a, b = rng.uniform(-0.3, 0.3) * wide, rng.uniform(-0.3, 0.3) * deep
            rebar((a, float(up(a, b)) - 0.05, b), 1, 0.7, (rng.uniform(-0.8, 0.8), 1, rng.uniform(-0.8, 0.8)))


# ---------- What stands at the border ----------

def leitwand(length=2.0, height=0.85, tint=(236, 232, 224), hurt=0.35, stripe=True):
    """Concrete barrier of a road works. Its front is at z = 0, the rest lies behind it."""
    half = length / 2 - 0.012
    tint = shade(tint, rng.uniform(0.84, 1.0))
    outline = [(-0.58, 0.0), (-0.02, 0.0), (-0.02, 0.09), (-0.16, 0.3), (-0.44, 0.3), (-0.58, 0.09)]
    mesh.extrude(outline, -half, half, 0, CONCRETE, tint)
    mesh.extrude([(-0.44, 0.29), (-0.16, 0.29), (-0.21, height), (-0.39, height)], -half, half, 0, CONCRETE, tint)
    for x in (-half * 0.55, half * 0.55):
        mesh.box((x - 0.09, 0, -0.6), (x + 0.09, 0.07, 0.0), METAL, (20, 20, 20), 0, None, ("-y",))
    slope = unit((0, 0.05, height - 0.29))
    if stripe:
        stick("hazard", (0, height - 0.16, -0.193), slope, length * 0.86, 0.2, sheet="markings", alpha=0.92)
    for _ in range(int(rng.integers(1, 3))):
        stick(str(rng.choice(["streak_1", "streak_2"])), (rng.uniform(-0.7, 0.7) * half, height * 0.62, -0.178), slope, 0.35, height * 0.7, (210, 200, 186), 0.6, "wear")
    if rng.random() < hurt:
        stick("loss_3", (rng.uniform(-0.5, 0.5) * half, height * 0.66, -0.176), slope, 0.62, 0.55, (200, 194, 184), 1, "wear")
        x = rng.choice((-1, 1)) * (half - 0.1)
        rebar((x, height - 0.03, -0.3), 2, 0.22, (0, 1, 0), 0.05)
    stick("dirt", (0, 0.045, -0.014), (0, 0, 1), length, 0.2, alpha=0.9)


def site_fence(length=3.45, height=2.0, tint=GALVANIZED, tarp=None, hole=False):
    """Mobile fence of a building site on two concrete feet. Its middle is at z = 0."""
    half = length / 2 - 0.03
    for x in (-half, half):
        mesh.rod((x, 0.04, 0), (x, height, 0), 0.021, METAL, tint, 6, False)
        mesh.box((x - 0.12, 0, -0.36), (x + 0.12, 0.13, 0.36), CONCRETE, shade((206, 200, 190), rng.uniform(0.8, 1)), 0.02, None, ("-y",))
    for y in (0.17, height - 0.03):
        mesh.rod((-half, y, 0), (half, y, 0), 0.017, METAL, tint, 6, False)
    lines, gone = [], (rng.uniform(-0.5, 0.3) * half, rng.uniform(0.3, 0.7)) if hole else None
    for x in np.linspace(-half, half, max(2, round(length / 0.115)))[1:-1]:
        if gone and abs(x - gone[0]) < gone[1]:
            # Cut open and bent aside
            lines.append(((x, 1.2 + rng.uniform(0, 0.25), 0), (x, height, 0)))
            low = rng.uniform(0.2, 0.5)
            lines.append(((x, 0.17, 0), (x + rng.uniform(-0.1, 0.1), low, -rng.uniform(0.02, 0.2))))
        else:
            lines.append(((x, 0.17, 0), (x, height - 0.03, 0)))
    for y in np.linspace(0.17, height, 9)[1:-1]:
        if gone and y < 1.2:
            lines += [((-half, y, 0), (gone[0] - gone[1], y, 0)), ((gone[0] + gone[1], y, 0), (half, y, 0))]
        else:
            lines.append(((-half, y, 0), (half, y, 0)))
    strips(lines, 0.0075, shade(tint, 0.92))
    if tarp:
        a, b = -half + 0.04, half - 0.04
        torn = rng.uniform(0.35, 1.0, 9) ** 0.5 if rng.random() < 0.6 else np.ones(9)
        # It hangs in folds from its ties, and is dirty where rain splashes up.
        columns, rows, shift = 34, 9, rng.uniform(0, 6)
        u = np.linspace(a, b, columns)
        reaches = np.interp(np.linspace(0, 8, columns), np.arange(9), torn)
        top, low = height - 0.08, 0.25

        def out_(x, t):
            return 0.03 + 0.05 * t * math.sin(x * 4 + shift + t) + 0.022 * (0.3 + t) * math.sin(x * 13 + 1.5 * t + shift) + 0.012 * math.sin(x * 29 - 4 * t)

        def level(x, t, reach):
            tie = abs(math.sin((x - a) * math.pi / (b - a) * 6))
            return top - 0.05 * tie * (1 - t) - (top - low) * reach * t

        points, normals = [], []
        for x, reach in zip(u, reaches):
            for k in range(rows):
                t = k / (rows - 1)
                points.append((x, level(x, t, reach), out_(x, t)))
                normals.append(unit((-(out_(x + 0.01, t) - out_(x - 0.01, t)) / 0.02, 0.05, 1)))
        tone = shade(tarp, rng.uniform(0.85, 1))
        start = len(mesh.pieces)
        mesh.add(CLOTH, points, normals, quads(np.arange(columns * rows).reshape(columns, rows)), tone)
        heights = np.array([(p[1] - low) / (top - low) for p in points])
        dirt = np.clip(1.15 - heights * 2.2, 0, 1) * 0.55 + 0.12 * np.sin(np.array([p[0] for p in points]) * 7 + shift) ** 2
        mesh.pieces[start]["tint"] = mesh.pieces[start]["tint"] * (1 - dirt[:, None] * np.array((0.55, 0.65, 0.78)))
        for i in range(7):
            x = a + (b - a) * i / 6
            mesh.rod((x, top - 0.03, 0.045), (x, height, 0.0), 0.007, METAL, (208, 204, 196), 4, False)


def crowd_barrier(length=2.3, tint=GALVANIZED):
    """Steel barrier like at a street party, 1.1 m high."""
    half = length / 2 - 0.03
    mesh.tube([(-half, 0.02, 0), (-half, 1.08, 0), (half, 1.08, 0), (half, 0.02, 0)], 0.02, METAL, tint, 6, 0.1)
    mesh.rod((-half, 0.24, 0), (half, 0.24, 0), 0.014, METAL, tint, 5, False)
    for x in np.linspace(-half, half, round(length / 0.13))[1:-1]:
        mesh.rod((x, 0.24, 0), (x, 1.07, 0), 0.0075, METAL, tint, 4, False)
    for x in (-half + 0.18, half - 0.18):
        mesh.beam((x, 0.02, -0.3), (x, 0.02, 0.3), 0.05, 0.02, METAL, tint)
        mesh.rod((x, 0.02, 0), (x, 0.24, 0), 0.014, METAL, tint, 5, False)


def plant_fence(length, height=2.2, tint=(150, 160, 152), curb=0.35, arms=True, sag=0.0):
    """Fixed fence of a plant: posts, crossed wires, a concrete curb and barbed wire on bent arms. The middle is at z = 0."""
    half = length / 2
    if curb:
        mesh.box((-half, 0, -0.1), (half, curb, 0.1), CONCRETE, shade((216, 210, 200), rng.uniform(0.86, 1)), 0.015, None, ("-y",))
        stick("dirt", (0, curb * 0.6, 0.104), (0, 0, 1), length, curb, alpha=0.8)
    mesh.rod((-half, 0, 0), (-half, height, 0), 0.03, METAL, tint, 6, False)
    if arms:
        mesh.beam((-half, height - 0.02, 0), (-half, height + 0.38, 0.32), 0.035, 0.035, METAL, tint)
    mesh.rod((-half, height - 0.04, 0), (half, height - 0.04, 0), 0.016, METAL, tint, 5, False)
    lines, low, high, step = [], curb + 0.02, height - 0.04, 0.21
    tall = high - low
    for x in np.arange(-half - tall, half, step):
        for up in (1, -1):
            a, b = max(x, -half), min(x + tall, half)
            if b - a < 0.05:
                continue
            p, q = (a - x, b - x) if up > 0 else (tall - (a - x), tall - (b - x))
            lines.append(((a, low + p, 0), (b, low + q, 0)))
    strips(lines, 0.006, shade(tint, 0.95))
    if arms:
        wires = []
        for k in range(3):
            y, z = height + 0.1 + 0.12 * k, 0.09 + 0.1 * k
            drop = 0.03 + sag * rng.uniform(0.4, 1)
            wires += [((-half, y, z), (0, y - drop, z)), ((0, y - drop, z), (half, y, z))]
            for x in np.arange(-half + 0.1, half, 0.2):
                at = y - drop * (1 - abs(x) / half)
                wires.append(((x - 0.015, at - 0.03, z), (x + 0.015, at + 0.03, z)))
        strips(wires, 0.008, (126, 122, 116))


def razor_wire(length, radius=0.24, y=0.0, z=0.0, pitch=0.27):
    """Coil of flat wire with small blades."""
    steps = max(8, round(length / pitch * 7))
    t = np.linspace(0, 1, steps + 1)
    turn = t * length / pitch * 2 * math.pi
    size = radius * (1 + 0.08 * np.sin(turn * 0.37))
    points = np.stack([-length / 2 + t * length + 0.03 * np.sin(turn * 1.7), y + radius + size * np.sin(turn), z + size * np.cos(turn)], 1)
    middle = np.stack([points[:, 0], np.full(steps + 1, y + radius), np.full(steps + 1, z)], 1)
    out = points - middle
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    width = np.array((0.011, 0, 0))
    ring = np.stack([points - width, points + width], 1).reshape(-1, 3)
    mesh.add(WIRE, ring, np.repeat(out, 2, axis=0), quads(np.arange(len(ring)).reshape(-1, 2)), (168, 168, 164))
    strips([(p, p + o * 0.035, (1, 0, 0)) for p, o in zip(points[::2], out[::2])], 0.022, (188, 188, 184))


def hedgehog(size=1.25, tint=(116, 84, 66)):
    """Three crossed steel beams that stop vehicles."""
    middle = np.array((0, size * 0.5, 0))
    for way in ((1, 0.9, 0.25), (-0.75, 0.9, 0.7), (0.1, 0.9, -1.05)):
        way = unit(way) * size * 0.78
        side = unit(np.cross(way, (0, 1, 0))) * 0.055
        for shift in (side, -side):
            mesh.beam(middle - way + shift, middle + way + shift, 0.02, 0.13, METAL, shade(tint, rng.uniform(0.85, 1.05)))
        mesh.beam(middle - way, middle + way, 0.1, 0.02, METAL, tint)
    mesh.box(middle - 0.13, middle + 0.13, METAL, shade(tint, 0.8), 0.01)


def boom(length=5.0, open_=0.0):
    """Barrier of a gate: a box with a motor and a striped bar towards +x."""
    mesh.box((-0.2, 0, -0.2), (0.2, 1.05, 0.2), METAL, (214, 158, 40), 0.03)
    mesh.box((-0.22, 1.03, -0.22), (0.22, 1.1, 0.22), METAL, DARK, 0.02)
    a = np.array((0.0, 0.92, 0.27))
    way = np.array((math.cos(math.radians(open_)), math.sin(math.radians(open_)), 0))
    parts = round(length / 0.5)
    for i in range(parts):
        mesh.beam(a + way * length * i / parts, a + way * length * (i + 1) / parts, 0.05, 0.11, METAL, (186, 52, 40) if i % 2 else (232, 230, 224))
    mesh.beam(a - way * 0.7, a, 0.08, 0.16, METAL, DARK)
    if open_ < 5:
        mesh.rod((length - 0.1, 0, 0.27), (length - 0.1, 0.88, 0.27), 0.03, METAL, GALVANIZED, 6)


def booth(wide=2.4, deep=2.0, height=2.6, tint=(204, 206, 200)):
    """Small house of a guard with windows on all sides. Its front is towards +z."""
    low, high = np.array((-wide / 2, 0.0, -deep / 2)), np.array((wide / 2, height, deep / 2))
    mesh.box(low, (high[0], 1.0, high[2]), kit.CLADDING, tint, 0.02, None, ("-y",))
    mesh.box((low[0] + 0.08, 0.95, low[2] + 0.08), (high[0] - 0.08, height - 0.1, high[2] - 0.08), "window", (58, 66, 70), 0)
    for x in (low[0], high[0] - 0.09):
        for z in (low[2], high[2] - 0.09):
            mesh.box((x, 0.9, z), (x + 0.09, height, z + 0.09), METAL, tint, 0.01)
    mesh.box(low + (-0.2, height - 0.14, -0.2), high + (0.2, 0.08, 0.35), METAL, DARK, 0.03)
    for face in around(low, high)[1:4:2]:
        face.box(face.start, 0.96, face.end, 1.04, -0.05, 0.03, METAL, DARK, 0.01)
    front = Face(low, high, "+z")
    front.box(-0.05, 1.0, 0.05, height - 0.1, -0.1, 0.0, METAL, tint, 0)
    front.decal("no_entry", -0.65, 0.55, 0.5, 0.5)
    front.decal("rust_1", 0.6, 0.6, 0.6, 0.75, alpha=0.7)


def lamp_post(height=7.0, reach=1.4, tint=GALVANIZED, broken=False):
    mesh.lathe((0, 0, 0), (0, 1, 0), [(0, 0.13), (0.7, 0.13), (0.75, 0.075), (height, 0.05)], METAL, tint, 8, False)
    if broken:
        mesh.tube([(0, height, 0), (0.25, height + 0.1, 0), (0.7, height - 0.8, 0.1)], 0.035, METAL, tint, 6)
        return
    mesh.tube([(0, height - 0.05, 0), (0, height + 0.35, 0), (reach, height + 0.5, 0)], 0.035, METAL, tint, 6, 0.4)
    mesh.box((reach - 0.1, height + 0.42, -0.12), (reach + 0.5, height + 0.54, 0.12), METAL, DARK, 0.03)


def pole_line(points, height=7.5, sag=0.7, wires=(-0.55, 0.0, 0.55)):
    """Wooden poles with wires from one to the next: [(x, z), ...]."""
    tops = []
    for i, (x, z) in enumerate(points):
        near = points[i + 1] if i + 1 < len(points) else points[i - 1]
        way = unit((near[0] - x, 0, near[1] - z))
        side = np.array((way[2], 0, -way[0]))
        side = side if not tops or side @ tops[0][1] > 0 else -side
        mesh.lathe((x, 0, z), (rng.uniform(-0.02, 0.02), 1, rng.uniform(-0.02, 0.02)), [(0, 0.15), (height, 0.1)], WOOD, (122, 100, 82), 8)
        top = np.array((x, height - 0.35, z))
        mesh.beam(top - side * 0.75, top + side * 0.75, 0.1, 0.1, WOOD, (112, 92, 76))
        for w in wires:
            mesh.lathe(top + side * w + (0, 0.05, 0), (0, 1, 0), [(0, 0.03), (0.06, 0.05), (0.14, 0.03)], METAL, (212, 206, 194), 6)
        tops.append((top, side))
    for (a, s), (b, t) in zip(tops, tops[1:]):
        for w in wires:
            p, q = a + s * w + (0, 0.18, 0), b + t * w + (0, 0.18, 0)
            mesh.tube([p + (q - p) * k - np.array((0, 4 * sag * k * (1 - k), 0)) for k in np.linspace(0, 1, 8)], 0.014, METAL, (34, 34, 36), 3, 0.3)


def stepped_wall(lines, columns, thick, material, tint):
    """Wall in one piece from columns side by side, each with its spans of height. Its front is at z = 0.

    Single boxes side by side would hide each other's corners by a hair, and every column would get another light.
    """
    levels = np.arange(0, max(b for spans in columns for _, b in spans) + 1, 0.75)
    ends = [sorted({y for spans in columns[max(0, i - 1):i + 1] for span in spans for y in span}) for i in range(len(lines))]
    heights = [sorted({*line, *(y for y in levels if min(abs(y - e) for e in line) > 0.2)}) for line in ends]
    for z, side in ((0.0, 1), (-thick, -1)):
        number, faces = {}, []
        for i, spans in enumerate(columns):
            for a, b in spans:
                left, right = ([number.setdefault((k, y), len(number)) for y in heights[k] if a <= y <= b] for k in (i, i + 1))
                high = [[y for y in heights[k] if a <= y <= b] for k in (i, i + 1)]
                p = q = 0
                while p + 1 < len(left) or q + 1 < len(right):
                    if q + 1 == len(right) or (p + 1 < len(left) and high[0][p + 1] <= high[1][q + 1]):
                        faces.append((left[p], right[q], left[p + 1]))
                        p += 1
                    else:
                        faces.append((left[p], right[q], right[q + 1]))
                        q += 1
        mesh.add(material, [(lines[k], y, z) for k, y in number], [(0, 0, side)] * len(number), faces, tint)
    for i, spans in enumerate(columns):
        for a, b in spans:
            for y, up in ((a, -1), (b, 1)):
                if y > 0:
                    mesh.add(material, [(lines[i], y, 0), (lines[i + 1], y, 0), (lines[i + 1], y, -thick), (lines[i], y, -thick)], [(0, up, 0)] * 4, [(0, 1, 2), (0, 2, 3)], tint)
    # Upright sides, only where the neighbour has no wall
    for i in range(len(lines)):
        for own, other, side in ((i - 1, i, 1), (i, i - 1, -1)):
            for a, b in columns[own] if 0 <= own < len(columns) else ():
                parts = [(a, b)]
                for low, high in columns[other] if 0 <= other < len(columns) else ():
                    parts = [(p, q) for c, d in parts for p, q in ((c, min(d, low)), (max(c, high), d)) if q - p > 1e-6]
                for p, q in parts:
                    mesh.add(material, [(lines[i], p, 0), (lines[i], q, 0), (lines[i], q, -thick), (lines[i], p, -thick)], [(side, 0, 0)] * 4, [(0, 1, 2), (0, 2, 3)], tint)


def ruined_wall(length, height, material=BRICK, tint=(255, 246, 240), thick=0.36, seed=0.0, low=0.4, window=False):
    """Rest of a wall with a ragged top. Its front is at z = 0. Lower towards +x."""
    course, wide = 0.25, 0.38
    count = max(2, round(length / wide))
    columns, tints = [], []
    for i in range(count):
        x0 = -length / 2 + length * i / count
        share = (i + 0.5) / count
        top = height - (height - low) * max(0, share - 0.35) / 0.65 * (0.75 + 0.25 * math.sin(share * 9 + seed)) + 0.22 * math.sin(share * 31 + seed) + rng.uniform(-0.2, 0.2)
        top = max(course, round(top / course) * course)
        spans = [(0, top)]
        if window and 0.12 < share % 0.42 < 0.3 and top > 2.6:
            spans = [(0, 1.0), (2.2, top)]
        columns.append(spans)
        for a, b in spans:
            tints.append(rng.uniform(0.97, 1))
            if rng.random() < 0.5:
                chunk((x0 + 0.12, b + 0.03, -thick / 2), (0.24, 0.09, 0.14), material, tint)
    stepped_wall(np.linspace(-length / 2, length / 2, count + 1), columns, thick, material, shade(tint, np.mean(tints)))
    # Rests of plaster
    for _ in range(round(length / 2.2)):
        x = rng.uniform(-0.45, 0.3) * length
        stick(str(rng.choice(["leak_1", "leak_2", "rust_2"])), (x, height * 0.3, 0.006), (0, 0, 1), 0.8, height * 0.5, alpha=0.6)
    stick("dirt", (0, 0.3, 0.007), (0, 0, 1), length, 0.6, alpha=0.9)


def barrier_row(edge, start, end, fence=True, tarps=0.35, skip=(), tints=((78, 104, 84), (92, 100, 108))):
    """Concrete barriers, on request with fences of a building site behind them."""
    for along, length in edge.row(start, end, 2.0):
        with edge.prop(along, 0.0, rng.uniform(-1.5, 1.5)):
            leitwand(length)
    if not fence:
        return
    for i, (along, length) in enumerate(edge.row(start, end, 3.45)):
        if i in skip:
            continue
        with edge.prop(along, 0.95, rng.uniform(-2, 2), lean=rng.uniform(-3, 2)):
            tarp = tints[int(rng.integers(0, len(tints)))] if rng.random() < tarps else None
            site_fence(length, tarp=tarp, hole=tarp is None and rng.random() < 0.3)


# ---------- What stands behind it ----------

def ribbed(a, b, y0, y1, normal, material, tint, pitch=0.36, depth=0.04):
    """Upright sheet of corrugated steel between two corners of a plan."""
    a, b, normal = np.asarray(a, dtype=float), np.asarray(b, dtype=float), np.asarray(normal, dtype=float)
    length = np.linalg.norm(b - a)
    way, count = (b - a) / length, max(1, round(length / pitch))
    outline = [(0.0, 0.0)]
    for i in range(count):
        s = i * length / count
        p = length / count
        outline += [(s + p * 0.2, 0.0), (s + p * 0.35, -depth), (s + p * 0.8, -depth), (s + p * 0.95, 0.0)]
    outline.append((length, 0.0))
    positions, normals, faces = [], [], []
    for (s0, d0), (s1, d1) in zip(outline, outline[1:]):
        p, q = a + way * s0 + normal * d0, a + way * s1 + normal * d1
        slope = unit(normal * (s1 - s0) - way * (d1 - d0))
        start = len(positions)
        positions += [p + (0, y0, 0), q + (0, y0, 0), q + (0, y1, 0), p + (0, y1, 0)]
        normals += [slope] * 4
        faces += [[start, start + 1, start + 2], [start, start + 2, start + 3]]
    mesh.add(material, positions, normals, faces, tint)


def container(tint, y=0.0, length=6.06, number=None):
    """Freight container, simple enough for a whole yard of them. Its doors are at +x."""
    half, wide, height = length / 2, 1.22, 2.59
    dark = shade(tint, 0.86)
    for z, n in ((-wide + 0.03, (0, 0, -1)), (wide - 0.03, (0, 0, 1))):
        ribbed((-half + 0.1, y, z), (half - 0.1, y, z), 0.12, height - 0.1, n, METAL, tint)
    ribbed((-half + 0.03, y, -wide + 0.1), (-half + 0.03, y, wide - 0.1), 0.12, height - 0.1, (-1, 0, 0), METAL, tint)
    mesh.box((half - 0.1, y + 0.12, -wide + 0.08), (half - 0.04, y + height - 0.1, wide - 0.08), METAL, tint, 0)
    for z in (-0.75, -0.3, 0.3, 0.75):
        mesh.rod((half - 0.02, y + 0.1, z), (half - 0.02, y + height - 0.1, z), 0.018, METAL, GALVANIZED, 5, False)
    mesh.box((-half + 0.05, y + height - 0.1, -wide + 0.05), (half - 0.05, y + height - 0.03, wide - 0.05), METAL, tint, 0)
    for h in (0.0, height - 0.12):
        for z in (-wide, wide - 0.1):
            mesh.box((-half, y + h, z), (half, y + h + 0.12, z + 0.1), METAL, dark, 0)
        for x in (-half, half - 0.1):
            mesh.box((x, y + h, -wide), (x + 0.1, y + h + 0.12, wide), METAL, dark, 0)
    for x in (-half, half - 0.13):
        for z in (-wide, wide - 0.13):
            mesh.box((x, y, z), (x + 0.13, y + height, z + 0.13), METAL, dark, 0)
    for z, n in ((wide + 0.001, 1), (-wide - 0.001, -1)):
        for _ in range(2):
            stick(str(rng.choice(["rust_1", "rust_2"])), (rng.uniform(-0.8, 0.8) * half, y + height - 0.75, z), (0, 0, n), 0.8, 1.3, alpha=0.7)
        if number:
            stick(number, (half - 0.7, y + height - 0.6, z), (0, 0, n), 0.35, 0.7, (228, 226, 218), 0.9, "markings")


def car(tint=(110, 124, 136), burnt=False, van=False):
    """Parked car along x."""
    scenery.add("wreck" if burnt else "van" if van else "compact", tint=None if burnt else tint)


def lorry(cab=(188, 92, 48)):
    """Lorry with a canvas over its load, along x."""
    scenery.add("lorry", tint=cab)


def track(length, gauge=1.435, ballast=True, sleepers=True):
    """Rails along x on their sleepers."""
    half = length / 2
    if ballast:
        mesh.extrude([(-1.9, 0.0), (1.9, 0.0), (1.35, 0.16), (-1.35, 0.16)], -half, half, 0, GRAVEL, (112, 120, 130))
    if sleepers:
        for x in np.arange(-half + 0.3, half, 0.72):
            mesh.box((x - 0.12, 0.1, -1.25), (x + 0.12, 0.2, 1.25), WOOD, shade((112, 96, 84), rng.uniform(0.75, 1)), 0, None, ("-y",))
    for z in (-gauge / 2, gauge / 2):
        mesh.box((-half, 0.18, z - 0.06), (half, 0.21, z + 0.06), METAL, RUST, 0, None, ("-y",))
        mesh.box((-half, 0.2, z - 0.012), (half, 0.31, z + 0.012), METAL, RUST, 0, None, ("-y",))
        mesh.box((-half, 0.3, z - 0.034), (half, 0.34, z + 0.034), METAL, (162, 156, 150), 0)


def wagon(kind="hopper", tint=(120, 88, 70), y=0.34, length=11.0):
    """Freight wagon along x that stands on a track."""
    half = length / 2
    mesh.box((-half, y + 0.85, -1.25), (half, y + 1.08, 1.25), METAL, DARK, 0.02)
    for x in (-half + 1.7, half - 1.7):
        mesh.box((x - 1.25, y + 0.38, -1.02), (x + 1.25, y + 0.62, 1.02), METAL, (52, 46, 42), 0.02)
        for dx in (-0.85, 0.85):
            for s in (-1, 1):
                mesh.lathe((x + dx, y + 0.45, 0.67 * s), (0, 0, s), [(0, 0.02), (0, 0.5), (0.05, 0.5), (0.05, 0.44), (0.12, 0.02)], METAL, (92, 74, 62), 12, False)
    for x in (-half, half):
        s = 1 if x > 0 else -1
        for z in (-0.85, 0.85):
            mesh.lathe((x, y + 0.95, z), (s, 0, 0), [(0, 0.1), (0.4, 0.1), (0.4, 0.22), (0.46, 0.22), (0.46, 0.02)], METAL, (46, 42, 40), 10, False)
    low, high = y + 1.08, y + (2.95 if kind != "flat" else 1.2)
    if kind == "hopper":
        for z, n in ((-1.35, (0, 0, -1)), (1.35, (0, 0, 1))):
            mesh.box((-half + 0.1, low, z - 0.03), (half - 0.1, high, z + 0.03), METAL, tint, 0, 2.0)
            for x in np.linspace(-half + 0.15, half - 0.15, 9):
                mesh.box((x - 0.05, low - 0.1, z + 0.03 * n[2]), (x + 0.05, high, z + 0.13 * n[2]), METAL, shade(tint, 0.85), 0)
            mesh.box((-half + 0.1, high - 0.1, z - 0.05), (half - 0.1, high + 0.04, z + 0.1), METAL, shade(tint, 0.85), 0)
            for _ in range(3):
                stick(str(rng.choice(["rust_1", "rust_2"])), (rng.uniform(-0.8, 0.8) * half, high - 0.8, z + 0.036 * n[2]), n, 1.0, 1.5, alpha=0.75)
        for x in (-half + 0.1, half - 0.1):
            mesh.box((x - 0.04, low, -1.35), (x + 0.04, high, 1.35), METAL, tint, 0, 1.4)
        heap(0, 0, length - 0.3, 2.8, 0.55, (44, 42, 44), 0, bars=0, y=high - 0.2)
    elif kind == "box":
        mesh.box((-half + 0.1, low, -1.4), (half - 0.1, y + 3.5, 1.4), WOOD, tint, 0, 2.0)
        mesh.extrude([(-1.5, y + 3.48), (1.5, y + 3.48), (0.9, y + 3.95), (-0.9, y + 3.95)], -half, half, 0, METAL, (112, 110, 106))
        for s in (-1, 1):
            for x in np.linspace(-half + 0.15, half - 0.15, 9):
                mesh.box((x - 0.05, low - 0.05, 1.4 * s - 0.02), (x + 0.05, y + 3.5, 1.4 * s + 0.06 * s), METAL, shade(tint, 0.6), 0)
            mesh.box((-1.1, low + 0.02, 1.45 * s - 0.04), (1.1, y + 3.4, 1.45 * s + 0.04), WOOD, shade(tint, 0.88), 0)
            mesh.box((-2.6, y + 3.36, 1.5 * s - 0.03), (2.6, y + 3.46, 1.5 * s + 0.03), METAL, DARK, 0)


def panes(face, along, y, width, height, columns=3, rows=2, broken=0.25, frame=DARK, soot=0.0, out=0.0, curtains=False):
    """Window of a house behind the border, with panes that are missing."""
    face.box(along - width / 2 - 0.12, y - 0.14, along + width / 2 + 0.12, y, out, out + 0.12, CONCRETE, (214, 208, 198), 0)
    face.box(along - width / 2 - 0.08, y + height, along + width / 2 + 0.08, y + height + 0.22, out, out + 0.05, CONCRETE, (214, 208, 198), 0)
    for i in range(columns):
        for k in range(rows):
            a, b = (along - width / 2 + width * j / columns for j in (i, i + 1))
            c, d = (y + height * j / rows for j in (k, k + 1))
            gone = rng.random() < broken
            tone = (15, 15, 16) if gone else shade((58, 66, 72), rng.uniform(0.5, 1.2))
            face.flat(a, c, b, d, out + 0.012, "far" if gone else "window", tone)
            if not gone and curtains and rng.random() < 0.22:
                face.flat(a, d - (d - c) * rng.uniform(0.35, 1.0), b, d, out + 0.016, CLOTH, shade((180, 170, 150), rng.uniform(0.4, 0.7)))
    # Shadow of the lintel
    face.flat(along - width / 2, y + height - 0.12, along + width / 2, y + height, out + 0.02, "far", (18, 18, 19))
    for i in range(columns + 1):
        a = along - width / 2 + width * i / columns
        face.box(a - 0.035, y, a + 0.035, y + height, out, out + 0.045, METAL, frame, 0)
    for k in range(1, rows):
        face.box(along - width / 2, y + height * k / rows - 0.03, along + width / 2, y + height * k / rows + 0.03, out, out + 0.045, METAL, frame, 0)
    if rng.random() < soot:
        face.decal("blotch", along, y + height + 0.9, width * 1.35, 2.6, SOOT, 1, out + 0.055, False, "wear")
        face.decal("streak_1", along + width * 0.2, y + height + 0.9, width, 2.2, SOOT, 0.7, out + 0.057, False, "wear")


def saw_tooth(x0, x1, z0, z1, y, high, material, tint):
    """One tooth of a saw roof: walls like the hall at its ends, sheet metal with seams, and windows on the upright side."""
    mesh.extrude([(x0, y), (x1, y), (x1, y + high)], z0, z1, 2, material, tint)
    a, b = np.array((x0, y, 0.0)), np.array((x1, y + high, 0.0))
    way = unit(b - a)
    up = np.array((-way[1], way[0], 0))
    middle = (z0 + z1) / 2
    lie = lambda t, z, out=0.0: a + (b - a) * t + up * out + (0, 0, z)  # noqa: E731
    mesh.beam(lie(0, middle, 0.05), lie(1.015, middle, 0.05), z1 - z0 - 0.3, 0.1, METAL, (132, 126, 118))
    for z in np.arange(z0 + 0.9, z1 - 0.5, 1.5):
        mesh.beam(lie(0, z, 0.13), lie(1.01, z, 0.13), 0.05, 0.07, METAL, (112, 107, 100))
    for z in (z0 + 0.02, z1 - 0.02):
        # Coping of stone along the slope, and a round vent below it
        mesh.beam(lie(-0.01, z, 0.07), lie(1.02, z, 0.07), 0.42, 0.16, CONCRETE, (198, 190, 178))
        s = -1 if z < middle else 1
        place = np.array((x0 + (x1 - x0) * 0.74, y + high * 0.30, z - 0.02 * s + 0.05 * s))
        mesh.lathe(place - (0, 0, 0.05 * s), (0, 0, s), [(0, 0.62), (0.09, 0.62), (0.09, 0.47), (0.03, 0.45)], CONCRETE, (198, 190, 178), 16, False)
        mesh.lathe(place + (0, 0, 0.01 * s), (0, 0, s), [(0.0, 0.47), (0.01, 0.0)], METAL, (38, 40, 42), 16, False)
        for k in (-0.26, -0.09, 0.09, 0.26):
            half = math.sqrt(0.46 ** 2 - k * k)
            mesh.beam(place + (-half, k, 0.0), place + (half, k, 0.0), 0.05, 0.05, METAL, (92, 90, 86))
        stick(str(rng.choice(["leak_1", "leak_2"])), (x1 - 1.0, y + high * 0.5, z + 0.03 * s), (0, 0, s), 1.4, 2.4, alpha=0.7)
    glass = Face(np.array((x0, y, z0)), np.array((x1, y + high, z1)), "+x")
    glass.flat(z0 + 0.6, y + 0.5, z1 - 0.6, y + high - 0.35, 0.02, METAL, (58, 66, 70))
    for z in np.arange(z0 + 0.6, z1 - 0.5, 1.2):
        glass.box(z - 0.03, y + 0.5, z + 0.03, y + high - 0.35, 0.02, 0.07, METAL, (120, 112, 102), 0)
    glass.box(z0 + 0.6, y + high * 0.52, z1 - 0.6, y + high * 0.52 + 0.06, 0.02, 0.07, METAL, (120, 112, 102), 0)


def works_hall(x0, z0, x1, z1, height, material=BRICK, tint=(250, 236, 226), sides="+z", bay=5.0, roof="flat", broken=0.25, soot=0.12, doors=(1,), step=3.0):
    """Hall for the surroundings with pillars, tall windows and gates on the sides that players can see."""
    low, high = np.array((x0, 0.0, z0)), np.array((x1, height, z1))
    mesh.box(low, high, material, tint, 0, step, ("-y",))
    mesh.box((x0 - 0.12, height - 0.05, z0 - 0.12), (x1 + 0.12, height + 0.35, z1 + 0.12), CONCRETE, (206, 200, 190), 0, 8)
    for number in range(0, len(sides), 2):
        face = Face(low, high, sides[number:number + 2])
        length = face.end - face.start
        count = max(1, round(length / bay))
        face.box(face.start, 0, face.end, 0.8, 0, 0.08, CONCRETE, (196, 190, 180), 0, 6)
        for i in range(count + 1):
            a = min(max(face.start + length * i / count, face.start + 0.3), face.end - 0.3)
            face.box(a - 0.28, 0, a + 0.28, height, 0, 0.16, material, shade(tint, 0.94), 0, 4)
        wide = length / count - 1.5
        for i in range(count):
            a = face.start + length * (i + 0.5) / count
            if i in doors:
                face.box(a - wide / 2 - 0.15, 0, a + wide / 2 + 0.15, 3.7, 0, 0.06, METAL, DARK, 0)
                for k in range(12):
                    face.box(a - wide / 2, 0.05 + k * 0.29, a + wide / 2, 0.31 + k * 0.29, 0.05, 0.09, METAL, shade((104, 122, 132), rng.uniform(0.88, 1)), 0)
                face.decal("rust_2", a, 2.2, wide * 0.8, 2.2, alpha=0.6, out=0.095)
                if height > 6.2:
                    panes(face, a, 4.4, wide * 0.85, height - 5.4, 4, 2, broken, soot=soot)
            else:
                panes(face, a, 1.5, wide * 0.85, min(height - 2.5, 4.4), 4, 5, broken, soot=soot)
                if height > 9:
                    panes(face, a, 7.0, wide * 0.85, height - 8.2, 4, 2, broken, soot=soot)
            if rng.random() < 0.55:
                face.decal(str(rng.choice(["leak_1", "leak_2"])), a + rng.uniform(-0.5, 0.5) * wide, height - 1.6, 1.8, 3.0, alpha=0.75, out=0.01)
            if rng.random() < 0.35:
                face.decal(str(rng.choice(["loss_1", "loss_2"])) if material != BRICK else "loss_3", a - wide / 2 - 0.35, rng.uniform(1, height - 1.5), 1.5, 1.5, (214, 202, 190), 1, 0.012, False, "wear")
    if roof == "saw":
        for x in np.arange(x0, x1 - 0.1, (x1 - x0) / max(1, round((x1 - x0) / 7.5))):
            wide = (x1 - x0) / max(1, round((x1 - x0) / 7.5))
            saw_tooth(x, x + wide, z0, z1, height + 0.3, 3.5, material, tint)
    elif roof == "gable":
        middle = (z0 + z1) / 2
        mesh.extrude([(z0 - 0.4, height + 0.3), (z1 + 0.4, height + 0.3), (middle, height + 3.2)], x0 - 0.3, x1 + 0.3, 0, METAL, (128, 112, 102))


def flats(x0, z0, x1, z1, floors, tint=(206, 200, 188), sides="+z", broken=0.18, soot=0.15, material=kit.PLASTER):
    """Grey block of flats with balconies and traces of fire."""
    height = floors * 2.8 + 0.9
    low, high = np.array((x0, 0.0, z0)), np.array((x1, height, z1))
    mesh.box(low, high, material, tint, 0, 4, ("-y",))
    mesh.box((x0 - 0.2, height - 0.05, z0 - 0.2), (x1 + 0.2, height + 0.4, z1 + 0.2), CONCRETE, (180, 174, 166), 0, 9)
    for number in range(0, len(sides), 2):
        face = Face(low, high, sides[number:number + 2])
        length = face.end - face.start
        count = max(1, round(length / 3.3))
        for level in range(floors):
            y = 1.7 + level * 2.8
            face.box(face.start, y - 0.95, face.end, y - 0.8, 0, 0.03, CONCRETE, shade(tint, 0.8), 0, 9)
            for i in range(count):
                a = face.start + length * (i + 0.5) / count
                panes(face, a, y, 1.5, 1.35, 2, 1, broken, (196, 192, 182), soot, curtains=True)
                if rng.random() < 0.5:
                    face.decal(str(rng.choice(["streak_1", "streak_2"])), a + rng.uniform(-0.6, 0.6), y - 0.7, 0.5, 1.2, (200, 192, 178), 0.7, 0.032, False, "wear")
                if i % 3 == 1 and level:
                    face.box(a - 1.5, y - 0.95, a + 1.5, y - 0.8, 0, 1.0, CONCRETE, (186, 180, 170), 0)
                    face.box(a - 1.5, y - 0.8, a + 1.5, y + 0.15, 0.93, 1.0, METAL, shade((130, 146, 150), rng.uniform(0.7, 1.05)), 0)
        for _ in range(count):
            face.decal(str(rng.choice(["loss_1", "loss_2", "leak_1", "leak_2"][:2])), rng.uniform(face.start + 1, face.end - 1), rng.uniform(1.5, height - 1.5), 1.7, 1.7, (206, 194, 182), 1, 0.008, False, "wear")


def yard(x0, z0, x1, z1, material=ASPHALT, tint=(255, 255, 255), y=0.0, step=3.5, seed=5):
    """Ground outside of the area, uneven in color, so that its picture does not repeat."""
    start = len(mesh.pieces)
    mesh.sheet((x0, y, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, material, tint, step)
    for piece in mesh.pieces[start:]:
        p = piece["positions"]
        piece["tint"] = piece["tint"] * (0.94 + 0.16 * fractal(p[:, 0], p[:, 2], 14, seed, 3))[:, None]


def seam(x, z, y=-0.02, wide=4.0, material=ASPHALT, tint=(150, 148, 144)):
    """Lies below the line where the ground of a map ends and that of its surroundings begins. x, z: half the size of the map."""
    for x0, z0, x1, z1 in ((-x - wide, -z - wide, x + wide, -z + wide), (-x - wide, z - wide, x + wide, z + wide), (-x - wide, -z + wide, -x + wide, z - wide), (x - wide, -z + wide, x + wide, z - wide)):
        mesh.sheet((x0, y, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, material, tint)


def wild(places, grass=6, tints=((126, 150, 84), (142, 156, 88), (112, 140, 84)), reach=1.5):
    """What grows where nobody mows any more: (x, z, height) of bushes, with high grass around them."""
    for i, (x, z, height) in enumerate(places):
        tint = tints[i % len(tints)]
        bush(x, z, 0, height * 0.78, height, tint, round(34 + 26 * height), 0.3 + 0.22 * height, ("bush", "small", "broad")[i % 3])
        for _ in range(grass):
            turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(0.3, 1.0) * reach
            tuft((x + math.cos(turn) * far, 0.0, z + math.sin(turn) * far), rng.uniform(0.25, 0.6), shade(tint, rng.uniform(0.85, 1.15)), rng)


def crane(height=34.0, reach=26.0, turn=35.0, tint=(206, 160, 52)):
    """Tower crane of a building site."""
    w = 0.8
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        mesh.beam((sx * w, 0, sz * w), (sx * w, height, sz * w), 0.16, 0.16, METAL, tint)
    for i, y in enumerate(np.arange(0, height - 1.9, 2.0)):
        s = 1 if i % 2 else -1
        for a, b in (((-w * s, y, -w), (w * s, y + 2, -w)), ((-w * s, y, w), (w * s, y + 2, w)), ((-w, y, -w * s), (-w, y + 2, w * s)), ((w, y, -w * s), (w, y + 2, w * s))):
            mesh.beam(a, b, 0.08, 0.08, METAL, tint)
    mesh.box((-2.2, 0, -2.2), (2.2, 0.8, 2.2), CONCRETE, (206, 200, 190), 0)
    with placed(0, 0, turn, height):
        mesh.box((-1.1, 0, -1.1), (1.1, 0.7, 1.1), METAL, DARK, 0)
        mesh.box((0.4, 0.7, 1.0), (1.9, 2.5, 2.2), METAL, (214, 210, 198), 0.05)
        mesh.beam((0, 0.7, 0), (0, 6.0, 0), 0.5, 0.5, METAL, tint)
        for z in (-0.6, 0.6):
            mesh.beam((-9, 0.9, z), (reach, 0.9, z), 0.14, 0.14, METAL, tint)
        mesh.beam((0, 2.0, 0), (reach - 1, 2.0, 0), 0.14, 0.14, METAL, tint)
        for i, x in enumerate(np.arange(0, reach - 1, 1.5)):
            for z in (-0.6, 0.6):
                mesh.beam((x, 0.9, z), (x + 0.75, 2.0, 0), 0.06, 0.06, METAL, tint)
                mesh.beam((x + 0.75, 2.0, 0), (x + 1.5, 0.9, z), 0.06, 0.06, METAL, tint)
        mesh.box((-9, -0.6, -0.9), (-6.6, 1.2, 0.9), CONCRETE, (190, 184, 174), 0)
        for x in (-7.5, reach * 0.65):
            mesh.rod((0, 6.0, 0), (x, 1.2 if x < 0 else 2.0, 0), 0.035, METAL, DARK, 4, False)
        mesh.rod((reach * 0.55, -height * 0.45, 0), (reach * 0.55, 0.9, 0), 0.03, METAL, DARK, 4, False)
        mesh.box((reach * 0.55 - 0.25, -height * 0.45 - 0.7, -0.25), (reach * 0.55 + 0.25, -height * 0.45, 0.25), METAL, DARK, 0)


def bare_frame(x0, z0, x1, z1, floors, bay=5.0, storey=3.3, tint=(206, 202, 194)):
    """Building that was never finished: columns, floors, bars on top, a few walls."""
    nx, nz = max(1, round((x1 - x0) / bay)), max(1, round((z1 - z0) / bay))
    xs, zs = np.linspace(x0 + 0.3, x1 - 0.3, nx + 1), np.linspace(z0 + 0.3, z1 - 0.3, nz + 1)
    for level in range(floors):
        y = level * storey
        # The highest floor is only half done.
        reach = x1 if level < floors - 1 else x0 + (x1 - x0) * 0.55
        mesh.box((x0, y + storey - 0.28, z0), (reach, y + storey, z1), CONCRETE, tint, 0, 5)
        for i, x in enumerate(xs):
            for k, z in enumerate(zs):
                if x > reach:
                    continue
                mesh.box((x - 0.22, y, z - 0.22), (x + 0.22, y + storey - 0.28, z + 0.22), CONCRETE, shade(tint, rng.uniform(0.86, 1)), 0, None, ("-y",))
                if level == floors - 1 or (x > x0 + (x1 - x0) * 0.55 - 0.3 and level == floors - 2):
                    rebar((x, y + storey - 0.05, z), 4, 1.1, (0, 1, 0), 0.14, 0.12)
        for i in range(nx):
            for z, s in ((zs[0], -1), (zs[-1], 1)):
                if rng.random() < 0.28 and xs[i + 1] <= reach:
                    high = storey - 0.28 if rng.random() < 0.5 else rng.uniform(0.9, 2.2)
                    mesh.box((xs[i] + 0.22, y, z - 0.1), (xs[i + 1] - 0.22, y + high, z + 0.1), BRICK, (255, 226, 208), 0, 3)
        for k in range(nz):
            for x in (xs[0], xs[-1]):
                if rng.random() < 0.28 and x <= reach:
                    high = storey - 0.28 if rng.random() < 0.5 else rng.uniform(0.9, 2.2)
                    mesh.box((x - 0.1, y, zs[k] + 0.22), (x + 0.1, y + high, zs[k + 1] - 0.22), BRICK, (255, 226, 208), 0, 3)


# ---------- Damage inside of the area ----------

def debris(x, z, size=1.4, stones=9, tint=(150, 143, 133), y=0.0, bricks=0.45):
    """Crumbs in a corner, so flat that everybody walks over them."""
    heap(x, z, size, size * rng.uniform(0.55, 0.9), 0.05, tint, stones, 0.15, bricks, 0, y, rng.uniform(0, 360))


def holes(face, along, y, count=8, spread=0.6, out=0.004, size=0.029, core=(34, 31, 29), rim=(196, 188, 176)):
    """Bullet holes: dark in the middle, with a pale rim that fades out."""
    u0, v0, u1, v1 = decals.window(decals.WEAR, "loss_3")
    middle = ((u0 + u1) / 2, (v0 + v1) / 2)
    positions, faces, tints, alphas = [], [], [], []
    sides = 6
    up = np.array((0, 1.0, 0))
    for _ in range(count):
        a, h = along + rng.normal(0, spread), y + rng.normal(0, spread * 0.55)
        r = size * rng.uniform(0.6, 1.25)
        if not (face.start + 0.12 < a < face.end - 0.12 and face.bottom + 0.15 < h < face.top - 0.1):
            continue
        start, turn = len(positions), rng.uniform(0, 1)
        center = face.point(a, h, out)
        positions.append(center)
        tints.append(core)
        alphas.append(1.0)
        for reach, tone, alpha in ((0.8, rim, 1.0), (rng.uniform(1.7, 2.6), rim, 0.0)):
            for i in range(sides):
                t = (i + turn) * 2 * math.pi / sides
                positions.append(center + (face.right * math.cos(t) + up * math.sin(t)) * r * reach * rng.uniform(0.8, 1.2))
                tints.append(tone)
                alphas.append(alpha)
        for i in range(sides):
            k = (i + 1) % sides
            faces.append([start, start + 1 + i, start + 1 + k])
            p, q = start + 1, start + 1 + sides
            faces += [[p + i, q + i, q + k], [p + i, q + k, p + k]]
    if positions:
        count = len(positions)
        mesh.add("wear", positions, np.tile(face.normal, (count, 1)), faces, uv=np.tile(middle, (count, 1)), alpha=np.array(alphas))
        mesh.pieces[-1]["tint"] = linear(np.array(tints, dtype=float))


def scorch(face, along, y, width, height, out=0.0062, alpha=1.0):
    """Soot above a place where something burned."""
    face.decal("blotch", along, y, width, height, SOOT, alpha, out, rng.random() < 0.5, "wear")
    face.decal(str(rng.choice(["streak_1", "streak_2"])), along + rng.uniform(-0.2, 0.2) * width, y + height * 0.1, width * 0.7, height * 0.8, SOOT, alpha * 0.8, out + 0.0006, False, "wear")


def burnt_ground(x, z, size, y=0.0):
    kit.ground("blotch", x, z, size, size, rng.uniform(0, 360), y, SOOT, 1.0, "wear")
    kit.ground("oil", x, z, size * 0.8, size * 0.8, rng.uniform(0, 360), y, alpha=0.9)


def fallen_plaster(face, along, y, width, height, tint=(228, 206, 190), out=0.005, brick=True):
    """Place where the plaster has come off, with a crack that goes on from it."""
    name = str(rng.choice(["loss_1", "loss_2"])) if brick else "loss_3"
    face.decal(name, along, y, width, height, tint, 1, out, rng.random() < 0.5, "wear")
    size = min(width * 1.1, (face.top - y) * 1.2)
    a = min(max(along + rng.uniform(-0.6, 0.6) * width, face.start + size / 2), face.end - size / 2)
    face.decal("crack", a, min(y + height * 0.45, face.top - size / 2), size, size, alpha=0.8, out=out - 0.0008)


def papers(places, size=0.17, tint=(176, 171, 158)):
    """Loose sheets on the ground: [(x, y, z), ...]."""
    for x, y, z in places:
        turn = rng.uniform(0, 6.28)
        right = np.array((math.cos(turn), 0, math.sin(turn)))
        mesh.sheet((x, y + 0.012, z), right, np.cross((0, 1, 0), right), size, size * 1.4, CLOTH, shade(tint, rng.uniform(0.7, 1)))


def loose_cable(points, radius=0.012, tint=(36, 36, 38)):
    """Cable that hangs through between its points."""
    mesh.tube(points, radius, METAL, tint, 5, 0.25)
