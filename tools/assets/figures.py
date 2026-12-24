"""The two sides of the base game, both designed for it: raiders in worn work clothes and a unit in heavy protection.

The body below is a real human (human.py), the clothes hang on it (outfit.py), the equipment lies on the clothes.
The figure looks towards +Y, its right side is +X.
"""
from fabric import *  # noqa: F403
from fabric import cloth as fabric
from emblems import as_image, fox, tower
from human import SIDES, Human
from outfit import *  # noqa: F403
from outfit import apply, arm_way, bell, boots, coordinates, jacket, lighter, lining, mark, piece, place, ramp, trousers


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
            weights = np.array([np.average([self.human.weights[index] for _, index, _ in near], axis=0, weights=[1 / (far + 0.01) for *_, far in near])
                                for near in (self.skin.find_n(p, 28) for p in points)])
        for column in np.nonzero(weights.max(axis=0) > 0.02)[0]:
            group = item.vertex_groups.new(name=names[column])
            for index in np.nonzero(weights[:, column] > 0.01)[0]:
                group.add([int(index)], float(weights[index, column]), "REPLACE")
        return item

    def add(self, item, rigid=False, bones=None):
        self.bind(item, rigid, bones)
        self.parts.append(item)
        return item

    def cut(self, item, count, keep=None):
        """A garment: its light copy goes into the game, the fine one is kept for the pictures."""
        light = lighter(item, count, item.name, keep)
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
        items = [pad(center, size, self.m[material], turn=turn, bevel=bevel, segments=3, taper=0.06)]
        if flap and closure == "buckle":
            high = height * flap
            items.append(pad(at(0, 0.0025, (height - high) / 2 + 0.003), (width * 1.05, depth * 1.06, high), self.m[material], turn=turn, bevel=bevel * 0.8, segments=2))
            # Strap over the lid, its loose end hangs below the buckle
            items.append(pad(at(0, depth / 2 + 0.0035, height * 0.12), (0.02, 0.0045, height * 0.74), self.m["vest_web"], turn=turn, bevel=0.001, segments=1))
            items += self.buckle_parts(at, (0, depth / 2 + 0.0065, height / 2 - high - 0.004), turn, 0.026)
            items.append(pad(at(0.003, depth / 2 + 0.006, -height * 0.29), (0.017, 0.003, height * 0.16), self.m["vest_web"], turn=(turn[0] + 5, turn[1] + 4, turn[2]), bevel=0.001, segments=1))
        elif flap:
            high = height * flap
            items.append(pad(at(0, 0.0025, (height - high) / 2 + 0.003), (width * 1.05, depth * 1.06, high), self.m[material], turn=turn, bevel=bevel * 0.8, segments=2))
            items.append(pad(at(0, depth / 2 + 0.004, height / 2 - high - 0.002), (min(0.022, width * 0.34), 0.005, 0.03), self.m[closure], turn=turn, bevel=0.0015, segments=1))
            # Tab of webbing to open it
            items.append(pad(at(0, depth / 2 + 0.0055, height / 2 - high - 0.021), (min(0.016, width * 0.26), 0.003, 0.02), self.m["vest_web"], turn=(turn[0] - 9, turn[1], turn[2]), bevel=0.001, segments=1))
        if not bones:
            near = self.skin.find_n(Vector(center), 24)
            weights = np.mean([self.human.weights[index] for _, index, _ in near], axis=0)
            bones = {self.human.names[i]: float(weights[i]) for i in np.nonzero(weights > 0.02)[0]}
        for item in items:
            self.add(item, bones=bones)

    def buckle_parts(self, at, place_, turn, width):
        """Side release buckle: two halves with a gap between them and the arms at both sides."""
        x, y, z = place_
        long = width * 1.25
        parts = [pad(at(x, y, z + long * 0.29), (width, 0.0065, long * 0.42), self.m["gear"], turn=turn, bevel=0.0016, segments=1),
                 pad(at(x, y, z - long * 0.31), (width * 0.94, 0.0055, long * 0.34), self.m["gear"], turn=turn, bevel=0.0014, segments=1),
                 pad(at(x, y - 0.0005, z - long * 0.02), (width * 0.5, 0.004, long * 0.3), self.m["gear"], turn=turn, bevel=0.0008, segments=1)]
        for side in (-1, 1):
            parts.append(pad(at(x + side * width * 0.43, y, z - long * 0.03), (width * 0.11, 0.0055, long * 0.24), self.m["gear"], turn=(turn[0], turn[1] - side * 7, turn[2]), bevel=0.001, segments=1))
        return parts

    def buckle_on(self, tree, point, width=0.03, tilt=0.0, bones=None):
        """Buckle on a strap that is already there."""
        place_, normal, _, _ = tree.find_nearest(Vector(point))
        if (Vector(point) - place_).dot(normal) < 0:
            normal = -normal
        turn = facing(normal)
        turn = (turn[0], tilt, turn[2])
        way = Euler([math.radians(v) for v in turn]).to_matrix()
        for item in self.buckle_parts(lambda x, y, z: place_ + way @ Vector((x, y, z)), (0, 0.003, 0), turn, width):
            self.add(item, rigid=not bones, bones=bones)

    def cable(self, points, radius=0.0026, material="sole", bones=None, rings=14, sides=6):
        return self.tube(material, points, [(radius, radius)] * len(points), bones=bones, rings=rings, sides=sides)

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

def head(k, count=2600, wide=0.05, high=0.0205):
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


def oval(points, centre, along, out, long, wide):
    """Distance from the border of an oval on the back of the hand, negative inside. Only what faces outwards counts."""
    across = np.cross(along, out)
    across /= np.linalg.norm(across)
    way = points - centre
    a, c, high = way @ along, way @ across, way @ out
    far = (np.sqrt((np.abs(a) / long) ** 2.6 + (np.abs(c) / wide) ** 2.6) - 1) * min(long, wide)
    return np.where((high > -0.004) & (np.abs(a) < 0.05) & (np.abs(c) < 0.05), far, 0.1)


