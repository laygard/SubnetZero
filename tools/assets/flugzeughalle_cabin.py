"""The cabin of the airliner in the map "Aircraft hangar": round windows one can look through, and the part that is finished already,
with its panels, lockers, lights, carpet and seats, as on photos of cabins shortly before the last seats come in."""
import math

import numpy as np

from geometry import quads, unit
from map_kit import METAL, WHITE, mesh, random, shade

PLASTIC, CLOTH = "base:plastic", "cloth"
MIDDLE_Y, RADIUS, INNER = 3.9, 2.42, 2.28
PANEL, DADO = 2.19, 2.165
FLOOR = 2.8
PITCH = 0.53
EYE = math.asin((4.12 - MIDDLE_Y) / RADIUS)
# Half of the piece around a window, along the cabin and as an angle
AROUND = (0.19, 0.105)
GLASS = (0.125, 0.18)
CREAM, SOFT, GAP, STEEL = (244, 244, 240), (226, 228, 228), (70, 74, 78), (176, 182, 188)
SEAM = (150, 152, 152)
NAVY, LEATHER = (44, 56, 84), (34, 42, 62)


def turn(y, radius):
    return math.asin(max(-1.0, min(1.0, (y - MIDDLE_Y) / radius)))


def at(x, angle, radius, side):
    return np.array((x, MIDDLE_Y + math.sin(angle) * radius, side * math.cos(angle) * radius))


def windows_between(x0, x1, holes):
    """Middles of all windows. No window where a door or an opening is."""
    def free(x):
        return not any(h[0] - 0.3 < x < h[1] + 0.3 and h[2] < EYE + 0.11 and h[3] > EYE - 0.12 for h in holes)
    return [float(x) for x in np.arange(x0 + 0.8, x1 - 0.5, PITCH) if free(x)]


def frames_between(x0, x1):
    """Frames stand between the windows."""
    return [float(x) for x in np.arange(x0 + 0.8 - PITCH / 2, x1 - 0.1, PITCH)]


def rim(size, turns):
    """Points of an oval with full corners, one in each direction."""
    u, v = np.cos(turns), np.sin(turns)
    far = (np.abs(u / size[0]) ** 2.7 + np.abs(v / size[1]) ** 2.7) ** (-1 / 2.7)
    return np.stack([u * far, v * far], 1)


def loop_faces(count):
    return [f for i in range(count) for f in ([i, (i + 1) % count, count + (i + 1) % count], [i, count + (i + 1) % count, count + i])]


def on_wall(x, points, radius, side):
    return np.array([at(x + p, EYE + q / radius, radius, side) for p, q in points])


def around_window(x, half, low, high, side, radius, size, material, tint, outward):
    """Piece of a wall from low to high with the oval of a window cut out."""
    corners = [math.atan2(q * radius, p) for p in (-half, half) for q in (low - EYE, high - EYE)]
    turns = np.array(sorted({*np.round(np.linspace(-math.pi, math.pi, 20, False), 4), *np.round(corners, 4)}))
    inner = rim(size, turns)
    grow = np.minimum(half / np.maximum(np.abs(inner[:, 0]), 1e-6), np.where(inner[:, 1] > 0, high - EYE, EYE - low) * radius / np.maximum(np.abs(inner[:, 1]), 1e-6))
    points = np.concatenate([on_wall(x, inner, radius, side), on_wall(x, inner * grow[:, None], radius, side)])
    normals = (points - (0, MIDDLE_Y, 0)) * (0, 1, 1) / radius * (1 if outward else -1)
    mesh.add(material, points, normals, loop_faces(len(turns)), tint)


def reveal(x, side, rings, material, tints):
    """Deep frame of a window. rings: (radius, half width, half height) from the cabin to the skin."""
    turns = np.linspace(-math.pi, math.pi, 20, False)
    lines = [on_wall(x, rim(r[1:], turns), r[0], side) for r in rings]
    for a, b, tint in zip(lines, lines[1:], tints):
        along = np.roll(a, -1, 0) - np.roll(a, 1, 0)
        normal = np.cross(along, b - a)
        normal /= np.linalg.norm(normal, axis=1, keepdims=True)
        middle = b.mean(axis=0)
        normal *= np.sign(np.sum(normal * (middle - a), axis=1, keepdims=True))
        mesh.add(material, np.concatenate([a, b]), np.concatenate([normal, normal]), loop_faces(len(turns)), tint)


