"""Parts of the map "Aircraft hangar": the round body of an airliner that is still being built, its wings, an engine on its stand,
work platforms, jigs, roof trusses, a crane and the walls of the hall."""
import math

import numpy as np

import flugzeughalle_cabin as cabin
import map_kit as kit
from freight_yard_parts import cuts, glazing
from geometry import quads, unit
from map_kit import CLADDING, CONCRETE, DARK, GALVANIZED, METAL, PLASTER, WHITE, WOOD, YELLOW, Face, around, mesh, random, shade

# As on photos of fuselages on their way to the final assembly: glossy blue green primer, yellow tape around every opening, paper over the glass
PRIMER = ((90, 176, 160), (95, 181, 165), (86, 171, 156), (99, 185, 168))
TAPE, PAPER, STENCIL = (226, 196, 48), (222, 226, 224), (26, 34, 34)
BARE_METAL, FILM, LIVERY = (196, 200, 204), (120, 164, 206), (38, 72, 128)
PAINTED = (232, 235, 238)
JIG, PLATFORM = (52, 96, 150), (226, 172, 36)
STEEL_WHITE = (212, 216, 214)
MIDDLE_Y, RADIUS, INNER = 3.9, 2.42, 2.28
LOWEST = 2.4
FINISHED = cabin.FINISHED


# ---------- The body of the aircraft ----------

def turn_of(y, radius=RADIUS, middle=MIDDLE_Y):
    return math.asin(max(-1.0, min(1.0, (y - middle) / radius)))


def on_hull(x, angle, radius, side):
    """angle: 0 is the widest place, 90 degrees the crown. side: 1 is the south."""
    return np.array((x, MIDDLE_Y + math.sin(angle) * radius, side * math.cos(angle) * radius))


def patch(x0, x1, a0, a1, side, radius, material, tint, outward=True, step=math.radians(8)):
    """Curved piece of the skin."""
    count = max(1, round((a1 - a0) / step))
    angles = np.linspace(a0, a1, count + 1)
    points = np.array([[on_hull(x, a, radius, side) for a in angles] for x in (x0, x1)])
    normal = np.array([[(0, math.sin(a), side * math.cos(a)) for a in angles]] * 2) * (1 if outward else -1)
    mesh.add(material, points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(points.shape[0] * points.shape[1]).reshape(points.shape[:2])), tint)


def arc(x, a0, a1, side, inner, outer, wide, material, tint, sides="both"):
    """Curved bar around the hull, such as a frame. wide: its thickness along x."""
    count = max(2, round((a1 - a0) / math.radians(9)))
    angles = np.linspace(a0, a1, count + 1)
    for s in (-1, 1):
        points = np.array([[on_hull(x + s * wide / 2, a, r, side) for a in angles] for r in (inner, outer)])
        mesh.add(material, points.reshape(-1, 3), np.tile((s, 0.0, 0.0), (points.shape[0] * points.shape[1], 1)), quads(np.arange(2 * (count + 1)).reshape(2, count + 1)), tint)
    patch(x - wide / 2, x + wide / 2, a0, a1, side, inner, material, tint, False)