def hands(k, bare, count=1000):
    """Gloves of several pieces: leather in the palm and on the fingertips, pads on knuckles and fingers, a strap at the wrist.

    bare: without fingertips.
    """
    human = k.human
    middle = human.points[human.faces].mean(axis=1)
    way, *_, upper, lower = arm_way(human, middle)
    names = human.names
    for tail, side in SIDES:
        mirror = np.array((side, 1, 1))
        joint = {(i, j): human.joints[f"r-finger-{i}-{j}"] * mirror for i in range(1, 6) for j in range(1, 5)}
        mine = (middle[:, 0] * side > 0.3) & ((way > upper + lower - 0.05) & (human.share("hand", "lower_arm")[human.faces].mean(axis=1) > 0.5) | (human.share("hand")[human.faces].mean(axis=1) > 0.5))
        tips = sum(human.weights[:, names.index(f"hand_{finger}_3{tail}")] + human.weights[:, names.index(f"hand_{finger}_2{tail}")] * (0.35 if finger != "thumb" else 0.0) for finger in ("thumb", "index", "middle", "ring", "pinky"))[human.faces].mean(axis=1)
        wrist = human.joints["r-hand"] * mirror
        reach = np.mean([joint[i, 1] for i in (2, 3, 4, 5)], axis=0) - wrist
        long = np.linalg.norm(reach)
        reach = reach / long
        broad = joint[2, 1] - joint[5, 1]
        back = np.cross(broad, reach) * side
        back /= np.linalg.norm(back) * (1 if back[2] > 0 else -1)

        def outer(i, j):
            """Direction to the back of one finger."""
            a = joint[i, j + 1] - joint[i, j]
            a = a / np.linalg.norm(a)
            # The thumb is turned: its back looks to the front and up.
            out = back if i > 1 else back * 0.55 + broad / np.linalg.norm(broad) * 0.8
            out = out - a * (out @ a)
            return a, out / np.linalg.norm(out)

        def room(p, share):
            return 0.0016 + 0.002 * ramp(-np.linalg.norm(p - wrist, axis=1), -0.05, -0.02)

        glove = piece(human, mine & (tips < 0.5) if bare else mine, "glove" + tail, k.m["glove_cut"], room, 2)
        points = coordinates(glove)
        across = points - wrist
        to_back = np.sum(across * np.array([side * 0.75, -0.2, 0.62]), axis=1)
        mark(glove, seam=np.clip(np.abs(to_back - 0.004) + 0.001, 0, 0.2), along=np.linalg.norm(across, axis=1), crease=np.full(len(points), 0.45))
        apply(glove, "SUBSURF", levels=2)
        points, normals = coordinates(glove), coordinates(glove, "normal")

        # Pads: one on every knuckle, one on the first parts of the fingers, a large one on the back of the hand
        far = np.full(len(points), 0.1)
        height = np.zeros(len(points))

        def raise_(centre, along, out, long_, wide, high, groove=0.0):
            distance = oval(points, centre, along, out, long_, wide)
            far[:] = np.minimum(far, distance)
            ribs = 1 - groove * bell(((points - centre) @ along + 0.0045) % 0.009 - 0.0045, 0.0011)
            height[:] = np.maximum(height, high * ramp(-distance, -0.0004, 0.0013) * ribs)

        for i in range(2, 6):
            a, out = outer(i, 1)
            thin = 0.86 if i == 5 else 1.0
            raise_(joint[i, 1] + out * 0.006 - reach * 0.001, unit3(reach + a * 0.6), out, 0.0105 * thin, 0.0082 * thin, 0.0036 if bare else 0.0052)
            raise_(joint[i, 1] * 0.42 + joint[i, 2] * 0.58, a, out, 0.0105 * thin, 0.0062, 0.0017, 0.5)
            if not bare:
                a, out = outer(i, 2)
                raise_(joint[i, 2] * 0.5 + joint[i, 3] * 0.5, a, out, 0.0075 * thin, 0.0058, 0.0014, 0.5)
        a, out = outer(1, 2)
        raise_(joint[1, 2] * 0.5 + joint[1, 3] * 0.5, a, out, 0.0105, 0.0072, 0.0016, 0.5)
        raise_(wrist + reach * long * 0.5 + back * 0.008, reach, back, 0.022, 0.0255, 0.0014, 0.75)
        # Palm and the inner side of the fingers of leather, cut out along the lines of the hand
        hand_ = ramp((points - wrist) @ reach, 0.004, 0.012)
        inner = (normals @ back + 0.32) * 0.016
        inner = np.where((points - wrist) @ reach > 0.004, inner, 0.05) + 0.0015 * np.sin((points - wrist) @ reach * 90)
        panel = np.maximum(ramp(-far, -0.0006, 0.0006), ramp(-inner, -0.0008, 0.0008) * hand_)
        height = np.maximum(height, 0.0007 * ramp(-inner, -0.0006, 0.0008) * hand_)
        place(glove, points + normals * height[:, None])
        nearest = np.where(np.abs(far) < np.abs(inner), far, inner)
        glove.data.attributes["seam2"].data.foreach_set("value", np.clip(nearest, -0.2, 0.2).astype(np.float32))
        glove.data.attributes["crease"].data.foreach_set("value", np.maximum(0.75 * (1 - panel), 0.25).astype(np.float32))
        glove.data.attributes.new("panel", "FLOAT", "POINT").data.foreach_set("value", panel.astype(np.float32))
        lining(glove, 0.008 if bare else 0.012, 0.002)
        k.cut(glove, count if not bare else count * 0.7)
        # Strap around the wrist with a tab to pull at
        on = tree_of(glove)
        only = {"hand" + tail: 0.6, "lower_arm_twist" + tail: 0.4}
        k.band("gear_web", Vector(wrist) + Vector(reach) * 0.0, Vector(reach), 0.021, on, bones=only, count=22, thickness=0.0032, across=2, front=tuple(back), reach=0.06, inside=True, sink=0.001)
        k.band("gear", Vector(wrist) + Vector(reach) * 0.0, Vector(reach), 0.0245, on, bones=only, count=7, thickness=0.0055, across=2, part=(-38, 34), front=tuple(back), reach=0.06, inside=True, sink=0.001)
        if bare:
            fingers = piece(human, mine & (tips > 0.25), "fingers" + tail, k.m["skin"], lambda p, s: np.full(len(p), -0.0002), 0)
            mark(fingers, seam=np.full(len(fingers.data.vertices), 0.2), along=coordinates(fingers)[:, 2], crease=np.zeros(len(fingers.data.vertices)))
            apply(fingers, "SUBSURF", levels=1)
            points, normals = coordinates(fingers), coordinates(fingers, "normal")
            nail, sunk = np.zeros(len(points)), np.zeros(len(points))
            for i in range(1, 6):
                a, out = outer(i, 3)
                size = {1: 1.2, 5: 0.82}.get(i, 1.0)
                border = oval(points, joint[i, 4] - a * 0.0062 * size + out * 0.004, a, out, 0.0062 * size, 0.0048 * size)
                border = np.where(normals @ out > 0.1, border, 0.1)
                nail = np.maximum(nail, ramp(-border, -0.0003, 0.0004))
                sunk = np.maximum(sunk, bell(border - 0.0004, 0.0007))
                # Skin over the last joint lies in small folds.
                sunk = np.maximum(sunk, 0.55 * sum(bell((points - joint[i, 3]) @ a - shift, 0.0005) for shift in (-0.002, 0.0, 0.002)) * (normals @ out > 0.2) * (np.linalg.norm(points - joint[i, 3], axis=1) < 0.012))
            place(fingers, points + normals * (0.0004 * nail - 0.0006 * sunk)[:, None])
            fingers.data.attributes.new("panel", "FLOAT", "POINT").data.foreach_set("value", nail.astype(np.float32))
            fingers.data.attributes["hem"].data.foreach_set("value", np.full(len(points), 0.2, np.float32))
            k.cut(fingers, count * 0.55)


def unit3(vector):
    return np.asarray(vector) / np.linalg.norm(vector)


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
        # Rows on the shaft are looked for from the front, those on the instep from above.
        shaft = np.linspace(high - 0.03, 0.17, 6 if high > 0.25 else 2)
        rows = [((0, -1, 0), 0.0, z) for z in shaft] + [((0, 0, -1), y, 0.0) for y in np.linspace(0.078, 0.128, 4)]
        for i, (way, y, z) in enumerate(rows):
            turn, points = 1 if i % 2 else -1, []
            for step in (-1, 0, 1):
                lean = 0.006 * step * turn
                start = Vector(((x0 + 0.021 * step) * side, y + lean if y else 0.3, 0.4 if y else z + lean))
                hit = on.ray_cast(start, Vector(way), 0.5)[0]
                if hit:
                    points.append(tuple(hit))
            if len(points) == 3:
                k.strap("gear", points, 0.0055, on, count=5, thickness=0.0055, across=2, smooth=0)


