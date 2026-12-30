"""The mobile fence of a building site: frame of pipes, welded wire, concrete feet, clamps, and tarpaulins that hang in real folds.

Usage: python site_fence.py <folder with the pictures of Poly Haven> <mods/base/assets> [folder for a look at it]

Sizes are those of real fences: 3.5 m x 2 m, uprights of 38 mm, a wire every 10 cm. The tarpaulins are cloth that was
simulated: they hang from ties through their eyelets, the wind pushes them against the wire. scenery.fence() puts the parts on
a map. Every part has its origin on the ground in the middle, with the front towards +z in the game.
The pictures are made from granular_concrete, rusty_metal_sheet and rough_linen of Poly Haven (CC0).
"""
import math
import os
import sys
import tempfile

import bpy
import bmesh  # only there after bpy
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

LENGTH, HEIGHT = 3.5, 2.0
HALF = LENGTH / 2 - 0.03
LOW, HIGH = 0.16, HEIGHT - 0.015
CLOTH_LOW, CLOTH_HIGH = 0.2, HEIGHT - 0.045
WIDE, TALL = 2 * HALF - 0.08, CLOTH_HIGH - CLOTH_LOW
COLUMNS, ROWS = 77, 41
EYES = (8, 5)  # eyelets along the length and the height
PICTURE = (2048, 1080)
# Name: (material, corner whose ties are gone or None, seed, picture mirrored)
TARPS = {
    "tarp_green": ("fence_tarp_green", None, 3, False),
    "tarp_green_torn": ("fence_tarp_green", "right", 8, True),
    "tarp_grey": ("fence_tarp_grey", None, 14, True),
    "tarp_grey_torn": ("fence_tarp_grey", "left", 21, False),
    "tarp_white": ("fence_tarp_white", None, 33, False),
}
# Grey is the white picture, darker. All share the picture of the folds, that saves memory.
GREEN, WHITE, GREY = (46, 72, 54), (172, 170, 160), (0.37, 0.42, 0.43)


# ---------- Shapes, in the axes of the game ----------

class Shape:
    def __init__(self):
        self.points, self.faces, self.uvs, self.kinds, self.smooth = [], [], [], [], []

    def add(self, points, faces, uvs, kind, smooth=True):
        start = len(self.points)
        self.points += [tuple(p) for p in points]
        for face in faces:
            self.faces.append([start + i for i in face])
            self.uvs.append([tuple(uvs[i]) for i in face])
            self.kinds.append(kind)
            self.smooth.append(smooth)

    def pipe(self, path, radius, sides, kind="steel", caps=False):
        """Round bar along a line. The picture runs along it once per metre."""
        path = np.asarray(path, float)
        way = np.gradient(path, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        across = np.cross(way, (0, 0, 1) if abs(way[0][2]) < 0.9 else (0, 1, 0))
        across /= np.linalg.norm(across, axis=1, keepdims=True)
        up = np.cross(way, across)
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]) + path[0].sum() * 0.37
        points, uvs = [], []
        for p, a, b, s in zip(path, across, up, run):
            for i in range(sides + 1):
                t = 2 * math.pi * i / sides
                points.append(p + (a * math.cos(t) + b * math.sin(t)) * radius)
                uvs.append((i / sides * 0.12 + path[0][0] * 0.31, p[1] / 2.05 if kind == "steel" else s))
        ring = sides + 1
        faces = [[k * ring + i, k * ring + i + 1, (k + 1) * ring + i + 1, (k + 1) * ring + i] for k in range(len(path) - 1) for i in range(sides)]
        if caps:
            faces += [list(range(sides))[::-1], [(len(path) - 1) * ring + i for i in range(sides)]]
        self.add(points, faces, uvs, kind)

    def block(self, low, high, kind, inset=0.0, scale=1.0):
        """Box, smaller at the top by the inset."""
        (x0, y0, z0), (x1, y1, z1), i = low, high, inset
        c = [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), (x0 + i, y1, z0 + i), (x1 - i, y1, z0 + i), (x1 - i, y1, z1 - i), (x0 + i, y1, z1 - i)]
        for face, (a, b) in (((4, 7, 6, 5), (0, 2)), ((3, 2, 6, 7), (0, 1)), ((1, 0, 4, 5), (0, 1)), ((2, 1, 5, 6), (2, 1)), ((0, 3, 7, 4), (2, 1)), ((0, 1, 2, 3), (0, 2))):
            self.add([c[k] for k in face], [[0, 1, 2, 3]], [(c[k][a] * scale, c[k][b] * scale) for k in face], kind, False)

    def make(self, name, materials):
        mesh = bpy.data.meshes.new(name)
        # Blender: z up, the front of the game's +z is -y.
        mesh.from_pydata([(x, -z, y) for x, y, z in self.points], [], self.faces)
        order = sorted(set(self.kinds))
        for kind in order:
            mesh.materials.append(materials[kind])
        layer = mesh.uv_layers.new(name="UVMap")
        for polygon, uvs, kind, smooth in zip(mesh.polygons, self.uvs, self.kinds, self.smooth):
            polygon.material_index, polygon.use_smooth = order.index(kind), smooth
            for loop, uv in zip(polygon.loop_indices, uvs):
                layer.data[loop].uv = uv
        mesh.validate()
        whole = bmesh.new()
        whole.from_mesh(mesh)
        bmesh.ops.triangulate(whole, faces=whole.faces)
        whole.to_mesh(mesh)
        whole.free()
        thing = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(thing)
        return thing