def ring_on_skin(x, side, radius, small, large, material, tint, outward):
    turns = np.linspace(-math.pi, math.pi, 20, False)
    points = np.concatenate([on_wall(x, rim(small, turns), radius, side), on_wall(x, rim(large, turns), radius, side)])
    mesh.add(material, points, (points - (0, MIDDLE_Y, 0)) * (0, 1, 1) / radius * (1 if outward else -1), loop_faces(len(turns)), tint)


def sheet_in_window(x, side, radius, size, material, tint, outward, low=-1.0, alpha=1.0):
    """Glass, paper or a blind. low: how far it reaches down, -1 closes the whole window."""
    rows = np.linspace(size[1] * low, size[1] * 0.995, 8)
    wide = size[0] * np.maximum(1 - np.abs(rows / size[1]) ** 2.7, 0) ** (1 / 2.7)
    points = np.array([[at(x + s * w, EYE + q / radius, radius, side) for s in (-1, 1)] for q, w in zip(rows, wide)])
    out = unit(at(0, EYE, 1, side) - (0, MIDDLE_Y, 0)) * (1 if outward else -1)
    mesh.add(material, points.reshape(-1, 3), [out] * 16, quads(np.arange(16).reshape(8, 2)), tint, None, alpha)


def window(x, side, finished, skin_tape, paper):
    """One window with everything that belongs to it, apart from the walls around it."""
    if finished:
        reveal(x, side, [(PANEL, 0.178, 0.238), (2.2, 0.165, 0.224), (2.29, 0.142, 0.198), (2.33, 0.136, 0.192), (2.335, 0.128, 0.183), (RADIUS, *GLASS)], PLASTIC, [CREAM, CREAM, SOFT, (120, 126, 132), (150, 156, 160)])
        low = (None, None, 0.45, 0.1, -0.25, None, 0.6, -0.985)[int(random.integers(0, 8))]
        if low is not None:
            sheet_in_window(x, side, 2.318, (0.139, 0.195), PLASTIC, (232, 232, 226), False, low)
            q = 0.195 * low
            a, b = at(x - 0.05, EYE + (q + 0.012) / 2.31, 2.306, side), at(x + 0.05, EYE + (q + 0.012) / 2.31, 2.306, side)
            mesh.beam(a, b, 0.012, 0.016, PLASTIC, (206, 206, 202))
    else:
        reveal(x, side, [(INNER - 0.012, 0.176, 0.232), (INNER - 0.012, 0.15, 0.206), (2.33, 0.135, 0.19), (RADIUS, *GLASS)], METAL, [STEEL, STEEL, (150, 158, 160)])
        reveal(x, side, [(INNER, 0.178, 0.234), (INNER - 0.012, 0.176, 0.232)], METAL, [STEEL])
        turns = np.linspace(0, 2 * math.pi, 12, False)
        for p in on_wall(x, rim((0.163, 0.219), turns), INNER - 0.014, side):
            into = unit(np.array((0, MIDDLE_Y - p[1], -p[2])))
            mesh.add(METAL, [p + into * 0.003 + d for d in ((-0.006, -0.006, 0), (0.006, -0.006, 0), (0.006, 0.006, 0), (-0.006, 0.006, 0))], [into] * 4, [[0, 1, 2], [0, 2, 3]], (92, 98, 102))
    sheet_in_window(x, side, 2.36, (0.13, 0.186), "pane", WHITE, False, alpha=0.4)
    ring_on_skin(x, side, RADIUS + 0.004, GLASS, (0.175, 0.24), METAL, skin_tape, True)
    if paper is not None:
        sheet_in_window(x, side, RADIUS + 0.002, (0.13, 0.186), METAL, paper, True)
        sheet_in_window(x, side, RADIUS - 0.002, (0.13, 0.186), METAL, shade(paper, 0.95), False)


