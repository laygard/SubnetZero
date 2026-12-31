"""Puts cartridges into the magazines of finished weapon models. Run it after weapon_split.py:
    python3 tools/assets/magazine_rounds.py [name ...]

The upper end of a magazine is an open shell in the models. It gets walls inside, lips that hold the cartridges, and two nodes of its own
below "magazine": "rounds" with the cartridges on top, and "follower", the plate that a spring pushes up when nothing is left. The game shows
one of them. Belts and the shells of the drum already exist, they only move into "rounds".
A second run replaces what the first one has made."""
import math
import os
import sys
from collections import Counter, defaultdict

import numpy as np

from weapon_split import _drop_unused, _pieces, _read, _values, _write

FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "assets", "weapons")
MADE = "magazine_"

# Real sizes in meters: (behind the head, radius) of the case, then of the bullet.
PISTOL = (((0, 0.0040), (0.0004, 0.00485), (0.0013, 0.00485), (0.0014, 0.0043), (0.0022, 0.0043), (0.0027, 0.0049), (0.0190, 0.0048)), ((0.0190, 0.0045), (0.0225, 0.0043), (0.0255, 0.0036), (0.0278, 0.0024), (0.0290, 0.0009), (0.0291, 0)))
RIFLE = (((0, 0.0040), (0.0004, 0.0048), (0.0012, 0.0048), (0.0013, 0.0042), (0.0025, 0.0042), (0.0030, 0.0048), (0.0365, 0.0045), (0.0390, 0.0032), (0.0445, 0.0032)), ((0.0445, 0.00285), (0.0480, 0.00275), (0.0520, 0.0021), (0.0555, 0.0011), (0.0574, 0.0004), (0.0575, 0)))
SHORT = (((0, 0.0048), (0.0004, 0.00565), (0.0014, 0.00565), (0.0015, 0.0050), (0.0028, 0.0050), (0.0033, 0.00565), (0.0300, 0.0050), (0.0330, 0.0043), (0.0387, 0.0043)), ((0.0387, 0.00395), (0.0430, 0.0038), (0.0480, 0.0029), (0.0525, 0.0016), (0.0556, 0.0005), (0.0557, 0)))
LARGE = (((0, 0.0050), (0.0004, 0.0060), (0.0014, 0.0060), (0.0015, 0.0052), (0.0030, 0.0052), (0.0036, 0.0060), (0.0396, 0.0057), (0.0430, 0.0043), (0.0510, 0.0043)), ((0.0510, 0.0039), (0.0560, 0.0037), (0.0620, 0.0028), (0.0675, 0.0014), (0.0704, 0.0005), (0.0705, 0)))
HUGE = (((0, 0.0063), (0.0005, 0.0074), (0.0017, 0.0074), (0.0018, 0.0064), (0.0036, 0.0064), (0.0042, 0.0074), (0.0420, 0.0070), (0.0460, 0.0048), (0.0530, 0.0048)), ((0.0530, 0.0043), (0.0580, 0.0041), (0.0640, 0.0030), (0.0690, 0.0014), (0.0716, 0.0005), (0.0717, 0)))

WEAPONS = {
    **{f"pistol_{name}": PISTOL for name in ("standard", "burst", "silenced", "auto", "dual")},
    **{f"smg_{name}": PISTOL for name in ("compact", "cheap", "fast", "silenced", "piercing")},
    **{f"rifle_{name}": RIFLE for name in ("allround", "silenced", "burst", "scoped", "budget", "budget_b")},
    "rifle_heavy": SHORT, "rifle_heavy_scoped": SHORT, "mg_light": RIFLE,
    "sniper_light": LARGE, "sniper_auto": LARGE, "sniper_auto_b": LARGE, "sniper_heavy": HUGE,
}
# What lies in there already, by its material. "mark" are the shells behind the window of the drum.
READY = {"mg_medium": ("brass",), "mg_heavy": ("brass",), "shotgun_auto": ("shell_red", "shell_brass", "mark")}

