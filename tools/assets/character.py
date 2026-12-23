"""Builds the player character of the base game with skeleton and animations.

Usage: python character.py <output file> [--preview folder] [--robot] [--body file]
With --body a second file shows the figure lying on the ground.
In Blender the figure looks towards +Y and its right side is +X. Height 1.8 m including the helmet.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from mathutils import Euler, Quaternion, noise as space_noise  # noqa: E402

ARM = math.radians(45)
SHOULDER = Vector((0.185, 0.0, 1.425))
DOWN_ARM = Vector((math.sin(ARM), 0, -math.cos(ARM)))
ELBOW, WRIST = SHOULDER + DOWN_ARM * 0.285, SHOULDER + DOWN_ARM * 0.54
FINGERS = WRIST + DOWN_ARM * 0.1
HIP, KNEE, ANKLE, TOE = Vector((0.095, 0, 0.93)), Vector((0.1, 0.012, 0.5)), Vector((0.1, -0.012, 0.09)), Vector((0.105, 0.14, 0.03))

BONES = {
    "root": (None, (0, 0, 0), (0, 0.2, 0)),
    "hips": ("root", (0, 0, 0.96), (0, 0, 1.06)),
    "spine": ("hips", (0, 0, 1.06), (0, 0, 1.22)),
    "chest": ("spine", (0, 0, 1.22), (0, 0, 1.46)),
    "neck": ("chest", (0, 0, 1.46), (0, 0.015, 1.55)),
    "head": ("neck", (0, 0.015, 1.55), (0, 0.015, 1.78)),
    "weapon": ("chest", (0, 0.3, 1.36), (0, 0.4, 1.36)),
}


def mirrored(point, side):
    return Vector((point[0] * side, point[1], point[2]))


for suffix, sign in (("_r", 1), ("_l", -1)):
    for bone, parent, start, end in (
            ("shoulder", "chest", (0.03, 0, 1.42), SHOULDER), ("upper_arm", "shoulder", SHOULDER, ELBOW),
            ("lower_arm", "upper_arm", ELBOW, WRIST), ("hand", "lower_arm", WRIST, FINGERS),
            ("upper_leg", "hips", HIP, KNEE), ("lower_leg", "upper_leg", KNEE, ANKLE), ("foot", "lower_leg", ANKLE, TOE)):
        BONES[bone + suffix] = (parent if parent in ("chest", "hips") else parent + suffix, mirrored(start, sign), mirrored(end, sign))


# ---------- Shapes ----------

def sweep(path, sizes, material, bones, up=(0, 1, 0), power=2.0, sides=14, smooth=1, folds=0.0, name="part"):
    """Tube with a changing oval cross section. sizes: (along up, across) radius for each point of the path."""
    path = [Vector(p) for p in path]
    bm = bmesh.new()
    rings = []
    for i, point in enumerate(path):
        along = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        first = Vector(up) - along * along.dot(Vector(up))
        first.normalize()
        second = along.cross(first)
        a, b = sizes[i]
        circle = []
        for k in range(sides):
            angle = 2 * math.pi * k / sides
            c, s = math.cos(angle), math.sin(angle)
            circle.append(bm.verts.new(point + first * a * math.copysign(abs(c) ** (2 / power), c) + second * b * math.copysign(abs(s) ** (2 / power), s)))
        rings.append(circle)
    for a, b in zip(rings, rings[1:]):
        for k in range(sides):
            bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    item = _finish_mesh(bm, name, material)
    return dress(item, bones, smooth, folds)


def _finish_mesh(bm, name, material):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(material)
    return item


def dress(item, bones, smooth=0, folds=0.0):
    """Applies smoothing and cloth folds, then binds the part to its bones."""
    if smooth:
        bpy.ops.object.select_all(action="DESELECT")
        item.select_set(True)
        bpy.context.view_layer.objects.active = item
        modifier = item.modifiers.new("smooth", "SUBSURF")
        modifier.levels = smooth
        bpy.ops.object.modifier_apply(modifier="smooth")
    if folds:
        for vertex in item.data.vertices:
            p = vertex.co
            wave = space_noise.noise(Vector((p.x * 9, p.y * 9, p.z * 26))) + 0.5 * space_noise.noise(p * 40)
            vertex.co += vertex.normal * wave * folds
    bones = [bones] if isinstance(bones, str) else bones
    groups = {bone: item.vertex_groups.new(name=bone) for bone in bones}
    for vertex in item.data.vertices:
        weights = {}
        for bone in bones:
            _, start, end = BONES[bone]
            start, end = Vector(start), Vector(end)
            way = end - start
            t = max(0.0, min(1.0, (vertex.co - start).dot(way) / way.length_squared))
            weights[bone] = 1 / max((vertex.co - start - way * t).length, 0.004) ** 5
        total = sum(weights.values())
        for bone, weight in weights.items():
            if weight / total > 0.02:
                groups[bone].add([vertex.index], weight / total, "REPLACE")
    return item


def block(center, size, material, bone, bevel=0.008, turn=(0, 0, 0)):
    item = box((0, 0, 0), size, material, min(bevel, min(size) * 0.45), segments=2)
    item.data.transform(Matrix.Translation(center) @ Euler([math.radians(v) for v in turn]).to_matrix().to_4x4())
    return dress(item, bone)


def shell(center, radius, material, bone, cut_z, power=2.2, thickness=0.012, brim=None):
    """Upper part of an egg shape with an open bottom, for the helmet."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=40, v_segments=24, radius=1)
    for vertex in bm.verts:
        v = vertex.co
        length = (abs(v.x) ** power + abs(v.y) ** power + abs(v.z) ** power) ** (1 / power)
        vertex.co = Vector((v.x / length * radius[0], v.y / length * radius[1], v.z / length * radius[2]))
    limit = [vertex for vertex in bm.verts if vertex.co.z < cut_z(vertex.co)]
    bmesh.ops.delete(bm, geom=limit, context="VERTS")
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=thickness)
    for vertex in bm.verts:
        vertex.co += Vector(center)
    return dress(_finish_mesh(bm, "shell", material), bone, 0)


