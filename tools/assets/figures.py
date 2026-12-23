"""The two sides of the base game, both designed for it: raiders in worn work clothes and a unit in heavy protection.

Everything is built in the rest pose of character.py: the figure looks towards +Y, its right side is +X.
"""
from fabric import *  # noqa: F403
from fabric import cloth as fabric, cloth_tube, spline, strap, band, pad, tree_of, finish

ARM = math.radians(45)
SHOULDER, DOWN_ARM = Vector((0.185, 0.0, 1.425)), Vector((math.sin(ARM), 0, -math.cos(ARM)))
WRIST = SHOULDER + DOWN_ARM * 0.54
HEAD = Vector((0, 0.012, 1.655))
EYE = Vector((0.0315, 0, 0.004))


class Maker:
    """Collects the parts of a figure and binds them to the bones."""

    def __init__(self, materials, dress):
        self.m, self.dress, self.parts = materials, dress, []

    def add(self, item, bones):
        self.parts.append(self.dress(item, bones))
        return item

    def tube(self, material, bones, path, sizes, **options):
        return self.add(cloth_tube(path, sizes, self.m[material], **options), bones)

    def strap(self, material, bones, points, width, on, **options):
        return self.add(strap(points, width, self.m[material], on, **options), bones)

    def band(self, material, bones, center, axis, width, on, **options):
        return self.add(band(center, axis, width, self.m[material], on, **options), bones)

    def pad(self, material, bones, center, size, **options):
        return self.add(pad(center, size, self.m[material], **options), bones)

    def pouch(self, material, bones, center, size, turn=(0, 0, 0), flap=0.42, closure="gear", bevel=0.009):
        """Bag with a lid and a closure. Its outer side is +Y before turning."""
        way = Euler([math.radians(v) for v in turn]).to_matrix()

        def at(x, y, z):
            return Vector(center) + way @ Vector((x, y, z))

        width, depth, height = size
        self.pad(material, bones, center, size, turn=turn, bevel=bevel, taper=0.06)
        if flap:
            high = height * flap
            self.pad(material, bones, at(0, 0.0025, (height - high) / 2 + 0.003), (width * 1.05, depth * 1.06, high), turn=turn, bevel=bevel * 0.8, segments=1)
            self.pad(closure, bones, at(0, depth / 2 + 0.004, height / 2 - high - 0.002), (min(0.022, width * 0.34), 0.005, 0.03), turn=turn, bevel=0.0015, segments=1)


def bell(value, width):
    return math.exp(-(value / width) ** 2)


def ramp(value, low, high):
    t = min(max((value - low) / (high - low), 0.0), 1.0)
    return t * t * (3 - 2 * t)


# ---------- Head ----------

def head_point(way, more=0.0):
    """Surface of the head in one direction from its middle."""
    way = way.normalized()
    # The skull is flatter than an egg and widest behind the ears.
    wide = 0.0755 + 0.004 * ramp(-way.y, -0.2, 0.6) * ramp(way.z, -0.3, 0.3)
    radius = (abs(way.x / wide) ** 2.35 + abs(way.y / 0.098) ** 2.35 + abs(way.z / (0.112 if way.z > 0 else 0.119)) ** 2.35) ** (-1 / 2.35)
    p = way * radius
    if p.z < 0:
        t = min(1.0, -p.z / 0.12)
        p.x *= 1 - 0.24 * t * t
        p.y *= 1 - (0.42 if p.y < 0 else 0.03) * t
    front, x = ramp(way.y, 0.25, 0.7), abs(p.x)
    p.y += front * (0.006 * bell(p.z - 0.024, 0.011) * bell(x, 0.05) - 0.012 * bell(x - EYE.x, 0.0155) * bell(p.z - EYE.z, 0.0105)
                    + bell(x, 0.0088 + 0.10 * max(0.0, -0.006 - p.z) * 0.9) * (0.010 * bell(p.z + 0.010, 0.017) + 0.017 * bell(p.z + 0.029, 0.0095))
                    + 0.004 * bell(x - 0.046, 0.016) * bell(p.z + 0.024, 0.018) + 0.005 * bell(x, 0.022) * bell(p.z + 0.062, 0.010) + 0.009 * bell(x, 0.02) * bell(p.z + 0.095, 0.015))
    p.x += math.copysign(0.008, p.x) * ramp(abs(way.x), 0.6, 0.9) * bell(p.y + 0.006, 0.016) * bell(p.z + 0.004, 0.026)
    return HEAD + p + way * more


def opening(angle, wide, high):
    """Edge of the opening for the eyes, as a direction. angle runs around the middle of the opening."""
    c, s = math.cos(angle), math.sin(angle)
    size = (abs(c / wide) ** 3 + abs(s / high) ** 3) ** (-1 / 3)
    return size, c, s