# The builder has thrown away most of the uppermost walls of these, because they are hidden in the weapon: back and front (ahead, up) of the
# opening, and of the row of corners below it.
TORN = {
    "rifle_allround": ((0.0808, 0.0040), (0.1407, 0.0088), (0.0839, -0.0253), (0.1437, -0.0185)),
    "rifle_silenced": ((0.0808, 0.0040), (0.1407, 0.0088), (0.0839, -0.0253), (0.1437, -0.0185)),
    "rifle_burst": ((0.0823, 0.0030), (0.1417, 0.0049), (0.0833, -0.0211), (0.1427, -0.0182)),
}

COLOURS = {
    "brass": ((0.70, 0.38, 0.08), 0.9, 0.32), "copper": ((0.55, 0.20, 0.07), 0.9, 0.36), "inside": ((0.012, 0.012, 0.013), 0.3, 0.7),
    "lip": ((0.06, 0.06, 0.065), 0.7, 0.45), "follower": ((0.09, 0.095, 0.09), 0.0, 0.55),
}
WALL, DEEP = 0.0009, 0.02


class Shape:
    """Triangles by colour, in the frame of the upper end: x to the right, ahead along the cartridges, up out of the magazine."""

    def __init__(self):
        self.parts = defaultdict(lambda: ([], [], []))

    def face(self, colour, corners, normals=None):
        """A flat polygon, or a smooth one with its own normals. Its front is where the corners run against the clock."""
        corners = np.asarray(corners, float)
        if normals is None:
            flat = np.cross(corners[1] - corners[0], corners[2] - corners[0])
            normals = [flat / np.linalg.norm(flat)] * len(corners)
        places, ways, triangles = self.parts[colour]
        start = len(places)
        places.extend(corners)
        ways.extend(normals)
        triangles.extend((start, start + i, start + i + 1) for i in range(1, len(corners) - 1))

    def turned(self, colour, outline, x, back, up, sides=16):
        """A round body along the way ahead. Edges stay sharp where the outline bends much."""
        ways = [np.array([r0 - r1, y1 - y0]) / math.hypot(y1 - y0, r0 - r1) for (y0, r0), (y1, r1) in zip(outline, outline[1:])]
        ring = [(math.cos(i * math.tau / sides), math.sin(i * math.tau / sides)) for i in range(sides + 1)]
        for i, ((y0, r0), (y1, r1)) in enumerate(zip(outline, outline[1:])):
            def soft(k):
                if 0 <= k < len(ways) and ways[k] @ ways[i] > 0.82:
                    both = ways[k] + ways[i]
                    return both / np.linalg.norm(both)
                return ways[i]
            low, high = soft(i - 1), soft(i + 1)
            for (c0, s0), (c1, s1) in zip(ring, ring[1:]):
                corners = [(x + c0 * r0, back + y0, up + s0 * r0), (x + c0 * r1, back + y1, up + s0 * r1), (x + c1 * r1, back + y1, up + s1 * r1), (x + c1 * r0, back + y0, up + s1 * r0)]
                normals = [(c0 * low[1], low[0], s0 * low[1]), (c0 * high[1], high[0], s0 * high[1]), (c1 * high[1], high[0], s1 * high[1]), (c1 * low[1], low[0], s1 * low[1])]
                if r1 == 0:
                    corners, normals = [corners[0], corners[1], corners[3]], [normals[0], normals[1], normals[3]]
                self.face(colour, corners, normals)
        if outline[0][1] > 0:
            y, r = outline[0]
            self.face(colour, [(x + c * r, back + y, up + s * r) for c, s in ring[:-1]])


def outline_of(wide, back, front, corner):
    """Rectangle with round corners, against the clock seen from above."""
    corner = min(corner, wide * 0.9)
    result = []
    for x, y, first in ((wide, front, 0), (-wide, front, 90), (-wide, back, 180), (wide, back, 270)):
        for step in (0, 30, 60, 90):
            a = math.radians(first + step)
            result.append((x - math.copysign(corner, x) + math.cos(a) * corner, y - (corner if y == front else -corner) + math.sin(a) * corner))
    return result


