"""What makes the defenders different people: colors of the clothes, bare forearms, hats, headset, goggles, night vision and backpack.

figure_soldier.py uses it. Everything here is made of plain shapes, the cloth takes a piece of the picture of the uniform.
"""
import bpy
import math

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree

import headcloth as hc

# head: helmet, cap, boonie or beanie. Colors are (uniform, trousers, vest, helmet), None keeps the pattern.
# plates: how much of the depth of the front pouches is left. bare: rolled up sleeves.
KITS = {
    "hell": dict(head="helmet", goggles=True, colors=(None, None, (30, 34, 42), None), plates=1.0, bare=False),
    "schwarz": dict(head="helmet", night=True, headset=False, colors=((25, 29, 38), (25, 29, 38), (15, 16, 19), (17, 18, 21)), plates=0.55, bare=False),
    "ostasiatisch": dict(head="cap", headset=True, colors=((60, 77, 102), (36, 44, 60), (22, 25, 31), None), hat=(28, 35, 50), plates=0.3, bare=False),
    "suedasiatisch": dict(head="boonie", pack=True, colors=("light", "light", (40, 48, 62), None), hat="light", plates=0.8, bare=False),
    "mediterran": dict(head="beanie", colors=((40, 58, 96), (24, 26, 31), (20, 22, 27), None), hat=(46, 54, 70), plates=0.75, bare=True),
}
LIGHT = [(0, (12, 16, 22)), (.25, (42, 54, 72)), (.5, (84, 102, 128)), (1, (176, 192, 212))]


def texels(size, uv, triangles, loops, points, *more):
    """For every texel of the picture its place on the figure. more: values per point that are wanted there too."""
    from PIL import Image, ImageDraw
    canvas = Image.new("I", (size, size), 0)
    draw = ImageDraw.Draw(canvas)
    places = uv[loops] * size - 0.5
    for i, corners in enumerate(places.reshape(-1, 6).tolist()):
        draw.polygon(corners, fill=i + 1, outline=i + 1)
    index = np.array(canvas) - 1
    y, x = np.nonzero(index >= 0)
    t = places[index[y, x]]
    v = triangles[index[y, x]]
    d = (t[:, 0, 0] - t[:, 2, 0]) * (t[:, 1, 1] - t[:, 2, 1]) - (t[:, 1, 0] - t[:, 2, 0]) * (t[:, 0, 1] - t[:, 2, 1])
    d = np.where(np.abs(d) < 1e-9, 1e-9, d)
    a = ((x - t[:, 2, 0]) * (t[:, 1, 1] - t[:, 2, 1]) - (t[:, 1, 0] - t[:, 2, 0]) * (y - t[:, 2, 1])) / d
    b = ((t[:, 0, 0] - t[:, 2, 0]) * (y - t[:, 2, 1]) - (x - t[:, 2, 0]) * (t[:, 0, 1] - t[:, 2, 1])) / d
    share = np.clip(np.stack((a, b, 1 - a - b), 1), 0, 1)
    share /= share.sum(1, keepdims=True)
    return (y, x), *(np.einsum("ij,ij...->i...", share, values[v]) for values in (points, *more))


def flat(lum, inside, color, far=6):
    """One color with the folds and seams of the picture, but without its pattern."""
    from scipy.ndimage import gaussian_filter
    around = gaussian_filter(np.where(inside, lum, 0), far) / np.maximum(gaussian_filter(inside.astype(float), far), 1e-3)
    detail = np.clip(lum / np.maximum(around, 0.02), 0.45, 1.7) ** 0.28
    broad = np.clip(around / max(np.median(around[inside]), 0.02), 0.6, 1.4) ** 0.25
    return np.array(color) / 255 * (detail * broad)[..., None]


def color_of(ramp, lum):
    return np.stack([np.interp(lum * 1.25, [k for k, _ in ramp], [c[i] / 255 for _, c in ramp]) for i in range(3)], -1)


def vest_depth(points):
    """How far inside the outline of the vest a place is: plates with cut out armholes and two straps over the shoulders."""
    x, z = np.abs(points[..., 0]), points[..., 2]
    side = np.interp(z, (1.0, 1.27, 1.33, 1.38, 1.43, 1.47), (0.30, 0.262, 0.187, 0.158, 0.146, 0.142))
    inner = np.interp(z, (1.39, 1.43, 1.47), (0.070, 0.078, 0.086))
    a, b, corner = x - inner, 1.395 - z, 0.03
    neck = np.maximum(a, b) + np.maximum(corner - np.abs(a - b), 0) ** 2 / (4 * corner)
    return np.minimum(side - x, neck)


