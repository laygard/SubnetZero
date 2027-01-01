"""Builds what no free scan exists for: carpets, cloth, yarn, a loom, church benches, the altar and a stand with candles.

Usage: python -I room_models.py <folder with the unpacked models of Poly Haven and polyhaven-rough_linen-*.jpg> <folder mods/base> [name ...]

The patterns of the carpets are drawn knot by knot, with uneven dye and worn places. Wood and metal are cut out of the scanned pictures.
All of it goes to assets/rooms/ and is used by the "details" of the maps. The origin is on the ground in the middle (on the wall at the
bottom for what hangs), the front looks towards -Z. Units are metres, coordinates here are (right, up, back) as in the game.
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from PIL import Image, ImageFilter

SOURCE = OUT = ""
rng = np.random.default_rng(7)

INDIGO, MADDER, WOOL, SAFFRON, WALNUT, TEAL = (34, 48, 84), (138, 38, 30), (214, 198, 164), (194, 136, 52), (62, 42, 30), (46, 96, 96)
OLIVE, ROSE = (106, 104, 54), (176, 98, 82)


# ---------- Pictures ----------

def noise(shape, step, amount=1.0):
    """Soft spots, step pixels wide."""
    small = rng.normal(0, 1, (shape[0] // step + 2, shape[1] // step + 2)).astype("float32")
    large = Image.fromarray(small).resize((shape[1], shape[0]), Image.BICUBIC)
    return np.asarray(large) * amount


def normal_of(height, strength):
    dy, dx = np.gradient(height)
    normal = np.dstack([-dx * strength, dy * strength, np.ones_like(height)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    return (normal * 127.5 + 127.5).clip(0, 255).astype("uint8")


def diamond(u, v, steps):
    """Distance from the middle of a stepped diamond, as weavers make it."""
    return (np.round(np.abs(u) * steps) + np.round(np.abs(v) * steps)) / steps


def carpet_picture(kind, wide=128, long=224):
    """Color of every knot."""
    y, x = np.mgrid[0:long, 0:wide]
    base, second, third, fourth = {"red": (MADDER, INDIGO, WOOL, SAFFRON), "blue": (INDIGO, MADDER, WOOL, SAFFRON), "wool": (WOOL, WALNUT, MADDER, INDIGO), "teal": (TEAL, SAFFRON, WOOL, MADDER)}[kind]
    picture = np.empty((long, wide, 3))
    picture[:] = base
    edge = np.minimum(np.minimum(x, wide - 1 - x), np.minimum(y, long - 1 - y))
    # Which way a border runs decides the direction of its pattern
    along = np.where(np.minimum(x, wide - 1 - x) < np.minimum(y, long - 1 - y), y, x)

    def put(mask, color):
        picture[mask] = color

    inner = edge >= 22
    if kind == "wool":
        # Berber: open ground with thin lattice and small signs
        put(inner & (((x + y) % 32 < 2) | ((x - y) % 32 < 2)), second)
        u, v = ((x + 16) % 32 - 16) / 7, ((y + 16) % 32 - 16) / 7
        put(inner & (diamond(u, v, 5) < 0.75) & ((x // 32 + y // 32) % 3 == 0), third)
        put(inner & (diamond(u, v, 5) < 0.3), fourth)
    else:
        count = 3
        height = (long - 44) / count
        v = ((y - 22) % height - height / 2) / (height / 2)
        u = (x - wide / 2 + 0.5) / (wide / 2 - 22)
        far = diamond(u, v, 12)
        for limit, color in ((1.02, second), (0.94, third), (0.88, second), (0.72, fourth), (0.66, base), (0.42, third), (0.36, second), (0.16, fourth)):
            put(inner & (far < limit), color)
        # Hooks along the edges of the medallions, stars in the corners
        put(inner & (far > 0.74) & (far < 0.86) & ((x + 2 * y) % 8 < 3), third)
        put(inner & (far > 0.45) & (far < 0.62) & ((x // 3 + y // 3) % 4 == 0), third)
        star = diamond(((x + 11) % 22 - 11) / 6, ((y + 10) % 20 - 10) / 6, 5)
        put(inner & (far > 1.12) & (star < 0.7), fourth)
        put(inner & (far > 1.12) & (star < 0.3), third)
    # Borders: a wide one with diamonds between two narrow ones with teeth
    put((edge >= 3) & (edge < 22), second)
    put((edge >= 7) & (edge < 18), third if kind != "wool" else base)
    u = ((along + 8) % 16 - 8) / 8
    v = (edge - 12.5) / 5.5
    put((edge >= 7) & (edge < 18) & (diamond(u, v, 6) < 0.9), base if kind != "wool" else third)
    put((edge >= 7) & (edge < 18) & (diamond(u, v, 6) < 0.4), fourth)
    for low in (3, 18):
        put((edge >= low) & (edge < low + 4) & ((along + edge) % 6 < 3), fourth)
    put(edge < 3, WALNUT)
    # Every batch of wool took the dye differently (abrash), single knots as well
    rows = np.repeat(noise((long, 8), 9, 0.075)[:, :1], wide, 1)
    picture = picture * (1 + rows + noise((long, wide), 24, 0.05) + rng.normal(0, 0.055, (long, wide)))[..., None]
    # Worn down to the warp where people walk
    worn = np.clip(noise((long, wide), 30, 0.5) + noise((long, wide), 8, 0.2) - 0.35, 0, 0.45)[..., None]
    return (picture * (1 - worn) + np.array((150, 132, 106)) * worn).clip(0, 255)


def carpet_material(kind, folder):
    """1.0 of the picture is the carpet with fringes at both ends, which are cut out with transparency."""
    knots = carpet_picture(kind)
    long, wide = knots.shape[:2]
    scale, fringe = 4, 48
    color = np.kron(knots, np.ones((scale, scale, 1)))
    y, x = np.mgrid[0:long * scale, 0:wide * scale]
    # Each knot is a small bump, rows lie deeper between
    knot = np.abs(np.sin((x + 0.5) * math.pi / scale)) * 0.5 + np.abs(np.sin((y + 0.5) * math.pi / scale)) * 0.8 + rng.normal(0, 0.12, x.shape)
    color = color * (0.74 + 0.2 * knot)[..., None]
    whole = np.zeros((long * scale + 2 * fringe, wide * scale, 4))
    whole[fringe:-fringe, :, :3], whole[fringe:-fringe, :, 3] = color, 255
    height = np.zeros(whole.shape[:2])
    height[fringe:-fringe] = knot
    strands = np.zeros((fringe, wide * scale))
    for i in range(0, wide * scale, 7):
        length = int(rng.integers(fringe * 2 // 3, fringe))
        lean = rng.normal(0, 3)
        for k in range(length):
            p = int(i + lean * k / fringe + 1.2 * math.sin(k * 0.3 + i)) % (wide * scale - 4)
            strands[k, p:p + 4] = (0.6, 1, 1, 0.6)
    threads = np.dstack([strands[..., None] * 0 + np.array((206, 190, 156)) * (0.75 + 0.25 * strands[..., None]), (strands > 0) * 255.0])
    whole[:fringe], whole[-fringe:] = threads[::-1], threads
    whole[..., :3] = np.where(whole[..., 3:] > 0, whole[..., :3], (190, 175, 145))
    return textures(f"carpet_{kind}", Image.fromarray(whole.clip(0, 255).astype("uint8"), "RGBA"), Image.fromarray(normal_of(height, 0.7)), None, 0.95, folder, cut=True)


def weave(size, color, coarse=6):
    """Linen: threads over and under, thicker and thinner ones."""
    y, x = np.mgrid[0:size, 0:size]
    over = ((x // coarse + y // coarse) % 2).astype(float)
    a, b = np.abs(np.sin((x + 0.5) * math.pi / coarse)), np.abs(np.sin((y + 0.5) * math.pi / coarse))
    threads_x, threads_y = rng.normal(0, 0.09, size // coarse + 1)[x // coarse], rng.normal(0, 0.09, size // coarse + 1)[y // coarse]
    height = over * a + (1 - over) * b
    tone = 0.84 + 0.16 * height + (over * threads_x + (1 - over) * threads_y) * 0.5 + noise((size, size), 60, 0.05)
    return (np.array(color) * tone[..., None]).clip(0, 255), height


def crop(source, picture, box, size):
    image = Image.open(os.path.join(SOURCE, source, "textures", f"{picture}_1k.jpg")).convert("RGB")
    w, h = image.size
    return np.asarray(image.crop([int(v * s) for v, s in zip(box, (w, h, w, h))]).resize((size, size), Image.LANCZOS), float)


def sheet_material(name, cells, folder, size=1024):
    """Atlas of four by four cells. A cell is a function that returns (color, height or normal, roughness, metal)."""
    cell = size // 4
    color, normal, orm = np.zeros((size, size, 3)), np.full((size, size, 3), (128, 128, 255), float), np.zeros((size, size, 3))
    for i, (key, make) in enumerate(cells.items()):
        tint, relief, rough, metal = make(cell)
        r, c = i // 4 * cell, i % 4 * cell
        color[r:r + cell, c:c + cell] = tint
        normal[r:r + cell, c:c + cell] = relief if relief.ndim == 3 else normal_of(relief, 1.2)
        orm[r:r + cell, c:c + cell] = np.dstack([np.full((cell, cell), 255.0), np.broadcast_to(np.asarray(rough, float), (cell, cell)) * 255, np.full((cell, cell), metal * 255.0)])
    pictures = [Image.fromarray(p.clip(0, 255).astype("uint8")) for p in (color, normal, orm)]
    return textures(name, *pictures, 0.8, folder)


def wood(source, picture, box, tint=(1, 1, 1)):
    def make(size):
        color = crop(source, f"{picture}_diff", box, size) * tint
        return color, crop(source, f"{picture}_nor_gl", box, size), crop(source, f"{picture}_arm", box, size)[..., 1] / 255, 0
    return make


def linen(tint, coarse=3):
    def make(size):
        color, height = weave(size, tint, coarse)
        return color, height, 0.92, 0
    return make


def yarn_cell(tint):
    """Threads side by side."""
    def make(size):
        y, x = np.mgrid[0:size, 0:size]
        height = np.abs(np.sin((x + 2.5 * np.sin(y * 0.05) + y * 0.1) * math.pi / 7))
        return np.array(tint) * (0.55 + 0.5 * height + noise((size, size), 20, 0.05))[..., None], height * 1.5, 0.95, 0
    return make


def stone(tint, rough=0.5):
    def make(size):
        spots = noise((size, size), 40, 0.05) + noise((size, size), 11, 0.03) + rng.normal(0, 0.015, (size, size))
        vein = np.exp(-np.abs(noise((size, size), 64, 1) + noise((size, size), 20, 0.25)) * 26) * 0.22
        return np.array(tint) * (1 + spots - vein)[..., None], spots * 3, rough, 0
    return make


def metal(tint, rough=0.35):
    def make(size):
        spots = noise((size, size), 30, 0.09) + noise((size, size), 7, 0.05)
        return np.array(tint) * (1 + spots)[..., None], spots * 1.5, np.clip(rough + spots, 0.1, 1), 0.9
    return make


def plain(tint, rough=0.5):
    return lambda size: (np.array(tint) * (1 + noise((size, size), 30, 0.03))[..., None], np.zeros((size, size)), rough, 0)


def lace(size):
    """Embroidered band of gold on linen."""
    color, height = weave(size, (238, 232, 218), 4)
    y, x = np.mgrid[0:size, 0:size]
    u, v = ((x % 64) - 32) / 24, (y / size - 0.5) * 5
    ring = np.abs(np.hypot(u, v) - 0.9) < 0.16
    leaf = (np.abs(np.abs(u) - 0.3) + np.abs(v) * 0.8 < 0.36) | (np.abs(np.abs(v) - 2.0) < 0.12)
    color[ring | leaf] = (176, 128, 44)
    return color * (0.9 + rng.normal(0, 0.05, (size, size)))[..., None], height + (ring | leaf) * 1.5, 0.7, 0


def textures(name, color, normal, orm, rough, folder, cut=False):
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    nodes, links = made.node_tree.nodes, made.node_tree.links
    shader = nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = rough

    def node(picture, kind, data):
        path = os.path.join(folder, f"{name}_{kind}.{'png' if picture.mode == 'RGBA' else 'jpg'}")
        picture.save(path, **({} if picture.mode == "RGBA" else {"quality": 86}))
        entry = nodes.new("ShaderNodeTexImage")
        entry.image = bpy.data.images.load(path)
        entry.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        return entry

    albedo = node(color, "albedo", False)
    links.new(albedo.outputs[0], shader.inputs["Base Color"])
    if cut:
        # The exporter reads a comparison as a hard edge
        limit = nodes.new("ShaderNodeMath")
        limit.operation, limit.inputs[1].default_value = "GREATER_THAN", 0.5
        links.new(albedo.outputs[1], limit.inputs[0])
        links.new(limit.outputs[0], shader.inputs["Alpha"])
    turn = nodes.new("ShaderNodeNormalMap")
    links.new(node(normal, "normal", True).outputs[0], turn.inputs["Color"])
    links.new(turn.outputs[0], shader.inputs["Normal"])
    if orm is not None:
        split = nodes.new("ShaderNodeSeparateColor")
        links.new(node(orm, "orm", True).outputs[0], split.inputs[0])
        links.new(split.outputs[1], shader.inputs["Roughness"])
        links.new(split.outputs[2], shader.inputs["Metallic"])
    return made


def shining(name, color):
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    shader = made.node_tree.nodes["Principled BSDF"]
    for key in ("Base Color", "Emission Color"):
        shader.inputs[key].default_value = (*color, 1)
    shader.inputs["Emission Strength"].default_value = 1
    return made


# ---------- Shapes ----------

class Shape:
    def __init__(self, cells=()):
        self.points, self.faces, self.uvs, self.kinds, self.smooth = [], [], [], [], []
        self.cells = {key: (i % 4, i // 4) for i, key in enumerate(cells)}

    def uv(self, cell, u, v):
        """u and v count from 0 to 1 in the cell and turn back at its edges, so that nothing of the next cell is seen."""
        column, row = self.cells[cell]
        u, v = (abs((t + 1) % 2 - 1) * 0.97 + 0.015 for t in (u, v))
        return (column + u) / 4, 1 - (row + v) / 4

    def face(self, points, uvs, kind=0, smooth=False):
        start = len(self.points)
        self.points += [tuple(p) for p in points]
        self.faces.append(tuple(range(start, start + len(points))))
        self.uvs += uvs
        self.kinds.append(kind)
        self.smooth.append(smooth)

    def grid(self, points, uvs, kind=0, smooth=True):
        """points and uvs: arrays (rows, columns, 3 or 2). Corners are shared, so that it is smooth."""
        rows, columns = points.shape[:2]
        start = len(self.points)
        self.points += [tuple(p) for p in points.reshape(-1, 3)]
        for r in range(rows - 1):
            for c in range(columns - 1):
                corners = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
                self.faces.append(tuple(start + a * columns + b for a, b in corners))
                self.uvs += [tuple(uvs[a, b]) for a, b in corners]
                self.kinds.append(kind)
                self.smooth.append(smooth)

    def box(self, low, high, cell, meters=0.8, bevel=0.006, turn=0.0, about=None, tilt=0.0):
        """Board with broken edges. The grain runs along its longest side, every board shows another part of the picture."""
        low, high = np.array(low, float), np.array(high, float)
        size = high - low
        long = int(np.argmax(size))
        b = min(bevel, size.min() * 0.3)
        offset = rng.random(2)
        middle = (low + high) / 2 if about is None else np.array(about, float)
        s, c = math.sin(turn), math.cos(turn)
        st, ct = math.sin(tilt), math.cos(tilt)

        def place(p):
            q = p - middle
            q = np.array((q[0], q[1] * ct - q[2] * st, q[1] * st + q[2] * ct))
            return middle + (q[0] * c + q[2] * s, q[1], -q[0] * s + q[2] * c)

        def add(corners, normal_axis):
            others = [a for a in range(3) if a != normal_axis]
            grain = long if long != normal_axis else others[0]
            across = next(a for a in others if a != grain)
            uvs = [self.uv(cell, offset[0] + (p[grain] - low[grain]) / meters, offset[1] + (p[across] - low[across]) / meters + normal_axis * 0.31) for p in corners]
            points = [place(p) for p in corners]
            normal = np.cross(points[1] - points[0], points[2] - points[0])
            if np.dot(normal, np.mean(points, 0) - place((low + high) / 2)) < 0:
                points, uvs = points[::-1], uvs[::-1]
            self.face(points, uvs)

        for axis in range(3):
            i, k = [a for a in range(3) if a != axis]
            for side in (0, 1):
                corners = []
                for p, q in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    corner = np.empty(3)
                    corner[axis] = (low, high)[side][axis]
                    corner[i] = (low[i] + b, high[i] - b)[p]
                    corner[k] = (low[k] + b, high[k] - b)[q]
                    corners.append(corner)
                add(corners, axis)
            # Slanted edges that run along this axis
            for p in (0, 1):
                for q in (0, 1):
                    corners = []
                    for end, first in ((0, True), (1, True), (1, False), (0, False)):
                        corner = np.empty(3)
                        corner[axis] = (low[axis] + b, high[axis] - b)[end]
                        corner[i] = (low, high)[p][i] + ((b, -b)[p] if first else 0)
                        corner[k] = (low, high)[q][k] + (0 if first else (b, -b)[q])
                        corners.append(corner)
                    add(corners, k)
        if b:
            for signs in np.ndindex(2, 2, 2):
                tip = np.where(signs, high, low)
                inward = np.where(signs, -b, b)
                points = [place(tip + inward * (np.arange(3) != a)) for a in range(3)]
                normal = np.cross(points[1] - points[0], points[2] - points[0])
                if np.dot(normal, points[0] - place((low + high) / 2)) < 0:
                    points = points[::-1]
                self.face(points, [self.uv(cell, *offset)] * 3)

    def lathe(self, at, profile, cell, sides=14, axis=1, kind=0, meters=0.3):
        """profile: (height, radius) from bottom to top."""
        profile = np.array(profile, float)
        angle = np.linspace(0, 2 * math.pi, sides + 1)
        way = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(profile, axis=0).T))])
        points, uvs = np.empty((len(profile), sides + 1, 3)), np.empty((len(profile), sides + 1, 2))
        for r, (height, radius) in enumerate(profile):
            ring = [np.cos(angle) * radius, np.full(sides + 1, height), np.sin(angle) * radius]
            points[r] = np.array(ring if axis == 1 else [ring[1], ring[0], ring[2]] if axis == 0 else [ring[0], ring[2], ring[1]]).T + at
            for c in range(sides + 1):
                uvs[r, c] = self.uv(cell, way[r] / meters, c / sides * 2) if cell else (0.5, 0.5)
        if axis == 1:
            points, uvs = points[:, ::-1], uvs[:, ::-1]
        self.grid(points, uvs, kind)

    def prism(self, outline, x0, x1, cell, meters=0.8):
        """outline: (back, up) of a board that is cut to a shape, x0 to x1 its thickness."""
        offset = rng.random(2)
        flat = [self.uv(cell, offset[0] + up / meters, offset[1] + back / meters) for back, up in outline]
        self.face([(x1, up, back) for back, up in outline], flat)
        self.face([(x0, up, back) for back, up in outline][::-1], flat[::-1])
        way = 0
        for (a, b), (c, d) in zip(outline, outline[1:] + outline[:1]):
            step = math.hypot(c - a, d - b)
            self.face([(x0, b, a), (x0, d, c), (x1, d, c), (x1, b, a)], [self.uv(cell, offset[1] + w / meters, offset[0] + t) for w, t in ((way, 0), (way + step, 0), (way + step, 0.05), (way, 0.05))])
            way += step

    def object(self, name, materials):
        data = bpy.data.meshes.new(name)
        data.from_pydata([(x, -z, y) for x, y, z in self.points], [], self.faces)
        layer = data.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", np.array(self.uvs, "float32").ravel())
        for material in materials:
            data.materials.append(material)
        data.polygons.foreach_set("material_index", self.kinds)
        data.polygons.foreach_set("use_smooth", self.smooth)
        item = bpy.data.objects.new(name, data)
        bpy.context.scene.collection.objects.link(item)
        print(f"  {name}: {sum(len(face) - 2 for face in self.faces)} triangles")
        return item


# ---------- Things ----------

DARK = wood("painted_wooden_cabinet", "painted_wooden_cabinet", (0.28, 0.785, 0.70, 0.985), (1.15, 1.0, 0.9))
OAK = wood("wooden_table_02", "wooden_table_02", (0.02, 0.29, 0.59, 0.635), (0.80, 0.80, 0.72))
OLD = wood("wooden_crate_01", "wooden_crate_01", (0.30, 0.335, 0.57, 0.62), (0.9, 0.88, 0.82))
BRASS, IRON, WAX = metal((196, 150, 74), 0.3), metal((52, 50, 48), 0.6), plain((236, 226, 200), 0.45)


def carpets(folder):
    """Four patterns, each lying on the ground, hanging on a wall and rolled up. Size 1.4 x 2.5 m with fringes."""
    for kind in ("red", "blue", "wool", "teal"):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        made = carpet_material(kind, folder)
        # On the ground, a little uneven, one corner turned up slightly
        rows, columns = 30, 16
        v, u = np.mgrid[0:1:rows * 1j, 0:1:columns * 1j]
        wide, long = 1.4, 2.6
        height = 0.010 + 0.004 * np.sin(u * 9 + v * 5) + 0.008 * np.exp(-((v - 0.32 - 0.1 * u) / 0.02) ** 2) + 0.03 * np.clip(u + v - 1.82, 0, 1) / 0.18
        height = np.where((v < 0.03) | (v > 0.97), 0.006, height)
        floor = Shape()
        side = np.sin(v * 7) * 0.008
        floor.grid(np.dstack([(u - 0.5) * wide + side, height, (0.5 - v) * long]), np.dstack([u, v]))
        floor.object("floor", [made])
        hanging = Shape()
        wave = 0.03 + 0.016 * np.sin(u * 11 + 0.6) * (0.25 + 0.75 * (1 - v)) + 0.008 * np.sin(u * 27 + v * 3) * (1 - v)
        hanging.grid(np.dstack([(0.5 - u) * wide * 0.8, v * long * 0.8, -wave]), np.dstack([u, v]))
        hanging.object("wall", [made])
        # Rolled up and standing or lying: a spiral
        roll = Shape()
        turns = np.linspace(0, 5 * 2 * math.pi, 70)
        radius = 0.025 + turns / (2 * math.pi) * 0.017
        t, c = np.mgrid[0:70, 0:5]
        across = c / 4
        points = np.dstack([(across - 0.5) * wide, 0.115 + np.sin(turns)[t] * radius[t], np.cos(turns)[t] * radius[t]])
        roll.grid(points[:, ::-1], np.dstack([across, t / 69 * 0.9 + 0.05])[:, ::-1])
        roll.object("roll", [made])
        yield f"carpet_{kind}"


COLORS = {"madder": (150, 44, 34), "indigo": (44, 54, 78), "saffron": (206, 148, 54), "wool": (224, 210, 180), "teal": (56, 118, 114), "rose": (184, 106, 92), "olive": (92, 88, 66), "sky": (118, 156, 180)}


def fabric_sheet(folder):
    cells = {f"cloth_{key}": linen(tint) for key, tint in COLORS.items()} | {f"yarn_{key}": yarn_cell(tint) for key, tint in list(COLORS.items())[:6]} | {"oak": OAK, "old": OLD}
    return cells, sheet_material("fabrics", cells, folder, 1024)


def hanging_cloth(shape, cell, x, top, wide, drop, z=0.0, seed=0.0, both=True):
    """Cloth over a line, soft folds that get deeper towards the bottom."""
    rows, columns = 13, 15
    for side, length in ((-1, drop), (1, drop * 0.86)) if both else ((-1, drop),):
        v, u = np.mgrid[0:1:rows * 1j, 0:1:columns * 1j]
        depth = 0.006 + 0.05 * v ** 0.6 * (0.55 + 0.45 * np.sin(u * 13 + seed + 1.2 * v)) + 0.012 * np.sin(u * 29 + seed * 2) * v
        narrower = 1 - 0.09 * np.sin(v * math.pi * 0.6)
        hem = 0.02 * np.sin(u * 7 + seed) * v
        points = np.dstack([x + (u - 0.5) * wide * narrower, top - v * length + hem, z + side * depth])
        uvs = np.empty((rows, columns, 2))
        for r in range(rows):
            for c in range(columns):
                uvs[r, c] = shape.uv(cell, u[r, c] * wide * 1.6 + seed, v[r, c] * length * 1.6)
        if side > 0:
            points, uvs = points[:, ::-1], uvs[:, ::-1]
        shape.grid(points[::-1], uvs[::-1])


def fabrics(folder):
    """Cloth on lines, folded and rolled, skeins of yarn on pegs, cones of yarn, a basket's worth of balls."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cells, made = fabric_sheet(folder)
    names = list(COLORS)
    # Line with five cloths, 3.2 m
    for number, order in enumerate(((1, 3, 1, 7, 4), (0, 2, 3, 5, 0))):
        line = Shape(cells)
        line.lathe((-1.6, 0, 0), [(0, 0.006), (3.2, 0.006)], "yarn_wool", 5, axis=0)
        for i, color in enumerate(order):
            hanging_cloth(line, f"cloth_{names[color]}", -1.28 + i * 0.64, 0.008, 0.52 + 0.05 * (i % 2), (0.95, 0.7, 1.05, 0.8, 0.9)[i], seed=i * 1.7 + number)
        line.object(f"line_{number + 1}", [made])
    # Folded cloth: rounded slabs, each with visible layers at the front
    pile = Shape(cells)
    y = 0.0
    for i, color in enumerate((3, 0, 1, 2, 4, 5)):
        high, wide, deep = 0.045 + 0.012 * (i % 3), 0.44 - 0.015 * i, 0.32 - 0.01 * i
        t = np.linspace(0, 2 * math.pi, 25)
        rounded = [(math.copysign(abs(math.sin(a)) ** 0.35, math.sin(a)) * deep / 2, y + high / 2 + math.copysign(abs(math.cos(a)) ** 0.7, math.cos(a)) * high / 2) for a in t]
        way = np.linspace(0, 1.2, 25)
        shift, skew = rng.normal(0, 0.008), rng.normal(0, 0.05)
        points, uvs = np.empty((25, 7, 3)), np.empty((25, 7, 2))
        for r, (z, up) in enumerate(rounded):
            for c in range(7):
                x = (c / 6 - 0.5) * wide
                points[r, c] = (x + z * skew + shift, up - 0.006 * math.sin(c * 1.4 + i) * (up > y + high / 2), z - x * skew)
                uvs[r, c] = pile.uv(f"cloth_{names[color]}", c / 6 * wide * 1.8 + i * 0.3, way[r])
        pile.grid(points, uvs)
        for side in (-1, 1):
            # Ends: layers of the fold
            layers = 4
            for k in range(layers):
                x, a, b = side * wide / 2 + shift, y + high * k / layers, y + high * (k + 0.86) / layers
                corners = [(x + z * skew, h, z - x * skew) for z, h in ((-deep * 0.46, a), (deep * 0.46, a), (deep * 0.46, b), (-deep * 0.46, b))]
                uv = [pile.uv(f"cloth_{names[color]}", p, q) for p, q in ((0, 0.1 * k), (0.5, 0.1 * k), (0.5, 0.1 * k + 0.03), (0, 0.1 * k + 0.03))]
                pile.face(corners if side < 0 else corners[::-1], uv if side < 0 else uv[::-1])
        y += high
    pile.object("pile", [made])
    # Bales of cloth lying side by side, 1.5 m wide
    bales = Shape(cells)
    for i, color in enumerate((0, 2, 1, 4, 3, 5, 6)):
        x, radius, long = -0.66 + (i % 4) * 0.33 + (0.16 if i > 3 else 0), 0.075 + 0.008 * (i % 3), 0.62 + 0.05 * (i % 2)
        up = radius if i < 4 else 0.215
        spiral = np.linspace(0, 1, 6)
        bales.lathe((x, up, -long / 2 + 0.012 * i), [(0.0, 0.018), (0.0, radius * 0.98), (0.012, radius), (long - 0.012, radius), (long, radius * 0.98), (long, 0.018)], f"cloth_{names[color]}", 14, axis=2, meters=0.7)
        bales.lathe((x, up, -long / 2 + 0.012 * i - 0.03), [(0, 0.001), (0, 0.02), (long + 0.06, 0.02), (long + 0.06, 0.001)], "oak", 8, axis=2)
        del spiral
    bales.object("bales", [made])
    # Skeins on a rail with pegs, 1.6 m, origin at the wall
    skeins = Shape(cells)
    skeins.box((-0.85, 0.62, -0.03), (0.85, 0.7, 0), "old")
    for i in range(9):
        x, color = -0.72 + i * 0.18, (0, 2, 5, 3, 1, 4, 0, 3, 1)[i]
        skeins.lathe((x, 0.66, -0.12), [(0, 0.012), (0.1, 0.012)], "oak", 6, axis=2)
        drop, width = 0.42 + 0.05 * math.sin(i * 2.1), 0.045
        t = np.linspace(0, 2 * math.pi, 22)
        path = np.array([(x + math.sin(a) * width * (0.75 + 0.35 * (1 - math.cos(a)) / 2), 0.655 - drop / 2 + math.cos(a) * drop / 2, -0.085) for a in t])
        tube(skeins, path, 0.021, f"yarn_{names[(0, 2, 5, 3, 1, 4)[color]]}", 7)
        # Twisted end
        skeins.lathe((x, 0.655 - drop - 0.05, -0.085), [(0, 0.004), (0.02, 0.018), (0.06, 0.024)], f"yarn_{names[(0, 2, 5, 3, 1, 4)[color]]}", 7)
    skeins.object("skeins", [made])
    # Coats on a hook, 0.8 m long, and a hat of straw. The origin is the hook at the wall
    for color in ("indigo", "olive"):
        coat = Shape(cells)
        rows, columns = 14, 25
        points, uvs = np.empty((rows, columns, 3)), np.empty((rows, columns, 2))
        for r, v in enumerate(np.linspace(0, 1, rows)):
            wide = np.interp(v, (0, 0.04, 0.14, 0.3, 1), (0.02, 0.07, 0.19, 0.2, 0.27))
            deep = np.interp(v, (0, 0.06, 0.2, 1), (0.015, 0.05, 0.075, 0.1))
            for c, a in enumerate(np.linspace(0, 2 * math.pi, columns)):
                fold = 1 + 0.16 * v * math.sin(a * 7 + 1.3) + 0.07 * v * math.sin(a * 13)
                points[r, c] = (math.cos(a) * wide * fold, -0.8 * v - 0.01 * math.sin(a * 3) * v, -deep - math.sin(a) * deep * fold * 0.95)
                uvs[r, c] = coat.uv(f"cloth_{color}", c / columns * 2, v * 1.3)
        coat.grid(points[::-1], uvs[::-1])
        for side in (-1, 1):
            path = np.array([(side * 0.12, -0.13, -0.08), (side * 0.21, -0.2, -0.085), (side * 0.255, -0.36, -0.1), (side * 0.262, -0.5, -0.12), (side * 0.255, -0.66, -0.125)])
            tube(coat, path, 0.058, f"cloth_{color}", 9)
        # Collar, buttons
        tube(coat, np.array([(-0.075, -0.06, -0.06), (-0.05, -0.1, -0.125), (0, -0.16, -0.15), (0.05, -0.1, -0.125), (0.075, -0.06, -0.06)]), 0.018, f"cloth_{color}", 6)
        for i in range(4):
            coat.lathe((0.02, -0.26 - i * 0.12, -0.178 - 0.012 * i), [(0, 0.001), (0, 0.011), (0.012, 0.011)], "oak", 8, axis=2)
        # Peg with a knob on a round plate at the wall, the coat hangs from it
        coat.lathe((0, 0.012, -0.068), [(0, 0.001), (0, 0.01), (0.006, 0.017), (0.016, 0.017), (0.022, 0.009), (0.048, 0.009), (0.05, 0.03), (0.056, 0.036), (0.068, 0.036)], "oak", 14, axis=2)
        coat.object(f"coat_{color}", [made])
    hat = Shape(cells)
    hat.lathe((0, 0, 0), [(0.006, 0.19), (0.0, 0.17), (0.004, 0.105), (0.02, 0.1), (0.09, 0.09), (0.115, 0.07), (0.12, 0.001)], "yarn_saffron", 20, meters=0.2)
    hat.lathe((0, 0, 0), [(0.012, 0.1015), (0.045, 0.099)], "cloth_madder", 20)
    hat.object("hat", [made])
    # Cones of yarn in a row, 1.3 m
    cones = Shape(cells)
    for i in range(8):
        color = names[(0, 3, 1, 2, 4, 0, 5, 3)[i]]
        cones.lathe((-0.57 + i * 0.163, 0, 0.01 * (i % 2)), [(0, 0.03), (0.004, 0.058), (0.02, 0.064), (0.15, 0.038), (0.165, 0.018), (0.19, 0.014), (0.19, 0)], f"yarn_{color}", 12, meters=0.12)
    cones.object("cones", [made])
    yield "fabrics"