def well(shape, wide, back, front, capped, deep=DEEP):
    """Walls inside. Where the model has only a shell, also the edge between outside and inside."""
    inner = outline_of(wide - WALL, back + WALL, front - WALL, 0.0018)
    outer = outline_of(wide, back, front, 0.0026)
    for i, (x0, y0) in enumerate(inner):
        x1, y1 = inner[(i + 1) % len(inner)]
        if math.hypot(x1 - x0, y1 - y0) < 1e-6:
            continue
        shape.face("inside", [(x0, y0, 0), (x0, y0, -deep), (x1, y1, -deep), (x1, y1, 0)][::-1])
        if not capped:
            (u0, v0), (u1, v1) = outer[i], outer[(i + 1) % len(outer)]
            shape.face("lip", [(x0, y0, 0), (u0, v0, 0), (u1, v1, 0), (x1, y1, 0)])
    shape.face("inside", [(x, y, -deep) for x, y in inner])


def mend(shape, wide, half, middle, ahead, up, low):
    """Outer walls from the opening down to a row of corners that is still there."""
    (y0, z0), (y1, z1) = [((np.array([0, *point]) - middle) @ ahead, (np.array([0, *point]) - middle) @ up) for point in low]
    top = outline_of(wide - 0.0001, -half, half, 0.0026)
    bottom = outline_of(wide - 0.0001, y0, y1, 0.0026)
    lower = [(x, y, z0 + (z1 - z0) * (y - y0) / (y1 - y0)) for x, y in bottom]
    for i in range(len(top)):
        k = (i + 1) % len(top)
        if math.dist(top[i], top[k]) > 1e-6:
            shape.face("lip", [(*top[i], 0), lower[i], lower[k], (*top[k], 0)])


def lips(shape, wide, back, front):
    """Bent sheet on both sides that keeps the upper cartridge from jumping out."""
    y0, y1 = back + 0.0012, back + (front - back) * 0.58
    outside = [(wide, -0.0002), (wide, 0.0020), (wide - 0.0010, 0.0036), (wide - 0.0026, 0.0046), (wide - 0.0042, 0.0049)]
    inside = [(wide - 0.0009, -0.0002), (wide - 0.0009, 0.0018), (wide - 0.0016, 0.0029), (wide - 0.0029, 0.0038), (wide - 0.0043, 0.0041)]
    for side in (1, -1):
        def put(corners):
            shape.face("lip", corners if side > 0 else [(-x, y, z) for x, y, z in corners[::-1]])
        for (a, b), (c, d) in zip(zip(outside, outside[1:]), zip(inside, inside[1:])):
            put([(*a[:1], y0, a[1]), (*a[:1], y1, a[1]), (*b[:1], y1, b[1]), (*b[:1], y0, b[1])][::-1])
            put([(*c[:1], y0, c[1]), (*c[:1], y1, c[1]), (*d[:1], y1, d[1]), (*d[:1], y0, d[1])])
            put([(a[0], y0, a[1]), (b[0], y0, b[1]), (d[0], y0, d[1]), (c[0], y0, c[1])])
            put([(a[0], y1, a[1]), (b[0], y1, b[1]), (d[0], y1, d[1]), (c[0], y1, c[1])][::-1])
        a, b = outside[-1], inside[-1]
        put([(a[0], y0, a[1]), (a[0], y1, a[1]), (b[0], y1, b[1]), (b[0], y0, b[1])][::-1])


