"""Builds the map "Pegelturm": the intake tower of a reservoir, whose floors fill with water one after the other.

Usage: python pegelturm.py <mods/base> [rays] [--plan picture.png]
Layout: six floors of 36 by 36 meters, five meters apart, around a round shaft with a bridge on every floor. Both teams start at the
bottom, in the west and in the east. From every floor two flights lead up at opposite walls, a quarter turn further each time, so
whoever arrives stands between the next two. Everything looks the same after half a turn. The water rises by one floor at a time;
in the end only the roof is dry, or the winch platform above it.
"""
import math
import sys

import numpy as np

import map_edges as edges
import map_kit as kit
from geometry import quads
from map_finish import Weather, fractal, landscape, mix
from map_kit import BLACK, CONCRETE, DARK, FLOOR, GALVANIZED, GREEN, GREY, METAL, OCHRE, RED, STEEL, WHITE, YELLOW, Face, around, ground, mesh, random, shade
from map_plan import Plan
from map_scenery import STUCCO, water

STOREY, SLAB, WALL, IN = 5.0, 0.4, 0.4, 17.6  # IN: inner side of the outer walls
SHAFT, CORE, BRIDGE = 7.0, 7.6, 1.25
FLIGHT, WIDE = 3.75, 2.3  # half the length of a flight, and its width
ROOF, PLATFORM, LAKE = 25.0, 28.0, 19.4
TILES, SLABS, STEELPLATE = "base:tiles", "base:slabs", "base:platform"
PUMP, PIPE, TEAL = (74, 112, 98), (96, 128, 150), (120, 158, 150)
RAW, WORN = (252, 250, 242), (232, 230, 220)
PAINT = (244, 240, 226)  # whitewashed walls and ceilings
SINGLE = [(CONCRETE, RAW), (TILES, (236, 228, 206)), (TILES, (214, 230, 226)), (FLOOR, (240, 234, 220)), (CONCRETE, (244, 246, 242)), (SLABS, (226, 224, 216))]
plan = Plan("pegelturm", 18, 18, 40)


def turned(low, high):
    """The same body on the opposite side of the tower."""
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    return np.array((-high[0], low[1], -high[2])), np.array((-low[0], high[1], -low[2]))


def pair(low, high):
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    return (low, high), turned(low, high)


def body(x, z, wide, deep, y, tall):
    """Both bodies of a kind of cover, given by its middle on the floor."""
    return pair((x - wide / 2, y, z - deep / 2), (x + wide / 2, y + tall, z + deep / 2))


# ---------- Building ----------

def flights(level):
    """Footprints of the two openings that lead up from this level: (x0, z0, x1, z1, direction)."""
    if level % 2 == 0:
        return [(-FLIGHT, -IN, FLIGHT, WIDE - IN, "+x"), (-FLIGHT, IN - WIDE, FLIGHT, IN, "-x")]
    return [(IN - WIDE, -FLIGHT, IN, FLIGHT, "-z"), (-IN, -FLIGHT, WIDE - IN, FLIGHT, "+z")]


def floor(level):
    """Slab with the openings of the flights from below and, below the roof, with the shaft."""
    y, (material, tint) = level * STOREY, SINGLE[level]
    open_shaft = level < 5
    holes = [hole[:4] for hole in flights(level - 1)] + ([(-CORE, -CORE, CORE, CORE)] if open_shaft else [])
    xs = sorted({-IN, IN, *(v for h in holes for v in (h[0], h[2]))})
    zs = sorted({-IN, IN, *(v for h in holes for v in (h[1], h[3]))})
    free = {(i, j) for i in range(len(xs) - 1) for j in range(len(zs) - 1)
            if not any(h[0] < (xs[i] + xs[i + 1]) / 2 < h[2] and h[1] < (zs[j] + zs[j + 1]) / 2 < h[3] for h in holes)}
    while free:
        i, j = min(free, key=lambda key: (key[1], key[0]))
        i1, j1 = i, j
        while (i1 + 1, j) in free:
            i1 += 1
        while all((k, j1 + 1) in free for k in range(i, i1 + 1)):
            j1 += 1
        free -= {(a, b) for a in range(i, i1 + 1) for b in range(j, j1 + 1)}
        low, high = plan.hidden((xs[i], y - SLAB, zs[j]), (xs[i1 + 1], y, zs[j1 + 1]), material)
        mesh.box(low, high, STUCCO, PAINT, 0, 1.6, ("+y",))
        mesh.sheet((low[0], y, high[2]), (1, 0, 0), (0, 0, -1), high[0] - low[0], high[2] - low[2], material, tint, 0.95)
    if not open_shaft:
        return
    # The body of the round edge is made of narrow strips.
    count = 30
    turn = np.linspace(-math.pi / 2, math.pi / 2, count + 1)
    for a, b in zip(turn, turn[1:]):
        edge = SHAFT * math.cos((a + b) / 2)
        for side in (-1, 1):
            plan.hidden((side * edge, y - SLAB, SHAFT * math.sin(a)), (side * CORE, y, SHAFT * math.sin(b)), "rim")
    for side in (-1, 1):
        plan.hidden((-CORE, y - SLAB, side * SHAFT), (CORE, y, side * CORE), "rim")
    around_it = np.linspace(0, 2 * math.pi, 97)
    circle = np.stack([np.cos(around_it), np.sin(around_it)], 1)
    square = circle * (CORE / np.abs(circle).max(1))[:, None]
    for height, up, kind, tone in ((y, 1, material, tint), (y - SLAB, -1, STUCCO, PAINT)):
        rows = [np.stack([p[:, 0], np.full(97, height), p[:, 1]], 1) for p in (circle * SHAFT, (circle * SHAFT + square) / 2, square)]
        mesh.add(kind, np.concatenate(rows), np.tile((0, up, 0), (97 * 3, 1)), quads(np.arange(97 * 3).reshape(3, 97)), tone)
    mesh.lathe((0, y - SLAB, 0), (0, 1, 0), [(0, SHAFT), (SLAB, SHAFT)], CONCRETE, WORN, 96, False, True)
    # Steel edge with a warning color
    mesh.lathe((0, y - 0.16, 0), (0, 1, 0), [(0, SHAFT - 0.03), (0.175, SHAFT - 0.03)], METAL, YELLOW, 96, False, True)
    rim = [np.stack([circle[:, 0] * r, np.full(97, y + 0.015), circle[:, 1] * r], 1) for r in (SHAFT - 0.03, SHAFT + 0.14)]
    mesh.add(METAL, np.concatenate(rim), np.tile((0, 1, 0), (194, 1)), quads(np.arange(194).reshape(2, 97)), YELLOW)