def keep_shoulders(human, garment):
    """The round of the shoulder is seen against the sky, so it keeps more triangles."""
    p = coordinates(garment) * 1.0
    p[:, 0] = np.abs(p[:, 0])
    away = np.linalg.norm(p - human.joints["r-shoulder"], axis=1)
    return 0.25 + 0.75 * ramp(-away, -0.15, -0.09) * ramp(p[:, 2], human.joints["r-shoulder"][2] - 0.02, human.joints["r-shoulder"][2] + 0.02)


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
    lining(pants, 0.022, 0.009)
    sleeves, trunk = tree_of(coat), trunk_of(k, coat)
    lining(coat, 0.02, 0.009)
    k.cut(pants, 6300)
    k.cut(coat, 8600, keep_shoulders(human, coat))
    mask, centre = head(k)
    hands(k, bare=True)
    k.around("glove", tree_of(mask, piece(human, human.share("neck", "head")[human.faces].mean(axis=1) > 0.4, "throat", k.m["skin"], lambda p, s: np.zeros(len(p)), 0)), [1.5, 1.525, 1.555, 1.58], room=[0.005, 0.004, 0.004, 0.001], sides=36, hollow=0.6, middle=(0.0, -0.005))
    bpy.data.objects.remove(bpy.data.objects["throat"])

    # Zip with its flap, collar, pockets
    k.strap("jacket", line_on(trunk, [(0.012, z) for z in (1.47, 1.4, 1.3, 1.2, 1.1, 1.0, 0.915)]), 0.055, trunk, count=24, thickness=0.009, across=4, smooth=4)
    k.strap("gear", line_on(trunk, [(-0.02, z) for z in (1.47, 1.4, 1.3, 1.2, 1.1, 1.0, 0.915)]), 0.01, trunk, count=24, thickness=0.0095, across=2, smooth=4)
    k.band("jacket", (0, -0.02, 0.917), (0, 0.02, 1), 0.062, trunk, count=60, thickness=0.0125, reach=0.5, folds=0.0015, even=5)
    for side in (-1, 1):
        k.band("jacket", (0, -0.02, 1.02), (0, 0, 1), 0.052, trunk, count=16, thickness=0.011, across=5, part=(16, 46) if side > 0 else (-46, -16), reach=0.5, even=14)
    for tail, side in SIDES:
        p, way = limb(human, "lower_arm", 0.87, side)
        k.band("jacket", p, way, 0.045, sleeves, count=36, thickness=0.0075, reach=0.14, inside=True)
        p, way = limb(human, "upper_arm", 0.42, side)
        k.band("team", p, way, 0.075, sleeves, bones={"upper_arm" + tail: 1}, even=3, count=38, thickness=0.0085, across=5, folds=0.002, reach=0.14, inside=True)
        # Patch on the elbow
        p, way = limb(human, "upper_arm", 0.99, side)
        k.band("glove", p, way + limb(human, "lower_arm", 0, side)[1], 0.11, sleeves, even=4, count=14, thickness=0.004, across=7, part=(-48, 48), front=(0.3 * side, -1, -0.5), reach=0.14, inside=True)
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
           [(0.012, 0.014), (0.021, 0.024), (0.028, 0.029), (0.032, 0.032), (0.028, 0.029), (0.021, 0.024), (0.012, 0.014)], up=(0, 0, 1), rings=34, sides=18, folds=0.008, crease=[0.6] * 7, seed=8.2, seam=200, name="hood")
    hood = k.parts[-1]
    k.tube("jacket", [(-0.012, back(1.49, 0.012), 1.505), (-0.008, back(1.45, 0.022), 1.455), (0.0, back(1.4, 0.024), 1.4), (0.004, back(1.35, 0.016), 1.352), (0.006, back(1.32, 0.004), 1.325)],
           [(0.022, 0.09), (0.028, 0.11), (0.027, 0.105), (0.02, 0.076), (0.007, 0.03)], rings=14, sides=22, power=2.3, folds=0.009, crease=[0.7] * 5, seed=5.5, name="hood")
    neck = tree_of(coat, *[part for part in k.parts if part.data.materials[0].name == "glove"])
    k.around("team", neck, [1.485, 1.5, 1.518, 1.536, 1.552, 1.566], room=[0.017, 0.022, 0.024, 0.02, 0.013, 0.005], sides=40, hollow=0.0, folds=0.008, seed=6.1, middle=(0.0, -0.008), hem=(True, True), crease=0.9, seam=190, limit=0.092)
    chest = lambda z, out: spot(trunk, 0, z)[0].y + out  # noqa: E731
    k.tube("team", [(0.004, chest(1.5, 0.026), 1.535), (0.003, chest(1.47, 0.034), 1.49), (0.001, chest(1.43, 0.026), 1.44), (0.0, chest(1.39, 0.019), 1.395), (0.002, chest(1.355, 0.014), 1.358)],
           [(0.01, 0.062), (0.014, 0.078), (0.012, 0.06), (0.008, 0.034), (0.004, 0.008)], rings=15, sides=20, power=2.2, folds=0.007, crease=[0.8, 1, 0.8, 0.6, 0.3], seed=2.2)

    # Harness of old canvas, everything a little crooked
    k.band("vest", (0, -0.02, 1.205), (0.03, 0.02, 1), 0.055, trunk, even=4, count=40, thickness=0.006, reach=0.5)
    belt = k.parts[-1]
    over = tree_of(coat, belt)
    for side in (-1, 1):
        k.strap("vest", [*line_on(over, [(side * 0.1, 1.24), (side * 0.105, 1.33), (side * 0.11, 1.41)]), *over_shoulder(over, side * 0.117, (0.02, -0.02, -0.06, -0.1)), *line_on(over, [(side * 0.09, 1.42), (side * 0.035, 1.33), (-side * 0.05, 1.23)], True)], 0.038, over, count=30, thickness=0.0055, smooth=5)
        on = tree_of(k.parts[-1])
        place_, normal, _, _ = on.find_nearest(Vector((side * 0.105, 0.35, 1.35 + side * 0.012)))
        k.buckle_on(on, place_ + (normal if normal.y > 0 else -normal) * 0.05, 0.042, tilt=side * 4)
    front = trunk_of(k, coat, belt)
    for i, (angle, tilt) in enumerate(((-34, 7), (-3, 1), (28, -5))):
        k.pouch_on(front, angle, 1.19 + (0.006 if i == 1 else 0), (0.078, 0.038, 0.165), tilt=tilt, flap=0.34 if i < 2 else 0, closure="buckle")
    # The third pouch is open, the magazine can be seen.
    k.pad_on(front, 28, 1.28, (0.056, 0.023, 0.07), out=0.008, tilt=-5, bevel=0.004)
    k.pouch_on(front, 74, 1.175, (0.075, 0.06, 0.115), flap=0.4, bevel=0.016, closure="buckle")
    k.pouch_on(front, -78, 1.185, (0.06, 0.04, 0.095), flap=0.45, bevel=0.01)
    k.pouch_on(trunk, -128, 0.98, (0.19, 0.07, 0.15), flap=0.55, bevel=0.02, tilt=4, closure="buckle")
    k.pad_on(trunk, 92, 1.0, (0.052, 0.028, 0.105), bevel=0.007)
    raider_details(k, sleeves, trunk, over, front, mask)
    return k