def panel(cut=False):
    """One field of the fence. cut: someone went through it with bolt cutters."""
    rng, shape = np.random.default_rng(5), Shape()
    for x in (-HALF, HALF):
        shape.pipe([(x, 0.03, 0), (x, 1.0, 0), (x, HEIGHT, 0)], 0.019, 12, caps=True)
    for y in (LOW, HIGH):
        shape.pipe([(-HALF, y, 0), (0, y, 0), (HALF, y, 0)], 0.0135, 10)
        for x in (-HALF, HALF):
            # Seams where the pipes are welded
            s = 0.019 if x < 0 else -0.019
            shape.pipe([(x + s * 0.9, y, 0), (x + s * 1.35, y, 0)], 0.0175, 8)
    uprights, across = np.linspace(-HALF, HALF, 35)[1:-1], np.linspace(LOW, HIGH, 9)[1:-1]
    gone = (-0.35, 0.36, 1.24)
    for x in uprights:
        if cut and abs(x - gone[0]) < gone[1]:
            shape.pipe([(x, gone[2] - rng.uniform(0, 0.12), rng.uniform(-0.02, 0.05)), (x, gone[2] + 0.1, 0.0), (x, HIGH, 0)], 0.0023, 4)
            # The lower rest is bent away to the back.
            high, side = rng.uniform(0.3, 0.62), rng.uniform(-0.1, 0.1)
            shape.pipe([(x, LOW, 0), (x + side * 0.2, LOW + high * 0.4, -0.05), (x + side * 0.6, LOW + high * 0.75, -0.18), (x + side, LOW + high * 0.86, -0.36 * high - 0.12)], 0.0023, 4)
        else:
            shape.pipe([(x, LOW, 0), (x, HIGH, 0)], 0.0023, 4)
    for y in across:
        z = 0.004
        if cut and y < gone[2]:
            for a, b, s in ((-HALF, gone[0] - gone[1], 1), (HALF, gone[0] + gone[1], -1)):
                shape.pipe([(a, y, z), (b, y, z), (b + s * 0.07, y + rng.uniform(-0.05, 0.02), z - rng.uniform(0.02, 0.09))], 0.0028, 4)
        else:
            shape.pipe([(-HALF, y, z), (HALF, y, z)], 0.0028, 4)
    return shape