def cartridges(shape, kind, wide, back, front, single, top):
    case, bullet = kind
    length, radius = bullet[-1][0], max(r for _, r in case)
    room = front - back - 2 * WALL - 0.002
    along = min(1, room / length)
    thin = min(1, (wide - WALL - 0.0002) / radius)
    radius *= thin
    aside = 0 if single else min(radius * 0.88, wide - WALL - radius - 0.0002)
    step = 2 * math.sqrt(max(radius ** 2 - aside ** 2, (radius * 0.4) ** 2))
    start = back + WALL + 0.001
    height, side = top - radius, 1
    while height > top - DEEP * 0.95:
        for colour, outline in (("brass", case), ("copper", bullet)):
            shape.turned(colour, [(y * along, r * thin) for y, r in outline], side * aside, start, height)
        height -= step
        side = -side


def follower(shape, wide, back, front, single, top):
    """The plate below the cartridges. On one side it has a rib as high as half a cartridge."""
    inner = outline_of(wide - WALL - 0.0003, back + WALL + 0.0004, front - WALL - 0.0008, 0.0015)
    level = top - 0.0052
    shape.face("follower", [(x, y, level) for x, y in inner])
    for (x0, y0), (x1, y1) in zip(inner, inner[1:] + inner[:1]):
        if math.hypot(x1 - x0, y1 - y0) > 1e-6:
            shape.face("follower", [(x0, y0, level - 0.004), (x1, y1, level - 0.004), (x1, y1, level), (x0, y0, level)])
    half = wide - WALL - 0.001
    x0, x1 = (-half * 0.45, half * 0.45) if single else (0.0004, half)
    y0, y1, high = back + 0.004, front - 0.006, level + 0.0030
    slope = min(0.0016, (x1 - x0) * 0.3)
    a, b = [(x0, y0, level), (x1, y0, level), (x1, y1, level), (x0, y1, level)], [(x0 + slope, y0 + slope, high), (x1 - slope, y0 + slope, high), (x1 - slope, y1 - slope * 2, high), (x0 + slope, y1 - slope * 2, high)]
    shape.face("follower", b)
    for i in range(4):
        k = (i + 1) % 4
        shape.face("follower", [a[i], a[k], b[k], b[i]])


def rim_of(places, triangles):
    """The open upper end of a magazine: half of its width, its middle, the way up out of it and how long it is, or None."""
    names, corner = np.unique(np.round(places * 2e5).astype(np.int64), axis=0, return_inverse=True)
    corner = corner.reshape(-1)
    edges = Counter(tuple(sorted((t[i], t[(i + 1) % 3]))) for t in corner[triangles] for i in range(3))
    beside = defaultdict(set)
    for (a, b), count in edges.items():
        if count == 1:
            beside[a].add(b)
            beside[b].add(a)
    best, seen = None, set()
    for first in beside:
        if first in seen:
            continue
        loop, wait = [], [first]
        while wait:
            at = wait.pop()
            if at not in seen:
                seen.add(at)
                loop.append(at)
                wait.extend(beside[at])
        points = names[loop] / 2e5
        size = np.ptp(points, axis=0)
        # Some have lost a piece of their front wall, only the edge at the top counts.
        points = points[points[:, 2] > points[:, 2].max() - max(0.009, size[1] * 0.25)] if size[2] > 0.022 else points
        if len(points) < 6 or np.ptp(points[:, 0]) < 0.012 or np.ptp(points[:, 1]) < 0.02:
            continue
        if best is None or points[:, 2].max() > best[:, 2].max():
            best = points
    if best is None:
        return None
    middle = (best.min(0) + best.max(0)) / 2
    slope = np.polyfit(best[:, 1], best[:, 2], 1)[0]
    up = np.array([0, -slope, 1]) / math.hypot(slope, 1)
    ahead = np.array([0, up[2], -up[1]])
    way = (best - middle) @ ahead
    height = np.median((best - middle) @ up)
    middle = middle + ahead * (way.min() + way.max()) / 2 + up * height
    return np.ptp(best[:, 0]) / 2, middle, ahead, up, np.ptp(way) / 2