def raider_details(k, sleeves, trunk, over, front, mask):
    """What makes a bag of old things: radio with a cable, knife, tape, cord, goggles, and the sign of the fox."""
    human, chest = k.human, {"chest": 1}
    # Magazine that looks out of the open pouch, with tape around it
    spot_, normal = spot(front, 28, 1.29)
    k.pad("vest_tape", spot_ + normal * 0.0175, (0.06, 0.0275, 0.016), turn=(facing(normal)[0], -5, facing(normal)[2]), bevel=0.003, segments=1, bones=chest)
    # Radio on the left strap, its cable goes to the collar
    place_, normal = spot(over, -24, 1.365)
    flat = Vector((normal.x, normal.y, normal.z * 0.3)).normalized()
    turn = facing(flat)
    k.pad("gear", place_ + flat * 0.018, (0.05, 0.03, 0.082), turn=turn, bevel=0.005, bones=chest)
    k.pad("vest_web", place_ + flat * 0.0345, (0.053, 0.004, 0.018), turn=turn, bevel=0.001, segments=1, bones=chest)
    top = place_ + flat * 0.018 + Vector((0, 0, 0.04))
    k.tube("gear", [top + Vector((-0.012, 0, -0.002)), top + Vector((-0.012, 0, 0.012))], [(0.0055, 0.0055), (0.005, 0.005)], bones=chest, rings=2, sides=8)
    k.tube("sole", [top + Vector((0.013, 0, 0)), top + Vector((0.013, -0.002, 0.05)), top + Vector((0.016, -0.008, 0.12))], [(0.0046, 0.0046), (0.0036, 0.0036), (0.0026, 0.0026)], bones=chest, rings=4, sides=6)
    k.cable([top + Vector((-0.002, 0.006, -0.002)), top + Vector((-0.004, 0.02, 0.018)), top + Vector((0.03, 0.018, 0.03)), top + Vector((0.055, 0.004, 0.062)), top + Vector((0.062, -0.02, 0.1))], 0.0024, bones=chest, rings=12)
    # Knife in its sheath, upside down on the right strap
    place_, normal = spot(over, 23, 1.375)
    turn = facing(normal)
    k.pad("boots", place_ + normal * 0.011, (0.03, 0.014, 0.1), turn=(turn[0], -14, turn[2]), bevel=0.005, segments=1, taper=0.25, bones=chest)
    k.pad("sole", place_ + normal * 0.013 + Vector((-0.02, 0, -0.078)), (0.021, 0.017, 0.07), turn=(turn[0], -14, turn[2]), bevel=0.006, bones=chest)
    k.pad("vest_web", place_ + normal * 0.0135 + Vector((-0.006, 0, -0.022)), (0.036, 0.015, 0.013), turn=(turn[0], -14, turn[2]), bevel=0.002, segments=1, bones=chest)
    # Patches: the fox on the shoulder and on the bag behind
    p, way = limb(human, "upper_arm", 0.16, -1)
    outside = (Vector((-1, 0, 0.7)) - way * way.dot(Vector((-1, 0, 0.7)))).normalized()
    k.band("vest_patch", p, way, 0.066, sleeves, count=6, thickness=0.0035, across=4, part=(-31, 31), front=tuple(outside), reach=0.14, inside=True, sink=0.001)
    # Cords of the hood with stoppers
    for side in (-1, 1):
        start = line_on(trunk, [(side * 0.05, 1.475)], out=0.012)[0]
        low = line_on(trunk, [(side * 0.058, 1.4 + side * 0.012)], out=0.007)[0]
        k.cable([start, tuple(Vector(start).lerp(Vector(low), 0.5) + Vector((side * 0.004, 0.004, 0))), low], 0.0023, "vest", rings=6)
        k.pad("gear", Vector(low) + Vector((0, 0.002, 0.012)), (0.011, 0.011, 0.016), bevel=0.003, segments=1)
    # Goggles pushed up over the mask
    p = coordinates(mask)
    only = {"head": 1}
    on = tree_of(mask)
    eye = human.joints["r-eye"]
    high = eye[2] + 0.064
    k.band("gear_web", (0, 0.005, high - 0.004), (0, -0.2, 1), 0.024, on, bones=only, count=30, thickness=0.0035, across=2, reach=0.3)
    rim = p[(np.abs(p[:, 0]) < 0.02) & (np.abs(p[:, 2] - high) < 0.012), 1].max()
    for side in (-1, 1):
        c, look = Vector((side * 0.033, rim - 0.006, high + 0.002)), Vector((side * 0.3, 1, 0.42)).normalized()
        k.tube("gear", [c - look * 0.018, c - look * 0.002, c + look * 0.007, c + look * 0.008], [(0.024, 0.033), (0.0245, 0.0335), (0.0225, 0.0315), (0.0195, 0.0285)], bones=only, up=(0, 0, 1), rings=6, sides=32)
        k.tube("gear_glass", [c + look * 0.0055, c + look * 0.0095], [(0.0205, 0.0295), (0.012, 0.018)], bones=only, up=(0, 0, 1), rings=3, sides=32)
    k.pad("gear", (0, rim + 0.005, high + 0.002), (0.016, 0.008, 0.011), bones=only, turn=(20, 0, 0), bevel=0.003, segments=1)
    # Tools on the belt: a roll of tape and a short coil of cord on a hook
    place_, normal = spot(trunk, 122, 1.0)
    flat = Vector((normal.x, normal.y, 0)).normalized()
    c = place_ + flat * 0.022
    ring = [c + Vector((flat.y, -flat.x, 0)) * 0.034 * math.sin(t) + Vector((0, 0, 0.042 * math.cos(t))) for t in np.linspace(0, 2 * math.pi, 15)]
    for shift, size in ((-0.007, 0.0062), (0.002, 0.0066), (0.011, 0.0058)):
        k.tube("vest_web", [tuple(q + flat * shift + Vector((0, 0, shift * 0.4))) for q in ring], [(size, size)] * len(ring), bones={"hips": 0.6, "spine": 0.4}, rings=30, sides=8)
    k.pad("boots", c + Vector((0, 0, 0.034)), (0.02, 0.036, 0.022), turn=facing(flat), bevel=0.003, segments=1, bones={"hips": 0.6, "spine": 0.4})