def curved(x0, x1, line, side, material, tint, toward=(4.6, 0.0)):
    """Piece with the same outline (y, distance from the middle) all along the cabin, seen from the point toward."""
    points = np.array([[(x, y, side * z) for y, z in line] for x in (x0, x1)], dtype=float)
    ways = np.gradient(np.array([(y, side * z) for y, z in line], dtype=float), axis=0)
    normals = np.stack([np.zeros(len(line)), ways[:, 1], -ways[:, 0]], 1)
    normals /= np.linalg.norm(normals, axis=1, keepdims=True)
    middle = len(line) // 2
    if normals[middle] @ (np.array((0, toward[0], side * toward[1])) - points[0, middle] * (0, 1, 1)) < 0:
        normals = -normals
    mesh.add(material, points.reshape(-1, 3), np.tile(normals, (2, 1)), quads(np.arange(2 * len(line)).reshape(2, -1)), tint)


def wall_piece(x0, x1, a0, a1, side, radius, material, tint):
    angles = np.linspace(a0, a1, max(2, round((a1 - a0) / 0.12) + 1))
    curved(x0, x1, [(MIDDLE_Y + math.sin(a) * radius, math.cos(a) * radius) for a in angles], side, material, tint)


def finished_wall(cells, joints, windows, holes, side):
    """Panels with one window each, a skirting with air slots, and the joints between them."""
    top, knee = turn(5.075, PANEL), turn(3.3, PANEL)
    for a, b in cells:
        middle = (a + b) / 2
        spans = [(knee, top)]
        foot = True
        for h in holes:
            if h[0] < middle < h[1]:
                spans = [s for p, q in spans for s in ((p, min(q, h[2])), (max(p, h[3]), q)) if s[1] - s[0] > 0.02]
                foot = foot and h[2] > turn(3.2, RADIUS)
        here = [x for x in windows if a < x < b]
        for p, q in spans:
            if here:
                low, high = EYE - 0.13, EYE + 0.13
                wall_piece(a, b, p, low, side, PANEL, PLASTIC, CREAM)
                wall_piece(a, b, high, q, side, PANEL, PLASTIC, CREAM)
                around_window(here[0], (b - a) / 2, low, high, side, PANEL, (0.178, 0.238), PLASTIC, CREAM, False)
            else:
                wall_piece(a, b, p, q, side, PANEL, PLASTIC, CREAM)
            if any(abs(a - j) < 0.002 for j in joints):
                wall_piece(a - 0.0035, a + 0.0035, p, q, side, PANEL - 0.002, PLASTIC, SEAM)
        if foot:
            wall_piece(a, b, turn(FLOOR, DADO), turn(3.3, DADO), side, DADO, PLASTIC, SOFT)
            curved(a, b, [(3.3, math.cos(turn(3.3, DADO)) * DADO), (3.312, math.cos(turn(3.3, PANEL)) * PANEL + 0.01)], side, PLASTIC, CREAM, (5.0, 0.5))
            if any(abs(a - j) < 0.002 for j in joints):
                wall_piece(a - 0.0035, a + 0.0035, turn(FLOOR, DADO), turn(3.3, DADO), side, DADO - 0.002, PLASTIC, SEAM)
            wall_piece(a + 0.05, b - 0.05, turn(3.0, DADO), turn(3.005, DADO), side, DADO - 0.003, PLASTIC, (150, 154, 156))
            wall_piece(a + 0.05, b - 0.05, turn(3.23, DADO), turn(3.235, DADO), side, DADO - 0.003, PLASTIC, (150, 154, 156))
            for k in range(3):
                wall_piece(a + 0.05, b - 0.05, turn(2.86 + 0.032 * k, DADO), turn(2.876 + 0.032 * k, DADO), side, DADO - 0.003, PLASTIC, (52, 56, 60))