def bridge(level):
    y, along = level * STOREY, 2 if level % 2 else 0

    def deck(half_long, half_wide):
        size = (half_wide, half_long) if along == 2 else (half_long, half_wide)
        low, high = plan.hidden((-size[0], y - 0.3, -size[1]), (size[0], y + 0.03, size[1]), "base:metal")
        mesh.box(low + (0, 0.24, 0), high, METAL, (150, 152, 150), 0.01, 0.95)
        mesh.box(low, high - (0, 0.09, 0), METAL, OCHRE, 0.01, 1.4)
        return low, high

    parts = [deck(SHAFT + 0.3, BRIDGE)]
    if level == 4:
        parts.append(deck(3.0, 3.0))
    # Ribs of the plates and warning stripes along the edges
    for low, high in parts[:1]:
        for side in (-1, 1):
            a, b = ((side * (BRIDGE - 0.11), -SHAFT), (side * (BRIDGE - 0.11), SHAFT)) if along == 2 else ((-SHAFT, side * (BRIDGE - 0.11)), (SHAFT, side * (BRIDGE - 0.11)))
            kit.hazard_ground(a, b, 0.2, y + 0.03)
    for side in (-1, 1):
        for place in np.arange(-6, 6.1, 1.5):
            p = (side * (BRIDGE - 0.04), y - 0.27, place)
            q = (side * (BRIDGE - 0.04), y - 0.27, place + 0.06)
            low, high = np.array(p) - (0.07, 0, 0), np.array(q) + (0.07, 0.24, 0)
            if along == 0:
                low, high = low[[2, 1, 0]], high[[2, 1, 0]]
            mesh.box(low, high, METAL, shade(OCHRE, 0.8), 0)


def stair(level):
    y = level * STOREY
    for x0, z0, x1, z1, way in flights(level):
        plan.stairs(x0, z0, x1, z1, y, y + STOREY, way, CONCRETE, (196, 194, 188), YELLOW)
        # Low walls around the opening above, open where one arrives
        top = y + STOREY
        axis, sign = (0 if way[1] == "x" else 2), (1 if way[0] == "+" else -1)
        inner = -1 if (z0 if axis == 0 else x0) > 0 else 1  # towards the middle of the tower
        edge = (z1 if inner > 0 else z0) if axis == 0 else (x1 if inner > 0 else x0)
        a, b = edge, edge + inner * 0.2
        start = -FLIGHT * sign
        long = sorted((start - 0.2 * sign, FLIGHT * sign))
        across = sorted((edge, (z0 if inner > 0 else z1) if axis == 0 else (x0 if inner > 0 else x1)))
        walls = [((long[0], min(a, b)), (long[1], max(a, b))), ((min(start, start - 0.2 * sign), across[0]), (max(start, start - 0.2 * sign), across[1]))]
        for (p0, q0), (p1, q1) in walls:
            low, high = ((p0, top, q0), (p1, top + 1.0, q1)) if axis == 0 else ((q0, top, p0), (q1, top + 1.0, p1))
            plan.solid(low, high, CONCRETE, (214, 212, 204), 0.02, 0.95)
        # Handrail on the wall
        points = [(start + 0.3 * sign, y + 1.1), (FLIGHT * sign - 0.2 * sign, top + 0.95)]
        wall = Face((-IN, 0, -IN), (IN, 30, IN), ("+" if inner < 0 else "-") + ("z" if axis == 0 else "x"))
        wall.sign, wall.normal = -wall.sign, -wall.normal
        wall.right, wall.way = np.cross((0, 1, 0), wall.normal), -wall.way
        wall.tube([(points[0][0], points[0][1], 0.09), (points[1][0], points[1][1], 0.09)], 0.025, YELLOW, sides=8)
        for share in (0.05, 0.35, 0.65, 0.95):
            p = [u + (v - u) * share for u, v in zip(*points)]
            wall.box(p[0] - 0.02, p[1] - 0.05, p[0] + 0.02, p[1], 0, 0.09, METAL, DARK, 0)
        # The red lamp above the first step
        middle = ((x0 + x1) / 2, (z0 + z1) / 2)
        lamp = (start + 0.6 * sign, middle[1]) if axis == 0 else (middle[0], start + 0.6 * sign)
        plan.zone("alarm", (lamp[0], y + 4.08, lamp[1]), (0.4, 0.4, 0.4))
        wall.box((start + 0.6 * sign) - 0.05, y + 4.0, (start + 0.6 * sign) + 0.05, y + 4.05, 0, WIDE / 2 + 0.05, METAL, DARK, 0.004)
        number = str(level + 1)
        wall.mark(number, start + 0.9 * sign, y + 2.35, 0.55, 1.1, (44, 74, 92), out=0.02)
        wall.mark("arrow", start + 1.6 * sign, y + 2.35, 0.5, 0.8, (44, 74, 92), out=0.02)


def inside(side):
    """The inner side of an outer wall, with the same functions as every face."""
    face = Face((-IN, 0, -IN), (IN, ROOF, IN), side)
    face.sign, face.normal = -face.sign, -face.normal
    face.right, face.way = np.cross((0, 1, 0), face.normal), -face.way
    return face


def shell():
    top = ROOF + 1.5
    for low, high in (((-18, 0, -18), (18, top, -IN)), ((-18, 0, IN), (18, top, 18)), ((-18, 0, -IN), (-IN, top, IN)), ((IN, 0, -IN), (18, top, IN))):
        plan.solid(low, high, CONCRETE, RAW, 0.03, 0.95)
    paint = [(CONCRETE, None), (TILES, (186, 204, 192)), (TILES, (206, 214, 214)), (STUCCO, (150, 178, 166)), (STUCCO, (214, 190, 130))]
    for number, side in enumerate(("-x", "+x", "-z", "+z")):
        face = inside(side)
        for level in range(5):
            y, (kind, tint) = level * STOREY, paint[level]
            crossing = [(-FLIGHT, FLIGHT)] if (level % 2 == 0) == (side[1] == "z") else []
            if tint:
                for a0, a1 in ((-IN, -FLIGHT), (-FLIGHT, FLIGHT), (FLIGHT, IN)):
                    face.flat(a0, y, a1, y + 2.1, 0.012, kind, tint, 0.95)
                    face.box(a0, y + 2.1, a1, y + 2.16, 0, 0.03, METAL, shade(tint, 0.55), 0)
                    face.flat(a0, y + 2.16, a1, y + STOREY - SLAB, 0.012, STUCCO, PAINT, 1.2)
            for a in (-12.4, -6.2, 6.2, 12.4):
                windows(face, a, y + 2.9, 3.0, 1.35)
            if not crossing:
                windows(face, 0, y + 2.9, 3.0, 1.35)
            for a in (-9.3, 9.3):
                face.box(a - 0.3, y, a + 0.3, y + STOREY - SLAB, 0, 0.12, CONCRETE, (198, 196, 188), 0.02, 0.95)
        gauge(face, 4.6 if number % 2 else -4.6)