def rivets(points, normals, size=0.013, tint=(58, 122, 104)):
    """Small flat heads, one for each point."""
    points, normals = np.asarray(points), np.asarray(normals)
    right = np.tile((1.0, 0.0, 0.0), (len(points), 1))
    up = np.cross(normals, right)
    corners = np.stack([points + (right * a + up * b) * size / 2 + normals * 0.003 for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 1)
    faces = (np.arange(len(points))[:, None, None] * 4 + np.array([[0, 1, 2], [0, 2, 3]])).reshape(-1, 3)
    mesh.add(METAL, corners.reshape(-1, 3), np.repeat(normals, 4, axis=0), faces, tint)


def hull(x0, x1, openings, bay=1.0, doors=()):
    """Shell above the floor of the cabin. openings: (side, from, to, bottom, top) in metres, for doors and missing panels."""
    foot = turn_of(LOWEST)
    top = math.pi / 2
    # Heights at which the sheets meet
    sides = {}
    joints = [foot, turn_of(3.3), turn_of(4.62), math.radians(48), top]
    for side in (-1, 1):
        holes = [(a, b, turn_of(c), turn_of(d)) for s, a, b, c, d in openings if s == side]
        stations = sorted({x0, x1, *np.round(np.arange(x0, x1, bay * 2), 3), *(v for h in holes for v in h[:2])})
        closed = [(a, b, turn_of(c), turn_of(d)) for s, a, b, c, d in doors if s == side]
        windows = cabin.windows_between(x0, x1, holes + closed)
        pierced = holes + [(x - cabin.AROUND[0], x + cabin.AROUND[0], cabin.EYE - cabin.AROUND[1], cabin.EYE + cabin.AROUND[1]) for x in windows]
        for k, (low, high) in enumerate(zip(joints, joints[1:])):
            for start, end in zip(stations, stations[1:]):
                if end - start < 0.02:
                    continue
                luck = random.random()
                tint = shade(PRIMER[int(random.integers(0, 4))], random.uniform(0.97, 1.03))
                if luck > 0.95:
                    tint = shade(BARE_METAL, random.uniform(0.9, 1.0))
                elif luck > 0.92 and k in (1, 2):
                    tint = FILM
                cut = pierced if k == 1 else holes
                marks = sorted({start, end, *(v for h in cut for v in h[:2] if start < v < end)})
                for a, b in zip(marks, marks[1:]):
                    level = low
                    for _, _, c, d in sorted((h for h in cut if h[0] < (a + b) / 2 < h[1]), key=lambda h: h[2]):
                        if min(c, high) - level > 0.01:
                            patch(a, b, level, min(c, high), side, RADIUS, METAL, tint)
                        level = max(level, d)
                    if high - level > 0.01:
                        patch(a, b, level, high, side, RADIUS, METAL, tint)
                if k == 1:
                    for x in (x for x in windows if start <= x < end):
                        cabin.around_window(x, cabin.AROUND[0], cabin.EYE - cabin.AROUND[1], cabin.EYE + cabin.AROUND[1], side, RADIUS, cabin.GLASS, METAL, tint, True)
        # Rivets along the joints of the sheets and along every second frame
        places, ways = [], []

        def add(x, angle):
            if not any(h[0] - 0.02 < x < h[1] + 0.02 and h[2] - 0.01 < angle < h[3] + 0.01 for h in pierced):
                places.append(on_hull(x, angle, RADIUS, side))
                ways.append((0, math.sin(angle), side * math.cos(angle)))

        for angle in joints[1:-1]:
            for x in np.arange(x0 + 0.05, x1, 0.16):
                for off in (-0.012, 0.012):
                    add(x, angle + off)
        for x in np.arange(x0, x1 + 0.01, bay * 2):
            for angle in np.arange(foot + 0.03, top, 0.065):
                for off in (-0.03, 0.03):
                    add(x + off, angle)
        rivets(places, ways)
        # Dark gaps between the sheets
        for angle in joints[1:-1]:
            for a, b in ((p, q) for p, q in zip(stations, stations[1:]) if q - p > 0.02):
                if not any(h[0] - 0.01 < (a + b) / 2 < h[1] + 0.01 and h[2] < angle < h[3] for h in holes):
                    patch(a, b, angle - 0.0025, angle + 0.0025, side, RADIUS + 0.002, METAL, (34, 74, 64))
        for x in np.arange(x0 + bay * 2, x1 - 0.1, bay * 2):
            spans = [(foot, top)]
            for h in pierced:
                if h[0] - 0.01 < x < h[1] + 0.01:
                    spans = [s for p, q in spans for s in ((p, min(q, h[2])), (max(p, h[3]), q)) if s[1] - s[0] > 0.02]
            for p, q in spans:
                patch(x - 0.006, x + 0.006, p, q, side, RADIUS + 0.002, METAL, (34, 74, 64))
        for x in windows:
            done = cabin.is_finished(x, side)
            paper = None if done or random.random() > 0.3 else shade(PAPER, random.uniform(0.9, 1.0))
            cabin.window(x, side, done, shade(TAPE, random.uniform(0.92, 1.04)), paper)
        lining(x0, x1, holes, windows, side)
        tape_marks(x0, x1, holes, side)
        for a, b, c, d in holes:
            collar(a, b, c, d, side)
            cabin.frame_of_opening(a, b, c, d, side, FINISHED[0] < (a + b) / 2 < FINISHED[1])
        sides[side] = windows
    cabin.finish(*FINISHED, sides, [(s, a, b, turn_of(c), turn_of(d)) for s, a, b, c, d in openings], doors)
    # Thin edge below the skin, where the lower half will be joined
    for side in (-1, 1):
        for low, high in ((1.70, 1.90),):
            mesh.box((x0, LOWEST - 0.02, side * low), (x1, LOWEST + 0.08, side * high), METAL, shade(PRIMER[0], 0.7), 0)


def stencil(text, x, y, high, side, tint=STENCIL):
    """Number painted through a stencil onto the skin. x is where it begins, as one reads it."""
    # Which of the seven strokes a digit has: top, both upper sides, middle, both lower sides, bottom
    strokes = {"0": "1110111", "1": "0010010", "2": "1011101", "3": "1011011", "4": "0111010", "5": "1101011", "6": "1101111", "7": "1010010", "8": "1111111", "9": "1111011"}
    wide, bold = high * 0.5, high * 0.13
    places = ((0.16, 0.84, 1, 1), (0, 0, 0.55, 0.93), (1, 1, 0.55, 0.93), (0.16, 0.84, 0.5, 0.5), (0, 0, 0.07, 0.45), (1, 1, 0.07, 0.45), (0.16, 0.84, 0, 0))
    for i, digit in enumerate(text):
        for there, (a, b, low, up) in zip(strokes[digit], places):
            if there == "1":
                p, q = sorted(x + side * (i * high * 0.74 + share * wide + more) for share, more in ((a, -bold / 2 if a == b else 0), (b, bold / 2 if a == b else 0)))
                c, d = (y + share * high + more for share, more in ((low, -bold / 2 if low == up else 0), (up, bold / 2 if low == up else 0)))
                patch(p, q, turn_of(c), turn_of(d), side, RADIUS + 0.004, METAL, tint)


def closed_door(a, b, c, d, side):
    """Door that is in its place already: a gap all around, tape, a handle in its hollow and a small window. c and d are heights."""
    low, high = turn_of(c), turn_of(d)
    for p, q, m, n, lift, tint in ((a - 0.09, a - 0.02, c - 0.06, d + 0.06, 0.004, TAPE), (b + 0.02, b + 0.09, c - 0.06, d + 0.06, 0.004, TAPE), (a - 0.02, b + 0.02, d + 0.02, d + 0.08, 0.004, TAPE),
                                   (a - 0.015, a + 0.01, c, d, 0.005, (24, 44, 40)), (b - 0.01, b + 0.015, c, d, 0.005, (24, 44, 40)), (a, b, d - 0.01, d + 0.015, 0.005, (24, 44, 40)), (a, b, c - 0.015, c + 0.01, 0.005, (24, 44, 40)),
                                   (a + 0.12, a + 0.44, (c + d) / 2 - 0.3, (c + d) / 2 - 0.16, 0.005, (40, 84, 74)), (a + 0.15, a + 0.4, (c + d) / 2 - 0.25, (c + d) / 2 - 0.21, 0.02, BARE_METAL),
                                   ((a + b) / 2 - 0.09, (a + b) / 2 + 0.09, (c + d) / 2 + 0.2, (c + d) / 2 + 0.46, 0.006, (34, 42, 48))):
        patch(p, q, turn_of(m), turn_of(n), side, RADIUS + lift, METAL, tint)
    for y in (c + 0.35, d - 0.35):
        patch(b - 0.02, b + 0.12, turn_of(y - 0.05), turn_of(y + 0.05), side, RADIUS + 0.02, METAL, shade(BARE_METAL, 0.8))


def tape_marks(x0, x1, holes, side):
    """What the workers left on the skin: strips of tape, labels and cards with instructions."""
    for _ in range(46):
        x, y = random.uniform(x0 + 0.3, x1 - 0.6), random.uniform(2.55, 5.6)
        angle = turn_of(y)
        long, high, tint = ((0.3, 0.05, TAPE), (0.06, 0.22, TAPE), (0.2, 0.13, PAPER), (0.12, 0.09, (198, 74, 58)), (0.42, 0.26, TAPE), (0.34, 0.2, (58, 136, 114)))[int(random.integers(0, 6))]
        if any(h[0] - 0.7 < x < h[1] + 0.3 and h[2] - 0.12 < angle < h[3] + 0.12 for h in holes) or 3.75 < y + high and y < 4.5:
            continue
        patch(x, x + long, angle, turn_of(y + high), side, RADIUS + 0.0035, METAL, shade(tint, random.uniform(0.9, 1.03)))


def lining(x0, x1, holes, windows, side):
    """The inside where it is still raw: mats of insulation between frames and stringers, foil ducts and bundles of cables."""
    foot, top = turn_of(2.8, INNER), math.pi / 2
    start, end = FINISHED
    frames = cabin.frames_between(x0, x1)
    marks = sorted({x0, x1, start, end, *np.round(frames, 4), *(v for h in holes for v in h[:2])})
    low, high = cabin.EYE - 0.12, cabin.EYE + 0.12
    for a, b in zip(marks, marks[1:]):
        if b - a < 0.01 or cabin.is_finished((a + b) / 2, side):
            continue
        here = [x for x in windows if a < x < b]
        inside = [h for h in holes if h[0] < (a + b) / 2 < h[1]] + ([(a, b, low, high)] if here else [])
        tint = shade((184, 188, 192) if random.random() < 0.75 else (206, 186, 120), random.uniform(0.86, 1.0))
        level = foot
        for _, _, c, d in [*sorted(inside, key=lambda h: h[2]), (0, 0, top, top)]:
            if c - level > 0.01:
                patch(a, b, level, c, side, INNER, "cloth", shade(tint, random.uniform(0.95, 1.03)), False)
            level = max(level, d)
        if here:
            cabin.around_window(here[0], (b - a) / 2, low, high, side, INNER, (0.178, 0.234), "cloth", tint, False)
        # Seams of the mat and the buttons that hold it
        for angle in (0.42, 0.8, 1.15):
            if not any(h[2] - 0.03 < angle < h[3] + 0.03 for h in inside):
                patch(a, b, angle - 0.004, angle + 0.004, side, INNER - 0.003, "cloth", shade(tint, 0.6), False)
    for x in frames:
        if start - 0.1 < x < end + 0.1 and not cabin.beside_gap(x, side):
            continue
        high = turn_of(4.9, INNER) if start < x < end else top
        spans = [(foot, high)]
        for h in holes:
            if h[0] - 0.05 < x < h[1] + 0.05:
                spans = [s for p, q in spans for s in ((p, min(q, h[2])), (max(p, h[3]), q)) if s[1] - s[0] > 0.05]
        for p, q in spans:
            arc(x, p, q, side, INNER - 0.09, INNER + 0.02, 0.035, METAL, shade(PRIMER[0], 0.92))
    # Duct of the air conditioning, wrapped in silver foil
    ends = [on_hull(x, math.radians(54), INNER - 0.2, side) for x in np.arange(x0 + 0.2, start - 0.1, 0.9)]
    mesh.tube(ends, 0.085, METAL, (206, 210, 214), sides=9, bend=0.03)
    for angle in np.radians((-8, 14, 30, 46, 62, 80)):
        runs = []
        for a, b in zip(marks, marks[1:]):
            m = (a + b) / 2
            if (start <= m <= end and (angle > 0.4 or cabin.is_finished(m, side))) or any(h[0] < m < h[1] and h[2] - 0.03 < angle < h[3] + 0.03 for h in holes):
                continue
            if runs and abs(runs[-1][1] - a) < 0.001:
                runs[-1][1] = b
            else:
                runs.append([a, b])
        for a, b in runs:
            mesh.beam(on_hull(a, angle, INNER - 0.03, side), on_hull(b, angle, INNER - 0.03, side), 0.03, 0.04, METAL, shade(PRIMER[2], 0.85))
    # Bundles of cables under the roof, and one along the floor
    for k, angle in enumerate(np.radians((68, 71, 74, 76))):
        ends = [on_hull(x, angle, INNER - 0.12, side) for x in np.arange(x0 + 0.3, x1 - 0.2, 2.12)]
        ends = [p + (0, 0.02 * math.sin(i * 2.1 + k), 0) for i, p in enumerate(ends)]
        mesh.tube(ends, 0.012 + 0.003 * k, METAL, ((172, 74, 58), (60, 62, 66), (214, 214, 206), (206, 176, 84))[k], sides=5, bend=0.3)


def collar(a, b, c, d, side):
    """Frame of a door or of an opening, as deep as the hull."""
    tint = (206, 208, 206) if FINISHED[0] < (a + b) / 2 < FINISHED[1] else shade(PRIMER[1], 0.8)
    rows = np.linspace(c, d, 7)
    for x, way in ((a, 1.0), (b, -1.0)):
        points = np.array([[on_hull(x, angle, r, side) for angle in rows] for r in (INNER - 0.1, RADIUS + 0.03)])
        mesh.add(METAL, points.reshape(-1, 3), np.tile((way, 0.0, 0.0), (14, 1)), quads(np.arange(14).reshape(2, 7)), tint)
    for angle, way in ((c, 1.0), (d, -1.0)):
        points = np.array([[on_hull(x, angle, r, side) for x in (a, b)] for r in (INNER - 0.1, RADIUS + 0.03)])
        normal = np.array((0, math.cos(angle), -side * math.sin(angle))) * way
        mesh.add(METAL, points.reshape(-1, 3), [normal] * 4, [[0, 1, 3], [0, 3, 2]], tint)
    # Tape around it outside, so that nobody scratches the edge
    for p, q in ((a - 0.07, a), (b, b + 0.07)):
        patch(p, q, c - 0.02, d + 0.02, side, RADIUS + 0.03, METAL, TAPE)
    for p, q in ((c - 0.03, c), (d, d + 0.03)):
        patch(a - 0.07, b + 0.07, p, q, side, RADIUS + 0.03, METAL, TAPE)


def cabin_floor(x0, x1):
    """Floor panels above cross beams, which can be seen from below."""
    for i, x in enumerate(np.arange(x0, x1 - 0.01, 1.0)):
        for z0, z1 in ((-1.98, -0.67), (-0.65, 0.65), (0.67, 1.98)):
            tint = (176, 180, 178) if random.random() < 0.8 else (206, 170, 110)
            mesh.box((x + 0.006, 2.76, z0), (x + 0.994, 2.8, z1), METAL, shade(tint, random.uniform(0.9, 1.02)), 0, 1.0)
        mesh.box((x - 0.04, 2.44, -1.9), (x + 0.04, 2.76, 1.9), METAL, shade(PRIMER[i % 4], 0.85), 0)
    for z in (-1.3, -0.66, 0.0, 0.66, 1.3):
        mesh.box((x0, 2.58, z - 0.03), (x1, 2.72, z + 0.03), METAL, shade(PRIMER[1], 0.75), 0)
    mesh.box((x0, 2.735, -1.9), (x1, 2.75, 1.9), METAL, (52, 104, 90), 0)
    # Rails for the seats
    for z in (-1.05, -0.45, 0.45, 1.05):
        mesh.box((x0 + 0.2, 2.795, z - 0.02), (x1 - 0.2, 2.808, z + 0.02), METAL, (120, 122, 124), 0)
    for z, r, tint in ((-0.9, 0.06, GALVANIZED), (0.4, 0.045, (172, 74, 58)), (0.95, 0.075, (206, 206, 200))):
        mesh.rod((x0 + 0.2, 2.5, z), (x1 - 0.2, 2.5, z), r, METAL, tint, 9, False)


def end_wall(x, facing):
    """Round wall between the cabin and the nose or the tail."""
    angles = np.linspace(turn_of(LOWEST), math.pi - turn_of(LOWEST), 40)
    ring = [np.array((x, MIDDLE_Y + math.sin(a) * RADIUS, math.cos(a) * RADIUS)) for a in angles]
    for way in (1.0, -1.0):
        points = [np.array((x + way * 0.03, MIDDLE_Y, 0.0))] + [p + (way * 0.03, 0, 0) for p in ring]
        mesh.add(METAL, points, [(way, 0, 0)] * len(points), [[0, i, i + 1] for i in range(1, len(ring))] + [[0, len(ring), 1]], shade(PRIMER[1], 0.95))
    for z in np.linspace(-1.6, 1.6, 5):
        high = MIDDLE_Y + math.sqrt(INNER ** 2 - z * z) - 0.1
        mesh.box((x + min(0, facing * 0.09), LOWEST + 0.4, z - 0.03), (x + max(0, facing * 0.09), high, z + 0.03), METAL, shade(PRIMER[0], 0.85), 0)
    for y in (3.5, 4.4, 5.3):
        wide = math.sqrt(INNER ** 2 - (y - MIDDLE_Y) ** 2) - 0.08
        mesh.box((x + min(0, facing * 0.07), y - 0.025, -wide), (x + max(0, facing * 0.07), y + 0.025, wide), METAL, shade(PRIMER[2], 0.8), 0)


def loft(sections, material, tints, floor=None):
    """Smooth body through round sections (x, middle y, half height, half width). Nothing of it lies below floor."""
    angles = np.linspace(0, 2 * math.pi, 33)
    points = np.array([[(x, max(y + math.sin(a) * h, floor if floor is not None else -9), math.cos(a) * w) for a in angles] for x, y, h, w in sections])
    normal = np.cross(np.gradient(points, axis=0), np.gradient(points, axis=1))
    normal[:, 0] = normal[:, -1] = (normal[:, 0] + normal[:, -1]) / 2
    outward = points - np.array([[(s[0], s[1], 0)] for s in sections])
    normal *= np.where((normal * outward).sum(2, keepdims=True) < 0, -1, 1)
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    for i in range(len(sections) - 1):
        piece, ways = points[i:i + 2].reshape(-1, 3), normal[i:i + 2].reshape(-1, 3)
        mesh.add(material, piece, ways, quads(np.arange(66).reshape(2, 33)), tints[i % len(tints)])


def nose(plan, x0, x1):
    """Cockpit with its windows, whole and round down to the belly, and still without its paint."""
    long = x1 - x0
    shares = np.array((0, 0.14, 0.3, 0.46, 0.6, 0.73, 0.84, 0.92, 0.97, 1.0))
    size = np.sqrt(np.maximum(1 - shares ** 2.3, 0.0004))
    sections = [(x0 + long * s, MIDDLE_Y - 0.45 * s ** 2, RADIUS * r, RADIUS * r) for s, r in zip(shares, size)]
    loft(sections, METAL, [shade(PRIMER[i], 1.0) for i in (0, 0, 1, 1, 0, 0)] + [(196, 172, 118)] * 4)
    lower_wall(x0, -1.0)
    # Six panes in front of the pilots: they form a band around the nose, and the last one is cut off at its lower corner.
    def at(turn, up, side, lift):
        """Place on the skin, by the direction as seen from the seats and the height above the middle of the hull."""
        low, high = 0.0, 0.985
        for _ in range(40):
            s = (low + high) / 2
            r, rise = RADIUS * math.sqrt(1 - s ** 2.3), up + 0.45 * s ** 2
            wide = math.sqrt(max(r * r - rise * rise, 0))
            if r > rise and math.atan2(wide, long * (s - 0.2)) > turn:
                low = s
            else:
                high = s
        out = np.array((0.9 * s ** 1.3, rise / RADIUS, side * wide / RADIUS))
        out /= np.linalg.norm(out)
        return np.array((x0 + long * s, MIDDLE_Y + up, side * wide)) + out * lift, out

    # Direction of both edges, then the height of the lower and the upper corner at each of them
    panes = ((2, 34, 0.78, 1.42, 0.76, 1.36), (37, 60, 0.76, 1.35, 0.74, 1.30), (63, 82, 0.74, 1.29, 0.92, 1.16))
    for side in (-1, 1):
        for a0, a1, l0, h0, l1, h1 in panes:
            for edge, lift, tint in ((0.05, 0.008, shade(BARE_METAL, 0.72)), (0.0, 0.016, (24, 31, 38))):
                more = math.degrees(edge / 1.9)
                grid, out = [], []
                for share in np.linspace(0, 1, 6):
                    turn = math.radians(a0 - more + (a1 - a0 + 2 * more) * share)
                    for up in np.linspace(l0 + (l1 - l0) * share - edge, h0 + (h1 - h0) * share + edge, 5):
                        point, normal = at(turn, up, side, lift)
                        grid.append(point)
                        out.append(normal)
                mesh.add(METAL, np.array(grid), np.array(out), quads(np.arange(30).reshape(6, 5)), tint)
    for a, b, bottom, top, wide in ((0, 0.4, 1.55, 6.0, 2.2), (0.4, 0.8, 1.52, 5.4, 2.05), (0.8, 1, 2.3, 4.6, 1.2)):
        plan.hidden((x0 + long * a, 2.6, -wide), (x0 + long * b, top, wide), "round")
        plan.hidden((x0 + long * a, bottom, -wide * 0.88), (x0 + long * b, 2.6, wide * 0.88), "round")
    # Tape along the panes, and the seam where the cockpit has been joined
    for side in (-1, 1):
        for share in (0.012, 0.3):
            r = RADIUS * math.sqrt(1 - share ** 2.3) + 0.004
            angles = np.linspace(-math.pi / 2, math.pi / 2, 25)
            grid = np.array([[(x0 + long * share + w, MIDDLE_Y - 0.45 * share ** 2 + math.sin(t) * r, side * math.cos(t) * r) for t in angles] for w in (0, 0.03)])
            ways = np.array([[(0, math.sin(t), side * math.cos(t)) for t in angles]] * 2)
            mesh.add(METAL, grid.reshape(-1, 3), ways.reshape(-1, 3), quads(np.arange(50).reshape(2, 25)), (188, 200, 190))
    nose_gear(plan, x0 + 2.1)


def lower_wall(x, facing):
    """The wall between a part that is whole and the middle, which still misses its lower half: ribs, holes and the ends of pipes."""
    angles = np.linspace(math.pi - turn_of(2.5), 2 * math.pi + turn_of(2.5), 21)
    ring = [np.array((x, MIDDLE_Y + math.sin(a) * RADIUS, math.cos(a) * RADIUS)) for a in angles]
    mesh.add(METAL, [np.array((x, 2.5, 0.0)), *ring], [(facing, 0, 0)] * 22, [[0, i, i + 1] for i in range(1, 21)], shade(PRIMER[2], 0.8))
    for z in (-1.3, -0.65, 0.0, 0.65, 1.3):
        low = MIDDLE_Y - math.sqrt(RADIUS ** 2 - z * z) + 0.05
        if low < 2.45:
            mesh.box((x + min(0, facing * 0.07), low, z - 0.025), (x + max(0, facing * 0.07), 2.5, z + 0.025), METAL, shade(PRIMER[0], 0.9), 0)
    for z, y, r in ((-0.95, 2.2, 0.12), (-0.32, 2.05, 0.17), (0.32, 2.0, 0.13), (0.95, 2.2, 0.09)):
        mesh.lathe((x, y, z), (facing, 0, 0), [(0.0, r + 0.03), (0.02, r + 0.03), (0.02, r), (0.005, r), (0.005, 0.01)], METAL, TAPE if r > 0.15 else (40, 52, 50), 16)


def wheel(x, y, z, s, r, wide):
    """Tyre with its grooves on a bright rim. s: the side of its outer face along z."""
    half = wide / 2
    tyre = [(-half, r * 0.6), (-half, r * 0.9), (-half * 0.72, r * 0.985)]
    for groove in (-0.42, 0.0, 0.42):
        tyre += [(half * (groove - 0.09), r), (half * (groove - 0.07), r * 0.975), (half * (groove + 0.07), r * 0.975), (half * (groove + 0.09), r)]
    tyre += [(half * 0.72, r * 0.985), (half, r * 0.9), (half, r * 0.6)]
    mesh.lathe((x, y, z), (0, 0, s), tyre, METAL, (36, 36, 38), 36, False, exact=True)
    mesh.lathe((x, y, z), (0, 0, s), [(half * 0.96, r * 0.6), (half * 0.5, r * 0.52), (half * 0.35, r * 0.3), (half * 0.7, r * 0.26), (half * 0.75, 0.01)], METAL, (214, 216, 214), 30, exact=True)
    for k in range(9):
        t = 2 * math.pi * k / 9
        mesh.lathe((x + math.cos(t) * r * 0.42, y + math.sin(t) * r * 0.42, z + s * half * 0.4), (0, 0, s), [(0, r * 0.05), (0.03, r * 0.05), (0.03, 0.002)], METAL, (96, 100, 104), 6)
    mesh.lathe((x, y, z), (0, 0, -s), [(half * 0.9, r * 0.58), (half * 0.9, 0.02)], METAL, (150, 154, 156), 20)


def leg(x, z, bottom, top, r, lean=1.0):
    """Leg of a landing gear: the thick cylinder, the bright piston, the scissors that keep it straight, hoses and a strut to the side."""
    middle = bottom + (top - bottom) * 0.42
    mesh.rod((x, middle, z), (x, top, z), r, METAL, PAINTED, 18)
    mesh.lathe((x, middle, z), (0, 1, 0), [(-0.05, r * 0.8), (-0.05, r * 1.15), (0.03, r * 1.15), (0.03, r)], METAL, (188, 192, 194), 18)
    mesh.rod((x, bottom, z), (x, middle, z), r * 0.66, METAL, (226, 228, 230), 16)
    elbow = np.array((x - lean * r * 3.4, (bottom + middle) / 2 + 0.02, z))
    for y in (bottom + 0.05, middle + 0.05):
        for w in (-0.5, 0.5):
            mesh.beam((x - lean * r * 0.6, y, z + w * r), elbow + (0, 0, w * r * 0.4), r * 0.35, r * 0.5, METAL, (206, 210, 210))
    mesh.beam((x + lean * r * 0.8, middle + 0.2, z), (x + lean * (top - middle) * 0.72, top, z), r * 0.8, r * 0.7, METAL, PAINTED)
    for w, tint in ((-0.8, (30, 32, 34)), (0.8, (30, 32, 34)), (0.2, (172, 74, 58))):
        path = [(x - lean * r * 1.05, top - 0.05, z + w * r), (x - lean * r * 1.2, middle + 0.12, z + w * r), (x - lean * r * 2.0, (middle + bottom) / 2, z + w * r * 1.3), (x - lean * r * 0.8, bottom + 0.04, z + w * r)]
        mesh.tube([np.array(p) for p in path], 0.012, METAL, tint, sides=5, bend=0.05)


def nose_gear(plan, x):
    """Two small wheels below the cockpit, both flaps open."""
    plan.hidden((x - 0.42, 0, -0.42), (x + 0.42, 1.75, 0.42), "round")
    plan.hidden((x - 0.85, 1.38, -0.75), (x + 0.85, 1.6, 0.75), "round")
    leg(x, 0.0, 0.42, 1.9, 0.085)
    mesh.rod((x, 0.4, -0.27), (x, 0.4, 0.27), 0.055, METAL, (206, 210, 210), 12)
    for s in (-1, 1):
        wheel(x, 0.4, s * 0.24, s, 0.4, 0.22)
        mesh.beam((x - 0.75, 1.42, s * 0.46), (x + 0.75, 1.5, s * 0.46), 0.5, 0.025, METAL, shade(PRIMER[1], 1.0))
    mesh.box((x - 0.8, 1.5, -0.42), (x + 0.8, 1.66, 0.42), METAL, (30, 44, 42), 0)
    # Lamps for landing and rolling
    for z, y, r in ((-0.15, 1.12, 0.075), (0.15, 1.12, 0.075), (0.0, 0.86, 0.055)):
        mesh.lathe((x + 0.06, y, z), (1, 0, 0), [(0, 0.02), (0.03, r * 0.7), (0.1, r), (0.115, r), (0.112, r * 0.9)], METAL, (176, 180, 184), 18)
        mesh.lathe((x + 0.06, y, z), (1, 0, 0), [(0.1, r * 0.9), (0.108, 0.005)], METAL, (236, 240, 244), 18)
    mesh.beam((x + 0.07, 1.12, -0.16), (x + 0.07, 1.12, 0.16), 0.04, 0.04, METAL, PAINTED)
    # Red pin with its flag, so that the leg cannot fold
    mesh.box((x - 0.012, 0.62, 0.1), (x + 0.012, 1.0, 0.16), "cloth", (190, 40, 34), 0)


def tail(plan, x0, x1):
    """The back, already painted, with its fin and both tail planes. x0 is the end."""
    long = x1 - x0
    sections = [(x1 - long * s, MIDDLE_Y + 0.75 * s, RADIUS - 1.35 * s ** 1.3, RADIUS - 1.35 * s ** 1.3) for s in np.linspace(0, 1, 8)]
    loft(sections, METAL, [shade(PRIMER[2], 1.0), shade(PRIMER[0], 1.0)] + [PAINTED] * 6)
    lower_wall(x1, 1.0)
    end = sections[-1]
    mesh.lathe((x0 + 0.01, end[1], 0), (-1, 0, 0), [(0, end[2]), (0.03, end[2] - 0.12), (0.03, 0.01)], METAL, (84, 88, 92), 28)
    for a, b, bottom, top, wide in ((0, 0.25, 1.55, 6.2, 2.1), (0.25, 0.55, 2.0, 6.1, 1.85), (0.55, 1, 2.6, 5.9, 1.4)):
        plan.hidden((x1 - long * b, 2.7, -wide), (x1 - long * a, top, wide), "round")
        if bottom < 2.6:
            plan.hidden((x1 - long * b, bottom, -wide * 0.88), (x1 - long * a, 2.7, wide * 0.88), "round")
    # Fin and tail planes: (place along the span, front, back)
    fin = [(5.7, x1 - 0.5, x0 + 0.5), (7.6, x1 - 1.9, x0 + 0.35), (9.9, x1 - 3.4, x0 + 0.2)]
    for k, ((s0, f0, b0), (s1, f1, b1)) in enumerate(zip(fin, fin[1:])):
        foil(lambda x, s, out: (x, s, out), (s0, f0, b0), (s1, f1, b1), 0.24, LIVERY if k else PAINTED)
    mesh.box((x0 + 0.2, 9.86, -0.05), (x1 - 3.4, 9.92, 0.05), METAL, LIVERY, 0.02)
    for side in (-1, 1):
        foil(lambda x, s, out: (x, 5.0 + out, side * s), (1.2, x1 - 1.3, x0 + 0.5), (5.2, x1 - 2.8, x0 + 0.4), 0.2, PAINTED)
        plan.hidden((x0 + 0.4, 4.85, side * 1.2), (x1 - 2.0, 5.15, side * 5.2), "round")


def foil(at, low, high, thick, tint):
    """Tapered part with a round front edge and a sharp back edge, between two cuts (place, front x, back x)."""
    shares = np.array((0, 0.02, 0.07, 0.16, 0.3, 0.5, 0.75, 1.0))
    bulge = np.array((0, 0.34, 0.62, 0.87, 1.0, 0.86, 0.48, 0.04)) * thick / 2
    for side in (-1, 1):
        points = np.array([[at(front + (back - front) * s, place, side * b) for s, b in zip(shares, bulge)] for place, front, back in (low, high)], dtype=float)
        normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
        out = np.array(at(0, 0, side), dtype=float) - np.array(at(0, 0, 0), dtype=float)
        normal *= np.where((normal @ out)[..., None] < 0, -1, 1)
        normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
        mesh.add(METAL, points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(16).reshape(2, 8)), tint)


