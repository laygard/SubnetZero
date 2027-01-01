"""Parts of the map "Skigebiet": snow that lies on everything, alpine houses, slopes, a cable car, a snow groomer, firewood and trees in winter."""
import math
import os

import numpy as np

import map_kit as kit
from freight_yard_parts import cuts, glazing
from geometry import quads, unit
from houses import glass_window
from map_kit import CONCRETE, DARK, GALVANIZED, METAL, WHITE, Face, around, mesh, random, shade
from leaf_sheet import window
from map_scenery import RUBBLE, STUCCO
from plants import BARE, conifer, own_numbers, tree

SNOW, TRODDEN, ROAD, TIMBER, TILES = "base:snow", "base:snow_trodden", "base:snow_road", "base:timber", "base:tiles"
FRESH = (244, 247, 252)
DARK_WOOD, BROWN, HONEY, GREY_WOOD = (150, 124, 104), (214, 184, 156), (255, 226, 188), (196, 196, 190)
CREAM, WARM, STONE = (240, 232, 214), (232, 214, 184), (206, 202, 196)
RED, GREEN, BLUE = (150, 46, 38), (62, 92, 74), (62, 88, 118)
SHUTTERS = (RED, GREEN, (92, 62, 44), BLUE)


# ---------- Snow ----------

def blanket(points, tint=FRESH, material=SNOW):
    """Smooth surface through a grid of points, seen from above."""
    points = np.asarray(points, dtype=float)
    normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    normal *= np.where(normal[..., 1:2] < 0, -1, 1)
    mesh.add(material, points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(points.shape[0] * points.shape[1]).reshape(points.shape[:2])), tint)


def cushion(x0, z0, x1, z1, y, high=0.1, over=0.03, step=0.5):
    """Snow that lies on something, with round edges that hang over a little."""
    wide, deep = x1 - x0 + 2 * over, z1 - z0 + 2 * over
    round_ = min(high * 1.1, wide / 3, deep / 3)

    def marks(length):
        inner = np.linspace(round_, length - round_, max(2, round((length - 2 * round_) / step) + 1))
        return np.concatenate([[0, 0, round_ * 0.3], inner, [length - round_ * 0.3, length, length]])

    a, b = marks(wide), marks(deep)
    x, z = np.meshgrid(a, b, indexing="ij")
    edge = np.minimum(np.minimum(x, wide - x), np.minimum(z, deep - z)) / max(round_, 1e-6)
    rise = np.sqrt(np.clip(1 - (1 - np.clip(edge, 0, 1)) ** 2, 0, 1))
    places = np.stack([x + x0 - over, np.zeros_like(x), z + z0 - over], -1)
    bumps = kit.soft_noise(places.reshape(-1, 3) + (0, y, 0), 0.9, 71).reshape(x.shape)
    up = y + high * (0.35 + 0.65 * rise) * (1 + 0.16 * bumps * np.clip(edge, 0, 1))
    outer = np.zeros(x.shape, dtype=bool)
    outer[0], outer[-1], outer[:, 0], outer[:, -1] = True, True, True, True
    places[..., 1] = np.where(outer, y - 0.02, up)
    blanket(places)


def bank(plan, x0, z0, x1, z1, y, high):
    """Heap of snow beside a cleared way: as hard as a wall."""
    plan.hidden((x0, y, z0), (x1, y + high, z1), "rim")
    inset = 0.1
    along = x1 - x0 > z1 - z0
    a = np.linspace(x0 - 0.05, x1 + 0.05, max(6, round((x1 - x0) / 0.22)))
    b = np.linspace(z0 - 0.05, z1 + 0.05, max(6, round((z1 - z0) / 0.22)))
    x, z = np.meshgrid(a, b, indexing="ij")
    edge = np.minimum(np.minimum(x - a[0], a[-1] - x), np.minimum(z - b[0], b[-1] - z))
    lumps = kit.soft_noise(np.stack([x, np.full_like(x, y), z], -1).reshape(-1, 3), 0.55, 72).reshape(x.shape)
    up = high * np.sqrt(np.clip(edge / inset, 0, 1)) * (1 + 0.04 * lumps)
    middle = np.array(((x0 + x1) / 2, 0, (z0 + z1) / 2))
    pull = 1 + 0.07 * lumps
    points = np.stack([middle[0] + (x - middle[0]) * (pull if not along else 1), y - 0.03 + up, middle[2] + (z - middle[2]) * (pull if along else 1)], -1)
    blanket(points, shade(FRESH, 0.97))


def slope(plan, x0, z0, x1, z1, bottom, top, towards, material=SNOW, tint=FRESH):
    """Hillside: many low steps for the feet, one smooth surface for the eyes."""
    count = round((top - bottom) / 0.1)
    axis, sign = {"x": 0, "z": 2}[towards[1]], 1 if towards[0] == "+" else -1
    a0, a1 = (x0, x1) if axis == 0 else (z0, z1)
    run = (a1 - a0) / count
    for i in range(count):
        y = bottom + (top - bottom) * (i + 1) / count
        p, q = (a0 + run * i, a1) if sign > 0 else (a0, a1 - run * i)
        low, high = ((p, bottom - 0.05, z0), (q, y, z1)) if axis == 0 else ((x0, bottom - 0.05, p), (x1, y, q))
        plan.boxes.append((np.array(low, dtype=float), np.array(high, dtype=float), "rim"))
    a = np.linspace(x0, x1, max(2, round((x1 - x0) / 0.7) + 1))
    b = np.linspace(z0, z1, max(2, round((z1 - z0) / 0.5) + 1))
    # It runs into the snow in front of it and behind it, so that no edge is left.
    longer = (lambda way: np.concatenate([[way[0] - 0.5, way[0] - 0.2], way, [way[-1] + 0.2, way[-1] + 0.5]]))
    x, z = np.meshgrid(longer(a) if axis == 0 else a, b if axis == 0 else longer(b), indexing="ij")
    share = ((x if axis == 0 else z) - a0) / (a1 - a0)
    share = share if sign > 0 else 1 - share
    # A soft bend at both ends
    over = np.maximum(np.maximum(share - 1, -share), 0) * (a1 - a0)
    share = np.clip(share, 0, 1)
    y = bottom + (top - bottom) * share + 0.05 * np.sin(np.pi * share) + 0.03 - 0.1 * over
    blanket(np.stack([x, y, z], -1), tint, material)


