"""The two sides of the base game, both designed for it: raiders in worn work clothes and a unit in heavy protection.

The body below is a real human (human.py), the clothes hang on it (outfit.py), the equipment lies on the clothes.
The figure looks towards +Y, its right side is +X.
"""
from fabric import *  # noqa: F403
from fabric import cloth as fabric
from human import SIDES, Human
from outfit import *  # noqa: F403
from outfit import arm_way, bell, boots, coordinates, jacket, lighter, lining, mark, piece, place, ramp, trousers


class Maker:
    """Collects the parts of a figure and binds them to the bones of the body.

    parts: what the game shows. fine: for some of them a detailed twin that is only used for the pictures.
    """

    def __init__(self, materials):
        self.m, self.human, self.parts, self.fine = materials, Human(), [], {}
        from mathutils.kdtree import KDTree
        self.skin = KDTree(len(self.human.points))
        for index, point in enumerate(self.human.points):
            self.skin.insert(point, index)
        self.skin.balance()

    def bind(self, item, rigid=False, bones=None):
        """Every point moves like the skin below it. rigid: the whole part like the place it is fixed to. bones: fixed weights."""
        points = coordinates(item)
        names = self.human.names
        if bones:
            weights = np.zeros((len(points), len(names)))
            for name, share in bones.items():
                weights[:, names.index(name)] = share
        elif rigid:
            near = self.skin.find_n(points.mean(axis=0), 24)
            weights = np.repeat(np.mean([self.human.weights[index] for _, index, _ in near], axis=0)[None], len(points), axis=0)
        else:
            weights = np.array([np.average([self.human.weights[index] for _, index, _ in near], axis=0, weights=[1 / (far + 0.004) for *_, far in near])
                                for near in (self.skin.find_n(p, 5) for p in points)])
        for column in np.nonzero(weights.max(axis=0) > 0.02)[0]:
            group = item.vertex_groups.new(name=names[column])
            for index in np.nonzero(weights[:, column] > 0.01)[0]:
                group.add([int(index)], float(weights[index, column]), "REPLACE")
        return item

    def add(self, item, rigid=False, bones=None):
        self.bind(item, rigid, bones)
        self.parts.append(item)
        return item

    def cut(self, item, count):
        """A garment: its light copy goes into the game, the fine one is kept for the pictures."""
        light = lighter(item, count, item.name)
        item.name += "_fine"
        self.parts.append(light)
        self.fine[light.name] = item
        return light

    def tube(self, material, path, sizes, bones=None, **options):
        return self.add(cloth_tube(path, sizes, self.m[material], **options), bones=bones)

    def strap(self, material, points, width, on, bones=None, **options):
        return self.add(strap(points, width, self.m[material], on, **options), bones=bones)

    def band(self, material, center, axis, width, on, bones=None, **options):
        return self.add(band(center, axis, width, self.m[material], on, **options), bones=bones)

    def around(self, material, tree, levels, bones=None, **options):
        return self.add(around(tree, levels, self.m[material], **options), bones=bones)

    def pad(self, material, center, size, bones=None, **options):
        return self.add(pad(center, size, self.m[material], **options), rigid=True, bones=bones)

    def pouch(self, material, center, size, turn=(0, 0, 0), flap=0.42, closure="gear", bevel=0.009, bones=None):
        """Bag with a lid and a closure. Its outer side is +Y before turning."""
        way = Euler([math.radians(v) for v in turn]).to_matrix()

        def at(x, y, z):
            return Vector(center) + way @ Vector((x, y, z))

        width, depth, height = size
        items = [pad(center, size, self.m[material], turn=turn, bevel=bevel, taper=0.06)]
        if flap:
            high = height * flap
            items.append(pad(at(0, 0.0025, (height - high) / 2 + 0.003), (width * 1.05, depth * 1.06, high), self.m[material], turn=turn, bevel=bevel * 0.8, segments=1))
            items.append(pad(at(0, depth / 2 + 0.004, height / 2 - high - 0.002), (min(0.022, width * 0.34), 0.005, 0.03), self.m[closure], turn=turn, bevel=0.0015, segments=1))
        if not bones:
            near = self.skin.find_n(Vector(center), 24)
            weights = np.mean([self.human.weights[index] for _, index, _ in near], axis=0)
            bones = {self.human.names[i]: float(weights[i]) for i in np.nonzero(weights > 0.02)[0]}
        for item in items:
            self.add(item, bones=bones)

    def pouch_on(self, tree, angle, z, size, material="vest", out=0.0, tilt=0.0, **options):
        """Pouch on the outside of the trunk. angle: 0 is the front, 90 the right side."""
        spot_, normal = spot(tree, angle, z)
        flat = Vector((normal.x, normal.y, normal.z * 0.35)).normalized()
        turn = facing(flat)
        self.pouch(material, spot_ + flat * (size[1] / 2 - 0.004 + out), size, turn=(turn[0], tilt, turn[2]), **options)

    def pad_on(self, tree, angle, z, size, material="gear", out=0.0, tilt=0.0, **options):
        spot_, normal = spot(tree, angle, z)
        turn = facing(normal)
        return self.pad(material, spot_ + normal * (size[1] / 2 - 0.002 + out), size, turn=(turn[0], tilt, turn[2]), **options)


# ---------- Head and hands ----------