def wing(plan, x0, x1, z0, z1, y, tip):
    """Wing with a flat top one can walk on. Its front edge is at x1. tip: side that is still open, -1 is the north, 1 the south."""
    plan.hidden((x0, y - 0.5, z0), (x1, y, z1), "round")
    long = x1 - x0
    # The front edge is round, the back edge thin.
    shares = np.array((0, 0.006, 0.02, 0.05, 0.12, 0.25, 0.45, 0.7, 0.9, 1.0))
    under = np.array((0.16, 0.27, 0.36, 0.44, 0.5, 0.52, 0.48, 0.34, 0.17, 0.08))
    columns = max(2, round(long / 2.0))
    rows = max(1, round((z1 - z0) / 1.8))
    for i in range(columns):
        for j in range(rows):
            a, b = x0 + long * i / columns, x0 + long * (i + 1) / columns
            c, d = z0 + (z1 - z0) * j / rows, z0 + (z1 - z0) * (j + 1) / rows
            tint = shade(BARE_METAL if random.random() < 0.2 else (186, 190, 178) if (i + j) % 2 else (176, 184, 160), random.uniform(0.92, 1.03))
            mesh.box((a + 0.004, y - 0.04, c + 0.004), (b - 0.004, y, d - 0.004), METAL, tint, 0, 0.95)
    mesh.box((x0 + 0.01, y - 0.05, z0 + 0.01), (x1 - 0.01, y - 0.03, z1 - 0.01), METAL, (70, 76, 60), 0)
    for j in range(rows):
        c, d = z0 + (z1 - z0) * j / rows, z0 + (z1 - z0) * (j + 1) / rows
        points = np.array([[(x1 - long * s, y - u, z) for s, u in zip(shares, under)] for z in (c, d)])
        normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
        normal *= np.where(normal[..., 1:2] > 0, -1, 1)
        normal /= np.linalg.norm(normal, axis=2, keepdims=True)
        mesh.add(METAL, points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(20).reshape(2, 10)), shade(PRIMER[j % 4], 0.95))
        # Polished front edge
        nose_line = np.array([[(x1 - 0.02 + 0.1 * math.sin(t), y - 0.08 + 0.08 * math.cos(t), z) for t in np.linspace(0, math.pi, 7)] for z in (c, d)])
        ways = np.array([[(math.sin(t), math.cos(t), 0) for t in np.linspace(0, math.pi, 7)]] * 2)
        mesh.add(METAL, nose_line.reshape(-1, 3), ways.reshape(-1, 3), quads(np.arange(14).reshape(2, 7)), BARE_METAL)
    mesh.box((x0, y - 0.09, z0), (x0 + 0.01, y, z1), METAL, shade(PRIMER[0], 0.8), 0)
    # Fairings of the flap tracks below the back edge, slats at the front
    for z in np.arange(z0 + 1.1, z1 - 0.4, 2.3):
        sections = [(x0 - 0.02 + 2.6 * s, y - 0.24 - 0.12 * math.sin(math.pi * min(1, s * 1.2)), 0.02 + 0.15 * math.sin(math.pi * s) ** 0.7, 0.015 + 0.12 * math.sin(math.pi * s) ** 0.7) for s in np.linspace(0.01, 0.99, 9)]
        first = len(mesh.pieces)
        loft(sections, METAL, [shade(PAINTED, 0.94)])
        for piece in mesh.pieces[first:]:
            piece["positions"] = piece["positions"] + (0, 0, z)
    # Behind the raised back edge lies what moves the flaps: a green shaft with its gears, pipes and a strip full of holes
    lime = (112, 176, 44)
    mesh.rod((x0 + 0.62, y - 0.3, z0 + 0.1), (x0 + 0.62, y - 0.3, z1 - 0.1), 0.028, METAL, lime, 10)
    for off, down, r, tint in ((0.5, 0.24, 0.012, (206, 210, 212)), (0.45, 0.245, 0.009, (172, 74, 58)), (0.76, 0.26, 0.014, (40, 42, 46))):
        mesh.rod((x0 + off, y - down, z0 + 0.1), (x0 + off, y - down, z1 - 0.1), r, METAL, tint, 6, False)
    mesh.box((x0 + 0.2, y - 0.33, z0 + 0.06), (x0 + 0.215, y - 0.16, z1 - 0.06), METAL, (206, 210, 206), 0)
    for z in np.arange(z0 + 0.2, z1 - 0.1, 0.3):
        for way in (-1, 1):
            mesh.lathe((x0 + (0.2 if way < 0 else 0.215), y - 0.25, z), (way, 0, 0), [(0.002, 0.034), (0.003, 0.002)], METAL, (30, 34, 32), 10)
    for z in np.arange(z0 + 0.55, z1 - 0.3, 1.15):
        mesh.lathe((x0 + 0.62, y - 0.3, z - 0.09), (0, 0, 1), [(0, 0.03), (0, 0.065), (0.05, 0.075), (0.13, 0.075), (0.18, 0.05), (0.18, 0.03)], METAL, shade(lime, 0.85), 14)
        mesh.beam((x0 + 0.62, y - 0.3, z), (x0 + 0.66, y - 0.1, z), 0.07, 0.03, METAL, (196, 200, 188))
        mesh.beam((x0 + 0.6, y - 0.32, z + 0.14), (x0 + 0.21, y - 0.22, z + 0.14), 0.035, 0.035, METAL, (214, 216, 216))
        mesh.box((x0 + 0.7, y - 0.37, z - 0.3), (x0 + 0.84, y - 0.2, z - 0.12), METAL, (156, 162, 156), 0.012, 0.9)
    for z in np.arange(z0 + 0.05, z1 - 0.5, 2.7):
        mesh.box((x1 - 0.42, y - 0.001, z + 0.02), (x1 - 0.405, y + 0.003, min(z + 2.66, z1 - 0.02)), METAL, (62, 68, 66), 0)
    # The open end shows the box of the wing with its ribs.
    z = z0 if tip < 0 else z1
    outline = [(x1 - long * s, y - u) for s, u in zip(shares, under)]
    top = [(x, y - 0.02) for x, _ in outline]
    points = np.array([[(px, py, z) for px, py in top], [(px, py, z) for px, py in outline]])
    mesh.add(METAL, points.reshape(-1, 3), np.tile((0, 0, float(tip)), (20, 1)), quads(np.arange(20).reshape(2, 10)), shade(PRIMER[3], 0.9))
    for s in np.linspace(0.12, 0.72, 8):
        x = x1 - long * s
        deep = float(np.interp(s, shares, under))
        mesh.lathe((x, y - 0.03 - deep / 2, z), (0, 0, tip), [(0, deep * 0.34), (0.012, deep * 0.3), (0.012, 0.01)], METAL, (44, 48, 40), 14)
    # Lines nobody may step across, and the holes of the tanks
    for a, b in (((x0 + 0.9, z0 + 0.3), (x0 + 0.9, z1 - 0.3)), ((x1 - 1.1, z0 + 0.3), (x1 - 1.1, z1 - 0.3))):
        kit.line(a, b, 0.05, (30, 32, 34), y)
    places, ways = [], []
    for j in range(1, rows):
        z = z0 + (z1 - z0) * j / rows
        for x in np.arange(x0 + 0.1, x1 - 0.05, 0.14):
            for off in (-0.03, 0.03):
                places.append((x, y - 0.001, z + off))
                ways.append((0, 1.0, 0))
    for i in range(1, columns):
        x = x0 + long * i / columns
        for z in np.arange(z0 + 0.1, z1 - 0.05, 0.14):
            for off in (-0.03, 0.03):
                places.append((x + off, y - 0.001, z))
                ways.append((0, 1.0, 0))
    rivets(places, ways, 0.016, (126, 130, 122))