# Rooms one can walk in, up to their eaves: x0, z0, x1, z1, height
ROOMS = [(-26, -12, -6, 10, 9.0), (-2, -8, 8, 6, 7.0), (13, -22.4, 27.4, -9, 8.6)]


def keep_out(pieces, x0, z0, x1, z1):
    """Eaves of a house that touches a room would come through its wall. What does is pushed back into the wall."""
    for low_x, low_z, high_x, high_z, top in ROOMS:
        if (low_x, low_z) == (x0, z0) or (high_x, high_z) == (x1, z1):
            continue
        for piece in pieces:
            place = piece["positions"]
            inside = (place[:, 0] > low_x) & (place[:, 0] < high_x) & (place[:, 2] > low_z) & (place[:, 2] < high_z) & (place[:, 1] < top + 0.6)
            # To the wall that this house stands at
            gaps = {(0, low_x): x1 - low_x, (0, high_x): high_x - x0, (2, low_z): z1 - low_z, (2, high_z): high_z - z0}
            axis, wall = min(gaps, key=lambda side: abs(gaps[side]))
            place[inside, axis] = wall + (0.1 if wall in (low_x, low_z) else -0.1)


def snow_roof(x0, z0, x1, z1, y, along, rise=0.34, over=0.7, deep=0.32, wall=TIMBER, wall_tint=BROWN, boards=BROWN, icicles=True):
    """Pitched roof with wide eaves under a thick layer of snow. y: upper edge of the walls."""
    rng, before = own_numbers(x0 + x1, z0 + z1, 21), len(mesh.pieces)
    s0, s1, a0, a1 = (z0, z1, x0, x1) if along == "x" else (x0, x1, z0, z1)
    middle, half = (s0 + s1) / 2, (s1 - s0) / 2
    ridge = y + half * rise

    def at(a, h, s):
        return np.array((a, h, s) if along == "x" else (s, h, a), dtype=float)

    way = at(1, 0, 0)
    for a, side in ((a0, -1), (a1, 1)):
        mesh.add(wall, [at(a, y - 0.02, s0), at(a, y - 0.02, s1), at(a, ridge + 0.02, middle)], [way * side] * 3, [[0, 1, 2]], wall_tint)
    low = y - over * rise
    for side in (-1, 1):
        normal = unit(at(0, 1, side * rise))
        eave = middle + side * (half + over)
        corners = [at(a0 - over, low, eave), at(a1 + over, low, eave), at(a1 + over, ridge, middle), at(a0 - over, ridge, middle)]
        # Boards below, a beam along the eaves and one below the edge of each gable
        mesh.add(TIMBER, corners, [-normal] * 4, [[0, 1, 2], [0, 2, 3]], boards)
        mesh.beam(corners[0] + (0, 0.06, 0), corners[1] + (0, 0.06, 0), 0.05, 0.2, TIMBER, shade(boards, 0.72))
        for p, q in ((corners[0], corners[3]), (corners[1], corners[2])):
            mesh.beam(p + (0, 0.03, 0), q + (0, 0.03, 0), 0.06, 0.24, TIMBER, shade(boards, 0.66))
        # Rafters under the eaves
        for a in np.arange(a0 + 0.1, a1, 1.1):
            p, q = at(a, y - 0.02, middle + side * half), at(a, low - 0.02, eave - side * 0.08)
            mesh.beam(p, q, 0.1, 0.12, TIMBER, shade(boards, 0.8))
    # The snow: a round edge at the eaves, a round top at the ridge
    span = half + over + 0.1
    across = np.concatenate([[-1.0, -1.0, -0.985, -0.95], np.linspace(-0.88, 0.88, max(5, 2 * round(span / 1.1) + 1)), [0.95, 0.985, 1.0, 1.0]]) * span
    lift = np.interp(np.abs(across) / span, [0, 0.95, 0.985, 1.0], [1.0, 1.0, 0.78, 0.35])
    lift[[0, -1]] = -0.03
    lengths = np.concatenate([[a0 - over - 0.08] * 2, [a0 - over - 0.03, a0 - over + 0.12], np.linspace(a0 - over + 0.9, a1 + over - 0.9, max(2, round((a1 - a0) / 1.3))), [a1 + over - 0.12, a1 + over + 0.03], [a1 + over + 0.08] * 2])
    ends = np.array([-0.03, 0.35, 0.78] + [1.0] * (len(lengths) - 6) + [0.78, 0.35, -0.03])
    grid = np.zeros((len(lengths), len(across), 3))
    for i, a in enumerate(lengths):
        for k, s in enumerate(across):
            slant = ridge - np.sqrt(s * s + 0.12) * rise + 0.12
            thick = deep * (1 + 0.25 * math.sin(a * 0.9 + s * 0.7) * 0.5)
            grid[i, k] = at(a, max(slant, low) + thick * min(lift[k], ends[i]) + 0.05, middle + s)
    blanket(grid)
    if icicles:
        for side in (-1, 1):
            for a in np.arange(a0 - over + 0.2, a1 + over - 0.2, 0.34):
                if rng.random() < 0.55:
                    place = at(a + rng.uniform(-0.12, 0.12), low + 0.05, middle + side * (half + over + 0.03))
                    long = rng.uniform(0.12, 0.55)
                    mesh.lathe(place, (0, -1, 0), [(0, 0.028), (long * 0.5, 0.017), (long, 0.002)], "base:ice", WHITE, 5, False, exact=True)
    keep_out(mesh.pieces[before:], x0, z0, x1, z1)
    return ridge