def windows(face, along, y, wide, tall):
    """Glass bricks: daylight comes in, but nobody can look out."""
    face.box(along - wide / 2 - 0.08, y - 0.08, along + wide / 2 + 0.08, y + tall + 0.08, 0, 0.05, METAL, (150, 162, 156), 0.01)
    columns, rows = 10, 4
    for i in range(columns):
        for j in range(rows):
            a, b = along - wide / 2 + wide * i / columns, y + tall * j / rows
            tone = random.uniform(0.7, 1.0) * (0.8 + 0.2 * j / rows)
            face.flat(a + 0.012, b + 0.012, a + wide / columns - 0.012, b + tall / rows - 0.012, 0.056, "daylight", (255 * tone, 255 * tone, 255 * tone))


def gauge(face, along):
    """Staff gauge from the bottom to the roof: every ten centimeters a bar, and a number every meter."""
    for level in range(5):
        y0 = level * STOREY
        face.box(along - 0.26, y0 + 0.02, along + 0.26, y0 + STOREY - SLAB, 0, 0.04, METAL, (232, 232, 224), 0.004)
        for step in range(int((STOREY - SLAB) * 5)):
            y = y0 + 0.02 + step * 0.2
            wide = 0.3 if step % 5 else 0.48
            face.flat(along - 0.24, y, along - 0.24 + wide, y + 0.1, 0.043, METAL, (176, 40, 34) if level == 4 else BLACK)
        for meter in range(1, 5):
            face.mark(str(meter), along + 0.13, y0 + meter + 0.32, 0.18, 0.36, (30, 32, 34), out=0.046)


def rooms():
    """Two rooms in opposite corners of every floor in between, each with two doors."""
    looks = {1: (STUCCO, (226, 216, 188)), 2: (TILES, (222, 226, 222)), 3: (STUCCO, (160, 184, 172)), 4: ("base:brick", (206, 178, 160))}
    for level, (kind, tint) in looks.items():
        y, side = level * STOREY, 1 if level % 2 else -1
        for turn in (1, -1):
            s, t = side * turn, turn  # corner at x = s * IN, z = -t * IN
            x0, x1 = sorted((s * 8.2, s * 8.5))
            z0, z1 = sorted((-t * IN, -t * 8.5))
            door = sorted((-t * 16.7, -t * 14.7))
            view = sorted((-t * 13.4, -t * 9.9))
            holes = [(*door, 0, 2.3)] + ([(*view, 1.05, 2.3)] if level == 3 else [])
            plan.wall(x0, z0, x1, z1, y, y + STOREY - SLAB, kind, tint, holes)
            frames(x0, x1, 0, door, y)
            x0, x1 = sorted((s * 8.2, s * IN))
            z0, z1 = sorted((-t * 8.2, -t * 8.5))
            door = sorted((s * 13.7, s * 15.7))
            view = sorted((s * 9.4, s * 12.6))
            holes = [(*door, 0, 2.3)] + ([(*view, 1.05, 2.3)] if level == 3 else [])
            plan.wall(x0, z0, x1, z1, y, y + STOREY - SLAB, kind, tint, holes)
            frames(z0, z1, 2, door, y)


def frames(low, high, axis, door, y):
    """Steel frame of an opening in a wall that is thin along this axis."""
    for a0, a1, y0, y1 in ((door[0], door[0] + 0.07, 0, 2.3), (door[1] - 0.07, door[1], 0, 2.3), (door[0], door[1], 2.23, 2.3)):
        a, b = ((low - 0.03, y + y0, a0), (high + 0.03, y + y1, a1)) if axis == 0 else ((a0, y + y0, low - 0.03), (a1, y + y1, high + 0.03))
        mesh.box(a, b, METAL, (72, 92, 88), 0.008)


# ---------- What stands on the floors ----------

def barrel_of(center, axis, reach, radius, tint, flanges=()):
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    mesh.lathe(center - axis * reach, axis, [(0, radius), (2 * reach, radius)], METAL, tint, 24)
    for place in flanges:
        mesh.lathe(center + axis * (place - 0.05), axis, [(0, radius * 1.16), (0.1, radius * 1.16)], METAL, shade(tint, 0.75), 24)


def wheel(center, axis, radius, tint=RED):
    """Hand wheel with four spokes."""
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0))
    other = np.cross(axis, side)
    points, normals = [], []
    for a in np.linspace(0, 2 * math.pi, 17):
        out = side * math.cos(a) + other * math.sin(a)
        for b in np.linspace(0, 2 * math.pi, 6):
            normals.append(out * math.cos(b) + axis * math.sin(b))
            points.append(center + out * radius + normals[-1] * 0.028)
    mesh.add(METAL, points, normals, quads(np.arange(17 * 6).reshape(17, 6)), tint)
    for a in (0, math.pi / 2):
        d = (side * math.cos(a) + other * math.sin(a)) * radius
        mesh.rod(center - d, center + d, 0.018, METAL, tint, 5, False)
    mesh.rod(center - axis * 0.16, center + axis * 0.05, 0.035, METAL, STEEL, 8)


def valve(low, high):
    """Large slide valve on a plinth, with a stump of the main on both sides."""
    plan.boxes.append((low, high, "round"))
    size, middle = high - low, (low + high) / 2
    along = np.array((1.0, 0, 0)) if size[0] > size[2] else np.array((0, 0, 1.0))
    reach, deep = max(size[0], size[2]) / 2, min(size[0], size[2]) / 2
    mesh.box(low, (high[0], low[1] + 0.35, high[2]), CONCRETE, WORN, 0.03, 0.95)
    radius = min(deep * 0.84, 0.72)
    center = (middle[0], low[1] + 0.4 + radius, middle[2])
    barrel_of(center, along, reach - 0.02, radius, PIPE, (-reach + 0.08, -0.45, 0.45, reach - 0.08))
    across = np.array((along[2], 0, along[0]))
    half = along * 0.4 + across * (deep - 0.04)
    top = high[1] - 0.12
    mesh.box((middle[0] - half[0], low[1] + 0.35, middle[2] - half[2]), (middle[0] + half[0], top, middle[2] + half[2]), METAL, PUMP, 0.05, 0.95)
    wheel((middle[0], high[1] - 0.02, middle[2]), (0, 1, 0), 0.42)
    for face in around(np.array((middle[0] - half[0], low[1] + 0.35, middle[2] - half[2])), np.array((middle[0] + half[0], top, middle[2] + half[2]))):
        if abs(face.normal @ across) > 0.5:
            face.box((face.start + face.end) / 2 - 0.22, top - 0.6, (face.start + face.end) / 2 + 0.22, top - 0.3, 0, 0.02, METAL, (228, 224, 208), 0)
            face.decal("gauge", (face.start + face.end) / 2, top - 0.9, 0.26, 0.26)