def above_seats(x0, x1, side):
    """Lockers with round doors, the strip with lamps and air nozzles below them, and hidden light above and below."""
    wall = math.cos(turn(5.06, PANEL)) * PANEL
    # Light that falls down the wall
    curved(x0, x1, [(5.045, wall - 0.075), (5.045, wall - 0.03)], side, "lamp", WHITE)
    curved(x0, x1, [(5.03, wall - 0.12), (5.03, wall - 0.078), (5.06, wall - 0.076)], side, PLASTIC, CREAM, (4.0, 1.6))
    curved(x0, x1, [(5.03, 0.985), (5.03, wall - 0.12)], side, PLASTIC, CREAM, (4.0, 1.3))
    door = [(5.03, 0.985), (5.045, 0.94), (5.09, 0.905), (5.17, 0.88), (5.27, 0.872), (5.38, 0.882), (5.49, 0.915), (5.58, 0.965), (5.65, 1.03), (5.69, 1.1)]
    modules = max(1, round((x1 - x0) / (2 * PITCH)))
    long = (x1 - x0) / modules
    for k in range(modules):
        a, b = x0 + long * k, x0 + long * (k + 1)
        curved(a + 0.005, b - 0.005, door, side, PLASTIC, CREAM)
        curved(a - 0.005, a + 0.005, [(y, z + 0.012) for y, z in door], side, PLASTIC, GAP)
        # Lower edge of the door, handle in its round hollow, number of the row
        curved(a + 0.01, b - 0.01, [(5.088, 0.9035), (5.094, 0.901)], side, PLASTIC, GAP)
        m = (a + b) / 2
        curved(m - 0.075, m + 0.075, [(5.115, 0.8935), (5.15, 0.882), (5.185, 0.874)], side, PLASTIC, (150, 156, 160))
        curved(m - 0.06, m + 0.06, [(5.13, 0.884), (5.16, 0.872), (5.168, 0.874)], side, METAL, (206, 210, 214))
        # Three lamps and three nozzles for every row, the sign in between
        mesh.box((a + 0.03, 5.022, side * 1.42 - 0.17), (b - 0.03, 5.031, side * 1.42 + 0.17), PLASTIC, SOFT, 0.003)
        for i in range(3):
            z = side * (1.3 + 0.12 * i)
            mesh.lathe((m - 0.24, 5.024, z), (0, -1, 0), [(0, 0.034), (0.008, 0.032), (0.008, 0.024)], PLASTIC, (120, 126, 132), 12, False)
            mesh.lathe((m - 0.24, 5.02, z), (0, -1, 0), [(0, 0.024), (0.002, 0.002)], "lamp", WHITE, 12)
            mesh.lathe((m + 0.22, 5.024, z), (0, -1, 0), [(0, 0.032), (0.008, 0.03), (0.016, 0.018), (0.026, 0.014), (0.026, 0.002)], PLASTIC, (96, 102, 110), 12, False)
        mesh.box((m - 0.12, 5.014, side * 1.42 - 0.1), (m + 0.1, 5.023, side * 1.42 + 0.1), PLASTIC, (40, 44, 50), 0.003)
        for i, tint in ((-0.05, (206, 60, 46)), (0.05, (226, 226, 220))):
            mesh.box((m - 0.045, 5.011, side * 1.42 + i - 0.02), (m + 0.03, 5.0145, side * 1.42 + i + 0.02), PLASTIC, tint, 0)
    # Light above the lockers, and the ceiling up to the middle
    curved(x0, x1, [(5.7, 1.085), (5.75, 1.09)], side, "lamp", WHITE)
    curved(x0, x1, [(5.75, 1.09), (5.81, 1.05), (5.84, 0.96), (5.835, 0.82), (5.8, 0.6)], side, PLASTIC, CREAM)
    curved(x0, x1, [(5.8, 0.6), (5.785, 0.595), (5.785, 0.57)], side, PLASTIC, GAP)
    curved(x0, x1, [(5.785, 0.57), (5.81, 0.3), (5.818, 0.0)], side, PLASTIC, CREAM)
    for k in range(modules):
        a, b = x0 + long * k, x0 + long * (k + 1)
        curved(a - 0.003, a + 0.003, [(5.783, 0.57), (5.808, 0.3), (5.816, 0.0)], side, PLASTIC, SEAM)
        curved(a - 0.003, a + 0.003, [(5.838, 0.96), (5.833, 0.82), (5.798, 0.6)], side, PLASTIC, SEAM)
        for x in np.arange(a + 0.2, b - 0.18, 0.036):
            curved(x, x + 0.016, [(5.829, 0.79), (5.817, 0.71)], side, PLASTIC, (58, 62, 68))
        if side > 0 and k % 2 == 0:
            m = (a + b) / 2
            for z in (-0.28, 0.28):
                mesh.lathe((m, 5.812, z), (0, -1, 0), [(0, 0.07), (0.01, 0.066), (0.01, 0.052)], PLASTIC, SOFT, 16, False)
                mesh.lathe((m, 5.806, z), (0, -1, 0), [(0, 0.052), (0.002, 0.002)], "lamp", WHITE, 16)
            mesh.lathe((m, 5.82, 0), (0, -1, 0), [(0, 0.11), (0.012, 0.1), (0.014, 0.002)], PLASTIC, SOFT, 18, False)