def finger(points, radius, material, bone):
    return sweep(points, [(radius, radius)] * (len(points) - 1) + [(radius * 0.8, radius * 0.8)], material, bone, up=(0.3, 0.9, 0.2), sides=8, smooth=0)


def side_parts(m, sign, tail):
    """Arm, hand, leg and boot of one side."""
    def at(point):
        return mirrored(point, sign)

    def along(t0, start=SHOULDER, way=DOWN_ARM):
        return at(start + way * t0)

    arm = ["shoulder" + tail, "upper_arm" + tail, "lower_arm" + tail, "chest"]
    parts = [
        sweep([at((0.1, 0, 1.415)), at((0.15, 0, 1.425)), along(0.02), along(0.08), along(0.16), along(0.24), along(0.285), along(0.33), along(0.4), along(0.48), along(0.525)],
              [(0.075, 0.07), (0.078, 0.072), (0.073, 0.068), (0.066, 0.062), (0.061, 0.058), (0.056, 0.053), (0.055, 0.052), (0.056, 0.053), (0.05, 0.048), (0.041, 0.04), (0.039, 0.038)],
              m["team"], arm, folds=0.0045, sides=16, smooth=1),
        block(along(0.292) + Vector((0.034 * sign, 0, 0.034)), (0.05, 0.085, 0.12), m["gear"], "lower_arm" + tail, 0.02, (0, -45 * sign, 0)),
        sweep([along(0.5), along(0.53), along(0.555)], [(0.043, 0.041), (0.044, 0.042), (0.04, 0.036)], m["gear"], "lower_arm" + tail),
    ]
    # Hand: closed as if it held a grip. x along the hand, palm towards the body, thumb to the front.
    y_axis, palm, thumb = at(DOWN_ARM), at((-math.cos(ARM), 0, -math.sin(ARM))), Vector((0, 1, 0))

    def hand(a, b, c):
        return at(WRIST) + y_axis * a + palm * b + thumb * c

    glove, hand_bone = m["glove"], "hand" + tail
    parts.append(sweep([hand(0.0, 0, 0), hand(0.03, 0, 0.0), hand(0.065, 0.002, 0), hand(0.09, 0.008, 0)], [(0.031, 0.022), (0.039, 0.021), (0.043, 0.019), (0.04, 0.015)], glove, hand_bone, up=(0, 1, 0), power=2.8))
    for i in range(4):
        c = 0.031 - i * 0.0205
        reach = (0.026, 0.03, 0.027, 0.021)[i]
        parts.append(finger([hand(0.078, 0.004, c), hand(0.088 + reach * 0.35, 0.012, c), hand(0.09 + reach * 0.45, 0.034, c), hand(0.078 + reach * 0.1, 0.052, c * 0.96), hand(0.052, 0.054, c * 0.93)], 0.0108, glove, hand_bone))
    parts.append(finger([hand(0.018, 0.01, 0.03), hand(0.04, 0.026, 0.048), hand(0.066, 0.04, 0.05), hand(0.088, 0.046, 0.044)], 0.0125, glove, hand_bone))
    parts.append(block(hand(0.06, -0.018, 0), (0.012, 0.066, 0.045), m["gear"], hand_bone, 0.005, (0, -45 * sign, 0)))

    leg = ["hips", "upper_leg" + tail, "lower_leg" + tail]
    parts += [
        sweep([at((0.07, 0.0, 0.985)), at((0.088, 0, 0.92)), at((0.096, 0.002, 0.84)), at((0.099, 0.006, 0.74)), at((0.1, 0.01, 0.63)), at((0.1, 0.012, 0.55)), at((0.1, 0.012, 0.5)), at((0.1, 0.008, 0.45)), at((0.1, -0.004, 0.37)), at((0.1, -0.01, 0.28)), at((0.1, -0.012, 0.215)), at((0.1, -0.012, 0.19))],
              [(0.1, 0.075), (0.106, 0.086), (0.1, 0.086), (0.091, 0.081), (0.08, 0.072), (0.071, 0.065), (0.07, 0.064), (0.069, 0.063), (0.071, 0.064), (0.067, 0.061), (0.061, 0.057), (0.05, 0.048)],
              m["trousers"], leg, folds=0.006, sides=18, smooth=1),
        sweep([at((0.1, 0.07, 0.575)), at((0.1, 0.083, 0.54)), at((0.1, 0.084, 0.49)), at((0.1, 0.07, 0.435))], [(0.012, 0.045), (0.02, 0.055), (0.02, 0.054), (0.011, 0.04)], m["gear"], ["upper_leg" + tail, "lower_leg" + tail], power=3),
        # Boot
        sweep([at((0.1, -0.012, 0.27)), at((0.1, -0.012, 0.2)), at((0.1, -0.012, 0.13)), at((0.1, -0.004, 0.085)), at((0.1, 0.008, 0.045))], [(0.058, 0.052), (0.054, 0.049), (0.052, 0.046), (0.06, 0.046), (0.075, 0.046)], m["boots"], ["lower_leg" + tail, "foot" + tail]),
        sweep([at((0.1, -0.075, 0.045)), at((0.1, -0.04, 0.055)), at((0.101, 0.03, 0.062)), at((0.103, 0.09, 0.048)), at((0.104, 0.15, 0.04)), at((0.104, 0.185, 0.032))], [(0.032, 0.036), (0.042, 0.042), (0.05, 0.046), (0.036, 0.05), (0.028, 0.047), (0.014, 0.03)], m["boots"], "foot" + tail, up=(0, 0, 1), power=2.6),
        sweep([at((0.1, -0.085, 0.012)), at((0.1, -0.05, 0.012)), at((0.102, 0.04, 0.012)), at((0.104, 0.12, 0.012)), at((0.104, 0.195, 0.014))], [(0.012, 0.036), (0.012, 0.045), (0.012, 0.046), (0.012, 0.053), (0.011, 0.032)], m["sole"], "foot" + tail, up=(0, 0, 1), power=4),
    ]
    for i in range(5):
        parts.append(block(at((0.1, 0.0445 + (0.004 if i < 3 else 0.012 * (i - 2)), 0.235 - i * 0.033)), (0.034, 0.008, 0.006), m["sole"], "lower_leg" + tail if i < 4 else "foot" + tail, 0.003))
    return parts