def pump(low, high):
    """Centrifugal pump: a plinth, the housing and an upright motor. Each part has its own body."""
    middle = (low + high) / 2
    x, z, y = middle[0], middle[2], low[1]
    plan.solid(low, (high[0], y + 0.45, high[2]), CONCRETE, (188, 184, 174), 0.04, 0.95)
    kit.frame_lines(low[0] + 0.05, low[2] + 0.05, high[0] - 0.05, high[2] - 0.05, 0.12, YELLOW, y + 0.45)
    for half, deep in ((1.35, 0.85), (0.85, 1.35), (1.13, 1.13)):
        plan.hidden((x - half, y + 0.45, z - deep), (x + half, y + 1.55, z + deep), "round")
    mesh.lathe((x, y + 0.45, z), (0, 1, 0), [(0, 1.15), (0.12, 1.15), (0.2, 1.32), (0.85, 1.32), (1.05, 1.1), (1.1, 0.75)], METAL, PUMP, 32)
    for half, deep in ((0.75, 0.45), (0.45, 0.75), (0.62, 0.62)):
        plan.hidden((x - half, y + 1.55, z - deep), (x + half, y + 2.75, z + deep), "round")
    mesh.lathe((x, y + 1.5, z), (0, 1, 0), [(0, 0.8), (0.12, 0.8), (0.12, 0.62), (1.0, 0.62), (1.05, 0.7), (1.15, 0.68), (1.25, 0.4)], METAL, TEAL, 28)
    for a in np.linspace(0, 2 * math.pi, 20, endpoint=False):
        d = np.array((math.cos(a), 0, math.sin(a)))
        mesh.beam((x, y + 1.7, z) + d * 0.66, (x, y + 2.45, z) + d * 0.66, 0.02, 0.09, METAL, shade(TEAL, 0.85))
    for sign in (-1, 1):
        reach = (high[0] - low[0]) / 2
        plan.hidden((x + sign * 1.2, y + 0.45, z - 0.42), (x + sign * reach, y + 1.35, z + 0.42), "round")
        barrel_of((x + sign * (reach + 1.15) / 2, y + 0.92, z), (1, 0, 0), (reach - 1.15) / 2, 0.38, PIPE, (sign * ((reach - 1.15) / 2 - 0.07),))


def manifold(low, high):
    """Upright pipes between two headers in a steel frame."""
    size = high - low
    axis = 0 if size[0] > size[2] else 2
    plan.boxes.append((low, high, "round"))
    mesh.box(low, (high[0], low[1] + 0.22, high[2]), CONCRETE, WORN, 0.02, 0.95)
    middle, thin = (low + high) / 2, min(size[0], size[2]) / 2
    way = np.eye(3)[axis]
    for y in (0.55, size[1] - 0.3):
        barrel_of((middle[0], low[1] + y, middle[2]), way, size[axis] / 2 - 0.02, 0.24, PIPE, (-size[axis] / 2 + 0.07, size[axis] / 2 - 0.07))
    count = max(2, round(size[axis] / 0.62))
    for i in range(count):
        place = middle + way * ((i + 0.5) / count - 0.5) * size[axis]
        mesh.rod((place[0], low[1] + 0.5, place[2]), (place[0], high[1] - 0.3, place[2]), 0.2, METAL, GREEN if i % 2 else PIPE, 14, False)
        out = np.eye(3)[2 - axis] * (thin - 0.06)
        if i % 2 == 0:
            for sign in (-1, 1):
                wheel(np.array((place[0], low[1] + 1.35, place[2])) + out * sign, np.eye(3)[2 - axis] * sign, 0.2)
    # A plate behind it, so nobody looks or shoots through
    plate = np.eye(3)[2 - axis] * 0.03
    mesh.box(low * (1 - way) + (low + 0.05) * way + (middle - low) * np.eye(3)[2 - axis] - plate, high * (1 - way) + (high - 0.05) * way + (middle - high) * np.eye(3)[2 - axis] + plate, METAL, GREY, 0, 0.95)


def cabinets(low, high, tint=(168, 176, 168)):
    """Row of switch cabinets, doors on both long sides."""
    plan.boxes.append((low, high, "base:metal"))
    size = high - low
    axis = 0 if size[0] > size[2] else 2
    count = max(1, round(size[axis] / 0.85))
    way = np.eye(3)[axis]
    mesh.box(low, (high[0], low[1] + 0.12, high[2]), METAL, DARK, 0)
    for i in range(count):
        a, b = low + way * size[axis] * i / count, high - way * size[axis] * (count - 1 - i) / count
        mesh.box(a + (0, 0.1, 0) + way * 0.006, b - way * 0.006, METAL, shade(tint, random.uniform(0.94, 1.0)), 0.015, 0.95)
        for face in around(a, b):
            if face.axis == axis:
                continue
            c = (face.start + face.end) / 2
            half = (face.end - face.start) / 2 - 0.05
            face.box(c - half, low[1] + 0.18, c + half, high[1] - 0.08, 0, 0.025, METAL, shade(tint, 0.95), 0.008)
            face.box(c + half - 0.09, low[1] + 1.05, c + half - 0.05, low[1] + 1.25, 0.02, 0.055, METAL, BLACK, 0.004)
            for k in range(3):
                face.box(c - 0.2 + k * 0.16, high[1] - 0.42, c - 0.09 + k * 0.16, high[1] - 0.3, 0.02, 0.04, METAL, (32, 36, 36), 0)
                face.box(c - 0.17 + k * 0.16, high[1] - 0.55, c - 0.13 + k * 0.16, high[1] - 0.51, 0.02, 0.045, "led" if random.random() < 0.6 else "monitor", WHITE, 0)
            face.decal(str(random.choice(["louvre", "voltage", "switches", "gauge"])), c, low[1] + 1.55, 0.3, 0.3, out=0.028)


def filter_tank(x, z, y):
    """Round pressure filter with a manhole. Its body is made of strips."""
    turn = np.linspace(-math.pi / 2, math.pi / 2, 11)
    for a, b in zip(turn, turn[1:]):
        edge = 2.0 * math.cos((a + b) / 2)
        plan.hidden((x - edge, y, z + 2 * math.sin(a)), (x + edge, y + 3.1, z + 2 * math.sin(b)), "round")
    mesh.lathe((x, y, z), (0, 1, 0), [(0, 1.92), (0.25, 1.92), (0.25, 1.98), (2.5, 1.98), (2.85, 1.75), (3.02, 1.2), (3.1, 0.3), (3.1, 0.02)], METAL, TEAL, 40)
    for h in (0.35, 1.35, 2.35):
        mesh.lathe((x, y + h, z), (0, 1, 0), [(0, 2.03), (0.08, 2.03)], METAL, shade(TEAL, 0.72), 40)
    for a in (0.25, 1.3, 2.3, 3.4, 4.4, 5.5):
        d = np.array((math.cos(a), 0, math.sin(a)))
        mesh.lathe(np.array((x, y + 0.95, z)) + d * 1.9, d, [(0, 0.36), (0.12, 0.36), (0.12, 0.42), (0.19, 0.42)], METAL, PIPE, 20)
    mesh.tube([(x, y + 3.0, z), (x, y + 4.0, z), (x + math.copysign(5.4, x), y + 4.0, z)], 0.18, METAL, PIPE, 14, flanges=1.6)


