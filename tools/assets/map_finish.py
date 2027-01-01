"""Last steps for the model of a map: finer meshes, slightly uneven lines, traces of weather, and soft light in all corners.

Everything works on the parts that the scripts of the maps have collected, so all maps get the same treatment.
"""
import math

import numpy as np

import map_kit as kit
from geometry import linear, quads, unit
from map_kit import mesh
from plants import far_trees, tuft  # noqa: F401

PAINTED = ("decals", "markings", "wear", "scars")
PLAIN = ("pane", "lamp", "glow", "led", "monitor", "water")
SOFT = ("leaves", "fronds", "wire")
# Places spread over a triangle, as shares of its corners. A corner of a large one may be all that can be seen.
COVER = [np.array((a, b, 6 - a - b)) / 6 * 0.94 + 0.02 for a in range(7) for b in range(7 - a)]


# ---------- Finer and less straight ----------

def refine(large=0.7, narrow=2.2, groups=("map",), skip=PLAIN + SOFT):
    """Cuts all edges that are longer than the limit in half until none is left. Neighbours inside of a part stay connected.

    Walls and floors need many corners for soft light and stains, beams and frames only a few. What is "fine" is cut like a wall:
    warp() would tear a narrow rim from the large surface beside it if their common edge had fewer corners on one side.
    """
    for piece in mesh.pieces:
        if piece["group"] not in groups or piece["material"] in skip or piece.get("coarse"):
            continue
        extent = np.sort(np.ptp(piece["positions"], axis=0))
        limit = large if extent[1] > 0.6 or piece.get("fine") else narrow
        for _ in range(8):
            faces, positions = piece["faces"], piece["positions"]
            edges = np.sort(np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]]), axis=1)
            unique, number = np.unique(edges, axis=0, return_inverse=True)
            number = number.reshape(-1)
            long = np.linalg.norm(positions[unique[:, 0]] - positions[unique[:, 1]], axis=1) > limit
            if not long.any():
                break
            fresh = np.full(len(unique), -1)
            fresh[long] = len(positions) + np.arange(long.sum())
            ends = unique[long]
            for key in ("positions", "normals", "tint", "uv", "alpha"):
                if piece[key] is not None:
                    piece[key] = np.concatenate([piece[key], (piece[key][ends[:, 0]] + piece[key][ends[:, 1]]) / 2])
            count = len(faces)
            middle = np.stack([fresh[number[:count]], fresh[number[count:2 * count]], fresh[number[2 * count:]]], 1)
            result = []
            for pattern in range(8):
                chosen = np.all((middle >= 0) == np.array([pattern & 1, pattern >> 1 & 1, pattern >> 2 & 1], dtype=bool), axis=1)
                if not chosen.any():
                    continue
                a, b, c = faces[chosen].T
                ab, bc, ca = middle[chosen].T
                parts = {0: [(a, b, c)], 1: [(a, ab, c), (ab, b, c)], 2: [(a, b, bc), (a, bc, c)], 4: [(a, b, ca), (b, c, ca)],
                         3: [(ab, b, bc), (a, ab, bc), (a, bc, c)], 6: [(bc, c, ca), (a, b, bc), (a, bc, ca)], 5: [(a, ab, ca), (ab, b, c), (ab, c, ca)],
                         7: [(a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)]}[pattern]
                result += [np.stack(part, 1) for part in parts]
            piece["faces"] = np.concatenate(result)


def bounds(things):
    """Lower and upper corners of the crates and the like that an explosion throws away, see things.py."""
    middle, half = (np.array([thing[key] for thing in things], dtype=float).reshape(-1, 3) for key in ("center", "size"))
    return middle - half / 2, middle + half / 2


def owners(corners, normal, material, low, high, spare=0.08, skin=0.016):
    """For every triangle the number of the thing that it goes along with, or -1. The same rule as in ThingCutter.cs.

    What looks towards a thing from beside or below is the wall or the ground that it stands at, and that stays."""
    least, most, owner = corners.min(1), corners.max(1), np.full(len(corners), -1)
    for i, (a, b) in enumerate(zip(low, high)):
        inside = (least >= a - spare).all(1) & (most <= b + spare).all(1)
        rest = ((normal < -0.5) & (least > b - skin)) | ((normal > 0.5) & (most < a + skin))
        rest[:, 1] = (normal[:, 1] > 0.5) & (most[:, 1] < a[1] + skin)
        # Plants and tarpaulins look everywhere.
        rest &= material not in SOFT + ("cloth",)
        owner[inside & ~rest.any(1)] = i
    return owner


