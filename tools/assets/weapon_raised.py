"""Small real shapes on the finished surface of a weapon: screws, and ribs that are pressed out of the sheet or molded.

They need no exact place in the builders: the first version of the model tells where its surface is and which finish it has there.
Places are (y, z) in centimeters, the left and the right side get the same. Sizes are in millimeters.
"""
import math
import statistics

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import weapon_details
import weapon_parts
import weapon_split
from weapon_parts import lathe, loft, move

# ("screw", y, z, radius), ("ribs", count, y0, z0, y1, z1, step along y, step up, width, height)
RAISED = {
    "smg_compact": [("ribs", 6, 17, 3.0, 18.4, 5.2, 1.5, 0, 1.8, 1.0), ("ribs", 3, 6.6, 4.3, 13.4, 4.3, 0, 0.42, 1.3, 0.7), ("screw", -11, 3.9, 1.7)],
    "smg_cheap": [("ribs", 3, 8.6, 7.0, 14.6, 7.0, 0, -0.45, 1.6, 0.9), ("screw", -10.6, 5.2, 2.1), ("screw", 14.4, 5.0, 2.1)],
    "smg_fast": [("ribs", 5, -9.9, 3.9, -9.1, 6.0, 1.3, 0, 2.0, 1.0), ("screw", 12.2, 5.7, 2.0), ("screw", -11.2, 3.4, 2.0), ("screw", 3.6, 5.2, 1.7)],
    "smg_silenced": [("ribs", 4, -10, 4.2, -6.2, 4.2, 0, 0.45, 1.5, 0.8), ("ribs", 7, 9.8, -0.8, 12.2, -1.1, 0, -0.7, 2.2, 1.0), ("ribs", 3, -19, 6.3, -27, 6.3, 0, -0.42, 1.5, 0.7), ("screw", 13, 6.4, 1.9), ("screw", -14.6, 5.4, 2.4)],
    "smg_large": [("ribs", 4, -10.6, 4.4, -5, 4.4, 0, 0.5, 1.6, 0.8), ("screw", 7.4, 6.5, 2.0), ("screw", -3.4, 6.5, 2.0)],
    "smg_piercing": [("ribs", 4, -10.4, 5.0, -2, 5.0, 0, 0.52, 1.7, 0.8), ("screw", 17.6, 7.1, 2.0), ("screw", 7.6, 5.2, 2.0), ("ribs", 3, -16, 6.6, -29, 6.6, 0, -0.45, 1.5, 0.7)],
    "rifle_budget_b": [("screw", -9, 8.6, 2.6), ("screw", -9, 11.2, 2.2), ("screw", -18, 5.6, 2.2), ("ribs", 4, -26, 3.8, -14, 3.8, 0, 0.55, 2.2, 1.2), ("ribs", 5, -30, 1.4, -17, 1.4, 0, 0.8, 2.2, 1.1), ("ribs", 4, 21.6, 3.8, 22.4, 5.4, 1.2, 0, 2.0, 1.0), ("screw", -13, 4.8, 2.4), ("screw", 5.8, 5.0, 2.2), ("screw", 28, 4.4, 2.2)],
    "rifle_burst": [("ribs", 3, 6.9, 4.6, 13.4, 4.6, 0, 0.62, 1.6, 0.8), ("ribs", 5, -13, 4.2, -13.6, 6.4, -1.0, 0, 2.0, 1.0), ("screw", -9.9, 3.9, 1.8)],
    "rifle_scoped": [("ribs", 3, 9.8, 4.5, 13.8, 4.5, 0, 0.45, 1.4, 0.7), ("ribs", 5, -13.6, 3.6, -14.2, 6.2, -1.0, 0, 2.0, 1.0), ("ribs", 4, -10.4, 4.6, -9.4, 6.4, 1.0, 0, 1.6, 0.8)],
    "shotgun_pump": [("screw", 10.2, 2.4, 2.4), ("screw", 10.2, 5.2, 1.8), ("ribs", 6, -12.4, -0.8, -13.6, 1.4, -1.0, -0.12, 2.0, 1.0)],
    "shotgun_semi": [("screw", 11.0, 1.4, 2.2), ("screw", -8.0, 2.2, 2.2), ("ribs", 6, -12.4, 1.6, -13.4, 4.4, -1.0, -0.05, 2.0, 1.0)],
    "shotgun_auto": [("ribs", 2, -11.6, 4.3, -2.6, 4.3, 0, 0.5, 1.7, 0.8), ("screw", 16.0, 7.2, 2.2), ("screw", -12.8, 7.2, 2.0), ("ribs", 5, -15.6, 3.6, -16.2, 6.2, -1.0, 0, 2.0, 1.0)],
    "shotgun_sawed": [("screw", 5.8, 4.3, 2.0), ("screw", 0, 3, 2.0), ("screw", 3, 2, 1.8)],
    "sniper_light": [("ribs", 6, -12, 0.4, -12.8, 2.4, -1.0, -0.1, 2.0, 1.0), ("screw", 4, 3.6, 2.0), ("screw", -30, 1.5, 2.6), ("screw", 11.8, 1.7, 3.6), ("screw", -4.2, 2.2, 3.6)],
    "sniper_heavy": [("ribs", 2, -7.8, 2.7, 0.4, 2.7, 0, 0.55, 1.7, 0.8), ("screw", 15, 6.2, 2.2), ("screw", -10, 6.1, 2.2), ("screw", 1.4, 5.8, 1.8), ("ribs", 4, -15.0, 3.2, -15.6, 5.6, -1.1, 0.05, 2.0, 1.0)],
    "sniper_auto": [("screw", 4.0, 5.7, 2.0), ("screw", 15.4, 6.2, 2.2), ("screw", -11.0, 5.4, 2.0), ("ribs", 5, -14, 3.6, -14.6, 6.2, -1.0, 0, 2.0, 1.0)],
    "sniper_auto_b": [("ribs", 4, -10.4, 4.5, -5, 4.5, 0, 0.55, 1.7, 0.8), ("screw", 15.4, 6.6, 2.2), ("screw", 4.0, 6.4, 2.0)],
    "sniper_lever": [("screw", 2, 3, 1.8), ("screw", -30, 1, 2.6), ("screw", 9.0, 2.2, 2.4), ("screw", 9.0, 5.9, 2.0), ("screw", -5.5, 2.4, 2.4)],
    "mg_light": [("ribs", 3, 8.5, 4.5, 13.8, 4.5, 0, 0.58, 1.7, 0.8), ("screw", -11.4, 4.4, 2.2), ("screw", 6.6, 6.8, 2.0), ("ribs", 5, -14, 3.8, -14.6, 6.2, -1.1, 0, 2.2, 1.1)],
    "mg_medium": [("ribs", 4, -10.8, 3.6, -6.8, 3.6, 0, 0.8, 2.0, 0.9), ("screw", -4.2, 3.4, 2.4), ("screw", -11.8, 7.2, 2.2), ("ribs", 5, -14, 3.8, -14.6, 6.4, -1.1, 0, 2.2, 1.1)],
    "mg_heavy": [("screw", 4.2, 5.6, 2.6), ("screw", -4.2, 5.6, 2.6), ("screw", 10, 3, 2.6), ("ribs", 3, -6, 3.0, 2, 3.0, 0, 0.7, 2.0, 0.9)],
    "grenade_launcher": [("screw", -4.0, 7.0, 2.2), ("screw", -9.0, 4.4, 2.2), ("ribs", 5, -21.0, 3.4, -21.6, 6.2, -1.1, 0, 2.2, 1.1)],
    "flamethrower": [("ribs", 4, -10, 2.6, -4, 2.6, 0, 0.5, 1.6, 0.8), ("screw", 12.0, 3.2, 2.4)],
    "crossbow": [("screw", 10, 2.4, 2.4), ("screw", -6.4, 2.9, 2.4), ("ribs", 6, -14, 2.6, -14.6, 4.6, -1.0, 0, 2.0, 1.0)],
}