class Model:
    def __init__(self, path):
        self.path = path
        self.document, self.binary = _read(path)
        self.nodes = self.document["nodes"]
        self.magazine = next((node for node in self.nodes if node.get("name") == "magazine"), None)

    @property
    def primitives(self):
        return self.document["meshes"][self.magazine["mesh"]]["primitives"]

    def material(self, colour):
        name = MADE + colour
        for i, known in enumerate(self.document["materials"]):
            if known.get("name") == name:
                return i
        (r, g, b), metal, rough = COLOURS[colour]
        self.document["materials"].append({"name": name, "pbrMetallicRoughness": {"baseColorFactor": [r, g, b, 1], "metallicFactor": metal, "roughnessFactor": rough}})
        return len(self.document["materials"]) - 1

    def name_of(self, primitive):
        return self.document["materials"][primitive["material"]].get("name", "")

    def accessor(self, values, kind, target):
        self.binary.extend(b"\0" * (-len(self.binary) % 4))
        self.document["bufferViews"].append({"buffer": 0, "byteOffset": len(self.binary), "byteLength": values.nbytes, "target": target})
        self.binary.extend(values.tobytes())
        result = {"bufferView": len(self.document["bufferViews"]) - 1, "componentType": 5126 if values.dtype == np.float32 else 5123, "count": len(values), "type": kind}
        if kind == "VEC3" and target == 34962:
            result.update(min=[float(v) for v in values.min(0)], max=[float(v) for v in values.max(0)])
        self.document["accessors"].append(result)
        return len(self.document["accessors"]) - 1

    def written(self, shapes):
        """Primitives of several (shape, middle, ahead, up)."""
        merged = defaultdict(lambda: ([], [], []))
        for shape, middle, ahead, up in shapes:
            frame = np.array([(1, 0, 0), ahead, up], float)
            for colour, (places, normals, triangles) in shape.parts.items():
                p, n, t = merged[colour]
                t.append(np.array(triangles) + sum(len(x) for x in p))
                p.append(np.array(places) @ frame + middle)
                n.append(np.array(normals) @ frame)
        result = []
        for colour, (p, n, t) in merged.items():
            def turned(values):
                values = np.concatenate(values)
                return np.stack([values[:, 0], values[:, 2], -values[:, 1]], axis=1).astype(np.float32)
            result.append({"attributes": {"POSITION": self.accessor(turned(p), "VEC3", 34962), "NORMAL": self.accessor(turned(n), "VEC3", 34962)},
                           "indices": self.accessor(np.concatenate(t).astype(np.uint16).reshape(-1), "SCALAR", 34963), "material": self.material(colour)})
        return result

    def places(self, primitive):
        points = _values(self.document, self.binary, primitive["attributes"]["POSITION"])
        return np.stack([points[:, 0], -points[:, 2], points[:, 1]], axis=1).astype(float), _values(self.document, self.binary, primitive["indices"]).reshape(-1, 3).astype(np.int64)

    def child(self, name, primitives):
        old = next((node for node in self.nodes if node.get("name") == name), None)
        if old is not None:
            self.document["meshes"][old["mesh"]]["primitives"] = primitives
            return
        self.document["meshes"].append({"name": f"magazine_{name}", "primitives": primitives})
        self.nodes.append({"name": name, "mesh": len(self.document["meshes"]) - 1})
        self.magazine.setdefault("children", []).append(len(self.nodes) - 1)

    def save(self):
        _drop_unused(self.document, self.binary)
        self.document["buffers"][0]["byteLength"] = len(self.binary) + (-len(self.binary) % 4)
        _write(self.path, self.document, self.binary)


def without(model, primitive, gone):
    """Takes pieces out of a primitive: gone(low, high) says which."""
    places, triangles = model.places(primitive)
    piece = _pieces(places, triangles)
    kept = np.ones(len(triangles), bool)
    for number in np.unique(piece):
        used = places[np.unique(triangles[piece == number])]
        if gone(used.min(0), used.max(0)):
            kept[piece == number] = False
    if not kept.all():
        primitive["indices"] = model.accessor(triangles[kept].astype(np.uint16).reshape(-1), "SCALAR", 34963)
    return kept.any()