def build(m):
    torso = ["hips", "spine", "chest", "neck"]
    parts = [
        sweep([(0, 0, 0.865), (0, -0.004, 0.9), (0, -0.004, 0.95), (0, -0.004, 1.0)], [(0.085, 0.09), (0.112, 0.15), (0.117, 0.162), (0.112, 0.156)], m["trousers"], "hips", folds=0.003, sides=24, power=2.3),
        sweep([(0, -0.004, 0.985), (0, 0, 1.06), (0, 0.004, 1.14), (0, 0.006, 1.24), (0, 0.002, 1.34), (0, -0.004, 1.41), (0, -0.006, 1.455), (0, -0.002, 1.485)],
              [(0.112, 0.158), (0.105, 0.148), (0.105, 0.147), (0.115, 0.162), (0.117, 0.172), (0.1, 0.16), (0.07, 0.1), (0.056, 0.062)],
              m["team"], torso, folds=0.004, sides=28, smooth=1, power=2.3),
        sweep([(0, -0.004, 0.965), (0, -0.004, 1.015)], [(0.121, 0.168), (0.12, 0.166)], m["gear"], "hips", sides=32, power=2.3, smooth=0),
        # Neck and face with a cloth mask
        sweep([(0, -0.004, 1.45), (0, 0.0, 1.5), (0, 0.006, 1.56)], [(0.062, 0.066), (0.056, 0.056), (0.056, 0.055)], m["glove"], ["neck", "head", "chest"], folds=0.003),
        sweep([(0, 0.022, 1.535), (0, 0.028, 1.56), (0, 0.022, 1.6), (0, 0.014, 1.65), (0, 0.008, 1.7), (0, 0.004, 1.74)],
              [(0.052, 0.042), (0.078, 0.058), (0.089, 0.069), (0.093, 0.074), (0.088, 0.073), (0.05, 0.045)], m["glove"], "head", sides=24, smooth=1, power=2.2),
        sweep([(0, 0.1, 1.6), (0, 0.118, 1.608), (0, 0.108, 1.63)], [(0.008, 0.01), (0.013, 0.014), (0.012, 0.01)], m["glove"], "head", up=(0, 0, 1)),
        block((0, 0.1, 1.652), (0.112, 0.028, 0.036), m["skin"], "head", 0.012),
        # Goggles
        sweep([(-0.072, 0.066, 1.662), (-0.05, 0.1, 1.66), (0, 0.118, 1.659), (0.05, 0.1, 1.66), (0.072, 0.066, 1.662)], [(0.02, 0.01), (0.027, 0.013), (0.027, 0.013), (0.027, 0.013), (0.02, 0.01)], m["sole"], "head", up=(0, 0, 1), power=3.4),
        sweep([(-0.056, 0.105, 1.661), (-0.035, 0.121, 1.66), (0, 0.1275, 1.659), (0.035, 0.121, 1.66), (0.056, 0.105, 1.661)], [(0.013, 0.004), (0.019, 0.006), (0.0195, 0.006), (0.019, 0.006), (0.013, 0.004)], m["lens"], "head", up=(0, 0, 1), power=3.4),
        shell((0, 0.004, 1.655), (0.112, 0.135, 0.142), m["team"], "head", lambda v: 0.045 if v.y > 0.03 else (-0.018 if v.y < -0.05 else 0.045 - (0.03 - v.y) / 0.08 * 0.063)),
    ]
    for sign in (-1, 1):
        parts += [
            block((0.108 * sign, 0.004, 1.695), (0.014, 0.11, 0.022), m["gear"], "head", 0.004),
            sweep([(0.082 * sign, -0.006, 1.635), (0.115 * sign, -0.006, 1.635)], [(0.042, 0.03), (0.038, 0.027)], m["gear"], "head", up=(0, 0, 1), power=2.6),
            sweep([(0.088 * sign, 0.03, 1.62), (0.074 * sign, 0.062, 1.578), (0.03 * sign, 0.088, 1.545), (0, 0.092, 1.54)], [(0.007, 0.003)] * 4, m["gear"], "head", up=(0, 0.5, 1), sides=8),
            # Shoulder straps
            sweep([(0.098 * sign, 0.118, 1.33), (0.1 * sign, 0.1, 1.41), (0.102 * sign, 0.045, 1.482), (0.102 * sign, -0.03, 1.488), (0.1 * sign, -0.095, 1.43), (0.098 * sign, -0.12, 1.34)], [(0.012, 0.03)] * 6, m["vest"], ["chest"], up=(0, 0.6, 0.8), power=4),
            block((0.155 * sign, 0.012, 1.17), (0.04, 0.15, 0.09), m["vest"], ["spine", "chest"], 0.012),
        ]
    # Vest with plates and pouches
    parts += [
        sweep([(0, 0.105, 1.09), (0, 0.118, 1.12), (0, 0.126, 1.22), (0, 0.124, 1.32), (0, 0.105, 1.385)], [(0.028, 0.125), (0.033, 0.142), (0.034, 0.145), (0.032, 0.135), (0.02, 0.1)], m["vest"], ["spine", "chest"], power=4, sides=24),
        sweep([(0, -0.105, 1.09), (0, -0.118, 1.12), (0, -0.126, 1.22), (0, -0.122, 1.34), (0, -0.105, 1.41)], [(0.028, 0.125), (0.033, 0.142), (0.034, 0.145), (0.032, 0.14), (0.02, 0.11)], m["vest"], ["spine", "chest"], power=4, sides=24),
        block((0, -0.172, 1.24), (0.2, 0.065, 0.22), m["gear"], "chest", 0.022), block((0, -0.208, 1.205), (0.14, 0.03, 0.12), m["vest"], "chest", 0.012),
        block((-0.09, 0.166, 1.335), (0.055, 0.032, 0.085), m["gear"], "chest", 0.008), sweep([(-0.108, 0.168, 1.37), (-0.112, 0.166, 1.44), (-0.116, 0.16, 1.52)], [(0.0045, 0.0045), (0.0035, 0.0035), (0.0025, 0.0025)], m["sole"], "chest", sides=8),
        block((0.07, 0.162, 1.335), (0.09, 0.012, 0.05), m["glove"], "chest", 0.004),
        block((-0.165, 0.045, 0.965), (0.045, 0.1, 0.11), m["vest"], "hips", 0.014), block((0.1, -0.13, 0.96), (0.11, 0.045, 0.1), m["vest"], "hips", 0.014), block((-0.06, -0.13, 0.965), (0.09, 0.04, 0.085), m["gear"], "hips", 0.012),
        # Holster on the right thigh
        block((0.192, 0.01, 0.79), (0.035, 0.075, 0.17), m["gear"], "upper_leg_r", 0.012, (6, -3, 0)), block((0.2, 0.012, 0.885), (0.026, 0.04, 0.07), m["sole"], "upper_leg_r", 0.01, (14, 0, 0)),
        sweep([(0.1, 0.004, 0.735), (0.1, 0.004, 0.76)], [(0.1, 0.0895), (0.101, 0.0905)], m["gear"], "upper_leg_r", smooth=0, sides=24),
    ]
    for i in range(3):
        x = (i - 1) * 0.083
        parts += [block((x, 0.172, 1.155), (0.074, 0.04, 0.115), m["gear"], ["spine", "chest"], 0.01), block((x, 0.176, 1.205), (0.078, 0.044, 0.042), m["vest"], ["spine", "chest"], 0.009), block((x, 0.2, 1.19), (0.018, 0.006, 0.03), m["sole"], ["spine", "chest"], 0.002)]
    for i in range(4):
        parts.append(block((0, 0.16, 1.262 + i * 0.03), (0.24 - 0.02 * max(i - 1, 0), 0.006, 0.014), m["gear"], "chest", 0.002))
    for sign, tail in ((1, "_r"), (-1, "_l")):
        parts += side_parts(m, sign, tail)
    return parts


