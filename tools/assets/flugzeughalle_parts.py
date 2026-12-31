"""Parts of the map "Aircraft hangar": the round body of an airliner that is still being built, its wings, an engine on its stand,
work platforms, jigs, roof trusses, a crane and the walls of the hall."""
import math

import numpy as np

import map_kit as kit
from freight_yard_parts import cuts, glazing
from geometry import quads, unit
from map_kit import CLADDING, CONCRETE, DARK, GALVANIZED, METAL, PLASTER, WHITE, WOOD, YELLOW, Face, around, mesh, random, shade

PRIMER = ((150, 168, 96), (158, 174, 104), (142, 160, 92), (166, 178, 116))
BARE_METAL, FILM, LIVERY = (196, 200, 204), (120, 164, 206), (38, 72, 128)
PAINTED = (232, 235, 238)
JIG, PLATFORM = (52, 96, 150), (226, 172, 36)
STEEL_WHITE = (212, 216, 214)
MIDDLE_Y, RADIUS, INNER = 3.9, 2.42, 2.28
LOWEST = 2.4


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


def rivets(points, normals, size=0.013, tint=(118, 128, 88)):
    """Small flat heads, one for each point."""
    points, normals = np.asarray(points), np.asarray(normals)
    right = np.tile((1.0, 0.0, 0.0), (len(points), 1))
    up = np.cross(normals, right)
    corners = np.stack([points + (right * a + up * b) * size / 2 + normals * 0.003 for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 1)
    faces = (np.arange(len(points))[:, None, None] * 4 + np.array([[0, 1, 2], [0, 2, 3]])).reshape(-1, 3)
    mesh.add(METAL, corners.reshape(-1, 3), np.repeat(normals, 4, axis=0), faces, tint)


def hull(x0, x1, openings, bay=1.0):
    """Shell above the floor of the cabin. openings: (side, from, to, bottom, top) in metres, for doors and missing panels."""
    foot = turn_of(LOWEST)
    top = math.pi / 2
    # Heights at which the sheets meet
    joints = [foot, turn_of(3.3), turn_of(4.62), math.radians(48), top]
    for side in (-1, 1):
        holes = [(a, b, turn_of(c), turn_of(d)) for s, a, b, c, d in openings if s == side]
        stations = sorted({x0, x1, *np.round(np.arange(x0, x1, bay * 2), 3), *(v for h in holes for v in h[:2])})
        for k, (low, high) in enumerate(zip(joints, joints[1:])):
            for a, b in zip(stations, stations[1:]):
                if b - a < 0.02:
                    continue
                luck = random.random()
                tint = shade(PRIMER[int(random.integers(0, 4))], random.uniform(0.92, 1.05))
                if luck > 0.86:
                    tint = shade(BARE_METAL, random.uniform(0.9, 1.0))
                elif luck > 0.8 and k in (1, 2):
                    tint = FILM
                inside = [h for h in holes if h[0] < (a + b) / 2 < h[1]]
                level = low
                for _, _, c, d in sorted(inside, key=lambda h: h[2]):
                    if min(c, high) - level > 0.01:
                        patch(a, b, level, min(c, high), side, RADIUS, METAL, tint)
                    level = max(level, d)
                if high - level > 0.01:
                    patch(a, b, level, high, side, RADIUS, METAL, tint)
        # Rivets along the joints of the sheets and along every second frame
        places, ways = [], []

        def add(x, angle):
            if not any(h[0] - 0.02 < x < h[1] + 0.02 and h[2] - 0.01 < angle < h[3] + 0.01 for h in holes):
                places.append(on_hull(x, angle, RADIUS, side))
                ways.append((0, math.sin(angle), side * math.cos(angle)))

        for angle in joints[1:-1]:
            for x in np.arange(x0 + 0.05, x1, 0.11):
                for off in (-0.012, 0.012):
                    add(x, angle + off)
        for x in np.arange(x0, x1 + 0.01, bay * 2):
            for angle in np.arange(foot + 0.03, top, 0.05):
                for off in (-0.03, 0.03):
                    add(x + off, angle)
        rivets(places, ways)
        # Dark gaps between the sheets
        for angle in joints[1:-1]:
            for a, b in ((p, q) for p, q in zip(stations, stations[1:]) if q - p > 0.02):
                if not any(h[0] - 0.01 < (a + b) / 2 < h[1] + 0.01 and h[2] < angle < h[3] for h in holes):
                    patch(a, b, angle - 0.0025, angle + 0.0025, side, RADIUS + 0.002, METAL, (56, 62, 48))
        for x in np.arange(x0 + bay * 2, x1 - 0.1, bay * 2):
            spans = [(foot, top)]
            for h in holes:
                if h[0] - 0.01 < x < h[1] + 0.01:
                    spans = [s for p, q in spans for s in ((p, min(q, h[2])), (max(p, h[3]), q)) if s[1] - s[0] > 0.02]
            for p, q in spans:
                patch(x - 0.006, x + 0.006, p, q, side, RADIUS + 0.002, METAL, (56, 62, 48))
        portholes(x0, x1, holes, side)
        lining(x0, x1, holes, side, bay)
        for a, b, c, d in holes:
            collar(a, b, c, d, side)
    # Thin edge below the skin, where the lower half will be joined
    for side in (-1, 1):
        for low, high in ((1.70, 1.90),):
            mesh.box((x0, LOWEST - 0.02, side * low), (x1, LOWEST + 0.08, side * high), METAL, shade(PRIMER[0], 0.7), 0)


def portholes(x0, x1, holes, side):
    """Windows of the cabin. Blue film still protects them."""
    angle = turn_of(4.12)
    for x in np.arange(x0 + 0.8, x1 - 0.5, 0.53):
        if any(h[0] - 0.3 < x < h[1] + 0.3 and h[2] < turn_of(4.4) and h[3] > turn_of(3.8) for h in holes):
            continue
        middle, out = on_hull(x, angle, RADIUS, side), np.array((0, math.sin(angle), side * math.cos(angle)))
        up = np.array((0, math.cos(angle), -side * math.sin(angle)))
        ring = [(math.copysign(abs(math.cos(t)) ** 0.7, math.cos(t)) * 0.125, math.copysign(abs(math.sin(t)) ** 0.7, math.sin(t)) * 0.18) for t in np.linspace(0, 2 * math.pi, 16, False)]
        for scale, lift, tint in ((1.22, 0.004, shade(BARE_METAL, 0.8)), (1.0, 0.007, shade(FILM, random.uniform(0.85, 1.05)))):
            points = [middle + out * lift] + [middle + out * (lift - 0.002) + np.array((p * scale, 0, 0)) + up * q * scale for p, q in ring]
            mesh.add(METAL, points, [out] * len(points), [[0, 1 + i, 1 + (i + 1) % len(ring)] for i in range(len(ring))], tint)


def lining(x0, x1, holes, side, bay):
    """The inside: mats of insulation between frames and stringers. In parts the panels of the cabin already hang in front."""
    foot, top = turn_of(2.8, INNER), math.pi / 2
    finished = [(3.6, 9.2)]
    marks = sorted({x0, x1, *np.round(np.arange(x0, x1, bay), 3), *(v for h in holes for v in h[:2])})
    for a, b in zip(marks, marks[1:]):
        if b - a < 0.02:
            continue
        smooth = any(p <= (a + b) / 2 <= q for p, q in finished)
        inside = [h for h in holes if h[0] < (a + b) / 2 < h[1]]
        spans, level = [], foot
        for _, _, c, d in sorted(inside, key=lambda h: h[2]):
            if c - level > 0.01:
                spans.append((level, c))
            level = max(level, d)
        spans.append((level, top))
        for p, q in spans:
            if smooth:
                patch(a, b, p, q, side, INNER - 0.09, PLASTER, (226, 224, 216), False)
            else:
                # Every mat swells a little between two frames
                patch(a, b, p, q, side, INNER, "cloth", shade((178, 182, 186) if random.random() < 0.75 else (206, 186, 120), random.uniform(0.8, 1.0)), False)
    for x in np.arange(x0 + bay, x1 - 0.1, bay):
        if any(p <= x <= q for p, q in finished):
            continue
        spans = [(foot, top)]
        for h in holes:
            if h[0] - 0.05 < x < h[1] + 0.05:
                spans = [s for p, q in spans for s in ((p, min(q, h[2])), (max(p, h[3]), q)) if s[1] - s[0] > 0.05]
        for p, q in spans:
            arc(x, p, q, side, INNER - 0.09, INNER + 0.02, 0.05, METAL, shade(PRIMER[0], 0.92))
    for angle in np.radians((8, 26, 44, 62, 80)):
        for a, b in zip(marks, marks[1:]):
            m = (a + b) / 2
            if b - a > 0.02 and not any(p <= m <= q for p, q in finished) and not any(h[0] < m < h[1] and h[2] - 0.03 < angle < h[3] + 0.03 for h in holes):
                p, q = on_hull(a, angle, INNER - 0.03, side), on_hull(b, angle, INNER - 0.03, side)
                mesh.beam(p, q, 0.03, 0.04, METAL, shade(PRIMER[2], 0.85))
    # Bundles of cables under the roof
    for k, angle in enumerate(np.radians((68, 72, 75))):
        ends = [on_hull(x, angle, INNER - 0.12, side) for x in np.arange(x0 + 0.3, x1 - 0.2, 1.4)]
        ends = [p + (0, 0.02 * math.sin(i * 2.1 + k), 0) for i, p in enumerate(ends)]
        mesh.tube(ends, 0.014 + 0.004 * k, METAL, ((172, 74, 58), (60, 62, 66), (214, 214, 206))[k], sides=5, bend=0.02)


def collar(a, b, c, d, side):
    """Frame of a door or of an opening, as deep as the hull."""
    tint = shade(PRIMER[1], 0.8)
    rows = np.linspace(c, d, 7)
    for x, way in ((a, 1.0), (b, -1.0)):
        points = np.array([[on_hull(x, angle, r, side) for angle in rows] for r in (INNER - 0.1, RADIUS + 0.03)])
        mesh.add(METAL, points.reshape(-1, 3), np.tile((way, 0.0, 0.0), (14, 1)), quads(np.arange(14).reshape(2, 7)), tint)
    for angle, way in ((c, 1.0), (d, -1.0)):
        points = np.array([[on_hull(x, angle, r, side) for x in (a, b)] for r in (INNER - 0.1, RADIUS + 0.03)])
        normal = np.array((0, math.cos(angle), -side * math.sin(angle))) * way
        mesh.add(METAL, points.reshape(-1, 3), [normal] * 4, [[0, 1, 3], [0, 3, 2]], tint)
    # A bright rim outside
    for p, q in ((a - 0.07, a), (b, b + 0.07)):
        patch(p, q, c - 0.02, d + 0.02, side, RADIUS + 0.03, METAL, shade(BARE_METAL, 0.85))
    for p, q in ((c - 0.03, c), (d, d + 0.03)):
        patch(a - 0.07, b + 0.07, p, q, side, RADIUS + 0.03, METAL, shade(BARE_METAL, 0.85))


def cabin_floor(x0, x1):
    """Floor panels above cross beams, which can be seen from below."""
    for i, x in enumerate(np.arange(x0, x1 - 0.01, 1.0)):
        for z0, z1 in ((-1.98, -0.67), (-0.65, 0.65), (0.67, 1.98)):
            tint = (176, 180, 178) if random.random() < 0.8 else (206, 196, 150)
            mesh.box((x + 0.006, 2.76, z0), (x + 0.994, 2.8, z1), METAL, shade(tint, random.uniform(0.9, 1.02)), 0, 1.0)
        mesh.box((x - 0.04, 2.44, -1.9), (x + 0.04, 2.76, 1.9), METAL, shade(PRIMER[i % 4], 0.85), 0)
    for z in (-1.3, -0.66, 0.0, 0.66, 1.3):
        mesh.box((x0, 2.58, z - 0.03), (x1, 2.72, z + 0.03), METAL, shade(PRIMER[1], 0.75), 0)
    mesh.box((x0, 2.735, -1.9), (x1, 2.75, 1.9), METAL, (96, 104, 76), 0)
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
    """Cockpit with its windows, without the lower half and without its cover."""
    long = x1 - x0
    shares = np.array((0, 0.14, 0.3, 0.46, 0.6, 0.73, 0.84, 0.92, 0.97, 1.0))
    size = np.sqrt(np.maximum(1 - shares ** 2.3, 0.0004))
    sections = [(x0 + long * s, MIDDLE_Y - 0.45 * s ** 2, RADIUS * r, RADIUS * r) for s, r in zip(shares, size)]
    loft(sections, METAL, [shade(PRIMER[i], 1.0) for i in (0, 1, 2, 3, 1, 0)] + [(70, 74, 78)] * 4, 2.52)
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
    plan.hidden((x0, 2.5, -2.25), (x0 + long * 0.4, 6.0, 2.25), "round")
    plan.hidden((x0 + long * 0.4, 2.5, -1.9), (x0 + long * 0.8, 5.4, 1.9), "round")
    plan.hidden((x0 + long * 0.8, 2.5, -1.3), (x1, 4.6, 1.3), "round")


def tail(plan, x0, x1):
    """The back, already painted, with its fin and both tail planes. x0 is the end."""
    long = x1 - x0
    sections = [(x1 - long * s, MIDDLE_Y + 0.75 * s, RADIUS - 1.35 * s ** 1.3, RADIUS - 1.35 * s ** 1.3) for s in np.linspace(0, 1, 8)]
    loft(sections, METAL, [shade(PRIMER[2], 1.0), shade(PRIMER[0], 1.0)] + [PAINTED] * 6, 2.52)
    end = sections[-1]
    mesh.lathe((x0 + 0.01, end[1], 0), (-1, 0, 0), [(0, end[2]), (0.03, end[2] - 0.12), (0.03, 0.01)], METAL, (84, 88, 92), 28)
    plan.hidden((x1 - long * 0.5, 2.5, -2.2), (x1, 6.0, 2.2), "round")
    plan.hidden((x0, 2.6, -1.4), (x1 - long * 0.5, 5.8, 1.4), "round")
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


def engine(low, high, axis=0):
    """Jet engine that fills a box: the round cover, the blades of its fan, pipes and a yellow stand."""
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    long, across = high[axis] - low[axis], 2 - axis
    way = np.zeros(3)
    way[axis] = 1.0
    r = min(high[across] - low[across], high[1] - low[1] - 0.25) / 2
    start = (low + high) / 2
    start[1], start[axis] = high[1] - r, low[axis]
    profile = [(0, r * 0.8), (long * 0.02, r * 0.9), (long * 0.08, r * 0.98), (long * 0.2, r), (long * 0.5, r * 0.98), (long * 0.66, r * 0.88)]
    mesh.lathe(start, way, profile[:3], METAL, BARE_METAL, 34, False)
    mesh.lathe(start, way, profile[2:4], METAL, PAINTED, 34, False)
    mesh.lathe(start, way, profile[3:], METAL, shade(PRIMER[3], 1.0), 34, False)
    # Without its cover the back shows the hot part.
    mesh.lathe(start, way, [(long * 0.66, r * 0.88), (long * 0.661, r * 0.56), (long * 0.84, r * 0.5), (long * 0.86, r * 0.56), (long * 0.9, r * 0.5), (long, r * 0.34)], METAL, (150, 128, 104), 28)
    mesh.lathe(start, way, [(0, r * 0.8), (long * 0.1, r * 0.76)], METAL, (90, 94, 98), 34, False, True)
    mesh.lathe(start + way * long * 0.09, way, [(0, 0.02), (0.002, r * 0.77)], METAL, (24, 26, 28), 30)
    mesh.lathe(start + way * long * 0.02, way, [(0, 0.01), (long * 0.03, r * 0.13), (long * 0.07, r * 0.2)], METAL, (52, 56, 60), 20)
    side, up = np.zeros(3), np.array((0, 1.0, 0))
    side[across] = 1.0
    count = 22
    for i in range(count):
        t = 2 * math.pi * i / count
        out, turn = side * math.cos(t) + up * math.sin(t), -side * math.sin(t) + up * math.cos(t)
        root, tip = start + way * long * 0.065 + out * r * 0.18, start + way * long * 0.06 + out * r * 0.76
        wide = 2 * math.pi * r / count
        points = [root - turn * wide * 0.12, root + turn * wide * 0.12 + way * 0.05, tip + turn * wide * 0.42 + way * 0.06, tip - turn * wide * 0.42 - way * 0.01]
        normal = unit(np.cross(points[1] - points[0], points[3] - points[0]))
        normal = -normal if normal @ way > 0 else normal
        mesh.add(METAL, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], shade((104, 110, 116), random.uniform(0.85, 1.1)))
    for k, (share, tint) in enumerate(((0.7, (172, 74, 58)), (0.75, GALVANIZED), (0.8, (206, 176, 84)))):
        ring = [start + way * long * (share + 0.012 * math.sin(3 * t + k)) + (side * math.cos(t) + up * math.sin(t)) * r * 0.62 for t in np.linspace(0.2, 5.6, 16)]
        mesh.tube(ring, 0.022, METAL, tint, sides=6, bend=0.03)
    # Stand on wheels
    foot = low[1]
    for s in (-0.8, 0.8):
        a, b = start + side * s * r + way * long * 0.12, start + side * s * r + way * long * 0.9
        a[1] = b[1] = foot + 0.2
        mesh.beam(a, b, 0.1, 0.12, METAL, YELLOW)
        for p in (a, b):
            q = start + way * ((p - start) @ way) + side * s * r * 0.55
            q[1] = start[1] - r * 0.62
            mesh.beam(p, q, 0.08, 0.08, METAL, YELLOW)
            mesh.lathe(p - (0, 0.1, 0) - side * 0.03, side, [(0, 0.09), (0.06, 0.09)], METAL, (34, 34, 36), 14)
    for share in (0.12, 0.5, 0.9):
        a = start + way * long * share + side * r * 0.8
        b = start + way * long * share - side * r * 0.8
        a[1] = b[1] = foot + 0.2
        mesh.beam(a, b, 0.09, 0.1, METAL, YELLOW)