def cull(boxes, groups=("map",), things=()):
    """Takes away what lies inside of walls and below houses. Nobody will ever see it.

    things: crates that can fly away. They hide nothing but what is inside of themselves, otherwise there would be a hole behind them."""
    solid = [b for b in boxes if b[2] not in ("border", "canopy", "bench", "round", "rim")]
    lows, highs = np.array([b[0] for b in solid]), np.array([b[1] for b in solid])
    thing_low, thing_high = bounds(things)
    moves = np.full(len(solid), -1)
    for i, (a, b) in enumerate(zip(thing_low, thing_high)):
        moves[((lows >= a - 0.011) & (highs <= b + 0.011)).all(1)] = i
    # Two bodies that touch hide each other's sides, and nobody sees what is deep inside. In between lie parts that stand back a
    # little behind their box, such as boards of a fence, and those can be seen.
    least = np.minimum(0.03, (highs - lows).min(1) * 0.25)
    before = mesh.triangle_count()
    for piece in mesh.pieces:
        # The uneven surface of hedges lies partly behind their box.
        if piece["group"] not in groups or piece["material"] in PLAIN + SOFT + ("base:grass",) or piece.get("keep"):
            continue
        faces, corners = piece["faces"], piece["positions"][piece["faces"]]
        normal = piece["normals"][faces].mean(1)
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
        hidden = np.ones(len(faces), dtype=bool)
        owner = owners(corners, normal, piece["material"], thing_low, thing_high)
        low, high = corners.min((0, 1)) - 0.1, corners.max((0, 1)) + 0.1
        near = ((lows < high) & (highs > low)).all(1)
        if not near.any():
            continue
        for share in COVER:
            # Many places of the triangle, a little inside of its edges and seen from just in front of it
            point = np.einsum("k,ikj->ij", share, corners) + normal * 0.035
            above, below = point[:, None] - lows[near][None], highs[near][None] - point[:, None]
            # What faces up may lie right at the lower side of a box: the ground under a wall.
            above[..., 1] = np.where((normal[:, 1:2] > 0.5) & (above[..., 1] > -0.1), 9, above[..., 1])
            depth = np.minimum(above, below).min(2)
            # The way out of the box straight ahead. Where it is short, the triangle is a side that stands back in its own box and can
            # be seen, not one that touches the next body.
            ahead = np.where(normal[:, None] > 0, highs[near][None] - point[:, None], point[:, None] - lows[near][None])
            leave = np.where(np.abs(normal[:, None]) > 0.5, ahead, 9).min(2)
            # A crate closes its own bottom when it flies, see ThingCutter.cs, so what it stands on may hide that.
            counts = (moves[near][None] == owner[:, None]) | ((moves[near][None] < 0) & (normal[:, 1:2] < -0.5))
            inside = ((((depth > least[near]) & (depth < 0.05) & (leave > 0.1)) | (depth > 0.16)) & counts).any(1)
            hidden &= inside
        if hidden.any():
            keep = faces[~hidden]
            used, fresh = np.unique(keep, return_inverse=True)
            piece["faces"] = fresh.reshape(-1, 3)
            for key in ("positions", "normals", "tint", "uv", "alpha"):
                if piece[key] is not None:
                    piece[key] = piece[key][used]
    mesh.pieces = [p for p in mesh.pieces if len(p["faces"])]
    print(f"   {before - mesh.triangle_count()} hidden triangles taken away")