def build_robot(m):
    """Second figure with the same skeleton, used by the example mod for characters."""
    parts = [
        sweep([(0, 0, 0.87), (0, 0, 0.92), (0, 0, 0.99), (0, 0, 1.03)], [(0.07, 0.1), (0.105, 0.15), (0.105, 0.15), (0.08, 0.11)], m["team"], "hips", power=3.4, sides=24),
        sweep([(0, 0, 1.01), (0, 0, 1.14)], [(0.07, 0.085), (0.07, 0.085)], m["dark"], ["hips", "spine"], sides=20, smooth=0),
        sweep([(0, 0, 1.12), (0, 0.006, 1.16), (0, 0.01, 1.28), (0, 0.004, 1.4), (0, 0, 1.45)], [(0.08, 0.1), (0.115, 0.145), (0.135, 0.185), (0.12, 0.18), (0.075, 0.1)], m["team"], "chest", power=3.6, sides=28),
        sweep([(0, 0.135, 1.24), (0, 0.15, 1.24)], [(0.05, 0.05), (0.044, 0.044)], m["lens"], "chest", up=(0, 0, 1), sides=24, smooth=0),
        block((0, -0.15, 1.28), (0.2, 0.07, 0.2), m["dark"], "chest", 0.02),
        sweep([(0, 0, 1.44), (0, 0.004, 1.54)], [(0.036, 0.036), (0.036, 0.036)], m["dark"], ["neck", "head"], smooth=0),
        sweep([(0, 0.008, 1.52), (0, 0.012, 1.55), (0, 0.012, 1.66), (0, 0.008, 1.75), (0, 0.004, 1.79)], [(0.07, 0.07), (0.105, 0.1), (0.118, 0.108), (0.095, 0.09), (0.04, 0.04)], m["team"], "head", power=3.2, sides=24),
        block((0, 0.115, 1.655), (0.16, 0.036, 0.062), m["dark"], "head", 0.014),
    ]
    for sign in (-1, 1):
        parts.append(sweep([(0.04 * sign, 0.128, 1.655), (0.04 * sign, 0.14, 1.655)], [(0.02, 0.02), (0.017, 0.017)], m["lens"], "head", up=(0, 0, 1), sides=16, smooth=0))
        parts.append(sweep([(0.1 * sign, 0.01, 1.65), (0.128 * sign, 0.01, 1.65)], [(0.036, 0.036), (0.03, 0.03)], m["dark"], "head", up=(0, 0, 1), smooth=0))
    for sign, tail in ((1, "_r"), (-1, "_l")):
        def along(t):
            return mirrored(SHOULDER + DOWN_ARM * t, sign)

        def leg(x, y, z):
            return mirrored((x, y, z), sign)

        hand = [part for part in side_parts({**m, "glove": m["dark"], "gear": m["dark"], "trousers": m["dark"], "boots": m["team"], "sole": m["dark"]}, sign, tail) if "hand" + tail in part.vertex_groups]
        for part in [item for item in bpy.data.objects if item not in parts and item not in hand and item.name.startswith(("part", "box"))]:
            bpy.data.objects.remove(part)
        parts += hand + [
            sweep([along(-0.05), along(0.0), along(0.05)], [(0.05, 0.05), (0.078, 0.078), (0.055, 0.055)], m["team"], "upper_arm" + tail),
            sweep([along(0.03), along(0.26)], [(0.034, 0.034), (0.034, 0.034)], m["dark"], "upper_arm" + tail, smooth=0),
            sweep([along(0.24), along(0.285), along(0.33)], [(0.034, 0.034), (0.05, 0.05), (0.034, 0.034)], m["dark"], "lower_arm" + tail),
            sweep([along(0.32), along(0.35), along(0.46), along(0.51)], [(0.036, 0.036), (0.056, 0.054), (0.05, 0.048), (0.034, 0.034)], m["team"], "lower_arm" + tail, power=3),
            sweep([leg(0.095, 0, 0.98), leg(0.095, 0, 0.93), leg(0.095, 0, 0.87)], [(0.04, 0.04), (0.068, 0.068), (0.045, 0.045)], m["dark"], "upper_leg" + tail),
            sweep([leg(0.096, 0, 0.86), leg(0.097, 0.004, 0.8), leg(0.099, 0.008, 0.62), leg(0.1, 0.01, 0.56)], [(0.045, 0.045), (0.078, 0.07), (0.062, 0.058), (0.038, 0.038)], m["team"], "upper_leg" + tail, power=3),
            sweep([leg(0.1, 0.012, 0.56), leg(0.1, 0.012, 0.5), leg(0.1, 0.012, 0.44)], [(0.036, 0.036), (0.056, 0.056), (0.036, 0.036)], m["dark"], "lower_leg" + tail),
            sweep([leg(0.1, 0.006, 0.44), leg(0.1, 0.004, 0.38), leg(0.1, -0.006, 0.2), leg(0.1, -0.012, 0.13)], [(0.038, 0.038), (0.064, 0.058), (0.048, 0.046), (0.034, 0.034)], m["team"], "lower_leg" + tail, power=3),
            sweep([leg(0.1, -0.012, 0.15), leg(0.1, -0.012, 0.08)], [(0.036, 0.036), (0.036, 0.036)], m["dark"], ["lower_leg" + tail, "foot" + tail], smooth=0),
            sweep([leg(0.1, -0.09, 0.035), leg(0.1, -0.03, 0.05), leg(0.102, 0.08, 0.04), leg(0.104, 0.18, 0.026)], [(0.03, 0.04), (0.048, 0.05), (0.036, 0.054), (0.022, 0.042)], m["team"], "foot" + tail, up=(0, 0, 1), power=4),
        ]
    return parts