def helmet(k, mask, centre):
    """Shell with a cut out for the ears, rails, visor that is folded up and a band in the color of the team."""
    p = coordinates(mask)
    top, wide, front, rear = p[:, 2].max(), np.abs(p[p[:, 2] > centre.z + 0.03, 0]).max(), p[p[:, 2] > centre.z + 0.03, 1].max(), p[p[:, 2] > centre.z, 1].min()
    middle = Vector((0, (front + rear) / 2, centre.z - 0.004))
    size = (wide + 0.026, (front - rear) / 2 + 0.024, top - middle.z + 0.022)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=48, v_segments=28, radius=1)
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
        k.tube("gear", [(side * (wide - 0.004), y, h), (side * (wide + 0.02), y, h), (side * (wide + 0.034), y, h), (side * (wide + 0.04), y, h + 0.001)], [(0.041, 0.031), (0.041, 0.031), (0.035, 0.026), (0.016, 0.012)], bones=only, up=(0, 0, 1), power=2.7, rings=6, sides=24)
        k.tube("gear", [(side * (wide + 0.006), y + 0.02, h - 0.03), (side * (wide - 0.008), y + 0.055, h - 0.07), (side * 0.045, y + 0.09, h - 0.098), (0, y + 0.1, h - 0.103)], [(0.008, 0.0028)] * 4, bones=only, up=(0, 0.6, 1), rings=8, sides=6)
    for side in (-1, 1):
        for y_, z_ in ((middle.y - 0.055, z + 0.064), (middle.y - 0.075, z + 0.004)):
            hit, normal, _, _ = on.ray_cast(Vector((side * 0.4, y_, z_)), Vector((-side, 0, 0)), 0.5)
            if hit:
                normal = normal if normal.x * side > 0 else -normal
                k.tube("gear_metal", [hit - normal * 0.001, hit + normal * 0.0018, hit + normal * 0.0024], [(0.0062, 0.0062), (0.0058, 0.0058), (0.003, 0.003)], bones=only, rings=3, sides=12)
    # Soft fields where other things can be stuck to the shell
    hit, normal, _, _ = on.ray_cast(Vector((0, middle.y - 0.045, z + 0.4)), Vector((0, 0, -1)), 0.5)
    if hit:
        k.strap("vest_pile", [(hit.x, hit.y - 0.05, hit.z + 0.02), (hit.x, hit.y, hit.z + 0.03), (hit.x, hit.y + 0.05, hit.z + 0.02)], 0.055, on, bones=only, count=6, thickness=0.0016, across=4, smooth=0)
    y, h = k.human.joints["head"][1] - 0.012, k.human.joints["head"][2] + 0.03
    k.tube("gear", [(-wide - 0.018, y + 0.025, h - 0.028), (-wide - 0.01, y + 0.07, h - 0.05), (-wide + 0.02, y + 0.115, h - 0.06), (-0.034, y + 0.134, h - 0.058)], [(0.004, 0.004)] * 3 + [(0.009, 0.006)], bones=only, up=(0, 0, 1), rings=9, sides=7)
    # Visor: curved shield that stands off the helmet
    bm = bmesh.new()
    front_, back = [], []
    for i in range(7):
        for rows, less in ((front_, 0.0), (back, 0.005)):
            line = []
            for j in range(29):
                turn = -1 + j / 14
                a = math.radians(68 * turn)
                t = i / 6 * (1 - 0.62 * abs(turn) ** 3.2)
                far = size[1] + 0.024 - less - 0.006 * t - 0.034 * t * t
                line.append(bm.verts.new((math.sin(a) * (far - size[1] + size[0]), middle.y + math.cos(a) * far, z + 0.044 + 0.082 * t)))
            rows.append(line)
    for rows in (front_, back):
        for a, b in zip(rows, rows[1:]):
            for j in range(28):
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
    k.tube("gear", rim, [(0.0055, 0.0055)] * len(rim), bones=only, up=(0, 0, 1), power=3.5, rings=29, sides=6)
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
    k.cut(pants, 6000)
    # The trunk is below the vest: nobody needs its folds.
    light = k.cut(shirt, 5600, keep_shoulders(human, shirt))
    p = coordinates(light)
    way = arm_way(human, p)[0]
    bm = bmesh.new()
    bm.from_mesh(light.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if way[v.index] < -0.05 and 1.15 < v.co.z < 1.33], context="VERTS")
    bm.to_mesh(light.data)
    bm.free()
    mask, centre = head(k, 1700)
    hands(k, bare=False, count=1150)
    helmet(k, mask, centre)
    k.around("glove", tree_of(mask, piece(human, human.share("neck", "head")[human.faces].mean(axis=1) > 0.4, "throat", k.m["skin"], lambda p, s: np.zeros(len(p)), 0)), [1.48, 1.525, 1.555, 1.58], room=[0.006, 0.005, 0.004, 0.001], sides=34, hollow=0.6, middle=(0.0, -0.005))
    bpy.data.objects.remove(bpy.data.objects["throat"])

    # Heavy vest: closed carrier, on top of it the plates
    carrier = k.around("vest", trunk, [1.075, 1.105, 1.17, 1.24, 1.31, 1.36], room=[0.016, 0.02, 0.02, 0.018, 0.015, 0.01], sides=36, hollow=0.0, folds=0.0025, crease=0.5, hem=(True, True))
    base = trunk_of(k, shirt, carrier)
    plates = []
    for behind, levels in ((False, (1.125, 1.2, 1.28, 1.36, 1.42, 1.455)), (True, (1.12, 1.2, 1.28, 1.36, 1.43, 1.48))):
        k.strap("vest", line_on(base, [(0, z) for z in levels], behind), 0.27, base, count=11, thickness=0.024, across=9, smooth=2, bulge=0.004)
        plates.append(k.parts[-1])
    front, rear = plates
    whole, shoulders = trunk_of(k, shirt, carrier, front, rear), tree_of(shirt, carrier, front, rear)
    for side in (-1, 1):
        k.strap("vest", [*line_on(whole, [(side * 0.095, 1.37), (side * 0.1, 1.42)]), *over_shoulder(shoulders, side * 0.112, (0.03, -0.01, -0.05, -0.09)), *line_on(whole, [(side * 0.1, 1.44), (side * 0.095, 1.39)], True)], 0.062, shoulders, count=28, thickness=0.013, across=4, smooth=6, even=12)
        k.pad_on(tree_of(k.parts[-1], front), side * 33, 1.405, (0.052, 0.009, 0.024), bevel=0.003, segments=1)
        k.pad("vest", spot(tree_of(carrier), side * 90, 1.21)[0] + Vector((side * 0.011, 0.0, 0)), (0.03, 0.15, 0.16), turn=(0, side * -3, 0), bevel=0.012)
        plate_ = k.parts[-1]
        for z in (1.17, 1.245):
            k.strap("gear", [(side * 0.13, 0.4, z), (side * 0.27, 0.12, z), (side * 0.3, -0.02, z), (side * 0.27, -0.16, z), (side * 0.13, -0.4, z)], 0.025, tree_of(carrier, front, rear, plate_), count=22, thickness=0.003, across=2, smooth=6, even=10)
    k.around("vest", trunk, [1.47, 1.495, 1.525, 1.552], room=[0.02, 0.026, 0.028, 0.028], sides=30, hollow=0.0, folds=0.0015, hem=(False, True), seam=90, middle=(0.0, -0.015), limit=0.105)

    # Rows of webbing that everything else hangs on
    for i in range(4):
        z = 1.302 + 0.034 * i
        k.strap("vest_web", [(-0.12, 0.4, z), (0, 0.42, z), (0.12, 0.4, z)], 0.024, tree_of(front), count=9, thickness=0.0026, across=2, smooth=0)
    for i in range(5):
        z = 1.145 + 0.034 * i
        for side in (-1, 1):
            k.strap("vest_web", [(side * 0.085, -0.42, z), (side * 0.128, -0.4, z)], 0.024, tree_of(rear), count=3, thickness=0.0026, across=2, smooth=0)
    for i in range(2):
        k.strap("vest_web", [(-0.12, 0.4, 1.128 + 0.034 * i), (0, 0.42, 1.128 + 0.034 * i), (0.12, 0.4, 1.128 + 0.034 * i)], 0.024, tree_of(front), count=9, thickness=0.0026, across=2, smooth=0)
    on = tree_of(front, carrier)
    for i in range(3):
        k.pouch_on(on, (i - 1) * 27, 1.195, (0.08, 0.038, 0.14), flap=0.4, closure="buckle")
    # Radio with a coiled cable, on the other side a small pouch
    k.pad_on(on, -29, 1.375, (0.056, 0.034, 0.098), out=0.01, bevel=0.006)
    place_, normal = spot(on, -29, 1.4)
    top = place_ + normal * 0.03
    k.tube("sole", [top + Vector((-0.012, 0, 0.02)), top + Vector((-0.014, -0.002, 0.075)), top + Vector((-0.018, -0.008, 0.155))], [(0.0052, 0.0052), (0.004, 0.004), (0.003, 0.003)], bones={"chest": 1}, rings=4, sides=7)
    k.tube("sole", [top + Vector((0.016, 0, 0.022)), top + Vector((0.03, -0.018, 0.075)), Vector((-0.072, 0.075, 1.52)), Vector((-0.085, 0.01, 1.575))], [(0.0036, 0.0036)] * 4, bones={"chest": 0.7, "neck": 0.3}, rings=9, sides=6)
    k.pouch_on(on, 29, 1.38, (0.06, 0.028, 0.075), flap=0.45, bevel=0.007, out=0.008)
    pack = tree_of(rear, carrier)
    k.pouch_on(pack, 180, 1.265, (0.215, 0.065, 0.225), flap=0.45, bevel=0.02)
    lid = k.parts[-3]
    k.strap("team", [(-0.08, -0.5, 1.325), (0, -0.5, 1.325), (0.08, -0.5, 1.325)], 0.054, tree_of(lid), count=9, thickness=0.006, across=3, smooth=2, even=6)

    # Belt with pouches
    hips = tree_of(pants, shirt)
    k.band("gear", (0, -0.02, 1.045), (0, 0.04, 1), 0.048, hips, count=32, thickness=0.006, reach=0.3)
    belt = tree_of(k.parts[-1], pants)
    k.pad_on(belt, 0, 1.047, (0.054, 0.012, 0.042), bevel=0.004)
    for angle, size in ((-70, (0.09, 0.042, 0.105)), (-138, (0.1, 0.05, 0.115)), (142, (0.11, 0.052, 0.12)), (52, (0.066, 0.036, 0.09))):
        k.pouch_on(belt, angle, 1.01, size, bevel=0.011, closure="buckle" if size[0] > 0.095 else "gear")

    for tail, side in SIDES:
        # Plate on the shoulder, below it the band in the color of the team, pad on the elbow
        p, way = limb(human, "upper_arm", 0.16, side)
        outside = (Vector((side, 0, 1)) - way * way.dot(Vector((side, 0, 1)))).normalized()
        k.band("vest", p, way, 0.125, sleeves, even=5, count=20, thickness=0.011, across=8, bulge=0.011, part=(-85, 85), front=outside, reach=0.14, inside=True, sink=0.008)
        p, way = limb(human, "upper_arm", 0.52, side)
        k.band("team", p, way, 0.06, sleeves, bones={"upper_arm" + tail: 1}, even=3, count=36, thickness=0.008, across=4, reach=0.14, inside=True)
        p, way = limb(human, "lower_arm", 0.9, side)
        k.band("jacket", p, way, 0.04, sleeves, even=4, count=34, thickness=0.006, reach=0.14, inside=True)
        p, way = limb(human, "upper_arm", 0.995, side)
        bent = (way + limb(human, "lower_arm", 0, side)[1]).normalized()
        k.band("sole", p, bent, 0.12, sleeves, even=5, count=16, thickness=0.008, across=8, bulge=0.014, part=(-68, 68), front=(0.3 * side, -1, -0.5), reach=0.14, inside=True, sink=0.011)
        for name, t in (("upper_arm", 0.86), ("lower_arm", 0.16)):
            p, way = limb(human, name, t, side)
            k.band("gear", p, way, 0.018, sleeves, count=14, thickness=0.004, across=2, reach=0.14, inside=True)
        # Knee: soft pad with a hard cap and two straps
        knee = Vector(human.joints["r-knee"]) * Vector((side, 1, 1))
        both = {"lower_leg" + tail: 0.5, "upper_leg" + tail: 0.5}
        k.band("vest", knee, (0, 0, 1), 0.145, legs, bones=both, even=5, count=18, thickness=0.006, across=7, bulge=0.005, part=(-74, 74), reach=0.2, inside=True, sink=0.022)
        k.band("gear", knee + Vector((0, 0, 0.003)), (0, 0, 1), 0.108, tree_of(k.parts[-1]), bones=both, count=17, thickness=0.006, across=8, bulge=0.009, part=(-50, 50), reach=0.2)
        cap = tree_of(k.parts[-1])
        # Raised rib across the cap, a rivet on each side
        k.band("gear", knee + Vector((0, 0, 0.003)), (0, 0, 1), 0.05, cap, bones=both, count=12, thickness=0.004, across=4, bulge=0.003, part=(-33, 33), reach=0.2, sink=0.001)
        for turn in (-42, 42):
            hit, normal, _, _ = cap.ray_cast(knee + Vector((math.sin(math.radians(turn)), math.cos(math.radians(turn)), 0.02)) * 0.3, -Vector((math.sin(math.radians(turn)), math.cos(math.radians(turn)), 0)), 0.4)
            if hit:
                normal = normal if normal.y > 0 else -normal
                k.tube("gear_metal", [hit - normal * 0.002, hit + normal * 0.0022, hit + normal * 0.003], [(0.0052, 0.0052), (0.005, 0.005), (0.002, 0.002)], bones=both, rings=3, sides=12, up=(0, 0, 1))
        for z in (0.05, -0.052):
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
    unit_details(k, sleeves, on, belt, shoulders)
    return k