def apart(gap=0.012, close=0.005, reach=0.02, step=0.3, groups=("map",)):
    """Two surfaces in the same place flicker, and after warp() they cut through each other in ragged pieces. One of them comes forward.

    That is the one that already lies a little in front, otherwise the smaller one. Painted pictures on it come along."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    flat = PAINTED + SOFT + ("water", "pane", "cloth", "far", "weeds")
    pieces = [p for p in mesh.pieces if p["group"] in groups and p["material"] not in flat]
    planes, rows = {}, []
    for number, piece in enumerate(pieces):
        corners = piece["positions"][piece["faces"]]
        cross = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
        size = np.linalg.norm(cross, axis=1)
        for axis in range(3):
            level = np.ptp(corners[:, :, axis], axis=1) < 1e-4
            for side in (-1, 1):
                chosen = np.flatnonzero(level & (size > 1e-6) & (cross[:, axis] * side > 0))
                place = np.round(corners[chosen, 0, axis], 4)
                for value in np.unique(place):
                    own = chosen[place == value]
                    key = len(planes)
                    planes[key] = [number, axis, side, float(value), size[own].sum() / 2, piece["tint"][piece["faces"][own]].mean((0, 1))]
                    rows.append((np.full(len(own), key), corners[own], size[own] / 2))
    key, corners, size = (np.concatenate([row[i] for row in rows]) for i in range(3))
    tree = BVHTree.FromPolygons(corners.reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist())
    # Places spread evenly over all of them
    random = np.random.default_rng(3)
    owner = np.repeat(np.arange(len(corners)), np.floor(size / step ** 2 + random.random(len(size))).astype(int))
    a, b = random.random((2, len(owner)))
    a, b = np.where(a + b > 1, 1 - a, a), np.where(a + b > 1, 1 - b, b)
    c = corners[owner]
    points = c[:, 0] + (c[:, 1] - c[:, 0]) * a[:, None] + (c[:, 2] - c[:, 0]) * b[:, None]
    partners = {}
    for mine, point in zip(key[owner], points):
        number, axis, side, _, _, tint = planes[mine]
        way = np.zeros(3)
        way[axis] = -side
        start, left = Vector(point - way * reach), 2 * reach
        for _ in range(8):
            hit, _, index, distance = tree.ray_cast(start, Vector(way), left)
            if index is None:
                break
            other = planes[key[index]]
            differs = pieces[number]["material"] != pieces[other[0]]["material"] or np.abs(tint - other[5]).max() > 0.1 * max(tint.max(), other[5].max())
            if other[0] != number and other[1:3] == [axis, side] and differs:
                for p, q in ((mine, int(key[index])), (int(key[index]), mine)):
                    found = partners.setdefault(p, {})
                    found[q] = found.get(q, 0) + 1
            start, left = hit + Vector(way) * 1e-5, left - distance - 1e-5
    # What looks the same and lies in one plane, such as the sides of all steps of a staircase, counts as one
    alike = {k: (pieces[plane[0]]["material"], *np.round(plane[5], 2), *plane[1:4]) for k, plane in planes.items()}
    area = {}
    for k, plane in planes.items():
        area[alike[k]] = area.get(alike[k], 0) + plane[4]
    final, moved = {}, 0
    pictures = [p for p in mesh.pieces if p["group"] in groups and p["material"] in PAINTED and not p.get("cling")]
    for mine in sorted(partners, key=lambda k: (round(planes[k][3] * planes[k][2] / 0.001), -area[alike[k]], alike[k], k)):
        number, axis, side, value, _, _ = planes[mine]
        # What already lies in front by more than that keeps its distance. Panes of light stay straight in warp(), so they need more.
        room = {q: 0.03 if {pieces[number]["material"], pieces[planes[q][0]]["material"]} & set(PLAIN) else gap for q in partners[mine]}
        out = max([value * side] + [final[q] + (room[q] if value * side - planes[q][3] * side < close else min(room[q], value * side - planes[q][3] * side))
                                    for q, count in partners[mine].items() if q in final and count > 1])
        final[mine], shift = out, out - value * side
        if shift < 1e-4:
            continue
        moved += 1
        spot = pieces[number]["positions"]
        own = np.abs(spot[:, axis] - value) < 2e-4
        low, high = spot[own].min(0) - 0.01, spot[own].max(0) + 0.01
        spot[own, axis] += side * shift
        low[axis], high[axis] = value - 0.001 if side > 0 else value - 0.016, value + 0.016 if side > 0 else value + 0.001
        for picture in pictures:
            on = ((picture["positions"] > low) & (picture["positions"] < high)).all(1) & (picture["normals"][:, axis] * side > 0.7)
            picture["positions"][on, axis] += side * shift
    print(f"   {moved} surfaces that lay in another one brought forward")


def drop_empty():
    """Takes away triangles without any area. Round bodies have them at their poles, and nobody ever sees them."""
    before = mesh.triangle_count()
    for piece in mesh.pieces:
        corners = piece["positions"][piece["faces"]]
        piece["faces"] = piece["faces"][np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1) > 1e-9]
    mesh.pieces = [p for p in mesh.pieces if len(p["faces"])]
    print(f"   {before - mesh.triangle_count()} empty triangles taken away")


def warp(amount=0.02, size=4.5, high=0.03, groups=("map",), skip=PLAIN):
    """Nothing in reality is exactly straight. All parts follow the same soft field, so nothing comes apart."""
    for piece in mesh.pieces:
        if piece["group"] not in groups or piece["material"] in skip:
            continue
        p = piece["positions"]
        up = np.clip((p[:, 1:2] - 2.4) / 2.5, 0, 1)
        move = np.stack([kit.soft_noise(p, size, 41), 0.55 * kit.soft_noise(p, size * 0.8, 42), kit.soft_noise(p, size, 43)], 1)
        fine = np.stack([kit.soft_noise(p, 1.3, 44), 0.6 * kit.soft_noise(p, 1.2, 45), kit.soft_noise(p, 1.3, 46)], 1)
        piece["positions"] = p + move * (amount + high * up) * 1.6 + fine * (0.22 * amount + 0.35 * high * up)


def cling(out=0.004, reach=0.12):
    """Lays the pictures at corners onto the walls again. warp() moves both, but in between their corners a wall has other bends, and
    what stands out beyond it frays against the sky. What finds no wall behind it is taken away."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    pictures = [p for p in mesh.pieces if p.get("cling")]
    if not pictures:
        return
    flat = PLAIN + SOFT + ("decals", "markings", "wear", "scars", "weeds", "far", "cloth", "window")
    walls = [p for p in mesh.pieces if p["group"] == "map" and p["material"] not in flat]
    starts = np.cumsum([0] + [len(p["positions"]) for p in walls])
    tree = BVHTree.FromPolygons(np.concatenate([p["positions"] for p in walls]).tolist(), np.concatenate([p["faces"] + s for p, s in zip(walls, starts)]).tolist())
    lost = 0
    for piece in pictures:
        found = np.zeros(len(piece["positions"]), dtype=bool)
        for i, (point, normal) in enumerate(zip(piece["positions"], piece["normals"])):
            hit = tree.ray_cast(Vector(point + normal * reach / 2), Vector(-normal), reach)
            if hit[0] is None:
                # Right at the end of a wall the ray may just miss it.
                hit = tree.find_nearest(Vector(point), 0.05)
            if hit[0] is not None:
                piece["positions"][i], found[i] = np.array(hit[0]) + normal * out, True
        good = found[piece["faces"]].all(1)
        lost += int((~good).sum())
        piece["faces"] = piece["faces"][good]
    mesh.pieces = [p for p in mesh.pieces if len(p["faces"])]
    print(f"   {len(pictures)} pictures at corners laid onto their walls, {lost} triangles without a wall taken away")