def outlines(points, triangles, value):
    """The lines on the surface where value changes its sign, longest first."""
    crossing = {}
    for corners in triangles[(np.sign(value[triangles]).max(1) > 0) & (np.sign(value[triangles]).min(1) <= 0)].tolist():
        cut = [tuple(sorted((a, b))) for a, b in zip(corners, corners[1:] + corners[:1]) if (value[a] > 0) != (value[b] > 0)]
        if len(cut) == 2:
            crossing.setdefault(cut[0], []).append(cut[1])
            crossing.setdefault(cut[1], []).append(cut[0])
    lines = []
    while crossing:
        start = next((edge for edge, others in crossing.items() if len(others) == 1), next(iter(crossing)))
        line, now = [start], start
        while now in crossing:
            following = [edge for edge in crossing.pop(now) if edge in crossing]
            if not following:
                break
            now = following[0]
            line.append(now)
        a, b = np.array(line).T
        share = (value[a] / (value[a] - value[b]))[:, None]
        lines.append(points[a] * (1 - share) + points[b] * share)
    return sorted(lines, key=lambda line: -np.linalg.norm(np.diff(line, axis=0), axis=1).sum())


def even(line, step, turns, closed=False):
    """The same line with equal steps and without small wiggles."""
    way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    at = np.linspace(0, way[-1], max(int(way[-1] / step), 4), endpoint=not closed)
    line = np.stack([np.interp(at, way, line[:, i]) for i in range(3)], 1)
    for _ in range(turns):
        soft = (np.roll(line, 1, 0) + 2 * line + np.roll(line, -1, 0)) / 4
        if not closed:
            soft[[0, -1]] = line[[0, -1]]
        line = soft
    return line


def dress(kit, new, lum, at, places, arm, head):
    """Gives the uniform its colors. new: picture, at: texels, places: where they are, arm and head: how much they belong to those."""
    x, y, z = places.T
    size = lum.shape
    vest = (arm < 0.8) & (head < 0.5) & (z > 1.0) & (vest_depth(places) > 0)
    legs = (z < 1.0) & (z > 0.225) & (arm < 0.5)
    top = ~vest & ~legs & (z > 1.0) & ((head < 0.5) | (z < 1.555)) | (arm >= 0.5)
    for region, color in zip((top, legs, vest, head >= 0.5), kit["colors"]):
        if color is None:
            continue
        inside = np.zeros(size, bool)
        inside[at[0][region], at[1][region]] = True
        new[inside] = (color_of(LIGHT, lum) if color == "light" else flat(lum, inside, color))[inside]
    # Slivers that no triangle covers would keep the old color and show up as specks.
    from scipy.ndimage import distance_transform_edt
    empty = np.ones(size, bool)
    empty[at] = False
    rows, columns = distance_transform_edt(empty, return_distances=False, return_indices=True)
    new[empty] = new[rows[empty], columns[empty]]


def patch(at, places, uv_size, good):
    """The largest piece of cloth without a seam: its middle and half width as places in the picture, and half its width in metres."""
    from scipy.ndimage import distance_transform_edt
    inside = np.zeros((uv_size, uv_size), bool)
    inside[at[0][good], at[1][good]] = True
    far = distance_transform_edt(inside)
    row, column = np.unravel_index(far.argmax(), far.shape)
    half = far.max() * 0.68
    mine = (np.abs(at[0] - row) < half) & (np.abs(at[1] - column) < half)
    metres = np.linalg.norm(places[mine].max(0) - places[mine].min(0)) / math.sqrt(8)
    return np.array((column, row)) / uv_size, half / uv_size, metres