def unit_details(k, sleeves, on, belt, shoulders):
    """Push button with its cable, lamp, bandage, hook, the sign of the tower, screws on the helmet."""
    human, chest = k.human, {"chest": 1}
    # Lamp on the left shoulder strap
    hits = over_shoulder(shoulders, -0.113, (0.05, 0.02))
    if hits:
        c = Vector(hits[0]) + Vector((0, 0.012, 0.014))
        k.tube("gear", [c + Vector((0, -0.045, 0.006)), c + Vector((0, -0.04, 0.006)), c + Vector((0, 0.02, 0.0)), c + Vector((0, 0.022, 0.0)), c + Vector((0, 0.042, -0.002))], [(0.009, 0.009), (0.0115, 0.0115), (0.0115, 0.0115), (0.0145, 0.0145), (0.0145, 0.0145)], bones=chest, up=(0, 0, 1), rings=9, sides=20)
        k.tube("gear_glass", [c + Vector((0, 0.041, -0.002)), c + Vector((0, 0.0435, -0.0022))], [(0.0125, 0.0125), (0.012, 0.012)], bones=chest, up=(0, 0, 1), rings=2, sides=20)
        k.pad("vest_web", c + Vector((0, -0.012, 0.0)), (0.027, 0.016, 0.029), bones=chest, bevel=0.004, segments=1)
    # Push button on the chest, cable from the radio
    place_, normal = spot(on, -9, 1.405)
    turn = facing(normal)
    k.pad("gear", place_ + normal * 0.011, (0.032, 0.018, 0.044), turn=turn, bevel=0.005, bones=chest)
    k.tube("gear_metal", [place_ + normal * 0.018, place_ + normal * 0.0225, place_ + normal * 0.0232], [(0.0085, 0.0085), (0.008, 0.008), (0.004, 0.004)], bones=chest, rings=3, sides=10, up=(0, 0, 1))
    radio, away = spot(on, -29, 1.34)
    k.cable([radio + away * 0.03 + Vector((0.016, 0, 0.02)), radio + away * 0.05 + Vector((0.03, 0, -0.01)), radio + away * 0.034 + Vector((0.058, 0.006, 0.006)), place_ + normal * 0.018 + Vector((0.004, 0, -0.05)), place_ + normal * 0.011 + Vector((0, 0, -0.02))], 0.0027, bones=chest, rings=14)
    # Bandage in a sleeve of rubber below the small pouch, a steel hook next to it
    place_, normal = spot(on, 31, 1.3)
    side = Vector((normal.y, -normal.x, 0)).normalized()
    k.tube("vest_tape", [place_ + normal * 0.017 - side * 0.038, place_ + normal * 0.017 - side * 0.036, place_ + normal * 0.017 + side * 0.036, place_ + normal * 0.017 + side * 0.038], [(0.009, 0.009), (0.015, 0.015), (0.015, 0.015), (0.009, 0.009)], bones=chest, up=(0, 0, 1), rings=5, sides=20)
    for shift in (-0.02, 0.02):
        k.tube("gear_web", [place_ + normal * 0.017 + side * (shift - 0.005), place_ + normal * 0.017 + side * (shift + 0.005)], [(0.0165, 0.0165)] * 2, bones=chest, up=(0, 0, 1), rings=2, sides=20)
    place_, normal = spot(on, 5, 1.31)
    c = place_ + normal * 0.012
    side = Vector((normal.y, -normal.x, 0)).normalized()
    ring = [tuple(c + side * 0.0115 * math.sin(t) + Vector((0, 0, 0.021 * math.cos(t))) + normal * 0.002 * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 13)]
    k.tube("gear_metal", ring, [(0.0026, 0.0026)] * 13, bones=chest, rings=24, sides=7)
    # Signs on the shoulder plates and on the chest
    for side_ in (-1, 1):
        p, way = limb(human, "upper_arm", 0.19, side_)
        outside = (Vector((side_, 0.1, 0.55)) - way * way.dot(Vector((side_, 0.1, 0.55)))).normalized()
        plate = tree_of(*[part for part in k.parts if part.data.materials[0].name.startswith("vest") and coordinates(part)[:, 0].mean() * side_ > 0.18])
        k.band("vest_patch", p, way, 0.058, plate, count=6, thickness=0.003, across=4, part=(-24, 24), front=tuple(outside), reach=0.16, sink=0.001)
    # Belt: buckle, keeper loops
    for angle in (-28, 28, -105, 105):
        spot_, normal = spot(belt, angle, 1.046)
        k.pad("vest_web", spot_ + normal * 0.0015, (0.02, 0.006, 0.054), turn=facing(normal), bevel=0.0015, segments=1)