def tube(shape, path, radius, cell, sides=7, flat=1.0):
    rows = len(path)
    points, uvs = np.empty((rows, sides + 1, 3)), np.empty((rows, sides + 1, 2))
    tangents = np.gradient(path, axis=0)
    way = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    for r in range(rows):
        t = tangents[r] / (np.linalg.norm(tangents[r]) + 1e-9)
        side = np.cross(t, (0, 0, 1.0)) if abs(t[2]) < 0.9 else np.cross(t, (0, 1.0, 0))
        side /= np.linalg.norm(side)
        up = np.cross(side, t)
        for c in range(sides + 1):
            a = 2 * math.pi * c / sides
            points[r, c] = path[r] + (side * math.cos(a) + up * math.sin(a) * flat) * radius
            uvs[r, c] = shape.uv(cell, c / sides * 0.8, way[r] * 4)
    shape.grid(points, uvs)


def loom(folder):
    """Horizontal loom, 2.0 x 1.2 m: posts, beams, heddles, warp threads and the carpet that grows."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cells = {"old": OLD, "oak": OAK, "yarn_wool": yarn_cell((222, 208, 176)), "yarn_red": yarn_cell(COLORS["madder"]), "yarn_blue": yarn_cell(COLORS["indigo"]), "yarn_gold": yarn_cell(COLORS["saffron"]), "cloth": linen((206, 192, 160))}
    made, carpet = sheet_material("loom", cells, folder), carpet_material("red", folder)
    shape = Shape(cells)
    for x in (-0.94, 0.94):
        for z in (-0.52, 0.52):
            shape.box((x - 0.055, 0, z - 0.055), (x + 0.055, 1.02 if z < 0 else 1.62, z + 0.055), "old", bevel=0.01)
        for y in (0.2, 0.82):
            shape.box((x - 0.035, y, -0.5), (x + 0.035, y + 0.1, 0.5), "old", bevel=0.008)
        shape.box((x - 0.05, 1.5, -0.3), (x + 0.05, 1.6, 0.6), "old", bevel=0.008)
        # Posts in the middle carry the heddles
        shape.box((x - 0.03, 0.9, -0.03), (x + 0.03, 1.5, 0.03), "oak", bevel=0.006)
    shape.box((-0.95, 0.12, -0.05), (0.95, 0.2, 0.05), "old", bevel=0.008)
    for z, y, radius in ((-0.52, 0.86, 0.06), (0.52, 0.86, 0.07)):
        shape.lathe((-0.92, y, z), [(0, 0.001), (0, radius), (1.84, radius), (1.84, 0.001)], "oak", 14, axis=0, meters=0.8)
    shape.lathe((-0.9, 1.55, 0.1), [(0, 0.03), (1.8, 0.03)], "oak", 10, axis=0, meters=0.8)
    # Heddles: two frames with strings
    for z, y in ((-0.02, 1.08), (0.07, 1.04)):
        for up in (-0.17, 0.17):
            shape.box((-0.84, y + up - 0.018, z - 0.012), (0.84, y + up + 0.018, z + 0.012), "oak", bevel=0.004)
        for i in range(34):
            x = -0.8 + i * 1.6 / 33
            shape.box((x - 0.0025, y - 0.16, z - 0.0025), (x + 0.0025, y + 0.16, z + 0.0025), "yarn_wool", bevel=0)
        for x in (-0.6, 0.6):
            tube(shape, np.array([(x, y + 0.18, z), (x, 1.4, z * 0.7 + 0.03), (x, 1.56, 0.1)]), 0.005, "yarn_wool", 5)
    # Comb that beats the weft down
    shape.box((-0.86, 0.80, -0.2), (0.86, 0.86, -0.15), "oak", bevel=0.006)
    shape.box((-0.86, 1.02, -0.2), (0.86, 1.08, -0.15), "oak", bevel=0.006)
    for i in range(44):
        x = -0.83 + i * 1.66 / 43
        shape.box((x - 0.003, 0.86, -0.18), (x + 0.003, 1.02, -0.172), "oak", bevel=0)
    for i in range(48):
        x = -0.78 + i * 1.56 / 47
        shape.box((x - 0.0022, 0.924, -0.2), (x + 0.0022, 0.929, 0.52), "yarn_wool", bevel=0)
    # Finished part, over the front beam and down to the cloth beam below
    v, u = np.mgrid[0:1:14j, 0:1:9j]
    way = np.array([(-0.2, 0.93), (-0.3, 0.931), (-0.4, 0.93), (-0.5, 0.926), (-0.555, 0.912), (-0.585, 0.88), (-0.588, 0.84), (-0.575, 0.78), (-0.56, 0.7), (-0.545, 0.6), (-0.53, 0.5), (-0.515, 0.42), (-0.49, 0.36), (-0.44, 0.33)])
    points = np.dstack([(u - 0.5) * 1.56, way[(v * 13).round().astype(int), 1], way[(v * 13).round().astype(int), 0]])
    shape.grid(points[::-1], np.dstack([u, 0.55 - v * 0.42])[::-1], kind=1)
    shape.lathe((-0.88, 0.32, -0.42), [(0, 0.001), (0, 0.055), (1.76, 0.055), (1.76, 0.001)], "oak", 12, axis=0, meters=0.8)
    # Treadles, a bench in front stays free for the way. Shuttles with yarn lie on the carpet
    for x in (-0.18, 0.18):
        shape.box((x - 0.05, 0.06, -0.4), (x + 0.05, 0.09, 0.35), "old", tilt=-0.12)
    for x, z, turn, color in ((-0.4, -0.34, 0.3, "yarn_blue"), (0.35, -0.3, -0.2, "yarn_gold"), (0.05, -0.42, 0.1, "yarn_red")):
        shape.box((x - 0.13, 0.935, z - 0.02), (x + 0.13, 0.955, z + 0.02), "oak", turn=turn, bevel=0.006)
        shape.lathe((x - 0.05, 0.965, z), [(0, 0.004), (0.01, 0.018), (0.09, 0.018), (0.1, 0.004)], color, 8, axis=0, meters=0.1)
    shape.object("loom", [made, carpet])
    yield "loom"


TOWEL = (0.42, 0.62)
HEM = 0.014


def towel_material(folder):
    """One picture of the whole kitchen towel: photographed linen with two woven stripes and a sewn hem all around."""
    high = 1024
    wide = round(high * TOWEL[0] / TOWEL[1] / 4) * 4
    def photo(kind):
        # The photo shows 0.4 m and repeats
        image = np.asarray(Image.open(os.path.join(SOURCE, f"polyhaven-rough_linen-{kind}.jpg")).convert("RGB"), float)
        rows, columns = (np.arange(high) * TOWEL[1] / high / 0.4 * image.shape[0]).astype(int), (np.arange(wide) * TOWEL[0] / wide / 0.4 * image.shape[1]).astype(int)
        return image[rows % image.shape[0]][:, columns % image.shape[1]]
    grey = photo("diffuse").mean(2)
    grey = 1 + (grey / grey.mean() - 1) * 1.5
    y, x = (np.mgrid[0:high, 0:wide] + 0.5) * (TOWEL[1] / high)
    near, far = np.minimum(y, TOWEL[1] - y), np.minimum(np.minimum(x, TOWEL[0] - x), np.minimum(y, TOWEL[1] - y))
    color = np.empty((high, wide, 3))
    color[:] = (208, 201, 184)
    for low, broad in ((0.045, 0.014), (0.066, 0.004), (0.035, 0.004)):
        color[(near > low) & (near < low + broad)] = (58, 84, 128)
    # The hem lies double, its edge throws a small shadow, and the thread goes in and out next to it.
    step = np.clip(1 - np.abs(far - HEM) / 0.0012, 0, 1)
    along = np.where(np.minimum(x, TOWEL[0] - x) < near, y, x)
    stitch = (np.abs(far - HEM + 0.003) < 0.0006) & (along % 0.005 < 0.0032)
    tone = grey * (1 - 0.22 * step) * (1 + noise((high, wide), 90, 0.035)) * np.where(stitch, 1.12, 1)
    normal = (photo("nor_gl") - 127.5) * (0.8, 0.8, 1) + 127.5
    dy, dx = np.gradient(np.clip((HEM - far) / 0.0015, -1, 1))
    normal[..., 0] -= dx * 60
    normal[..., 1] += dy * 60
    orm = np.dstack([np.full((high, wide), 255.0), np.full((high, wide), 235.0), np.zeros((high, wide))])
    return textures("towel", *(Image.fromarray(p.clip(0, 255).astype("uint8")) for p in (color * tone[..., None], normal, orm)), 0.92, folder)


def towel_over_edge(shape):
    """Lies 0.29 m on the table, bends around its edge and falls in folds that open towards the bottom. 3 mm thick at the hem, 1.5 mm elsewhere."""
    bend, lying = 0.015, 0.29
    turn = bend * math.pi / 2
    def border(length, steps):
        return np.concatenate([[0, HEM * 0.9, HEM * 1.1], np.linspace(HEM * 1.1, length - HEM * 1.1, steps + 1)[1:-1], [length - HEM * 1.1, length - HEM * 0.9, length]])
    across = border(TOWEL[0], 24)
    long = np.unique(np.concatenate([border(TOWEL[1], 20), lying + np.linspace(0, turn, 5)]).round(5))
    x, way = np.meshgrid(across, long)
    u, angle, over = x / TOWEL[0], np.clip((way - lying) / bend, 0, math.pi / 2), np.clip(way - lying - turn, 0, None)
    share = over / over.max()
    fold = (np.sin(u * 13 + 1) + 0.45 * np.sin(u * 23 + 2.2)) * share ** 1.2 * 0.016
    y = np.where(way < lying, 0.0045 + 0.0025 * np.sin(u * 8 + way * 15), 0.0045 - bend * (1 - np.cos(angle)) - over) + np.where(way < lying, 0, 0.0025 * np.sin(u * 8 + lying * 15) * np.cos(angle))
    # The edge of the table is at -0.012, and no fold goes back into it.
    z = np.where(way < lying, lying - 0.012 - way, -0.012 - bend * np.sin(angle)) - fold - 0.010 * share
    middle = np.dstack([(u - 0.5) * TOWEL[0] * (1 - 0.05 * share), y, z])
    out = np.cross(np.gradient(middle, axis=1), np.gradient(middle, axis=0))
    out /= np.linalg.norm(out, axis=2, keepdims=True)
    far = np.minimum(np.minimum(x, TOWEL[0] - x), np.minimum(way, TOWEL[1] - way))
    thick = np.where(far < HEM, 0.003, 0.0015)[..., None]
    uvs = np.dstack([u, 1 - way / TOWEL[1]])
    upper, lower = middle + out * thick / 2, middle - out * thick / 2
    shape.grid(upper, uvs)
    shape.grid(lower[:, ::-1], uvs[:, ::-1])
    for a, b, uv in ((upper[0], lower[0], uvs[0]), (lower[-1], upper[-1], uvs[-1]), (lower[:, 0], upper[:, 0], uvs[:, 0]), (upper[:, -1], lower[:, -1], uvs[:, -1])):
        shape.grid(np.stack([b, a]), np.stack([uv, uv]))


def kitchen(folder):
    """Bread of a bakery: a row of loaves, a heap of rolls, a tray, plates and a string of garlic."""
    bpy.ops.wm.read_factory_settings(use_empty=True)

    def crust(size):
        y, x = np.mgrid[0:size, 0:size]
        spots = noise((size, size), 26, 0.5) + noise((size, size), 9, 0.25)
        color = np.array((176, 104, 44)) + np.clip(spots, -1, 1)[..., None] * np.array((34, 34, 24))
        flour = np.clip(noise((size, size), 14, 0.6) + rng.normal(0, 0.25, (size, size)) - 0.25, 0, 0.75)[..., None]
        return color * (1 - flour) + np.array((236, 222, 196)) * flour, noise((size, size), 5, 0.8), 0.8, 0

    def cut(size):
        return np.array((226, 188, 132)) * (1 + noise((size, size), 6, 0.07))[..., None], noise((size, size), 4, 1.0), 0.9, 0

    cells = {"crust": crust, "cut": cut, "old": OLD, "oak": OAK, "linen": linen((232, 226, 210), 3), "plate": plain((236, 234, 226), 0.2), "rim": plain((52, 84, 140), 0.2), "garlic": plain((232, 220, 206), 0.6), "straw": yarn_cell((190, 160, 100)), "iron": IRON}
    made = sheet_material("kitchen", cells, folder, 512)

    def loaf(shape, x, y, z, long, wide, high, turn, cuts=3):
        rows, columns = 11, 13
        points, uvs = np.empty((rows, columns, 3)), np.empty((rows, columns, 2))
        s, c = math.sin(turn), math.cos(turn)
        for r, t in enumerate(np.linspace(0, math.pi, rows)):
            for k, a in enumerate(np.linspace(0, 2 * math.pi, columns)):
                size = math.sin(t) ** 0.6
                p, up, q = -math.cos(t) * long / 2, math.sin(a) * size * high / 2, math.cos(a) * size * wide / 2
                up = max(up, -high * 0.36) + high * 0.36
                points[r, k] = (x + p * c + q * s, y + up, z - p * s + q * c)
                uvs[r, k] = shape.uv("crust", r / rows * 1.5 + x, k / columns * 1.5)
        shape.grid(points, uvs)
        for i in range(cuts):
            p = (i - (cuts - 1) / 2) * long / (cuts + 1.2)
            corners = []
            for dp, q, up in ((-0.03, -wide * 0.26, 0.76), (0.0, 0.0, 0.885), (0.03, wide * 0.26, 0.76), (0.018 + 0.012, 0.0, 0.885)):
                corners.append((x + (p + dp) * c + q * s, y + high * up, z - (p + dp) * s + q * c))
            uv = [shape.uv("cut", *t) for t in ((0, 0), (0.3, 0), (0.3, 0.3), (0, 0.3))]
            normal = np.cross(np.subtract(corners[1], corners[0]), np.subtract(corners[2], corners[0]))
            shape.face(corners if normal[1] > 0 else corners[::-1], uv)

    row = Shape(cells)
    for i in range(6):
        loaf(row, -0.5 + i * 0.2, 0, 0.01 * (i % 2), 0.36, 0.15, 0.13, math.pi / 2 + 0.1 * math.sin(i * 5))
    row.object("loaves", [made])
    heap = Shape(cells)
    for i in range(14):
        layer = 0 if i < 8 else 1 if i < 13 else 2
        a, far = i * 2.4, (0.15 if i < 6 else 0.05) if layer == 0 else 0.075 if layer == 1 else 0
        loaf(heap, math.cos(a) * far * 1.3, layer * 0.058, math.sin(a) * far, 0.115, 0.085, 0.07, a * 1.7, 1)
    heap.object("rolls", [made])
    tray = Shape(cells)
    tray.box((-0.45, 0, -0.27), (0.45, 0.018, 0.27), "old", meters=1.0)
    for z in (-0.27, 0.25):
        tray.box((-0.45, 0.018, z), (0.45, 0.05, z + 0.02), "old", bevel=0.003)
    for i in range(3):
        for k in range(2):
            loaf(tray, -0.29 + i * 0.29, 0.018, -0.12 + k * 0.24, 0.24, 0.2, 0.13, 0.4 * i + k, 2)
    tray.object("tray", [made])
    plates = Shape(cells)
    for i in range(6):
        y = i * 0.013
        plates.lathe((0.004 * (i % 3), y, 0.003 * (i % 2)), [(0, 0.001), (0, 0.07), (0.016, 0.125), (0.02, 0.126), (0.008, 0.072), (0.006, 0.001)], "plate", 18)
        plates.lathe((0.004 * (i % 3), y, 0.003 * (i % 2)), [(0.0165, 0.1235), (0.0205, 0.1268)], "rim", 18)
    plates.object("plates", [made])
    garlic = Shape(cells)
    tube(garlic, np.array([(0, 0, -0.02), (0.01, -0.2, -0.03), (0, -0.55, -0.03)]), 0.012, "straw", 6)
    for i in range(12):
        a, y = i * 1.9, -0.1 - i * 0.038
        garlic.lathe((math.cos(a) * 0.035, y, -0.045 - abs(math.sin(a)) * 0.025), [(-0.022, 0.001), (-0.018, 0.018), (0, 0.027), (0.016, 0.018), (0.034, 0.003)], "garlic", 8, meters=0.1)
    garlic.object("garlic", [made])
    cloth = Shape(cells)
    towel_over_edge(cloth)
    cloth.object("towel", [towel_material(folder)])
    yield "kitchen"


def church(folder):
    """Bench of 2.0 m, altar of 1.2 x 1.1 x 1.2 m, stand with candles, flowers, crucifix, board with hymns."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cells = {"dark": DARK, "oak": OAK, "stone": stone((206, 196, 178), 0.55), "marble": stone((186, 150, 132), 0.25), "linen": linen((240, 236, 226), 3), "lace": lace, "brass": BRASS, "iron": IRON, "wax": WAX,
             "red": plain((150, 14, 12), 0.15), "leaf": plain((62, 92, 44), 0.6), "petal": plain((240, 232, 226), 0.6), "rose": plain((196, 74, 84), 0.6), "wine": linen((112, 26, 34), 3), "old": OLD}
    made, flame, glowing = sheet_material("church", cells, folder), shining("shine", (1.0, 0.72, 0.38)), shining("ember", (0.75, 0.07, 0.03))
    bench = Shape(cells)
    # Seen from the side: a foot, a curved back, an arm that rolls in
    outline = [(-0.25, 0), (-0.25, 0.07), (-0.215, 0.11), (-0.205, 0.40), (-0.235, 0.46), (-0.245, 0.56), (-0.21, 0.63), (-0.15, 0.645), (-0.09, 0.62), (-0.03, 0.60), (0.05, 0.62), (0.11, 0.70), (0.145, 0.82), (0.165, 0.92), (0.20, 0.955), (0.235, 0.945), (0.25, 0.91), (0.24, 0.80), (0.215, 0.60), (0.20, 0.40), (0.215, 0.11), (0.25, 0.07), (0.25, 0)]
    for x in (-1.0, 0.955):
        bench.prism(outline[::-1], x, x + 0.045, "dark")
        s = -1 if x < 0 else 1
        face = x if x < 0 else x + 0.045
        bench.box((min(face, face + s * 0.012), 0.16, -0.14), (max(face, face + s * 0.012), 0.36, 0.14), "dark", bevel=0.008)
    for i in range(3):
        z = -0.2 + i * 0.125
        bench.box((-0.955, 0.425 - 0.004 * i, z), (0.955, 0.455 - 0.004 * i, z + 0.122), "dark", bevel=0.005)
    bench.box((-0.955, 0.33, -0.17), (0.955, 0.425, -0.145), "dark")
    for i in range(3):
        bench.box((-0.955, 0.47 + i * 0.13, 0.16 + 0.014 * i), (0.955, 0.597 + i * 0.13, 0.182 + 0.014 * i), "dark", bevel=0.004, tilt=0.1)
    bench.box((-0.965, 0.865, 0.165), (0.965, 0.905, 0.235), "dark", bevel=0.01)
    bench.box((-0.955, 0.04, 0.17), (0.955, 0.42, 0.192), "dark")
    # Kneeler for the bench behind, and a shelf with books
    bench.box((-0.9, 0.68, 0.205), (0.9, 0.7, 0.245), "dark", bevel=0.004)
    for x, turn in ((-0.62, 0.06), (-0.1, -0.05), (0.48, 0.1)):
        bench.box((x - 0.06, 0.4555, -0.12), (x + 0.06, 0.478, 0.05), "wine", bevel=0.003, turn=turn)
        bench.box((x - 0.056, 0.459, -0.124), (x + 0.058, 0.475, 0.04), "wax", bevel=0.001, turn=turn)
    bench.object("bench", [made])

    altar = Shape(cells)
    altar.box((-0.6, 0, -0.6), (0.6, 0.1, 0.6), "stone", bevel=0.015)
    altar.box((-0.56, 0.1, -0.56), (0.56, 0.15, 0.56), "stone", bevel=0.022)
    altar.box((-0.5, 0.15, -0.5), (0.5, 0.94, 0.5), "stone", bevel=0.01, meters=1.2)
    for sx in (-1, 1):
        for sz in (-1, 1):
            altar.lathe((sx * 0.5, 0.15, sz * 0.5), [(0, 0.075), (0.04, 0.078), (0.06, 0.058), (0.08, 0.052), (0.66, 0.047), (0.68, 0.058), (0.7, 0.056), (0.74, 0.08), (0.79, 0.082)], "marble", 14)
    for turn in range(4):
        a = turn * math.pi / 2
        # Panel of colored marble with a frame on every side
        altar.box((-0.36, 0.25, -0.512), (0.36, 0.84, -0.49), "marble", bevel=0.004, turn=a, about=(0, 0.55, 0), meters=1.0)
        for low, high in (((-0.4, 0.21), (0.4, 0.25)), ((-0.4, 0.84), (0.4, 0.88)), ((-0.4, 0.25), (-0.36, 0.84)), ((0.36, 0.25), (0.4, 0.84))):
            altar.box((*low, -0.525), (*high, -0.49), "stone", bevel=0.007, turn=a, about=(0, 0.55, 0))
        for low, high in (((-0.03, 0.33), (0.03, 0.77)), ((-0.14, 0.58), (0.14, 0.64))):
            altar.box((*low, -0.53), (*high, -0.505), "brass", bevel=0.005, turn=a, about=(0, 0.55, 0))
    altar.box((-0.58, 0.94, -0.58), (0.58, 0.985, 0.58), "stone", bevel=0.018)
    altar.box((-0.62, 0.985, -0.62), (0.62, 1.09, 0.62), "marble", bevel=0.018, meters=1.0)
    # Linen over the top that hangs down in folds at two sides, with an embroidered edge
    rows = 9
    columns = 31
    for sign in (-1, 1):
        v, u = np.mgrid[0:1:rows * 1j, 0:1:columns * 1j]
        fold = 0.012 + 0.02 * v * (0.5 + 0.5 * np.sin(u * 24 + sign)) + 0.006 * np.sin(u * 51) * v
        scallop = 0.014 * np.abs(np.sin(u * math.pi * 12)) * (v > 0.99)
        points = np.dstack([(u - 0.5) * 1.02 * -sign, 1.094 - v * 0.42 - scallop, sign * (0.62 + fold)])
        uvs = np.array([[altar.uv("linen", b * 1.6, a * 0.7) for b in u[r]] if v[r, 0] < 0.68 else [altar.uv("lace", b * 1.9, (a - 0.68) / 0.34) for b in u[r]] for r, a in enumerate(v[:, 0])])
        # The embroidery needs its own row, where its picture begins
        cut = int(np.argmax(v[:, 0] >= 0.68))
        band = np.array([[altar.uv("lace", b * 1.9, 0.02) for b in u[0]]])
        altar.grid(points[:cut + 1][::-1], np.array([[altar.uv("linen", b * 1.6, a * 0.7) for b in u[0]] for a in v[:cut + 1, 0]])[::-1])
        altar.grid(points[cut:][::-1], np.concatenate([band, uvs[cut + 1:]])[::-1])
    top_v, top_u = np.mgrid[0:1:9j, 0:1:9j]
    altar.grid(np.dstack([(top_u - 0.5) * 1.02, 1.096 + 0.002 * np.sin(top_u * 9) * np.sin(top_v * 7), (0.5 - top_v) * 1.27]), np.array([[altar.uv("linen", a * 1.6, b * 1.6) for a, b in zip(p, q)] for p, q in zip(top_u, top_v)]))
    altar.object("altar", [made])

    plinth = Shape(cells)
    plinth.box((-0.4, 0, -0.4), (0.4, 0.12, 0.4), "stone", bevel=0.02)
    plinth.box((-0.34, 0.12, -0.34), (0.34, 0.68, 0.34), "marble", bevel=0.012, meters=1.0)
    plinth.box((-0.37, 0.68, -0.37), (0.37, 0.73, 0.37), "stone", bevel=0.015)
    plinth.box((-0.4, 0.73, -0.4), (0.4, 0.8, 0.4), "stone", bevel=0.015)
    plinth.object("plinth", [made])

    # Book on its rest, looks towards the priest's side; missal ribbons
    book = Shape(cells)
    book.box((-0.17, 0, -0.12), (0.17, 0.03, 0.12), "dark")
    for s in (-1, 1):
        pages_u = np.linspace(0, 1, 7)
        arch = 0.055 + 0.022 * np.sin(np.clip(pages_u * 1.25, 0, 1) * math.pi) + 0.004
        points = np.array([[(s * p * 0.19, h + 0.35 * (z + 0.13), z) for p, h in zip(pages_u, arch)] for z in (-0.13, 0.13)])
        uv = np.array([[book.uv("wax", p * 0.8, t) for p in pages_u] for t in (0, 1)])
        book.grid(points if s < 0 else points[::-1], uv if s < 0 else uv[::-1])
        book.box((min(0, s * 0.2), 0.03, -0.138), (max(0, s * 0.2), 0.05, 0.138), "wine", about=(0, 0.04, -0.13), tilt=-0.337)
        for i in range(15):
            # Lines of text
            z = -0.1 + i * 0.0135
            for a, b in ((0.03, 0.095), (0.099, 0.16)):
                h = max(np.interp(a / 0.19, pages_u, arch), np.interp(b / 0.19, pages_u, arch)) + 0.35 * (z + 0.13) + 0.0012
                x0, x1 = sorted((s * a, s * b))
                h0, h1 = (np.interp(abs(x) / 0.19, pages_u, arch) + 0.35 * (z + 0.13) + 0.0014 for x in (x0, x1))
                book.face([(x0, h0, z), (x0, h0 + 0.0014, z + 0.004), (x1, h1 + 0.0014, z + 0.004), (x1, h1, z)], [book.uv("iron" if (i or a > 0.05) else "red", *t) for t in ((0, 0), (0, 0.1), (0.5, 0.1), (0.5, 0))])
    book.object("book", [made])

    # Iron stand with rows of small candles, 0.9 m wide, against a wall
    stand = Shape(cells)
    for x in (-0.42, 0.42):
        tube(stand, np.array([(x, 0.0, -0.32), (x, 0.03, -0.3), (x, 0.7, -0.28), (x, 1.12, -0.03)]), 0.012, "iron", 7)
        tube(stand, np.array([(x, 0.0, -0.04), (x, 1.12, -0.03)]), 0.012, "iron", 7)
    for y in (0.12, 0.6):
        stand.box((-0.42, y, -0.31), (0.42, y + 0.02, -0.29), "iron", bevel=0.003)
    for row in range(4):
        y, z = 0.74 + row * 0.1, -0.3 + row * 0.075
        stand.box((-0.45, y, z - 0.035), (0.45, y + 0.012, z + 0.035), "iron", bevel=0.003)
        for i in range(8):
            x = -0.385 + i * 0.11
            if (row * 5 + i * 3) % 11 == 0:
                continue
            lit = (row * 3 + i * 5) % 7 > 1
            low = y + 0.012
            stand.lathe((x, low, z), [(0, 0.001), (0, 0.02), (0.045, 0.025), (0.046, 0.022), (0.03, 0.02), (0.03, 0.001)], None if lit and i % 3 else "red" if i % 3 else "wax", 9, kind=2 if lit and i % 3 else 0)
            if lit:
                stand.lathe((x, low + 0.034, z), [(0, 0.001), (0.007, 0.006), (0.028, 0.001)], None, 5, kind=1)
    stand.box((-0.12, 0.28, -0.36), (0.12, 0.44, -0.26), "iron", bevel=0.006)
    stand.box((-0.04, 0.441, -0.315), (0.04, 0.443, -0.305), "dark", bevel=0)
    stand.object("candles", [made, flame, glowing])

    # Flowers for a vase: stems with leaves, white and red blossoms
    flowers = Shape(cells)
    for i in range(17):
        angle, lean, high = i * 2.4, 0.05 + 0.13 * ((i * 7) % 10) / 10, 0.26 + 0.14 * ((i * 3) % 7) / 7
        end = np.array((math.cos(angle) * lean, high, math.sin(angle) * lean))
        tube(flowers, np.array([(0, 0, 0), end * (0.35, 0.5, 0.35), end]), 0.0028, "leaf", 4)
        for k in range(3):
            a = angle + k * 2.1
            root, way = end * (0.7, 0.55 + 0.12 * k, 0.7), np.array((math.cos(a), 0.45, math.sin(a))) * 0.075
            side = np.array((-math.sin(a), 0, math.cos(a))) * 0.016
            corners = [root, root + way * 0.5 + side, root + way, root + way * 0.5 - side]
            uv = [flowers.uv("leaf", *t) for t in ((0, 0), (0.5, 0.5), (1, 0), (0.5, 0))]
            flowers.face(corners, uv)
            flowers.face(corners[::-1], uv[::-1])
        size = 0.026 + 0.008 * (i % 3)
        for ring, (count, open_, up) in enumerate(((7, 1.0, 0.25), (6, 0.68, 0.7), (4, 0.36, 1.0))):
            for k in range(count):
                a = 2 * math.pi * (k + ring * 0.5) / count
                out, across = np.array((math.cos(a), 0, math.sin(a))), np.array((-math.sin(a), 0, math.cos(a)))
                tip = end + out * size * open_ + np.array((0, size * up, 0))
                middle = end + out * size * open_ * 0.62 + np.array((0, size * up * 0.35, 0))
                corners = [end, middle + across * size * 0.42, tip, middle - across * size * 0.42]
                uv = [flowers.uv("rose" if i % 3 == 0 else "petal", *t) for t in ((0, 0), (0.6, 0), (1, 1), (0, 0.6))]
                flowers.face(corners, uv, smooth=True)
                flowers.face(corners[::-1], uv[::-1], smooth=True)
    flowers.object("flowers", [made])

    # Crucifix on the wall, 1.2 m
    cross = Shape(cells)
    cross.box((-0.045, 0, -0.045), (0.045, 1.2, 0), "dark", bevel=0.01)
    cross.box((-0.36, 0.76, -0.05), (0.36, 0.85, -0.004), "dark", bevel=0.01)
    for x, y in ((0, 0.02), (0, 1.18), (-0.36, 0.805), (0.36, 0.805)):
        cross.lathe((x, y, -0.055), [(0, 0.001), (0, 0.03), (0.05, 0.05), (0.055, 0.02)], "brass", 12, axis=2)
    # Figure in bronze, only hinted at
    tube(cross, np.array([(-0.31, 0.83, -0.075), (-0.16, 0.77, -0.085), (-0.05, 0.75, -0.09), (0.05, 0.75, -0.09), (0.16, 0.77, -0.085), (0.31, 0.83, -0.075)]), 0.016, "brass", 7)
    cross.lathe((0.012, 0.44, -0.085), [(0, 0.03), (0.03, 0.046), (0.1, 0.038), (0.16, 0.042), (0.24, 0.056), (0.31, 0.05), (0.335, 0.018), (0.36, 0.016)], "brass", 10)
    cross.lathe((0.03, 0.79, -0.095), [(0, 0.012), (0.02, 0.03), (0.055, 0.034), (0.085, 0.018), (0.09, 0.001)], "brass", 9)
    for s in (-1, 1):
        tube(cross, np.array([(s * 0.022, 0.47, -0.085), (s * 0.028 + 0.015, 0.33, -0.105), (s * 0.012, 0.17, -0.075), (s * 0.006, 0.11, -0.085)]), 0.021, "brass", 7)
    cross.object("cross", [made])
    yield "church"


def main():
    global SOURCE, OUT
    SOURCE, OUT = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    target = os.path.join(OUT, "assets", "rooms")
    os.makedirs(target, exist_ok=True)
    for builder in (carpets, fabrics, loom, kitchen, church):
        if len(sys.argv) > 3 and builder.__name__ not in sys.argv[3:]:
            continue
        with tempfile.TemporaryDirectory() as folder:
            for name in builder(folder):
                path = os.path.join(target, f"{name}.glb")
                bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, export_image_format="AUTO")
                print(f"{name}: {os.path.getsize(path) // 1024} KB", flush=True)


if __name__ == "__main__":
    main()