# How far a place may move to find a surface that fits, in millimeters, the nearest first
NEAR = sorted(((dy, dz) for dy in range(-24, 25, 3) for dz in range(-15, 16, 3)), key=lambda v: math.hypot(*v))


def find(name, item, finishes):
    """What has to be built, with its place on the surface: (kind, places, size, key of the finish)."""
    keys = {material.name: key for key, material in finishes.items()}
    mesh = item.data
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [tuple(face.vertices) for face in mesh.polygons])
    ports = [mark[1:] for mark in weapon_parts.MARKS if mark[0] == "port"]
    found = []

    # Half length and half height of everything that is written there
    words = [(y, z, size * 3.4, size * 1.1) for y, z, size, *_ in (mark[1:] for mark in weapon_parts.MARKS if mark[0] == "number")]
    words += [(y / 100, z / 100, len(text) * size * 0.00038, size * 0.001) for text, y, z, size, _ in (values[1:] for values in weapon_details._PLACED.get(name, ()) if values[0] == "text")]

    # What lies in the box of a part that moves would move with it, although it sits on the receiver.
    boxes = [(what["box"], what.get("below", 9)) for what in weapon_split.MODELS.get(name, ({}, None))[0].values()]

    def surface(side, y, z):
        if any(abs(y - a) < long and abs(z - b) < tall for a, b, long, tall in words):
            return None
        if side > 0 and any(a - 0.006 < y < b + 0.006 and c - 0.014 < z < d + 0.006 for a, b, c, d, _ in ports):
            return None
        place, normal, face, _ = tree.ray_cast(Vector((side * 0.25, y, z)), Vector((-side, 0, 0)))
        if place is None or abs(normal.x) < 0.8:
            return None
        if any(x0 < place.x < x1 and y0 - 0.004 < y < y1 + 0.004 and z0 - 0.004 < z < min(z1, below) + 0.004 for (x0, x1, y0, y1, z0, z1), below in boxes):
            return None
        return place, normal if normal.x * side > 0 else -normal, keys.get(mesh.materials[mesh.polygons[face].material_index].name)

    taken = []

    def screw(side, y, z, radius):
        # The whole head has to lie on one flat surface, the nearest free one is good enough.
        for dy, dz in NEAR:
            a, b = y + dy / 1000, z + dz / 1000
            around = [surface(side, a + da * radius, b + db * radius) for da, db in ((0, 0), (1.4, 0), (-1.4, 0), (0, 1.4), (0, -1.4), (1, 1), (1, -1), (-1, 1), (-1, -1))]
            if not all(around) or max(p.x for p, *_ in around) - min(p.x for p, *_ in around) > 0.0006:
                continue
            if any(s == side and math.hypot(a - c, b - d) < radius + other + 0.001 for s, c, d, other in taken):
                continue
            taken.append((side, a, b, radius))
            found.append(("screw", (around[0][0], around[0][1]), radius, "park"))
            return

    def ribs(side, values, dy, dz):
        count, y0, z0, y1, z1, along, up, width, height = values
        rows = []
        for n in range(count):
            steps = max(6, round(math.hypot(y1 - y0, z1 - z0) / 0.25))
            line = [surface(side, (y0 + along * n + (y1 - y0) * i / steps) / 100 + dy / 1000, (z0 + up * n + (z1 - z0) * i / steps) / 100 + dz / 1000) for i in range(steps + 1)]
            if not all(line):
                continue
            level = statistics.median(p.x for p, *_ in line)
            if any(abs(p.x - level) > 0.004 for p, *_ in line) or any(abs(a[0].x - 2 * b[0].x + c[0].x) > 0.0005 for a, b, c in zip(line, line[1:], line[2:])):
                # Not across grooves, holes and steps
                continue
            rows.append(("rib", [(p, normal) for p, normal, _ in line], (width / 1000, height / 1000), line[len(line) // 2][2] or "park"))
        return rows

    specs = list(RAISED.get(name, ()))
    for kind, *values in weapon_parts.MARKS:
        if kind == "rail" and name in RAISED:
            # Screws that hold the rail
            y0, y1, z = values
            count = max(2, round((y1 - y0) / 0.07))
            specs += [("screw", (y0 + (y1 - y0) * (i + 0.5) / count) * 100, z * 100 - 0.75, 1.6) for i in range(count)]
    for side in (-1, 1):
        for kind, *values in sorted(specs):
            if kind == "screw":
                y, z, radius = values
                screw(side, y / 100, z / 100, radius / 1000)
                continue
            best = []
            for dy, dz in NEAR:
                rows = ribs(side, values, dy, dz)
                if len(rows) > len(best):
                    best = rows
                if len(best) == values[0]:
                    break
            found += best
            taken += [(side, p.y, p.z, size[0] / 2) for _, line, size, _ in best for p, _ in line]
    return found


def build(found, m):
    parts = []
    for kind, places, size, finish in found:
        if kind == "screw":
            place, normal = places
            if size >= 0.002:
                parts += weapon_parts.cap_screw(place.y, place.z, abs(place.x), m, size * 0.9, 1 if place.x > 0 else -1, 0.0022)
                continue
            head = lathe([(-0.003, size), (0.0007, size), (0.0012, size * 0.82), (0.0012, size * 0.5), (0.0001, size * 0.48)], 0, m[finish], sides=16)
            hole = lathe([(0.0001, size * 0.5), (0.0003, size * 0.5)], 0, m["dark"], sides=6)
            parts += move([head, hole], Matrix.Translation(place) @ Vector((0, 1, 0)).rotation_difference(normal).to_matrix().to_4x4())
            continue
        width, height = size
        rings, count = [], len(places)
        way = (places[-1][0] - places[0][0]).normalized()
        length = (places[-1][0] - places[0][0]).length
        # Both ends are round.
        dense = [0, 0.12, 0.35, 0.65]
        spots = [(width / 2 * d, math.sin(math.acos(1 - d)) if d else 0.08) for d in dense]
        rows = spots + [(length * i / (count - 1), 1.0) for i in range(count) if width / 2 < length * i / (count - 1) < length - width / 2] + [(length - d, k) for d, k in reversed(spots)]
        for distance, full in rows:
            t = distance / length * (count - 1)
            i = min(int(t), count - 2)
            place, normal = places[i][0].lerp(places[i + 1][0], t - i), places[i][1].lerp(places[i + 1][1], t - i).normalized()
            across = normal.cross(way).normalized()
            rings.append([place + normal * (height * max(full, 0.1) * math.sin(a) - 0.0004) + across * (width / 2 * full * math.cos(a)) for a in (math.pi * k / 6 for k in range(7))])
        parts.append(loft(rings, m[finish], "rib"))
    return parts
