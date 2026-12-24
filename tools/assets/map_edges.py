"""Edges of maps that one can look over: fences, broken walls, ropes and what stands behind them, and rubble at the foot of walls.

The collision stays with the scripts of the maps. Parts that belong to a barrier stand inside of its box.
"""
import math

import numpy as np

import map_kit as kit
from geometry import linear, quads, unit
from map_kit import CONCRETE, METAL, WOOD, Face, mesh, shade
from map_scenery import STUCCO, leaf_cloud

# Its own numbers, so that a longer fence does not turn the leaves of all trees.
random = np.random.default_rng(404)

RUST = (150, 92, 58)


def between(a, b, share):
    return np.array(a, dtype=float) + (np.array(b, dtype=float) - np.array(a, dtype=float)) * share


def card(origin, right, up, width, height, name, tint=(255, 255, 255), alpha=1.0, flip=False):
    """Picture of the sheet of damage anywhere in space, seen from the side where right is right."""
    u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["scars"], name)
    mesh.sheet(origin, right, up, width, height, "scars", tint, uv=(u1, v0, u0, v1) if flip else (u0, v0, u1, v1), alpha=alpha)


def strand(points, radius, material, tint=(255, 255, 255), sides=4):
    """Thin line through many points: one ring at each of them, so that ropes and wires stay cheap."""
    points = np.array(points, dtype=float)
    closed = np.linalg.norm(points[0] - points[-1]) < 1e-6
    ways = np.gradient(points, axis=0)
    if closed:
        ways[0] = ways[-1] = points[1] - points[-2]
    side, turn = np.cross(ways[0], (0, 1, 0) if abs(unit(ways[0])[1]) < 0.9 else (1, 0, 0)), np.linspace(0, 2 * math.pi, sides, endpoint=False)
    grid, normals = [], []
    for point, way in zip(points, ways):
        way = unit(way)
        side = unit(side - way * (side @ way))
        ring = np.cos(turn)[:, None] * side + np.sin(turn)[:, None] * np.cross(way, side)
        grid.append(point + ring * radius)
        normals.append(ring)
    index = np.arange(len(points) * sides).reshape(-1, sides)
    mesh.add(material, np.concatenate(grid), np.concatenate(normals), quads(np.concatenate([index, index[:, :1]], 1)), tint)


# ---------- Barriers ----------

def wire_fence(a, b, height=1.8, y=0.0, torn=(), post=2.4, tint=(122, 134, 122), plinth=0.0, name="wire"):
    """Posts with wire mesh from a to b, two places (x, z) along one axis. One sees it from the right side of the way from a to b.

    torn: numbers of the fields where the mesh has come off and hangs down.
    """
    a, b = np.array((a[0], y, a[1]), dtype=float), np.array((b[0], y, b[1]), dtype=float)
    length = np.linalg.norm(b - a)
    way, up = (b - a) / length, np.array((0.0, 1.0, 0.0))
    count = max(1, round(length / post))
    wide = length / count
    if plinth:
        side = np.cross(way, up)
        low, high = np.minimum(a, b) - np.abs(side) * 0.07, np.maximum(a, b) + np.abs(side) * 0.07
        mesh.box(low - (0, 0.05, 0), high + (0, plinth, 0), CONCRETE, (206, 202, 192), 0.012, 2.4, ("-y",))
    for i in range(count + 1):
        foot = a + way * wide * i
        lean = way * random.uniform(-0.03, 0.03)
        mesh.lathe(foot, up + lean, [(0, 0.03), (height + 0.05, 0.03), (height + 0.07, 0.012)], METAL, shade(tint, random.uniform(0.85, 1.05)), 6)
        if random.random() < 0.6:
            mesh.lathe(foot + up * (plinth + 0.002), up, [(0, 0.037), (random.uniform(0.05, 0.16), 0.033)], METAL, RUST, 6, False)
    for i in range(count):
        p = a + way * wide * i
        if i in torn:
            # Only the lower part is left, the rest hangs over it.
            left = random.uniform(0.35, 0.5) * height
            card(p + up * plinth, way, up, wide, left - plinth, name, (222, 206, 190))
            slack = unit(up * 0.8 + np.cross(up, way) * 0.12)
            card(p + up * (left - 0.36) + np.cross(way, up) * 0.05, unit(way + up * 0.12), slack, wide * 0.8, 0.55, name, (214, 190, 170))
        else:
            for k in range(2):
                rusty = random.uniform(0, 1) ** 2
                card(p + way * wide * k / 2 + up * plinth, way, up, wide / 2, height - 0.03 - plinth, name, (196 - 10 * rusty, 200 - 40 * rusty, 194 - 70 * rusty))
        # Wires that hold the mesh
        for h, sag in ((height - 0.02, 0.012), (plinth + 0.06, 0.0), ((height + plinth) / 2, 0.008)):
            if i in torn and h > height * 0.4:
                h, sag = h, 0.14 if h > height * 0.9 else 0.3
            strand([p + up * h, p + way * wide / 2 + up * (h - sag), p + way * wide + up * h], 0.0045, METAL, (168, 166, 156), 3)