def engine(low, high, axis=0, bare=False):
    """Jet engine that fills a box: the round cover, bent blades of its fan, the hot core with its pipes and a yellow stand. bare: without its cover, as it comes from the supplier."""
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    long, across = high[axis] - low[axis], 2 - axis
    way = np.zeros(3)
    way[axis] = 1.0
    r = min(high[across] - low[across], high[1] - low[1] - 0.12) / 2
    start = (low + high) / 2
    start[1], start[axis] = high[1] - r, low[axis]
    side, up = np.zeros(3), np.array((0, 1.0, 0))
    side[across] = 1.0

    def around_core(share, turn, far):
        return start + way * long * share + (side * math.cos(turn) + up * math.sin(turn)) * r * far

    if bare:
        # Only the ring around the fan, with its flanges and bolts
        mesh.lathe(start, way, [(0, r * 0.9), (0, r * 0.99), (long * 0.02, r * 0.99), (long * 0.021, r * 0.93), (long * 0.14, r * 0.92), (long * 0.141, r * 0.99), (long * 0.165, r * 0.99), (long * 0.166, r * 0.93), (long * 0.33, r * 0.92), (long * 0.331, r), (long * 0.35, r), (long * 0.351, r * 0.6)], METAL, (150, 158, 156), 40, False)
        mesh.lathe(start, way, [(0, r * 0.9), (long * 0.17, r * 0.88)], METAL, (112, 118, 122), 40, False, True)
        mesh.lathe(start, way, [(long * 0.17, r * 0.935), (long * 0.32, r * 0.935)], METAL, (92, 104, 84), 40, False)
        inlet, behind = r * 0.88, 0.35
        for k in range(36):
            t = 2 * math.pi * k / 36
            mesh.lathe(around_core(0.335, t, 0.965), way, [(0.0, 0.016), (long * 0.03, 0.016), (long * 0.03, 0.002)], METAL, (96, 100, 104), 6)
    else:
        mesh.lathe(start, way, [(long * 0.05, r * 0.82), (long * 0.015, r * 0.835), (0, r * 0.865), (long * 0.012, r * 0.905), (long * 0.05, r * 0.95), (long * 0.1, r * 0.98)], METAL, (222, 226, 230), 44, False)
        mesh.lathe(start, way, [(long * 0.1, r * 0.98), (long * 0.2, r), (long * 0.36, r * 0.995)], METAL, PAINTED, 44, False)
        mesh.lathe(start, way, [(long * 0.363, r * 0.994), (long * 0.5, r * 0.97), (long * 0.62, r * 0.9)], METAL, PAINTED, 44, False)
        for share, wide in ((0.1, 0.004), (0.36, 0.006)):
            mesh.lathe(start, way, [(long * (share - wide), r * 1.001), (long * (share + wide), r * 1.001)], METAL, (70, 76, 80), 44, False)
        mesh.lathe(start, way, [(long * 0.62, r * 0.9), (long * 0.621, r * 0.86), (long * 0.5, r * 0.84)], METAL, (120, 126, 130), 44)
        mesh.lathe(start, way, [(long * 0.05, r * 0.82), (long * 0.14, r * 0.85)], METAL, (112, 118, 122), 44, False, True)
        # Hinge line of both halves, latches below and a warning in red around the inlet
        for t in (-math.pi / 2, math.pi / 2):
            p = [around_core(share, t, far + 0.004) for share, far in ((0.12, 0.985), (0.2, 1.0), (0.36, 0.995), (0.5, 0.97), (0.61, 0.905))]
            for m, n in zip(p, p[1:]):
                mesh.beam(m, n, 0.012, 0.012, METAL, (70, 76, 80))
        mesh.lathe(start, way, [(long * 0.215, r * 1.002), (long * 0.228, r * 1.002)], METAL, (186, 44, 38), 44, False)
        inlet, behind = r * 0.83, 0.62
    # Fan: every blade is twisted and swept, dark carbon with an edge of titanium
    mesh.lathe(start + way * long * 0.17, way, [(0, 0.02), (0.002, inlet)], METAL, (18, 20, 22), 40)
    count, steps = 20, 6
    for i in range(count):
        grid, normals = [], []
        for j in range(steps):
            f = j / (steps - 1)
            far, twist = 0.24 + (inlet / r - 0.25) * f, 0.35 + 0.85 * f
            half = r * (0.075 + 0.085 * math.sin(math.pi * min(1, f * 0.8 + 0.12)))
            t = 2 * math.pi * i / count + 0.10 * math.sin(math.pi * f) - 0.12 * f * f
            out, turn = side * math.cos(t) + up * math.sin(t), -side * math.sin(t) + up * math.cos(t)
            along = way * math.cos(twist) + turn * math.sin(twist)
            middle = start + way * (long * 0.115 - r * 0.05 * math.sin(math.pi * f)) + out * r * far
            grid.append([middle - along * half, middle - along * half * 0.86, middle, middle + along * half])
            face = unit(np.cross(along, out))
            normals.append([(-face if face @ way > 0 else face)] * 4)
        grid, normals = np.array(grid), np.array(normals)
        for m, n, tint in ((0, 2, (196, 200, 204)), (1, 4, (58, 62, 68))):
            size = n - m
            for way_out in (1, -1):
                mesh.add(METAL, grid[:, m:n].reshape(-1, 3), way_out * normals[:, m:n].reshape(-1, 3), quads(np.arange(steps * size).reshape(steps, size)), shade(tint, 0.94 + 0.1 * (i % 2)))
    # Spinner with its white spiral
    cone = [(long * 0.03, 0.004), (long * 0.045, r * 0.07), (long * 0.08, r * 0.17), (long * 0.12, r * 0.245)]
    mesh.lathe(start, way, cone, METAL, (40, 43, 46), 26)
    spiral = []
    for f in np.linspace(0.25, 0.8, 12):
        share, far = np.interp(f, (0, 0.33, 0.66, 1), [c[0] / long for c in cone]), np.interp(f, (0, 0.33, 0.66, 1), [c[1] / r for c in cone])
        spiral.append(around_core(share, 5.2 * f, far + 0.006))
    mesh.tube(spiral, 0.011, METAL, WHITE, sides=5, bend=0.01)
    # Core: compressor, burner, turbine, nozzle and its plug
    hot = (164, 138, 108)
    for shares, tint in ((((behind - 0.02, 0.62), (behind, 0.5), (behind + 0.05, 0.46)), (170, 174, 172)), (((behind + 0.05, 0.46), (behind + 0.12, 0.4), (0.76, 0.4)), (186, 188, 186)), (((0.76, 0.4), (0.765, 0.45), (0.78, 0.45), (0.785, 0.42), (0.86, 0.47), (0.865, 0.5), (0.88, 0.5), (0.885, 0.46)), hot), (((0.885, 0.46), (0.94, 0.42), (0.965, 0.36), (0.965, 0.34), (0.9, 0.36)), (122, 104, 88)), (((0.9, 0.22), (0.95, 0.19), (1.0, 0.03)), (138, 116, 96))):
        mesh.lathe(start, way, [(long * p, r * q) for p, q in shares], METAL, tint, 32)
    for share in np.arange(behind + 0.14, 0.75, 0.045):
        mesh.lathe(start, way, [(long * share, r * 0.4), (long * share, r * 0.43), (long * (share + 0.008), r * 0.43), (long * (share + 0.008), r * 0.4)], METAL, (142, 146, 146), 32)
    # Pipes and cables run along the core and around it, the gearbox hangs below
    tints = ((206, 210, 212), (184, 160, 108), (150, 154, 158), (206, 176, 84), (40, 42, 46), (172, 74, 58))
    count = 12 if bare else 7
    for k in range(count):
        turn = 2 * math.pi * k / count + random.uniform(-0.1, 0.1)
        a, b = behind + random.uniform(0.02, 0.1), random.uniform(0.7, 0.86)
        bent = random.uniform(-0.5, 0.5)
        path = [around_core(a, turn, 0.47), around_core(a + 0.03, turn, 0.52), around_core((a + b) / 2, turn + bent * 0.3, 0.49), around_core((a + b) / 2 + 0.03, turn + bent, 0.5), around_core(b, turn + bent, 0.53), around_core(b + 0.02, turn + bent, 0.45)]
        mesh.tube(path, random.uniform(0.01, 0.028), METAL, tints[k % 6], sides=7, bend=0.03)
    for k in range(5 if bare else 2):
        share, first = behind + 0.12 + 0.065 * k, random.uniform(0, 3)
        mesh.tube([around_core(share + 0.012 * math.sin(3 * t), t, 0.475 + 0.012 * k) for t in np.linspace(first, first + random.uniform(2.6, 5.4), 10)], 0.014 + 0.004 * (k % 3), METAL, tints[(k + 2) % 6], sides=6, bend=0.1)
    for share, turn, size in ((behind + 0.1, -1.57, (0.16, 0.17, 0.24)), (behind + 0.2, -1.75, (0.12, 0.14, 0.17)), (behind + 0.16, -0.7, (0.1, 0.1, 0.1)), (behind + 0.13, 3.4, (0.13, 0.09, 0.12)), (behind + 0.24, 0.5, (0.11, 0.08, 0.1))):
        p, half = around_core(share, turn, 0.54), np.array((size[0] * long * 0.4, size[1] * r, size[2] * r) if axis == 0 else (size[2] * r, size[1] * r, size[0] * long * 0.4))
        mesh.box(p - half, p + half, METAL, (156, 162, 156), 0.015, 0.8)
        mesh.lathe(p + way * half[axis], way, [(0, r * 0.08), (r * 0.14, r * 0.08), (r * 0.15, 0.01)], METAL, (112, 118, 120), 14)
    if bare:
        low_turbine(start, way, long, r, around_core, tints)
    # Stand on wheels
    foot = low[1]
    for s in (-0.8, 0.8):
        a, b = start + side * s * r + way * long * 0.12, start + side * s * r + way * long * 0.9
        a[1] = b[1] = foot + 0.2
        mesh.beam(a, b, 0.1, 0.12, METAL, YELLOW)
        for p in (a, b):
            q = start + way * ((p - start) @ way) + side * s * r * 0.7
            q[1] = start[1] - r * (0.71 if p is a else 0.3)
            mesh.beam(p, q, 0.08, 0.08, METAL, YELLOW)
            mesh.lathe(p - (0, 0.1, 0) - side * 0.03, side, [(0, 0.09), (0.06, 0.09)], METAL, (34, 34, 36), 14)
    for share in (0.12, 0.5, 0.9):
        a = start + way * long * share + side * r * 0.8
        b = start + way * long * share - side * r * 0.8
        a[1] = b[1] = foot + 0.2
        mesh.beam(a, b, 0.09, 0.1, METAL, YELLOW)