def chimney(x, z, foot, top, tint=STONE):
    mesh.box((x - 0.42, foot, z - 0.36), (x + 0.42, top, z + 0.36), RUBBLE, tint, 0, None, ("-y",))
    mesh.box((x - 0.5, top, z - 0.44), (x + 0.5, top + 0.1, z + 0.44), CONCRETE, (150, 146, 140), 0)
    for a, b in ((-0.38, -0.34), (0.34, -0.34), (-0.38, 0.3), (0.34, 0.3)):
        mesh.box((x + a, top + 0.1, z + b), (x + a + 0.05, top + 0.45, z + b + 0.05), METAL, DARK, 0)
    cushion(x - 0.52, z - 0.46, x + 0.52, z + 0.46, top + 0.45, 0.16)


# ---------- Walls ----------

def frame(face, a, b, y0, y1, tint, wide=0.13, foot=False):
    """Frame of timber around an opening."""
    for p, q in ((a - wide, a), (b, b + wide)):
        if p >= face.start - 0.01 and q <= face.end + 0.01:
            face.box(p, y0, q, y1, -0.04, 0.05, TIMBER, tint, 0)
    face.box(max(a - wide, face.start), y1, min(b + wide, face.end), y1 + 0.16, -0.04, 0.06, TIMBER, shade(tint, 0.9), 0)
    if foot:
        face.box(max(a - wide, face.start), y0 - 0.08, min(b + wide, face.end), y0, -0.04, 0.09, TIMBER, shade(tint, 0.9), 0)


def large_pane(axis, plane, a0, a1, y0, y1):
    """One sheet of glass in a narrow frame. When it is broken, the opening is free."""
    def at(a, y, out=0.0):
        return np.array((a, y, plane + out) if axis == 0 else (plane + out, y, a), dtype=float)

    for a, c, b, d in ((a0, y0, a0 + 0.07, y1), (a1 - 0.07, y0, a1, y1), (a0, y0, a1, y0 + 0.07), (a0, y1 - 0.07, a1, y1)):
        mesh.box(at(a, c, -0.035), at(b, d, 0.035), TIMBER, (232, 228, 218), 0)
    points, normal = [at(a0 + 0.07, y0 + 0.07), at(a1 - 0.07, y0 + 0.07), at(a1 - 0.07, y1 - 0.07), at(a0 + 0.07, y1 - 0.07)], np.array((0, 0, 1.0) if axis == 0 else (1.0, 0, 0))
    for side in (1, -1):
        mesh.add("pane", points, [normal * side] * 4, [[0, 1, 2], [0, 2, 3]], WHITE)


def shell(plan, x0, z0, x1, z1, y0, y1, openings=(), skins=None, material=STUCCO, tint=CREAM, wood=DARK_WOOD, snow=True, closed=(), pane=(0.8, 0.75)):
    """Wall with openings (from, to, bottom, top), heights from y0. What starts above the ground is a window with glass.

    skins: side -> [(bottom, top, material, tint)] with heights from y0, laid in front of the plaster.
    closed: windows out of reach, that nobody can get through.
    """
    holes = [*openings, *closed]
    plan.wall(x0, z0, x1, z1, y0, y1, material, tint, holes, 0, 2.0)
    low, top = np.array((x0, y0, z0), dtype=float), np.array((x1, y1, z1), dtype=float)
    axis = 0 if x1 - x0 > z1 - z0 else 2
    middle = (z0 + z1) / 2 if axis == 0 else (x0 + x1) / 2
    for face in around(low, top):
        if face.along != axis:
            continue
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        for bottom, upper, stuff, tone in (skins or {}).get(name, ()):
            for a, b, c, d in cuts(face.start, face.end, y0 + bottom, y0 + upper, [(h[0], h[1], y0 + h[2], y0 + h[3]) for h in holes]):
                face.flat(a, c, b, d, 0.014, stuff, tone, 2.0)
        for a, b, c, d in holes:
            frame(face, a, b, y0 + c, y0 + d, wood, foot=c > 0.1)
    for a, b, c, d in holes:
        if (a, b, c, d) in closed:
            glazing(axis, middle, a, b, y0 + c, y0 + d, *pane, 0.0)
        elif c > 0.5:
            large_pane(axis, middle, a, b, y0 + c, y0 + d)
    for a, b, c, d in closed:
        plan.hidden(*(((a, y0 + c, middle - 0.03), (b, y0 + d, middle + 0.03)) if axis == 0 else ((middle - 0.03, y0 + c, a), (middle + 0.03, y0 + d, b))), "canopy")
    if snow:
        cushion(x0, z0, x1, z1, y1, 0.16, 0.05, 1.2)


def timber_skin(low, high, tint=BROWN):
    """Logs or boards from one height to another, for shell()."""
    return low, high, TIMBER, tint


def beams(x0, z0, x1, z1, y, along, gap=2.4, wide=0.2, high=0.3, tint=DARK_WOOD):
    """Row of beams below a ceiling."""
    a0, a1 = (z0, z1) if along == "x" else (x0, x1)
    count = max(1, round((a1 - a0) / gap))
    for i in range(count):
        a = a0 + (a1 - a0) * (i + 0.5) / count
        low, top = ((x0, y - high, a - wide / 2), (x1, y, a + wide / 2)) if along == "x" else ((a - wide / 2, y - high, z0), (a + wide / 2, y, z1))
        mesh.box(low, top, TIMBER, tint, 0, None, ("+y",))