def fill(name):
    model = Model(os.path.join(FOLDER, f"{name}.glb"))
    mesh = model.document["meshes"][model.magazine["mesh"]]
    mesh["primitives"] = [p for p in mesh["primitives"] if not model.name_of(p).startswith(MADE)]
    ready = [p for p in mesh["primitives"] if model.name_of(p) in READY.get(name, ())]
    if name in READY:
        old = next((node for node in model.nodes if node.get("name") == "rounds"), None)
        if old is None:
            mesh["primitives"] = [p for p in mesh["primitives"] if p not in ready]
            model.child("rounds", ready)
    pistol = name.startswith("pistol")
    if pistol:
        # The simple cartridge of the model makes room for a better one.
        mesh["primitives"] = [p for p in mesh["primitives"] if model.name_of(p) != "brass" or without(model, p, lambda low, high: high[2] > 0.01)]
    rims = []
    for shift in ((0, -0.34) if name == "pistol_dual" else (0,)):
        found = []
        for primitive in mesh["primitives"]:
            places, triangles = model.places(primitive)
            mine = triangles[np.abs(places[triangles][:, :, 0].mean(1) - shift) < 0.08]
            if len(mine):
                places = places - (shift, 0, 0)
                found.append(rim_of(places, mine))
        found = [rim for rim in found if rim is not None]
        if found:
            rims.append((shift, max(found, key=lambda rim: rim[1][2])))
    if name in ("mg_medium", "mg_heavy"):
        model.save()
        print(f"{name}: belt")
        return
    if name in TORN:
        back, front = (np.array([0, *point]) for point in TORN[name][:2])
        ahead = (front - back) / np.linalg.norm(front - back)
        rims = [(0, (0.0112, (back + front) / 2, ahead, np.array([0, -ahead[2], ahead[1]]), np.linalg.norm(front - back) / 2))]
    fixed, full, empty = [], [], []
    for shift, (wide, middle, ahead, up, half) in rims:
        middle = middle * (0, 1, 1) + (shift, 0, 0)
        # The magazine of a pistol is closed around a narrow opening, a little wider below it.
        around = 0.0012 if pistol else 0
        wide, half = wide + around, half + around
        inside, rounds, plate = Shape(), Shape(), Shape()
        well(inside, wide, -half, half, capped=pistol, deep=0.042 if name == "shotgun_auto" else DEEP)
        if name in TORN:
            mend(inside, wide, half, middle, ahead, up, TORN[name][2:])
        top = 0.0052 if pistol else 0.0038
        if not pistol and name != "shotgun_auto":
            lips(inside, wide, -half, half)
        if name not in READY:
            cartridges(rounds, WEAPONS[name], wide, -half, half, pistol, top)
            full.append((rounds, middle, ahead, up))
        follower(plate, wide, -half, half, pistol, top if name not in READY else 0)
        fixed.append((inside, middle, ahead, up))
        empty.append((plate, middle, ahead, up))
        print(f"{name}: opening {wide * 2000:.1f} x {half * 2000:.1f} mm at {np.round(middle, 4).tolist()}, up {np.round(up, 2).tolist()}")
    mesh["primitives"] = mesh["primitives"] + model.written(fixed)
    if full:
        # What shows through holes and windows in the side is gone as well when nothing is left.
        old = next((model.document["meshes"][node["mesh"]]["primitives"] for node in model.nodes if node.get("name") == "rounds"), [])
        behind = [p for p in mesh["primitives"] if model.name_of(p) == "brass"]
        mesh["primitives"] = [p for p in mesh["primitives"] if p not in behind]
        model.child("rounds", model.written(full) + behind + [p for p in old if not model.name_of(p).startswith(MADE)])
    model.child("follower", model.written(empty))
    model.save()


if __name__ == "__main__":
    for weapon in sys.argv[1:] or [*WEAPONS, *READY]:
        fill(weapon)