# ---------- Light ----------

def bake(samples=96, dark=0.42, power=0.7):
    """Light of an even sky with everything it bounces off, kept in the colors of the corners.

    The engine already knows from which side a surface looks at the sky, so only what stands in the way counts here.
    """
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine, scene.cycles.device, scene.cycles.samples = "CYCLES", "CPU", samples
    scene.cycles.max_bounces, scene.cycles.diffuse_bounces, scene.cycles.use_adaptive_sampling = 3, 3, False
    scene.world = bpy.data.worlds.new("sky")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    scene.render.bake.target = "VERTEX_COLORS"
    material = bpy.data.materials.new("bounce")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    shader, output, tint = nodes.new("ShaderNodeBsdfDiffuse"), nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeAttribute")
    tint.attribute_name = "tint"
    links.new(tint.outputs[0], shader.inputs[0])
    links.new(shader.outputs[0], output.inputs[0])

    def build(name, pieces):
        data = bpy.data.meshes.new(name)
        offsets = np.cumsum([0] + [len(p["positions"]) for p in pieces])
        positions = np.concatenate([p["positions"] for p in pieces]).astype(np.float32)
        faces = np.concatenate([p["faces"] + o for p, o in zip(pieces, offsets)]).astype(np.int32)
        data.vertices.add(len(positions))
        data.vertices.foreach_set("co", positions.ravel())
        data.loops.add(faces.size)
        data.loops.foreach_set("vertex_index", faces.ravel())
        data.polygons.add(len(faces))
        data.polygons.foreach_set("loop_start", np.arange(len(faces), dtype=np.int32) * 3)
        data.update()
        color = np.ones((len(positions), 4), np.float32)
        color[:, :3] = np.concatenate([p["tint"] for p in pieces]) * 0.5
        data.attributes.new("tint", "FLOAT_COLOR", "POINT").data.foreach_set("color", color.ravel())
        data.color_attributes.new("light", "FLOAT_COLOR", "POINT")
        data.color_attributes.active_color = data.color_attributes["light"]
        normals = np.concatenate([p["normals"] for p in pieces])
        normals /= np.linalg.norm(normals, axis=1, keepdims=True)
        data.normals_split_custom_set_from_vertices(normals.tolist())
        data.materials.append(material)
        item = bpy.data.objects.new(name, data)
        scene.collection.objects.link(item)
        return item, offsets, normals

    solid = [p for p in mesh.pieces if p["material"] not in PAINTED + PLAIN + SOFT]
    painted = [p for p in mesh.pieces if p["material"] in PAINTED]
    for name, pieces in (("solid", solid), ("painted", painted)):
        if not pieces:
            continue
        item, offsets, normals = build(name, pieces)
        if name == "painted":
            for kind in ("camera", "diffuse", "glossy", "transmission", "volume_scatter", "shadow"):
                setattr(item, f"visible_{kind}", False)
        for other in scene.objects:
            other.select_set(other == item)
        bpy.context.view_layer.objects.active = item
        bpy.ops.object.bake(type="DIFFUSE", pass_filter={"DIRECT", "INDIRECT"})
        light = np.empty(len(item.data.vertices) * 4, np.float32)
        item.data.color_attributes["light"].data.foreach_get("color", light)
        light = light.reshape(-1, 4)[:, :3].astype(float)
        # What a free surface of this direction would get, with some light from the ground
        free = (1 + normals[:, 1:2]) / 2 + (1 - normals[:, 1:2]) / 2 * 0.36
        share = np.clip(light / free, 0, 1.15)
        # The bounce may color, but not more than a little.
        grey = share.mean(1, keepdims=True)
        share = np.clip(grey + (share - grey) * 0.7, 0, 1)
        value = dark + (1 - dark) * share ** power
        for piece, a, b in zip(pieces, offsets, offsets[1:]):
            piece["tint"] = piece["tint"] * value[a:b]


# ---------- Traces of weather ----------