def head(k, count=1500, wide=0.05, high=0.0205):
    """Real face around the eyes, the rest below a knitted mask."""
    human = k.human
    eye, middle = human.joints["r-eye"], human.points[human.faces].mean(axis=1)
    centre = Vector((0, 0.028, eye[2]))
    on_head = human.share("head", "neck")[human.faces].mean(axis=1) > 0.5
    reach = (np.abs(middle[:, 0]) / (wide + 0.012)) ** 3 + (np.abs(middle[:, 2] - eye[2]) / (high + 0.012)) ** 3
    skin_ = piece(human, on_head & (reach < 1) & (middle[:, 1] > eye[1] - 0.035) & (~human.eyes | (middle[:, 1] > eye[1])), "face", k.m["skin"], lambda p, s: np.zeros(len(p)), 0)
    points = coordinates(skin_)
    # Values for the surface: 1 paints an eye.
    balls = human.points[np.unique(human.faces[human.eyes])]
    known = {tuple(np.round(p, 5)) for p in balls}
    mark(skin_, crease=np.array([1.0 if tuple(np.round(p, 5)) in known else 0.0 for p in points]), seam=np.full(len(points), 0.2), along=points[:, 2])
    skin_.data.attributes["hem"].data.foreach_set("value", np.full(len(points), 0.2, np.float32))
    k.cut(skin_, 1500)

    skull = tree_of(piece(human, on_head & ~human.eyes, "skull", k.m["glove"], lambda p, s: np.zeros(len(p)), 0))
    bpy.data.objects.remove(bpy.data.objects["skull"])
    sides, rings = 64, 44
    grid = []
    for i in range(rings):
        t = 1 + (i / (rings - 1)) ** 1.35
        row = []
        for j in range(sides):
            angle = 2 * math.pi * j / sides
            c, s = math.cos(angle), math.sin(angle)
            size = (abs(c / wide) ** 3 + abs(s / high) ** 3) ** (-1 / 3)
            first = math.atan(size / 0.093)
            bend = first + (math.pi * 0.998 - first) * (t - 1)
            way = Vector((math.sin(bend) * c, math.cos(bend), math.sin(bend) * s))
            hit = skull.ray_cast(centre + way * 0.4, -way, 0.4)[0]
            row.append((way, (hit - centre).length if hit else 0.1))
        grid.append(row)
    far = np.array([[value for _, value in row] for row in grid])
    raw = far.copy()
    # Knitted cloth spans the eyes, the mouth and the hollow behind the ears, but the nose and the ears can be seen.
    for _ in range(9):
        near = (np.roll(far, 1, axis=1) + np.roll(far, -1, axis=1) + np.concatenate([far[:1], far[:-1]]) + np.concatenate([far[1:], far[-1:]])) / 4
        far = np.maximum(near * 0.75 + far * 0.25, raw - 0.0035)
    bm = bmesh.new()
    layers = (bm.loops.layers.uv.new("cloth"), bm.loops.layers.uv.new("edge"), bm.verts.layers.float.new("crease"))
    rows, ways, travelled = [], [], 0.0
    for i in range(-2, rings):
        row = []
        for j in range(sides):
            way = grid[max(i, 0)][j][0]
            point = centre + way * (far[max(i, 0), j] + (-0.004 if i == -2 else 0.0035))
            if i > 0:
                point += way * 0.0018 * space_noise.noise(Vector((point.x * 26, point.y * 26, point.z * 60)))
            vertex = bm.verts.new(point)
            vertex[layers[2]] = 0.35 * (1 - float(ramp(i / rings, 0.7, 0.9)))
            row.append(vertex)
        if rows:
            travelled += sum((a.co - b.co).length for a, b in zip(rows[-1], row)) / sides
        rows.append(row)
        ways.append(travelled)
    for i in range(len(rows) - 1):
        for j in range(sides):
            after = (j + 1) % sides
            face = bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][after], rows[i][after]))
            for loop, a, b in zip(face.loops, (j, j, j + 1, j + 1), (i, i + 1, i + 1, i)):
                loop[layers[0]].uv, loop[layers[1]].uv = (a / sides * 0.42, ways[b]), (FAR, FAR)
    bm.faces.new(rows[-1])
    bm.normal_update()
    if sum(face.normal.dot(face.calc_center_median() - centre) for face in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("mask")
    bm.to_mesh(mesh)
    bm.free()
    mask = bpy.data.objects.new("mask", mesh)
    bpy.context.scene.collection.objects.link(mask)
    mesh.materials.append(k.m["glove"])
    mesh.shade_smooth()
    k.bind(mask)
    k.cut(mask, count)
    return mask, centre


def hands(k, bare, count=1000):
    """bare: gloves without fingertips."""
    human = k.human
    middle = human.points[human.faces].mean(axis=1)
    way, *_, upper, lower = arm_way(human, middle)
    names = human.names
    for tail, side in SIDES:
        mine = (middle[:, 0] * side > 0.3) & ((way > upper + lower - 0.05) & (human.share("hand", "lower_arm")[human.faces].mean(axis=1) > 0.5) | (human.share("hand")[human.faces].mean(axis=1) > 0.5))
        tips = sum(human.weights[:, names.index(f"hand_{finger}_3{tail}")] + human.weights[:, names.index(f"hand_{finger}_2{tail}")] * (0.35 if finger != "thumb" else 0.0) for finger in ("thumb", "index", "middle", "ring", "pinky"))[human.faces].mean(axis=1)
        wrist = human.joints["r-hand"] * (side, 1, 1)

        def room(p, share):
            return 0.0016 + 0.002 * ramp(-np.linalg.norm(p - wrist, axis=1), -0.05, -0.02)

        glove = piece(human, mine & (tips < 0.5) if bare else mine, "glove" + tail, k.m["glove_cut"], room, 2)
        points = coordinates(glove)
        across = points - wrist
        to_back = np.sum(across * np.array([side * 0.75, -0.2, 0.62]), axis=1)
        mark(glove, seam=np.clip(np.abs(to_back - 0.004) + 0.001, 0, 0.2), along=np.linalg.norm(across, axis=1), crease=np.full(len(points), 0.45))
        lining(glove, 0.008 if bare else 0.012, 0.002)
        k.cut(glove, count if not bare else count * 0.7)
        if bare:
            fingers = piece(human, mine & (tips > 0.25), "fingers" + tail, k.m["skin"], lambda p, s: np.full(len(p), -0.0002), 0)
            mark(fingers, seam=np.full(len(fingers.data.vertices), 0.2), along=coordinates(fingers)[:, 2], crease=np.zeros(len(fingers.data.vertices)))
            fingers.data.attributes["hem"].data.foreach_set("value", np.full(len(fingers.data.vertices), 0.2, np.float32))
            k.cut(fingers, count * 0.55)


def limb(human, name, t, side):
    """Point on the way between two joints and the direction there."""
    a, b = {"upper_arm": ("shoulder", "elbow"), "lower_arm": ("elbow", "hand"), "upper_leg": ("upper-leg", "knee"), "lower_leg": ("knee", "ankle")}[name]
    a, b = Vector(human.joints["r-" + a]), Vector(human.joints["r-" + b])
    turn = Vector((side, 1, 1))
    return a.lerp(b, t) * turn, (b - a).normalized() * turn


def laces(k, uppers, high):
    """Crossed laces on both boots."""
    x0 = k.human.joints["r-ankle"][0]
    for tail, side in SIDES:
        on = tree_of(uppers[tail][0])
        steps = 7 if high > 0.25 else 4
        for i in range(steps):
            t = i / (steps - 1)
            z = high - 0.035 - (high - 0.13) * t if high > 0.25 else 0.158 - 0.042 * t
            y = 0.055 + max(0.0, 0.16 - z) * 1.1
            way = 1 if i % 2 else -1
            k.strap("gear", [((x0 - 0.02 * way) * side, y + 0.04, z - 0.005), (x0 * side, y + 0.06, z), ((x0 + 0.02 * way) * side, y + 0.04, z + 0.005)], 0.005, on, count=4, thickness=0.0022, across=2, smooth=0,
                    bones={"lower_leg" + tail: 0.7, "foot" + tail: 0.3} if z > 0.15 else {"foot" + tail: 1})


def trunk_of(k, *garments):
    """Search tree of clothes without the sleeves."""
    points, faces = [], []
    for item in garments:
        p, start = coordinates(item), len(points)
        way = arm_way(k.human, p)[0]
        points += [Vector(q) for q in p]
        faces += [[start + i for i in face.vertices] for face in item.data.polygons if all(way[i] < 0.02 for i in face.vertices)]
    return BVHTree.FromPolygons(points, faces)


def line_on(tree, places, back=False, out=0.004):
    """Points of the trunk seen from the front or from behind. places: (x, z)."""
    way = Vector((0, 1 if back else -1, 0))
    result = []
    for x, z in places:
        hit = tree.ray_cast(Vector((x, 0, z)) - way * 0.6, way, 0.7)[0]
        result.append(tuple((hit or tree.find_nearest(Vector((x, 0, z)) - way * 0.15)[0]) - way * out))
    return result


def over_shoulder(tree, x, ys, out=0.004):
    """Points of the shoulder seen from above."""
    result = []
    for y in ys:
        hit = tree.ray_cast(Vector((x, y, 1.9)), Vector((0, 0, -1)), 0.8)[0]
        if hit:
            result.append((hit.x, hit.y, hit.z + out))
    return result


def body_tree(k):
    return piece(k.human, np.ones(len(k.human.faces), bool), "body", k.m["skin"], lambda p, s: np.zeros(len(p)), 0)


# ---------- Attackers ----------

def raider(k):
    human = k.human
    body = body_tree(k)
    shoes = boots(human, k.m["boots_cut"], k.m["sole"], 0.2)
    pants = trousers(human, k.m["trousers_cut"], [body, *(upper for upper, _ in shoes.values())])
    coat = jacket(human, k.m["jacket_cut"], [body, pants], hem=0.9, waist=0.16)
    bpy.data.objects.remove(body)
    for tail, side in SIDES:
        upper, below = shoes[tail]
        k.bind(upper)
        k.cut(upper, 800)
        k.add(below, bones=None)
    laces(k, shoes, 0.2)
    legs = tree_of(pants)
    lining(pants, 0.025, 0.004)
    sleeves, trunk = tree_of(coat), trunk_of(k, coat)
    lining(coat, 0.03, 0.005)
    k.cut(pants, 5000)
    k.cut(coat, 6200)
    mask, centre = head(k)
    hands(k, bare=True)
    k.around("glove", tree_of(mask, piece(human, human.share("neck", "head")[human.faces].mean(axis=1) > 0.4, "throat", k.m["skin"], lambda p, s: np.zeros(len(p)), 0)), [1.5, 1.525, 1.555, 1.58], room=[0.005, 0.004, 0.004, 0.001], sides=26, hollow=0.6, middle=(0.0, -0.005))
    bpy.data.objects.remove(bpy.data.objects["throat"])

    # Zip with its flap, collar, pockets
    k.strap("jacket", line_on(trunk, [(0.012, z) for z in (1.47, 1.4, 1.3, 1.2, 1.1, 1.0, 0.915)]), 0.055, trunk, count=24, thickness=0.009, across=4, smooth=4)
    k.strap("gear", line_on(trunk, [(-0.02, z) for z in (1.47, 1.4, 1.3, 1.2, 1.1, 1.0, 0.915)]), 0.01, trunk, count=24, thickness=0.0095, across=2, smooth=4)
    k.band("jacket", (0, -0.02, 0.917), (0, 0.02, 1), 0.062, trunk, count=44, thickness=0.0125, reach=0.5, folds=0.0015)
    for side in (-1, 1):
        k.band("jacket", (0, -0.02, 1.02), (0, 0, 1), 0.052, trunk, count=9, thickness=0.009, across=3, part=(16, 46) if side > 0 else (-46, -16), reach=0.5)
    for tail, side in SIDES:
        p, way = limb(human, "lower_arm", 0.87, side)
        k.band("jacket", p, way, 0.045, sleeves, count=24, thickness=0.0075, reach=0.14, inside=True)
        p, way = limb(human, "upper_arm", 0.42, side)
        k.band("team", p, way, 0.075, sleeves, count=26, thickness=0.0085, across=5, folds=0.002, reach=0.14, inside=True)
        # Patch on the elbow
        p, way = limb(human, "upper_arm", 0.99, side)
        k.band("glove", p, way + limb(human, "lower_arm", 0, side)[1], 0.11, sleeves, count=8, thickness=0.004, across=6, part=(-48, 48), front=(0.3 * side, -1, -0.5), reach=0.14, inside=True)
        # Pocket on the thigh
        p, way = limb(human, "upper_leg", 0.56, side)
        full = 0.02 if side > 0 else 0.01
        k.band("trousers", p, way, 0.17, legs, count=9, thickness=0.006, across=6, bulge=full, part=(-36, 36), front=(side, 0.12, 0), reach=0.2, inside=True)
        k.band("trousers", p - way * 0.065, way, 0.055, legs, count=8, thickness=0.013 + full * 0.55, across=3, bulge=0.004, part=(-39, 39), front=(side, 0.12, 0), reach=0.2, inside=True)
    p, way = limb(human, "upper_leg", 0.99, -1)
    k.band("vest", p, (0, 0, 1), 0.15, legs, count=10, thickness=0.0045, across=6, part=(-46, 40), reach=0.2, inside=True)

    # Hood hanging down the back, scarf in the color of the team
    back = lambda z, out=0.0: spot(trunk, 180, z)[0].y - out  # noqa: E731
    k.tube("jacket", [(-0.098, 0.035, 1.487), (-0.118, -0.03, 1.508), (-0.09, -0.098, 1.512), (0, back(1.47, 0.018), 1.505), (0.09, -0.098, 1.512), (0.118, -0.03, 1.508), (0.098, 0.035, 1.487)],
           [(0.012, 0.014), (0.021, 0.024), (0.028, 0.029), (0.032, 0.032), (0.028, 0.029), (0.021, 0.024), (0.012, 0.014)], up=(0, 0, 1), rings=30, sides=14, folds=0.008, crease=[0.6] * 7, seed=8.2, seam=200, name="hood")
    hood = k.parts[-1]
    k.tube("jacket", [(-0.012, back(1.49, 0.012), 1.505), (-0.008, back(1.45, 0.022), 1.455), (0.0, back(1.4, 0.024), 1.4), (0.004, back(1.35, 0.016), 1.352), (0.006, back(1.32, 0.004), 1.325)],
           [(0.022, 0.09), (0.028, 0.11), (0.027, 0.105), (0.02, 0.076), (0.007, 0.03)], rings=14, sides=22, power=2.3, folds=0.009, crease=[0.7] * 5, seed=5.5, name="hood")
    neck = tree_of(coat, *[part for part in k.parts if part.data.materials[0].name == "glove"])
    k.around("team", neck, [1.485, 1.5, 1.518, 1.536, 1.552, 1.566], room=[0.017, 0.022, 0.024, 0.02, 0.013, 0.005], sides=40, hollow=0.0, folds=0.008, seed=6.1, middle=(0.0, -0.008), hem=(True, True), crease=0.9, seam=190, limit=0.092)
    chest = lambda z, out: spot(trunk, 0, z)[0].y + out  # noqa: E731
    k.tube("team", [(0.004, chest(1.5, 0.026), 1.535), (0.003, chest(1.47, 0.034), 1.49), (0.001, chest(1.43, 0.026), 1.44), (0.0, chest(1.39, 0.019), 1.395), (0.002, chest(1.355, 0.014), 1.358)],
           [(0.01, 0.062), (0.014, 0.078), (0.012, 0.06), (0.008, 0.034), (0.004, 0.008)], rings=15, sides=20, power=2.2, folds=0.007, crease=[0.8, 1, 0.8, 0.6, 0.3], seed=2.2)

    # Harness of old canvas, everything a little crooked
    k.band("vest", (0, -0.02, 1.205), (0.03, 0.02, 1), 0.055, trunk, count=40, thickness=0.0045, reach=0.5)
    belt = k.parts[-1]
    over = tree_of(coat, belt)
    for side in (-1, 1):
        k.strap("vest", [*line_on(over, [(side * 0.1, 1.24), (side * 0.105, 1.33), (side * 0.11, 1.41)]), *over_shoulder(over, side * 0.117, (0.02, -0.02, -0.06, -0.1)), *line_on(over, [(side * 0.09, 1.42), (side * 0.035, 1.33), (-side * 0.05, 1.23)], True)], 0.038, over, count=30, thickness=0.0055, smooth=5)
        on = tree_of(k.parts[-1])
        place_, normal, _, _ = on.find_nearest(Vector((side * 0.105, 0.35, 1.35 + side * 0.012)))
        k.pad("gear", place_ + (normal if normal.y > 0 else -normal) * 0.002, (0.046, 0.007, 0.018), turn=facing(normal if normal.y > 0 else -normal), bevel=0.002, segments=1)
    front = trunk_of(k, coat, belt)
    for i, (angle, tilt) in enumerate(((-34, 7), (-3, 1), (28, -5))):
        k.pouch_on(front, angle, 1.19 + (0.006 if i == 1 else 0), (0.078, 0.038, 0.165), tilt=tilt, flap=0.34 if i < 2 else 0)
    # The third pouch is open, the magazine can be seen.
    k.pad_on(front, 28, 1.28, (0.056, 0.023, 0.07), out=0.008, tilt=-5, bevel=0.004)
    k.pouch_on(front, 74, 1.175, (0.075, 0.06, 0.115), flap=0.4, bevel=0.016)
    k.pouch_on(front, -78, 1.185, (0.06, 0.04, 0.095), flap=0.45, bevel=0.01)
    k.pouch_on(trunk, -128, 0.98, (0.19, 0.07, 0.15), flap=0.55, bevel=0.02, tilt=4)
    k.pad_on(trunk, 92, 1.0, (0.052, 0.028, 0.105), bevel=0.007)
    return k


# ---------- Defenders ----------

def helmet(k, mask, centre):
    """Shell with a cut out for the ears, rails, visor that is folded up and a band in the color of the team."""
    p = coordinates(mask)
    top, wide, front, rear = p[:, 2].max(), np.abs(p[p[:, 2] > centre.z + 0.03, 0]).max(), p[p[:, 2] > centre.z + 0.03, 1].max(), p[p[:, 2] > centre.z, 1].min()
    middle = Vector((0, (front + rear) / 2, centre.z - 0.004))
    size = (wide + 0.026, (front - rear) / 2 + 0.024, top - middle.z + 0.022)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=1)
    power = 2.2
    for vertex in bm.verts:
        v = vertex.co
        length = (abs(v.x) ** power + abs(v.y) ** power + abs(v.z) ** power) ** (1 / power)
        vertex.co = Vector((v.x / length * size[0], v.y / length * size[1], v.z / length * size[2]))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.082], context="VERTS")
    for vertex in bm.verts:
        v = vertex.co
        t = ramp(v.y, -0.06, 0.055)
        edge = float(-0.062 * (1 - t) + 0.036 * t + 0.014 * bell(v.y - 0.01, 0.03))
        if v.z < edge:
            v.z = edge + (v.z - edge) * 0.02
        # The rim flares out a little.
        flare = 1 + 0.03 * math.exp(-((v.z - edge) / 0.012) ** 2)
        v.x, v.y = v.x * flare, v.y * flare
        vertex.co += middle
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.0015)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.009)
    mesh = bpy.data.meshes.new("helmet")
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("helmet", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(k.m["helmet"])
    only = {"head": 1}
    k.add(item, bones=only)
    on, z = tree_of(item), middle.z
    k.band("team", (0, middle.y, z + 0.068), (0, -0.13, 1), 0.026, on, bones=only, count=40, thickness=0.0025, reach=0.3)
    x = size[0]
    for side in (-1, 1):
        k.pad("gear", ((x + 0.002) * side, middle.y - 0.012, z + 0.04), (0.009, 0.1, 0.02), bones=only, turn=(-7, 0, 0), bevel=0.003)
        k.pad("gear", ((x + 0.008) * side, middle.y + 0.028, z + 0.05), (0.016, 0.034, 0.034), bones=only, turn=(20, 0, 0), bevel=0.008)
        ear = human_ear = k.human.joints["head"]
        y, h = ear[1] - 0.012, human_ear[2] + 0.03
        k.tube("gear", [(side * (wide - 0.004), y, h), (side * (wide + 0.02), y, h), (side * (wide + 0.034), y, h), (side * (wide + 0.04), y, h + 0.001)], [(0.041, 0.031), (0.041, 0.031), (0.035, 0.026), (0.016, 0.012)], bones=only, up=(0, 0, 1), power=2.7, rings=6, sides=14)
        k.tube("gear", [(side * (wide + 0.006), y + 0.02, h - 0.03), (side * (wide - 0.008), y + 0.055, h - 0.07), (side * 0.045, y + 0.09, h - 0.098), (0, y + 0.1, h - 0.103)], [(0.008, 0.0028)] * 4, bones=only, up=(0, 0.6, 1), rings=8, sides=6)
    y, h = k.human.joints["head"][1] - 0.012, k.human.joints["head"][2] + 0.03
    k.tube("gear", [(-wide - 0.018, y + 0.025, h - 0.028), (-wide - 0.01, y + 0.07, h - 0.05), (-wide + 0.02, y + 0.115, h - 0.06), (-0.034, y + 0.134, h - 0.058)], [(0.004, 0.004)] * 3 + [(0.009, 0.006)], bones=only, up=(0, 0, 1), rings=9, sides=7)
    # Visor: curved shield that stands off the helmet
    bm = bmesh.new()
    front_, back = [], []
    for i in range(5):
        for rows, less in ((front_, 0.0), (back, 0.005)):
            line = []
            for j in range(19):
                turn = -1 + j / 9
                a = math.radians(68 * turn)
                t = i / 4 * (1 - 0.62 * abs(turn) ** 3.2)
                far = size[1] + 0.024 - less - 0.006 * t - 0.034 * t * t
                line.append(bm.verts.new((math.sin(a) * (far - size[1] + size[0]), middle.y + math.cos(a) * far, z + 0.044 + 0.082 * t)))
            rows.append(line)
    for rows in (front_, back):
        for a, b in zip(rows, rows[1:]):
            for j in range(18):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    border = lambda rows: rows[0] + [row[-1] for row in rows[1:]] + rows[-1][-2::-1] + [row[0] for row in rows[-2:0:-1]]  # noqa: E731
    outer, inner = border(front_), border(back)
    for i in range(len(outer)):
        bm.faces.new((outer[i - 1], outer[i], inner[i], inner[i - 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    rim = [tuple(v.co) for v in front_[0]]
    mesh = bpy.data.meshes.new("visor")
    bm.to_mesh(mesh)
    bm.free()
    visor = bpy.data.objects.new("visor", mesh)
    bpy.context.scene.collection.objects.link(visor)
    mesh.materials.append(k.m["lens"])
    k.add(visor, bones=only)
    k.tube("gear", rim, [(0.0055, 0.0055)] * len(rim), bones=only, up=(0, 0, 1), power=3.5, rings=17, sides=6)
    for side in (-1, 1):
        k.pad("gear", ((x + 0.013) * side, middle.y + 0.052, z + 0.056), (0.007, 0.06, 0.02), bones=only, turn=(8, 0, 6 * side), bevel=0.002, segments=1)


def unit(k):
    human = k.human
    body = body_tree(k)
    shoes = boots(human, k.m["boots_cut"], k.m["sole"], 0.3)
    pants = trousers(human, k.m["trousers_cut"], [body, *(upper for upper, _ in shoes.values())], tucked=0.3, seed=5)
    shirt = jacket(human, k.m["jacket_cut"], [body, pants], hem=1.0, waist=0.03, room=0.75, cuff=0.015, tucked=True, stiff=(16, 1.5))
    bpy.data.objects.remove(body)
    for tail, side in SIDES:
        upper, below = shoes[tail]
        k.bind(upper)
        k.cut(upper, 1100)
        k.add(below)
    laces(k, shoes, 0.3)
    legs = tree_of(pants)
    sleeves, trunk = tree_of(shirt), trunk_of(k, shirt)
    lining(shirt, 0.02, 0.004)
    k.cut(pants, 4600)
    # The trunk is below the vest: nobody needs its folds.
    light = k.cut(shirt, 5200)
    p = coordinates(light)
    way = arm_way(human, p)[0]
    bm = bmesh.new()
    bm.from_mesh(light.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if way[v.index] < -0.05 and 1.15 < v.co.z < 1.33], context="VERTS")
    bm.to_mesh(light.data)
    bm.free()
    mask, centre = head(k, 1100)
    hands(k, bare=False, count=1150)
    helmet(k, mask, centre)
    k.around("glove", tree_of(mask, piece(human, human.share("neck", "head")[human.faces].mean(axis=1) > 0.4, "throat", k.m["skin"], lambda p, s: np.zeros(len(p)), 0)), [1.48, 1.525, 1.555, 1.58], room=[0.006, 0.005, 0.004, 0.001], sides=22, hollow=0.6, middle=(0.0, -0.005))
    bpy.data.objects.remove(bpy.data.objects["throat"])

    # Heavy vest: closed carrier, on top of it the plates
    carrier = k.around("vest", trunk, [1.075, 1.105, 1.17, 1.24, 1.31, 1.36], room=[0.016, 0.02, 0.02, 0.018, 0.015, 0.01], sides=36, hollow=0.0, folds=0.0025, crease=0.5, hem=(True, True))
    base = trunk_of(k, shirt, carrier)
    plates = []
    for behind, levels in ((False, (1.125, 1.2, 1.28, 1.36, 1.42, 1.455)), (True, (1.12, 1.2, 1.28, 1.36, 1.43, 1.48))):
        k.strap("vest", line_on(base, [(0, z) for z in levels], behind), 0.27, base, count=11, thickness=0.024, across=9, smooth=2, bulge=0.004)
        plates.append(k.parts[-1])
    front, rear = plates
    whole, top = trunk_of(k, shirt, carrier, front, rear), tree_of(shirt, carrier, front, rear)
    for side in (-1, 1):
        k.strap("vest", [*line_on(whole, [(side * 0.095, 1.37), (side * 0.1, 1.42)]), *over_shoulder(top, side * 0.112, (0.03, -0.01, -0.05, -0.09)), *line_on(whole, [(side * 0.1, 1.44), (side * 0.095, 1.39)], True)], 0.062, top, count=16, thickness=0.013, across=4, smooth=4)
        k.pad_on(tree_of(k.parts[-1], front), side * 33, 1.405, (0.052, 0.009, 0.024), bevel=0.003, segments=1)
        k.pad("vest", spot(tree_of(carrier), side * 90, 1.21)[0] + Vector((side * 0.011, 0.0, 0)), (0.03, 0.15, 0.16), turn=(0, side * -3, 0), bevel=0.012)
        plate_ = k.parts[-1]
        for z in (1.17, 1.245):
            k.strap("gear", [(side * 0.13, 0.4, z), (side * 0.27, 0.12, z), (side * 0.3, -0.02, z), (side * 0.27, -0.16, z), (side * 0.13, -0.4, z)], 0.025, tree_of(carrier, front, rear, plate_), count=14, thickness=0.003, across=2, smooth=3)
    k.around("vest", trunk, [1.47, 1.495, 1.525, 1.552], room=[0.02, 0.026, 0.028, 0.028], sides=30, hollow=0.0, folds=0.0015, hem=(False, True), seam=90, middle=(0.0, -0.015), limit=0.105)

    for i in range(3):
        k.strap("gear", [(-0.115, 0.4, 1.31 + 0.031 * i), (0, 0.42, 1.31 + 0.031 * i), (0.115, 0.4, 1.31 + 0.031 * i)], 0.017, tree_of(front), count=7, thickness=0.0022, across=2, smooth=0)
    on = tree_of(front, carrier)
    for i in range(3):
        k.pouch_on(on, (i - 1) * 27, 1.195, (0.08, 0.038, 0.14), flap=0.4)
    # Radio with a coiled cable, on the other side a small pouch
    k.pad_on(on, -29, 1.375, (0.056, 0.034, 0.098), out=0.01, bevel=0.006)
    place_, normal = spot(on, -29, 1.4)
    top = place_ + normal * 0.03
    k.tube("sole", [top + Vector((-0.012, 0, 0.02)), top + Vector((-0.014, -0.002, 0.075)), top + Vector((-0.018, -0.008, 0.155))], [(0.0052, 0.0052), (0.004, 0.004), (0.003, 0.003)], bones={"chest": 1}, rings=4, sides=7)
    k.tube("sole", [top + Vector((0.016, 0, 0.022)), top + Vector((0.03, -0.018, 0.075)), Vector((-0.072, 0.075, 1.52)), Vector((-0.085, 0.01, 1.575))], [(0.0036, 0.0036)] * 4, bones={"chest": 0.7, "neck": 0.3}, rings=9, sides=6)
    k.pouch_on(on, 29, 1.38, (0.06, 0.028, 0.075), flap=0.45, bevel=0.007, out=0.008)
    pack = tree_of(rear, carrier)
    k.pouch_on(pack, 180, 1.265, (0.215, 0.065, 0.225), flap=0.45, bevel=0.02)
    lid = k.parts[-2]
    k.strap("team", [(-0.09, -0.5, 1.325), (0, -0.5, 1.325), (0.09, -0.5, 1.325)], 0.054, tree_of(lid), count=7, thickness=0.004, across=3, smooth=0)

    # Belt with pouches
    hips = tree_of(pants, shirt)
    k.band("gear", (0, -0.02, 1.045), (0, 0.04, 1), 0.048, hips, count=32, thickness=0.006, reach=0.3)
    belt = tree_of(k.parts[-1], pants)
    k.pad_on(belt, 0, 1.047, (0.054, 0.012, 0.042), bevel=0.004)
    for angle, size in ((-70, (0.09, 0.042, 0.105)), (-138, (0.1, 0.05, 0.115)), (142, (0.11, 0.052, 0.12)), (52, (0.066, 0.036, 0.09))):
        k.pouch_on(belt, angle, 1.01, size, bevel=0.011)

    for tail, side in SIDES:
        # Plate on the shoulder, below it the band in the color of the team, pad on the elbow
        p, way = limb(human, "upper_arm", 0.16, side)
        outside = (Vector((side, 0, 1)) - way * way.dot(Vector((side, 0, 1)))).normalized()
        k.band("vest", p, way, 0.125, sleeves, count=11, thickness=0.011, across=5, bulge=0.011, part=(-85, 85), front=outside, reach=0.14, inside=True, sink=0.008)
        p, way = limb(human, "upper_arm", 0.52, side)
        k.band("team", p, way, 0.06, sleeves, count=24, thickness=0.008, across=4, reach=0.14, inside=True)
        p, way = limb(human, "upper_arm", 0.995, side)
        bent = (way + limb(human, "lower_arm", 0, side)[1]).normalized()
        k.band("gear", p, bent, 0.12, sleeves, count=9, thickness=0.008, across=5, bulge=0.014, part=(-68, 68), front=(0.3 * side, -1, -0.5), reach=0.14, inside=True, sink=0.016)
        for name, t in (("upper_arm", 0.86), ("lower_arm", 0.16)):
            p, way = limb(human, name, t, side)
            k.band("gear", p, way, 0.018, sleeves, count=14, thickness=0.004, across=2, reach=0.14, inside=True)
        # Hard knuckles
        knuckles = [Vector(human.joints[f"r-finger-{i}-1"]) * Vector((side, 1, 1)) for i in (2, 3, 4, 5)]
        wrist = Vector(human.joints["r-hand"]) * Vector((side, 1, 1))
        across, along = (knuckles[0] - knuckles[3]).normalized(), (sum(knuckles, Vector()) / 4 - wrist).normalized()
        out = across.cross(along) * side
        if out.z < 0:
            out = -out
        turn = Matrix((across, out, along)).transposed().to_euler()
        centre_ = sum(knuckles, Vector()) / 4
        k.pad("gear", centre_ - along * 0.012 + out * 0.0135, (0.07, 0.008, 0.024), bones={"hand" + tail: 1}, turn=[math.degrees(v) for v in turn], bevel=0.004)

        # Knee: soft pad with a hard cap and two straps
        knee = Vector(human.joints["r-knee"]) * Vector((side, 1, 1))
        both = {"lower_leg" + tail: 0.62, "upper_leg" + tail: 0.38}
        k.band("vest", knee, (0, 0, 1), 0.18, legs, bones=both, count=11, thickness=0.006, across=5, bulge=0.005, part=(-74, 74), reach=0.2, inside=True, sink=0.022)
        k.band("gear", knee + Vector((0, 0, 0.003)), (0, 0, 1), 0.125, tree_of(k.parts[-1]), bones=both, count=10, thickness=0.006, across=5, bulge=0.009, part=(-50, 50), reach=0.2)
        for z in (0.058, -0.066):
            k.band("gear", knee + Vector((0, 0, z)), (0, 0, 1), 0.02, legs, bones={("upper_leg" if z > 0 else "lower_leg") + tail: 1}, count=18, thickness=0.005, across=2, reach=0.2, inside=True)
        p, way = limb(human, "upper_leg", 0.5, side)
        if side > 0:
            # Holster on the thigh
            for t in (0.3, 0.45):
                q, _ = limb(human, "upper_leg", t, side)
                k.band("gear", q, way, 0.028, legs, count=20, thickness=0.006, across=2, reach=0.2, inside=True)
            q, _ = limb(human, "upper_leg", 0.36, side)
            hit, _, _, _ = legs.ray_cast(q + Vector((0.3, 0, 0)), Vector((-1, 0, 0)), 0.4)
            holster = {"upper_leg" + tail: 1}
            k.pad("gear", hit + Vector((0.017, 0.012, 0)), (0.036, 0.076, 0.175), bones=holster, turn=(5, 5, 0), bevel=0.01)
            k.pad("sole", hit + Vector((0.012, 0.0, 0.108)), (0.024, 0.038, 0.08), bones=holster, turn=(15, 5, 0), bevel=0.008)
            k.strap("gear", [hit + Vector((0.05, 0.012, 0.23)), hit + Vector((0.05, 0.012, 0.16)), hit + Vector((0.06, 0.012, 0.07))], 0.036, tree_of(k.parts[-2], pants), bones={"upper_leg" + tail: 0.6, "hips": 0.4}, count=5, thickness=0.004, across=2, smooth=0)
        else:
            k.band("trousers", p, way, 0.16, legs, count=8, thickness=0.006, across=5, bulge=0.011, part=(-34, 34), front=(side, 0.1, 0), reach=0.2, inside=True)
            k.band("trousers", p - way * 0.06, way, 0.052, legs, count=7, thickness=0.017, across=3, bulge=0.003, part=(-37, 37), front=(side, 0.1, 0), reach=0.2, inside=True)
    return k


# ---------- Colors ----------

def skin(name, color):
    """Skin, and where the points say so, an eye. Brows above the eyes."""
    joints = Human().joints["r-eye"]
    material = fabric(name, color, 0.5, folds=0.0002, weave=0.00012, wear=0.0, faded=(1.05, 1.0, 1.0), dirt=0.3, cut=True)
    nodes, links = material.node_tree.nodes, material.node_tree.links
    names = list(material.node_tree["parts"])

    def calc(operation, a, b, c=None):
        item = nodes.new("ShaderNodeMath")
        item.operation = operation
        for index, value in enumerate((a, b, c)):
            if isinstance(value, (int, float)):
                item.inputs[index].default_value = value
            elif value is not None:
                links.new(value, item.inputs[index])
        return item.outputs[0]

    def blend(a, b, factor):
        item = nodes.new("ShaderNodeMix")
        item.data_type = "RGBA"
        links.new(factor, item.inputs[0])
        for socket, value in ((item.inputs[6], a), (item.inputs[7], b)):
            if isinstance(value, tuple):
                socket.default_value = (*value, 1)
            else:
                links.new(value, socket)
        return item

    place_ = nodes.new("ShaderNodeSeparateXYZ")
    links.new(nodes.new("ShaderNodeTexCoord").outputs["Object"], place_.inputs[0])
    away = calc("SUBTRACT", calc("ABSOLUTE", place_.outputs[0], 0), float(joints[0]))
    high = calc("SUBTRACT", place_.outputs[2], float(joints[2]))
    distance = calc("SQRT", calc("ADD", calc("MULTIPLY", away, away), calc("MULTIPLY", high, high)), 0)
    sign = nodes.new("ShaderNodeAttribute")
    sign.attribute_name = "crease"
    eye = calc("GREATER_THAN", sign.outputs["Fac"], 0.9)
    picture = blend((0.5, 0.45, 0.41), (0.075, 0.045, 0.022), calc("LESS_THAN", distance, 0.0059))
    picture = blend(picture.outputs[2], (0.008, 0.007, 0.006), calc("LESS_THAN", distance, 0.0026))
    arch = calc("ABSOLUTE", calc("ADD", calc("SUBTRACT", high, 0.0175), calc("MULTIPLY", calc("MULTIPLY", away, away), 9.0)), 0)
    brow = calc("MULTIPLY", calc("MAXIMUM", calc("SUBTRACT", 1.0, calc("DIVIDE", arch, 0.0048)), 0.0), calc("LESS_THAN", calc("ABSOLUTE", away, 0), 0.02))
    face = blend(nodes[names[0]].outputs[2], (0.05, 0.03, 0.02), calc("MULTIPLY", brow, 0.85))
    final = blend(face.outputs[2], picture.outputs[2], eye)
    orm = nodes[names[1]]
    links.new(calc("SUBTRACT", orm.inputs[1].links[0].from_socket, calc("MULTIPLY", eye, 0.35)), orm.inputs[1])
    names[0] = final.name
    material.node_tree["parts"] = names
    return material


def both(name, *values, **options):
    """The same cloth for simple parts and for garments with real folds, which need less painted ones."""
    fine = {**options, "cut": True, "folds": options.get("folds", 0.0022) * 0.45, "rib": 0.0}
    return {name: fabric(name, *values, **options), name + "_cut": fabric(name + "_cut", *values, **fine)}


def raider_surfaces():
    return {
        **both("jacket", (0.2, 0.135, 0.075), 0.93, folds=0.0034, stitches=0.5, wear=0.5, dirt=0.3, faded=(1.35, 1.32, 1.28)),
        **both("trousers", (0.074, 0.079, 0.082), 0.94, folds=0.0032, stitches=0.45, wear=0.45, dirt=0.3, mud=0.6, faded=(1.5, 1.47, 1.42)),
        "vest": fabric("vest", (0.21, 0.185, 0.115), 0.92, folds=0.0016, weave=0.0005, stitches=0.45, wear=0.6, dirt=0.4),
        "gear": fabric("gear", (0.032, 0.031, 0.03), 0.62, folds=0.0004, weave=0.0002, wear=0.75, faded=(2.0, 1.9, 1.8), dirt=0.35),
        **both("glove", (0.038, 0.034, 0.031), 0.93, folds=0.0016, weave=0.0005, stitches=0.4, wear=0.35, dirt=0.15, rib=0.0052, faded=(1.7, 1.6, 1.5)),
        **both("boots", (0.07, 0.041, 0.022), 0.7, folds=0.0016, weave=0.0002, stitches=0.5, wear=0.75, dirt=0.45, mud=0.3),
        "sole": fabric("sole", (0.028, 0.025, 0.022), 0.85, folds=0.0, wear=0.4, mud=0.2),
        "skin": skin("skin", (0.42, 0.24, 0.16)),
        "team": fabric("team", (0.62, 0.62, 0.6), 0.93, folds=0.0026, weave=0.0005, stitches=0.0, wear=0.3, dirt=0.25, faded=(1.3, 1.3, 1.3)),
    }


def unit_surfaces():
    return {
        **both("jacket", (0.042, 0.052, 0.07), 0.9, folds=0.0026, stitches=0.5, wear=0.3, dirt=0.2, faded=(1.5, 1.5, 1.5)),
        **both("trousers", (0.042, 0.051, 0.067), 0.9, folds=0.0027, stitches=0.5, wear=0.35, dirt=0.25, mud=0.12, faded=(1.55, 1.5, 1.45)),
        "vest": fabric("vest", (0.024, 0.028, 0.034), 0.86, folds=0.0012, weave=0.00055, stitches=0.6, wear=0.45, dirt=0.2, faded=(1.7, 1.7, 1.7)),
        "gear": fabric("gear", (0.02, 0.021, 0.023), 0.5, folds=0.0002, weave=0.00015, wear=0.7, dirt=0.25, faded=(1.5, 1.5, 1.5)),
        **both("glove", (0.023, 0.024, 0.027), 0.86, folds=0.0014, weave=0.0004, stitches=0.4, wear=0.3, dirt=0.15, rib=0.0052, faded=(1.7, 1.7, 1.7)),
        "helmet": fabric("helmet", (0.062, 0.07, 0.082), 0.56, folds=0.0, weave=0.0001, wear=0.8, dirt=0.4, faded=(1.4, 1.4, 1.4)),
        **both("boots", (0.024, 0.023, 0.023), 0.52, folds=0.0013, weave=0.00015, stitches=0.4, wear=0.55, dirt=0.3, mud=0.04),
        "sole": fabric("sole", (0.018, 0.018, 0.018), 0.8, folds=0.0, wear=0.4, mud=0.15),
        "skin": skin("skin", (0.46, 0.28, 0.2)),
        "lens": fabric("lens", (0.02, 0.028, 0.034), 0.12, folds=0.0, weave=0.0, wear=0.25, dirt=0.12, metallic=0.55),
        "team": fabric("team", (0.62, 0.62, 0.6), 0.9, folds=0.0012, weave=0.0004, stitches=0.0, wear=0.25, dirt=0.15, faded=(1.3, 1.3, 1.3)),
    }


BUILDERS = {"raider": (raider, raider_surfaces), "operator": (unit, unit_surfaces)}