def low_turbine(start, way, long, r, around_core, tints):
    """What shows only without the covers: vanes behind the fan, the wide case of the last turbine in its cage of cooling pipes, the frame with the dome at its end, the bright pipes for hot air."""
    for k in range(12):
        t = 2 * math.pi * k / 12 + 0.13
        mesh.beam(around_core(0.36, t, 0.5), around_core(0.345, t, 0.95), long * 0.05, r * 0.035, METAL, (176, 180, 176))
    # Case of the turbine: a flange with bolts on both ends, pipes around it between them
    case = [(0.7, 0.4), (0.715, 0.58), (0.72, 0.66), (0.735, 0.66), (0.736, 0.6), (0.88, 0.7), (0.881, 0.76), (0.896, 0.76), (0.897, 0.71), (0.985, 0.7), (0.99, 0.72), (0.997, 0.72), (0.997, 0.67)]
    mesh.lathe(start, way, [(long * a, r * b) for a, b in case], METAL, (150, 136, 120), 40, False)
    mesh.lathe(start, way, [(long * 0.9, r * 0.66), (long * 0.997, r * 0.67)], METAL, (112, 100, 90), 40, False, True)
    for share, far, count in ((0.735, 0.63, 30), (0.896, 0.735, 34)):
        for k in range(count):
            mesh.lathe(around_core(share, 2 * math.pi * k / count, far), way, [(0.0, 0.012), (0.022, 0.012), (0.022, 0.002)], METAL, (206, 208, 208), 6, exact=True)
    for k in range(6):
        share = 0.752 + 0.021 * k
        mesh.tube([around_core(share, t, 0.655 + 0.0145 * k) for t in np.linspace(-1.25, 4.4, 13)], 0.017, METAL, (126, 122, 118), sides=6, bend=0.12)
    for t in (-0.5, 1.0, 2.5, 3.9):
        mesh.beam(around_core(0.735, t, 0.68), around_core(0.89, t, 0.775), r * 0.1, r * 0.03, METAL, (188, 190, 188))
    # Frame at the end: vanes that lean, and the dome with its bolts
    mesh.lathe(start, way, [(long * 0.9, 0.02), (long * 0.901, r * 0.68)], METAL, (30, 28, 28), 32)
    for k in range(16):
        t = 2 * math.pi * k / 16
        mesh.beam(around_core(0.955, t, 0.4), around_core(0.955, t + 0.16, 0.68), long * 0.06, r * 0.022, METAL, (168, 152, 134))
    mesh.lathe(start, way, [(long * 0.91, r * 0.44), (long * 0.985, r * 0.44), (long * 0.99, r * 0.41), (long * 1.0, r * 0.26), (long * 1.003, r * 0.1), (long * 1.003, 0.005)], METAL, (158, 146, 134), 32)
    for k in range(20):
        mesh.lathe(around_core(0.986, 2 * math.pi * k / 20, 0.425), way, [(0.0, 0.01), (0.018, 0.01), (0.018, 0.002)], METAL, (212, 212, 210), 6, exact=True)
    # Two bright pipes for hot air climb around the core and meet below
    for turn, far in ((0.0, 0.62), (math.pi, 0.6)):
        s = 1 if turn == 0 else -1
        path = [around_core(0.69, math.pi / 2 - s * 0.2, 0.5), around_core(0.69, math.pi / 2 - s * 0.5, far), around_core(0.68, math.pi / 2 - s * 1.2, far), around_core(0.67, math.pi / 2 - s * 1.9, far), around_core(0.6, math.pi / 2 - s * 2.5, far - 0.03), around_core(0.47, math.pi / 2 - s * 2.6, 0.5)]
        mesh.tube(path, 0.05, METAL, (208, 210, 210), sides=12, bend=0.09)
        for p in path[1:4]:
            mesh.lathe(p - way * 0.0, way, [(-0.012, 0.056), (0.012, 0.056)], METAL, (168, 170, 168), 12)
    # Thin pipes with their clamps cross the whole core
    for k in range(20):
        t, a = random.uniform(0, 2 * math.pi), random.uniform(0.4, 0.5)
        b, far, bent = a + random.uniform(0.12, 0.22), random.uniform(0.5, 0.57), random.choice((-0.6, -0.35, 0.35, 0.6))
        mesh.tube([around_core(a, t, 0.44), around_core(a + 0.02, t, far), around_core((a + b) / 2, t, far), around_core((a + b) / 2, t + bent, far), around_core(b, t + bent, far), around_core(b + 0.01, t + bent, 0.44)], random.choice((0.007, 0.009, 0.013)), METAL, tints[k % 6], sides=6, bend=0.025)
        mesh.box(around_core(b, t + bent, far) - 0.018, around_core(b, t + bent, far) + 0.018, METAL, (196, 198, 198), 0.004)
    # Red covers keep dirt out of open ends until the engine hangs in its place
    for share, t, far in ((0.71, 0.9, 0.7), (0.8, 2.0, 0.76), (0.44, 2.6, 0.55), (0.52, -0.3, 0.57), (0.3, 1.9, 0.96)):
        p = around_core(share, t, far)
        out = unit(p - around_core(share, t, 0.0))
        mesh.lathe(p - out * 0.03, out, [(0, 0.045), (0.05, 0.045), (0.056, 0.038), (0.056, 0.002)], METAL, (196, 32, 30), 14)