def bare_forearms(points, arm, joints, man, man_joints):
    """The forearms of a figure with short sleeves in place of the sleeves. Returns the moved points and how bare each one is."""
    result, bare = points.copy(), np.zeros(len(points))
    tree = BVHTree.FromPolygons([tuple(p) for p in man["points"]], [tuple(t) for t in man["triangles"].tolist()])
    for side in ("Left", "Right"):
        a, b, c, d = joints[side + "ForeArm"], joints[side + "Hand"], man_joints[side + "ForeArm"], man_joints[side + "Hand"]
        frame, there = axes(a, b), axes(c, d)
        long, long_there = np.linalg.norm(b - a), np.linalg.norm(d - c)
        rest = (points - a) @ frame.T
        mine = np.nonzero((arm > 0.5) & (points[:, 0] * a[0] > 0) & (rest[:, 0] > 0.04) & (rest[:, 0] < long + 0.03) & (np.hypot(rest[:, 1], rest[:, 2]) < 0.12))[0]
        for i in mine:
            t = rest[i, 0] / long
            way = rest[i, 1:] / max(np.linalg.norm(rest[i, 1:]), 1e-6)
            core = c + there[0] * t * long_there
            out = there[1] * way[0] + there[2] * way[1]
            hit = tree.ray_cast(Vector(core + out * 0.09), Vector(-out), 0.09)[0]
            wide = np.linalg.norm(np.array(hit) - core) if hit else 0.036
            ease = np.clip((rest[i, 0] - 0.053) / 0.012, 0, 1)
            old = np.linalg.norm(rest[i, 1:])
            result[i] = a + frame[0] * rest[i, 0] + (frame[1] * way[0] + frame[2] * way[1]) * (old + (min(wide, 0.052) - old) * ease)
            # The skin begins further down than the arm gets thin, below the last roll of the sleeve.
            bare[i] = np.clip((rest[i, 0] - 0.067) / 0.010, 0, 1)
    # Single points that lie deep in the bare skin belong to it as well.
    close = cKDTree(result).query(result, 12)[1]
    return result, np.maximum(bare, np.where(arm > 0.3, np.median(bare[close], axis=1), 0))


def close_gaps(picture, skin):
    """Pieces of the picture that touch each other leave single texels of the sleeve in the skin."""
    from scipy.ndimage import binary_dilation, distance_transform_edt
    grown = binary_dilation(skin, iterations=4)
    near = distance_transform_edt(~skin, return_distances=False, return_indices=True)
    narrow = grown & ~skin & (sum(np.roll(skin, move, axis) for axis in (0, 1) for move in range(-6, 7) if move) >= 6)
    picture[narrow] = picture[near[0][narrow], near[1][narrow]]
    return skin | narrow


def skin_color(places, points, joints, man, man_joints, tone):
    """Colors for bare skin: those of the arms of the man at the same place, in another tone."""
    tree = BVHTree.FromPolygons([tuple(p) for p in man["points"]], [tuple(t) for t in man["triangles"].tolist()])
    found = np.zeros((len(places), 3))
    size = man["picture"].shape[0]
    for side in ("Left", "Right"):
        a, b, c, d = joints[side + "ForeArm"], joints[side + "Hand"], man_joints[side + "ForeArm"], man_joints[side + "Hand"]
        frame, there = axes(a, b), axes(c, d)
        scale = np.linalg.norm(d - c) / np.linalg.norm(b - a)
        mine = np.nonzero(places[:, 0] * a[0] > 0)[0]
        rest = (places[mine] - a) @ frame.T
        for i, r in zip(mine, rest):
            core = c + there[0] * r[0] * scale
            out = (there[1] * r[1] + there[2] * r[2]) / max(math.hypot(r[1], r[2]), 1e-6)
            hit, _, face, _ = tree.ray_cast(Vector(core + out * 0.09), Vector(-out), 0.09)
            if hit is None:
                continue
            corners = man["points"][man["triangles"][face]]
            e, f, g = corners[1] - corners[0], corners[2] - corners[0], np.array(hit) - corners[0]
            ee, ef, ff, ge, gf = e @ e, e @ f, f @ f, g @ e, g @ f
            under = max(ee * ff - ef * ef, 1e-18)
            s, t = (ff * ge - ef * gf) / under, (ee * gf - ef * ge) / under
            place = np.array((1 - s - t, s, t)) @ man["uv"][man["loops"][face]] * size
            found[i] = man["picture"][min(max(int(place[1]), 0), size - 1), min(max(int(place[0]), 0), size - 1)]
    lum = found @ (0.3, 0.59, 0.11)
    known = lum > 0.05
    middle = np.median(lum[known])
    rel = np.where(known, np.clip(lum / middle, 0.6, 1.3), 1)
    return np.array(tone) / 255 * rel[:, None] ** 0.9


def axes(a, b):
    along = (b - a) / np.linalg.norm(b - a)
    side = np.cross(along, (0, 1, 0))
    side /= np.linalg.norm(side)
    return np.stack((along, side, np.cross(along, side)))