def balcony(face, a0, a1, y, deep=0.95, tint=BROWN):
    """Balcony of timber, out of reach."""
    face.box(a0, y - 0.16, a1, y, -0.02, deep, TIMBER, shade(tint, 0.8), 0, 3)
    count = round((a1 - a0) / 0.24)
    for i in range(count):
        a = a0 + (a1 - a0) * (i + 0.5) / count
        face.box(a - 0.095, y + 0.02, a + 0.095, y + 0.86, deep - 0.06, deep - 0.03, TIMBER, shade(tint, random.uniform(0.86, 1.06)), 0)
    for edge in (a0, a1 - 0.05):
        face.box(edge, y + 0.02, edge + 0.05, y + 0.86, 0, deep - 0.06, TIMBER, tint, 0)
    face.box(a0 - 0.04, y + 0.86, a1 + 0.04, y + 0.94, deep - 0.12, deep + 0.03, TIMBER, shade(tint, 0.7), 0)
    p, q = face.point(a0, 0, deep - 0.12), face.point(a1, 0, deep + 0.03)
    cushion(min(p[0], q[0]), min(p[2], q[2]), max(p[0], q[0]), max(p[2], q[2]), y + 0.94, 0.09, 0.02)
    for a in np.linspace(a0 + 0.15, a1 - 0.15, max(2, round((a1 - a0) / 2.2))):
        p, q = face.point(a, y - 0.24, 0.0), face.point(a, y - 0.24, deep - 0.1)
        mesh.beam(p, q, 0.12, 0.12, TIMBER, shade(tint, 0.7))


def entrance(face, a, y, tint, width=1.05, height=2.1):
    """Wooden door with a small window and a lamp above."""
    frame(face, a - width / 2, a + width / 2, y, y + height, DARK_WOOD)
    face.box(a - width / 2, y, a + width / 2, y + height, 0, 0.03, TIMBER, tint, 0)
    for p in np.linspace(a - width / 2, a + width / 2, 7)[1:-1]:
        face.box(p - 0.008, y + 0.05, p + 0.008, y + height - 0.05, 0.03, 0.034, TIMBER, shade(tint, 0.5), 0)
    face.flat(a - 0.22, y + 1.35, a + 0.22, y + 1.85, 0.037, "window", (46, 44, 40))
    face.box(a + width * 0.36, y + 0.98, a + width * 0.36 + 0.03, y + 1.16, 0.03, 0.09, METAL, DARK, 0)
    kit.wall_lamp(face, a, y + height + 0.5, 0.1, 0.34)


def chalet(plan, x0, z0, x1, z1, y0, y1, ground, shutters=None, along=None, tint=CREAM, stone=2.5, porch=(), look="mixed", roof=True, icicles=True, doors=(), boards=BROWN, balconies=()):
    """Closed house: field stone below, plaster in the middle, timber above. ground: height of the ground in front of each side,
    or None for a side that nobody sees. doors and balconies: (side, place) and (side, from, to, height)."""
    rng = own_numbers(x0 + x1, z0 + z1, 22)
    shutters = shutters or SHUTTERS[int(rng.integers(0, 4))]
    along = along or ("x" if x1 - x0 >= z1 - z0 else "z")
    low, high = plan.hidden((x0, y0 - 0.5, z0), (x1, y1, z1), STUCCO)
    base = min((v for v in ground.values() if v is not None), default=y0)
    upper = min(y1, max(base + stone + 2.4, y1 - 2.2)) if look == "mixed" else base + stone
    # The storeys stand on each other, so all windows lie equally deep
    parts = [(y0 - 0.02, base + stone, RUBBLE, STONE), (base + stone, upper, STUCCO, tint), (upper, y1, TIMBER, boards)]
    for bottom, top, stuff, tone in parts:
        if top - bottom > 0.01:
            mesh.box((x0, bottom, z0), (x1, top, z1), stuff, tone, 0, 2.2, ("-y", "+y") if top < y1 else ("-y",))
    for face in around(low, high):
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        foot = ground.get(name)
        if foot is None:
            continue
        a0, a1 = face.start, face.end
        if look == "mixed":
            face.box(a0 - 0.05, upper - 0.12, a1 + 0.05, upper + 0.04, 0, 0.1, TIMBER, shade(boards, 0.7), 0)
        taken = [(a - 0.9, a + 0.9, foot, foot + 2.7) for side, a in doors if side == name]
        for side, a in doors:
            if side == name:
                entrance(face, a, foot, shade(boards, 1.1))
        for side, p, q, y in balconies:
            if side == name:
                balcony(face, p, q, y, tint=shade(boards, 1.1))
        count = max(1, round((a1 - a0 - 0.6) / 2.5))
        level = foot + 1.0
        while level + 1.25 < y1 - 0.15 and a1 - a0 > 1.7:
            side = Face(low + 0.003, high - 0.003, name)
            for i in range(count):
                a = a0 + (a1 - a0) * (i + 0.5) / count
                if any(p < a + 0.6 and q > a - 0.6 and c < level + 1.2 and d > level for p, q, c, d in taken):
                    continue
                if level < foot + 1.5 and rng.random() < 0.25:
                    continue
                glass_window(side, a, level, 0.95, 1.2, rng, True, False, (232, 226, 214), shade(DARK_WOOD, 1.1), shutters if (a1 - a0) / count > 2.0 else None)
                if rng.random() < 0.8:
                    p, q = side.point(a - 0.55, 0, 0.0), side.point(a + 0.55, 0, 0.12)
                    cushion(min(p[0], q[0]), min(p[2], q[2]), max(p[0], q[0]), max(p[2], q[2]), level, 0.07, 0.0)
                if rng.random() < 0.16:
                    side.flat(a - 0.42, level + 0.06, a + 0.42, level + 1.14, 0.02, "lamp", (150, 128, 96))
            level += 2.75
    if roof:
        ridge = snow_roof(x0, z0, x1, z1, y1, along, wall_tint=boards, boards=shade(boards, 0.95), icicles=icicles)
        half = (z1 - z0 if along == "x" else x1 - x0) / 2
        if half > 2:
            t, off = rng.uniform(0.25, 0.75), rng.uniform(0.4, 0.6) * half
            place = (x0 + (x1 - x0) * t, (z0 + z1) / 2 - off) if along == "x" else ((x0 + x1) / 2 - off, z0 + (z1 - z0) * t)
            chimney(*place, ridge - off * 0.34 - 0.5, ridge + 0.5)
        return ridge
    return y1