class Weather:
    """Finds the edges of a map where walls meet the ground and where corners stand free, and puts traces of time there.

    boxes: (low, high, kind). ground: height of the ground at (x, z), or None if everything stands at 0.
    """

    OPEN = ("border", "ground", "stairs", "canopy", "bench", "round", "floor")

    def __init__(self, boxes, size, seed=7):
        self.boxes = [b for b in boxes if b[2] != "border"]
        self.lows, self.highs = np.array([b[0] for b in self.boxes]), np.array([b[1] for b in self.boxes])
        self.size, self.random = size, np.random.default_rng(seed)
        self.drawn = None

    def is_solid(self, x, y, z):
        p = np.array((x, y, z))
        return bool(((self.lows < p) & (self.highs > p)).all(1).any())

    def floor(self, x, y, z):
        """Highest surface at or a little above a height, or None."""
        chosen = (self.lows[:, 0] <= x) & (self.highs[:, 0] >= x) & (self.lows[:, 2] <= z) & (self.highs[:, 2] >= z) & (self.highs[:, 1] <= y + 0.12)
        return self.highs[chosen, 1].max() if chosen.any() else None

    def feet(self, step=1.3, lowest=0.6):
        """Pieces of all lines where something solid meets free ground: (face, from, to, height of the ground, box)."""
        for low, high, kind in self.boxes:
            if kind in self.OPEN or high[1] - low[1] < lowest:
                continue
            for face in kit.around(low, high):
                count = max(1, round((face.end - face.start) / step))
                cuts = np.linspace(face.start, face.end, count + 1)
                for a, b in zip(cuts, cuts[1:]):
                    p = face.point((a + b) / 2, 0, 0.12)
                    if abs(p[0]) > self.size[0] or abs(p[2]) > self.size[1]:
                        continue
                    # The wall may go on below the ground, so look from the upper end of the box downwards.
                    ground = self.floor(p[0], high[1], p[2])
                    if ground is None or ground > high[1] - 0.5 or low[1] > ground + 0.12 or self.is_solid(p[0], ground + 0.25, p[2]):
                        continue
                    yield face, a, b, ground, (low, high, kind)

    def corners(self):
        """Free upright edges: (x, z, sign of x, sign of z, ground, top, kind)."""
        for low, high, kind in self.boxes:
            if kind in self.OPEN or high[1] - low[1] < 0.9 or min(high[0] - low[0], high[2] - low[2]) < 0.18:
                continue
            for sx in (-1, 1):
                for sz in (-1, 1):
                    x, z = high[0] if sx > 0 else low[0], high[2] if sz > 0 else low[2]
                    if abs(x) > self.size[0] - 0.3 or abs(z) > self.size[1] - 0.3:
                        continue
                    ground = self.floor(x + sx * 0.1, high[1], z + sz * 0.1)
                    if ground is None or high[1] - ground < 0.9 or low[1] > ground + 0.12:
                        continue
                    y = ground + 0.6
                    if any(self.is_solid(x + a, y, z + b) for a, b in ((sx * 0.08, sz * 0.08), (sx * 0.08, -sz * 0.08), (-sx * 0.08, sz * 0.08))):
                        continue
                    yield x, z, sx, sz, ground, high[1], kind

    def is_open(self, face, a, b, ground, reach):
        """Whether the ground goes on at the same height as far as reach."""
        for along in (a, (a + b) / 2, b):
            for out in (0.05, reach * 0.5, reach):
                x, _, z = face.point(along, 0, out)
                if abs(x) > self.size[0] or abs(z) > self.size[1]:
                    continue
                floor = self.floor(x, ground + 0.3, z)
                if floor is None or abs(floor - ground) > 0.01:
                    return False
        return True

    def is_outside(self, x, y, z):
        """Open sky above."""
        return not ((self.lows[:, 0] < x) & (self.highs[:, 0] > x) & (self.lows[:, 2] < z) & (self.highs[:, 2] > z) & (self.lows[:, 1] > y + 1)).any()

    # ---------- What is put there ----------

    def dirt(self, tint=(255, 255, 255), alpha=0.8, share=0.85, width=0.55, sheet="decals", name="dirt", wall=0.0):
        """Dark or dusty band on the ground, and on request one on the wall."""
        for face, a, b, ground, _ in self.feet():
            if self.random.random() > share:
                continue
            middle, length = (a + b) / 2, (b - a) * 1.12
            wide = width * self.random.uniform(0.7, 1.3)
            yaw = math.degrees(math.atan2(face.right[2], face.right[0]))
            place = face.point(middle, 0, wide / 2 - 0.02)
            if self.is_open(face, middle - length / 2.2, middle + length / 2.2, ground, wide * 0.8):
                kit.ground(name, place[0], place[2], length, wide, yaw + 180, ground, tint, alpha * self.random.uniform(0.65, 1), sheet, flip=self.random.random() < 0.5)
            if wall > 0:
                high = wall * self.random.uniform(0.6, 1.3)
                face.decal(name, middle, ground + high / 2, length, high, tint, alpha * self.random.uniform(0.6, 1), 0.0065, self.random.random() < 0.5, sheet)

    def drifts(self, tint, share=0.5, material="base:sand", highest=0.12):
        """Sand that the wind has pushed against the walls."""
        for face, a, b, ground, _ in self.feet(1.7, 0.8):
            if self.random.random() > share:
                continue
            columns, rows = 7, 4
            height, reach = highest * self.random.uniform(0.45, 1), self.random.uniform(0.35, 0.9)
            if not self.is_open(face, a - 0.18, b + 0.18, ground, reach * 1.2) or not self.is_outside(*face.point((a + b) / 2, ground, 0.3)):
                continue
            u, v = np.meshgrid(np.linspace(0, 1, columns), np.linspace(0, 1, rows), indexing="ij")
            swell = np.sin(np.pi * u) ** 0.7 * (1 + 0.25 * np.sin(u * 9 + a))
            along, out = a - 0.15 + (b - a + 0.3) * u, v * reach * (0.35 + 0.65 * swell)
            up = ground + 0.004 + height * swell * (1 - v) ** 1.7
            points = np.array([face.point(p, h, o) for p, h, o in zip(along.ravel(), up.ravel(), out.ravel())])
            normal = np.array([unit(face.normal * 2.2 * height / reach * (1 - o) + (0, 1, 0)) for o in v.ravel()])
            mesh.add(material, points, normal, quads(np.arange(columns * rows).reshape(columns, rows)), tint)

    def weeds(self, share=0.3, tint=(142, 156, 84), size=0.2):
        """Tufts of grass in the corners between wall and ground."""
        for face, a, b, ground, _ in self.feet(0.9, 0.5):
            if self.random.random() > share or not self.is_open(face, a, b, ground, 0.2) or not self.is_outside(*face.point((a + b) / 2, ground, 0.2)):
                continue
            for _ in range(int(self.random.integers(1, 4))):
                place = face.point(a + (b - a) * self.random.uniform(0.15, 0.85), ground, self.random.uniform(0.005, 0.03))
                tuft(place, min(size * self.random.uniform(0.5, 1.1), 0.2), tint, self.random)

    def edges(self, core, kinds, share=0.8, whole=None):
        """Broken corners. core: color of what lies below the paint, or a function of the kind. whole: function (x, z), these corners stay
        whole. In deep shade the broken plaster looks like soot."""
        for x, z, sx, sz, ground, top, kind in self.corners():
            if kind not in kinds or self.random.random() > share:
                continue
            tint = core(kind) if callable(core) else core
            broken = whole is None or not whole(x, z)
            for name_x, axis in ((sx, 0), (sz, 2)):
                side = ("+" if name_x > 0 else "-") + "xz"[axis // 2]
                face = kit.Face(np.array((x, ground, z)), np.array((x, top, z)), side)
                # Above a door the wall goes on beyond the corner, so there is none up there.
                beyond = (x - sx * 0.06, z + sz * 0.06) if axis == 0 else (x + sx * 0.06, z - sz * 0.06)
                end = next((h for h in np.arange(ground + 0.3, top, 0.1) if self.is_solid(beyond[0], h, beyond[1])), top)
                y = ground
                while y < min(top, ground + 5) - 0.5:
                    length = min(self.random.uniform(0.8, 1.9), top - y)
                    wide = self.random.uniform(0.2, 0.34)
                    if self.random.random() < 0.75:
                        # The numbers are drawn for whole corners too, so that all other places stay the same.
                        name, tone = str(self.random.choice(["edge_1", "edge_2"])), self.random.uniform(0.88, 1.0)
                        high = min(length, end - y)
                        if broken and high > 0.3:
                            self.around_corner(face, name, z if axis == 0 else x, -(sz if axis == 0 else sx), y, wide, high, kit.shade(tint, tone), self.cut(x, z, axis))
                    y += length * self.random.uniform(0.8, 1.3)

    def cut(self, x, z, axis):
        """How much of a corner is cut off for the round edge of its box, seen on the side that looks along the axis."""
        if self.drawn is None:
            self.drawn = np.concatenate([p["positions"] for p in mesh.pieces if p["group"] == "map" and p["material"] not in PLAIN + SOFT])
            self.drawn = self.drawn[np.argsort(self.drawn[:, 0])]
        first, last = np.searchsorted(self.drawn[:, 0], (x - 0.09, x + 0.09))
        near = np.abs(self.drawn[first:last] - (x, 0, z))
        on = near[(near[:, axis] < 0.001) & (near[:, 2 - axis] < 0.09), 2 - axis]
        return float(on.min()) if len(on) else 0.0

    def around_corner(self, face, name, corner, inward, y, wide, high, tint, cut, out=0.0075):
        """Picture of broken plaster whose left side lies at a corner. It bends with the round edge: a flat one would stand out beyond
        the corner and fray against the sky."""
        u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["wear"], name)
        across = np.eye(3)[2 - face.axis] * -inward
        # Distance from the corner, distance from the wall and where the surface looks
        columns = [(0.004, out, face.normal), (wide, out, face.normal)]
        if cut > 0.004:
            columns = [(cut / 2, -cut / 2, unit(face.normal + across)), (cut + 0.002, out, face.normal), (wide, out, face.normal)]
        if inward * face.way < 0:
            columns.reverse()
        # As many rows as the wall has, which is not quite straight
        rows = np.linspace(0, 1, max(2, round(high / 0.4) + 1))
        points = [face.point(corner + inward * d, y + high * h, o) for d, o, _ in columns for h in rows]
        uv = [(u0 + (u1 - u0) * d / wide, v1 + (v0 - v1) * h) for d, _, _ in columns for h in rows]
        normals = [n for _, _, n in columns for _ in rows]
        mesh.add("wear", points, normals, quads(np.arange(len(points)).reshape(len(columns), -1)), tint, np.array(uv), 1.0)
        mesh.pieces[-1]["cling"] = True

    def scatter(self, name, count, sizes, tint=(255, 255, 255), alpha=0.8, sheet="wear", where=None):
        """Pictures on the open ground. where: function (x, z, y) that says whether a place fits."""
        placed = 0
        for _ in range(count * 30):
            if placed >= count:
                break
            size = self.random.uniform(*sizes)
            x, z = self.random.uniform(-self.size[0] + 1, self.size[0] - 1), self.random.uniform(-self.size[1] + 1, self.size[1] - 1)
            # The picture is turned, so its corners reach further than half of its size.
            heights = [self.floor(x + a * size * 0.72, 1e3, z + b * size * 0.72) for a in (-1, 0, 1) for b in (-1, 0, 1)]
            # Only where the whole picture lies on the same open ground
            if None in heights or max(heights) - min(heights) > 0.01 or (where and not where(x, z, heights[4])):
                continue
            kit.ground(name, x, z, size, size, self.random.uniform(0, 360), heights[4], tint, alpha * self.random.uniform(0.7, 1), sheet)
            placed += 1