def crates(low, high, steel=False):
    """Low cover: one or two transport boxes next to each other."""
    size = high - low
    axis = 0 if size[0] > size[2] else 2
    count = 2 if size[axis] > 2.6 else 1
    way = np.eye(3)[axis]
    plan.boxes.append((low, high, "base:metal" if steel else "base:crate"))
    for i in range(count):
        a, b = low + way * size[axis] * i / count, high - way * size[axis] * (count - 1 - i) / count
        (kit.steel_crate if steel else kit.wooden_crate)(a, b - way * 0.02 * (i < count - 1))


def screen(low, high):
    plan.solid(low, high, CONCRETE, (206, 204, 196), 0.03, 0.95)
    for face in around(low, high):
        if face.axis == 0:
            face.stripes(face.start + 0.1, face.end - 0.1, low[1] + 1.95, 0.24)
            face.dirt(face.start, face.end, low[1])


def furnish():
    for low, high in body(-12.5, -13.1, 3.0, 2.0, 0, 1.1) + body(0, -11.6, 3.5, 1.0, 0, 1.1):
        crates(low, high, abs(low[0]) > 5)
    for low, high in body(-8, -9.6, 1.6, 3.0, 0, 2.4) + body(5.6, -10.1, 3.0, 1.6, 0, 2.4):
        valve(low, high)
    for low, high in pair((-11.05, 0, -4), (-10.55, 2.4, 4)):
        screen(low, high)
    # Without these both teams would shoot into the other start from the first second.
    for low, high in pair((-0.25, 0, -10.4), (0.25, 2.6, -3.2)) + pair((-11.05, 0, -8.4), (-10.55, 2.4, -5.8)) + pair((-11.05, 0, 5.8), (-10.55, 2.4, 8.4)):
        screen(low, high)
    drain()
    # Pump hall
    y = STOREY
    for low, high in body(-12, -12.6, 3.6, 3.6, y, 2.8):
        pump(low, high)
    for low, high in body(-6, -12.1, 2.4, 1.4, y, 1.1):
        crates(low, high, True)
    for low, high in body(2, -10.9, 1.2, 3.0, y, 2.4) + body(-10.8, -2.6, 1.2, 4.0, y, 2.4):
        manifold(low, high)
    # Filter hall
    y = 2 * STOREY
    for sign in (1, -1):
        filter_tank(12.1 * sign, -12.1 * sign, y)
    for low, high in body(2.85, -11.3, 3.0, 1.4, y, 2.3):
        valve(low, high)
    for low, high in body(-10.8, -2.2, 1.2, 4.0, y, 2.4):
        manifold(low, high)
    for low, high in body(9.65, -6.5, 1.4, 2.4, y, 1.1):
        crates(low, high)
    # Control floor
    y = 3 * STOREY
    for low, high in body(-12, -12.1, 1.2, 5.0, y, 2.2) + body(-8.6, -12.1, 1.2, 5.0, y, 2.2) + body(1.5, -11.5, 1.2, 3.4, y, 2.2) + body(-10.8, -3, 1.2, 4.0, y, 2.2):
        cabinets(low, high)
    # Crane floor
    y = 4 * STOREY
    for low, high in body(3.05, -10.9, 3.5, 1.4, y, 2.2):
        valve(low, high)
    for low, high in body(11.6, -12.1, 3.0, 5.0, y, 2.4):
        container(low, high, (66, 104, 126))
    for low, high in body(9.45, -4.65, 2.2, 1.2, y, 1.1):
        crates(low, high)
    for low, high in body(-10.6, -3, 1.2, 4.0, y, 2.2):
        cabinets(low, high, (186, 160, 96))
    crane()
    roof()


def container(low, high, tint):
    """Steel container for spare parts."""
    plan.solid(low, high, "base:container", tint, 0.03, 0.95)
    for face in around(low, high):
        for y in (low[1], high[1] - 0.14):
            face.box(face.start, y, face.end, y + 0.14, -0.02, 0.05, METAL, shade(tint, 0.7), 0.01)
        for a in (face.start, face.end - 0.12):
            face.box(a, low[1], a + 0.12, high[1], -0.02, 0.05, METAL, shade(tint, 0.7), 0.01)
        face.decal("rust_1", (face.start + face.end) / 2, low[1] + 0.9, 1.2, 1.4, alpha=0.7)


def drain():
    """Bottom of the shaft: the grate of the outlet and the shut-off block in its middle."""
    low, high = plan.hidden((-1.5, 0, -1.5), (1.5, 2.5, 1.5), "base:metal")
    mesh.box(low, (1.5, 0.5, 1.5), CONCRETE, WORN, 0.04, 0.95)
    mesh.box((-1.42, 0.5, -1.42), (1.42, 2.4, 1.42), METAL, PUMP, 0.06, 0.95)
    mesh.box((-1.5, 2.28, -1.5), high, METAL, shade(PUMP, 0.8), 0.03, 0.95)
    for face in around(low, high):
        for a in (-1.35, 1.35):
            face.box(a - 0.1, 0.5, a + 0.1, 2.3, -0.1, 0.0, METAL, shade(PUMP, 0.8), 0.02)
        mesh.lathe(face.point(0, 1.35, -0.1), face.normal, [(0, 0.62), (0.06, 0.62), (0.06, 0.7), (0.1, 0.7)], METAL, PIPE, 28)
        wheel(face.point(0, 1.35, 0.03), face.normal, 0.38)
        face.decal("warning", -0.95, 1.9, 0.3, 0.3, out=-0.07)
    wheel((0, 2.52, 0), (0, 1, 0), 0.6)
    # Grate: bars in a round frame, flat on the ground
    for r, tint in ((6.9, YELLOW), (4.4, DARK)):
        mesh.lathe((0, 0, 0), (0, 1, 0), [(0, r), (0.012, r), (0.012, r - 0.14)], METAL, tint, 72, False)
    around_it = np.linspace(0, 2 * math.pi, 73)
    disc = np.concatenate([[(0, 0.006, 0)], np.stack([np.cos(around_it) * 4.3, np.full(73, 0.006), np.sin(around_it) * 4.3], 1)])
    mesh.add(METAL, disc, np.tile((0, 1, 0), (74, 1)), [[0, i, i + 1] for i in range(1, 73)], (22, 26, 28))
    for place in np.arange(-4.2, 4.21, 0.2):
        half = math.sqrt(max(4.3 ** 2 - place ** 2, 0))
        mesh.box((-half, 0.004, place - 0.03), (half, 0.014, place + 0.03), METAL, (112, 116, 116), 0, None, ("-y", "-x", "+x", "-z", "+z"))