def cut_edges(x, way, side, holes):
    """Where the finished part begins one sees how thick panels and lockers are, and the brackets they hang on."""
    start = max([turn(FLOOR, PANEL)] + [h[3] for h in holes if h[0] < x < h[1]])
    angles = np.linspace(start, turn(5.075, PANEL), 12)
    points = np.array([[at(x, a, r, side) for a in angles] for r in (PANEL, PANEL + 0.03)])
    mesh.add(PLASTIC, points.reshape(-1, 3), np.tile((way, 0.0, 0.0), (24, 1)), quads(np.arange(24).reshape(2, 12)), (206, 200, 180))
    line = [(5.03, 1.78), (5.03, 0.985), (5.045, 0.94), (5.09, 0.905), (5.17, 0.88), (5.27, 0.872), (5.38, 0.882), (5.49, 0.915), (5.58, 0.965), (5.65, 1.03), (5.69, 1.1), (5.69, 1.35), (5.4, 1.65)]
    points = [np.array((x, 5.35, side * 1.3))] + [np.array((x, y, side * z)) for y, z in line]
    mesh.add(PLASTIC, points, [(way, 0.0, 0.0)] * len(points), [[0, i, i + 1] for i in range(1, len(line))] + [[0, len(line), 1]], (214, 208, 188))
    for y, z in ((5.6, 1.2), (5.3, 1.6), (5.15, 1.0)):
        mesh.beam((x + way * 0.01, y, side * z), (x + way * 0.01, y + 0.22, side * (z + 0.12)), 0.03, 0.02, METAL, STEEL)
    line = [(5.75, 1.09), (5.81, 1.05), (5.84, 0.96), (5.835, 0.82), (5.8, 0.6), (5.785, 0.57), (5.81, 0.3), (5.818, 0.0)]
    points = np.array([[(x, y + up, side * z) for y, z in line] for up in (0, 0.03)])
    mesh.add(PLASTIC, points.reshape(-1, 3), np.tile((way, 0.0, 0.0), (16, 1)), quads(np.arange(16).reshape(2, 8)), (206, 200, 180))


def frame_of_opening(a, b, c, d, side, finished):
    """Frame around an opening on the side of the cabin, with a row of screws. c and d are angles."""
    radius, wide = (PANEL if finished else INNER) - 0.105 + (0.09 if finished else 0), 0.07
    tint = (208, 212, 214) if finished else (206, 176, 84)
    on_floor = c < turn(FLOOR + 0.1, RADIUS)
    angle = wide / radius
    for p, q, m, n in ((a - wide, a, c, d + angle), (b, b + wide, c, d + angle), (a, b, d, d + angle), *(() if on_floor else ((a - wide, b + wide, c - angle, c),))):
        wall_piece(p, q, m, n, side, radius, METAL, tint)
    spots = [(x, t) for x in (a - wide / 2, b + wide / 2) for t in np.arange(c + 0.03, d, 0.055)] + [(x, d + angle / 2) for x in np.arange(a + 0.06, b, 0.12)]
    for x, t in spots:
        p, into = at(x, t, radius - 0.002, side), np.array((0, -math.sin(t), -side * math.cos(t)))
        up = np.cross(into, (1.0, 0, 0)) * 0.008
        mesh.add(METAL, [p + (-0.008, 0, 0) - up, p + (0.008, 0, 0) - up, p + (0.008, 0, 0) + up, p + (-0.008, 0, 0) + up], [into] * 4, [[0, 1, 2], [0, 2, 3]], (84, 90, 94))