class Gear:
    """Builds the things on the head and on the back. The figure looks to -Y."""

    def __init__(self, cloth, spot, middle, eyes):
        self.cloth, self.spot, self.half, self.metres = cloth, *spot
        self.cy, self.ez = middle, eyes
        self.waist = 0.0
        self.made = []

    def add(self, name, points, faces, material, uv=None, thick=0, scale=1.0):
        points = np.asarray(points, float)
        if material is self.cloth:
            # Folded back and forth, so that it never leaves its piece of the picture
            uv = np.asarray(uv if uv is not None else points[:, [0, 2]]) / self.metres * scale
            uv = self.spot + (np.abs((uv + 1) % 4 - 2) - 1) * self.half
        item = hc.obj(name, points, faces, material, uv, thick)
        for modifier in list(item.modifiers):
            bpy.context.view_layer.objects.active = item
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        self.made.append(item)
        return item

    def trim(self, points, triangles, arm, head, material):
        """A sewn border along the vest, it also hides where the two colors meet."""
        depth = vest_depth(points)
        good = (arm < 0.8) & (head < 0.5) & (points[:, 2] > 1.15)
        for line in outlines(points, triangles[good[triangles].all(1)], depth):
            if np.linalg.norm(np.diff(line, axis=0), axis=1).sum() < 0.12:
                break
            closed = np.linalg.norm(line[0] - line[-1]) < 0.02
            self.tube("trim", even(line, 0.006, 10, closed), 0.0062, material, closed)

    def belt(self, tree, height, material):
        """A belt over the place where the colors of vest and trousers meet."""
        count, half, thick = 96, 0.024, 0.0045
        ways = [np.array((math.sin(a), -math.cos(a), 0)) for a in np.arange(count) * 2 * math.pi / count]
        far = np.zeros(count)
        for i, way in enumerate(ways):
            hits = [tree.ray_cast(Vector(way * 0.235 + (0, self.waist, height + up)), Vector(-way), 0.2) for up in (-half, 0, half)]
            far[i] = max((0.235 - hit[3] for hit in hits if hit[0]), default=0)
        for _ in range(6):
            soft = (np.roll(far, 1) + far + np.roll(far, -1)) / 3
            far = np.maximum(far, soft) * 0.5 + soft * 0.5
        rim = [(0, -half), (thick, -half + 0.002), (thick, half - 0.002), (0, half)]
        v = [way * (far[i] + 0.002 + out) + (0, self.waist, height + up) for i, way in enumerate(ways) for out, up in rim]
        self.add("trim_belt", v, [(4 * i + k, 4 * i + (k + 1) % 4, 4 * ((i + 1) % count) + (k + 1) % 4, 4 * ((i + 1) % count) + k) for i in range(count) for k in range(4)], material)
        self.pillow("trim_buckle", (0, self.waist - far[0] - 0.007, height), (0.027, 0.006, 0.027), material, 0.25, around=24, up=12)

    def tube(self, name, points, radius, material, closed=False):
        points = np.asarray(points, float)
        count, sides, v = len(points), 10, []
        for i in range(count):
            t = points[(i + 1) % count if closed else min(i + 1, count - 1)] - points[i - 1 if closed or i else 0]
            t /= max(np.linalg.norm(t), 1e-9)
            a = np.cross(t, (0.31, 0.2, 0.93) if abs(t[2]) < 0.9 else (1, 0.1, 0))
            a /= np.linalg.norm(a)
            b = np.cross(t, a)
            r = radius if np.isscalar(radius) else radius[i]
            v += [points[i] + (a * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * r for k in range(sides)]
        faces = [(sides * i + k, sides * i + (k + 1) % sides, sides * ((i + 1) % count) + (k + 1) % sides, sides * ((i + 1) % count) + k) for i in range(count if closed else count - 1) for k in range(sides)]
        if not closed:
            faces += [tuple(range(sides)), tuple(range(sides * (count - 1), sides * count))]
        return self.add(name, v, faces, material)

    def pillow(self, name, middle, half, material, soft=0.4, turn=None, scale=1.0, wrinkle=0.0, around=40, up=22):
        """A box with round edges. soft: 1 is an egg, 0.2 nearly a box."""
        def power(value):
            return np.sign(value) * np.abs(value) ** soft
        v, uv = [], []
        for i in range(up + 1):
            p = -math.pi / 2 + math.pi * i / up
            for k in range(around):
                q = 2 * math.pi * k / around
                d = np.array((power(math.cos(p)) * power(math.cos(q)), power(math.cos(p)) * power(math.sin(q)), power(math.sin(p))))
                place = d * half
                if wrinkle:
                    place = place * (1 + wrinkle * (math.sin(place[2] * 70 + 2 * math.sin(place[0] * 23)) * 0.5 + math.sin(place[0] * 41 + place[2] * 17) * 0.5))
                v.append(place if turn is None else np.asarray(turn) @ place)
                uv.append((k / around * 2 * (half[0] + half[1]) * 2, place[2]))
        v = np.array(v) + middle
        faces = [(i * around + k, i * around + (k + 1) % around, (i + 1) * around + (k + 1) % around, (i + 1) * around + k) for i in range(up) for k in range(around)]
        return self.add(name, v, faces, material, uv, scale=scale)

    # ---------- Head ----------

    def skull(self, face, neck, material):
        """A knitted hood over the whole head with an opening for the eyes. face: tree of the face, neck: tree of the neck below."""
        A, oz = hc.A, self.ez + 0.0025
        up, down = 56, 84
        low = self.ez - 0.156
        front = face.ray_cast(Vector((0, -0.6, oz + 0.022)), Vector((0, 1, 0)))[0].y
        self.middle = np.array((0, front + 0.099, oz))
        half = np.array((0.0805, 0.1015, 0.112))
        rows = [(math.pi / 2 * (i + 0.5) / up, oz) for i in range(up)] + [(math.pi / 2, oz - (oz - low) * (i + 1) / down) for i in range(down)]
        way = np.array([[(math.sin(t) * math.sin(a), -math.sin(t) * math.cos(a), math.cos(t)) for a in hc.AZ] for t, _ in rows])
        start = np.array([(0, self.middle[1], z) for _, z in rows])
        raw, r = np.zeros((len(rows), A)), np.zeros((len(rows), A))
        for i, (t, z) in enumerate(rows):
            for j in range(A):
                d, o = way[i, j], start[i]
                if i < up:
                    r[i, j] = 1 / math.sqrt(((d / half) ** 2).sum())
                else:
                    sink = min((oz - z) / 0.15, 0.99)
                    r[i, j] = 1 / math.hypot(d[0] / half[0], d[1] / half[1]) * (1 - 0.32 * sink ** 1.6)
                    if d[1] > -0.2:
                        r[i, j] *= 1 - 0.12 * sink * min(1, d[1] + 0.2)
                hit = face.ray_cast(Vector(o + d * 0.3), Vector(-d), 0.29)[0] if abs(hc.SA[j]) < 1.3 and (i >= up or t > 1.2) else None
                if hit is None and i > up + 30:
                    hit = neck.ray_cast(Vector(o + d * 0.115), Vector(-d), 0.1)[0]
                if hit is not None:
                    raw[i, j] = np.linalg.norm(np.array(hit) - o)
        r = np.where((raw > 0.03) & (np.abs(hc.SA) < 1.0), raw, np.maximum(r, np.where(raw > 0.03, raw, 0)))
        place = start[:, None] + way * r[..., None]
        ahead = place[..., 1] < self.middle[1] - 0.045
        el = np.where(ahead, hc.around(place[..., 0], place[..., 2], oz), 9.0)
        wide = r.copy()
        for _ in range(4):
            wide = np.maximum(wide, hc.blur(wide, 12))
        wide = hc.blur(wide, 8) + 0.0035
        near = np.maximum(raw, 0) + 0.0022
        k = np.clip((el - 1) / 1.2, 0, 1)
        k = k * k * (3 - 2 * k)
        r = np.where(el < 9, np.maximum(near, hc.blur(np.maximum(near, r * 0.9), 6)) * (1 - k) + np.maximum(wide, near) * k, wide)
        r = hc.blur(r, 3)
        # Below the jaw it follows the neck and ends inside of the collar
        sink = np.clip((oz - 0.090 - np.array([z for _, z in rows])) / 0.05, 0, 1)[:, None]
        r = r * (1 - sink) + np.minimum(r, 0.063 - 0.006 * np.cos(hc.AZ)) * sink
        r = np.where((el < 2.6) & (raw > 0.03), np.maximum(r, raw + 0.0016), r)
        self.rows, self.r, self.up = rows, r, up
        v = (start[:, None] + way * r[..., None]).reshape(-1, 3)
        v = np.vstack((v, (0, self.middle[1], oz + r[0].mean())))
        uv = [(j / A * 3.2, i / len(rows)) for i in range(len(rows)) for j in range(A)] + [(0, 0)]
        ring = el.ravel()
        faces = [f for f in hc.quads_(len(rows)) if ring[list(f)].min() >= 1]
        faces += [(j, (j + 1) % A, len(v) - 1) for j in range(A)]
        self.add("headgear", v, faces, material, uv, 0.0022)
        self.made.append(hc.hem(BVHTree.FromPolygons([tuple(p) for p in v], hc.quads_(len(rows))), oz, material, 0.0032))

    def on(self, angle, height, out=0.0):
        """Place on the hood. angle: 0 front, height above the eyes, out: distance from the cloth."""
        z = self.middle[2] + height
        j = (angle % (2 * math.pi)) / (2 * math.pi) * hc.A
        column = self.r[:, int(round(j)) % hc.A]
        if height <= 0:
            row = self.up + height / (self.rows[-1][1] - self.middle[2]) * (len(self.rows) - self.up)
            wide = np.interp(row, np.arange(len(column)), column)
        else:
            t = np.array([t for t, _ in self.rows[:self.up]])
            heights, wides = column[:self.up] * np.cos(t), column[:self.up] * np.sin(t)
            wide = np.interp(-height, -heights, wides)
        return np.array((math.sin(angle) * (wide + out), self.middle[1] - math.cos(angle) * (wide + out), z))

    def crown(self, name, rim, top, out, material, folds=0.0, flatten=0.0, knit=False):
        """The part of a hat around the head. rim: height of its lower edge for an angle, top: how much higher than the head it is."""
        count, high = 128, 26
        angles = np.arange(count) * 2 * math.pi / count
        peak = max(self.r[0].mean(), 0.05)
        v, uv = [], []
        for i in range(high):
            for a in angles:
                s = i / high
                z0 = rim(a)
                height = z0 + (peak - 0.0005 - z0) * math.sin(s * math.pi / 2)
                p = self.on(a, height, out)
                lift = (height - z0) / (peak - z0)
                p[2] += top * lift
                spread = 1 + flatten * math.sin(math.pi * lift) + folds * math.sin(5 * a + 9 * lift) * lift
                p[:2] = self.middle[:2] + (p[:2] - self.middle[:2]) * spread
                v.append(p)
                uv.append((a / (2 * math.pi) * 3.2, height * 9) if knit else (p[0] + p[2] * 0.4, p[1] + p[2] * 0.7))
        v.append((0, self.middle[1], self.middle[2] + peak + top + 0.002))
        uv.append((0, peak * 9) if knit else (v[-1][2] * 0.4, v[-1][1] + v[-1][2] * 0.7))
        faces = [(i * count + k, i * count + (k + 1) % count, (i + 1) * count + (k + 1) % count, (i + 1) * count + k) for i in range(high - 1) for k in range(count)]
        faces += [((high - 1) * count + k, (high - 1) * count + (k + 1) % count, len(v) - 1) for k in range(count)]
        self.add(name, v, faces, material, uv, 0.0025)
        return np.array(v[:count]), angles

    def cap(self, cloth, dark):
        rim = lambda a: 0.012 + 0.024 * (0.5 + 0.5 * math.cos(a))  # noqa: E731
        edge, angles = self.crown("goggle_cap", rim, 0.007, 0.0065, cloth, flatten=0.02)
        # The seams between its six pieces and the button
        for k in range(6):
            a = math.pi / 6 + k * math.pi / 3
            self.tube("goggle_seam", [self.on(a, rim(a) + (self.r[0].mean() - 0.002 - rim(a)) * math.sin(s * math.pi / 2), 0.0078) + (0, 0, 0.007 * s) for s in np.linspace(0.02, 0.97, 14)], 0.0011, cloth)
        self.pillow("goggle_button", self.middle + (0, 0, self.r[0].mean() + 0.0105), (0.006, 0.006, 0.0035), cloth, 1.0, around=12, up=6)
        v, uv = [], []
        steps, deep = np.linspace(-1.02, 1.02, 41), 12
        for a in steps:
            foot = self.on(a, rim(a) + 0.002, 0.004)
            long = 0.076 * max(1 - (abs(a) / 1.03) ** 3.2, 0) ** 0.6
            for s in np.linspace(0, 1, deep):
                p = foot + np.array((foot[0] * 0.12 * s, -long * s, -0.004 * s - 0.10 * long * s))
                p[2] -= (p[0] / 0.07) ** 2 * 0.013 * s
                v.append(p)
                uv.append((p[0], p[1]))
        self.add("goggle_brim", v, [(i * deep + k, i * deep + k + 1, (i + 1) * deep + k + 1, (i + 1) * deep + k) for i in range(len(steps) - 1) for k in range(deep - 1)], cloth, uv, 0.0035)

    def boonie(self, cloth, dark):
        rim = lambda a: 0.026 + 0.006 * math.cos(a) - 0.012 * (0.5 - 0.5 * math.cos(a))  # noqa: E731
        edge, angles = self.crown("goggle_hat", rim, 0.010, 0.008, cloth, folds=0.012, flatten=0.07)
        ring = 14
        v, uv = [], []
        for a in angles:
            foot = self.on(a, rim(a) + 0.002, 0.007)
            away = np.array((math.sin(a), -math.cos(a), 0))
            for s in np.linspace(0, 1, ring):
                lift = -0.006 + 0.010 * abs(math.sin(a)) ** 3 + 0.0045 * math.sin(3 * a + 0.7) + 0.003 * math.sin(7 * a)
                v.append(foot + away * 0.058 * s + (0, 0, lift * s ** 1.4))
                uv.append((v[-1][0], v[-1][1]))
        n = len(angles)
        self.add("goggle_brim", v, [(i * ring + k, i * ring + k + 1, ((i + 1) % n) * ring + k + 1, ((i + 1) % n) * ring + k) for i in range(n) for k in range(ring - 1)], cloth, uv, 0.003)
        self.tube("goggle_seam", [v[i * ring + ring - 1] for i in range(n)], 0.0022, cloth, True)
        # A ribbon with loops around the crown
        low = [self.on(a, rim(a) + 0.008, 0.0118) for a in angles]
        self.add("goggle_ribbon", [p + np.array((0, 0, z)) for p in low for z in (0, 0.016)], [(2 * i, 2 * i + 1, 2 * ((i + 1) % n) + 1, 2 * ((i + 1) % n)) for i in range(n)], dark, None, 0.002)

    def beanie(self, knit):
        rim = lambda a: 0.030 - 0.020 * (0.5 - 0.5 * math.cos(a))  # noqa: E731
        self.crown("headtop", rim, 0.012, 0.0055, knit, folds=0.006, knit=True)
        n, ring = 128, 12
        v, uv = [], []
        for i in range(n):
            a = 2 * math.pi * i / n
            foot = self.on(a, rim(a) + 0.018, 0.0055)
            away = np.array((math.sin(a), -math.cos(a), 0))
            for k in range(ring):
                q = 2 * math.pi * k / ring
                v.append(foot + away * (0.003 + 0.0048 * math.cos(q)) + (0, 0, 0.021 * np.sign(math.sin(q)) * abs(math.sin(q)) ** 0.6))
                uv.append((i / n * 3.2, k / ring * 0.4))
        self.add("headtop", v, [(i * ring + k, i * ring + (k + 1) % ring, ((i + 1) % n) * ring + (k + 1) % ring, ((i + 1) % n) * ring + k) for i in range(n) for k in range(ring)], knit, uv)

    def headset(self, dark, high):
        """Ear protection with a microphone. high: how far the bow is above the head."""
        for s in (-1, 1):
            ear = self.on(s * 1.62, -0.018, 0.010)
            self.pillow("goggle_cup", ear + (s * 0.004, 0, 0), (0.019, 0.031, 0.041), dark, 0.5, around=28, up=16)
            self.pillow("goggle_cup", ear + (s * 0.021, 0, 0), (0.006, 0.022, 0.031), dark, 0.45, around=24, up=12)
        side, top = self.on(1.62, -0.018, 0.024), self.r[0].mean() + high
        bow = []
        for q in np.linspace(0, math.pi, 34):
            c, s = math.cos(q), math.sin(q)
            bow.append((side[0] * np.sign(c) * abs(c) ** 1.05, side[1], side[2] + 0.02 + (top + 0.0 - 0.02 + 0.018) * s ** 0.95))
        bow = np.array(bow)
        v = [p + np.array((0, y, 0)) for p in bow for y in (-0.011, 0.011)]
        self.add("goggle_bow", v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(bow) - 1)], dark, None, 0.005)
        ear, mouth = self.on(1.55, -0.045, 0.022), self.on(0.42, -0.088, 0.018)
        path = [ear * (1 - t) + mouth * t + np.array((0.030, -0.018, -0.008)) * math.sin(math.pi * t) for t in np.linspace(0, 1, 14)]
        self.tube("goggle_boom", path, 0.0024, dark)
        self.pillow("goggle_mic", mouth, (0.009, 0.007, 0.007), dark, 0.8, around=14, up=8)

    def night_vision(self, tree, dark, lens):
        """Two tubes, folded up in front of the helmet."""
        z = self.ez + 0.083
        y = tree.ray_cast(Vector((0, -0.6, z)), Vector((0, 1, 0)))[0].y
        foot = np.array((0, y, z))
        self.pillow("goggle_mount", foot + (0, -0.006, 0), (0.019, 0.010, 0.024), dark, 0.3, around=24, up=12)
        self.pillow("goggle_arm", foot + (0, -0.021, 0.020), (0.011, 0.012, 0.020), dark, 0.3, around=20, up=10)
        way = np.array((0, -0.42, 0.908))
        turn = np.stack(((1, 0, 0), np.cross(way, (1, 0, 0)), way), 1)
        middle = foot + (0, -0.034, 0.040)
        self.pillow("goggle_bridge", middle, (0.033, 0.012, 0.012), dark, 0.35, turn, around=24, up=10)
        profile = [(-0.034, 0.0), (-0.034, 0.0165), (-0.020, 0.0185), (-0.018, 0.0150), (0.012, 0.0150), (0.014, 0.0195), (0.043, 0.0205), (0.043, 0.0165), (0.038, 0.0160)]
        for s in (-1, 1):
            n = 24
            v = [middle + turn @ np.array((s * 0.031 + r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h)) for h, r in profile for k in range(n)]
            self.add("goggle_tube", v, [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(profile) - 1) for k in range(n)], dark)
            v = [middle + turn @ np.array((s * 0.031 + 0.0163 * math.cos(2 * math.pi * k / n), 0.0163 * math.sin(2 * math.pi * k / n), 0.0385)) for k in range(n)]
            self.add("goggle_glass", v, [tuple(range(n))], lens)

    # ---------- Back ----------

    def pack(self, tree, cloth, dark):
        """A small backpack with a radio, its antenna ends below the top of the head."""
        backs = [tree.ray_cast(Vector((x, 0.6, z)), Vector((0, -1, 0)))[0] for x in (-0.08, 0, 0.08) for z in (1.2, 1.3, 1.4)]
        y = float(np.median([hit.y for hit in backs if hit]))
        middle = np.array((0, y + 0.050, 1.285))
        self.pillow("strap_pack", middle, (0.150, 0.072, 0.205), cloth, 0.42, wrinkle=0.018, around=64, up=40)
        self.pillow("strap_lid", middle + (0, 0.004, 0.172), (0.156, 0.082, 0.052), cloth, 0.5, wrinkle=0.02, around=56, up=20)
        self.pillow("strap_pocket", middle + (0, 0.070, -0.070), (0.108, 0.030, 0.088), cloth, 0.38, wrinkle=0.02, around=48, up=24)
        for s in (-1, 1):
            self.pillow("strap_side", middle + (s * 0.150, 0.0, -0.085), (0.026, 0.046, 0.085), cloth, 0.45, wrinkle=0.02, around=32, up=20)
            # Two belts over lid and pocket
            path = [(0.030, 0.050), (0.070, 0.090), (0.086, 0.170), (0.079, 0.075), (0.077, 0.035)]
            line = [(0.000, 0.227), (0.045, 0.222), (0.078, 0.200), (0.088, 0.170), (0.084, 0.135), (0.075, 0.110), (0.0765, 0.060), (0.0765, 0.020)]
            v = [middle + (s * 0.070 + x, a, b) for a, b in line for x in (-0.011, 0.011)]
            self.add("strap_belt", v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(line) - 1)], dark, None, 0.003)
            self.pillow("strap_buckle", middle + (s * 0.070, 0.079, 0.090), (0.015, 0.005, 0.012), dark, 0.3, around=16, up=8)
        self.pillow("strap_radio", middle + (0.118, 0.010, 0.215), (0.030, 0.022, 0.050), dark, 0.25, around=24, up=12)
        foot = middle + (0.128, 0.014, 0.255)
        self.tube("strap_antenna", [foot + np.array((0.012 * t * t, 0.045 * t * t, 0.185 * t)) for t in np.linspace(0, 1, 12)], np.linspace(0.0045, 0.0018, 12), dark)