def crane():
    """Runway beams under the roof with a trolley. Its hook hangs above the platform, out of reach."""
    y = ROOF - SLAB
    for z in (-2.4, 2.4):
        mesh.box((-9.2, y - 0.55, z - 0.15), (9.2, y - 0.5, z + 0.15), METAL, YELLOW, 0)
        mesh.box((-9.2, y - 0.5, z - 0.03), (9.2, y - 0.05, z + 0.03), METAL, YELLOW, 0)
        mesh.box((-9.2, y - 0.05, z - 0.15), (9.2, y, z + 0.15), METAL, YELLOW, 0)
    mesh.box((-0.7, y - 0.95, -2.7), (0.7, y - 0.57, 2.7), METAL, OCHRE, 0.02)
    mesh.lathe((0, y - 0.75, -0.7), (0, 0, 1), [(0, 0.3), (1.4, 0.3)], METAL, DARK, 20)
    for x in (-0.12, 0.12):
        mesh.rod((x, y - 0.9, 0), (x, 23.35, 0), 0.02, METAL, BLACK, 6)
    mesh.box((-0.24, 23.1, -0.12), (0.24, 23.4, 0.12), METAL, YELLOW, 0.03)
    mesh.tube([(0, 23.1, 0), (0, 22.98, 0), (0.14, 22.95, 0), (0.14, 23.05, 0)], 0.035, METAL, DARK, 10)


def roof():
    y = ROOF
    for low, high in body(-11.5, -12.1, 2.4, 4.0, y, 2.2) + body(12.1, -11, 4.0, 2.0, y, 2.2):
        plan.boxes.append((low, high, "base:metal"))
        mesh.box(low, (high[0], low[1] + 0.2, high[2]), CONCRETE, WORN, 0.02)
        kit.cooler(low + (0.03, 0.2, 0.03), high - (0.03, 0.12, 0.03))
        mesh.box((low[0], high[1] - 0.12, low[2]), high, METAL, GALVANIZED, 0.02, 0.95)
    for low, high in body(-3, -10.9, 3.6, 1.2, y, 1.1) + body(-13, -3, 1.2, 4.0, y, 1.1):
        # Skylight on a curb
        plan.boxes.append((low, high, "base:concrete"))
        mesh.box(low, (high[0], high[1] - 0.25, high[2]), CONCRETE, (200, 198, 192), 0.03, 0.95)
        mesh.box(low + (0.05, 0.85, 0.05), high - (0.05, 0, 0.05), METAL, (92, 108, 104), 0.02)
        mesh.sheet((low[0] + 0.12, high[1] + 0.004, high[2] - 0.12), (1, 0, 0), (0, 0, -1), high[0] - low[0] - 0.24, high[2] - low[2] - 0.24, "window", (128, 142, 148))
    for low, high in body(10.7, -3.5, 1.2, 3.6, y, 2.2):
        cabinets(low, high, (150, 158, 160))
    # Winch platform on four legs
    low, high = plan.hidden((-5, PLATFORM - 0.4, -5), (5, PLATFORM, 5), "base:metal")
    mesh.box(low + (0, 0.3, 0), high, METAL, (154, 156, 152), 0.01, 0.95)
    mesh.box(low + (0.05, 0, 0.05), high - (0.05, 0.08, 0.05), METAL, OCHRE, 0.02, 1.4)
    for x in (-4.6, 4.6):
        for z in (-4.6, 4.6):
            plan.solid((x - 0.2, y, z - 0.2), (x + 0.2, PLATFORM - 0.4, z + 0.2), METAL, OCHRE, 0.02, 1.2)
            mesh.box((x - 0.35, y, z - 0.35), (x + 0.35, y + 0.06, z + 0.35), METAL, DARK, 0.01)
    rail = (214, 176, 60)
    for turn in (1, -1):
        def put(a, b, *look):
            p, q = (np.array(a, dtype=float), np.array(b, dtype=float)) if turn > 0 else turned(a, b)
            return plan.solid(p, q, *look)

        x0, x1 = sorted((turn * -9.5, turn * -5))
        z0, z1 = sorted((turn * -4.6, turn * -2.4))
        plan.stairs(x0, z0, x1, z1, y, PLATFORM, "+x" if turn > 0 else "-x", CONCRETE, (196, 194, 188), YELLOW)
        # Breast-high plates with the way in left open
        put((-5, PLATFORM, -5), (5, PLATFORM + 1.0, -4.9), METAL, rail, 0.01, 0.95)
        put((-5, PLATFORM, -2.4), (-4.9, PLATFORM + 1.0, 4.9), METAL, rail, 0.01, 0.95)
    # The winch
    low, high = plan.hidden((-1.3, PLATFORM, -0.8), (1.3, PLATFORM + 1.5, 0.8), "round")
    mesh.box(low, (high[0], PLATFORM + 0.2, high[2]), METAL, DARK, 0.02)
    mesh.lathe((-0.75, PLATFORM + 0.8, 0), (1, 0, 0), [(0, 0.68), (0.08, 0.68), (0.08, 0.5), (1.42, 0.5), (1.42, 0.68), (1.5, 0.68)], METAL, GREEN, 28)
    for x in (-1.25, 0.8):
        mesh.box((x, PLATFORM + 0.2, -0.6), (x + 0.42, PLATFORM + 1.45, 0.6), METAL, PUMP, 0.04, 0.95)


def ceilings():
    """Beams, pipes and lamps, all above the heads."""
    for level in range(5):
        y = (level + 1) * STOREY - SLAB
        for a in (-13.2, -8.8, 8.8, 13.2):
            for low, high in (((a - 0.15, y - 0.17, -IN), (a + 0.15, y, IN)),):
                if level % 2:
                    low, high = np.array(low)[[2, 1, 0]], np.array(high)[[2, 1, 0]]
                mesh.box(low, high, STUCCO, shade(PAINT, 0.94), 0, 1.6)
        # Not above the pumps, one can climb those.
        corners = ((-8.2, -8.8), (8.2, 8.8), (11.5, -11.5), (-11.5, 11.5)) if level == 1 else ((-11, -9.6), (11, 9.6), (11, -9.6), (-11, 9.6))
        for x, z in (*corners, (0, -13.8), (0, 13.8), (-13.6, 0), (13.6, 0)):
            long = np.array((0.75, 0, 0.09)) if level % 2 == 0 else np.array((0.09, 0, 0.75))
            c = np.array((x, y - 0.75, z), dtype=float)
            mesh.box(c - long - (0.03, 0, 0.03), c + long + (0.03, 0.1, 0.03), METAL, (210, 210, 204), 0.01)
            mesh.box(c - long - (0, 0.04, 0), c + long + (0, 0.0, 0), "lamp", WHITE, 0)
            for s in (-0.6, 0.6):
                mesh.rod(c + long * s + (0, 0.1, 0), c + long * s + (0, 0.75, 0), 0.01, METAL, DARK, 5, False)
        for side in ("-x", "+x", "-z", "+z"):
            face = inside(side)
            # They end where a flight leads up along the wall.
            busy = (level % 2 == 0) == (side[1] == "z")
            for a0, a1 in ((-IN + 0.3, -FLIGHT - 0.5), (FLIGHT + 0.5, IN - 0.3)) if busy else ((-IN + 0.3, IN - 0.3),):
                kit.wall_pipes(face, a0, a1, y - 0.3, [(PIPE, GREEN, OCHRE, STEEL, RED)[level]], 0.11, 0.3, 0.2, 4.0)