def head_shell(material, wide, high, start, end, rings, more, sides=44, layers=False):
    """Part of the head between two distances from the opening: 1 is its edge, larger values go on around the head."""
    bm = bmesh.new()
    maps = (bm.loops.layers.uv.new("cloth"), bm.loops.layers.uv.new("edge"), bm.verts.layers.float.new("crease"))
    lines, ways = [], []

    def direction(k, t):
        size, c, s = opening(2 * math.pi * k / sides, wide, high)
        angle = math.atan(size / 0.095)
        angle = angle * t if t <= 1 else angle + (math.pi * 0.97 - angle) * (t - 1)
        return Vector((math.sin(angle) * c, math.cos(angle), math.sin(angle) * s + math.cos(angle) * EYE.z / 0.095))

    steps = [start + (end - start) * (i / (rings - 1)) ** (1.5 if end > 1.5 else 1.0) for i in range(rings)]
    if layers:
        steps = [1.0, 1.0] + steps
    travelled = 0.0
    for i, t in enumerate(steps):
        less = 0.007 if layers and i == 0 else 0.0
        ring_ = []
        for k in range(sides):
            way = direction(k, t)
            point = head_point(way, more - less)
            if layers and i > 1:
                # Loose knitted cloth.
                point += way.normalized() * 0.0022 * space_noise.noise(Vector((point.x * 30, point.y * 30, point.z * 55)))
            vertex = bm.verts.new(point)
            # The lines of the knitting end where they would meet at the back.
            vertex[maps[2]] = 0.35 * (1 - ramp(t, 1.45, 1.8)) if layers else 0.0
            ring_.append(vertex)
        if lines:
            travelled += sum((a.co - b.co).length for a, b in zip(lines[-1], ring_)) / sides
        lines.append(ring_)
        ways.append(travelled)
    for i in range(len(lines) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            face = bm.faces.new((lines[i][k], lines[i + 1][k], lines[i + 1][j], lines[i][j]))
            for loop, a, b in zip(face.loops, (k, k, k + 1, k + 1), (i, i + 1, i + 1, i)):
                loop[maps[0]].uv = (a / sides * 0.42, ways[b])
                loop[maps[1]].uv = (FAR, FAR)
    if start == 0:
        bmesh.ops.remove_doubles(bm, verts=lines[0], dist=1e-4)
    elif end > 1.5:
        bm.faces.new(lines[-1])
    mesh = bpy.data.meshes.new("head")
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(face.normal.dot(face.calc_center_median() - HEAD) for face in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("head", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(material)
    return item


def eyes(material):
    """Eyeballs and lids. The value "crease" 1 tells the skin to paint an eye."""
    parts = []
    for side in (-1, 1):
        deep = head_point(Vector((EYE.x, 0.085, EYE.z))).y
        middle = Vector((side * EYE.x, deep - 0.0068, HEAD.z + EYE.z))
        for radius, eye, spans in ((0.0125, 1.0, [(-50, 50, 7)]), (0.0139, 0.0, [(19, 85, 4), (-80, -19, 4)])):
            for low, high, steps in spans:
                bm = bmesh.new()
                mark = bm.verts.layers.float.new("crease")
                grid = []
                for i in range(steps):
                    up = math.radians(low + (high - low) * i / (steps - 1))
                    line = []
                    for j in range(9):
                        turn = math.radians(-75 + 150 * j / 8)
                        # The lids come together in the corners of the eye.
                        tilt = up if eye else up * (1 - 0.0 * abs(turn))
                        vertex = bm.verts.new(middle + radius * Vector((math.sin(turn), math.cos(turn) * math.cos(tilt), math.cos(turn) * math.sin(tilt))))
                        vertex[mark] = eye
                        line.append(vertex)
                    grid.append(line)
                for a, b in zip(grid, grid[1:]):
                    for j in range(8):
                        bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
                bm.normal_update()
                if sum(face.normal.y for face in bm.faces) < 0:
                    bmesh.ops.reverse_faces(bm, faces=bm.faces)
                mesh = bpy.data.meshes.new("eye")
                bm.to_mesh(mesh)
                bm.free()
                item = bpy.data.objects.new("eye", mesh)
                bpy.context.scene.collection.objects.link(item)
                mesh.materials.append(material)
                parts.append(item)
    return parts


def head(k, wide=0.052, high=0.0215, rings=17):
    k.add(head_shell(k.m["skin"], wide, high, 0.0, 1.12, 9, 0.0, sides=36), "head")
    for part in eyes(k.m["skin"]):
        k.add(part, "head")
    return k.add(head_shell(k.m["glove"], wide, high, 1.0, 2.0, rings, 0.0035, sides=36, layers=True), "head")


# ---------- Limbs ----------

def mirrored(point, side):
    return Vector((point[0] * side, point[1], point[2]))


def arm_point(distance, side):
    return mirrored(SHOULDER + DOWN_ARM * distance, side)


def hand(k, side, tail, bare):
    """Closed as if it held a grip. bare: fingers without a glove from the middle on."""
    y_axis, palm, thumb = mirrored(DOWN_ARM, side), mirrored((-math.cos(ARM), 0, -math.sin(ARM)), side), Vector((0, 1, 0))
    bone = "hand" + tail

    def at(a, b, c):
        return mirrored(WRIST, side) + y_axis * a + palm * b + thumb * c

    glove = k.tube("glove", [bone, "lower_arm" + tail], [at(-0.055, 0, 0), at(-0.03, 0, 0), at(0.0, 0, 0), at(0.03, 0, 0), at(0.062, 0.002, 0), at(0.084, 0.006, 0), at(0.094, 0.012, 0)],
           [(0.0375, 0.0355), (0.036, 0.033), (0.034, 0.027), (0.039, 0.0225), (0.0435, 0.0195), (0.041, 0.0165), (0.034, 0.009)], up=(0, 1, 0), power=2.6, rings=13, sides=18, folds=0.0012, seam=0, crease=[0.4, 0.8, 0.9, 0.4, 0.2, 0.3, 0.1])
    # The cuff stays on the forearm and only the wrist bends, otherwise the skin below it would come through.
    for vertex in glove.data.vertices:
        share = ramp((vertex.co - mirrored(WRIST, side)).dot(y_axis), -0.028, 0.02)
        glove.vertex_groups[bone].add([vertex.index], share, "REPLACE")
        glove.vertex_groups["lower_arm" + tail].add([vertex.index], 1 - share, "REPLACE")
    k.pad("gear", bone, at(0.024, -0.0225, 0), (0.005, 0.046, 0.02), turn=(0, -45 * side, 0), bevel=0.002, segments=1)

    def finger(points, radius, ends):
        rows = spline([(*p, radius * s) for p, s in zip(points, (1.1, 1.04, 1.02, 0.98, 0.9))], 10)
        places, sizes = [Vector(r[:3]) for r in rows], [r[3] for r in rows]
        # Joints are a little thicker, the tip is round.
        sizes = [s * (1 + 0.06 * math.cos(i / 9 * math.pi * 5)) for i, s in enumerate(sizes)]
        way = (places[-1] - places[-2]).normalized()
        places += [places[-1] + way * radius * 0.45, places[-1] + way * radius * 0.75]
        sizes += [sizes[-1] * 0.78, sizes[-1] * 0.32]
        cut = 5 if bare else len(places)

        def piece(material, first, last, more):
            p, s = places[first:last], [(v + more, v + more) for v in sizes[first:last]]
            k.tube(material, bone, p, s, up=(0.3, 0.9, 0.2), rings=len(p), sides=8, seam=90, crease=[0.5] * len(p))

        piece("glove", 0, cut, 0.0006 if bare else 0.0)
        if bare:
            piece("skin", cut - 2, len(places), -0.0008)

    for i in range(4):
        c, reach = 0.031 - i * 0.0205, (0.026, 0.03, 0.027, 0.021)[i]
        finger([at(0.078, 0.004, c), at(0.088 + reach * 0.35, 0.012, c), at(0.09 + reach * 0.45, 0.034, c), at(0.078 + reach * 0.1, 0.052, c * 0.96), at(0.052, 0.054, c * 0.93)], 0.0104, i)
    finger([at(0.018, 0.01, 0.03), at(0.034, 0.022, 0.045), at(0.05, 0.032, 0.0505), at(0.066, 0.04, 0.05), at(0.088, 0.046, 0.044)], 0.0118, 4)
    return at, bone


def boot(k, side, tail, high, laces="gear"):
    foot, shin = "foot" + tail, "lower_leg" + tail

    def at(x, y, z):
        return mirrored((x, y, z), side)

    k.tube("boots", [shin, foot], [at(0.1, -0.012, high), at(0.1, -0.013, high - 0.05), at(0.1, -0.014, 0.14), at(0.1, -0.008, 0.095), at(0.1, 0.002, 0.05)],
           [(0.058, 0.053), (0.056, 0.05), (0.053, 0.046), (0.06, 0.045), (0.074, 0.044)], rings=10, sides=16, folds=0.002, crease=[0.2, 0.5, 1, 0.8, 0.2], hem=(True, False), seam=180, power=2.2)
    upper = k.tube("boots", foot, [at(0.1, -0.083, 0.045), at(0.1, -0.066, 0.052), at(0.1, -0.03, 0.06), at(0.1015, 0.03, 0.066), at(0.1035, 0.085, 0.056), at(0.105, 0.135, 0.046), at(0.105, 0.172, 0.038), at(0.105, 0.192, 0.03)],
                   [(0.024, 0.024), (0.036, 0.037), (0.044, 0.042), (0.046, 0.044), (0.036, 0.0495), (0.031, 0.0505), (0.024, 0.042), (0.01, 0.022)], up=(0, 0, 1), power=2.5, rings=16, sides=18, folds=0.0014, crease=[0.1, 0.1, 0.4, 0.8, 0.9, 0.2, 0.1, 0.1])
    # Sole with a heel: the outline of the foot in several heights
    left = [(0.066, -0.075), (0.058, -0.02), (0.058, 0.04), (0.05, 0.1), (0.054, 0.15), (0.078, 0.195)]
    right = [(0.113, 0.205), (0.143, 0.18), (0.157, 0.125), (0.153, 0.07), (0.143, 0.01), (0.137, -0.05), (0.122, -0.088), (0.086, -0.092)]
    bm = bmesh.new()
    rows = []
    for z, grow in ((0.0, 0.95), (0.004, 1.0), (0.016, 1.0), (0.018, 1.025), (0.029, 1.025), (0.033, 0.97)):
        rows.append([bm.verts.new(at((x - 0.104) * grow + 0.104, (y - 0.055) * grow + 0.055,
                                     z + (0.009 * bell(y - 0.012, 0.03) if z < 0.01 else 0.0) + (0.012 * ramp(y, 0.13, 0.21)))) for x, y in left + right])
    for low, top in zip(rows, rows[1:]):
        for i in range(len(low)):
            bm.faces.new((low[i - 1], low[i], top[i], top[i - 1]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("sole")
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("sole", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(k.m["sole"])
    k.add(item, foot)
    shaft = tree_of(k.parts[-3], upper)
    for i in range(8 if high > 0.2 else 5):
        z = high - 0.03 - i * 0.022
        depth = 0.075 + max(0.0, 0.135 - z) * 0.75
        way = 1 if i % 2 else -1
        k.strap(laces, [shin, foot] if z > 0.09 else foot, [at(0.1 - 0.021 * way, depth, z - 0.004), at(0.1, depth + 0.01, z), at(0.1 + 0.021 * way, depth, z + 0.004)], 0.0055, shaft, count=4, thickness=0.004, across=2, smooth=1)
    return shaft


def shoulder_seam(side):
    return [mirrored((0.075, 0, 1.415), side), mirrored((0.125, 0, 1.422), side)]


# ---------- Attackers ----------

def raider(k):
    trunk, tails = ["hips", "spine", "chest", "neck"], ((1, "_r"), (-1, "_l"))
    # Work jacket over loose trousers
    k.tube("trousers", ["hips", "upper_leg_r", "upper_leg_l"], [(0, 0, 0.85), (0, -0.002, 0.89), (0, -0.004, 0.95), (0, -0.004, 1.0)], [(0.07, 0.07), (0.108, 0.145), (0.113, 0.16), (0.108, 0.155)], rings=7, sides=28, power=2.3)
    jacket = k.tube("jacket", trunk + ["upper_leg_r", "upper_leg_l"],
                    [(0, -0.006, 0.845), (0, -0.004, 0.9), (0, -0.004, 0.97), (0, 0.0, 1.05), (0, 0.004, 1.13), (0, 0.004, 1.23), (0, 0.0, 1.33), (0, -0.006, 1.40), (0, -0.01, 1.447), (0, -0.006, 1.483)],
                    [(0.142, 0.205), (0.138, 0.2), (0.13, 0.186), (0.122, 0.174), (0.12, 0.172), (0.126, 0.182), (0.126, 0.19), (0.112, 0.177), (0.09, 0.13), (0.068, 0.08)],
                    rings=30, sides=36, power=2.35, folds=0.0075, crease=[0.3, 0.6, 1.0, 0.95, 0.7, 0.45, 0.35, 0.5, 0.5, 0.3], hem=(True, False), seam=90, seed=1.7)
    sleeves, legs = {}, {}
    for side, tail in tails:
        arm = ["shoulder" + tail, "upper_arm" + tail, "lower_arm" + tail, "chest"]
        # The right sleeve is pushed up a little.
        end = 0.455 if side > 0 else 0.505
        sleeves[side] = k.tube("jacket", arm, shoulder_seam(side) + [arm_point(t, side) for t in (0.0, 0.05, 0.12, 0.2, 0.26, 0.3, 0.36, 0.42, end)],
                               [(0.062, 0.05), (0.07, 0.058), (0.0725, 0.063), (0.071, 0.064), (0.067, 0.062), (0.063, 0.06), (0.061, 0.059), (0.061, 0.058), (0.058, 0.055), (0.053, 0.05), (0.044 if side > 0 else 0.041, 0.042 if side > 0 else 0.039)],
                               rings=30, sides=20, folds=0.0085, crease=[0.2, 0.2, 0.35, 0.4, 0.45, 0.75, 1.0, 1.0, 0.8, 0.9, 0.7], hem=(False, True), seam=180, seed=side * 4.1)
        on = tree_of(sleeves[side])
        k.tube("skin", "lower_arm" + tail, [arm_point(t, side) for t in (0.42, 0.465, 0.498)], [(0.036, 0.034), (0.033, 0.031), (0.029, 0.027)], rings=5, sides=14)
        k.band("jacket", "lower_arm" + tail, arm_point(end - 0.012, side), DOWN_ARM * Vector((side, 1, 1)), 0.032, on, count=20, thickness=0.003)
        hand(k, side, tail, bare=True)
        # Leather patch on the elbow
        k.band("glove", ["upper_arm" + tail, "lower_arm" + tail], arm_point(0.295, side), DOWN_ARM * Vector((side, 1, 1)), 0.1, on, count=8, thickness=0.008, across=6, part=(-42, 42), front=(0, -1, 0))

        def leg_at(x, y, z):
            return mirrored((x, y, z), side)

        leg = ["hips", "upper_leg" + tail, "lower_leg" + tail]
        legs[side] = k.tube("trousers", leg, [leg_at(*p) for p in ((0.075, 0, 0.965), (0.089, 0, 0.92), (0.097, 0.002, 0.84), (0.1, 0.006, 0.74), (0.101, 0.01, 0.63), (0.101, 0.012, 0.55), (0.101, 0.012, 0.5), (0.101, 0.006, 0.44), (0.1, -0.004, 0.36), (0.1, -0.012, 0.27), (0.1, -0.014, 0.19), (0.1, -0.012, 0.135), (0.1, -0.006, 0.098))],
                             [(0.09, 0.07), (0.1, 0.078), (0.103, 0.0855), (0.097, 0.087), (0.087, 0.08), (0.08, 0.074), (0.079, 0.073), (0.077, 0.071), (0.078, 0.07), (0.074, 0.068), (0.071, 0.065), (0.07, 0.063), (0.07, 0.062)],
                             rings=38, sides=18, folds=0.0095, crease=[0.4, 0.8, 0.5, 0.3, 0.45, 0.85, 1.0, 0.95, 0.6, 0.6, 0.9, 1.1, 0.8], hem=(False, True), seam=90 * side, seed=side * 2.3)
        on = tree_of(legs[side])
        boot(k, side, tail, 0.19)
        # Pocket on the thigh, on the right side stuffed
        full = 0.02 if side > 0 else 0.009
        k.band("trousers", leg[1], leg_at(0.1, 0.008, 0.68), (0, 0, 1), 0.15, on, count=9, thickness=0.006, across=6, bulge=full, part=(-38, 38), front=(side, 0, 0))
        k.band("trousers", leg[1], leg_at(0.1, 0.007, 0.737), (0, 0, 1), 0.05, on, count=8, thickness=0.013 + full * 0.55, across=3, bulge=0.004, part=(-41, 41), front=(side, 0, 0))
        # Worn patch on one knee only
        if side < 0:
            k.band("vest", leg[1:], leg_at(0.101, 0.011, 0.51), (0, 0, 1), 0.15, on, count=11, thickness=0.0065, across=7, part=(-50, 44))

    on = tree_of(jacket)
    # Zip, lower pockets with flaps, seam across the shoulders
    k.strap("gear", trunk, [(0, 0.3, 1.44), (0, 0.3, 1.2), (0, 0.3, 1.0), (0, 0.3, 0.85)], 0.016, on, count=26, thickness=0.0055, across=3, smooth=1)
    for side in (-1, 1):
        k.strap("jacket", trunk + ["upper_leg_r", "upper_leg_l"], [(side * 0.034, 0.3, 1.46), (side * 0.034, 0.3, 1.2), (side * 0.034, 0.3, 1.0), (side * 0.034, 0.3, 0.849)], 0.045, on, count=24, thickness=0.0045, across=4, smooth=0)
        k.strap("jacket", ["hips", "upper_leg_r", "upper_leg_l"], [(side * 0.12, 0.3, 1.01), (side * 0.123, 0.3, 0.955)], 0.105, on, count=6, thickness=0.008, across=7, smooth=0)
    # Hood hanging down the back
    k.tube("jacket", ["chest", "neck"], [(-0.088, 0.05, 1.455), (-0.108, -0.01, 1.482), (-0.085, -0.085, 1.49), (0, -0.12, 1.487), (0.085, -0.085, 1.49), (0.108, -0.01, 1.482), (0.088, 0.05, 1.455)],
           [(0.016, 0.018), (0.026, 0.026), (0.033, 0.031), (0.036, 0.034), (0.033, 0.031), (0.026, 0.026), (0.016, 0.018)], up=(0, 0, 1), rings=26, sides=14, folds=0.009, crease=[0.6] * 7, seed=8.2, seam=200, name="hood")
    k.tube("jacket", ["chest"], [(-0.012, -0.105, 1.485), (-0.008, -0.137, 1.44), (0.0, -0.146, 1.385), (0.004, -0.142, 1.34), (0.006, -0.132, 1.318)],
           [(0.026, 0.085), (0.033, 0.105), (0.032, 0.1), (0.023, 0.07), (0.009, 0.028)], rings=14, sides=22, power=2.3, folds=0.009, crease=[0.7] * 5, seed=5.5, name="hood")
    # Head, neck and the scarf in the color of the team
    head(k)
    k.tube("glove", ["neck", "head", "chest"], [(0, -0.008, 1.44), (0, 0.0, 1.5), (0, 0.006, 1.56)], [(0.064, 0.068), (0.055, 0.056), (0.056, 0.055)], rings=8, sides=20, folds=0.004)
    scarf = k.tube("team", ["chest", "neck"], [(0, 0.004, 1.452), (0, 0.006, 1.475), (0, 0.007, 1.502), (0, 0.009, 1.528), (0, 0.01, 1.543)], [(0.094, 0.099), (0.092, 0.093), (0.083, 0.083), (0.077, 0.075), (0.066, 0.064)],
                   rings=13, sides=34, folds=0.0095, crease=[0.8, 1, 1, 1, 0.6], hem=(True, True), seed=6.1, seam=190)
    k.tube("team", ["chest"], [(0.004, 0.09, 1.488), (0.002, 0.121, 1.455), (0.0, 0.138, 1.41), (0.002, 0.143, 1.365), (0.004, 0.142, 1.335)], [(0.012, 0.07), (0.014, 0.076), (0.011, 0.056), (0.008, 0.03), (0.004, 0.007)],
           rings=13, sides=20, power=2.2, folds=0.007, crease=[0.8, 1, 0.8, 0.6, 0.3], seed=2.2)
    k.band("team", "upper_arm_l", arm_point(0.135, -1), DOWN_ARM * Vector((-1, 1, 1)), 0.062, tree_of(sleeves[-1]), count=24, thickness=0.004, across=5, folds=0.003)
    k.band("team", "upper_arm_r", arm_point(0.135, 1), DOWN_ARM, 0.062, tree_of(sleeves[1]), count=24, thickness=0.004, across=5, folds=0.003)
    # Harness made of old canvas, everything a little crooked
    whole = tree_of(jacket, k.parts[-3])
    k.band("vest", ["spine", "chest"], (0, 0.004, 1.165), (0.03, 0.02, 1), 0.05, on, count=36, thickness=0.004)
    back = tree_of(jacket, k.parts[-1], *[part for part in k.parts if part.name.startswith("hood")])
    for side in (-1, 1):
        k.strap("vest", ["chest", "spine"], [(side * 0.105, 0.2, 1.2), (side * 0.108, 0.2, 1.3), (side * 0.112, 0.12, 1.43), (side * 0.113, 0.0, 1.56), (side * 0.1, -0.13, 1.42), (side * 0.03, -0.2, 1.3), (-side * 0.06, -0.2, 1.18)], 0.034, back, count=26, thickness=0.0055)
        place, away, _, _ = tree_of(k.parts[-1]).find_nearest(Vector((side * 0.105, 0.3, 1.32 + side * 0.012)))
        if away.y < 0:
            away = -away
        k.pad("gear", "chest", place - away * 0.001, (0.042, 0.007, 0.018), turn=(math.degrees(math.asin(away.z)), 0, -math.degrees(math.atan2(away.x, away.y))), bevel=0.002, segments=1)
    for i, (x, tilt) in enumerate(((-0.088, 9), (-0.012, 1), (0.064, -6))):
        k.pouch("vest", ["spine", "chest"], (x, 0.153 - abs(x) * 0.13, 1.155 + (0.006 if i == 1 else 0)), (0.07, 0.036, 0.15), turn=(2, (2, -1.5, 1)[i], tilt), flap=0.34 if i < 2 else 0)
    # The third pouch is open, the magazine can be seen.
    k.pad("gear", ["spine", "chest"], (0.064, 0.146, 1.236), (0.052, 0.021, 0.06), turn=(8, 3, -6), bevel=0.004)
    k.pouch("vest", ["spine", "chest"], (0.15, 0.073, 1.135), (0.062, 0.06, 0.1), turn=(0, 2, -58), flap=0.4, bevel=0.016)
    k.pouch("vest", ["spine", "chest"], (-0.166, 0.045, 1.14), (0.055, 0.04, 0.085), turn=(0, -2, 76), flap=0.45, bevel=0.01)
    # Bag at the hip with a sling
    k.pouch("vest", ["hips", "spine"], (-0.165, -0.09, 0.935), (0.17, 0.062, 0.135), turn=(3, 4, 118), flap=0.55, bevel=0.018)
    k.pad("gear", ["hips"], (0.186, 0.02, 0.985), (0.028, 0.05, 0.1), turn=(4, -3, 0), bevel=0.007)
    return k.parts


# ---------- Defenders ----------

def helmet(k):
    """Shell with a cut out for the ears, rails, visor that is folded up and a band in the color of the team."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=30, v_segments=18, radius=1)
    middle, power = Vector((0, 0.004, 1.652)), 2.25
    for vertex in bm.verts:
        v = vertex.co
        length = (abs(v.x) ** power + abs(v.y) ** power + abs(v.z) ** power) ** (1 / power)
        vertex.co = Vector((v.x / length * 0.112, v.y / length * 0.136, v.z / length * 0.146))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.075], context="VERTS")
    for vertex in bm.verts:
        v = vertex.co
        t = ramp(v.y, -0.06, 0.05)
        edge = -0.058 * (1 - t) + 0.046 * t + 0.012 * bell(v.y - 0.02, 0.03)
        if v.z < edge:
            # Moves the lowest rows to the edge instead of cutting steps into it.
            v.z = edge + (v.z - edge) * 0.02
    for vertex in bm.verts:
        vertex.co += middle
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.0015)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.01)
    mesh = bpy.data.meshes.new("helmet")
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("helmet", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(k.m["helmet"])
    k.add(item, "head")
    on = tree_of(item)
    k.band("team", "head", (0, 0.004, 1.722), (0, -0.13, 1), 0.027, on, count=36, thickness=0.0025, across=3)
    for side in (-1, 1):
        k.pad("gear", "head", (0.1115 * side, -0.006, 1.698), (0.009, 0.1, 0.02), turn=(-7, 0, 0), bevel=0.003)
        k.pad("gear", "head", (0.117 * side, 0.024, 1.705), (0.016, 0.034, 0.034), turn=(20, 0, 0), bevel=0.008)
        # Ear protection
        k.tube("gear", "head", [(side * 0.076, -0.006, 1.64), (side * 0.1, -0.006, 1.64), (side * 0.114, -0.006, 1.64), (side * 0.12, -0.006, 1.641)], [(0.042, 0.032), (0.042, 0.032), (0.036, 0.027), (0.016, 0.012)], up=(0, 0, 1), power=2.7, rings=6, sides=14)
        k.tube("gear", "head", [(side * 0.09, 0.02, 1.61), (side * 0.077, 0.055, 1.572), (side * 0.04, 0.09, 1.545), (0, 0.101, 1.541)], [(0.008, 0.003)] * 4, up=(0, 0.6, 1), rings=8, sides=6)
    k.tube("gear", "head", [(-0.09, 0.03, 1.612), (-0.088, 0.075, 1.592), (-0.06, 0.113, 1.585), (-0.03, 0.124, 1.588)], [(0.004, 0.004)] * 3 + [(0.009, 0.006)], up=(0, 0, 1), rings=9, sides=7)
    # Visor: curved shield that stands off the helmet
    bm = bmesh.new()
    front, back = [], []
    for i in range(5):
        for rows, less in ((front, 0.0), (back, 0.005)):
            line = []
            for j in range(17):
                turn = -1 + j / 8
                a = math.radians(66 * turn)
                # Lower at the sides, so that it looks like a shield and not like a crown.
                t = i / 4 * (1 - 0.62 * abs(turn) ** 3.2)
                radius = 0.162 - less - 0.006 * t - 0.03 * t * t
                line.append(bm.verts.new((math.sin(a) * radius * 0.83, math.cos(a) * radius + 0.002, 1.703 + 0.078 * t)))
            rows.append(line)
    for rows in (front, back):
        for a, b in zip(rows, rows[1:]):
            for j in range(16):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    edge = lambda rows: rows[0] + [row[-1] for row in rows[1:]] + rows[-1][-2::-1] + [row[0] for row in rows[-2:0:-1]]  # noqa: E731
    outer, inner = edge(front), edge(back)
    for i in range(len(outer)):
        bm.faces.new((outer[i - 1], outer[i], inner[i], inner[i - 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("visor")
    bm.to_mesh(mesh)
    bm.free()
    visor = bpy.data.objects.new("visor", mesh)
    bpy.context.scene.collection.objects.link(visor)
    mesh.materials.append(k.m["lens"])
    k.add(visor, "head")
    rim = [(math.sin(a) * 0.1605 * 0.83, math.cos(a) * 0.1605 + 0.002, 1.702) for a in (math.radians(-65 + 130 * j / 10) for j in range(11))]
    k.tube("gear", "head", rim, [(0.0055, 0.0055)] * len(rim), up=(0, 0, 1), power=3.5, rings=15, sides=6)
    for side in (-1, 1):
        k.pad("gear", "head", (0.1225 * side, 0.05, 1.712), (0.007, 0.055, 0.02), turn=(8, 0, 5 * side), bevel=0.002, segments=1)
    return on


def unit(k):
    trunk, tails = ["hips", "spine", "chest", "neck"], ((1, "_r"), (-1, "_l"))
    k.tube("trousers", ["hips", "upper_leg_r", "upper_leg_l"], [(0, 0, 0.85), (0, -0.002, 0.89), (0, -0.004, 0.95), (0, -0.004, 1.02)], [(0.07, 0.07), (0.112, 0.148), (0.117, 0.163), (0.112, 0.158)], rings=9, sides=28, power=2.3, folds=0.004)
    shirt = k.tube("jacket", trunk, [(0, -0.004, 0.99), (0, 0, 1.06), (0, 0.004, 1.14), (0, 0.004, 1.24), (0, 0.0, 1.34), (0, -0.006, 1.405), (0, -0.008, 1.45), (0, -0.004, 1.49)],
                   [(0.114, 0.16), (0.11, 0.154), (0.11, 0.154), (0.118, 0.168), (0.119, 0.178), (0.104, 0.166), (0.082, 0.112), (0.066, 0.07)], rings=12, sides=26, power=2.3, folds=0.005)
    # Heavy vest: closed carrier, on top of it the plates
    carrier = k.tube("vest", trunk, [(0, 0.004, 1.03), (0, 0.005, 1.06), (0, 0.006, 1.14), (0, 0.006, 1.24), (0, 0.004, 1.31), (0, 0.002, 1.365), (0, 0.0, 1.39)],
                     [(0.135, 0.176), (0.139, 0.181), (0.139, 0.181), (0.146, 0.186), (0.143, 0.176), (0.131, 0.152), (0.118, 0.13)], rings=14, sides=30, power=2.9, folds=0.003, crease=[0.3, 0.7, 0.8, 0.4, 0.4, 0.3, 0.2], hem=(True, True), seam=90)
    k.tube("vest", ["spine", "chest"], [(0, 0.148, 1.095), (0, 0.153, 1.115), (0, 0.157, 1.22), (0, 0.152, 1.33), (0, 0.142, 1.372)], [(0.012, 0.118), (0.021, 0.13), (0.023, 0.132), (0.021, 0.122), (0.01, 0.094)], power=4.5, rings=8, sides=20, crease=[0.1] * 5)
    front_plate = k.parts[-1]
    k.tube("vest", ["spine", "chest"], [(0, -0.138, 1.085), (0, -0.143, 1.105), (0, -0.147, 1.22), (0, -0.142, 1.35), (0, -0.13, 1.4)], [(0.012, 0.122), (0.022, 0.134), (0.024, 0.136), (0.022, 0.128), (0.01, 0.1)], power=4.5, rings=8, sides=20, crease=[0.1] * 5)
    back_plate = k.parts[-1]
    vest = tree_of(shirt, carrier, front_plate, back_plate)
    # Wide straps over the shoulders and the stiff collar
    for side in (-1, 1):
        k.strap("vest", ["chest"], [(side * 0.09, 0.22, 1.335), (side * 0.1, 0.17, 1.41), (side * 0.108, 0.05, 1.56), (side * 0.108, -0.04, 1.56), (side * 0.1, -0.17, 1.42), (side * 0.09, -0.22, 1.33)], 0.074, vest, count=14, thickness=0.012, across=4, smooth=3)
        k.pad("gear", "chest", (side * 0.094, 0.176, 1.337), (0.05, 0.009, 0.024), turn=(6, 0, side * -4), bevel=0.003, segments=1)
        # Side plates with their straps
        k.pad("vest", ["spine", "chest"], (side * 0.184, 0.006, 1.165), (0.032, 0.15, 0.15), turn=(0, side * -1, 0), bevel=0.012)
        for z in (1.125, 1.2):
            k.strap("gear", ["spine", "chest"], [(side * 0.13, 0.25, z), (side * 0.24, 0.1, z), (side * 0.26, 0.0, z), (side * 0.24, -0.1, z), (side * 0.13, -0.25, z)], 0.024, tree_of(carrier, front_plate, back_plate, k.parts[-1]), count=16, thickness=0.003, across=2)
    k.tube("vest", ["chest", "neck"], [(0, -0.004, 1.43), (0, -0.002, 1.46), (0, 0.001, 1.495), (0, 0.003, 1.525)], [(0.112, 0.13), (0.106, 0.116), (0.097, 0.102), (0.094, 0.097)], rings=6, sides=30, power=2.2, folds=0.002, hem=(False, True), seam=0)
    k.tube("glove", ["neck", "head", "chest"], [(0, -0.008, 1.44), (0, 0.0, 1.5), (0, 0.006, 1.57)], [(0.07, 0.074), (0.064, 0.065), (0.063, 0.062)], rings=7, sides=16, folds=0.004)
    head(k, rings=13)
    helmet(k)

    front = tree_of(carrier, front_plate)
    for i in range(3):
        k.strap("gear", ["spine", "chest"], [(-0.115, 0.25, 1.262 + 0.031 * i), (0, 0.27, 1.262 + 0.031 * i), (0.115, 0.25, 1.262 + 0.031 * i)], 0.017, front, count=7, thickness=0.0022, across=2, smooth=0)
    for i in range(3):
        x = (i - 1) * 0.082
        k.pouch("vest", ["spine", "chest"], (x, 0.195, 1.15), (0.074, 0.036, 0.128), turn=(1, 0, x * -40), flap=0.4)
    # Radio with a coiled cable, on the other side a small pouch
    k.pad("gear", "chest", (-0.103, 0.186, 1.325), (0.052, 0.032, 0.09), turn=(4, 0, 6), bevel=0.006)
    k.pad("sole", "chest", (-0.103, 0.203, 1.342), (0.036, 0.004, 0.02), turn=(4, 0, 6), bevel=0.001, segments=1)
    k.tube("sole", "chest", [(-0.118, 0.186, 1.365), (-0.12, 0.184, 1.42), (-0.124, 0.178, 1.5)], [(0.0052, 0.0052), (0.004, 0.004), (0.003, 0.003)], rings=4, sides=7)
    k.tube("sole", "chest", [(-0.085, 0.19, 1.368), (-0.074, 0.176, 1.405), (-0.075, 0.12, 1.47), (-0.082, 0.06, 1.505)], [(0.0036, 0.0036)] * 4, rings=9, sides=6)
    k.pouch("vest", "chest", (0.098, 0.184, 1.325), (0.056, 0.026, 0.07), turn=(4, 0, -5), flap=0.45, bevel=0.007)
    # Strip in the color of the team on the back, and a flat pack below it
    k.pouch("vest", ["spine", "chest"], (0, -0.198, 1.21), (0.2, 0.06, 0.2), turn=(0, 0, 180), flap=0.45, bevel=0.018)
    k.strap("team", ["spine", "chest"], [(-0.088, -0.3, 1.268), (0, -0.3, 1.268), (0.088, -0.3, 1.268)], 0.052, tree_of(k.parts[-3], k.parts[-2]), count=7, thickness=0.004, across=3, smooth=0)

    # Belt with pouches
    k.band("gear", "hips", (0, -0.004, 0.995), (0, 0, 1), 0.046, tree_of(shirt, k.parts[0]), count=28, thickness=0.006)
    k.pad("gear", "hips", (0, 0.122, 0.995), (0.052, 0.012, 0.04), bevel=0.004)
    k.pouch("vest", "hips", (-0.165, 0.055, 0.965), (0.085, 0.04, 0.1), turn=(0, 0, 68), bevel=0.011)
    k.pouch("vest", "hips", (-0.118, -0.115, 0.965), (0.09, 0.045, 0.105), turn=(0, 0, 148), bevel=0.012)
    k.pouch("vest", "hips", (0.11, -0.118, 0.965), (0.1, 0.05, 0.115), turn=(0, 0, 212), bevel=0.014)
    k.pouch("vest", "hips", (0.118, 0.098, 0.968), (0.062, 0.034, 0.085), turn=(0, 0, -42), bevel=0.009)

    for side, tail in tails:
        def leg_at(x, y, z):
            return mirrored((x, y, z), side)

        arm, leg = ["shoulder" + tail, "upper_arm" + tail, "lower_arm" + tail, "chest"], ["hips", "upper_leg" + tail, "lower_leg" + tail]
        sleeve = k.tube("jacket", arm, shoulder_seam(side) + [arm_point(t, side) for t in (0.0, 0.06, 0.13, 0.2, 0.26, 0.3, 0.36, 0.43, 0.505)],
                        [(0.06, 0.046), (0.067, 0.054), (0.069, 0.06), (0.066, 0.06), (0.062, 0.058), (0.057, 0.055), (0.056, 0.054), (0.057, 0.054), (0.053, 0.051), (0.046, 0.044), (0.04, 0.038)],
                        rings=24, sides=16, folds=0.0055, crease=[0.2, 0.2, 0.3, 0.4, 0.5, 0.8, 1.0, 1.0, 0.7, 0.6, 0.5], hem=(False, True), seam=180, seed=side * 3.3)
        on = tree_of(sleeve)
        down = DOWN_ARM * Vector((side, 1, 1))
        # Plate on the shoulder, below it the band in the color of the team, pad on the elbow
        outside = mirrored((math.cos(ARM), 0, math.sin(ARM)), side)
        k.band("vest", ["upper_arm" + tail, "shoulder" + tail], arm_point(0.045, side), down, 0.12, on, count=11, thickness=0.012, across=5, bulge=0.012, part=(-95, 95), front=outside)
        k.band("team", "upper_arm" + tail, arm_point(0.148, side), down, 0.055, on, count=22, thickness=0.004, across=3)
        k.band("gear", ["lower_arm" + tail], arm_point(0.3, side), down, 0.11, on, count=9, thickness=0.009, across=5, bulge=0.013, part=(-72, 72), sink=0.016, front=(outside - Vector((0, 0.9, 0))))
        for t in (0.262, 0.338):
            k.band("gear", ["upper_arm" + tail if t < 0.28 else "lower_arm" + tail], arm_point(t, side), down, 0.018, on, count=14, thickness=0.005, across=2)
        at, bone = hand(k, side, tail, bare=False)
        # Hard knuckles
        k.pad("gear", bone, at(0.073, -0.0185, -0.001), (0.014, 0.074, 0.026), turn=(0, -45 * side, 0), bevel=0.006)
        for i in range(4):
            c = 0.031 - i * 0.0205
            k.pad("gear", bone, at(0.1, 0.006, c), (0.007, 0.013, 0.021), turn=(0, (-45 + 32) * side, 0), bevel=0.003, segments=1)

        trouser = k.tube("trousers", leg, [leg_at(*p) for p in ((0.075, 0, 0.965), (0.089, 0, 0.92), (0.097, 0.002, 0.84), (0.1, 0.006, 0.74), (0.101, 0.01, 0.63), (0.101, 0.012, 0.55), (0.101, 0.012, 0.5), (0.101, 0.006, 0.44), (0.1, -0.006, 0.36), (0.1, -0.012, 0.29), (0.1, -0.013, 0.255), (0.1, -0.013, 0.232))],
                         [(0.1, 0.074), (0.107, 0.087), (0.103, 0.0875), (0.094, 0.084), (0.082, 0.075), (0.074, 0.068), (0.073, 0.067), (0.072, 0.066), (0.075, 0.068), (0.073, 0.068), (0.067, 0.063), (0.055, 0.051)],
                         rings=32, sides=18, folds=0.007, crease=[0.4, 0.7, 0.4, 0.3, 0.4, 0.8, 1.0, 0.9, 0.6, 0.9, 1.0, 0.5], seam=90 * side, seed=side * 5.7)
        on = tree_of(trouser)
        boot(k, side, tail, 0.265)
        # Knee: soft pad with a hard cap and two straps
        k.band("vest", [leg[2], leg[1]], leg_at(0.101, 0.012, 0.505), (0, 0, 1), 0.165, on, count=11, thickness=0.008, across=5, bulge=0.012, part=(-78, 78), sink=0.022)
        k.band("gear", [leg[2], leg[1]], leg_at(0.101, 0.012, 0.508), (0, 0, 1), 0.115, tree_of(k.parts[-1]), count=10, thickness=0.007, across=5, bulge=0.014, part=(-52, 52))
        for z in (0.558, 0.448):
            k.band("gear", leg[1] if z > 0.5 else leg[2], leg_at(0.101, 0.01, z), (0, 0, 1), 0.02, on, count=16, thickness=0.0055, across=2)
        if side > 0:
            # Holster on the thigh
            for z in (0.8, 0.735):
                k.band("gear", leg[1], leg_at(0.1, 0.004, z), (0, 0, 1), 0.026, on, count=18, thickness=0.0065, across=2)
            k.pad("gear", leg[1], (0.2, 0.012, 0.785), (0.034, 0.072, 0.165), turn=(6, -3, 0), bevel=0.01)
            k.pad("sole", leg[1], (0.203, 0.0, 0.888), (0.024, 0.036, 0.075), turn=(16, -2, 0), bevel=0.008)
            k.strap("gear", ["hips", leg[1]], [(0.22, 0.012, 0.98), (0.225, 0.012, 0.92), (0.226, 0.012, 0.85)], 0.034, tree_of(k.parts[-2], trouser), count=5, thickness=0.004, across=2, smooth=0)
        else:
            k.band("trousers", leg[1], leg_at(0.1, 0.006, 0.715), (0, 0, 1), 0.14, on, count=8, thickness=0.006, across=5, bulge=0.01, part=(-38, 38), front=(side, 0, 0))
            k.band("trousers", leg[1], leg_at(0.1, 0.006, 0.767), (0, 0, 1), 0.048, on, count=7, thickness=0.016, across=3, bulge=0.003, part=(-41, 41), front=(side, 0, 0))
    return k.parts


# ---------- Colors ----------

def skin(name, color):
    """Skin, and where the points say so, an eye."""
    material = fabric(name, color, 0.5, folds=0.0002, weave=0.00012, wear=0.0, faded=(1.05, 1.0, 1.0), dirt=0.3)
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

    place = nodes.new("ShaderNodeSeparateXYZ")
    links.new(nodes.new("ShaderNodeTexCoord").outputs["Object"], place.inputs[0])
    away = calc("SUBTRACT", calc("ABSOLUTE", place.outputs[0], 0), EYE.x)
    high = calc("SUBTRACT", place.outputs[2], HEAD.z + EYE.z)
    distance = calc("SQRT", calc("ADD", calc("MULTIPLY", away, away), calc("MULTIPLY", high, high)), 0)
    mark = nodes.new("ShaderNodeAttribute")
    mark.attribute_name = "crease"
    eye = calc("GREATER_THAN", mark.outputs["Fac"], 0.9)
    # Only the head: folds of other parts use the same value.
    eye = calc("MULTIPLY", eye, calc("GREATER_THAN", place.outputs[2], 1.6))
    picture = blend((0.52, 0.47, 0.43), (0.075, 0.045, 0.022), calc("LESS_THAN", distance, 0.0061))
    picture = blend(picture.outputs[2], (0.008, 0.007, 0.006), calc("LESS_THAN", distance, 0.0028))
    # Brows: a soft dark arch above the eyes.
    arch = calc("ABSOLUTE", calc("ADD", calc("SUBTRACT", high, 0.0128), calc("MULTIPLY", calc("MULTIPLY", away, away), 9.0)), 0)
    brow = calc("MULTIPLY", calc("MAXIMUM", calc("SUBTRACT", 1.0, calc("DIVIDE", arch, 0.0042)), 0.0), calc("LESS_THAN", calc("ABSOLUTE", away, 0), 0.0165))
    face = blend(nodes[names[0]].outputs[2], (0.05, 0.03, 0.02), calc("MULTIPLY", brow, 0.85))
    final = blend(face.outputs[2], picture.outputs[2], eye)
    orm = nodes[names[1]]
    links.new(calc("SUBTRACT", orm.inputs[1].links[0].from_socket, calc("MULTIPLY", eye, 0.35)), orm.inputs[1])
    names[0] = final.name
    material.node_tree["parts"] = names
    return material


def raider_surfaces():
    return {
        "jacket": fabric("jacket", (0.2, 0.135, 0.075), 0.93, folds=0.0034, stitches=0.5, wear=0.5, dirt=0.3, faded=(1.35, 1.32, 1.28)),
        "trousers": fabric("trousers", (0.074, 0.079, 0.082), 0.94, folds=0.0032, stitches=0.45, wear=0.45, dirt=0.3, mud=0.6, faded=(1.5, 1.47, 1.42)),
        "vest": fabric("vest", (0.21, 0.185, 0.115), 0.92, folds=0.0016, weave=0.0005, stitches=0.45, wear=0.6, dirt=0.4),
        "gear": fabric("gear", (0.032, 0.031, 0.03), 0.62, folds=0.0004, weave=0.0002, wear=0.75, faded=(2.0, 1.9, 1.8), dirt=0.35),
        "glove": fabric("glove", (0.038, 0.034, 0.031), 0.93, folds=0.0016, weave=0.0005, stitches=0.4, wear=0.35, dirt=0.4, rib=0.0052, faded=(1.7, 1.6, 1.5)),
        "boots": fabric("boots", (0.07, 0.041, 0.022), 0.7, folds=0.0016, weave=0.0002, stitches=0.5, wear=0.75, dirt=0.45, mud=0.3),
        "sole": fabric("sole", (0.028, 0.025, 0.022), 0.85, folds=0.0, wear=0.4, mud=0.2),
        "skin": skin("skin", (0.42, 0.24, 0.16)),
        "team": fabric("team", (0.62, 0.62, 0.6), 0.93, folds=0.0026, weave=0.0005, stitches=0.0, wear=0.3, dirt=0.25, faded=(1.3, 1.3, 1.3)),
    }


def unit_surfaces():
    return {
        "jacket": fabric("jacket", (0.042, 0.052, 0.07), 0.9, folds=0.0026, stitches=0.5, wear=0.3, dirt=0.2, faded=(1.5, 1.5, 1.5)),
        "trousers": fabric("trousers", (0.042, 0.051, 0.067), 0.9, folds=0.0027, stitches=0.5, wear=0.35, dirt=0.25, mud=0.12, faded=(1.55, 1.5, 1.45)),
        "vest": fabric("vest", (0.024, 0.028, 0.034), 0.86, folds=0.0012, weave=0.00055, stitches=0.6, wear=0.45, dirt=0.2, faded=(1.7, 1.7, 1.7)),
        "gear": fabric("gear", (0.02, 0.021, 0.023), 0.5, folds=0.0002, weave=0.00015, wear=0.7, dirt=0.25, faded=(1.5, 1.5, 1.5)),
        "glove": fabric("glove", (0.023, 0.024, 0.027), 0.86, folds=0.0014, weave=0.0004, stitches=0.4, wear=0.3, dirt=0.15, rib=0.0052, faded=(1.7, 1.7, 1.7)),
        "helmet": fabric("helmet", (0.062, 0.07, 0.082), 0.56, folds=0.0, weave=0.0001, wear=0.8, dirt=0.4, faded=(1.4, 1.4, 1.4)),
        "boots": fabric("boots", (0.024, 0.023, 0.023), 0.52, folds=0.0013, weave=0.00015, stitches=0.4, wear=0.55, dirt=0.3, mud=0.14),
        "sole": fabric("sole", (0.018, 0.018, 0.018), 0.8, folds=0.0, wear=0.4, mud=0.15),
        "skin": skin("skin", (0.46, 0.28, 0.2)),
        "lens": fabric("lens", (0.02, 0.028, 0.034), 0.12, folds=0.0, weave=0.0, wear=0.25, dirt=0.12, metallic=0.55),
        "team": fabric("team", (0.62, 0.62, 0.6), 0.9, folds=0.0012, weave=0.0004, stitches=0.0, wear=0.25, dirt=0.15, faded=(1.3, 1.3, 1.3)),
    }


BUILDERS = {"raider": (raider, raider_surfaces), "operator": (unit, unit_surfaces)}