# ---------- Things that give cover ----------

def firewood(plan, x0, z0, x1, z1, y, high, roofed=False):
    """Stack of split logs under snow."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), "base:cover")
    along = 0 if x1 - x0 > z1 - z0 else 2
    ends = [Face(low, top, s) for s in (("-z", "+z") if along == 0 else ("-x", "+x"))]
    mesh.box(low + 0.04, top - 0.06, TIMBER, (120, 100, 84), 0, None, ("-y",))
    for face in ends:
        rows = round((high - 0.06) / 0.165)
        for j in range(rows):
            level = y + 0.08 + j * (high - 0.12) / rows
            count = round((face.end - face.start - 0.1) / 0.18)
            for i in range(count):
                a = face.start + 0.12 + (i + 0.5 * (j % 2)) * (face.end - face.start - 0.2) / count
                r = random.uniform(0.07, 0.092)
                if a + r > face.end:
                    continue
                middle = face.point(a, level + random.uniform(-0.01, 0.01), random.uniform(-0.05, 0.03))
                tone = shade((255, 232, 196), random.uniform(0.78, 1.08))
                turn = np.linspace(0, 2 * math.pi, 7)[:-1] + random.uniform(0, 1)
                ring = np.array([middle + face.right * math.cos(t) * r + np.array((0, math.sin(t) * r, 0)) for t in turn])
                mesh.add(TIMBER, ring, [face.normal] * 6, [[0, k, k + 1] for k in range(1, 5)], tone)
                back = ring - face.normal * 0.14
                rays = np.array([face.right * math.cos(t) + np.array((0, math.sin(t), 0)) for t in turn])
                mesh.add(TIMBER, np.concatenate([ring, back]), np.concatenate([rays, rays]), quads(np.array([[*range(6), 0], [*range(6, 12), 6]])), (150, 128, 108))
    for side in ("-x", "+x") if along == 0 else ("-z", "+z"):
        face = Face(low, top, side)
        for p in (face.start + 0.03, face.end - 0.13):
            face.box(p, y, p + 0.1, y + high + (0.0 if not roofed else 0.0), -0.1, 0.0, TIMBER, GREY_WOOD, 0)
        for level in np.arange(y + 0.25, y + high - 0.1, 0.3):
            face.box(face.start + 0.02, level, face.end - 0.02, level + 0.14, -0.05, -0.01, TIMBER, shade(GREY_WOOD, random.uniform(0.85, 1.05)), 0)
    cushion(x0, z0, x1, z1, y + high - 0.07, 0.16, 0.06)


def logs(plan, x0, z0, x1, z1, y, high):
    """Trunks from the forest, stacked between stakes."""
    plan.hidden((x0, y, z0), (x1, y + high, z1), "canopy")
    along = 0 if x1 - x0 > z1 - z0 else 2
    a0, a1, b0, b1 = (x0, x1, z0, z1) if along == 0 else (z0, z1, x0, x1)
    r = high / 6.2
    count = max(2, round((b1 - b0) / (2 * r)))
    r = min(r, (b1 - b0) / count / 2)
    for row in range(3):
        for i in range(count):
            radius = r * random.uniform(0.94, 1.03)
            b = b0 + (i + 0.5) * (b1 - b0) / count
            h = y + r + row * (high - 2 * r) / 2
            p, q = a0 + random.uniform(0, 0.08), a1 - random.uniform(0, 0.08)
            start = (p, h, b) if along == 0 else (b, h, p)
            way = (1, 0, 0) if along == 0 else (0, 0, 1)
            mesh.lathe(start, way, [(0, radius * 0.96), (q - p, radius)], BARE, (120, 96, 76), 12, False)
            for at, sign in ((0, -1), (q - p, 1)):
                mesh.lathe(np.array(start) + np.array(way) * at, np.array(way) * sign, [(0, radius * 0.96), (0.003, 0.001)], TIMBER, (255, 232, 196), 12, False)
    for a in (a0 + 0.3, a1 - 0.3):
        for b in (b0, b1):
            p = (a, y, b) if along == 0 else (b, y, a)
            mesh.rod(p, np.array(p) + (0, high + 0.12, 0), 0.05, TIMBER, GREY_WOOD, 8)
    box = (a0 + 0.1, b0 + 0.05, a1 - 0.1, b1 - 0.05)
    cushion(*(box if along == 0 else (box[1], box[0], box[3], box[2])), y + high - 0.09, 0.2, 0.0)


def bench(plan, x0, z0, x1, z1, y, high=1.1, tint=HONEY, snowy=True, cushions=None):
    """Heavy bench with a high back, in the middle of its box, one can sit on both sides."""
    plan.hidden((x0, y, z0), (x1, y + high, z1), "canopy")
    along = 0 if x1 - x0 > z1 - z0 else 2
    a0, a1, b0, b1 = (x0, x1, z0, z1) if along == 0 else (z0, z1, x0, x1)
    middle = (b0 + b1) / 2

    def block(p, c, q, d, y_low, y_high, stuff, tone, bevel=0.0):
        mesh.box(*(((p, y_low, c), (q, y_high, d)) if along == 0 else ((c, y_low, p), (d, y_high, q))), stuff, tone, bevel)

    block(a0, middle - 0.06, a1, middle + 0.06, y, y + high, TIMBER, tint)
    block(a0 - 0.0, middle - 0.09, a1, middle + 0.09, y + high - 0.07, y + high, TIMBER, shade(tint, 0.75))
    for c, d in ((b0, middle - 0.06), (middle + 0.06, b1)):
        block(a0, c, a1, d, y + 0.02, y + 0.44, TIMBER, shade(tint, 0.86))
        if cushions:
            count = max(1, round((a1 - a0) / 0.8))
            for i in range(count):
                p = a0 + (a1 - a0) * i / count
                block(p + 0.02, c + 0.01, p + (a1 - a0) / count - 0.02, d, y + 0.44, y + 0.57, "cloth", shade(cushions, random.uniform(0.9, 1.05)), 0.03)
    for p in (a0, a1 - 0.07):
        block(p, b0, p + 0.07, b1, y, y + 0.68, TIMBER, shade(tint, 0.8))
    if snowy:
        for c, d in ((b0, middle - 0.08), (middle + 0.08, b1)):
            box = (a0 + 0.1, c, a1 - 0.1, d)
            cushion(*(box if along == 0 else (box[1], box[0], box[3], box[2])), y + 0.44, 0.12, 0.0)
        box = (a0, middle - 0.09, a1, middle + 0.09)
        cushion(*(box if along == 0 else (box[1], box[0], box[3], box[2])), y + high, 0.08, 0.01)


def boulder(plan, x0, z0, x1, z1, y, high, turn=0.4):
    """Rock with snow on its top. It stands in the way, so it fills its place."""
    plan.hidden((x0, y, z0), (x1, y + high, z1), "rim")
    rock((x0 + x1) / 2, y - 0.12, (z0 + z1) / 2, ((x1 - x0) * 0.52, high + 0.12, (z1 - z0) * 0.52), turn)


def rock(x, y, z, size, turn, tint=(206, 206, 210)):
    """A scanned boulder. size: half the width, the height and half the depth."""
    with np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "shapes", "boulder.npz")) as scan:
        points, faces = scan["points"].astype(float), scan["faces"].astype(int)
    c, s = math.cos(turn), math.sin(turn)
    points = points @ np.array([(c, 0, -s), (0, 1, 0), (s, 0, c)])
    reach = np.abs(points).max(0)
    points = points / reach * size
    corners = points[faces]
    flat = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    normal = np.zeros_like(points)
    for k in range(3):
        np.add.at(normal, faces[:, k], flat)
    normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
    place = np.array((x, y, z))
    mesh.add("base:rock", points + place, normal, faces, tint)
    # Snow holds where it is not too steep, thick in the middle and thin at the rim.
    level = normal[:, 1] + 0.16 * kit.soft_noise(points + place, 0.5, 75)
    thick = np.clip((level - 0.5) / 0.35, -0.6, 1) * 0.11
    held = (level[faces] > 0.5).sum(1) >= 1
    lifted = points + np.array((0, 1, 0)) * thick[:, None] + normal * np.minimum(thick, 0)[:, None] * 0.5
    white = normal * 0.6 + (0, 0.6, 0)
    mesh.add(SNOW, lifted + place, white / np.linalg.norm(white, axis=1, keepdims=True), faces[held], FRESH)


def cabin(x, y, z, wide=1.5, deep=2.1, high=2.1, tint=RED, near=True, hangs=False):
    """Cabin of the cable car, x and z are its middle and y its floor. It hangs on a rope that runs along z."""
    x0, x1, z0, z1 = x - wide, x + wide, z - deep, z + deep
    mesh.box((x0, y, z0), (x1, y + 0.95, z1), METAL, tint, 0.12 if near else 0, 1.2 if near else None)
    mesh.box((x0 + 0.02, y + high - 0.22, z0 + 0.02), (x1 - 0.02, y + high, z1 - 0.02), METAL, shade(tint, 0.9), 0.08 if near else 0, None)
    mesh.box((x0 + 0.05, y + 0.9, z0 + 0.05), (x1 - 0.05, y + high - 0.2, z1 - 0.05), METAL, (30, 34, 38), 0)
    for face in around(np.array((x0, y, z0)), np.array((x1, y + high, z1))):
        count = 2 if near else 1
        for i in range(count):
            a, b = (face.start + 0.12 + (face.end - face.start - 0.24) * k / count for k in (i, i + 1))
            face.flat(a + 0.03, y + 1.0, b - 0.03, y + high - 0.26, -0.04, "window", (72, 88, 98))
        for a in (face.start, (face.start + face.end) / 2 - 0.04, face.end - 0.08):
            face.box(a, y + 0.9, a + 0.08, y + high - 0.2, -0.06, -0.005, METAL, (224, 224, 220), 0)
        if near:
            face.box(face.start + 0.1, y + 0.62, face.end - 0.1, y + 0.74, -0.03, 0.006, METAL, (232, 230, 222), 0)
    cushion(x0, z0, x1, z1, y + high, 0.12, 0.0)
    if hangs:
        # Whoever stands below the rope looks right at the floor: a dark tray with a frame, cross members and two buffers
        mesh.box((x0 + 0.14, y - 0.07, z0 + 0.14), (x1 - 0.14, y + 0.01, z1 - 0.14), METAL, (74, 78, 84), 0, None, ("+y",))
        for s in (-1, 1):
            mesh.box((x + s * (wide - 0.42) - 0.06, y - 0.19, z0 + 0.06), (x + s * (wide - 0.42) + 0.06, y - 0.06, z1 - 0.06), METAL, GALVANIZED, 0, None, ("+y",))
            mesh.box((x0 + 0.3, y + 0.1, z + s * deep - 0.07), (x1 - 0.3, y + 0.26, z + s * deep + 0.07), METAL, DARK, 0)
        for dz in np.linspace(-deep + 0.45, deep - 0.45, 4):
            mesh.box((x0 + 0.18, y - 0.14, z + dz - 0.05), (x1 - 0.18, y - 0.06, z + dz + 0.05), METAL, GALVANIZED, 0, None, ("+y",))


def hanger(x, y, z, rope):
    """Arm from the roof of a cabin up to the rope."""
    mesh.beam((x, y, z), (x, rope - 0.3, z), 0.12, 0.2, METAL, GALVANIZED)
    mesh.box((x - 0.12, rope - 0.35, z - 0.7), (x + 0.12, rope - 0.08, z + 0.7), METAL, DARK, 0)
    for dz in (-0.5, -0.17, 0.17, 0.5):
        mesh.lathe((x - 0.05, rope - 0.02, z + dz), (1, 0, 0), [(0, 0.12), (0.1, 0.12)], METAL, (70, 72, 76), 10)


def groomer(plan, x0, z0, x1, z1, y, high=2.6):
    """Machine that prepares the slopes: wide tracks, a cab in front and a blade. It looks to +z."""
    plan.hidden((x0, y, z0), (x1, y + high, z1), "canopy")
    red, dark = (186, 40, 34), (38, 40, 43)
    for s, (a, b) in enumerate(((x0 + 0.02, x0 + 1.12), (x1 - 1.12, x1 - 0.02))):
        outline = [(z0 + 0.45, y), (z1 - 0.75, y), (z1 - 0.4, y + 0.3), (z1 - 0.45, y + 0.72), (z1 - 0.8, y + 0.88), (z0 + 0.45, y + 0.88), (z0 + 0.1, y + 0.66), (z0 + 0.1, y + 0.26)]
        mesh.extrude(outline, a + 0.12, b - 0.12, 0, METAL, dark)
        for k in range(len(outline)):
            p, q = np.array(outline[k]), np.array(outline[(k + 1) % len(outline)])
            for t in np.arange(0.08, np.linalg.norm(q - p), 0.2):
                place = p + (q - p) * t / np.linalg.norm(q - p)
                mesh.box((a, place[1] - 0.035, place[0] - 0.035), (b, place[1] + 0.035, place[0] + 0.035), METAL, GALVANIZED, 0)
        side = a + 0.11 if s == 0 else b - 0.11
        for z in np.linspace(z0 + 0.5, z1 - 0.85, 5):
            mesh.lathe((side, y + 0.4, z), (-1 if s == 0 else 1, 0, 0), [(0, 0.27), (0.05, 0.27), (0.06, 0.12), (0.07, 0.11)], METAL, (90, 92, 96), 14)
    mesh.box((x0 + 0.75, y + 0.5, z0 + 0.15), (x1 - 0.75, y + 1.25, z1 - 0.6), METAL, red, 0.06, 1.4)
    mesh.box((x0 + 0.55, y + 0.9, z0 + 0.2), (x1 - 0.55, y + 1.18, z1 - 0.8), METAL, shade(red, 0.9), 0.05, 1.4)
    # Cab with large panes
    c0, c1, front, back = x0 + 0.78, x1 - 0.78, z1 - 0.65, z1 - 2.05
    mesh.box((c0, y + 1.2, back), (c1, y + 1.55, front), METAL, red, 0.05)
    mesh.box((c0 + 0.03, y + 1.5, back + 0.03), (c1 - 0.03, y + high - 0.2, front - 0.03), METAL, (26, 29, 32), 0)
    mesh.box((c0 - 0.02, y + high - 0.22, back - 0.02), (c1 + 0.02, y + high - 0.06, front + 0.05), METAL, red, 0.05)
    for face in around(np.array((c0, y + 1.5, back)), np.array((c1, y + high - 0.2, front))):
        face.flat(face.start + 0.07, y + 1.58, face.end - 0.07, y + high - 0.26, -0.022, "window", (70, 86, 96))
        for a in (face.start, face.end - 0.08):
            face.box(a, y + 1.5, a + 0.08, y + high - 0.2, -0.04, 0.0, METAL, dark, 0)
    for x in np.linspace(c0 + 0.2, c1 - 0.2, 4):
        mesh.box((x - 0.12, y + high - 0.08, front - 0.12), (x + 0.12, y + high + 0.06, front + 0.02), METAL, dark, 0.01)
        mesh.box((x - 0.09, y + high - 0.05, front + 0.02), (x + 0.09, y + high + 0.03, front + 0.03), "lamp", WHITE, 0)
    # Load bed with grit boxes, a tiller behind, a blade in front
    mesh.box((c0 + 0.05, y + 1.2, z0 + 0.25), (c1 - 0.05, y + 1.95, back - 0.12), METAL, (206, 204, 198), 0.04, 1.2)
    cushion(c0 + 0.05, z0 + 0.25, c1 - 0.05, back - 0.12, y + 1.95, 0.14, 0.0)
    cushion(c0, back, c1, front, y + high - 0.06, 0.09, 0.0)
    outline = [(z1 - 0.38, y + 0.02), (z1 - 0.12, y + 0.02), (z1 - 0.2, y + 0.45), (z1 - 0.1, y + 1.0), (z1 - 0.28, y + 1.0)]
    mesh.extrude(outline, x0 + 0.02, x1 - 0.02, 0, METAL, (232, 178, 40))
    mesh.box((x0 + 0.1, y + 0.05, z0 - 0.02), (x1 - 0.1, y + 0.42, z0 + 0.12), METAL, dark, 0.04)
    for x in (x0 + 1.3, x1 - 1.3):
        mesh.beam((x, y + 0.55, z1 - 0.7), (x, y + 0.45, z1 - 0.3), 0.14, 0.14, METAL, dark)


def ski(place, lean, yaw, tint, long=1.75):
    """Pair of skis that leans on something."""
    from map_outskirts import placed
    with placed(place[0], place[2], yaw, place[1], lean):
        for s in (-0.055, 0.055):
            mesh.box((s - 0.045, 0.0, -0.012), (s + 0.045, long - 0.12, 0.012), METAL, tint, 0, None)
            mesh.beam((s, long - 0.13, 0.0), (s, long, 0.06), 0.085, 0.014, METAL, tint)
            mesh.box((s - 0.035, long * 0.36, 0.01), (s + 0.035, long * 0.5, 0.05), METAL, (34, 35, 38), 0)


def ski_wall(plan, x0, z0, x1, z1, y, high=2.6):
    """Rack for skis with a small roof."""
    plan.hidden((x0, y, z0), (x1, y + high, z1), "canopy")
    along = 0 if x1 - x0 > z1 - z0 else 2
    a0, a1, b0, b1 = (x0, x1, z0, z1) if along == 0 else (z0, z1, x0, x1)
    middle = (b0 + b1) / 2

    def block(p, c, q, d, low, top, tone, stuff=TIMBER):
        mesh.box(*(((p, low, c), (q, top, d)) if along == 0 else ((c, low, p), (d, top, q))), stuff, tone, 0)

    block(a0, middle - 0.05, a1, middle + 0.05, y, y + high - 0.2, BROWN)
    for p in (a0, a1 - 0.14):
        block(p, b0 + 0.02, p + 0.14, b1 - 0.02, y, y + high - 0.12, DARK_WOOD)
    block(a0, b0, a1, b1, y + high - 0.14, y + high - 0.04, DARK_WOOD)
    block(a0 + 0.14, b0 + 0.04, a1 - 0.14, b1 - 0.04, y, y + 0.12, DARK_WOOD)
    for c, d in ((b0 + 0.3, b0 + 0.36), (b1 - 0.36, b1 - 0.3)):
        block(a0 + 0.1, c, a1 - 0.1, d, y + 1.2, y + 1.28, HONEY)
    tones = ((196, 44, 40), (44, 96, 160), (236, 196, 60), (30, 32, 36), (228, 230, 232), (70, 140, 90), (214, 110, 40))
    for sign in (-1, 1):
        for i in range(round((a1 - a0 - 0.5) / 0.27)):
            if random.random() < 0.25:
                continue
            a = a0 + 0.35 + i * 0.27
            b = middle + sign * 0.36
            place = (a, y + 0.12, b) if along == 0 else (b, y + 0.12, a)
            yaw = {(0, 1): 180, (0, -1): 0, (2, 1): 270, (2, -1): 90}[along, sign]
            ski(place, 0, yaw, tones[int(random.integers(0, 7))], random.uniform(1.6, 1.85))
    box = (a0, b0, a1, b1)
    cushion(*(box if along == 0 else (box[1], box[0], box[3], box[2])), y + high - 0.05, 0.16, 0.07)


# ---------- Trees ----------

def fir(x, z, y, height, near=True, tint=(224, 236, 222)):
    """Spruce with snow on its branches. The pictures come from photo_winter.py: green twigs, and two kinds that carry snow."""
    rng = own_numbers(x, z, 31)
    radius = height * rng.uniform(0.23, 0.3)
    count = round((330 if near else 170) * (height / 9) ** 0.5)
    first = len(mesh.pieces)
    conifer(x, z, y, height, radius, shade(tint, rng.uniform(0.85, 1.1)), count, (120, 106, 96))
    own = [p for p in mesh.pieces[first:] if p["material"] == "leaves"]
    second = len(mesh.pieces)
    conifer(x, z, y, height, radius, (252, 253, 255), count)
    white = [p for p in mesh.pieces[second:] if p["material"] == "leaves"]
    del mesh.pieces[second:]
    left, top = window("needle")[:2]
    for piece, pale in zip(own, white):
        cards = len(piece["positions"]) // 4
        # The sun and the wind have cleared some of the branches, mostly low ones.
        level = (piece["positions"][::4, 1] - y) / height
        snowy = np.flatnonzero(rng.random(cards) < 0.52 + 0.3 * level)
        rows = (snowy[:, None] * 4 + np.arange(4)).ravel()
        kind = np.repeat(rng.random(len(snowy)) < 0.5, 4)
        moved = [(window(name)[0] - left, window(name)[1] - top) for name in ("small", "bush")]
        piece["uv"][rows] += np.where(kind[:, None], moved[0], moved[1])
        # Snow does not get as dark inside of the tree as needles do.
        piece["tint"][rows] = pale["tint"][rows] * 0.65 + 0.35 * pale["tint"].max()
        piece["normals"][rows] = piece["normals"][rows] * 0.55 + np.array((0, 0.45, 0))
        piece["normals"][rows] /= np.linalg.norm(piece["normals"][rows], axis=1, keepdims=True)


def bare_tree(x, z, y, height):
    tree(x, z, y, height, height * 0.36, (250, 250, 250), 0.17, 60, size=1.1)