def picket_fence(a, b, height=1.0, y=0.0, tint=(214, 190, 158), missing=0.08, broken=0.1, board=0.095, gap=0.075, paint=None):
    """Low fence of boards. Some of them are gone, broken or hang on one nail. One sees it from the right side of the way from a to b."""
    a, b = np.array((a[0], y, a[1]), dtype=float), np.array((b[0], y, b[1]), dtype=float)
    length = np.linalg.norm(b - a)
    way, up = (b - a) / length, np.array((0.0, 1.0, 0.0))
    front = np.cross(way, up)

    def plank(foot, along, wide, long, thick, tone, point=0.0, stuff=WOOD):
        """Board that starts at the middle of its lower end."""
        side = np.cross(along, front)
        outline = [foot - side * wide / 2, foot + side * wide / 2, foot + side * wide / 2 + along * long, foot + along * (long + point), foot - side * wide / 2 + along * long]
        for depth, normal in ((thick, front), (0, -front)):
            mesh.add(stuff, np.array(outline) + front * depth, [normal] * 5, [[0, 1, 2], [0, 2, 4], [2, 3, 4]], tone)
        for p, q in zip(outline[1:], outline[2:] + outline[:1]):
            out = np.cross(q - p, front)
            if np.linalg.norm(out) > 1e-6:
                mesh.add(stuff, [p, q, q + front * thick, p + front * thick], [unit(out) * (1 if out @ (p - np.mean(outline, 0)) > 0 else -1)] * 4, [[0, 1, 2], [0, 2, 3]], shade(tone, 0.8))

    for i in range(max(1, round(length / 2.2)) + 1):
        foot = a + (b - a) * i / max(1, round(length / 2.2)) - front * 0.06
        mesh.box(foot - (0.045, 0.05, 0.045), foot + (0.045, height * 0.97, 0.045), WOOD, shade(tint, random.uniform(0.6, 0.75)), 0, None, ("-y",))
    for h in (0.24, height - 0.24):
        mesh.beam(a + up * h - front * 0.012, b + up * (h + random.uniform(-0.02, 0.02)) - front * 0.012, 0.03, 0.075, WOOD, shade(tint, 0.72))
    count = round(length / (board + gap))
    for i in range(count):
        luck = random.random()
        if luck < missing:
            continue
        painted = paint is not None and random.random() < 0.85
        tone = shade(paint if painted else tint, random.uniform(0.76, 1.05))
        foot, stuff = a + way * ((i + 0.5) * length / count) + up * 0.05, STUCCO if painted else WOOD
        if luck < missing + broken * 0.6:
            # Broken off at half its height, with a splinter that still stands
            plank(foot, up, board, height * random.uniform(0.35, 0.62), 0.02, tone, 0.1, stuff)
        elif luck < missing + broken:
            plank(foot + up * height * 0.1, unit(up + way * random.uniform(-0.5, 0.5)), board, height * 0.86, 0.02, tone, 0.03, stuff)
        else:
            plank(foot, unit(up + way * random.uniform(-0.02, 0.02)), board, height - 0.05 + random.uniform(-0.015, 0.015), 0.02, tone, 0.045, stuff)