# ---------- Skeleton and movement ----------

def create_skeleton():
    data = bpy.data.armatures.new("skeleton")
    rig = bpy.data.objects.new("character", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, start, end) in BONES.items():
        bone = data.edit_bones.new(name)
        bone.head, bone.tail = start, end
        if parent:
            bone.parent = data.edit_bones[parent]
        if name.startswith("hand"):
            # z: thumb direction
            bone.align_roll(Vector((0, 1, 0)))
        elif not name.startswith(("root", "weapon", "foot")):
            bone.align_roll(Vector((0, 1, 0)))
        else:
            bone.align_roll(Vector((0, 0, 1)))
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def empty(name):
    item = bpy.data.objects.new(name, None)
    item.rotation_mode = "QUATERNION"
    bpy.context.scene.collection.objects.link(item)
    return item


def frame_from(y_axis, z_axis):
    y = Vector(y_axis).normalized()
    x = y.cross(Vector(z_axis)).normalized()
    return Matrix((x, y, x.cross(y))).transposed().to_quaternion()


class Puppet:
    """Poses the skeleton with target points for hands and feet and remembers all bone positions."""

    def __init__(self, rig):
        self.rig = rig
        self.targets = {}
        for tail in ("_r", "_l"):
            sign = 1 if tail == "_r" else -1
            for limb, pole in (("lower_arm", (0.55 * sign, -0.35, 0.75)), ("lower_leg", (0.13 * sign, 1.5, 0.6))):
                target, knee = empty(limb + tail), empty(limb + tail + "_pole")
                knee.location = pole
                self.targets[limb + tail], self.targets[limb + tail + "_pole"] = target, knee
                ik = rig.pose.bones[limb + tail].constraints.new("IK")
                ik.target, ik.pole_target, ik.chain_count = target, knee, 2
                ik.iterations = 500
                ik.pole_angle = math.radians(90)
            for end in ("hand", "foot"):
                target = empty(end + tail)
                self.targets[end + tail] = target
                turn = rig.pose.bones[end + tail].constraints.new("COPY_ROTATION")
                turn.target = target

    def pose(self, hips=(0, 0, 0), hips_turn=(0, 0, 0), spine=(0, 0, 0), chest=(0, 0, 0), head=(0, 0, 0), grip=(0.09, 0.29, 1.375), support=(0, 0.25, -0.012), feet=None, short=False, pair=False, weapon_turn=(0, 0, 0)):
        """Angles in degrees around x (forwards negative), y, z. grip is a point in the upright rest pose."""
        bones = self.rig.pose.bones
        for bone in bones:
            bone.matrix_basis = Matrix()
            bone.rotation_mode = "QUATERNION"

        def turn(name, degrees):
            bone = bones[name]
            rest = bone.bone.matrix_local.to_quaternion()
            world = Euler([math.radians(v) for v in degrees], "XYZ").to_quaternion()
            bone.rotation_quaternion = rest.inverted() @ world @ rest

        hip_bone = bones["hips"]
        hip_bone.location = hip_bone.bone.matrix_local.to_quaternion().inverted() @ Vector(hips)
        for name, degrees in (("hips", hips_turn), ("spine", spine), ("chest", chest), ("head", head)):
            turn(name, degrees)
        for tail in ("_r", "_l"):
            # The solver does not find a bent arm if it starts from a straight one.
            bones["lower_arm" + tail].rotation_quaternion = Quaternion((1, 0, 0), math.radians(-70))
        weapon = bones["weapon"]
        shift = Vector(grip) - Vector(BONES["weapon"][1])
        # The turned chest must not turn the weapon with it.
        back = Euler([math.radians(-v) for v in chest], "XYZ").to_quaternion()
        pivot = Vector(BONES["chest"][1])
        rest = weapon.bone.matrix_local.to_quaternion()
        weapon.location = rest.inverted() @ (back @ (Vector(BONES["weapon"][1]) + shift - pivot) - (Vector(BONES["weapon"][1]) - pivot))
        weapon.rotation_quaternion = rest.inverted() @ back @ Euler([math.radians(v) for v in weapon_turn]).to_quaternion() @ rest
        bpy.context.view_layer.update()
        hold = self.rig.matrix_world @ weapon.matrix
        turned = hold.to_quaternion() @ rest.inverted()
        origin = hold.translation

        def place(name, position, rotation):
            self.targets[name].location = position
            if rotation is not None:
                self.targets[name].rotation_quaternion = rotation

        def grasp(tail, point, y_axis, palm, sign):
            y_axis, palm = (turned @ Vector(y_axis)).normalized(), (turned @ Vector(palm)).normalized()
            thumb = y_axis.cross(palm) * sign
            wrist = origin + turned @ Vector(point) - y_axis * 0.066 - palm * 0.03
            place("lower_arm" + tail, wrist, None)
            place("hand" + tail, wrist, frame_from(y_axis, thumb))

        grasp("_r", (0, -0.004, -0.02), (0, 0.97, 0.22), (-1, 0, 0), 1)
        if pair:
            grasp("_l", (support[0], -0.004, -0.02), (0, 0.97, 0.22), (1, 0, 0), -1)
        elif short:
            grasp("_l", (-0.006, 0.008, -0.035), (0.5, 0.85, 0.12), (0.86, -0.5, 0), -1)
        else:
            grasp("_l", support, (0.62, 0.72, 0.1), (-0.05, 0, 1), -1)
        for tail, sign in (("_r", 1), ("_l", -1)):
            position, pitch = (feet or {}).get(tail, ((0.12 * sign, 0.05 * -sign, 0), 0))
            rest_foot = self.rig.data.bones["foot" + tail].matrix_local.to_quaternion()
            lift = Quaternion((1, 0, 0), math.radians(pitch))
            # Turn around the ball of the foot when the heel goes up, around the heel otherwise.
            ball = Vector((0, 0.1 if pitch < 0 else -0.06, -0.09))
            offset = ball - lift @ ball
            place("lower_leg" + tail, Vector(position) + Vector((0, -0.012, 0.09)) + offset, None)
            place("foot" + tail, (0, 0, 0), lift @ rest_foot)
        bpy.context.view_layer.update()
        evaluated = self.rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
        return {bone.name: bone.matrix.copy() for bone in evaluated.pose.bones}