# ---------- Platforms and stands ----------

def grating(x0, z0, x1, z1, y, tint=(150, 154, 156)):
    """Deck of a platform: a sheet with a pattern in a yellow frame."""
    mesh.box((x0 + 0.06, y - 0.05, z0 + 0.06), (x1 - 0.06, y - 0.004, z1 - 0.06), METAL, tint, 0, 0.9)
    for low, high in (((x0, y - 0.22, z0), (x1, y, z0 + 0.06)), ((x0, y - 0.22, z1 - 0.06), (x1, y, z1)), ((x0, y - 0.22, z0 + 0.06), (x0 + 0.06, y, z1 - 0.06)), ((x1 - 0.06, y - 0.22, z0 + 0.06), (x1, y, z1 - 0.06))):
        mesh.box(low, high, METAL, PLATFORM, 0.006, 1.2)
    for x in np.arange(x0 + 0.8, x1 - 0.3, 0.8):
        mesh.box((x - 0.03, y - 0.2, z0 + 0.06), (x + 0.03, y - 0.05, z1 - 0.06), METAL, shade(PLATFORM, 0.8), 0)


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

def partition(plan, x0, z0, x1, z1, high, openings=(), closed=(), material=PLASTER, tint=(222, 224, 220), skins=None, metal=(98, 106, 112)):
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