# ---------- Landscape ----------

def fractal(x, z, size, seed, octaves=5, rough=0.5):
    """Sum of soft noise in several sizes, about -1 to 1."""
    points, total, weight = np.stack([np.ravel(x), np.zeros(np.size(x)), np.ravel(z)], 1), 0, 0
    for i in range(octaves):
        share = rough ** i
        total, weight = total + share * kit.soft_noise(points + 37.7 * i, size / 2 ** i, seed + i), weight + share
    return (total / weight * 1.7).reshape(np.shape(x))


def landscape(inner, outer, height, color, sectors=150, rings=30, power=1.9, steepest=None):
    """Ground from close to the map up to the horizon. height(x, z, r) in meters, color(x, z, y, slope) as on the screen. steepest: rise per meter that rock still stands at, what is above has fallen down."""
    turn = np.linspace(0, 2 * math.pi, sectors + 1)
    share = np.linspace(0, 1, rings) ** power
    # Close to the map the ring follows its rectangle, further out it is round.
    square = 1 / np.maximum(np.abs(np.cos(turn)) / inner[0], np.abs(np.sin(turn)) / inner[1])
    radius = square[None, :] * (1 - share[:, None]) + outer * share[:, None]
    x, z = np.cos(turn) * radius, np.sin(turn) * radius
    y = height(x, z, radius)
    if steepest:
        # The outermost ring is left as it is, nobody sees its other side.
        out, along = np.hypot(np.diff(x, axis=0), np.diff(z, axis=0)) * steepest, np.hypot(np.diff(x, axis=1), np.diff(z, axis=1)) * steepest
        for _ in range(60):
            y[1:] = np.minimum(y[1:], y[:-1] + out)
            y[:-1] = np.minimum(y[:-1], y[1:] + out)
            y[:, 1:] = np.minimum(y[:, 1:], y[:, :-1] + along)
            y[:, :-1] = np.minimum(y[:, :-1], y[:, 1:] + along)
            y[:, 0] = y[:, -1] = np.minimum(y[:, 0], y[:, -1])
    points = np.stack([x, y, z], -1)
    normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
    # The seam of the ring must not show.
    normal[:, 0] = normal[:, -1] = normal[:, 0] + normal[:, -1]
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    normal *= np.where(normal[..., 1:2] < 0, -1, 1)
    mesh.add("far", points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(x.size).reshape(x.shape)))
    mesh.pieces[-1]["tint"] = linear(np.clip(color(x, z, y, 1 - normal[..., 1]).reshape(-1, 3), 0, 255))