def door_from_inside(a, b, c, d, side, finished):
    """Closed door or emergency exit: its panel, the gap around it, the handle behind its cover. c and d are heights."""
    radius = PANEL - 0.006 if finished else INNER - 0.1
    low, high = turn(max(c, FLOOR + 0.02), radius), turn(min(d, 5.0), radius)
    wall_piece(a - 0.012, b + 0.012, low - 0.006, high + 0.006, side, radius, PLASTIC, GAP)
    wall_piece(a, b, low, high, side, radius - 0.004, PLASTIC, CREAM if finished else (196, 206, 190))
    m, y = (a + b) / 2, (c + d) / 2
    wall_piece(m - 0.14, m + 0.14, turn(y + 0.3, radius), turn(y + 0.42, radius), side, radius - 0.007, PLASTIC, (176, 40, 34))
    mesh.beam(at(m - 0.1, turn(y + 0.36, radius), radius - 0.02, side), at(m + 0.1, turn(y + 0.36, radius), radius - 0.02, side), 0.03, 0.025, METAL, (226, 228, 230))
    wall_piece(a + 0.08, b - 0.08, turn(y - 0.4, radius), turn(y - 0.392, radius), side, radius - 0.006, PLASTIC, (150, 154, 156))
    wall_piece(a + 0.08, b - 0.08, turn(y - 0.05, radius), turn(y - 0.042, radius), side, radius - 0.006, PLASTIC, (150, 154, 156))


def carpet(x0, x1):
    """Blue carpet in lengths between the rails for the seats, and a green sheet along the aisle that keeps it clean."""
    rails = (-1.62, -0.78, 0.78, 1.62)
    edges = (-1.88, *rails, 1.88)
    for z0, z1 in zip(edges, edges[1:]):
        mesh.box((x0, FLOOR - 0.002, z0 + 0.03), (x1, FLOOR + 0.008, z1 - 0.03), CLOTH, (40, 54, 92), 0)
    for z in rails:
        mesh.box((x0, FLOOR - 0.002, z - 0.026), (x1, FLOOR + 0.005, z + 0.026), METAL, (196, 200, 204), 0)
        mesh.box((x0, FLOOR, z - 0.007), (x1, FLOOR + 0.0058, z + 0.007), METAL, (44, 48, 52), 0)
        for x in np.arange(x0 + 0.05, x1, 0.1):
            mesh.add(METAL, [(x + p * 0.017, FLOOR + 0.0062, z + q * 0.017) for p, q in ((-1, 0), (0, 1), (1, 0), (0, -1))], [(0, 1.0, 0)] * 4, [[0, 1, 2], [0, 2, 3]], (44, 48, 52))
    for x in (x0, x1):
        mesh.box((x - 0.03, FLOOR - 0.002, -1.88), (x + 0.03, FLOOR + 0.012, 1.88), METAL, (186, 190, 194), 0.004)
    rows = np.arange(x0 + 0.05, x1 - 0.04, 0.16)
    grid = np.array([[(x, FLOOR + 0.012 + random.uniform(0, 0.014) * (0 < j < 6), -0.42 + 0.14 * j + 0.02 * math.sin(3 * x + j)) for j in range(7)] for x in rows])
    normal = np.cross(np.gradient(grid, axis=1), np.gradient(grid, axis=0))
    normal *= np.sign(normal[..., 1:2])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    mesh.add(PLASTIC, grid.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(len(rows) * 7).reshape(-1, 7)), (74, 176, 128))
    for z in (-0.43, 0.43):
        mesh.box((x0 + 0.05, FLOOR + 0.009, z - 0.02), (x1 - 0.05, FLOOR + 0.019, z + 0.02), PLASTIC, (226, 196, 48), 0)