def crane(x, z0, z1, y, hook_z, hook_y):
    """Bridge crane below the roof, with a trolley and a hook."""
    for off in (-0.7, 0.7):
        mesh.box((x + off - 0.16, y, z0), (x + off + 0.16, y + 0.62, z1), METAL, YELLOW, 0.01, 2.4)
        for z in np.arange(z0 + 1, z1, 1.6):
            mesh.box((x + off - 0.18, y + 0.04, z - 0.02), (x + off + 0.18, y + 0.58, z + 0.02), METAL, shade(YELLOW, 0.86), 0)
    for z in (z0 + 0.2, z1 - 0.2):
        mesh.box((x - 1.3, y - 0.06, z - 0.2), (x + 1.3, y + 0.34, z + 0.2), METAL, shade(YELLOW, 0.9), 0.01)
    mesh.box((x - 0.86, y + 0.62, hook_z - 0.6), (x + 0.86, y + 0.98, hook_z + 0.6), METAL, (66, 70, 76), 0.02)
    mesh.lathe((x - 0.4, y + 0.98, hook_z), (1, 0, 0), [(0, 0.2), (0.8, 0.2)], METAL, (150, 60, 48), 18)
    for a, b in ((-0.12, -0.05), (0.12, -0.05), (-0.12, 0.05), (0.12, 0.05)):
        mesh.rod((x + a, hook_y + 0.5, hook_z + b), (x + a, y + 0.62, hook_z + b), 0.008, METAL, DARK, 5, False)
    mesh.box((x - 0.2, hook_y + 0.22, hook_z - 0.1), (x + 0.2, hook_y + 0.56, hook_z + 0.1), METAL, YELLOW, 0.03)
    hook = [np.array((x + 0.1 * math.sin(t), hook_y + 0.02 - 0.1 * math.cos(t) + 0.1, hook_z)) for t in np.linspace(math.pi * 1.05, -math.pi * 0.45, 10)]
    mesh.tube([np.array((x, hook_y + 0.24, hook_z))] + hook, 0.026, METAL, (70, 72, 76), sides=8, bend=0.02)


def bay_lamp(x, y, z):
    """Round lamp of a high hall."""
    mesh.lathe((x, y, z), (0, 1, 0), [(0, 0.3), (0.02, 0.31), (0.16, 0.2), (0.2, 0.1), (0.4, 0.09), (0.4, 0.01)], METAL, (196, 200, 202), 18)
    mesh.lathe((x, y - 0.004, z), (0, -1, 0), [(0, 0.27), (0.004, 0.01)], "lamp", WHITE, 18)
    mesh.rod((x, y + 0.4, z), (x, y + 1.0, z), 0.012, METAL, DARK, 5, False)