def mix(a, b, share):
    share = np.clip(share, 0, 1)[..., None]
    return np.asarray(a, dtype=float) * (1 - share) + np.asarray(b, dtype=float) * share


def parcels(x, z, size, seed):
    """Uneven fields as people divide their land: (random number of each field, distance to its edge in meters)."""
    shape = np.shape(x)
    x, z = np.ravel(x) / size, np.ravel(z) / size
    table = np.random.default_rng(seed).random((64, 64, 3))
    best, second, number = np.full(x.shape, 9.0), np.full(x.shape, 9.0), np.zeros(x.shape)
    for i in range(-1, 2):
        for k in range(-1, 2):
            a, b = np.floor(x).astype(int) + i, np.floor(z).astype(int) + k
            entry = table[a % 64, b % 64]
            far = np.hypot((x - a - 0.15 - 0.7 * entry[:, 0]) * 0.8, z - b - 0.15 - 0.7 * entry[:, 1])
            closer = far < best
            second = np.where(closer, best, np.minimum(second, far))
            number, best = np.where(closer, entry[:, 2], number), np.where(closer, far, best)
    return number.reshape(shape), ((second - best) * size / 2).reshape(shape)


def woods(x, z, seed, share=0.0):
    """Where forests stand, 0 to 1. share: more or less of them."""
    return np.clip((fractal(x, z, 95, seed, 4) + share) * 5, 0, 1)


def canopy(x, z, seed, share=0.0, height=7.0):
    """Height of the tops of a forest, to be added to that of the ground."""
    return woods(x, z, seed, share) * height * (0.8 + 0.45 * fractal(x, z, 15, seed + 3, 2))


FIELDS = ((184, 166, 98), (92, 120, 54), (128, 140, 72), (124, 100, 72), (74, 104, 50), (164, 146, 92), (110, 130, 62), (196, 178, 82))