def cycle(phase, length, stance, lift, sign, width=0.1, base=0.0):
    """Position and pitch of one foot during a step cycle. phase 0..1, contact in the first part."""
    reach = length * stance
    if phase < stance:
        t = phase / stance
        y = reach / 2 - reach * t
        pitch = 14 * max(0, 1 - t * 5) - 32 * max(0, (t - 0.62) / 0.38)
        return (width * sign, base + y, 0), pitch
    t = (phase - stance) / (1 - stance)
    smooth = t * t * (3 - 2 * t)
    y = -reach / 2 + reach * smooth
    height = lift * math.sin(math.pi * t) ** 1.0 * (1.15 - 0.5 * t)
    return (width * sign, base + y, height), -45 * (1 - t) ** 1.5 + 14 * t


def movement(length, stance, lift, drop, lean, bob, sway=0.012, turn=6.0, base=0.0):
    def frame(t):
        feet = {"_r": cycle(t % 1, length, stance, lift, 1, base=base), "_l": cycle((t + 0.5) % 1, length, stance, lift, -1, base=base)}
        wave = math.cos(4 * math.pi * (t - stance / 2))
        side = math.cos(2 * math.pi * (t - stance / 2))
        return dict(hips=(sway * side, 0, -drop - bob * wave), hips_turn=(-lean * 0.4, 0, turn * math.sin(2 * math.pi * t)),
                    spine=(-lean * 0.6, 0, -turn * math.sin(2 * math.pi * t)), head=(lean * 0.8, 0, 0), feet=feet)
    return frame


def still(drop=0.03, lean=0.0, breath=0.004, feet=None):
    def frame(t):
        wave = math.sin(2 * math.pi * t)
        return dict(hips=(0, 0, -drop - breath * 0.5 * wave), hips_turn=(-lean * 0.4, 0, 0), spine=(-lean * 0.6 + wave * 0.4, 0, 0), head=(lean * 0.8, 0, 0), feet=feet)
    return frame


def falling(t):
    """Hit, knees give way, the body falls on its back."""
    s = min(1, t * 1.25)
    fall = s * s * (3 - 2 * s)
    knees = math.sin(math.pi * min(1, s * 1.1)) if s < 0.9 else 0.0
    return dict(hips=(0.05 * fall, -0.35 * fall, -0.84 * fall), hips_turn=(82 * fall, 10 * fall, 0), spine=(-14 * fall + 14 * knees * 0.4, 0, 0), chest=(4 * fall, 0, -15), head=(16 * fall, 0, 0),
                grip=(0.17 + 0.06 * fall, 0.29 - 0.08 * fall, 1.36 - 0.2 * fall), weapon_turn=(-35 * fall, 25 * fall, 30 * fall), support=(-0.05 * fall, 0.25 - 0.05 * fall, -0.012 - 0.05 * fall),
                feet={"_r": ((0.14 + 0.06 * fall, 0.05 + 0.32 * fall, 0.0), 25 * fall), "_l": ((-0.14 - 0.12 * fall, -0.02 + 0.42 * fall, 0.0), 55 * fall)})