def clamp():
    """Two half shells and a bolt that hold two uprights together. The middle is between both fields."""
    shape = Shape()
    for y in (0.62, 1.66):
        for s in (-1, 1):
            shape.block((-0.062, y - 0.017, s * 0.0215 - 0.003), (0.062, y + 0.017, s * 0.0215 + 0.003), "steel", 0, 3)
            for x in (-0.052, 0.052):
                shape.block((x - 0.009, y - 0.017, min(s * 0.0215, 0)), (x + 0.009, y + 0.017, max(s * 0.0215, 0)), "steel", 0, 3)
        shape.pipe([(0, y, -0.045), (0, y, 0.034)], 0.005, 6, "rust", True)
        shape.pipe([(0, y, 0.0245), (0, y, 0.034)], 0.0105, 6, "rust", True)
    return shape


def foot():
    """Concrete foot with the holes for the uprights and two hollows for the hands."""
    shape = Shape()
    w, h, d = 0.115, 0.13, 0.36
    outline = [(-w, 0.0), (-w, h - 0.035), (-w + 0.03, h), (w - 0.03, h), (w, h - 0.035), (w, 0.0)]
    profile = [(-d, 0.02), (-d + 0.035, 0.0), (d - 0.035, 0.0), (d, 0.02)]
    rows = [[(x * (1 - inset * 0.8), y * (1 - inset * 0.9) if y > 0.05 else y, z) for x, y in outline] for z, inset in profile]
    for a, b in zip(rows, rows[1:]):
        for i in range(5):
            corners = [a[i], a[i + 1], b[i + 1], b[i]]
            flat = i == 2
            shape.add(corners[::-1], [[0, 1, 2, 3]], [((p[0] if flat or i in (1, 3) else p[1]) * 1.6 + 0.3, p[2] * 1.6 + 0.5) for p in corners[::-1]], "foot", False)
    for row, face in ((rows[0], [5, 4, 3, 2, 1, 0]), (rows[-1], [0, 1, 2, 3, 4, 5])):
        shape.add(row, [face[::-1]], [(p[0] * 1.6, p[1] * 1.6) for p in row], "foot", False)
    for z in (-0.2, -0.07, 0.0, 0.07, 0.2):
        for x in (-0.045, 0.045):
            if z == 0.0:
                # The two that are in use stand a bit out of the hole
                continue
            ring = [(x + 0.023 * math.cos(t), h + 0.0012, z + 0.023 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 11)[:-1]]
            shape.add(ring, [list(range(10))[::-1]], [(0.5, 0.5)] * 10, "dark", False)
    for s in (-1, 1):
        at = s * (d - 0.003)
        ring = [(-0.055, 0.045, at), (0.055, 0.045, at), (0.055, 0.075, at), (-0.055, 0.075, at)]
        shape.add([(x, y, z + s * 0.0) for x, y, z in ring], [[0, 1, 2, 3] if s > 0 else [3, 2, 1, 0]], [(0.5, 0.5)] * 4, "dark", False)
    return shape


# ---------- Cloth ----------