# ---------- Colors ----------

def skin(name, color):
    """Skin, and where the points say so, an eye. Brows above the eyes."""
    joints = Human().joints["r-eye"]
    material = fabric(name, color, 0.47, folds=0.0002, weave=0.00016, wear=0.0, faded=(1.05, 1.0, 1.0), dirt=0.35, cut=True, grain=0.00007, panel=(tuple(v * w for v, w in zip(color, (1.25, 1.2, 1.15))), 0.3))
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
    where = nodes.new("ShaderNodeTexCoord").outputs["Object"]
    links.new(where, place_.inputs[0])
    away = calc("SUBTRACT", calc("ABSOLUTE", place_.outputs[0], 0), float(joints[0]))
    high = calc("SUBTRACT", place_.outputs[2], float(joints[2]))
    distance = calc("SQRT", calc("ADD", calc("MULTIPLY", away, away), calc("MULTIPLY", high, high)), 0)
    sign = nodes.new("ShaderNodeAttribute")
    sign.attribute_name = "crease"
    eye = calc("GREATER_THAN", sign.outputs["Fac"], 0.9)

    def noise(scale, detail=3.0):
        item = nodes.new("ShaderNodeTexNoise")
        item.inputs["Scale"].default_value, item.inputs["Detail"].default_value = scale, detail
        links.new(where, item.inputs["Vector"])
        return item.outputs[0]

    def soft(value, low, high):
        """0 at low, 1 at high."""
        return calc("SMOOTH_MIN", calc("MAXIMUM", calc("DIVIDE", calc("SUBTRACT", value, low), high - low), 0.0), 1.0, 0.15)

    # Eye: white with small veins, iris with rays and a dark border, the light of the sky in the pupil
    turned = calc("ARCTAN2", high, away)
    rays = nodes.new("ShaderNodeTexNoise")
    rays.noise_dimensions = "2D"
    rays.inputs["Scale"].default_value = 1.0
    spread = nodes.new("ShaderNodeCombineXYZ")
    links.new(calc("MULTIPLY", turned, 7.0), spread.inputs[0])
    links.new(calc("MULTIPLY", distance, 260.0), spread.inputs[1])
    links.new(spread.outputs[0], rays.inputs["Vector"])
    picture = blend((0.5, 0.45, 0.41), (0.4, 0.16, 0.12), calc("MULTIPLY", soft(distance, 0.007, 0.0145), calc("MULTIPLY_ADD", noise(500.0), 0.9, 0.05)))
    iris = blend((0.045, 0.026, 0.012), (0.2, 0.125, 0.06), soft(rays.outputs[0], 0.36, 0.66))
    iris = blend(iris.outputs[2], (0.012, 0.008, 0.006), soft(distance, 0.0045, 0.0058))
    picture = blend(picture.outputs[2], iris.outputs[2], soft(distance, 0.0062, 0.0056))
    picture = blend(picture.outputs[2], (0.004, 0.004, 0.004), soft(distance, 0.0027, 0.0022))
    glint = calc("SQRT", calc("ADD", calc("POWER", calc("ABSOLUTE", calc("ADD", away, 0.0016), 0), 2.0), calc("POWER", calc("ABSOLUTE", calc("SUBTRACT", high, 0.0024), 0), 2.0)), 0)
    picture = blend(picture.outputs[2], (0.75, 0.78, 0.82), soft(glint, 0.0013, 0.0007))
    # Shade of the upper lid on the eye
    picture = blend(picture.outputs[2], (0.03, 0.018, 0.014), calc("MULTIPLY", soft(high, 0.0025, 0.0065), 0.75))

    # Skin: spots, redder at the nose and in the corners, darker below the eyes, all of it a little uneven
    face = blend(nodes[names[0]].outputs[2], tuple(v * w for v, w in zip(color, (1.1, 0.7, 0.62))), calc("MULTIPLY", soft(noise(60.0), 0.45, 0.7), 0.5))
    face = blend(face.outputs[2], tuple(v * w for v, w in zip(color, (0.62, 0.55, 0.52))), calc("MULTIPLY", soft(noise(900.0, 1.0), 0.58, 0.72), 0.4))
    on_face = calc("GREATER_THAN", place_.outputs[2], float(joints[2]) - 0.09)
    middle = calc("MULTIPLY", soft(calc("ABSOLUTE", place_.outputs[0], 0), 0.02, 0.006), calc("MULTIPLY", on_face, soft(high, 0.004, -0.012)))
    face = blend(face.outputs[2], tuple(v * w for v, w in zip(color, (1.12, 0.66, 0.6))), calc("MULTIPLY", middle, 0.6))
    below = calc("MULTIPLY", soft(calc("ABSOLUTE", calc("ADD", high, 0.013), 0), 0.009, 0.002), calc("MULTIPLY", on_face, soft(calc("ABSOLUTE", away, 0), 0.02, 0.01)))
    face = blend(face.outputs[2], tuple(v * w for v, w in zip(color, (0.55, 0.42, 0.44))), calc("MULTIPLY", below, 0.55))
    # Lashes: a dark line where the lid meets the eye
    lash = calc("MULTIPLY", soft(calc("ABSOLUTE", calc("SUBTRACT", calc("SQRT", calc("ADD", calc("POWER", calc("ABSOLUTE", calc("MULTIPLY", away, 0.42), 0), 2.0), calc("POWER", calc("ABSOLUTE", high, 0), 2.0)), 0), 0.0066), 0), 0.0016, 0.0005), calc("MULTIPLY", on_face, calc("MULTIPLY_ADD", calc("GREATER_THAN", high, 0.001), 0.6, 0.25)))
    face = blend(face.outputs[2], (0.02, 0.012, 0.009), lash)
    arch = calc("ABSOLUTE", calc("ADD", calc("SUBTRACT", high, 0.0175), calc("MULTIPLY", calc("MULTIPLY", away, away), 9.0)), 0)
    hair = nodes.new("ShaderNodeTexNoise")
    hair.inputs["Scale"].default_value = 1.0
    combed = nodes.new("ShaderNodeCombineXYZ")
    links.new(calc("MULTIPLY", calc("ADD", away, calc("MULTIPLY", high, 0.8)), 900.0), combed.inputs[0])
    links.new(calc("MULTIPLY", high, 160.0), combed.inputs[1])
    links.new(combed.outputs[0], hair.inputs["Vector"])
    brow = calc("MULTIPLY", calc("MAXIMUM", calc("SUBTRACT", 1.0, calc("DIVIDE", arch, 0.0052)), 0.0), calc("LESS_THAN", calc("ABSOLUTE", away, 0), 0.021))
    brow = calc("MULTIPLY", soft(calc("ADD", brow, calc("MULTIPLY", calc("SUBTRACT", hair.outputs[0], 0.5), 1.7)), 0.15, 0.55), calc("GREATER_THAN", brow, 0.01))
    face = blend(face.outputs[2], (0.04, 0.024, 0.015), calc("MULTIPLY", brow, 0.9))
    final = blend(face.outputs[2], picture.outputs[2], eye)
    orm = nodes[names[1]]
    links.new(blend_value(calc, orm.inputs[1].links[0].from_socket, 0.06, eye), orm.inputs[1])
    # The ball of the eye is smooth.
    links.new(calc("SUBTRACT", 1.0, eye), nodes[names[3]].inputs["Normal"].links[0].from_node.inputs["Strength"])
    names[0] = final.name
    material.node_tree["parts"] = names
    return material