def pillow(line, z, wide, material, tint, dish=0.0):
    """Soft part of a seat: line holds (x, y, thickness) from one end to the other. Its edges are round, dish makes the middle hollow."""
    line = np.array(line, dtype=float)
    ways = np.gradient(line[:, :2], axis=0)
    ways /= np.linalg.norm(ways, axis=1, keepdims=True)
    turns = np.linspace(0, 2 * math.pi, 14, False)
    count = len(line)
    points = np.empty((count, 15, 3))
    for i in range(count):
        end = min(i, count - 1 - i)
        w = wide / 2 * (0.9 if end == 0 else 1.0)
        for j in range(15):
            t = turns[j % 14]
            u, v = math.copysign(abs(math.cos(t)) ** 0.45, math.cos(t)), math.copysign(abs(math.sin(t)) ** 0.7, math.sin(t))
            lift = v * line[i, 2] / 2 - (dish * (1 - u * u) if v > 0 else 0)
            points[i, j] = (line[i, 0] - ways[i, 1] * lift, line[i, 1] + ways[i, 0] * lift, z + u * w)
    normal = np.cross(np.gradient(points, axis=0), np.gradient(np.concatenate([points[:, -2:-1], points, points[:, 1:2]], 1), axis=1)[:, 1:-1])
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    middle = np.array([(p[0], p[1], z) for p in line])[:, None]
    if np.sum(normal * (points - middle)) < 0:
        normal = -normal
    mesh.add(material, points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(count * 15).reshape(count, 15)), tint)
    for i, inside in ((0, 1), (count - 1, -1)):
        way = np.array((*(-ways[i] * inside), 0.0))
        mesh.add(material, points[i, :14], [way] * 14, [[0, k, k + 1] for k in range(1, 13)], tint)


