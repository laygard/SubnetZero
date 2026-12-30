"""Gloves for all figures and for the hands in front of the eyes: one shape, one set of pictures, the left one is the mirror of the right one.

Usage: python3.13 gloves.py <folder for drafts> [--install [--shape]]
Needs bpy, and the program ktx for --install, except with --shape, which leaves the pictures alone. That puts the gloves into every figure and every pair of arms in mods/base/assets/characters
instead of what is there, so run it after figure_fit.py and figure_pictures.py. The grips belong to this shape: run grips.py afterwards.

The shape is the hand of human.npz (MakeHuman, CC0) with slimmer fingers and cloth around it. Seams, stitches, grain and folds are only
calculated, point by point on the picture: there is no photo and no model of anybody else in it.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402,F401  isort: skip
import bmesh  # noqa: E402
import numpy as np  # noqa: E402
from human import FINGERS, Human, smooth  # noqa: E402

SIZE = 2048
CUFF = 0.022  # Where the glove ends behind the wrist on a bare arm, meters. Below a sleeve it is longer.
CLOTH = 0.0011
# Triangles of one hand in front of the eyes and on a figure.
NEAR, FAR = 5200, 1700
# How thick each finger is, compared with the strong hands of the figure: at the knuckle, second joint, last joint, tip.
SLIM = {1: (1.0, 0.95, 0.94, 0.97), 2: (0.96, 0.92, 0.93, 1.0), 3: (0.96, 0.92, 0.94, 1.02), 4: (0.96, 0.92, 0.95, 1.04), 5: (0.98, 0.95, 0.97, 1.06)}


def unit(vector):
    vector = np.asarray(vector, float)
    return vector / np.maximum(np.linalg.norm(vector, axis=-1, keepdims=True), 1e-12)


def bell(value, width):
    return np.exp(-(np.asarray(value) / width) ** 2)


class Frame:
    """Directions of the right hand and of its fingers in the rest pose."""

    def __init__(self, human):
        self.joint = {(i, j): human.joints[f"r-finger-{i}-{j}"] for i in range(1, 6) for j in range(1, 5)}
        self.wrist = human.joints["r-hand"]
        elbow = human.bones["lower_arm_r"][1]
        self.arm = unit(self.wrist - elbow)
        self.reach = unit(np.mean([self.joint[i, 1] for i in (2, 3, 4, 5)], axis=0) - self.wrist)
        broad = self.joint[2, 1] - self.joint[5, 1]
        self.back = unit(np.cross(broad, self.reach))
        self.back *= 1 if self.back[2] > 0 else -1
        self.broad = unit(np.cross(self.reach, self.back))
        self.broad *= np.sign(self.broad @ broad)
        self.length = {i: np.cumsum([0] + [np.linalg.norm(self.joint[i, j + 1] - self.joint[i, j]) for j in (1, 2, 3)]) for i in range(1, 6)}

    def outer(self, i, j):
        """Along one part of a finger, and the direction to its back."""
        a = unit(self.joint[i, j + 1] - self.joint[i, j])
        # The thumb is turned: its back looks to the front and up.
        out = self.back if i > 1 else self.back * 0.55 + self.broad * 0.8
        return a, unit(out - a * (out @ a))

    def around(self, points, finger):
        """For points on fingers: how far along the finger in meters, the angle around it (0 at the back, 180 at the pad), distance to its axis."""
        along, angle, away = np.zeros(len(points)), np.zeros(len(points)), np.zeros(len(points))
        axis = np.zeros_like(points)
        for i in range(1, 6):
            rows = np.nonzero(finger == i)[0]
            best = np.full(len(rows), np.inf)
            for j in (1, 2, 3):
                a, out = self.outer(i, j)
                start, long = self.joint[i, j], self.length[i][j] - self.length[i][j - 1]
                t = (points[rows] - start) @ a
                held = np.clip(t, -0.03 if j == 1 else 0, long)
                foot = start + held[:, None] * a
                way = points[rows] - foot
                far = np.linalg.norm(way, axis=1)
                near = far < best
                here = rows[near]
                best[near] = far[near]
                along[here] = self.length[i][j - 1] + (t if j == 3 else held)[near]
                angle[here] = np.degrees(np.arctan2(way[near] @ np.cross(a, out), way[near] @ out))
                away[here], axis[here] = far[near], foot[near]
        return along, angle, away, axis


def neighbours(count, faces):
    """Sparse matrix that replaces every value by the mean of the points next to it."""
    from scipy import sparse
    edges = np.concatenate([faces[:, [k, (k + 1) % faces.shape[1]]] for k in range(faces.shape[1])])
    edges = np.concatenate([edges, edges[:, ::-1]])
    matrix = sparse.csr_matrix((np.ones(len(edges)), (edges[:, 0], edges[:, 1])), (count, count))
    matrix.data[:] = 1
    return sparse.diags(1 / np.maximum(np.asarray(matrix.sum(1)).ravel(), 1)) @ matrix


def base_shape(human, frame):
    """The right hand up to the end of the cuff: points, four-sided faces, weights for the bones, where the picture is cut."""
    middle = human.points[human.faces].mean(axis=1)
    mine = (middle[:, 0] > 0.3) & (((middle - frame.wrist) @ frame.arm > -0.075) & (human.share("hand", "lower_arm")[human.faces].mean(axis=1) > 0.5))
    faces, picture = human.faces[mine], human.picture[mine]
    used, faces = np.unique(faces, return_inverse=True)
    faces = faces.reshape(-1, 4)
    points, weights = human.points[used].copy(), human.weights[used].copy()
    # Edges where the picture of the hand is cut into the back and the palm.
    cuts, seen = set(), {}
    for face, corners in zip(faces, picture):
        for k in range(4):
            a, b, u, v = face[k], face[(k + 1) % 4], corners[k], corners[(k + 1) % 4]
            key = (min(a, b), max(a, b))
            here = np.concatenate([u, v] if a < b else [v, u])
            if key in seen and np.abs(seen[key] - here).max() > 1e-4:
                cuts.add(key)
            seen[key] = here
    mean = neighbours(len(points), faces)
    names = human.names
    # Softer changes between the bones: a bent finger gets a round knuckle and not a corner.
    for _ in range(3):
        weights = weights * 0.45 + (mean @ weights) * 0.55
    weights /= weights.sum(1, keepdims=True)
    share = np.stack([sum(weights[:, names.index(f"hand_{name}_{k}_r")] for k in (1, 2, 3)) for name in FINGERS], axis=1)
    finger = np.where(share.max(1) > 0.35, share.argmax(1) + 1, 0)
    # Nails and small creases of the skin do not show through a glove.
    rim = np.zeros(len(points), bool)
    count = {}
    for face in faces:
        for k in range(4):
            key = tuple(sorted((face[k], face[(k + 1) % 4])))
            count[key] = count.get(key, 0) + 1
    for (a, b), n in count.items():
        if n == 1:
            rim[[a, b]] = True
    for amount in (0.5, -0.52) * 6:
        moved = points + amount * ((mean @ points) - points)
        points = np.where(rim[:, None], points, moved)
    along, _, _, axis = frame.around(points, finger)
    for i in range(1, 6):
        rows = np.nonzero(finger == i)[0]
        size = np.interp(along[rows], frame.length[i], SLIM[i])
        size = 1 - (1 - size) * smooth(share[rows, i - 1], 0.35, 0.85)
        points[rows] = axis[rows] + (points[rows] - axis[rows]) * size[:, None]
    return points, faces, weights, cuts


def create(name, points, faces, material=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(np.asarray(points).tolist(), [], np.asarray(faces).tolist())
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    if material:
        mesh.materials.append(material)
    mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), bool))
    return item


def read(item, key, wide=3, of="vertices"):
    items = getattr(item.data, of)
    data = np.empty(len(items) * wide, np.float32)
    items.foreach_get(key, data)
    return data.reshape(-1, wide).astype(float)


def unfold(item, cuts):
    """Back and palm as two flat pieces, with as little stretching as possible."""
    mesh = item.data
    for edge in mesh.edges:
        edge.use_seam = tuple(sorted(edge.vertices)) in cuts
    mesh.uv_layers.new(name="picture")
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    bpy.context.view_layer.objects.active = item
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="MINIMUM_STRETCH", iterations=60, margin=0.004)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=0.008, margin_method="FRACTION", rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")


def noise(points, size, seed=0):
    """Smooth random numbers around zero, about one bump for every size."""
    place = np.asarray(points) / size + 100.5 + seed * 7.31
    cell = np.floor(place).astype(np.int64)
    share = place - cell
    share = share * share * (3 - 2 * share)
    result = np.zeros(len(place))
    for corner in np.ndindex(2, 2, 2):
        at = cell + corner
        random = (at[:, 0] * 73856093 ^ at[:, 1] * 19349663 ^ at[:, 2] * 83492791 ^ seed * 2654435761) & 0xFFFFFFFF
        random = (random * 2246822519 & 0xFFFFFFFF) ^ (random >> 13)
        random = (random * 3266489917 & 0xFFFFFFFF) / 0xFFFFFFFF
        weight = np.prod(np.where(corner, share, 1 - share), axis=1)
        result += random * weight
    return result * 2 - 1


def box(x, y, wide, long, corner):
    """Distance to a rectangle with round corners around zero, negative inside."""
    a, b = np.abs(x) - wide + corner, np.abs(y) - long + corner
    return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - corner


class Pattern:
    """Everything that is sewn onto the hand, for any points of its skin."""

    def __init__(self, frame, points, normals, share):
        self.frame = frame
        count = len(points)
        finger = share.argmax(1) + 1
        on = smooth(share.max(1), 0.42, 0.7)
        along, angle, away, _ = frame.around(points, finger)
        length = np.array([[0] * 4] + [list(frame.length[i]) for i in range(1, 6)])[finger]
        ahead, over, up = (points - frame.wrist) @ frame.reach, (points - frame.wrist) @ frame.broad, normals @ frame.back
        behind = (points - frame.wrist) @ frame.arm
        thumb = finger == 1
        turned = np.abs(angle)
        arc = np.radians(1.0) * np.maximum(away, 0.004)

        # ---- Lines in meters: positive on the side of the leather.
        inner_finger, side_finger = (turned - 112) * arc, (turned - 63) * arc
        tip = along - (length[:, 3] - 0.0135)
        inner_finger = np.where((finger <= 2), np.maximum(inner_finger, tip), inner_finger)
        inner_hand = (-0.18 - up) * 0.018 + 0.0012 * np.sin(ahead * 85)
        inner = inner_finger * on + inner_hand * (1 - on)
        # The strips between the fingers end where the hand begins.
        side = np.where(thumb, -0.05, side_finger) * on - 0.02 * (1 - on)
        self.leather = smooth(inner, -0.0002, 0.0002)
        self.strip = smooth(side, -0.0002, 0.0002) * (1 - self.leather)

        # ---- One soft guard over all four knuckles, with a channel between two of them
        row = np.array([[(frame.joint[i, 1] - frame.wrist) @ frame.broad, (frame.joint[i, 1] - frame.wrist) @ frame.reach] for i in (5, 4, 3, 2)])
        line = np.interp(over, row[:, 0], row[:, 1])
        middle, half = row[:, 0].mean() / 2 + (row[0, 0] + row[3, 0]) / 4, (row[3, 0] - row[0, 0]) / 2 + 0.0075
        shape = box(over - middle, ahead - line + 0.0085, half, 0.0105, 0.0055)
        shape = np.where((up > 0.25) & ~thumb, shape, 0.05)
        gaps = np.min([np.abs(over - (row[k, 0] + row[k + 1, 0]) / 2) for k in range(3)], axis=0)
        guard = smooth(-shape, -0.0002, 0.0026)
        swell = 0.65 + 0.35 * np.max([bell(over - row[k, 0], 0.0075) for k in range(4)], axis=0)
        self.guard = smooth(-shape, -0.0001, 0.0002)

        # ---- Small bars on the first part of each finger
        middle_1 = length[:, 1] * 0.60
        bar = box(np.radians(angle) * away, along - middle_1, 0.0056, 0.0062, 0.0028)
        bar = np.where((on > 0.6) & ~thumb, bar, 0.05)
        bars = smooth(-bar, -0.0002, 0.0012)
        self.bar = smooth(-bar, -0.0001, 0.0002)

        # ---- The strap at the wrist: elastic below, a tab with a hem on the back
        strap = np.abs(behind + 0.001) - 0.0125
        around = np.degrees(np.arctan2((points - frame.wrist) @ frame.broad, (points - frame.wrist) @ frame.back))
        self.strap = smooth(-strap, -0.0001, 0.0003)
        tab = np.maximum(strap + 0.0012, (np.abs(around + 8) - 52) * 0.00042)
        self.tab = smooth(-tab, -0.0001, 0.0003)
        self.cuff = smooth(-behind, 0.0135, 0.0142)

        # ---- What changes the shape itself
        self.shape = CLOTH + 0.0018 * guard * swell * (1 - 0.6 * bell(gaps, 0.0013)) + 0.0006 * bars + 0.0009 * smooth(-strap, -0.001, 0.0012) + 0.0009 * smooth(-tab, -0.0004, 0.0006)
        self.shape += 0.0004 * self.leather * (1 - on) + 0.0009 * smooth(-behind, 0.012, 0.02)

        # ---- What only the picture shows
        height = np.zeros(count)
        back = (1 - self.leather) * (1 - self.strip)
        # Leather lies on top of the cloth, both are turned in at the seam.
        height += 0.00035 * smooth(inner, -0.0003, 0.0003) - 0.0005 * bell(inner, 0.00035) + 0.0002 * bell(np.abs(inner) - 0.0011, 0.0007)
        strips = np.where((on > 0.5) & ~thumb & (inner < -0.0004), side, 1.0)
        height -= 0.00045 * bell(strips, 0.00035) - 0.0002 * bell(np.abs(strips) - 0.001, 0.0006)
        run = np.where(on > 0.5, along, ahead + over * 0.7)
        dash = smooth(np.abs((run / 0.0034) % 1 - 0.5), 0.36, 0.30)
        seams = np.maximum(bell(inner - 0.00145, 0.00026), bell(strips + 0.00135, 0.00026) * (on > 0.5))
        hems = np.maximum(bell(tab + 0.0016, 0.00026), bell(behind + 0.0190, 0.00026))
        dash_2 = smooth(np.abs((around * 0.00042 / 0.0034) % 1 - 0.5), 0.36, 0.30)
        off = (1 - self.guard) * (1 - self.bar)
        self.stitch = np.maximum(seams * dash * off * (1 - self.strap), hems * dash_2)
        height += 0.00022 * self.stitch - 0.00012 * np.maximum(seams * off, hems) * (1 - self.stitch)
        # Folds: across the inner side of every joint, fine ribs of stretch cloth at the back of it
        first = np.where(thumb, 0.004, 0.012)
        for at, deep in ((first, 0.8), (length[:, 1], 1.0), (length[:, 2], 0.9)):
            step = along - at + 0.0008 * noise(points, 0.006, 3)
            fold = sum(size * bell(step - shift, 0.0006) for shift, size in ((-0.0028, 0.6), (0.0, 1.0), (0.0030, 0.7)))
            height -= 0.00042 * deep * fold * smooth(turned, 95, 130) * on
            flex = smooth(-np.abs(step), -0.0072, -0.0058) * smooth(-turned, -60, -50) * on * (1 - self.bar) * ~np.isclose(at, first)
            height += 0.00028 * flex * (np.cos(step / 0.0019 * 2 * math.pi) - 0.4) * (1 - self.leather)
        # Lines of the palm and the soft pads in it
        heart = bell(ahead - 0.066 - 0.18 * over + 9 * over ** 2, 0.0009) + 0.8 * bell(ahead - 0.050 + 0.5 * (over - 0.02), 0.0009) * smooth(over, -0.02, 0.0)
        height -= 0.00035 * heart * self.leather * (1 - on)
        # Loose cloth: long folds on the back of the hand and at the root of the thumb
        slant = np.stack([(ahead + 0.5 * over) / 1.0, (over - 0.5 * ahead) / 3.2, up * 0.004], axis=1)
        folds = noise(slant, 0.0085, 1) + 0.5 * noise(slant, 0.0042, 2)
        self.folds = folds
        cloth = (1 - on) * off * (1 - self.strap) * (0.35 + 0.65 * back)
        height += 0.00012 * folds * cloth
        # Creases: narrow valleys with raised edges, they run from the wrist to the knuckles and around the root of the thumb. More of them near the wrist.
        for size, seed, deep in ((0.0125, 21, 0.00042), (0.0075, 22, 0.00026)):
            way = noise(slant + 0.0016 * noise(points, 0.008, seed + 5)[:, None], size, seed)
            here = smooth(noise(points, 0.018, seed + 9), -0.5, 0.5) * (0.35 + 0.65 * smooth(-ahead, -0.075, -0.02))
            height += deep * (0.55 * bell(np.abs(way) - 0.24, 0.13) - bell(way, 0.075)) * here * cloth
        height += 0.00005 * noise(points, 0.0035, 4) * (1 - self.guard)
        # Two seams on the back: the middle part is sewn in between them.
        for place in (row[0, 0] * 0.42 + 0.06 * (0.09 - ahead), row[3, 0] * 0.52 - 0.06 * (0.09 - ahead)):
            away_ = np.where((up > 0.2) & (on < 0.3), over - place, 1.0)
            height -= 0.0005 * bell(away_, 0.00035) * cloth
            line_ = np.maximum(bell(away_ - 0.0015, 0.00026), bell(away_ + 0.0015, 0.00026)) * cloth * back
            sewn = line_ * smooth(np.abs((ahead / 0.0034) % 1 - 0.5), 0.36, 0.30)
            self.stitch = np.maximum(self.stitch, sewn * 0.75)
            height += 0.00022 * sewn - 0.0001 * line_ * (1 - sewn)
        # Ribs of the elastic below the wrist, channels in the guards
        ribs = np.cos(np.radians(around) * 0.026 / 0.0017 * 2 * math.pi) if count else 0
        height += 0.00018 * ribs * self.strap * (1 - self.tab) + 0.00012 * np.cos(behind / 0.0016 * 2 * math.pi) * self.cuff
        height += 0.00012 * self.tab
        height -= 0.0004 * bell(gaps, 0.0006) * self.guard + 0.0003 * bell(((along - middle_1) / 0.0031 + 0.5) % 1 - 0.5, 0.16) * self.bar
        height -= 0.0004 * (bell(shape, 0.0003) + bell(bar, 0.0003) + bell(tab, 0.0003) + bell(strap, 0.0003))
        self.height, self.on, self.back = height, on, back
        self.turned, self.along, self.length, self.behind = turned, along, length, behind


# ---------- Pictures ----------

def spread(flat, triangles, values, size):
    """Values of the corners for every point of the picture. Also which points are covered."""
    place = flat * size - 0.5
    result, covered = np.zeros((size, size, values.shape[1]), np.float32), np.zeros((size, size), bool)
    for corners in triangles:
        a, b, c = place[corners]
        low = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        high = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1, size)
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9 or (high <= low).any():
            continue
        x, y = np.meshgrid(np.arange(low[0], high[0]), np.arange(low[1], high[1]))
        v = ((x - a[0]) * (c[1] - a[1]) - (y - a[1]) * (c[0] - a[0])) / area
        w = ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / area
        inside = (v >= -1e-4) & (w >= -1e-4) & (v + w <= 1.0001)
        x, y, v, w = x[inside], y[inside], v[inside, None], w[inside, None]
        result[y, x] = values[corners[0]] * (1 - v - w) + values[corners[1]] * v + values[corners[2]] * w
        covered[y, x] = True
    return result, covered


def paint(frame, flat, triangles, points, normals, share, size=SIZE):
    """Color, normal and orm for the whole glove. Row 0 is the bottom of the picture."""
    from scipy import ndimage
    maps, covered = spread(flat, triangles, np.c_[points, normals, share], size)
    # A few points around each piece, so that nothing bleeds in from outside.
    nearest = ndimage.distance_transform_edt(~covered, return_distances=False, return_indices=True)
    maps = maps[nearest[0], nearest[1]]
    rows = np.nonzero(ndimage.binary_dilation(covered, iterations=3).ravel())[0]
    place, normal = maps[..., :3].astype(float), unit(maps[..., 3:6])
    pattern = Pattern(frame, place.reshape(-1, 3)[rows], normal.reshape(-1, 3)[rows], maps[..., 6:].reshape(-1, 5)[rows].astype(float))

    def whole(values, otherwise=0.0):
        picture = np.full(size * size, otherwise)
        picture[rows] = values
        return picture.reshape(size, size)

    down, right = np.meshgrid(np.arange(size), np.arange(size), indexing="ij")
    random = np.random.default_rng(5)
    leather, strip, back = whole(pattern.leather), whole(pattern.strip), whole(pattern.back)
    guard, bar, strap, tab, stitch = (whole(value) for value in (pattern.guard, pattern.bar, pattern.strap, pattern.tab, pattern.stitch))
    rubber = np.maximum(guard, bar)
    height = whole(pattern.height)
    # Grain of the leather: cells with soft edges. Cloth: a fine twill, stretch cloth: ribs across.
    grain = ndimage.gaussian_filter(random.normal(size=(size, size)), 1.6, mode="wrap") * 5.6
    grain += ndimage.gaussian_filter(random.normal(size=(size, size)), 3.4, mode="wrap") * 9
    twill = np.maximum(np.cos((right + down) * 2 * math.pi / 7), np.cos((right - down) * 2 * math.pi / 7 + math.pi * np.floor((right + down) / 7))) * 0.5
    knit = np.cos(down * 2 * math.pi / 5) * (0.6 + 0.4 * np.cos(right * 2 * math.pi / 8))
    cloth = back * (1 - rubber) * (1 - tab)
    height = height + 0.00003 * grain * leather * (1 - strap) + 0.00008 * twill * cloth + 0.00005 * knit * strip * (1 - tab)
    height += 0.00001 * grain * rubber
    # ---- Normal
    stride_x = np.linalg.norm(ndimage.convolve1d(place, [0.5, 0, -0.5], axis=1), axis=2)
    stride_y = np.linalg.norm(ndimage.convolve1d(place, [0.5, 0, -0.5], axis=0), axis=2)
    usual = np.median(stride_x[covered])
    stride_x, stride_y = (ndimage.median_filter(np.clip(step, usual * 0.6, usual * 1.7), 5) for step in (stride_x, stride_y))
    height = ndimage.gaussian_filter(height, 0.6)
    tilt = np.stack([-ndimage.convolve1d(height, [0.5, 0, -0.5], axis=1) / stride_x, -ndimage.convolve1d(height, [0.5, 0, -0.5], axis=0) / stride_y, np.ones((size, size))], axis=2)
    bumps = unit(tilt)
    # ---- Color, linear
    hollow = height - ndimage.gaussian_filter(height, 9)
    dirt = whole(noise(place.reshape(-1, 3)[rows], 0.02, 8) * 0.6 + noise(place.reshape(-1, 3)[rows], 0.007, 9) * 0.4)
    color = np.zeros((size, size, 3))
    parts = ((back * (1 - rubber), (0.033, 0.035, 0.039)), (strip, (0.019, 0.020, 0.022)), (leather, (0.074, 0.068, 0.059)))
    for share_, tone in parts:
        color += share_[..., None] * np.array(tone)
    color *= (1 - rubber)[..., None]
    color += rubber[..., None] * np.array((0.020, 0.021, 0.023))
    for cover, tone in ((strap, (0.022, 0.023, 0.025)), (tab, (0.040, 0.042, 0.046))):
        color = color * (1 - cover)[..., None] + cover[..., None] * np.array(tone)
    color *= (1 + 0.34 * twill * cloth + 0.10 * grain * leather + 0.20 * knit * strip)[..., None]
    # Light where it rubs, dark and dusty where nothing gets to.
    worn = smooth(hollow, 0.00005, 0.00028) * (0.55 + 0.45 * dirt)
    color *= (1 + 0.75 * np.clip(worn, 0, 1) * (1 - stitch) + 0.20 * dirt)[..., None]
    color *= (1 - 0.55 * smooth(-hollow, 0.00004, 0.0003))[..., None]
    color = color * (1 - stitch * 0.85)[..., None] + (stitch * 0.85)[..., None] * np.array((0.17, 0.17, 0.165)) * (1 + 0.2 * dirt)[..., None]
    # ---- Shadow, roughness, metal
    shade = 1 - 0.55 * smooth(-hollow, 0.00003, 0.00035)
    rough = 0.93 * back + 0.95 * strip + (0.70 + 0.05 * grain) * leather
    rough = rough * (1 - rubber) + 0.52 * rubber
    rough = rough * (1 - strap) + 0.9 * strap
    rough = np.clip(rough - 0.10 * worn * leather + 0.06 * dirt, 0.35, 1)
    curved = np.where(color <= 0.0031308, color * 12.92, 1.055 * np.maximum(color, 1e-9) ** (1 / 2.4) - 0.055)
    filled = ndimage.distance_transform_edt(whole(np.ones(len(rows))) < 0.5, return_distances=False, return_indices=True)
    return {name: np.clip(picture[filled[0], filled[1]], 0, 1)[::-1] for name, picture in
            (("albedo", curved), ("normal", bumps * 0.5 + 0.5), ("orm", np.stack([shade, rough, np.zeros_like(rough)], axis=2)))}


# ---------- Shape ----------

def finer(item, levels):
    """Points, normals, faces, corners of the picture and weights after rounding the shape."""
    if levels:
        modifier = item.modifiers.new("round", "SUBSURF")
        modifier.levels = modifier.render_levels = levels
        modifier.uv_smooth = "PRESERVE_BOUNDARIES"
        bpy.context.view_layer.objects.active = item
        bpy.ops.object.modifier_apply(modifier="round")
    return item


def weights_of(item, names):
    table = np.zeros((len(item.data.vertices), len(names)))
    number = {group.index: names.index(group.name) for group in item.vertex_groups}
    for vertex in item.data.vertices:
        for group in vertex.groups:
            table[vertex.index, number[group.group]] = group.weight
    return table / np.maximum(table.sum(1, keepdims=True), 1e-9)


def share_of(weights, names):
    return np.stack([sum(weights[:, names.index(f"hand_{name}_{k}_r")] for k in (1, 2, 3)) for name in FINGERS], axis=1)


def build(human, frame, count, bare):
    """The right glove with about so many triangles, and its smooth original for the pictures. bare: for an arm without a sleeve."""
    points, faces, weights, cuts = base_shape(human, frame)
    item = create("glove", points, faces)
    unfold(item, cuts)
    names = [name for name in human.names if name.startswith(("hand", "lower_arm")) and name.endswith("_r")]
    for name in names:
        group = item.vertex_groups.new(name=name)
        for i, share in enumerate(weights[:, human.names.index(name)]):
            if share > 0.004:
                group.add([i], float(share), "REPLACE")
    fine = item.copy()
    fine.data = item.data.copy()
    bpy.context.scene.collection.objects.link(fine)
    finer(fine, 2)
    finer(item, 1)
    for part in (item, fine):
        place, normal = read(part, "co"), read(part, "normal")
        pattern = Pattern(frame, place, normal, share_of(weights_of(part, names), names))
        part["original"] = 1
        if part is item:
            part.data.vertices.foreach_set("co", (place + normal * pattern.shape[:, None]).astype(np.float32).ravel())
            part.data.update()
    if bare:
        close_cuff(item, frame)
    lighter = item.modifiers.new("lighter", "DECIMATE")
    lighter.ratio = min(1.0, count / sum(len(face.vertices) - 2 for face in item.data.polygons))
    lighter.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = item
    bpy.ops.object.modifier_apply(modifier="lighter")
    return item, fine, names


def close_cuff(item, frame):
    """Cuts the glove off behind the strap and turns the edge in, so that it looks thick."""
    bm = bmesh.new()
    bm.from_mesh(item.data)
    bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], plane_co=frame.wrist - frame.arm * CUFF, plane_no=frame.arm, clear_inner=True)
    rim = [edge for edge in bm.edges if edge.is_boundary and all(abs((np.array(vertex.co) - frame.wrist) @ frame.arm + CUFF) < 1e-4 for vertex in edge.verts)]
    for inwards, ahead in ((0.0016, -0.0006), (0.0020, 0.0060)):
        made = bmesh.ops.extrude_edge_only(bm, edges=rim)["geom"]
        rim = [part for part in made if isinstance(part, bmesh.types.BMEdge) and part.is_boundary]
        for vertex in {vertex for edge in rim for vertex in edge.verts}:
            place = np.array(vertex.co)
            foot = frame.wrist + frame.arm * ((place - frame.wrist) @ frame.arm)
            vertex.co = place + unit(foot - place) * inwards + frame.arm * ahead
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(item.data)
    bm.free()
    item.data.polygons.foreach_set("use_smooth", np.ones(len(item.data.polygons), bool))


def corners_of(item):
    """Triangles as numbers of points and as places on the picture."""
    mesh = item.data
    mesh.calc_loop_triangles()
    loops = np.empty(len(mesh.loop_triangles) * 3, np.int32)
    mesh.loop_triangles.foreach_get("loops", loops)
    vertex = np.empty(len(mesh.loops), np.int32)
    mesh.loops.foreach_get("vertex_index", vertex)
    flat = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers["picture"].data.foreach_get("uv", flat)
    return loops.reshape(-1, 3), vertex, flat.reshape(-1, 2).astype(float)


def pictures_of(frame, fine, names, size=SIZE):
    loops, vertex, flat = corners_of(fine)
    points, normals, share = read(fine, "co"), read(fine, "normal"), share_of(weights_of(fine, names), names)
    return paint(frame, flat, loops, points[vertex], normals[vertex], share[vertex], size)


# ---------- Into the models ----------

def surface(item, names, mirrored):
    """What a model file needs: one entry for every corner that differs. In the directions of the file: +Y up, -Z ahead."""
    loops, vertex, flat = corners_of(item)
    points, normals, weights = read(item, "co"), read(item, "normal"), weights_of(item, names)
    flat = np.c_[flat[:, 0], 1 - flat[:, 1]]
    keys, first, number = np.unique(np.c_[vertex, np.round(flat * 65536)], axis=0, return_index=True, return_inverse=True)
    number = number.ravel()
    vertex, flat, triangles = vertex[first], flat[first], number[loops]
    points, normals, weights = points[vertex], normals[vertex], weights[vertex]
    if mirrored:
        points, normals, triangles = points * (-1, 1, 1), normals * (-1, 1, 1), triangles[:, ::-1]
    a, b, c = (points[triangles[:, k]] for k in range(3))
    u, v, w = (flat[triangles[:, k]] for k in range(3))
    size = (v[:, 0] - u[:, 0]) * (w[:, 1] - u[:, 1]) - (w[:, 0] - u[:, 0]) * (v[:, 1] - u[:, 1])
    size = np.where(np.abs(size) < 1e-12, 1e-12, size)[:, None]
    right = ((b - a) * (w[:, 1] - u[:, 1])[:, None] - (c - a) * (v[:, 1] - u[:, 1])[:, None]) / size
    up = -((c - a) * (v[:, 0] - u[:, 0])[:, None] - (b - a) * (w[:, 0] - u[:, 0])[:, None]) / size
    tangents, others = np.zeros_like(points), np.zeros_like(points)
    for k in range(3):
        np.add.at(tangents, triangles[:, k], unit(right))
        np.add.at(others, triangles[:, k], unit(up))
    tangents = unit(tangents - normals * np.sum(tangents * normals, axis=1, keepdims=True))
    hand = np.where(np.sum(np.cross(normals, tangents) * others, axis=1) < 0, -1.0, 1.0)
    order = np.argsort(-weights, axis=1)[:, :4]
    strong = np.take_along_axis(weights, order, axis=1)
    strong = np.where(strong < 0.01, 0, strong)
    strong /= strong.sum(1, keepdims=True)

    def turned(values):
        return np.stack([values[:, 0], values[:, 2], -values[:, 1]], axis=1)

    return {"points": turned(points), "normals": turned(unit(normals)), "flat": flat, "tangents": np.c_[turned(tangents), hand], "bones": order, "weights": strong,
            "triangles": triangles, "names": [name[:-2] + ("_l" if mirrored else "_r") for name in names]}


def together(first, second):
    count = len(first["points"])
    names = first["names"] + second["names"]
    result = {key: np.concatenate([first[key], second[key]]) for key in ("points", "normals", "flat", "tangents", "weights")}
    result["bones"] = np.concatenate([first["bones"], second["bones"] + len(first["names"])])
    result["triangles"], result["names"] = np.concatenate([first["triangles"], second["triangles"] + count]), names
    return result


def put_in(path, shapes, frame):
    """Replaces the gloves and their straps in one model file. shapes: {(near, bare): (right, left)}."""
    from figure_pictures import read as read_file, write as write_file
    from weapon_split import _values
    scene, blob = read_file(path)
    kinds = [material["name"] for material in scene["materials"]]
    near = path.endswith("_arms.glb")
    parts, data = [], bytearray()

    def bytes_of(number):
        view = scene["bufferViews"][number]
        return blob[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]

    fresh = {"accessors": [], "bufferViews": []}

    def add(values, kind, shape, target, limits=False):
        while len(data) % 4:
            data.append(0)
        fresh["bufferViews"].append({"buffer": 0, "byteOffset": len(data), "byteLength": values.nbytes, "target": target})
        data.extend(values.tobytes())
        entry = {"bufferView": len(fresh["bufferViews"]) - 1, "componentType": kind, "count": len(values), "type": shape}
        if limits:
            entry.update(min=values.min(0).tolist(), max=values.max(0).tolist())
        fresh["accessors"].append(entry)
        return len(fresh["accessors"]) - 1

    moved, views = {}, {}

    def view_of(number):
        if number not in views:
            while len(data) % 4:
                data.append(0)
            views[number] = len(fresh["bufferViews"])
            fresh["bufferViews"].append({**scene["bufferViews"][number], "byteOffset": len(data)})
            data.extend(bytes_of(number))
        return views[number]

    def keep(number):
        if number not in moved:
            moved[number] = len(fresh["accessors"])
            fresh["accessors"].append({**scene["accessors"][number], "bufferView": view_of(scene["accessors"][number]["bufferView"])})
        return moved[number]

    for node in scene["nodes"]:
        if "mesh" not in node or "skin" not in node:
            continue
        mesh = scene["meshes"][node["mesh"]]
        old = [part for part in mesh["primitives"] if kinds[part["material"]] == "glove"]
        if not old:
            continue
        straps = sum(scene["accessors"][part["indices"]]["count"] // 3 for part in mesh["primitives"] if kinds[part["material"]] == "gear")
        assert straps in (0, 170, 340), f"{path}: gear has {straps} triangles, more than straps"
        place = np.concatenate([_values(scene, blob, part["attributes"]["POSITION"]).astype(float) for part in old])
        place = np.stack([np.abs(place[:, 0]), -place[:, 2], place[:, 1]], axis=1)
        bare = bool(((place - frame.wrist) @ frame.arm).min() > -0.04)
        right, left = shapes[near, bare]
        shape = right if node.get("name") == "right" else left if node.get("name") == "left" else together(right, left)
        bones = [scene["nodes"][i].get("name") for i in scene["skins"][node["skin"]]["joints"]]
        number = np.array([bones.index(name) for name in shape["names"]])[shape["bones"]]
        number[shape["weights"] == 0] = 0
        part = {"material": old[0]["material"], "indices": add(shape["triangles"].astype(np.uint16).reshape(-1), 5123, "SCALAR", 34963), "attributes": {
            "POSITION": add(shape["points"].astype(np.float32), 5126, "VEC3", 34962, True), "NORMAL": add(shape["normals"].astype(np.float32), 5126, "VEC3", 34962),
            "TEXCOORD_0": add(shape["flat"].astype(np.float32), 5126, "VEC2", 34962), "TANGENT": add(shape["tangents"].astype(np.float32), 5126, "VEC4", 34962),
            "JOINTS_0": add(number.astype(np.uint8), 5121, "VEC4", 34962), "WEIGHTS_0": add(shape["weights"].astype(np.float32), 5126, "VEC4", 34962)}}
        mesh["primitives"] = [part if other is old[0] else other for other in mesh["primitives"] if other is old[0] or kinds[other["material"]] not in ("glove", "gear")]
        parts.append(part)
    # What nothing uses any more goes, everything else keeps its order.
    for mesh in scene["meshes"]:
        for part in mesh["primitives"]:
            if part not in parts:
                part["indices"] = keep(part["indices"])
                part["attributes"] = {key: keep(value) for key, value in part["attributes"].items()}
                for shifted in part.get("targets", []):
                    shifted.update({key: keep(value) for key, value in shifted.items()})
    for skin in scene["skins"]:
        skin["inverseBindMatrices"] = keep(skin["inverseBindMatrices"])
    for animation in scene.get("animations", []):
        for sampler in animation["samplers"]:
            sampler["input"], sampler["output"] = keep(sampler["input"]), keep(sampler["output"])
    used = sorted({part["material"] for mesh in scene["meshes"] for part in mesh["primitives"]})
    for mesh in scene["meshes"]:
        for part in mesh["primitives"]:
            part["material"] = used.index(part["material"])
    scene["materials"] = [scene["materials"][i] for i in used]
    slots = []
    for material in scene["materials"]:
        for owner in (material, material.get("pbrMetallicRoughness", {})):
            slots += [value for key, value in owner.items() if key.endswith("Texture")]
    textures = sorted({slot["index"] for slot in slots})
    for slot in slots:
        slot["index"] = textures.index(slot["index"])
    if textures:
        scene["textures"] = [scene["textures"][i] for i in textures]
        images = sorted({texture["source"] for texture in scene["textures"]})
        for texture in scene["textures"]:
            texture["source"] = images.index(texture["source"])
        scene["images"] = [scene["images"][i] for i in images]
        for image in scene["images"]:
            image["bufferView"] = view_of(image["bufferView"])
            image["name"] = image["name"].replace("/gloves_own_", "/gloves_")
    scene.update(fresh)
    scene["buffers"] = [{"byteLength": len(data) + (-len(data) % 4)}]
    write_file(path, scene, bytes(data))
    return len(parts)


def main():
    import glob
    from PIL import Image
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    human = Human()
    frame = Frame(human)
    shapes = {}
    for near in (True, False):
        for bare in (True, False):
            item, fine, names = build(human, frame, NEAR if near else FAR, bare)
            shapes[near, bare] = tuple(surface(item, names, mirrored) for mirrored in (False, True))
            print("near" if near else "far", "bare" if bare else "sleeve", len(shapes[near, bare][0]["triangles"]), "triangles,", len(shapes[near, bare][0]["points"]), "points")
    pictures = pictures_of(frame, fine, names)
    for name, picture in pictures.items():
        Image.fromarray((picture * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, f"gloves_{name}.png"))
    np.savez(os.path.join(folder, "glove.npz"), **{key: value for key, value in shapes[True, False][0].items()})
    if "--install" not in sys.argv:
        return
    import tempfile
    from photo_textures import encode
    target = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "assets", "characters")
    for path in sorted(path for path in glob.glob(os.path.join(target, "*.glb")) if not os.path.basename(path).startswith("zombie")):
        print(os.path.basename(path), put_in(path, shapes, frame), "gloves")
    if "--shape" in sys.argv:
        return
    with tempfile.TemporaryDirectory() as drafts:
        for name, picture in pictures.items():
            encode(picture, os.path.join(target, f"gloves_{name}.ktx2"), name == "albedo", drafts)


if __name__ == "__main__":
    main()