LONG = dict(chest=(0, 0, -24), head_turn=(0, -6, 18))
SHORT = dict(chest=(0, 0, 0), grip=(0.015, 0.47, 1.43), short=True)
# For weapons whose second grip is close to the first.
COMPACT = dict(chest=(0, 0, -16), grip=(0.07, 0.36, 1.385), support=(0, 0.12, -0.03))
# One weapon in each hand, as far apart as in the model of the weapon.
PAIR = dict(chest=(0, 0, 0), grip=(0.17, 0.46, 1.42), support=(-0.34, 0, 0), pair=True)

# name: (seconds, frame function, loop)
CROUCH_FEET = {"_r": ((0.13, -0.24, 0), -42), "_l": ((-0.13, 0.17, 0), 0)}
CLIPS = {
    "idle": (3.0, still(), True),
    "walk": (0.95, movement(1.35, 0.6, 0.09, 0.045, 3, 0.012), True),
    "run": (0.62, movement(2.3, 0.38, 0.2, 0.075, 11, 0.022), True),
    "crouch": (3.0, still(0.43, 24, feet=CROUCH_FEET), True),
    "crouch_walk": (0.9, movement(1.15, 0.6, 0.09, 0.41, 22, 0.01, base=-0.02), True),
    "jump": (1.0, still(0.02, 6, 0.0, {"_r": ((0.12, -0.12, 0.2), -35), "_l": ((-0.12, 0.12, 0.3), -15)}), True),
    "death": (0.9, falling, False),
    "hold_long": (3.0, still(), True),
    "hold_short": (3.0, still(), True),
    "hold_dual": (3.0, still(), True),
    "hold_compact": (3.0, still(), True),
}


def animate(rig, puppet):
    scene = bpy.context.scene
    scene.render.fps = 30
    recorded = {}
    for name, (seconds, frame, loop) in CLIPS.items():
        count = max(2, round(seconds * 30)) if name not in ("idle", "crouch", "hold_long", "hold_short", "hold_dual", "hold_compact", "jump") else 12
        poses = []
        for i in range(count + 1):
            values = frame(i / count)
            if name != "death":
                style = {"hold_short": SHORT, "hold_dual": PAIR, "hold_compact": COMPACT}.get(name, LONG)
                values["chest"] = style["chest"]
                if style is not LONG:
                    values.update(style)
                elif not name.startswith("crouch"):
                    extra = style["head_turn"]
                    values["head"] = tuple(a + b for a, b in zip(values["head"], extra))
                else:
                    values["head"] = (values["head"][0], -6, 18)
            poses.append(puppet.pose(**values))
        recorded[name] = (seconds, poses)

    for bone in rig.pose.bones:
        for constraint in list(bone.constraints):
            bone.constraints.remove(constraint)
    for target in puppet.targets.values():
        bpy.data.objects.remove(target)
    rig.animation_data_create()
    for name, (seconds, poses) in recorded.items():
        action = bpy.data.actions.new(name)
        rig.animation_data.action = action
        last = {}
        for i, pose in enumerate(poses):
            for bone in rig.pose.bones:
                parent = bone.parent
                options = dict(parent_matrix=pose[parent.name], parent_matrix_local=parent.bone.matrix_local) if parent else {}
                basis = bone.bone.convert_local_to_pose(pose[bone.name], bone.bone.matrix_local, invert=True, **options)
                location, rotation, _ = basis.decompose()
                if bone.name in last and last[bone.name].dot(rotation) < 0:
                    rotation.negate()
                last[bone.name] = rotation
                bone.location, bone.rotation_quaternion = location, rotation
                at = 1 + i * seconds * 30 / (len(poses) - 1)
                bone.keyframe_insert("rotation_quaternion", frame=at)
                if bone.name in ("hips", "weapon"):
                    bone.keyframe_insert("location", frame=at)
        track = rig.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 1, action)
        strip.name = name
        track.mute = True
        rig.animation_data.action = None
    return recorded


def surfaces():
    cloth = dict(bump=0.0016, bump_scale=420)
    return {
        "team": surface("team", (0.62, 0.62, 0.6), 0.9, 0, 0.25, (0.8, 0.8, 0.8), **cloth),
        "trousers": surface("trousers", (0.088, 0.084, 0.066), 0.92, 0, 0.3, (0.16, 0.15, 0.12), **cloth),
        "vest": surface("vest", (0.052, 0.056, 0.05), 0.88, 0, 0.4, (0.12, 0.125, 0.11), **cloth),
        "gear": surface("gear", (0.03, 0.031, 0.032), 0.72, 0, 0.5, (0.11, 0.11, 0.11), bump=0.0008, bump_scale=500),
        "glove": surface("glove", (0.034, 0.034, 0.036), 0.85, 0, 0.3, (0.09, 0.09, 0.09), **cloth),
        "boots": surface("boots", (0.05, 0.036, 0.025), 0.6, 0, 0.6, (0.14, 0.1, 0.07), bump=0.0006, bump_scale=300),
        "sole": surface("sole", (0.018, 0.018, 0.018), 0.75, 0),
        "skin": surface("skin", (0.48, 0.27, 0.18), 0.55, 0),
        "lens": surface("lens", (0.05, 0.034, 0.012), 0.08, 0.6),
    }


def robot_surfaces():
    return {
        "team": surface("team", (0.62, 0.62, 0.6), 0.38, 0.1, 0.8, (0.45, 0.45, 0.45), bump=0.0002, bump_scale=300),
        "dark": surface("dark", (0.045, 0.047, 0.05), 0.45, 0.7, 0.7, (0.4, 0.4, 0.4), bump=0.0002, bump_scale=500),
        "lens": surface("lens", (0.9, 0.42, 0.05), 0.15, 0.0),
    }