def hang(torn, seed):
    """Lets a tarpaulin hang from its eyelets until it is calm. Returns the grid of points and which eyelets still hold."""
    rng = np.random.default_rng(seed)
    u, v = np.meshgrid(np.linspace(0, 1, COLUMNS), np.linspace(0, 1, ROWS), indexing="ij")
    rest = np.stack([(u - 0.5) * WIDE * 1.0, CLOTH_HIGH - v * TALL, np.zeros_like(u)], -1)
    step = np.array((WIDE / (COLUMNS - 1), TALL / (ROWS - 1)))
    points = rest.copy()
    points[..., 2] = 0.03 + ndimage.gaussian_filter(rng.normal(0, 1, u.shape), 3) * 0.05
    eyes = {}
    for i in np.linspace(0, COLUMNS - 1, EYES[0]).round().astype(int):
        for j in (0, ROWS - 1):
            eyes[(i, j)] = 0
    for j in np.linspace(0, ROWS - 1, EYES[1]).round().astype(int):
        for i in (0, COLUMNS - 1):
            eyes[(i, j)] = 0
    held = {}
    for i, j in eyes:
        x, y = u[i, j], v[i, j]
        away = 1 - x if torn == "right" else x
        lost = torn and (away < 0.36 and y < 0.4 or away < 0.02 and y < 0.8)
        if lost or (0 < i < COLUMNS - 1 and j == ROWS - 1 and rng.random() < 0.25) or (0.1 < x < 0.9 and j == 0 and rng.random() < 0.1):
            continue
        # A tie pulls it to the frame, one tighter than the other. Between them there is cloth to spare.
        held[(i, j)] = rest[i, j] * (0.988, 1, 1) + (rng.uniform(-0.006, 0.006), rng.uniform(-0.012, 0.004) if j == 0 else rng.uniform(0, 0.02) if j == ROWS - 1 else 0, 0.022)
    index = tuple(np.array(list(held)).T)
    ties = np.array(list(held.values()))
    # Cloth: threads hardly stretch, but give way to a pull across.
    pairs = []
    for di, dj, stiff in ((1, 0, 1.0), (0, 1, 1.0), (1, 1, 0.45), (1, -1, 0.45), (2, 0, 0.12), (0, 2, 0.12), (4, 0, 0.03), (0, 4, 0.03)):
        i, j = np.meshgrid(np.arange(COLUMNS - di), np.arange(max(0, -dj), ROWS - max(0, dj)), indexing="ij")
        length = math.hypot(di * step[0], dj * step[1]) * (1.006 if dj == 0 else 1.0)
        for even in (0, 1):
            lines = ((i // max(di, 1)) % 2 if di else (j // dj) % 2) == even
            pairs.append((i[lines], j[lines], i[lines] + di, j[lines] + dj, length, stiff))
    before, dt = points.copy(), 1 / 60
    steps = 900
    for number in range(steps):
        calm = number / steps
        gust = 1.6 * max(0.0, 1 - calm * 1.5) * math.sin(number * 0.11 + seed)
        force = np.zeros_like(points)
        force[..., 1] = -9.8
        # The wind stands against the front and leaves pockets.
        force[..., 2] = -2.2 + gust + 1.8 * np.sin(u * 5 + seed) * np.cos(v * 3 + seed * 0.7)
        moved = points + (points - before) * 0.965 + force * dt * dt
        before, points = points, moved
        for _ in range(14):
            for i, j, k, m, length, stiff in pairs:
                way = points[k, m] - points[i, j]
                far = np.linalg.norm(way, axis=-1, keepdims=True)
                push = way * (1 - length / np.maximum(far, 1e-6)) * 0.5 * stiff
                points[i, j] += push
                points[k, m] -= push
            points[index] = ties
            # The wire is behind it, and nothing gets into the ground.
            inside = (np.abs(points[..., 0]) < HALF + 0.03) & (points[..., 1] < HEIGHT + 0.02)
            touch = inside & (points[..., 2] < 0.012)
            points[..., 2] = np.where(touch, 0.012, points[..., 2])
            before = np.where(touch[..., None], before * 0.4 + points * 0.6, before)
            points[..., 1] = np.maximum(points[..., 1], 0.02)
    return points, held


def tarp(name):
    kind, torn, seed, mirrored = TARPS[name]
    points, held = hang(torn, seed)
    shape = Shape()
    numbers = np.arange(COLUMNS * ROWS).reshape(COLUMNS, ROWS)
    faces = np.stack([numbers[:-1, :-1], numbers[:-1, 1:], numbers[1:, 1:], numbers[1:, :-1]], -1).reshape(-1, 4)
    u, v = np.meshgrid(np.linspace(0, 1, COLUMNS), np.linspace(1, 0, ROWS), indexing="ij")
    shape.add(points.reshape(-1, 3), faces.tolist(), np.stack([1 - u if mirrored else u, v], -1).reshape(-1, 2), kind)
    for i, j in held:
        # Cable tie from the eyelet around the pipe or wire
        x, y, z = points[i, j]
        inward = np.array((0, -0.02 if j == 0 else 0.02, 0)) if j in (0, ROWS - 1) else np.array((0.02 if i == 0 else -0.02, 0, 0))
        eye = np.array((x, y, z)) + inward
        behind = np.array((np.clip(x * 1.02, -HALF, HALF), HIGH, 0)) if j == 0 else np.array((x, LOW, 0)) if j == ROWS - 1 else np.array((math.copysign(HALF, x), y, 0))
        out = behind - eye
        out[2] = 0
        far = max(np.linalg.norm(out), 0.02)
        out /= far
        radius = 0.021 if j not in (0, ROWS - 1) else 0.0155
        end = eye + out * (far + radius)
        shape.pipe([eye - (0, 0, 0.006), eye + (0, 0, 0.006), eye * 0.4 + end * 0.6 + (0, 0, 0.006), (*end[:2], 0), (*(eye * 0.4 + end * 0.6)[:2], -radius), eye - (0, 0, 0.01)], 0.0022, 4, "tie")
    return shape


# ---------- Pictures ----------

def noise(size, scale, seed, wrap="wrap"):
    result = ndimage.gaussian_filter(np.random.default_rng(seed).normal(0, 1, size), scale, mode=wrap)
    return result / result.std()


def photo(folder, name, size, part=1.0):
    image = Image.open(os.path.join(folder, f"polyhaven-{name}-diffuse.jpg")).convert("RGB")
    image = image.crop((0, 0, round(image.width * part), round(image.height * part))).resize(size, Image.LANCZOS)
    return np.asarray(image, float) / 255


def slopes(height, strength):
    """Normal map of a height picture. Rows run down."""
    dy, dx = np.gradient(height)
    normal = np.stack([-dx * strength, dy * strength, np.ones_like(height)], -1)
    return normal / np.linalg.norm(normal, axis=-1, keepdims=True) * 0.5 + 0.5


def steel_pictures(folder):
    """v runs from the ground to the top of the fence."""
    size = (1024, 256)
    up = np.linspace(1, 0, size[0])[:, None]
    flakes = np.random.default_rng(1).uniform(0, 1, (1200, 3))
    y, x = np.mgrid[0:size[0], 0:size[1]]
    from scipy.spatial import cKDTree
    _, nearest = cKDTree(flakes[:, :2] * size).query(np.stack([y, x], -1).reshape(-1, 2))
    spangle = ndimage.gaussian_filter(flakes[nearest, 2].reshape(size), 0.7)
    base = 0.47 + 0.09 * (spangle - 0.5) + 0.03 * noise(size, 18, 2)
    colour = base[..., None] * np.array((0.985, 1.0, 1.01))
    white = np.clip(noise(size, 9, 3) - 0.7, 0, 1)[..., None] * 0.35
    colour = colour * (1 - white) + np.array((0.66, 0.67, 0.66)) * white
    rust = photo(folder, "rusty_metal_sheet", size[::-1])
    # Rust starts at the ground and at the welds
    share = np.clip(noise(size, 6, 4) * 0.5 + noise(size, 2, 5) * 0.25 - 1.25 + 1.5 * np.exp(-up * 9) + 0.7 * np.exp(-((up - 0.97) / 0.02) ** 2) + 0.8 * np.exp(-((up - 0.08) / 0.02) ** 2), 0, 1)[..., None]
    colour = colour * (1 - share) + rust * 0.8 * share
    mud = np.clip(np.exp(-up * 7) * (0.8 + 0.25 * noise(size, 8, 6)), 0, 1)[..., None] * 0.6
    colour = colour * (1 - mud) + np.array((0.36, 0.31, 0.25)) * mud
    dull = np.maximum(share, np.maximum(mud, white))[..., 0]
    rough = np.clip(0.42 + 0.08 * noise(size, 5, 7) + 0.45 * dull, 0, 1)
    return colour, np.stack([np.ones(size), rough, np.clip(0.9 - 1.1 * dull, 0, 1)], -1), None


def foot_pictures(folder):
    size = (512, 512)
    colour = photo(folder, "granular_concrete", size, 0.5)
    colour = colour * (0.46 / colour.mean()) * np.array((1.0, 0.985, 0.95)) * (1 + 0.1 * noise(size, 30, 8)[..., None])
    stain = np.clip(noise(size, 14, 9) - 0.6, 0, 1)[..., None] * 0.4
    colour = colour * (1 - stain * 0.6)
    grain = np.asarray(Image.open(os.path.join(folder, "polyhaven-granular_concrete-nor_gl.jpg")).convert("RGB"), float) / 255
    grain = np.asarray(Image.fromarray((grain[:grain.shape[0] // 2, :grain.shape[1] // 2] * 255).astype("uint8")).resize(size, Image.LANCZOS), float) / 255
    return colour, np.stack([np.ones(size), np.full(size, 0.93), np.zeros(size)], -1), grain


def tarp_pictures(folder, colour, seed=3):
    wide, high = PICTURE
    size = (high, wide)
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:high, 0:wide]
    mm = WIDE * 1000 / wide
    linen = np.asarray(Image.open(os.path.join(folder, "polyhaven-rough_linen-diffuse.jpg")).convert("L").resize((512, 512), Image.LANCZOS), float)
    linen = np.tile(linen / linen.mean(), (high // 512 + 1, wide // 512 + 1))[:high, :wide]
    down = y / high
    # It was folded into a packet once: straight creases that never go away.
    height = np.zeros(size)
    for count, along, across in ((7, x, wide), (4, y, high)):
        for k in range(1, count + 1):
            at = across * k / (count + 1) + 5 * noise(size, 90, seed + k) * 0.8
            height += rng.choice((-1, 1)) * np.exp(-np.abs(along - at) / 9) * 2.6 * (0.7 + 0.3 * noise(size, 40, seed + 20 + k))
    # Small crumples, longer than wide
    for k, (a, b, amount) in enumerate(((5, 26, 1.1), (24, 6, 0.9), (11, 11, 1.3))):
        crumple = ndimage.gaussian_filter(rng.normal(0, 1, size), (a, b), mode="wrap")
        height += np.abs(crumple / crumple.std()) * amount
    hem = np.minimum(np.minimum(x, wide - 1 - x), np.minimum(y, high - 1 - y)) * mm
    band = 1 / (1 + np.exp((hem - 38) / 1.5))
    height += band * 2.2
    # The seam of the hem
    seam = np.exp(-((hem - 33) / 1.6) ** 2) * (np.sin((x + y) * mm * 2 * math.pi / 9) > -0.3)
    height -= seam * 1.6
    base = np.array(colour, float) / 255
    fade = 1 + 0.10 * noise(size, 120, seed + 40) + 0.05 * noise(size, 26, seed + 41)
    picture = base * (fade * (1 + 0.55 * (linen - 1)))[..., None]
    picture *= (1 - 0.13 * band + 0.10 * seam)[..., None]
    # Sun bleaches the top, wear lies on the creases
    grey = picture.mean(-1, keepdims=True)
    bleach = (0.22 * (1 - down) ** 1.5)[..., None]
    picture = picture * (1 - bleach) + (grey * 0.6 + 0.24) * bleach
    worn = np.clip(ndimage.gaussian_filter(height, 1.2) - ndimage.gaussian_filter(height, 6) - 0.5, 0, 1.2)[..., None] * 0.16
    picture = picture * (1 - worn) + (grey * 0.5 + 0.34) * worn
    # Rain runs down and leaves stripes, mud splashes up from the ground.
    runs = ndimage.gaussian_filter1d(ndimage.gaussian_filter1d(rng.normal(0, 1, size), 150, 0, mode="reflect"), 5, 1)
    runs = np.clip(runs / runs.std() - 0.5, 0, 2)[..., None] * 0.13
    picture *= 1 - runs * np.array((0.8, 0.9, 1.0))
    splash = np.exp(-(1 - down) * 6.5) * (0.85 + 0.3 * noise(size, 28, seed + 50)) + 0.0
    drops = np.clip(noise(size, 2.2, seed + 51) - 1.9 + 1.9 * np.exp(-(1 - down) * 3.2), 0, 1)
    mud = np.clip(np.maximum(splash, drops * 0.45), 0, 0.8)[..., None]
    picture = picture * (1 - mud) + np.array((0.36, 0.325, 0.275)) * (0.8 + 0.2 * linen)[..., None] * mud
    metal = np.zeros(size)
    image = Image.new("L", (wide, high), 0)
    draw = ImageDraw.Draw(image)
    hole = Image.new("L", (wide, high), 0)
    dark = ImageDraw.Draw(hole)
    places = [(i / (EYES[0] - 1), j) for i in range(EYES[0]) for j in (0, 1)] + [(i, j / (EYES[1] - 1)) for i in (0, 1) for j in range(EYES[1])]
    for a, b in places:
        px, py = np.clip(a * wide, 20 / mm, wide - 20 / mm), np.clip(b * high, 20 / mm, high - 20 / mm)
        for tool, radius in ((draw, 13 / mm), (dark, 6.5 / mm)):
            tool.ellipse((px - radius, py - radius, px + radius, py + radius), fill=255)
    metal, hole = np.asarray(image, float) / 255, np.asarray(hole, float) / 255
    ring = ndimage.gaussian_filter(metal * (1 - hole), 0.6)[..., None]
    picture = picture * (1 - ring) + np.array((0.62, 0.61, 0.57)) * ring
    picture *= 1 - 0.9 * ndimage.gaussian_filter(hole, 0.5)[..., None]
    height += ndimage.gaussian_filter(metal * (1 - hole), 1.2) * 5
    rough = np.clip(0.56 + 0.07 * noise(size, 20, seed + 60) + 0.3 * mud[..., 0] + 0.06 * (linen - 1), 0.3, 1)
    return picture, np.stack([np.ones(size), rough, ring[..., 0] * 0.8], -1), slopes(ndimage.gaussian_filter(height, 0.9) + 0.35 * (linen - 1) * 4, 0.34)


def save(array, folder, name, quality):
    path = os.path.join(folder, f"{name}.jpg")
    Image.fromarray((np.clip(array, 0, 1) * 255).round().astype("uint8")).save(path, quality=quality, subsampling=0 if "normal" in name else 2)
    image = bpy.data.images.load(path)
    if not name.endswith("albedo"):
        image.colorspace_settings.name = "Non-Color"
    return image


def material(name, pictures=None, folder=None, colour=(0.02, 0.02, 0.02), rough=0.7, metal=0.0, both=False, tint=None):
    result = bpy.data.materials.new(name)
    result.use_nodes = True
    result.use_backface_culling = not both
    nodes, links = result.node_tree.nodes, result.node_tree.links
    shader = nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*colour, 1)
    shader.inputs["Roughness"].default_value, shader.inputs["Metallic"].default_value = rough, metal
    if pictures:
        albedo, orm, normal = pictures
        node = nodes.new("ShaderNodeTexImage")
        node.image = albedo if hasattr(albedo, "filepath") else save(albedo, folder, f"{name}_albedo", 88)
        if tint:
            mix = nodes.new("ShaderNodeMix")
            mix.data_type, mix.blend_type, mix.inputs[0].default_value, mix.inputs[7].default_value = "RGBA", "MULTIPLY", 1, (*tint, 1)
            links.new(node.outputs["Color"], mix.inputs[6])
            links.new(mix.outputs[2], shader.inputs["Base Color"])
        else:
            links.new(node.outputs["Color"], shader.inputs["Base Color"])
        node = nodes.new("ShaderNodeTexImage")
        node.image = orm if hasattr(orm, "filepath") else save(orm, folder, f"{name}_orm", 80)
        split = nodes.new("ShaderNodeSeparateColor")
        links.new(node.outputs["Color"], split.inputs[0])
        links.new(split.outputs["Green"], shader.inputs["Roughness"])
        links.new(split.outputs["Blue"], shader.inputs["Metallic"])
        if normal is not None:
            node, turn = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
            node.image = normal if hasattr(normal, "filepath") else save(normal, folder, f"{name}_normal", 88)
            links.new(node.outputs["Color"], turn.inputs["Color"])
            links.new(turn.outputs["Normal"], shader.inputs["Normal"])
    return result


def look(folder):
    """A picture of three fields next to each other, to check the model without the game."""
    scene = bpy.context.scene
    things = {thing.name: thing for thing in scene.collection.objects}
    for thing in things.values():
        thing.hide_render = True

    def put(name, x):
        copy = things[name].copy()
        copy.hide_render, copy.location = False, (x, 0, 0)
        scene.collection.objects.link(copy)

    row = [("panel", "tarp_green"), ("panel", "tarp_grey_torn"), ("panel_cut", None), ("panel", "tarp_white"), ("panel", "tarp_green_torn"), ("panel", "tarp_grey")]
    for i, (field, cloth) in enumerate(row):
        put(field, i * LENGTH)
        put("foot", (i - 0.5) * LENGTH)
        put("clamp", (i - 0.5) * LENGTH)
        if cloth:
            put(cloth, i * LENGTH)
    bpy.ops.mesh.primitive_plane_add(size=80)
    ground = bpy.data.materials.new("ground")
    ground.use_nodes = True
    ground.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.2, 0.19, 0.17, 1)
    bpy.context.object.data.materials.append(ground)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.rotation_euler = 4, 0.01, (math.radians(52), 0, math.radians(38))
    scene.collection.objects.link(sun)
    scene.world = bpy.data.worlds.new("sky")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.65, 0.9, 1)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 24, False
    scene.view_settings.view_transform = "AgX"
    scene.render.resolution_x, scene.render.resolution_y = 1280, 560
    for name, place, turn, lens in (("a", (3.0, -6.2, 1.65), (86, 0, 4), 24), ("b", (13.2, -6.2, 1.65), (86, 0, -2), 24), ("c", (1.2, -1.9, 1.65), (84, 0, -20), 24)):
        camera.location, camera.rotation_euler, camera.data.lens = place, [math.radians(v) for v in turn], lens
        scene.render.filepath = os.path.join(folder, f"site_fence_{name}.png")
        bpy.ops.render.render(write_still=True)


def main():
    source, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with tempfile.TemporaryDirectory() as folder:
        materials = {"steel": material("fence_steel", steel_pictures(source), folder), "foot": material("fence_foot", foot_pictures(source), folder),
                     "rust": material("fence_bolt", colour=(0.16, 0.09, 0.055), rough=0.8, metal=0.3), "tie": material("fence_tie", colour=(0.03, 0.03, 0.03), rough=0.5),
                     "dark": material("fence_hole", colour=(0.02, 0.018, 0.016), rough=1)}
        green, orm, normal = tarp_pictures(source, GREEN)
        white = save(tarp_pictures(source, WHITE)[0], folder, "tarp_white_albedo", 88)
        orm, normal = save(orm[::2, ::2], folder, "tarp_orm", 80), save(normal, folder, "tarp_normal", 88)
        for name, picture, tint in (("green", green, None), ("white", white, None), ("grey", white, GREY)):
            materials[f"fence_tarp_{name}"] = material(f"fence_tarp_{name}", (picture, orm, normal), folder, both=True, tint=tint)
        for name, shape in {"panel": panel(), "panel_cut": panel(True), "clamp": clamp(), "foot": foot(), **{name: tarp(name) for name in TARPS}}.items():
            thing = shape.make(name, materials)
            print(name, sum(len(p.vertices) - 2 for p in thing.data.polygons), "triangles")
        path = os.path.join(out, "details", "site_fence.glb")
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_tangents=True, export_animations=False)
        print(path, round(os.path.getsize(path) / 1e6, 2), "MB")
        if len(sys.argv) > 3:
            look(sys.argv[3])


if __name__ == "__main__":
    main()