def seat_row(plan, x, z0, z1):
    """Three seats that face the nose, on a frame of tubes: slim backs, folded tables, belts, arm rests."""
    plan.hidden((x - 0.1, FLOOR, z0), (x + 0.4, FLOOR + 0.46, z1), "bench")
    plan.hidden((x - 0.32, FLOOR, z0), (x - 0.04, FLOOR + 1.16, z1), "bench")
    y, place = FLOOR, (z1 - z0) / 3
    for i in range(3):
        z = z0 + place * (i + 0.5)
        wide = place - 0.045
        pillow([(x - 0.07, y + 0.39, 0.06), (x - 0.05, y + 0.39, 0.1), (x + 0.1, y + 0.385, 0.12), (x + 0.28, y + 0.4, 0.125), (x + 0.37, y + 0.395, 0.1), (x + 0.4, y + 0.37, 0.05)], z, wide, CLOTH, NAVY, 0.012)
        pillow([(x - 0.045, y + 0.42, 0.05), (x - 0.05, y + 0.46, 0.085), (x - 0.07, y + 0.58, 0.1), (x - 0.115, y + 0.74, 0.08), (x - 0.155, y + 0.88, 0.075), (x - 0.165, y + 0.9, 0.05)][::-1], z, wide, CLOTH, NAVY, 0.012)
        pillow([(x - 0.155, y + 0.9, 0.05), (x - 0.155, y + 0.92, 0.085), (x - 0.172, y + 1.0, 0.095), (x - 0.19, y + 1.1, 0.085), (x - 0.197, y + 1.135, 0.06), (x - 0.2, y + 1.15, 0.03)][::-1], z, wide - 0.05, CLOTH, LEATHER, 0.014)
        # Shell of the back with table, latch, pocket and screen
        def behind(low, high, half, out, material, tint):
            def back(h):
                return x - 0.135 - (h - 0.5) * 0.24 - out
            points = [(back(low), y + low, z - half), (back(low), y + low, z + half), (back(high), y + high, z + half), (back(high), y + high, z - half)]
            mesh.add(material, points, [unit(np.array((-1.0, -0.24, 0)))] * 4, [[0, 1, 2], [0, 2, 3]], tint)
        behind(0.42, 0.9, wide / 2 - 0.02, 0.012, PLASTIC, (112, 118, 126))
        behind(0.6, 0.86, wide / 2 - 0.045, 0.02, PLASTIC, (186, 190, 194))
        behind(0.835, 0.855, 0.03, 0.026, PLASTIC, (60, 64, 70))
        behind(0.43, 0.56, wide / 2 - 0.05, 0.024, CLOTH, (52, 60, 80))
        # Belt over the cushion with its buckle
        for s in (-1, 1):
            mesh.tube([np.array(p) for p in ((x + 0.0, y + 0.445, z + s * wide * 0.44), (x + 0.08, y + 0.458, z + s * wide * 0.3), (x + 0.16, y + 0.456, z + s * 0.03))], 0.011, CLOTH, (120, 126, 136), sides=5, bend=0.03)
        mesh.box((x + 0.135, y + 0.452, z - 0.028), (x + 0.185, y + 0.47, z + 0.028), METAL, (212, 216, 220), 0.004)
    for i in range(4):
        z = min(max(z0 + place * i, z0 + 0.02), z1 - 0.02)
        mesh.tube([np.array(p) for p in ((x - 0.08, y + 0.6, z), (x + 0.2, y + 0.605, z), (x + 0.26, y + 0.59, z))], 0.021, PLASTIC, (54, 60, 70), sides=8, bend=0.03)
        mesh.beam((x - 0.03, y + 0.34, z), (x - 0.05, y + 0.6, z), 0.05, 0.016, PLASTIC, (92, 98, 106))
    for p in (x - 0.02, x + 0.3):
        mesh.rod((p, y + 0.31, z0 + 0.02), (p, y + 0.31, z1 - 0.02), 0.02, METAL, STEEL, 8)
    # Legs stand on the rails, a bar in front keeps the bags in place, life vests hang below in their red bags
    for z in (0.78, 1.62):
        z = math.copysign(z, z0 + z1)
        mesh.beam((x + 0.3, y + 0.31, z), (x + 0.34, y + 0.02, z), 0.034, 0.02, METAL, STEEL)
        mesh.beam((x - 0.02, y + 0.31, z), (x - 0.16, y + 0.02, z), 0.034, 0.02, METAL, STEEL)
        mesh.beam((x - 0.14, y + 0.05, z), (x + 0.3, y + 0.28, z), 0.022, 0.016, METAL, STEEL)
        mesh.box((x - 0.2, y + 0.006, z - 0.022), (x + 0.37, y + 0.026, z + 0.022), METAL, (150, 156, 162), 0.004)
    mesh.tube([np.array(p) for p in ((x + 0.3, y + 0.3, z0 + 0.06), (x + 0.39, y + 0.09, z0 + 0.06), (x + 0.39, y + 0.09, z1 - 0.06), (x + 0.3, y + 0.3, z1 - 0.06))], 0.009, METAL, STEEL, sides=6, bend=0.04)
    for i in range(3):
        z = z0 + place * (i + 0.5)
        mesh.box((x + 0.1, y + 0.235, z - 0.11), (x + 0.27, y + 0.3, z + 0.11), CLOTH, (196, 52, 34), 0.012)


def finish(x0, x1, sides, openings, doors):
    """Everything of the finished part. sides: windows of both sides. openings: (side, from, to, lowest and highest angle)."""
    cells = [(a, a + PITCH) for a in np.arange(x0, x1 - 0.1, PITCH)]
    for side in (-1, 1):
        holes = [h[1:] for h in openings if h[0] == side]
        marks = sorted({*(round(v, 4) for c in cells for v in c), *(v for h in holes for v in h[:2] if x0 < v < x1)})
        finished_wall([(a, b) for a, b in zip(marks, marks[1:]) if b - a > 0.004], [c[0] for c in cells], sides[side], holes, side)
        above_seats(x0, x1, side)
        for x, way in ((x0, -1.0), (x1, 1.0)):
            cut_edges(x, way, side, holes)
    for side, a, b, c, d in doors:
        door_from_inside(a, b, c, d, side, x0 < (a + b) / 2 < x1)
    carpet(x0, x1)