def rails(a, b, height=1.0, y=0.0, tint=(204, 178, 146), levels=(0.45, 0.9), broken=(), post=2.6, radius=0.055, material=WOOD):
    """Posts with bars across, as at a paddock. broken: numbers of the fields whose upper bar lies on the ground at one end."""
    a, b = np.array((a[0], y, a[1]), dtype=float), np.array((b[0], y, b[1]), dtype=float)
    count = max(1, round(np.linalg.norm(b - a) / post))
    for i in range(count + 1):
        foot = between(a, b, i / count)
        mesh.lathe(foot - (0, 0.05, 0), (random.uniform(-0.03, 0.03), 1, random.uniform(-0.03, 0.03)), [(0, radius * 1.15), (height * 1.04, radius), (height * 1.06, radius * 0.6)], material, shade(tint, random.uniform(0.75, 1.0)), 7)
    for i in range(count):
        p, q = between(a, b, i / count), between(a, b, (i + 1) / count)
        for k, share in enumerate(levels):
            ends = [p + (0, height * share + random.uniform(-0.02, 0.02), 0), q + (0, height * share + random.uniform(-0.02, 0.02), 0)]
            if i in broken and k == len(levels) - 1:
                ends[1] = q + (0, 0.08, 0)
            mesh.rod(ends[0], ends[1], radius * 0.7, material, shade(tint, random.uniform(0.8, 1.05)), 6)


def hanging(points, sag=0.12, radius=0.012, tint=(196, 176, 138), material="cloth", parts=6):
    """Rope or cable that hangs from point to point."""
    line = []
    for p, q in zip(points, points[1:]):
        p, q = np.array(p, dtype=float), np.array(q, dtype=float)
        line += [p + (q - p) * t - (0, sag * 4 * t * (1 - t), 0) for t in np.linspace(0, 1, parts + 1)[:-1]]
    strand(line + [np.array(points[-1], dtype=float)], radius, material, tint)