def countryside(base, x, z, start, seed, share=0.0, fields=FIELDS, size=46.0, strength=0.85):
    """Lays fields with hedges between them and forests over the color of a landscape, beginning at a distance from the map."""
    far = np.hypot(x, z)
    number, edge = parcels(x + 9 * fractal(x, z, 60, seed + 1, 2), z, size, seed)
    tones = np.array(fields, dtype=float)[np.minimum((number * len(fields)).astype(int), len(fields) - 1)]
    tones = tones * (1 + 0.07 * np.sin((x * np.cos(number * 6) + z * np.sin(number * 6)) * 0.8))[..., None]
    shown = np.clip((far - start) / 25, 0, 1) * strength
    base = mix(base, tones, shown)
    base = mix(base, (62, 80, 42), np.clip(1.4 - edge / 3.2, 0, 1) * shown)
    forest = mix((30, 46, 25), (60, 80, 38), 0.5 + 0.9 * fractal(x, z, 9, seed + 5, 2))
    return mix(base, forest, woods(x, z, seed + 2, share) * np.clip((far - start) / 20, 0, 1))


def rock_table(x, z, radius, height, seed, light=(214, 164, 122), dark=(158, 104, 74), sides=76, rows=23):
    """Table mountain: layers of rock, a slope of rubble below, a flat top. All colors come from its layers."""
    turn = np.linspace(0, 2 * math.pi, sides + 1)
    share = np.linspace(0, 1, rows)
    u, v = np.meshgrid(turn, share)
    cx, cz = np.cos(u), np.sin(u)
    rim = 1 + 0.2 * fractal(cx * 3, cz * 3, 1.6, seed, 4) + 0.05 * fractal(cx * 14, cz * 14, 1.5, seed + 9, 3)
    # Rubble up to a third, then steep steps, then the top
    steps = 0.5 + 0.5 * np.tanh(6 * (np.modf(v * 5)[0] - 0.5))
    wide = np.where(v < 0.36, 1.62 - 1.55 * v ** 0.75, 1.0 - 0.17 * (np.floor(v * 5) + steps) / 5 + 0.1) * rim
    gully = 0.045 * np.abs(fractal(cx * 9, cz * 9 + v * 0.6, 1.2, seed + 20, 3)) * np.clip((v - 0.2) * 3, 0, 1)
    wide = wide - gully
    up = height * np.where(v < 0.36, v * 1.15, v) * (1 + 0.05 * fractal(cx * 3, cz * 3, 1.3, seed + 30, 3) * v)
    points = np.stack([x + cx * wide * radius, up - 3, z + cz * wide * radius], -1)
    normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    normal *= np.where((normal * np.stack([cx, np.full_like(cx, 0.2), cz], -1)).sum(-1, keepdims=True) < 0, -1, 1)
    layers = 0.5 + 0.5 * np.sin(up * 0.9 + 1.6 * np.sin(up * 0.33 + seed) + 0.8 * fractal(cx * 5, cz * 5, 1.4, seed + 40, 3))
    tone = mix(dark, light, layers * np.clip((v - 0.3) * 6, 0, 1) + 0.62 * (v < 0.42)) * (1 + 0.09 * fractal(cx * 12, cz * 12 + v * 5, 1.1, seed + 50, 3))[..., None]
    mesh.add("far", points.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(u.size).reshape(u.shape)))
    mesh.pieces[-1]["tint"] = linear(np.clip(tone.reshape(-1, 3), 0, 255))
    # Flat top
    top = points[-1]
    middle = top[:-1].mean(0) + (0, height * 0.02, 0)
    count = len(top) - 1
    faces = np.stack([np.full(count, count + 1), np.arange(count), np.arange(count) + 1], 1)
    mesh.add("far", np.concatenate([top, [middle]]), np.tile((0.0, 1.0, 0.0), (count + 2, 1)), faces, kit.shade(light, 0.98))


# ---------- All together ----------

def tone(groups=("map",), strength=1.0):
    """Large and small differences in color, so that no two square meters are the same."""
    for piece in mesh.pieces:
        if piece["group"] not in groups or piece["material"] in PAINTED + PLAIN + SOFT + ("far", "window"):
            continue
        p = piece["positions"]
        large, middle, small = kit.soft_noise(p, 6.5, 1), kit.soft_noise(p, 2.1, 2), kit.soft_noise(p, 0.8, 5)
        warm = np.clip(0.5 + kit.soft_noise(p, 9, 3), 0, 1)[:, None]
        value = 0.95 + strength * (0.1 * large + 0.06 * middle + 0.035 * small)
        piece["tint"] = piece["tint"] * value[:, None] * (1 - warm * np.array((0.0, 0.03, 0.07)) * strength)


def complete(boxes, samples=48, large=0.85, narrow=2.2, amount=0.02, size=4.5, high=0.03, dark=0.42, power=0.7, things=()):
    """Everything that comes after the parts of a map are built and checked. samples = 0 leaves the light out, for quick tests."""
    refine(large, narrow)
    cull(boxes, things=things)
    apart()
    tone()
    warp(amount, size, high)
    cling()
    if samples:
        bake(samples, dark, power)
