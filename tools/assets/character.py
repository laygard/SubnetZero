"""Builds the player character of the base game with skeleton and animations.

Usage: python character.py <output file> --figure raider|operator|robot [--body file] [--work folder] [--arms-only]
With --body a second file shows the figure lying on the ground. In the work folder finished steps are kept (shape, pictures),
a second run continues from there.
The shapes of the two sides are in figures.py, those of the robot for the example mod are here, the movement is in motion.py.
In Blender the figure looks towards +Y and its right side is +X. Height 1.8 m including the helmet.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from mathutils import Euler, noise as space_noise  # noqa: E402
import numpy as np  # noqa: E402
import motion  # noqa: E402
from figures import BUILDERS, Maker  # noqa: E402
from human import Human  # noqa: E402

# Bones of the robot. Those of the people come from human.py.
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


# Sizes of the pictures: body, own arms in the model, own arms in front of the eyes
SIZE, ARMS, CLOSE = 2048, 1024, 2048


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


def finger(points, radius, material, bone):
    return sweep(points, [(radius, radius)] * (len(points) - 1) + [(radius * 0.8, radius * 0.8)], material, bone, up=(0.3, 0.9, 0.2), sides=8, smooth=0)


def robot_hand(m, sign, tail):
    """Closed as if it held a grip. x along the hand, palm towards the body, thumb to the front."""
    y_axis, palm, thumb = mirrored(DOWN_ARM, sign), mirrored((-math.cos(ARM), 0, -math.sin(ARM)), sign), Vector((0, 1, 0))

    def hand(a, b, c):
        return mirrored(WRIST, sign) + y_axis * a + palm * b + thumb * c

    dark, bone = m["dark"], "hand" + tail
    parts = [sweep([hand(0.0, 0, 0), hand(0.03, 0, 0.0), hand(0.065, 0.002, 0), hand(0.09, 0.008, 0)], [(0.031, 0.022), (0.039, 0.021), (0.043, 0.019), (0.04, 0.015)], dark, bone, up=(0, 1, 0), power=2.8)]
    for i in range(4):
        c = 0.031 - i * 0.0205
        reach = (0.026, 0.03, 0.027, 0.021)[i]
        parts.append(finger([hand(0.078, 0.004, c), hand(0.088 + reach * 0.35, 0.012, c), hand(0.09 + reach * 0.45, 0.034, c), hand(0.078 + reach * 0.1, 0.052, c * 0.96), hand(0.052, 0.054, c * 0.93)], 0.0108, dark, bone))
    parts.append(finger([hand(0.018, 0.01, 0.03), hand(0.04, 0.026, 0.048), hand(0.066, 0.04, 0.05), hand(0.088, 0.046, 0.044)], 0.0125, dark, bone))
    parts.append(block(hand(0.06, -0.018, 0), (0.012, 0.066, 0.045), dark, bone, 0.005, (0, -45 * sign, 0)))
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

        parts += robot_hand(m, sign, tail) + [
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


class RobotBones:
    """The robot has only the bones every figure needs, and no fingers."""

    bones = {name: (parent, np.array(start, float), np.array(end, float)) for name, (parent, start, end) in BONES.items()}
    joints = {}
    for key, sign in (("r", 1), ("l", -1)):
        joints[key + "-hand"] = np.array(mirrored(WRIST, sign))
        joints[key + "-finger-3-1"] = np.array(mirrored(FINGERS, sign))
        joints[key + "-finger-2-1"], joints[key + "-finger-5-1"] = joints[key + "-finger-3-1"] + (0, 0.03, 0), joints[key + "-finger-3-1"] - (0, 0.03, 0)


# ---------- Skeleton and movement ----------

def create_skeleton(bones):
    data = bpy.data.armatures.new("skeleton")
    rig = bpy.data.objects.new("character", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, start, end) in bones.items():
        bone = data.edit_bones.new(name)
        bone.head, bone.tail = Vector(start), Vector(end)
        if parent:
            bone.parent = data.edit_bones[parent]
        bone.align_roll(Vector((0, 0, 1)) if name.startswith(("root", "weapon", "foot", "toe", "hand_")) else Vector((0, 1, 0)))
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def record(rig, body, name, hold_as=None):
    """All bone positions of a clip. Clips in which almost nothing moves need only a few."""
    seconds, _, loop, *_ = motion.CLIPS[name]
    count = 8 if name.startswith("hold_") else 20 if seconds >= 3 else max(2, round(seconds * motion.RATE))
    rest = {bone.name: bone.matrix_local.to_3x3() for bone in rig.data.bones}
    poses = []
    for i in range(count + 1):
        solved = motion.pose(body, name, i / count, hold_as)
        poses.append({bone: Matrix.Translation(Vector(solved[bone][1])) @ (Matrix(solved[bone][0].tolist()) @ rest[bone]).to_4x4() for bone in rest})
    return seconds, poses


def animate(rig, recorded):
    bpy.context.scene.render.fps = motion.RATE
    rig.animation_data_create()
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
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
                bone.location, bone.rotation_quaternion = location if bone.name in ("hips", "weapon") else (0, 0, 0), rotation
                at = 1 + i * seconds * motion.RATE / (len(poses) - 1)
                bone.keyframe_insert("rotation_quaternion", frame=at)
                if bone.name in ("hips", "weapon"):
                    bone.keyframe_insert("location", frame=at)
        track = rig.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 1, action)
        strip.name = name
        track.mute = True
        rig.animation_data.action = None


def posed(rig, item, pose):
    """Places of all points of a part in a pose."""
    count = len(item.data.vertices)
    points = np.empty(count * 3)
    item.data.vertices.foreach_get("co", points)
    points = np.c_[points.reshape(-1, 3), np.ones(count)]
    names = [group.name for group in item.vertex_groups]
    moves = np.array([np.array(pose[name] @ rig.data.bones[name].matrix_local.inverted()) for name in names])
    weights = np.zeros((count, len(names)))
    for vertex in item.data.vertices:
        # Files hold four bones for each point.
        for group in sorted(vertex.groups, key=lambda entry: -entry.weight)[:4]:
            weights[vertex.index, group.group] = group.weight
    weights /= np.maximum(weights.sum(axis=1, keepdims=True), 1e-9)
    return np.einsum("vb,bij,vj->vi", weights, moves, points)[:, :3]


# ---------- Pictures ----------

def simplify(item):
    """Shows the colors without the bake."""
    for slot in item.material_slots:
        nodes, links = slot.material.node_tree.nodes, slot.material.node_tree.links
        if "parts" in slot.material.node_tree:
            final, _, _, diffuse, output, _ = (nodes[key] for key in slot.material.node_tree["parts"])
            links.new(final.outputs[2], diffuse.inputs[0])
            links.new(diffuse.outputs[0], output.inputs[0])


def merge(parts, fine):
    """One mesh of all light parts. The value "part" of the faces says which fine part their pictures come from, 0 for none."""
    order = []
    for item in parts:
        mesh = item.data
        number = 0
        if item.name in fine:
            order.append(fine[item.name])
            number = len(order)
        field = mesh.attributes.new("part", "INT", "FACE")
        field.data.foreach_set("value", np.full(len(mesh.polygons), number, np.int32))
    body = join(parts)
    body.data.set_sharp_from_angle(angle=math.radians(58))
    if order:
        number = np.empty(len(body.data.polygons), np.int32)
        body.data.attributes["part"].data.foreach_get("value", number)
        near = {}
        for polygon in body.data.polygons:
            for key in polygon.edge_keys:
                near[key] = min(near.get(key, 99), number[polygon.index])
        # The folds of the garments are in the pictures, their light mesh is smooth.
        for edge in body.data.edges:
            if near.get(edge.key, 0) > 0:
                edge.use_edge_sharp = False
    return body, order


def lay_out(body, sharper=1):
    """Places for all faces in the picture. Garments keep the cut of the skin they were made from, everything else is unfolded. sharper: how much more room the face gets."""
    layers, mesh = body.data.uv_layers, body.data
    cut = "picture" in layers
    if not cut:
        layers.new(name="picture")
    layers.active = layers["picture"]
    number = np.empty(len(mesh.polygons), np.int32)
    mesh.attributes["part"].data.foreach_get("value", number)
    known = np.empty(len(mesh.loops) * 2)
    layers["picture"].data.foreach_get("uv", known)
    known = known.reshape(-1, 2)
    wants = np.array([number[p.index] == 0 or not np.ptp(known[list(p.loop_indices)], axis=0).any() for p in mesh.polygons])
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh.polygons.foreach_set("select", wants)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.002, margin_method="FRACTION")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    if sharper != 1:
        bpy.ops.object.mode_set(mode="OBJECT")
        slots = {i for i, slot in enumerate(body.material_slots) if slot.material.name.startswith("skin")}
        for face in body.data.polygons:
            for index in face.loop_indices if face.material_index in slots else ():
                layers["picture"].data[index].uv *= sharper
        bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.pack_islands(margin=0.0025, margin_method="FRACTION", rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    layers["picture"].active_render = True


def only(body, number):
    """Copy with the faces of one fine part."""
    copy = body.copy()
    copy.data = body.data.copy()
    bpy.context.scene.collection.objects.link(copy)
    bm = bmesh.new()
    bm.from_mesh(copy.data)
    field = bm.faces.layers.int["part"]
    bmesh.ops.delete(bm, geom=[face for face in bm.faces if face[field] != number], context="FACES")
    bm.to_mesh(copy.data)
    bm.free()
    return copy


def filled(picture):
    """Where no ray met the fine twin, the picture is still empty. Such places take the color of the nearest one, or they would be black holes."""
    from scipy.ndimage import distance_transform_edt
    wide, high = picture.size
    data = np.empty(wide * high * 4, np.float32)
    picture.pixels.foreach_get(data)
    data = data.reshape(high, wide, 4)
    rows, columns = distance_transform_edt(data[..., 3] < 0.5, return_distances=False, return_indices=True)
    data = data[rows, columns]
    data[..., 3] = 1
    name, space = picture.name, picture.colorspace_settings.name
    bpy.data.images.remove(picture)
    result = bpy.data.images.new(name, wide, high)
    result.colorspace_settings.name = space
    result.pixels.foreach_set(data.ravel())
    result.pack()
    return result


def bake_figure(body, fine, name, size, sharper=1):
    """Three pictures for all materials. Parts with a fine twin get its folds, all others show their own surface."""
    lay_out(body, sharper)
    scene = bpy.context.scene
    scene.render.bake.margin = 5
    scene.render.bake.use_clear = False
    simple = only(body, 0)
    copies = [only(body, i + 1) for i in range(len(fine))]
    for item in bpy.data.objects:
        item.hide_render = item not in (simple, *fine)
    targets = {}
    for copy in copies:
        # Must be there for the bake but must not throw shadows on its fine twin.
        copy.visible_shadow = copy.visible_diffuse = copy.visible_glossy = copy.visible_transmission = copy.visible_camera = False
        copy.data.materials.clear()
        material = bpy.data.materials.new("target")
        material.use_nodes = True
        image = material.node_tree.nodes.new("ShaderNodeTexImage")
        material.node_tree.nodes.active = image
        copy.data.materials.append(material)
        targets[copy.name] = image
    pictures = {}
    materials = {slot.material for item in (simple, *fine) for slot in item.material_slots}
    for kind in ("albedo", "orm", "normal"):
        picture = bpy.data.images.new(f"{name}_{kind}", size, size, alpha=True)
        picture.generated_color = (0.5, 0.5, 1, 0) if kind == "normal" else (0.1, 0.1, 0.1, 0)
        if kind != "albedo":
            picture.colorspace_settings.name = "Non-Color"
        for material in materials:
            nodes, links = material.node_tree.nodes, material.node_tree.links
            final, orm, emission, diffuse, output, image = (nodes[key] for key in material.node_tree["parts"])
            image.image = picture
            nodes.active = image
            if kind == "normal":
                links.new(diffuse.outputs[0], output.inputs[0])
            else:
                links.new(final.outputs[2] if kind == "albedo" else orm.outputs[0], emission.inputs[0])
                links.new(emission.outputs[0], output.inputs[0])
        bpy.ops.object.select_all(action="DESELECT")
        simple.select_set(True)
        bpy.context.view_layer.objects.active = simple
        bpy.ops.object.bake(type="NORMAL" if kind == "normal" else "EMIT", use_clear=False)
        for copy, twin in zip(copies, fine):
            targets[copy.name].image = picture
            copy.hide_render = False
            bpy.ops.object.select_all(action="DESELECT")
            twin.select_set(True)
            copy.select_set(True)
            bpy.context.view_layer.objects.active = copy
            bpy.ops.object.bake(type="NORMAL" if kind == "normal" else "EMIT", use_clear=False, use_selected_to_active=True, cage_extrusion=0.012, max_ray_distance=0.03)
            copy.hide_render = True
        pictures[kind] = filled(picture)
    for copy in (simple, *copies):
        bpy.data.objects.remove(copy)
    return pictures


def show_pictures(body, pictures):
    """Plain materials with the baked pictures. "jacket" and "jacket_cut" become one."""
    names = [slot.material.name.split(".")[0].split("_")[0] for slot in body.material_slots]
    index = np.empty(len(body.data.polygons), np.int32)
    body.data.polygons.foreach_get("material_index", index)
    kept = sorted({names[i] for i in np.unique(index)}, key=names.index)
    body.data.materials.clear()
    for name in kept:
        old = bpy.data.materials.get(name)
        if old:
            old.name = name + "_old"
        material = bpy.data.materials.new(name)
        dress_material(material, pictures)
        body.data.materials.append(material)
    body.data.polygons.foreach_set("material_index", np.array([kept.index(names[i]) for i in index], np.int32))
    layers = body.data.uv_layers
    for name in [layer.name for layer in layers if layer.name != "picture"]:
        layers.remove(layers[name])
    for name in ("crease", "seam", "seam2", "seam3", "hem", "along", "part", "panel", "relief"):
        if name in body.data.attributes:
            body.data.attributes.remove(body.data.attributes[name])


# ---------- Files ----------

def lower_arms(parts, fine):
    """What players see of themselves, with more detail than on the body of others."""
    result, twins = [], {}
    for item in list(parts):
        names = [group.name for group in item.vertex_groups]
        amount = np.zeros(len(item.data.vertices))
        for vertex in item.data.vertices:
            amount[vertex.index] = sum(entry.weight for entry in vertex.groups if names[entry.group].startswith(("hand", "lower_arm")))
        if amount.mean() < 0.9 and not (item.name in fine and amount.max() > 0.9):
            continue
        twin = fine.get(item.name)
        whole = amount.mean() >= 0.9
        copy = (twin or item).copy()
        copy.data = (twin or item).data.copy()
        copy.name = item.name + "_arms"
        bpy.context.scene.collection.objects.link(copy)
        bm = bmesh.new()
        bm.from_mesh(copy.data)
        weights = bm.verts.layers.deform.verify()
        names = [group.name for group in copy.vertex_groups]
        away = [v for v in bm.verts if sum(w for g, w in v[weights].items() if names[g].startswith(("hand", "lower_arm"))) < 0.55]
        bmesh.ops.delete(bm, geom=away, context="VERTS")
        bm.to_mesh(copy.data)
        bm.free()
        if twin:
            now = sum(len(face.vertices) - 2 for face in copy.data.polygons)
            wanted = {True: 3600, False: 2800}[whole] if "fingers" not in item.name else 1500
            for other in bpy.context.selected_objects:
                other.select_set(False)
            bpy.context.view_layer.objects.active = copy
            copy.select_set(True)
            modifier = copy.modifiers.new("light", "DECIMATE")
            modifier.ratio = min(1, wanted / now)
            bpy.ops.object.modifier_apply(modifier="light")
            twins[copy.name] = twin
        if "part" in copy.data.attributes:
            copy.data.attributes.remove(copy.data.attributes["part"])
        result.append(copy)
    return merge(result, twins)


# Where the forearm goes from the wrist, so that it leaves the picture at the bottom.
FOREARMS = {"_r": (0.30, -0.80, -0.52), "_l": (-0.5, -0.5, -0.7)}


def export_arms(target, rig, arms, body):
    """Hands and forearms as the player sees them. The right one is relative to the grip, the left ones to the support point."""
    created = []
    for name, clip, tail in (("right", "hold_long", "_r"), ("right_melee", "hold_melee", "_r"), ("left_long", "hold_long", "_l"), ("left_compact", "hold_compact", "_l"), ("left_short", "hold_short", "_l"), ("left_dual", "hold_dual", "_l")):
        solved = motion.pose(body, clip, 0.0)
        turned, grip = solved["weapon"]
        support = np.array(motion.HOLDS[clip]["mark"]) if tail == "_l" else np.zeros(3)
        forearm = np.array(FOREARMS[tail]) if name != "right_melee" else motion.HANDLE_FOREARM
        if tail == "_l" and clip in motion.VIEWS:
            left, forearm = motion.view_hand(body, clip)
            solved = {**solved, **left}
            turned, grip, support = np.eye(3), np.zeros(3), np.zeros(3)
        hand, wrist = solved["hand" + tail]
        limb = "lower_arm" + tail
        rest_way = body.way[limb]
        # The forearm bends away at the wrist without turning, so that the sleeve stays smooth.
        now = hand @ rest_way
        wanted = motion.between(now, -(turned @ motion.unit(forearm))) @ hand
        half = motion.mix(wanted, hand, 0.4)
        moves = {}
        for group in arms.vertex_groups:
            bone = group.name
            turn_ = solved[bone][0] if bone.startswith("hand") else half if "lower_arm_twist" in bone else wanted
            start, place = (body.start[bone], solved[bone][1]) if bone.startswith("hand") else (body.start["hand" + tail], wrist)
            moves[bone] = Matrix.Translation(Vector(place)) @ Matrix(turn_.tolist()).to_4x4() @ Matrix.Translation(-Vector(start)) @ rig.data.bones[bone].matrix_local
        copy = arms.copy()
        copy.data = arms.data.copy()
        copy.name = name
        points = (posed(rig, arms, moves) - grip) @ turned - support
        side = np.empty(len(copy.data.vertices) * 3)
        arms.data.vertices.foreach_get("co", side)
        other = side.reshape(-1, 3)[:, 0] * (1 if tail == "_r" else -1) < 0
        copy.data.vertices.foreach_set("co", points.ravel())
        bm = bmesh.new()
        bm.from_mesh(copy.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(other)[0]], context="VERTS")
        bm.to_mesh(copy.data)
        bm.free()
        copy.vertex_groups.clear()
        bpy.context.scene.collection.objects.link(copy)
        created.append(copy)
    bpy.ops.object.select_all(action="DESELECT")
    for item in created:
        item.select_set(True)
    export(target, use_selection=True, export_animations=False)
    return created


def export_jointed_arms(target, rig, arms):
    """Hands and forearms with all joints in the rest pose of the body. The game bends them for every weapon, see grips.py and OwnArms.cs."""
    data = bpy.data.armatures.new("arms_skeleton")
    skeleton = bpy.data.objects.new("arms_skeleton", data)
    bpy.context.scene.collection.objects.link(skeleton)
    wanted = [bone for bone in rig.data.bones if bone.name.startswith(("hand", "lower_arm"))]
    bpy.context.view_layer.objects.active = skeleton
    bpy.ops.object.mode_set(mode="EDIT")
    for bone in wanted:
        # Without parents: every bone gets its place from outside.
        copy = data.edit_bones.new(bone.name)
        copy.head, copy.tail = bone.head_local, bone.tail_local
        copy.align_roll(bone.matrix_local.to_3x3().col[2])
    bpy.ops.object.mode_set(mode="OBJECT")
    names = [group.name for group in arms.vertex_groups]
    created = [skeleton]
    for name, side in (("right", 1), ("left", -1)):
        copy = arms.copy()
        copy.data = arms.data.copy()
        copy.name = name
        copy.modifiers.clear()
        bpy.context.scene.collection.objects.link(copy)
        tail = "_r" if side > 0 else "_l"
        bm = bmesh.new()
        bm.from_mesh(copy.data)
        layer = bm.verts.layers.deform.verify()
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.x * side < 0], context="VERTS")
        limb = names.index("lower_arm" + tail)
        for vertex in bm.verts:
            # What belongs to the upper arm moves with the forearm, the game shows nothing else there.
            for group in [g for g in vertex[layer].keys() if not (names[g].startswith(("hand", "lower_arm")) and names[g].endswith(tail))]:
                vertex[layer][limb] = vertex[layer].get(limb, 0) + vertex[layer][group]
                del vertex[layer][group]
        bm.to_mesh(copy.data)
        bm.free()
        copy.parent = skeleton
        copy.modifiers.new("skeleton", "ARMATURE").object = skeleton
        created.append(copy)
    bpy.ops.object.select_all(action="DESELECT")
    for item in created:
        item.select_set(True)
    export(target, use_selection=True, export_animations=False, export_def_bones=False)
    return created


def export_fallen(target, rig, body, pose):
    """Somebody lying on the ground, as an object without a skeleton."""
    copy = body.copy()
    copy.data = body.data.copy()
    copy.modifiers.clear()
    copy.parent = None
    copy.name = "body"
    points = posed(rig, body, pose)
    points -= (*points.mean(axis=0)[:2], points[:, 2].min())
    copy.data.vertices.foreach_set("co", points.ravel())
    copy.vertex_groups.clear()
    bpy.context.scene.collection.objects.link(copy)
    for image in {node.image for slot in body.material_slots for node in slot.material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image}:
        image.scale(512, 512)
    bpy.ops.object.select_all(action="DESELECT")
    copy.select_set(True)
    export(target, use_selection=True, export_animations=False)
    bpy.data.objects.remove(copy)


def robot_surfaces():
    return {
        "team": surface("team", (0.62, 0.62, 0.6), 0.38, 0.1, 0.8, (0.45, 0.45, 0.45), bump=0.0002, bump_scale=300),
        "dark": surface("dark", (0.045, 0.047, 0.05), 0.45, 0.7, 0.7, (0.4, 0.4, 0.4), bump=0.0002, bump_scale=500),
        "lens": surface("lens", (0.9, 0.42, 0.05), 0.15, 0.0),
    }



def option(name):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else None


def shape(figure):
    """Builds a figure. Returns the names of (body, arms)."""
    reset()
    if figure == "robot":
        body, order = merge(build_robot(robot_surfaces()), {})
        arms, twins = lower_arms_of(body), []
    else:
        build, surfaces = BUILDERS[figure]
        maker = Maker(surfaces())
        build(maker)
        arms, twins = lower_arms(maker.parts, maker.fine)
        body, order = merge(maker.parts, maker.fine)
    print("body", triangles(body), "triangles, arms", triangles(arms))
    arms.name, body.name = "arms", "body"
    show_pictures(arms, bake_figure(arms, twins, "arms", CLOSE))
    pictures = bake_figure(body, order, "character", SIZE, 1.8)
    # The shade has no fine detail, and nobody sees the difference.
    pictures["orm"].scale(SIZE // 2, SIZE // 2)
    pictures["orm"].pack()
    for item in [item for item in bpy.data.objects if item not in (arms, body)]:
        bpy.data.objects.remove(item)
    # The names belong to the body, those of the arms are set when they are written.
    show_pictures(body, pictures)


def save_close_up(target, arms):
    """The large pictures of the own arms as files of their own, the model keeps small ones (see CloseUp.cs)."""
    from PIL import Image
    images = {node.image for slot in arms.material_slots for node in slot.material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image}
    for image in images:
        kind = image.name.split("_")[1].split(".")[0]
        size = image.size[0]
        data = np.empty(size * size * 4, np.float32)
        image.pixels.foreach_get(data)
        picture = Image.fromarray((np.clip(data.reshape(size, size, 4)[::-1, :, :3], 0, 1) * 255 + 0.5).astype(np.uint8))
        if kind == "orm":
            picture = picture.resize((size // 2, size // 2), Image.LANCZOS)
        picture.save(target.replace(".glb", f"_close_{kind}.jpg"), quality=90, subsampling=0 if kind == "normal" else 2)
        image.scale(ARMS, ARMS)
        image.pack()


def lower_arms_of(body):
    copy = body.copy()
    copy.data = body.data.copy()
    names = [group.name for group in body.vertex_groups]
    bm = bmesh.new()
    bm.from_mesh(copy.data)
    weights = bm.verts.layers.deform.verify()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not names[max(v[weights].items(), key=lambda entry: entry[1])[0]].startswith(("hand", "lower_arm"))], context="VERTS")
    bm.to_mesh(copy.data)
    bm.free()
    bpy.context.scene.collection.objects.link(copy)
    return copy


def tidy(item):
    """One material for each name, skins find them by it."""
    names = [slot.material.name.split(".")[0].split("_")[0] for slot in item.material_slots]
    index = np.empty(len(item.data.polygons), np.int32)
    item.data.polygons.foreach_get("material_index", index)
    first = {name: names.index(name) for name in names}
    kept = [slot.material for i, slot in enumerate(item.material_slots) if first[names[i]] == i]
    spare = [slot.material for slot in item.material_slots if slot.material not in kept]
    places = {name: i for i, name in enumerate(first)}
    item.data.materials.clear()
    for material in kept:
        item.data.materials.append(material)
    item.data.polygons.foreach_set("material_index", np.array([places[names[i]] for i in index], np.int32))
    # Otherwise they would keep the name.
    for material in spare:
        bpy.data.materials.remove(material)


def rename(item, ending):
    for slot in item.material_slots:
        slot.material.name = slot.material.name.split(".")[0].split("_")[0] + ending


def main():
    target, figure = os.path.abspath(sys.argv[1]), option("--figure")
    fallen, work = option("--body"), option("--work")
    kept = os.path.join(os.path.abspath(work), figure + ".blend") if work else None
    if kept and os.path.exists(kept):
        bpy.ops.wm.open_mainfile(filepath=kept)
    else:
        shape(figure)
        if kept:
            bpy.ops.wm.save_as_mainfile(filepath=kept)
    arms, item = bpy.data.objects["arms"], bpy.data.objects["body"]
    arms.hide_render = True
    tidy(arms)
    tidy(item)
    body = motion.Body(RobotBones if figure == "robot" else Human())
    rig = create_skeleton(body.bones)
    recorded = {} if "--arms-only" in sys.argv else {name: record(rig, body, name) for name in motion.CLIPS}
    rename(item, "_body")
    rename(arms, "")
    arms_target = target.replace(".glb", "_arms.glb")
    if figure != "robot":
        save_close_up(arms_target, arms)
    # The robot has no fingers, its arms are still in the poses of the clips.
    for other in export_arms(arms_target, rig, arms, body) if figure == "robot" else export_jointed_arms(arms_target, rig, arms):
        bpy.data.objects.remove(other)
    if "--arms-only" in sys.argv:
        return
    rename(arms, "_arms")
    rename(item, "")
    item.parent = rig
    modifier = item.modifiers.new("skeleton", "ARMATURE")
    modifier.object = rig
    animate(rig, recorded)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    item.select_set(True)
    export(target, use_selection=True, export_animation_mode="NLA_TRACKS", export_force_sampling=True, export_optimize_animation_size=True, export_def_bones=False)
    if fallen:
        export_fallen(os.path.abspath(fallen), rig, item, recorded["death"][1][-1])


if __name__ == "__main__":
    main()