# ---------- Platforms and stands ----------

def grating(x0, z0, x1, z1, y, tint=(150, 154, 156)):
    """Deck of a platform: a sheet with a pattern in a yellow frame."""
    mesh.box((x0 + 0.06, y - 0.05, z0 + 0.06), (x1 - 0.06, y - 0.004, z1 - 0.06), METAL, tint, 0, 0.9)
    for low, high in (((x0, y - 0.22, z0), (x1, y, z0 + 0.06)), ((x0, y - 0.22, z1 - 0.06), (x1, y, z1)), ((x0, y - 0.22, z0 + 0.06), (x0 + 0.06, y, z1 - 0.06)), ((x1 - 0.06, y - 0.22, z0 + 0.06), (x1, y, z1 - 0.06))):
        mesh.box(low, high, METAL, PLATFORM, 0.006, 1.2)
    for x in np.arange(x0 + 0.8, x1 - 0.3, 0.8):
        mesh.box((x - 0.03, y - 0.2, z0 + 0.06), (x + 0.03, y - 0.05, z1 - 0.06), METAL, shade(PLATFORM, 0.8), 0)


def pipes_on_wall(face, a, b, y=3.3):
    """A duct for cables with pipes above it, all along a wall and higher than its doors."""
    face.box(a, y, b, y + 0.1, 0, 0.07, METAL, (206, 210, 212), 0)
    for k, tint in enumerate(((84, 128, 168), (206, 176, 84), (150, 156, 160))):
        face.box(a, y + 0.35 + 0.13 * k, b, y + 0.41 + 0.13 * k, 0.03, 0.09, METAL, tint, 0)
    for x in np.arange(a + 0.6, b, 2.2):
        face.box(x - 0.025, y + 0.28, x + 0.025, y + 0.74, 0, 0.1, METAL, (98, 106, 112), 0)