def risers():
    """Mains that run through all floors: three in every corner and two free ones in the shaft."""
    for x in (-1, 1):
        for z in (-1, 1):
            plan.hidden((x * IN, 0, z * IN), (x * (IN - 0.95), ROOF - SLAB, z * (IN - 0.36)), "round")
            for i, tint in enumerate((PIPE, GREEN, OCHRE)):
                place = (x * (IN - 0.2 - i * 0.3), z * (IN - 0.19))
                mesh.rod((place[0], 0, place[1]), (place[0], ROOF - SLAB, place[1]), 0.12, METAL, tint, 12, False)
                for level in range(5):
                    for y in (0.0, 1.5, 4.45):
                        mesh.lathe((place[0], level * STOREY + y, place[1]), (0, 1, 0), [(0, 0.15), (0.08, 0.15)], METAL, shade(tint, 0.7), 12)
    for s in (1, -1):
        x, z = 4.55 * s, 4.55 * s
        plan.hidden((x - 0.3, 0, z - 0.3), (x + 0.3, ROOF - SLAB, z + 0.3), "round")
        mesh.rod((x, 0, z), (x, ROOF - SLAB, z), 0.33, METAL, PIPE, 20, False)
        for y in np.arange(0, ROOF - 1, 2.5):
            mesh.lathe((x, y, z), (0, 1, 0), [(0, 0.41), (0.12, 0.41)], METAL, shade(PIPE, 0.7), 20)
        for level in range(1, 5):
            y = level * STOREY - 0.2
            mesh.beam((x, y, z), (5.0 * s, y, 5.0 * s), 0.12, 0.12, METAL, DARK)


def fittings():
    """Flat things on the walls and paint on the floors."""
    signs = ["extinguisher", "panel", "helmet", "no_fire", "voltage", "switches", "warning", "no_entry", "gauge", "keypad"]
    for side in ("-x", "+x", "-z", "+z"):
        face = inside(side)
        for level in range(5):
            y = level * STOREY
            busy = (level % 2 == 0) == (side[1] == "z")
            for a in (-14.3, -11.4, -7.4, 7.4, 11.4, 14.3) + (() if busy else (-1.8, 1.8)):
                name = str(random.choice(signs))
                big = 0.62 if name == "panel" else 0.34
                if random.random() < 0.7:
                    face.box(a - big / 2 - 0.03, y + 1.62 - big / 2 - 0.03, a + big / 2 + 0.03, y + 1.62 + big / 2 + 0.03, 0, 0.03, METAL, (226, 226, 218), 0.004)
                    face.decal(name, a, y + 1.62, big, big, out=0.034)
            for a in (-8.2, 8.2):
                face.box(a - 0.24, y + 0.95, a + 0.24, y + 1.65, 0, 0.13, METAL, (158, 168, 162), 0.012)
                face.box(a - 0.2, y + 1.0, a + 0.2, y + 1.6, 0.12, 0.14, METAL, (176, 184, 178), 0.006)
                face.tube([(a, y + 1.65, 0.06), (a, y + 4.05, 0.06)], 0.018, DARK, sides=5)
            for a0, a1 in ((-IN + 1, -FLIGHT - 0.5), (FLIGHT + 0.5, IN - 1)) if busy else ((-IN + 1, IN - 1),):
                kit.cable_tray(face, a0, a1, y + 4.02, 0.02, 3)
            for a0, a1 in ((-IN, -FLIGHT - 0.3), (FLIGHT + 0.3, IN)):
                face.dirt(a0, a1, y, 0.5, 0.5, 0.016)
            for a in np.arange(-15.5, 16, 3.1):
                if random.random() < 0.45:
                    face.decal(str(random.choice(["leak_1", "leak_2", "rust_1"])), a + random.uniform(-0.8, 0.8), y + 3.35, 0.7, 1.7, alpha=random.uniform(0.35, 0.7), out=0.016)
    # Paint comes off where it got wet.
    for side in ("-x", "+x", "-z", "+z"):
        for level in range(5):
            for _ in range(4):
                inside(side).decal(str(random.choice(["loss_1", "loss_2", "loss_3", "streak_1", "streak_2"])), random.uniform(-15, 15), level * STOREY + random.uniform(2.6, 3.9), 1.1, 0.9, (226, 220, 204), 0.8, 0.015, sheet="wear")
    for level in range(5):
        y = level * STOREY
        # Way around the shaft
        for r in (8.05,):
            around_it = np.linspace(0, 2 * math.pi, 73)
            rows = [np.stack([np.cos(around_it) * d, np.full(73, y + 0.006), np.sin(around_it) * d], 1) for d in (r, r + 0.12)]
            mesh.add(METAL, np.concatenate(rows), np.tile((0, 1, 0), (146, 1)), quads(np.arange(146).reshape(2, 73)), (206, 164, 48))
    for s, letter in ((-1, "a"), (1, "b")):
        kit.frame_lines(min(s * 11.5, s * 17.3), -4.2, max(s * 11.5, s * 17.3), 4.2, 0.12, (216, 90, 60) if s < 0 else (80, 130, 200), 0)


def wear():
    time = Weather(plan.boxes, plan.size)
    time.dirt((228, 226, 214), 0.5, 0.6, 0.5)
    time.scatter("blotch", 40, (1.6, 3.4), (206, 206, 192), 0.55)
    time.scatter("crackle", 16, (1.2, 2.4), alpha=0.5)
    time.scatter("damp", 26, (1.4, 3.0), alpha=0.6)
    time.scatter("litter", 10, (0.9, 1.5), alpha=0.8)
    for level in range(5):
        for _ in range(9):
            x, z = random.uniform(-16, 16), random.uniform(-16, 16)
            if math.hypot(x, z) > 9 and not any(low[0] - 1 < x < high[0] + 1 and low[2] - 1 < z < high[2] + 1 and low[1] < level * STOREY + 0.5 < high[1] + 0.4 for low, high, _ in plan.boxes):
                ground(str(random.choice(["oil", "grime", "puddle", "scuffs", "crack"])), x, z, 1.6, 1.6, random.uniform(0, 360), level * STOREY, alpha=0.6)


def places():
    """Where the loose decoration may stand. decor.py chooses what fits."""
    spots = {
        0: [(-17.3, -9), (-17.3, -13), (-9, -17.3), (-14, -17.3), (8, -17.3), (13, -17.3), (17.3, -8), (-1, -9.6), (-14.5, 7.6), (4.9, -13.4)],
        1: [(-17.3, -9), (-13.5, -17.3), (-8.4, -17.3), (17.3, -12.5), (12, -17.3), (17.3, -9.4), (9, -10), (-13.2, -6.2), (12.6, -7.9), (6.4, -17.3), (10.4, -8.8)],
        2: [(-17.3, -11), (-12, -17.3), (-9.5, -17.3), (-17.3, -14), (-9, -11.4), (-11.5, -9), (8, -17.3), (17.3, -7), (-17.3, -7), (6.6, -13), (-7.7, -12)],
        3: [(17.3, -11), (12, -17.3), (15, -17.3), (17.3, -14), (9, -11.5), (11, -9), (-6, -17.3), (-17.3, -8), (17.3, -7), (6, -17.3), (7.6, -13)],
        4: [(-17.3, -11), (-12, -17.3), (-9.5, -17.3), (-17.3, -14), (-9, -11.4), (-11.5, -9), (8, -17.3), (17.3, -8), (-17.3, -7), (6.6, -17.3), (-7.7, -12)],
        5: [(-17.3, -9), (-14, -17.3), (-7, -17.3), (8, -17.3), (14, -17.3), (17.3, -8), (-9.4, -14), (9.2, -11), (4, -8.6)],
    }
    for level, row in spots.items():
        for x, z in row:
            for s in (1, -1):
                plan.decor(x * s, level * STOREY, z * s, 0, "group")