def blend_value(calc, a, b, factor):
    return calc("ADD", calc("MULTIPLY", a, calc("SUBTRACT", 1.0, factor)), calc("MULTIPLY", factor, b))


def small_things(web, tape, patch):
    """Variants of the materials: webbing, tape, steel, glass and patches. In the game they belong to the surface before the "_"."""
    return {
        "vest_web": fabric("vest_web", web, 0.88, folds=0.0002, weave=0.0002, stitches=0.0, wear=0.7, dirt=0.35, faded=(1.7, 1.65, 1.55), tack=0.038),
        "gear_web": fabric("gear_web", tuple(v * 0.6 for v in web), 0.86, folds=0.0003, weave=0.0003, stitches=0.3, wear=0.6, dirt=0.35, faded=(1.9, 1.85, 1.75), twill=0.0022),
        "vest_tape": fabric("vest_tape", tape, 0.6, folds=0.0008, weave=0.0002, wear=0.5, dirt=0.5, crumple=0.0005),
        "vest_pile": fabric("vest_pile", tuple(v * 0.7 for v in web), 0.97, folds=0.0002, weave=0.0012, wear=0.4, dirt=0.4),
        "vest_patch": fabric("vest_patch", (0.12, 0.11, 0.1), 0.88, folds=0.0003, weave=0.0004, wear=0.45, dirt=0.3, picture=as_image("patch", patch)),
        "gear_metal": fabric("gear_metal", (0.32, 0.31, 0.3), 0.38, folds=0.0, weave=0.0, wear=0.9, dirt=0.45, faded=(1.5, 1.5, 1.5), metallic=1.0),
        "gear_glass": fabric("gear_glass", (0.018, 0.024, 0.026), 0.08, folds=0.0, weave=0.0, wear=0.1, dirt=0.2),
    }


def both(name, *values, **options):
    """The same cloth for simple parts and for garments with real folds, which need less painted ones."""
    fine = {**options, "cut": True, "folds": options.get("folds", 0.0022) * 0.75, "rib": 0.0}
    return {name: fabric(name, *values, **options), name + "_cut": fabric(name + "_cut", *values, **fine)}


def raider_surfaces():
    leather = (0.105, 0.062, 0.033)
    return {
        **both("jacket", (0.2, 0.135, 0.075), 0.93, folds=0.0036, stitches=0.6, wear=0.6, dirt=0.4, faded=(1.42, 1.38, 1.32), twill=0.0028, crumple=0.0007),
        **both("trousers", (0.074, 0.079, 0.082), 0.94, folds=0.0034, stitches=0.55, wear=0.55, dirt=0.35, mud=0.65, faded=(1.6, 1.56, 1.5), twill=0.0024, crumple=0.0006, knees=0.75),
        "vest": fabric("vest", (0.21, 0.185, 0.115), 0.92, folds=0.0019, weave=0.0005, stitches=0.6, wear=0.7, dirt=0.5, twill=0.0032, crumple=0.0005),
        "gear": fabric("gear", (0.032, 0.031, 0.03), 0.58, folds=0.0003, weave=0.0003, wear=0.8, faded=(2.0, 1.9, 1.8), dirt=0.4),
        **both("glove", (0.044, 0.04, 0.036), 0.93, folds=0.0017, weave=0.0004, stitches=0.6, wear=0.45, dirt=0.2, rib=0.0052, faded=(1.7, 1.6, 1.5), panel=(leather, 0.62)),
        **both("boots", (0.07, 0.041, 0.022), 0.62, folds=0.0018, weave=0.0001, stitches=0.6, wear=0.85, dirt=0.45, mud=0.35, grain=0.00022, crumple=0.0004),
        "sole": fabric("sole", (0.028, 0.025, 0.022), 0.82, folds=0.0, wear=0.5, mud=0.25),
        "skin": skin("skin", (0.42, 0.24, 0.16)),
        "team": fabric("team", (0.62, 0.62, 0.6), 0.93, folds=0.0034, weave=0.0005, stitches=0.0, wear=0.35, dirt=0.3, faded=(1.3, 1.3, 1.3), twill=0.0026, crumple=0.0006, check=0.45),
        **small_things((0.135, 0.115, 0.07), (0.11, 0.108, 0.1), fox()),
    }


def unit_surfaces():
    return {
        **both("jacket", (0.042, 0.052, 0.07), 0.9, folds=0.0028, stitches=0.6, wear=0.4, dirt=0.28, faded=(1.6, 1.58, 1.55), twill=0.0024, crumple=0.0006),
        **both("trousers", (0.042, 0.051, 0.067), 0.9, folds=0.0029, stitches=0.6, wear=0.45, dirt=0.32, mud=0.2, faded=(1.65, 1.6, 1.52), twill=0.0024, crumple=0.0006, knees=0.4),
        "vest": fabric("vest", (0.026, 0.03, 0.036), 0.86, folds=0.0014, weave=0.00055, stitches=0.7, wear=0.55, dirt=0.3, faded=(1.8, 1.8, 1.8), twill=0.003, crumple=0.0003),
        "gear": fabric("gear", (0.02, 0.021, 0.023), 0.48, folds=0.0002, weave=0.00025, wear=0.8, dirt=0.3, faded=(1.6, 1.6, 1.6)),
        **both("glove", (0.026, 0.028, 0.032), 0.88, folds=0.0015, weave=0.0003, stitches=0.6, wear=0.4, dirt=0.2, rib=0.0052, faded=(1.7, 1.7, 1.7), panel=((0.052, 0.054, 0.058), 0.5)),
        "helmet": fabric("helmet", (0.062, 0.07, 0.082), 0.56, folds=0.0, weave=0.00025, wear=0.9, dirt=0.45, faded=(1.4, 1.4, 1.4)),
        **both("boots", (0.024, 0.023, 0.023), 0.5, folds=0.0015, weave=0.0001, stitches=0.5, wear=0.65, dirt=0.35, mud=0.12, grain=0.0002, crumple=0.0003),
        "sole": fabric("sole", (0.018, 0.018, 0.018), 0.8, folds=0.0, wear=0.5, mud=0.18),
        "skin": skin("skin", (0.46, 0.28, 0.2)),
        "lens": fabric("lens", (0.02, 0.028, 0.034), 0.12, folds=0.0, weave=0.0, wear=0.25, dirt=0.12, metallic=0.55),
        "team": fabric("team", (0.62, 0.62, 0.6), 0.9, folds=0.0016, weave=0.0004, stitches=0.0, wear=0.3, dirt=0.22, faded=(1.3, 1.3, 1.3), twill=0.0024, crumple=0.0004),
        **small_things((0.034, 0.038, 0.044), (0.05, 0.056, 0.05), tower()),
    }


BUILDERS = {"raider": (raider, raider_surfaces), "operator": (unit, unit_surfaces)}