def main():
    arguments = sys.argv[1:]
    target = os.path.abspath(arguments[0])
    pictures = os.path.abspath(arguments[2]) if "--preview" in arguments else None
    quick = "--quick" in arguments
    reset()
    robot = "--robot" in arguments
    parts = build_robot(robot_surfaces()) if robot else build(surfaces())
    body = join(parts)
    body.name = "body"
    print("body", triangles(body), "triangles")
    if quick:
        for slot in body.material_slots:
            nodes, links = slot.material.node_tree.nodes, slot.material.node_tree.links
            final, _, _, diffuse, output, _ = (nodes[key] for key in slot.material.node_tree["parts"])
            links.new(final.outputs[2], diffuse.inputs[0])
            links.new(diffuse.outputs[0], output.inputs[0])
    else:
        bake(body, "character", 1024 if robot else 2048)
    rig = create_skeleton()
    body.parent = rig
    modifier = body.modifiers.new("skeleton", "ARMATURE")
    modifier.object = rig
    recorded = animate(rig, Puppet(rig))
    if not quick:
        export(target, export_animation_mode="NLA_TRACKS", export_force_sampling=True, export_optimize_animation_size=True, export_def_bones=False)
        arms = export_arms(target.replace(".glb", "_arms.glb"), rig, body, recorded)
        for item in arms:
            item.hide_render = True
    if "--body" in arguments:
        export_fallen(os.path.abspath(arguments[arguments.index("--body") + 1]), rig, body, recorded)
    if pictures:
        shots = [("idle", 0), ("run", 2), ("run", 9), ("crouch", 0), ("crouch_walk", 5), ("hold_dual", 0), ("jump", 0), ("death", 27)]
        for index, (clip, frame) in enumerate(shots):
            copy = body.copy()
            copy.data = body.data.copy()
            for vertex, source in zip(copy.data.vertices, posed(rig, body, recorded[clip][1][frame])):
                vertex.co = source
            copy.modifiers.clear()
            copy.parent = None
            copy.location = ((index % 4) * 1.1, 0, -(index // 4) * 2.1)
            bpy.context.scene.collection.objects.link(copy)
        body.hide_render = True
        preview(os.path.join(pictures, "character.png"), (1.65, 0, -0.12), 9.5, (0.75, 1.0, 0.12), (1400, 1100))


def export_fallen(target, rig, body, recorded):
    """Somebody lying on the ground, as an object without a skeleton."""
    pose = recorded["death"][1][-1]
    copy = body.copy()
    copy.data = body.data.copy()
    copy.modifiers.clear()
    copy.parent = None
    copy.name = "body"
    points = [source.copy() for source in posed(rig, body, pose)]
    middle = sum(points, Vector()) / len(points)
    low = min(point.z for point in points)
    for vertex, point in zip(copy.data.vertices, points):
        vertex.co = point - Vector((middle.x, middle.y, low))
    copy.vertex_groups.clear()
    copy.data.shade_smooth()
    bpy.context.scene.collection.objects.link(copy)
    for image in {node.image for slot in body.material_slots for node in slot.material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image}:
        image.scale(512, 512)
    bpy.ops.object.select_all(action="DESELECT")
    copy.select_set(True)
    export(target, use_selection=True, export_animations=False)
    bpy.data.objects.remove(copy)


def export_arms(target, rig, body, recorded):
    """Hands and forearms as the player sees them. The right one is relative to the grip, the left ones to the support point."""
    names = [group.name for group in body.vertex_groups]
    created = []
    for name, clip, tail, support in (("right", "hold_long", "_r", (0, 0, 0)), ("left_long", "hold_long", "_l", (0, 0.25, -0.012)), ("left_short", "hold_short", "_l", (-0.004, 0, -0.045)), ("left_dual", "hold_dual", "_l", (-0.34, 0, 0))):
        pose = recorded[clip][1][0]
        rest = rig.data.bones["weapon"].matrix_local
        back = (pose["weapon"] @ rest.inverted().to_3x3().to_4x4()).inverted()
        copy = body.copy()
        copy.data = body.data.copy()
        copy.modifiers.clear()
        copy.parent = None
        copy.name = name
        keep = set()
        # The forearm leaves the picture at the bottom. Its natural pose would show the elbow in front of the camera.
        sign = 1 if tail == "_r" else -1
        wrist_rest = mirrored(WRIST, sign)
        wrist = back @ (pose["hand" + tail].translation) - Vector(support)
        way = Vector((0.32, -0.72, -0.62) if sign > 0 else (-0.5, -0.5, -0.7)).normalized()
        axis = -mirrored(DOWN_ARM, sign)
        turn = axis.rotation_difference(way)
        rest_points = [vertex.co.copy() for vertex in body.data.vertices]
        for vertex, source in zip(copy.data.vertices, list(posed(rig, body, pose))):
            strongest = max(vertex.groups, key=lambda group: group.weight)
            bone = names[strongest.group]
            if bone in ("hand" + tail, "lower_arm" + tail):
                keep.add(vertex.index)
            vertex.co = back @ source - Vector(support)
            if bone == "lower_arm" + tail:
                local = rest_points[vertex.index] - wrist_rest
                length = local.dot(axis)
                vertex.co = wrist + turn @ (local + axis * max(length, 0) * 0.9)
        bm = bmesh.new()
        bm.from_mesh(copy.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[vertex for vertex in bm.verts if vertex.index not in keep], context="VERTS")
        bm.to_mesh(copy.data)
        bm.free()
        copy.vertex_groups.clear()
        copy.data.shade_smooth()
        bpy.context.scene.collection.objects.link(copy)
        created.append(copy)
    for image in {node.image for slot in body.material_slots for node in slot.material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image}:
        image.scale(1024, 1024)
    bpy.ops.object.select_all(action="DESELECT")
    for item in created:
        item.select_set(True)
    export(target, use_selection=True, export_animations=False)
    return created


def posed(rig, body, pose):
    offsets = {bone.name: pose[bone.name] @ bone.matrix_local.inverted() for bone in rig.data.bones}
    names = [group.name for group in body.vertex_groups]
    for vertex in body.data.vertices:
        total = sum(group.weight for group in vertex.groups)
        yield sum(((offsets[names[group.group]] @ vertex.co) * (group.weight / total) for group in vertex.groups), Vector())


if __name__ == "__main__":
    main()