def life_on_wall(face, a, b, base=0.0, seed=0):
    """What hangs on a wall of a factory: cabinets, boards with plans, signs, hoses, shelves with small boxes."""
    luck = np.random.default_rng(seed)
    y = base + 3.3
    x = a + luck.uniform(0.3, 0.8)
    order = list(luck.permutation(7))
    while x < b - 0.7:
        kind = order.pop(0)
        order.append(kind)
        if kind == 0 and x + 1.8 < b:
            # Board with drawings and notes
            face.box(x, base + 1.15, x + 1.7, base + 2.25, 0, 0.03, METAL, (180, 184, 188), 0)
            face.box(x + 0.03, base + 1.18, x + 1.67, base + 2.22, 0.03, 0.033, PLASTER, (236, 238, 238), 0)
            for i in range(9):
                p, q = x + 0.08 + 0.53 * (i % 3) + luck.uniform(0, 0.08), base + 1.24 + 0.32 * (i // 3) + luck.uniform(0, 0.03)
                tint = ((250, 250, 244), (250, 250, 244), (176, 206, 232), (244, 224, 130), (232, 180, 170))[int(luck.integers(0, 5))]
                w, h = luck.uniform(0.2, 0.38), luck.uniform(0.18, 0.26)
                face.box(p, q, p + w, q + h, 0.033, 0.036, PLASTER, tint, 0)
                for k in range(2):
                    face.box(p + 0.02, q + 0.06 + 0.06 * k, p + w * luck.uniform(0.5, 0.9), q + 0.07 + 0.06 * k, 0.036, 0.037, METAL, (84, 92, 110), 0)
            x += 2.2
        elif kind == 1 and x + 1.0 < b:
            # Cabinet for power with its cable to the duct
            face.box(x, base + 1.0, x + 0.8, base + 2.1, 0, 0.12, METAL, (196, 200, 198), 0.01)
            face.box(x + 0.03, base + 1.03, x + 0.77, base + 2.07, 0.12, 0.128, METAL, (206, 210, 208), 0.003)
            face.box(x + 0.7, base + 1.5, x + 0.73, base + 1.62, 0.128, 0.145, METAL, (52, 56, 60), 0)
            face.box(x + 0.36, base + 2.1, x + 0.42, y, 0.01, 0.06, METAL, (60, 64, 68), 0)
            face.decal("panel", x + 0.36, base + 1.75, 0.34, 0.34, out=0.13)
            x += 1.3
        elif kind == 2:
            face.decal("extinguisher", x + 0.2, base + 2.1, 0.3, 0.3)
            face.box(x + 0.04, base + 0.9, x + 0.36, base + 1.7, 0, 0.13, METAL, (186, 40, 34), 0.012)
            x += 0.9
        elif kind == 3 and x + 1.5 < b:
            # Shelf with boxes for screws
            for row in range(3):
                q = base + 1.2 + 0.34 * row
                face.box(x, q - 0.025, x + 1.36, q, 0, 0.13, METAL, (150, 156, 160), 0)
                for i in range(6):
                    if luck.random() < 0.88:
                        face.box(x + 0.02 + 0.225 * i, q, x + 0.22 + 0.225 * i, q + 0.17, 0.01, 0.128, METAL, ((52, 96, 160), (52, 96, 160), (196, 52, 40), (226, 176, 40))[int(luck.integers(0, 4))], 0)
            x += 1.8
        elif kind == 4:
            # Reel for compressed air, its hose hangs down
            m = face.point(x + 0.35, base + 2.3, 0.02)
            mesh.lathe(m, face.normal, [(0, 0.1), (0.02, 0.27), (0.03, 0.27), (0.03, 0.2), (0.1, 0.2), (0.1, 0.27), (0.11, 0.27), (0.12, 0.05)], METAL, (206, 60, 44), 20, exact=True)
            hose = [face.point(x + 0.15, base + 2.3, 0.08), face.point(x + 0.14, base + 1.5, 0.08), face.point(x + 0.24, base + 1.2, 0.09), face.point(x + 0.36, base + 1.4, 0.08)]
            mesh.tube(hose, 0.014, METAL, (44, 90, 160), sides=6, bend=0.1)
            x += 1.1
        elif kind == 5 and x + 1.2 < b:
            # Tools on a board
            face.box(x, base + 1.15, x + 1.1, base + 2.0, 0, 0.02, METAL, (76, 104, 140), 0)
            for i in range(9):
                p, h = x + 0.08 + 0.11 * i, luck.uniform(0.18, 0.5)
                tint = ((206, 210, 212), (196, 52, 40), (226, 176, 40), (60, 64, 68))[int(luck.integers(0, 4))]
                face.box(p, base + 1.9 - h, p + 0.03, base + 1.9, 0.02, 0.045, METAL, tint, 0)
                face.box(p - 0.015, base + 1.84, p + 0.045, base + 1.9, 0.02, 0.05, METAL, (150, 156, 160), 0)
            x += 1.6
        elif kind == 6 and x + 0.8 < b:
            # Signs: what one has to wear here, and a warning
            for i, tint in enumerate(((36, 92, 170), (36, 92, 170), (232, 190, 40))):
                face.box(x, base + 1.35 + 0.34 * i, x + 0.3, base + 1.65 + 0.34 * i, 0, 0.008, METAL, tint, 0)
                face.box(x + 0.09, base + 1.42 + 0.34 * i, x + 0.21, base + 1.58 + 0.34 * i, 0.008, 0.01, METAL, WHITE if i < 2 else (30, 32, 34), 0)
            x += 0.9
        x += luck.uniform(0.3, 1.0)


def platform(plan, x0, z0, x1, z1, y, legs=()):
    """Work platform. legs: (x, z) of its posts."""
    plan.hidden((x0, y - 0.25, z0), (x1, y, z1), "base:platform")
    grating(x0, z0, x1, z1, y)
    for x, z in legs:
        plan.hidden((x - 0.07, 0, z - 0.07), (x + 0.07, y - 0.2, z + 0.07), "base:metal")
        mesh.box((x - 0.06, 0, z - 0.06), (x + 0.06, y - 0.05, z + 0.06), METAL, PLATFORM, 0.006, 1.2)
        mesh.box((x - 0.13, 0, z - 0.13), (x + 0.13, 0.02, z + 0.13), METAL, DARK, 0)


def guard(plan, x0, z0, x1, z1, y, high=1.2, tint=(196, 200, 198)):
    """Railing with a sheet of metal below, that stops shots."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), "round")
    along = 0 if x1 - x0 > z1 - z0 else 2
    thin = (low[2 - along] + top[2 - along]) / 2
    a0, a1 = low[along], top[along]

    def at(a, h, out=0.0):
        return np.array((a, h, thin + out) if along == 0 else (thin + out, h, a), dtype=float)

    mesh.box(at(a0, y + 0.04, -0.012), at(a1, y + high - 0.1, 0.012), METAL, tint, 0, 0.9)
    mesh.rod(at(a0, y + high - 0.03), at(a1, y + high - 0.03), 0.03, METAL, PLATFORM, 10)
    count = max(1, round((a1 - a0) / 1.4))
    for i in range(count + 1):
        a = min(max(a0 + (a1 - a0) * i / count, a0 + 0.03), a1 - 0.03)
        mesh.box(at(a - 0.03, y, -0.04), at(a + 0.03, y + high - 0.03, 0.04), METAL, PLATFORM, 0)
    for h in (y + 0.04, y + high * 0.55):
        mesh.box(at(a0, h - 0.02, -0.03), at(a1, h + 0.03, 0.03), METAL, PLATFORM, 0)


def stair_side(plan, x0, x1, z0, z1, bottom, top, high=1.2, up=1):
    """Cheek of a flight of steps along x: a sheet up to the hand rail, which follows the steps. up: 1 if it rises towards +x."""
    count = 14
    for i in range(count):
        a, b = x0 + (x1 - x0) * i / count, x0 + (x1 - x0) * (i + 1) / count
        share = (i + 0.5) / count if up > 0 else 1 - (i + 0.5) / count
        plan.hidden((a, bottom, z0), (b, bottom + (top - bottom) * share + high - 0.1, z1), "round")
    z = (z0 + z1) / 2
    y0, y1 = (bottom, top) if up > 0 else (top, bottom)
    for k in (-1, 1):
        points = [(x0, bottom, z + k * 0.03), (x1, bottom, z + k * 0.03), (x1, y1 + high - 0.1, z + k * 0.03), (x0, y0 + high - 0.1, z + k * 0.03)]
        mesh.add(METAL, points, [(0, 0, k)] * 4, [[0, 1, 2], [0, 2, 3]], (196, 200, 198))
    for h, r in ((high - 0.06, 0.032), (0.05, 0.03)):
        mesh.rod((x0, y0 + h, z), (x1, y1 + h, z), r, METAL, PLATFORM, 9)
    count = 4
    for i in range(count + 1):
        x = x0 + (x1 - x0) * i / count
        mesh.box((x - 0.03, bottom, z - 0.05), (x + 0.03, y0 + (y1 - y0) * i / count + high - 0.06, z + 0.05), METAL, PLATFORM, 0)


def jig(plan, x0, z0, x1, z1, high=2.4, y=0.0, tint=JIG):
    """Heavy stand of steel that carries the aircraft: beams around a closed box, screws on top."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), "base:cover")
    mesh.box(low + (0.07, 0.1, 0.07), top - (0.07, 0.05, 0.07), METAL, shade(tint, 0.72), 0, 0.9)
    for face in around(low, top):
        a0, a1 = face.start, face.end
        for a, b in ((a0, a0 + 0.12), (a1 - 0.12, a1)):
            face.box(a, y, b, y + high - 0.1, -0.12, 0, METAL, tint, 0.008, 0.9)
        for h, thick in ((y, 0.16), (y + high * 0.5 - 0.06, 0.12), (y + high - 0.24, 0.14)):
            face.box(a0 + 0.12, h, a1 - 0.12, h + thick, -0.1, -0.004, METAL, tint, 0.006, 0.9)
        p, q = face.point(a0 + 0.1, y + 0.12, -0.05), face.point(a1 - 0.1, y + high * 0.5, -0.05)
        mesh.beam(p, q, 0.07, 0.05, METAL, shade(tint, 0.9))
        p, q = face.point(a1 - 0.1, y + high * 0.5, -0.05), face.point(a0 + 0.1, y + high - 0.2, -0.05)
        mesh.beam(p, q, 0.07, 0.05, METAL, shade(tint, 0.9))
        for a in np.arange(a0 + 0.25, a1 - 0.2, 0.55):
            face.mark("hazard", a + 0.02, y + 0.08, 0.55, 0.12, WHITE, 0.95, 0.002)
        if face.axis == 2 and a1 - a0 > 1.4:
            face.decal("panel", a0 + 0.55, y + 1.5, 0.5, 0.5, out=-0.06)
    for x in (x0 + 0.3, x1 - 0.3):
        for z in (z0 + 0.3, z1 - 0.3):
            mesh.rod((x, y + high - 0.16, z), (x, y + high - 0.02, z), 0.05, METAL, GALVANIZED, 12)


def workbench(plan, x0, z0, x1, z1, y=0.0, high=1.1, tint=(74, 104, 142)):
    """Closed bench with drawers and a vice, tools lie on it."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), "bench")
    mesh.box(low + (0.03, 0.08, 0.03), top - (0.03, 0.2, 0.03), METAL, tint, 0.008, 0.9)
    mesh.box(low + (0.06, 0, 0.06), (top[0] - 0.06, y + 0.08, top[2] - 0.06), METAL, DARK, 0)
    mesh.box((low[0], y + high - 0.2, low[2]), (top[0], y + high - 0.13, top[2]), WOOD, (206, 178, 140), 0.008, 0.9)
    along = 0 if x1 - x0 > z1 - z0 else 2
    for face in around(low + (0.03, 0.08, 0.03), top - (0.03, 0.2, 0.03)):
        if face.along != along:
            continue
        count = max(1, round((face.end - face.start) / 0.6))
        wide = (face.end - face.start) / count
        for i in range(count):
            rows = 4 if i % 2 else 1
            for k in range(rows):
                a, b = face.start + wide * i + 0.015, face.start + wide * (i + 1) - 0.015
                c, d = face.bottom + 0.03 + (face.top - face.bottom - 0.06) * k / rows, face.bottom + 0.03 + (face.top - face.bottom - 0.06) * (k + 1) / rows - 0.015
                face.box(a, c, b, d, 0, 0.014, METAL, shade(tint, 1.12), 0.004)
                face.box((a + b) / 2 - 0.08, d - 0.07, (a + b) / 2 + 0.08, d - 0.05, 0.014, 0.03, METAL, GALVANIZED, 0)
    # What lies on it: boxes with rivets, a vice, a drill
    table = y + high - 0.13
    for _ in range(max(3, round((face.end - face.start) * 2.2))):
        x, z = random.uniform(x0 + 0.15, x1 - 0.25), random.uniform(z0 + 0.12, z1 - 0.2)
        w, d, h = random.uniform(0.08, 0.2), random.uniform(0.06, 0.16), random.uniform(0.03, 0.12)
        mesh.box((x, table, z), (min(x + w, x1 - 0.03), table + h, min(z + d, z1 - 0.03)), METAL, ((172, 74, 58), (64, 104, 150), (206, 176, 84), (120, 124, 128))[int(random.integers(0, 4))], 0.006)


def cart_of_tools(plan, x0, z0, x1, z1, y=0.0, high=1.1, tint=(168, 46, 38)):
    """Cabinet of tools on wheels."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), "base:metal")
    mesh.box(low + (0.01, 0.12, 0.01), top - (0.01, 0.05, 0.01), METAL, tint, 0.015, 0.9)
    mesh.box((low[0], top[1] - 0.05, low[2]), top, METAL, (44, 46, 48), 0.012)
    for x in (x0 + 0.12, x1 - 0.12):
        for z in (z0 + 0.1, z1 - 0.1):
            mesh.lathe((x, y + 0.06, z - 0.02), (0, 0, 1), [(0, 0.06), (0.04, 0.06)], METAL, (30, 30, 32), 12)
    along = 0 if x1 - x0 > z1 - z0 else 2
    for face in around(low + (0.01, 0.12, 0.01), top - (0.01, 0.05, 0.01)):
        if face.along != along:
            continue
        rows = 5
        for k in range(rows):
            c, d = face.bottom + 0.03 + (face.top - face.bottom - 0.05) * k / rows, face.bottom + 0.03 + (face.top - face.bottom - 0.05) * (k + 1) / rows - 0.018
            face.box(face.start + 0.03, c, face.end - 0.03, d, 0, 0.012, METAL, shade(tint, 1.1), 0.004)
            face.box(face.start + 0.06, d - 0.03, face.end - 0.06, d - 0.012, 0.012, 0.026, METAL, GALVANIZED, 0)


# ---------- The hall ----------

# Middles of the walls that can be blown up (x, z). Nothing may hang there.
WEAK = [(-20.8, 6.3), (-20.8, -7.5), (20.8, -2.2), (20.8, 12.8), (-4, -16.2), (-6.2, 15.8), (1, 9.6), (14.8, 15.2), (-10.2, 14.2)]


def partition(plan, x0, z0, x1, z1, high, openings=(), closed=(), material=PLASTER, tint=(222, 224, 220), skins=None, metal=(98, 106, 112), busy=True):
    """Inner wall. openings: (from, to, bottom, top), closed: windows out of reach that nobody gets through."""
    holes = [*openings, *closed]
    plan.wall(x0, z0, x1, z1, 0, high, material, tint, holes, 0, 1.6)
    low, top = np.array((x0, 0.0, z0)), np.array((x1, high, z1), dtype=float)
    axis = 0 if x1 - x0 > z1 - z0 else 2
    middle = (z0 + z1) / 2 if axis == 0 else (x0 + x1) / 2
    for face in around(low, top):
        if face.along != axis:
            continue
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        for bottom, upper, stuff, tone in (skins or {}).get(name, (skins or {}).get("all", ())):
            for a, b, c, d in cuts(face.start, face.end, bottom, upper, holes):
                face.flat(a, c, b, d, 0.012, stuff, tone, 1.6)
        for a, b, c, d in holes:
            for p, q in ((a - 0.1, a), (b, b + 0.1)):
                if p > face.start - 0.01 and q < face.end + 0.01:
                    face.box(p, c, q, d + 0.1, -0.05, 0.035, METAL, metal, 0)
            face.box(a, d, b, d + 0.1, -0.05, 0.035, METAL, metal, 0)
            if c > 0.1:
                face.box(max(a - 0.1, face.start), c - 0.08, min(b + 0.1, face.end), c, -0.05, 0.05, METAL, metal, 0)
            elif b - a > 2.8:
                for p in (a - 0.05, b + 0.05):
                    face.mark("hazard", p, 0.8, 0.1, 1.5, WHITE, 1, 0.04)
        for a, b, _, _ in cuts(face.start, face.end, 0, 0.12, holes):
            face.box(a, 0, b, 0.12, 0, 0.02, METAL, DARK, 0)
        if busy and face.end - face.start > 4:
            pipes_on_wall(face, face.start + 0.1, face.end - 0.1)
        weak = [(w[0 if axis == 0 else 1] - 1.0, w[0 if axis == 0 else 1] + 1.0) for w in WEAK if x0 - 0.1 < w[0] < x1 + 0.1 and z0 - 0.1 < w[1] < z1 + 0.1]
        edges = [face.start, *(v for h in sorted([*[o[:2] for o in openings], *weak]) for v in h), face.end]
        for k, (a, b) in enumerate(zip(edges[::2], edges[1::2])):
            if busy and b - a > 1.6:
                life_on_wall(face, a + 0.25, b - 0.25, seed=int(abs(face.plane * 100 + a * 10)) + k)
    for a, b, c, d in holes:
        if (a, b, c, d) in closed:
            glazing(axis, middle, a, b, c, d, 1.0, 1.0, 0.0)
            plan.hidden(*(((a, c, middle - 0.03), (b, d, middle + 0.03)) if axis == 0 else ((middle - 0.03, c, a), (middle + 0.03, d, b))), "canopy")
        elif c > 0.5:
            pane(axis, middle, a, b, c, d)


def pane(axis, plane, a0, a1, y0, y1):
    """One sheet of glass in a steel frame. When it is broken, the opening is free."""
    def at(a, y, out=0.0):
        return np.array((a, y, plane + out) if axis == 0 else (plane + out, y, a), dtype=float)

    for a, c, b, d in ((a0, y0, a0 + 0.05, y1), (a1 - 0.05, y0, a1, y1), (a0, y0, a1, y0 + 0.05), (a0, y1 - 0.05, a1, y1)):
        mesh.box(at(a, c, -0.03), at(b, d, 0.03), METAL, (98, 106, 112), 0)
    points, normal = [at(a0 + 0.05, y0 + 0.05), at(a1 - 0.05, y0 + 0.05), at(a1 - 0.05, y1 - 0.05), at(a0 + 0.05, y1 - 0.05)], np.array((0, 0, 1.0) if axis == 0 else (1.0, 0, 0))
    for side in (1, -1):
        mesh.add("pane", points, [normal * side] * 4, [[0, 1, 2], [0, 2, 3]], WHITE)


def outer_wall(face, high, band=(6.4, 9.4), bay=5.0, holes=()):
    """Inner side of an outer wall: concrete below, white sheet metal, a band of windows and columns of steel. holes: (from, to) for the large doors."""
    a0, a1 = face.start, face.end
    free = [(a, b, 0, 9.6) for a, b in holes]
    windows = [(a0 + 0.6, a1 - 0.6, *band)] if not holes else []
    for a, b, c, d in cuts(a0, a1, 0, 1.3, free):
        face.flat(a, c, b, d, -0.14, CONCRETE, (206, 208, 204), 1.2)
        face.box(a, 1.24, b, 1.32, -0.16, -0.09, METAL, DARK, 0)
    for a, b, c, d in cuts(a0, a1, 1.3, high, [*free, *windows]):
        face.flat(a, c, b, d, -0.19, CLADDING, (222, 226, 226), 1.6)
    axis = face.along
    for a, b, c, d in windows:
        glazing(0 if axis == 0 else 2, face.plane - face.sign * 0.24, a, b, c, d, 1.25, 1.0, 0.0)
        for y in (c, d):
            face.box(a, y - 0.06, b, y + 0.06, -0.28, -0.12, METAL, STEEL_WHITE, 0)
    count = round((a1 - a0) / bay)
    for i in range(count + 1):
        a = min(max(a0 + (a1 - a0) * i / count, a0 + 0.2), a1 - 0.2)
        if not any(p - 0.1 < a < q + 0.1 for p, q in holes):
            column(face, a, high)


def column(face, a, high):
    """Column of steel in front of a wall. It reaches up to the border, not into it."""
    face.box(a - 0.16, 0, a + 0.16, high, -0.03, -0.01, METAL, STEEL_WHITE, 0, 2.0)
    face.box(a - 0.02, 0, a + 0.02, high, -0.19, -0.03, METAL, shade(STEEL_WHITE, 0.85), 0, 2.0)
    face.box(a - 0.16, 0.0, a + 0.16, 1.1, -0.009, -0.006, METAL, YELLOW, 0)
    face.mark("hazard", a, 0.55, 0.32, 1.1, WHITE, 0.9, -0.004)


def hangar_door(face, a0, a1, high=9.6, leaves=3):
    """Large sliding door, closed: leaves of ribbed metal with a row of small windows and a door for people."""
    wide = (a1 - a0) / leaves
    for i in range(leaves):
        a, b, out = a0 + wide * i, a0 + wide * (i + 1), -0.18 if i % 2 else -0.05
        rows = [(1.5, 2.3), (5.4, 6.3), (7.4, 8.3)]
        for p, q, c, d in cuts(a, b, 0, high, [(a + 0.35, b - 0.35, *row) for row in rows]):
            face.flat(p, c, q, d, out - 0.06, CLADDING, (188, 198, 206), 1.6)
        for c, d in rows:
            glazing(0 if face.along == 0 else 2, face.plane + face.sign * (out - 0.09), a + 0.35, b - 0.35, c, d, 0.9, 0.9, 0.0)
        for x in np.linspace(a + 0.06, b - 0.06, max(3, round(wide / 1.3) + 1)):
            face.box(x - 0.05, 0, x + 0.05, high, out - 0.06, out + 0.02, METAL, (150, 160, 168), 0, 2.4)
        for y in (0.1, 3.4, 6.8, high - 0.1):
            face.box(a, y - 0.09, b, y + 0.09, out - 0.06, out + 0.03, METAL, (150, 160, 168), 0, 2.4)
    face.box(a0 - 0.3, high, a1 + 0.3, high + 0.5, -0.35, 0.02, METAL, YELLOW, 0.01, 2.4)
    # Rail in the ground
    face.box(a0 - 0.2, 0.002, a1 + 0.2, 0.012, -0.2, 0.1, METAL, (92, 94, 96), 0)
    face.mark("hazard", (a0 + a1) / 2, 0.45, 2.4, 0.4, WHITE, 0.9, -0.01)


def roof(x0, z0, x1, z1, low, high, skylights, gap=5.0):
    """Sheet metal on trusses that span the hall along z. skylights: (from, to) along x."""
    for a, b, c, d in cuts(x0, x1, z0, z1, [(p, q, z0 + 2.5, z1 - 2.5) for p, q in skylights]):
        mesh.box((a, high, c), (b, high + 0.2, d), CLADDING, (214, 218, 218), 0, 2.4)
    for p, q in skylights:
        count = round((z1 - z0 - 5) / 1.5)
        for i in range(count):
            a, b = z0 + 2.5 + (z1 - z0 - 5) * i / count, z0 + 2.5 + (z1 - z0 - 5) * (i + 1) / count
            mesh.box((p, high + 0.02, a - 0.03), (q, high + 0.1, a + 0.03), METAL, STEEL_WHITE, 0)
            for way in (1.0, -1.0):
                mesh.add("pane", [(p, high + 0.08, a), (q, high + 0.08, a), (q, high + 0.08, b), (p, high + 0.08, b)], [(0, way, 0)] * 4, [[0, 1, 2], [0, 2, 3]], WHITE)
        for x in (p, q):
            mesh.box((x - 0.05, high - 0.04, z0 + 2.5), (x + 0.05, high + 0.26, z1 - 2.5), METAL, STEEL_WHITE, 0)
    count = round((x1 - x0) / gap)
    for i in range(count + 1):
        x = min(max(x0 + (x1 - x0) * i / count, x0 + 0.15), x1 - 0.15)
        for y in (low, high - 0.12):
            mesh.box((x - 0.09, y, z0 + 0.1), (x + 0.09, y + 0.12, z1 - 0.1), METAL, STEEL_WHITE, 0)
        bays = round((z1 - z0) / 2.2)
        for k in range(bays):
            a, b = z0 + 0.1 + (z1 - z0 - 0.2) * k / bays, z0 + 0.1 + (z1 - z0 - 0.2) * (k + 1) / bays
            p, q = (low + 0.12, high - 0.12) if k % 2 else (high - 0.12, low + 0.12)
            mesh.beam((x, p, a), (x, q, b), 0.07, 0.07, METAL, STEEL_WHITE)
    for z in np.linspace(z0 + 1.0, z1 - 1.0, 12):
        mesh.box((x0, high - 0.14, z - 0.04), (x1, high, z + 0.04), METAL, shade(STEEL_WHITE, 0.92), 0)


CRANE = (176, 34, 30)


def crane(x, z0, z1, y, hook_z, hook_y):
    """Bridge crane below the roof, with a trolley and a hook."""
    for off in (-0.7, 0.7):
        mesh.box((x + off - 0.16, y, z0), (x + off + 0.16, y + 0.62, z1), METAL, CRANE, 0.01, 2.4)
        for z in np.arange(z0 + 1, z1, 1.6):
            mesh.box((x + off - 0.18, y + 0.04, z - 0.02), (x + off + 0.18, y + 0.58, z + 0.02), METAL, shade(CRANE, 0.86), 0)
    for z in (z0 + 0.2, z1 - 0.2):
        mesh.box((x - 1.3, y - 0.06, z - 0.2), (x + 1.3, y + 0.34, z + 0.2), METAL, shade(CRANE, 0.9), 0.01)
    mesh.box((x - 0.86, y + 0.62, hook_z - 0.6), (x + 0.86, y + 0.98, hook_z + 0.6), METAL, (66, 70, 76), 0.02)
    mesh.lathe((x - 0.4, y + 0.98, hook_z), (1, 0, 0), [(0, 0.2), (0.8, 0.2)], METAL, (150, 60, 48), 18)
    for a, b in ((-0.12, -0.05), (0.12, -0.05), (-0.12, 0.05), (0.12, 0.05)):
        mesh.rod((x + a, hook_y + 0.5, hook_z + b), (x + a, y + 0.62, hook_z + b), 0.008, METAL, DARK, 5, False)
    mesh.box((x - 0.2, hook_y + 0.22, hook_z - 0.1), (x + 0.2, hook_y + 0.56, hook_z + 0.1), METAL, CRANE, 0.03)
    hook = [np.array((x + 0.1 * math.sin(t), hook_y + 0.02 - 0.1 * math.cos(t) + 0.1, hook_z)) for t in np.linspace(math.pi * 1.05, -math.pi * 0.45, 10)]
    mesh.tube([np.array((x, hook_y + 0.24, hook_z))] + hook, 0.026, METAL, (70, 72, 76), sides=8, bend=0.02)


def bay_lamp(x, y, z):
    """Round lamp of a high hall."""
    mesh.lathe((x, y, z), (0, 1, 0), [(0, 0.3), (0.02, 0.31), (0.16, 0.2), (0.2, 0.1), (0.4, 0.09), (0.4, 0.01)], METAL, (196, 200, 202), 16, exact=True)
    mesh.lathe((x, y - 0.004, z), (0, -1, 0), [(0, 0.27), (0.004, 0.01)], "lamp", WHITE, 16, exact=True)
    mesh.rod((x, y + 0.4, z), (x, y + 1.0, z), 0.012, METAL, DARK, 5, False)