def marks():
    """Where everybody starts, what the modes need, and where to look for a fight on every floor."""
    for i in range(4):
        for k in range(3):
            plan.spawn(-16.6 + k * 1.9, -3.3 + i * 2.2, 270, "attack")
            plan.spawn(16.6 - k * 1.9, 3.3 - i * 2.2, 90, "defend")
    for level, places in ((1, ((-15, -7), (-5, -15.4), (11, -11))), (2, ((-11, -11), (14, -7.5), (5.6, -9.6))), (3, ((11, -11), (-15.6, -7), (-5, -9.6))), (4, ((-11, -11), (7.8, -14), (14.6, -6.6)))):
        for x, z in places:
            for s in (1, -1):
                plan.spawn(x * s, z * s, round(math.degrees(math.atan2(x * s, z * s))) % 360, "later", level * STOREY)
    for x, z in ((-15, -15), (15.4, -15.4), (-7.5, -8.5), (14.6, -4)):
        for s in (1, -1):
            plan.spawn(x * s, z * s, round(math.degrees(math.atan2(x * s, z * s))) % 360, "later", ROOF)
    for s in (1, -1):
        plan.spawn(-3 * s, 3 * s, 315 if s > 0 else 135, "later", PLATFORM)
    plan.zone("site_a", (-12.8, STOREY + 1, 3.4), (5, 2.2, 6))
    plan.zone("site_b", (12.8, STOREY + 1, 5.4), (5, 2.2, 5))
    plan.zone("buy_attack", (-14.4, 1.5, 0), (6.4, 3, 9))
    plan.zone("buy_defend", (14.4, 1.5, 0), (6.4, 3, 9))
    for x, y, z in ((0, STOREY, 0), (0, 2 * STOREY, 0), (0, 3 * STOREY, 0), (0, 4 * STOREY, 0), (0, PLATFORM, 2.5)):
        plan.zone("hill", (x, y + 1, z), (4, 2, 4))


def surroundings():
    """A lake between wooded slopes, and the dam that holds it."""
    mesh.group = "far"
    # The tower itself stays dry inside, so the lake is laid around it.
    for x0, z0, x1, z1 in ((-420, -420, 420, -17.9), (-420, 17.9, 420, 420), (-420, -17.9, -17.9, 17.9), (17.9, -17.9, 420, 17.9)):
        water(x0, z0, x1, z1, LAKE, 60)
        mesh.sheet((x0, LAKE - 3, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, "far", (38, 72, 74), 120)
    meadow, wood, rock = (118, 128, 78), (62, 82, 54), (150, 146, 134)

    def height(x, z, r):
        shore = np.clip((r - 105 - 26 * fractal(x, z, 90, 81, 3)) / 240, -0.2, 1)
        return LAKE + shore * 95 + np.clip(shore * 4, 0, 1) * (16 * fractal(x, z, 70, 82, 5))

    def color(x, z, y, slope):
        base = mix(meadow, wood, 0.75 + 0.9 * fractal(x, z, 40, 83, 4))
        base = mix(base, rock, np.clip(slope * 2.6 - 0.45, 0, 0.8))
        base = mix(base, (168, 158, 134), np.clip(1.5 - np.abs(y - LAKE - 0.6) * 0.8, 0, 1))
        return base * (1 + 0.1 * fractal(x, z, 7, 84, 3))[..., None]

    landscape((70, 70), 520, height, color, 170, 44, 1.4)
    trees = []
    for _ in range(9000):
        turn, far = random.uniform(0, 2 * math.pi), random.uniform(95, 330)
        x, z = np.array([math.cos(turn) * far]), np.array([math.sin(turn) * far])
        y = height(x, z, np.array([far]))[0]
        if len(trees) < 420 and y > LAKE + 1.5 and fractal(x, z, 40, 83, 4)[0] > -0.35:
            trees.append((x[0], y - 0.3, z[0], random.uniform(6, 13)))
    edges.thin_far_trees(trees, [(58, 80, 50), (74, 94, 56), (50, 72, 48), (88, 100, 58)], random, 0.7)
    # The dam in the south, with its road and a footbridge to the tower
    mesh.box((-190, LAKE - 6, 76), (190, ROOF - 0.6, 84), CONCRETE, (196, 194, 186), 0, 12)
    for z in (76.2, 83.6):
        mesh.box((-190, ROOF - 0.6, z), (190, ROOF + 0.5, z + 0.3), CONCRETE, (186, 184, 176), 0, 12)
    for x in range(-180, 181, 20):
        mesh.box((x - 1.4, LAKE - 6, 74.6), (x + 1.4, ROOF - 0.6, 76.1), CONCRETE, (178, 176, 168), 0, 6)
    mesh.box((-1.6, ROOF - 0.5, 18.1), (1.6, ROOF - 0.1, 76.2), CONCRETE, (190, 188, 180), 0, 6)
    for x in (-1.6, 1.5):
        kit.railing([(x + 0.05, 18.3), (x + 0.05, 76)], ROOF - 0.1, 4)
    for z in (38, 57):
        mesh.box((-1.2, LAKE - 6, z - 0.6), (1.2, ROOF - 0.5, z + 0.6), CONCRETE, (178, 176, 168), 0, 6)
    mesh.group = "map"


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    mesh.weld = True
    plan.floors = [0, 5, 10, 15, 20, 25, 28]
    plan.water = {"start": -0.4, "steps": [4.6, 9.6, 14.6, 19.6, 24.6], "last": 26.4}
    plan.materials["daylight"] = {"pbrMetallicRoughness": {"baseColorFactor": [0.62, 0.72, 0.72, 1], "metallicFactor": 0, "roughnessFactor": 0.25}, "emissiveFactor": [0.72, 0.86, 0.9], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 0.75}}}
    plan.ground([(-18, -18, 18, 18, 0, CONCRETE, RAW)])
    shell()
    for level in range(1, 6):
        floor(level)
    for level in range(5):
        stair(level)
        if level:
            bridge(level)
    rooms()
    furnish()
    ceilings()
    risers()
    marks()
    fittings()
    places()
    wear()
    plan.joints()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    surroundings()
    plan.finish(folder, rays, large=1.5, narrow=5.0, amount=0.0, high=0.0, dark=0.62)


if __name__ == "__main__":
    main()