def chain(a, b, sag=0.2, size=0.045, tint=(112, 100, 88)):
    """Chain of flat links between two points."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    count = max(3, round(np.linalg.norm(b - a) * 1.02 / (size * 1.5)))
    way = [a + (b - a) * t - (0, sag * 4 * t * (1 - t), 0) for t in np.linspace(0, 1, count + 1)]
    for i, (p, q) in enumerate(zip(way, way[1:])):
        along = unit(q - p)
        side = unit(np.cross(along, (0, 1, 0)))
        across = side if i % 2 else np.cross(side, along)
        ring = [p + along * size * (0.8 + 0.95 * math.cos(t)) + across * size * 0.5 * math.sin(t) for t in np.linspace(0, 2 * math.pi, 7)]
        strand(ring, size * 0.13, METAL, tint, 3)


def ragged_wall(a, b, tops, thick, material=STUCCO, tint=(222, 184, 136), core=(190, 146, 100), y=0.0, course=0.13, seed=1, rough=0.09, inside=None):
    """What is left of a wall between two places (x, z) along one axis. tops: (share of the length, height).

    The wall breaks along its courses of bricks, so its edge goes in steps. inside: material of the broken bricks.
    """
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    axis = int(np.abs(b - a).argmax())
    start, length = min(a[axis], b[axis]), abs(b - a)[axis]
    noise = np.random.default_rng(seed)
    along, out = np.zeros(3), np.zeros(3)
    along[0 if axis == 0 else 2], out[2 if axis == 0 else 0] = 1, 1
    origin = np.array((start, y, a[1])) if axis == 0 else np.array((a[0], y, start))
    cuts = [0.0]
    while cuts[-1] < length:
        cuts.append(cuts[-1] + noise.uniform(0.14, 0.42))
    cuts[-1] = length
    middles = (np.array(cuts[1:]) + cuts[:-1]) / 2 / length
    heights = np.interp(middles, [t[0] for t in tops], [t[1] for t in tops]) + noise.uniform(-rough, rough, len(middles))
    heights = np.maximum(np.round(heights / course), 1) * course
    # Neighbours of the same height become one piece.
    pieces = []
    for p, q, h in zip(cuts, cuts[1:], heights):
        if pieces and abs(pieces[-1][2] - h) < 1e-6:
            pieces[-1][1] = q
        else:
            pieces.append([p, q, h])
    half = out * thick / 2

    def side(points, normal, stuff, tone):
        mesh.add(stuff, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], tone)

    before = 0.0
    for i, (p, q, h) in enumerate(pieces):
        left, right = origin + along * p, origin + along * q
        for sign in (1, -1):
            # The plaster ends a little lower than the bricks, in a crooked line.
            low = [h - noise.uniform(0.0, 0.1) if h < tops[0][1] - 0.2 else h for _ in range(2)]
            rows = max(1, round(h / 1.0))
            for k in range(rows):
                y0, y1 = (k / rows, k / rows), ((k + 1) / rows, (k + 1) / rows)
                side([left + half * sign + (0, low[0] * y0[0], 0), right + half * sign + (0, low[1] * y0[1], 0), right + half * sign + (0, low[1] * y1[1], 0), left + half * sign + (0, low[0] * y1[0], 0)], out * sign, material, tint)
            inner = half * sign * 0.93
            side([left + inner + (0, h - 0.14, 0), right + inner + (0, h - 0.14, 0), right + inner + (0, h, 0), left + inner + (0, h, 0)], out * sign, inside or material, shade(core, noise.uniform(0.8, 1.0)))
        tilt = noise.uniform(-0.02, 0.02)
        side([left + half * 0.93 + (0, h, 0), right + half * 0.93 + (0, h, 0), right - half * 0.93 + (0, h + tilt, 0), left - half * 0.93 + (0, h + tilt, 0)], (0, 1, 0), inside or material, shade(core, noise.uniform(0.85, 1.05)))
        # Upright side of the step
        if abs(h - before) > 1e-6:
            side([left + half * 0.96 + (0, before, 0), left - half * 0.96 + (0, before, 0), left - half * 0.96 + (0, h, 0), left + half * 0.96 + (0, h, 0)], along * (-1 if h > before else 1), inside or material, shade(core, noise.uniform(0.75, 0.95)))
        before = h
    end = origin + along * length
    side([end + half, end - half, end - half + (0, before, 0), end + half + (0, before, 0)], along, inside or material, core)


# ---------- Rubble ----------

def chunk(place, size, tint, material=CONCRETE, flat=0.6):
    """Broken piece with six corners and sharp edges."""
    turn = random.uniform(0, 6.28)
    corners = np.array([(math.cos(turn + k * 2.09) * random.uniform(0.7, 1), h * flat * random.uniform(0.7, 1), math.sin(turn + k * 2.09) * random.uniform(0.7, 1)) for h in (0, 1) for k in range(3)])
    corners[3:] *= (0.75, 1, 0.75)
    corners = corners * size + place
    middle = corners.mean(0)
    for side in ([3, 4, 5], [0, 1, 4, 3], [1, 2, 5, 4], [2, 0, 3, 5]):
        points = corners[side]
        normal = unit(np.cross(points[1] - points[0], points[2] - points[0]))
        normal = normal if normal @ (points.mean(0) - middle) > 0 else -normal
        mesh.add(material, points, [normal] * len(side), [[0, 1, 2], [0, 2, 3]][:len(side) - 2], shade(tint, random.uniform(0.82, 1.05)))


def crumbs(face, a, b, y, tints, count, largest=0.075, material=CONCRETE):
    """Pieces that have fallen from a wall and lie at its foot, no further out than one can feel."""
    for _ in range(count):
        size = largest * random.uniform(0.25, 1) ** 1.3
        along = a + (b - a) * np.clip(random.normal(0.5, 0.24), 0.02, 0.98)
        chunk(face.point(along, y - 0.004, random.uniform(0.01, max(0.012, 0.13 - size))), size, tints[int(random.integers(0, len(tints)))], material)


def lying_board(x, z, yaw, y=0.0, length=0.9, width=0.09, tint=(196, 170, 138), split=True):
    """Board flat on the ground, so thin that nobody stumbles over it."""
    t = math.radians(yaw)
    way, side = np.array((math.cos(t), 0, math.sin(t))), np.array((-math.sin(t), 0, math.cos(t)))
    ends = [(-0.5, -0.5), (0.5, -0.5), (0.5 + (0.09 if split else 0), 0.1), (0.5 - (0.06 if split else 0), 0.5), (-0.5, 0.5)]
    place = np.array((x, y + 0.017, z))
    points = np.array([place + way * length * p + side * width * q for p, q in ends])
    mesh.add(WOOD, points, [(0, 1, 0)] * 5, [[0, 1, 2], [0, 2, 3], [0, 3, 4]], tint)
    for p, q in zip(points, np.roll(points, -1, 0)):
        out = np.cross(q - p, (0, 1, 0))
        out = unit(out) * (1 if out @ (p + q - 2 * place) > 0 else -1)
        mesh.add(WOOD, [p, q, q - (0, 0.017, 0), p - (0, 0.017, 0)], [out] * 4, [[0, 1, 2], [0, 2, 3]], shade(tint, 0.6))


class Damage:
    """Finds closed pieces of wall and free ground with the eyes of map_finish.Weather, and puts damage there."""

    def __init__(self, time, seed=5):
        self.time, self.random = time, np.random.default_rng(seed)
        self.used = []

    def closed(self, face, a, y, wide, high):
        """The wall goes on behind the whole picture, and nothing stands in front of it."""
        for p in (a - wide / 2, a, a + wide / 2):
            for h in (y - high / 2 + 0.02, y, y + high / 2 - 0.02):
                if not self.time.is_solid(*face.point(p, h, -0.05)) or self.time.is_solid(*face.point(p, h, 0.12)):
                    return False
        return True

    def free(self, face, a, y, wide):
        """No other damage close by."""
        place = face.point(a, y)
        if any(np.linalg.norm(place - other) < (wide + size) * 0.55 for other, size in self.used):
            return False
        self.used.append((place, wide))
        return True

    def on_wall(self, face, name, a, y, wide, high, tint=(255, 255, 255), alpha=1.0, out=0.0095, sheet="scars", strict=True):
        if self.closed(face, a, y, wide, high) and (not strict or self.free(face, a, y, max(wide, high) * 0.8)):
            face.decal(name, a, y, wide, high, tint, alpha, out, self.random.random() < 0.5, sheet)
            return True
        return False

    def walls(self, faces, name, share, wide, high, height, tint=(255, 255, 255), alpha=(0.8, 1.0), out=0.0095, sheet="scars"):
        """share: pieces for every meter of wall. wide, high, height: from and to."""
        names, count = name if isinstance(name, tuple) else (name,), 0
        for face in faces:
            for _ in range(self.random.poisson(max(0.0, (face.end - face.start) * share))):
                w = self.random.uniform(*wide)
                h = w * high if isinstance(high, float) else self.random.uniform(*high)
                if face.end - face.start < w + 0.2:
                    continue
                a, y = self.random.uniform(face.start + w / 2, face.end - w / 2), face.bottom + self.random.uniform(*height)
                if y + h / 2 < face.top:
                    count += self.on_wall(face, str(self.random.choice(names)), a, y, w, h, tint, self.random.uniform(*alpha), out, sheet)
        return count

    def rubble(self, tints, share, count=(3, 9), largest=0.075, material=CONCRETE, kinds=None, gravel=None, where=None):
        """Heaps of crumbs at the foot of walls, with a layer of dust and grit in front."""
        for face, a, b, ground, box in self.time.feet(1.5, 0.9):
            if self.random.random() > share or (kinds and box[2] not in kinds) or (where and not where(*face.point((a + b) / 2, ground))):
                continue
            tones = tints(box[2]) if callable(tints) else tints
            crumbs(face, a, b, ground, tones, int(self.random.integers(*count)), largest, material)
            middle = (a + b) / 2
            if gravel and b - a > 0.7 and self.time.is_open(face, middle - 0.75, middle + 0.75, ground, 0.95):
                place = face.point((a + b) / 2, 0, 0.45)
                size = self.random.uniform(0.7, 1.15)
                kit.ground("gravel", place[0], place[2], size * 1.3, size * 0.9, math.degrees(math.atan2(face.right[2], face.right[0])), ground, tones[0], 1, "scars")

    def ground(self, name, count, sizes, tint=(255, 255, 255), alpha=1.0, where=None):
        self.time.scatter(name, count, sizes, tint, alpha, "scars", where)


# ---------- Behind the barriers ----------

def car(x, z, yaw, tint, y=0.0, van=False):
    """Parked car without a maker, for places nobody can reach. yaw 0: its front points to +x."""
    t = math.radians(yaw)
    way, side, up = np.array((math.cos(t), 0, math.sin(t))), np.array((-math.sin(t), 0, math.cos(t))), np.array((0.0, 1.0, 0.0))
    base = np.array((x, y, z), dtype=float)

    def hull(rings, material, tone):
        """Body through several outlines (height, back, front, half width)."""
        for (h0, b0, f0, w0), (h1, b1, f1, w1) in zip(rings, rings[1:]):
            low = [base + way * p + side * s + up * h0 for p, s in ((b0, -w0), (f0, -w0), (f0, w0), (b0, w0))]
            high = [base + way * p + side * s + up * h1 for p, s in ((b1, -w1), (f1, -w1), (f1, w1), (b1, w1))]
            for i in range(4):
                k = (i + 1) % 4
                normal = unit(np.cross(low[k] - low[i], high[i] - low[i]))
                normal = normal if normal @ ((low[i] + low[k]) / 2 - base - way * (b0 + f0) / 2 - up * h0) > 0 else -normal
                mesh.add(material, [low[i], low[k], high[k], high[i]], [normal] * 4, [[0, 1, 2], [0, 2, 3]], tone)
        h, back, front, w = rings[-1]
        mesh.add(material, [base + way * p + side * s + up * h for p, s in ((back, -w), (front, -w), (front, w), (back, w))], [up] * 4, [[0, 1, 2], [0, 2, 3]], tone)

    if van:
        hull([(0.28, -2.2, 2.1, 0.82), (0.75, -2.25, 2.2, 0.9), (1.15, -2.24, 2.1, 0.9)], METAL, tint)
        hull([(1.15, -2.22, 2.06, 0.89), (1.75, -2.18, 1.55, 0.84)], "window", (96, 108, 114))
        hull([(1.75, -2.2, 1.6, 0.86), (2.0, -2.1, 1.4, 0.78)], METAL, (238, 234, 222))
        posts = ((-2.2, -2.16), (-1.0, -0.98), (0.3, 0.3), (1.35, 1.0))
        levels = 1.13, 1.77, 0.905, 0.855
    else:
        hull([(0.26, -1.95, 1.95, 0.74), (0.5, -2.02, 2.05, 0.82), (0.78, -2.0, 1.98, 0.82), (0.86, -1.94, 1.85, 0.78)], METAL, tint)
        hull([(0.86, -1.42, 0.92, 0.74), (1.32, -1.05, 0.32, 0.62)], "window", (92, 104, 112))
        hull([(1.31, -1.1, 0.38, 0.65), (1.4, -0.95, 0.2, 0.56)], METAL, tint)
        posts = ((-1.42, -1.05), (-0.2, -0.25), (0.92, 0.32))
        levels = 0.85, 1.33, 0.75, 0.63
    for s in (-1, 1):
        for p, q in posts:
            mesh.beam(base + way * p + side * s * levels[2] + up * levels[0], base + way * q + side * s * levels[3] + up * levels[1], 0.07, 0.03, METAL, tint)
        for p in (-1.25, 1.28):
            mesh.lathe(base + way * p + side * s * 0.62 + up * 0.3, side * s, [(0, 0.3), (0.19, 0.3), (0.2, 0.17), (0.17, 0.16), (0.2, 0.03)], METAL, (52, 52, 52), 10, False)
        front, back = (2.2, -2.25) if van else (2.03, -2.02)
        mesh.lathe(base + way * (front - 0.05) + side * s * 0.62 + up * 0.62, way, [(0, 0.1), (0.05, 0.1), (0.07, 0.04)], METAL, (240, 238, 226), 8)
        mesh.beam(base + way * (back - 0.01) + side * s * 0.66 + up * 0.56, base + way * (back - 0.01) + side * s * 0.66 + up * 0.72, 0.12, 0.04, METAL, (176, 46, 38))
    for p in (1.98, -1.98) if not van else (2.16, -2.2):
        mesh.beam(base + way * p - side * 0.8 + up * 0.42, base + way * p + side * 0.8 + up * 0.42, 0.1, 0.1, METAL, (186, 186, 180))


def cart(x, z, yaw, y=0.0, tint=(214, 178, 138)):
    """Wooden cart with two wheels that rests on its shafts, loaded with sacks."""
    t = math.radians(yaw)
    way, side, up = np.array((math.cos(t), 0, math.sin(t))), np.array((-math.sin(t), 0, math.cos(t))), np.array((0.0, 1.0, 0.0))
    base, tilt = np.array((x, y, z), dtype=float), unit(way + up * -0.16)
    high = np.cross(side, tilt) * (1 if np.cross(side, tilt)[1] > 0 else -1)
    middle = base + up * 0.72
    for i in range(5):
        edge = middle + side * (-0.52 + i * 0.26)
        mesh.beam(edge - tilt * 1.0, edge + tilt * 1.0, 0.24, 0.04, WOOD, shade(tint, random.uniform(0.75, 1.05)))
    for s in (-1, 1):
        mesh.beam(middle + side * s * 0.6 - tilt * 1.05, middle + side * s * 0.45 + tilt * 2.5, 0.07, 0.08, WOOD, shade(tint, 0.8))
        for h in (0.18, 0.4):
            mesh.beam(middle + side * s * 0.66 - tilt * 1.0 + high * h, middle + side * s * 0.66 + tilt * 1.0 + high * h, 0.03, 0.14, WOOD, shade(tint, random.uniform(0.75, 1.0)))
        for p in (-0.95, 0.0, 0.95):
            mesh.beam(middle + side * s * 0.63 + tilt * p, middle + side * s * 0.63 + tilt * p + high * 0.5, 0.06, 0.05, WOOD, shade(tint, 0.7))
        hub = base + side * s * 0.8 + up * 0.56
        ring = [hub + way * 0.53 * math.cos(a) + up * 0.53 * math.sin(a) for a in np.linspace(0, 2 * math.pi, 15)]
        strand(ring, 0.045, WOOD, shade(tint, 0.62))
        for k in range(4):
            a = k * math.pi / 4 + 0.2
            mesh.beam(hub - way * 0.5 * math.cos(a) - up * 0.5 * math.sin(a), hub + way * 0.5 * math.cos(a) + up * 0.5 * math.sin(a), 0.05, 0.035, WOOD, shade(tint, 0.75))
        mesh.lathe(hub - side * s * 0.1, side * s, [(0, 0.09), (0.2, 0.08), (0.24, 0.04)], WOOD, shade(tint, 0.6), 8)
    for p, q in ((-0.6, -0.25), (0.05, 0.25), (-0.2, 0.3), (0.55, -0.2)):
        place = middle + tilt * p + side * q + high * 0.16
        mesh.lathe(place - tilt * 0.3, tilt + side * random.uniform(-0.3, 0.3), [(0, 0.04), (0.04, 0.13), (0.16, 0.17), (0.46, 0.17), (0.56, 0.12), (0.62, 0.05)], "cloth", shade((206, 180, 136), random.uniform(0.8, 1.05)), 8)


def young_tree(x, z, y=0.0, height=6.0, radius=2.2, tint=(150, 180, 100), leaves=150, size=1.0, bark=(128, 102, 78)):
    """Tree for the surroundings with few triangles: a trunk, some limbs and clumps of twigs around their ends."""
    top = np.array((x + random.uniform(-0.3, 0.3), y + height - radius, z + random.uniform(-0.3, 0.3)))
    fork = np.array((x, y, z)) * 0.35 + top * 0.65
    mesh.rod((x, y - 0.2, z), fork, 0.15, STUCCO, bark, 6, False)
    count = 5
    for i in range(count):
        t = 2 * math.pi * i / count + random.uniform(-0.4, 0.4)
        end = top + np.array((math.cos(t) * radius * 0.55, random.uniform(-0.1, 0.5) * radius, math.sin(t) * radius * 0.55))
        mesh.rod(fork, end, 0.06, STUCCO, bark, 4, False)
        leaf_cloud(end, radius * random.uniform(0.5, 0.66), leaves // (count + 1), size, tint, 0.8)
    leaf_cloud(top + (0, radius * 0.45, 0), radius * 0.62, leaves // (count + 1), size, tint, 0.8)


def pole(x, z, height=7.0, y=0.0, arms=(), tint=(150, 126, 102)):
    """Wooden pole for power lines. arms: angles of the bars in degrees. Returns the ends of the bars."""
    mesh.lathe((x, y - 0.1, z), (random.uniform(-0.02, 0.02), 1, random.uniform(-0.02, 0.02)), [(0, 0.13), (height, 0.09), (height + 0.05, 0.02)], WOOD, tint, 7, False)
    ends = []
    for turn in arms:
        way = np.array((math.cos(math.radians(turn)), 0, math.sin(math.radians(turn)))) * 0.75
        middle = np.array((x, y + height - 0.35, z))
        mesh.beam(middle - way, middle + way, 0.08, 0.08, WOOD, shade(tint, 0.85))
        for end in (middle - way * 0.92, middle + way * 0.92):
            mesh.lathe(end + (0, 0.04, 0), (0, 1, 0), [(0, 0.03), (0.05, 0.045), (0.12, 0.03)], METAL, (222, 224, 216), 6)
            ends.append(end + (0, 0.15, 0))
    return ends


def street_lamp(x, z, towards, height=5.2, y=0.0, tint=(128, 134, 130)):
    """Curved lamp post. towards: direction of its arm in degrees."""
    way = np.array((math.cos(math.radians(towards)), 0, math.sin(math.radians(towards))))
    foot = np.array((x, y, z), dtype=float)
    mesh.tube([foot, foot + (0, height * 0.86, 0), foot + (0, height, 0) + way * 0.5, foot + (0, height + 0.05, 0) + way * 1.2], 0.05, METAL, tint, 6, 0.5)
    mesh.lathe(foot, (0, 1, 0), [(0, 0.1), (0.7, 0.09), (0.75, 0.05)], METAL, shade(tint, 0.8), 7, False)
    mesh.lathe(foot + (0, height + 0.12, 0) + way * 1.35, (0, -1, 0), [(0, 0.05), (0.07, 0.2), (0.12, 0.2)], METAL, (214, 214, 206), 8)


def turf(radius, material, albedo, share=1.0):
    """Gives the landscape added last the surface of the map close to it. albedo: average color of that surface, in linear light."""
    piece = mesh.pieces[-1]
    far = np.hypot(piece["positions"][:, 0], piece["positions"][:, 2])[piece["faces"]].max(1)
    near = far < radius
    if not near.any():
        return
    for chosen, name in ((near, material), (~near, piece["material"])):
        used, fresh = np.unique(piece["faces"][chosen], return_inverse=True)
        part = {**piece, "material": name, "faces": fresh.reshape(-1, 3), "positions": piece["positions"][used], "normals": piece["normals"][used], "tint": piece["tint"][used], "alpha": piece["alpha"][used]}
        if name == material:
            part["tint"] = np.clip(part["tint"] / np.array(albedo) * share, 0, 1)
        mesh.pieces.append(part)
    mesh.pieces.remove(piece)


def patch(x0, z0, x1, z1, y, material, tint, step=6.0):
    """Piece of ground behind the border."""
    mesh.sheet((x0, y, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, material, tint, step)


# ---------- Less to draw ----------

def drop_unseen(plan, others=(), room=7.0, high=41.0):
    """Takes away all triangles whose front nobody can ever see: neither players nor somebody who flies over the map.

    others: more places to look from, such as the one of the picture of the map.
    """
    (x, z), eyes = plan.size, list(others)
    eyes += [(a * (x + room), b, c * (z + room)) for a in (-1, 1) for b in (-3.5, high) for c in (-1, 1)]
    eyes, before = np.array(eyes, dtype=float), mesh.triangle_count()
    for piece in mesh.pieces:
        if piece["material"] in ("leaves", "fronds", "cloth"):
            continue
        corners = piece["positions"][piece["faces"]]
        normal = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
        seen = (np.einsum("ij,kj->ik", normal, eyes) - np.einsum("ij,ij->i", normal, corners[:, 0])[:, None] > 0).any(1)
        if not seen.all():
            used, fresh = np.unique(piece["faces"][seen], return_inverse=True)
            piece["faces"] = fresh.reshape(-1, 3)
            for key in ("positions", "normals", "tint", "uv", "alpha"):
                if piece[key] is not None:
                    piece[key] = piece[key][used]
    mesh.pieces[:] = [p for p in mesh.pieces if len(p["faces"])]
    print(f"   {before - mesh.triangle_count()} triangles that nobody can see taken away")


def thin_far_trees(places, tints, random, conifer=0.0, sides=6):
    """Like far_trees of map_finish, with soft crowns that share their corners."""
    for x, y, z, size in places:
        tone = np.array(tints[int(random.integers(0, len(tints)))]) * random.uniform(0.82, 1.1)
        profile = [(0.0, 0.1), (0.14, 0.46), (0.55, 0.36), (1.1, 0.13), (1.5, 0.01)] if random.random() < conifer else [(0.0, 0.09), (0.3, 0.12), (0.4, 0.45), (0.72, 0.58), (1.05, 0.38), (1.2, 0.03)]
        turn = np.linspace(0, 2 * math.pi, sides, endpoint=False) + random.uniform(0, 1)
        bump = random.uniform(0.86, 1.14, (len(profile), sides))
        up, wide = np.array(profile).T[:, :, None] * size
        points = np.stack([x + np.cos(turn) * wide * bump, np.broadcast_to(y - 0.2 + up, bump.shape), z + np.sin(turn) * wide * bump], -1)
        normal = np.stack([np.broadcast_to(np.cos(turn), bump.shape), np.broadcast_to(np.linspace(-0.4, 1.6, len(profile))[:, None], bump.shape), np.broadcast_to(np.sin(turn), bump.shape)], -1)
        index = np.arange(points.shape[0] * sides).reshape(-1, sides)
        mesh.add("far", points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.concatenate([index, index[:, :1]], 1)))
        high = np.clip(up / (size * 1.2), 0, 1) * np.ones(sides)
        mesh.pieces[-1]["tint"] = linear(np.clip(tone, 0, 255)) * (0.5 + 0.55 * high.ravel())[:, None]
