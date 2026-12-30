"""Puts a finished figure onto the skeleton of the game and makes it light enough.

Usage: python figure_fit.py <figure.blend> <source.glb> <output.glb> --hands <old figure.glb> [--bare-arms] [--arms <own arms.glb>]
--bare-arms: a figure with short sleeves. --arms: also the arms in front of the eyes, with the gloves of the ones named here and the sleeves of the new figure.
figure.blend: what figure_soldier.py or figure_civilian.py made, facing -Y. source.glb: the model it was made from, for the places of its joints.
The hands come from the figures of figures.py: all grips are made for them, and the player sees the same ones in front of the eyes.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from character import *  # noqa: E402,F403
from human import SIDES, Human, smooth  # noqa: E402
from scipy.spatial import cKDTree  # noqa: E402

BODY, SOFT = 33000, {"headgear": 5200, "bib": 1300, "bibhem": 700, "hem": 700, "mask": 2600, "scarf": 6000, "scarf_edge": 900, "vest": 6500, "headtop": 1500, "goggle_cap": 1800, "goggle_hat": 2200, "goggle_brim": 1500, "goggle_strap": 600, "goggle_frame": 700, "goggle_lens": 300, "strap_pack": 2000, "trim": 2600, "vest_trim": 2600, "strap_lid": 900, "strap_pocket": 900, "strap_side": 400, "cuff": 900, "goggle_seam": 260, "goggle_cup": 350, "goggle_tube": 300, "goggle_bow": 200, "goggle_boom": 120, "goggle_ribbon": 400}
SIDE = {"_l": "Left", "_r": "Right"}


def array(items, key, wide=3, kind="f"):
    data = np.empty(len(items) * wide, kind)
    items.foreach_get(key, data)
    return data.reshape(-1, wide).astype(float if kind == "f" else int)


def turn(a, b):
    """Shortest rotation from one direction to another."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    v, c = np.cross(a, b), a @ b
    k = np.array(((0, -v[2], v[1]), (v[2], 0, -v[0]), (-v[1], v[0], 0)))
    return np.eye(3) + k + k @ k / (1 + c)


def groups(item):
    names = [group.name for group in item.vertex_groups]
    result = np.zeros((len(item.data.vertices), len(names)))
    for vertex in item.data.vertices:
        for entry in vertex.groups:
            result[vertex.index, entry.group] = entry.weight
    return names, result


def joints_of(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    fresh = [item for item in bpy.data.objects if item not in before]
    rig = next(item for item in fresh if item.type == "ARMATURE")
    # Half a turn: the figures of the game look towards +Y.
    places = {bone.name: np.array(rig.matrix_world @ bone.head_local) * (-1, -1, 1) for bone in rig.data.bones}
    for item in fresh:
        bpy.data.objects.remove(item)
    return places


def limb_moves(human, source):
    """For every limb of the source: a function that moves points to where the skeleton of the game has it."""
    moves = {}

    def stretch(a, b, to_a, to_b):
        way, wanted = b - a, to_b - to_a
        long = np.linalg.norm(way)
        around, along, scale = turn(way, wanted), way / long, np.linalg.norm(wanted) / long

        def move(p):
            rest = p - a
            t = rest @ along
            return to_a + (rest + np.outer(t * (scale - 1), along)) @ around.T
        return move

    bones = human.bones
    for tail, side in SIDE.items():
        shoulder, elbow, hand = (source[side + name] for name in ("Arm", "ForeArm", "Hand"))
        moves[side + "Arm"] = stretch(shoulder, elbow, bones["upper_arm" + tail][1], bones["lower_arm" + tail][1])
        moves[side + "ForeArm"] = moves[side + "Hand"] = stretch(elbow, hand, bones["lower_arm" + tail][1], bones["hand" + tail][1])
        hip, knee, ankle = (source[side + name] for name in ("UpLeg", "Leg", "Foot"))
        to_hip, to_knee, to_ankle = (bones[name + tail][1] for name in ("upper_leg", "lower_leg", "foot"))
        # Both hips and both ankles are taken at the same height, the skeletons only name other points of the leg.
        hip = knee + (hip - knee) * (to_hip[2] - knee[2]) / (hip[2] - knee[2])
        ankle = knee + (ankle - knee) * (to_ankle[2] - knee[2]) / (ankle[2] - knee[2])
        moves[side + "UpLeg"], moves[side + "Leg"] = stretch(hip, knee, to_hip, to_knee), stretch(knee, ankle, to_knee, to_ankle)
        toe, to_toe = source[side + "ToeBase"], bones["toe" + tail][1]
        flat = turn(np.array((*(toe - ankle)[:2], 0)), np.array((*(to_toe - to_ankle)[:2], 0)))
        moves[side + "Foot"] = moves[side + "ToeBase"] = lambda p, a=ankle, b=to_ankle, r=flat: b * (1, 1, 0) + a * (0, 0, 1) + (p - a) @ r.T
    # The trunk only moves forward or back, its heights fit already.
    chain = [np.array(bones[name][1]) for name in ("hips", "spine", "spine_2", "chest", "neck", "head")]
    there = [source[name] for name in ("Hips", "Spine02", "Spine01", "Spine", "neck", "Head")]
    heights = np.linspace(0.9, 1.62, 25)
    shift = np.interp(heights, [p[2] for p in chain], [p[1] for p in chain]) - np.interp(heights, [p[2] for p in there], [p[1] for p in there])
    for _ in range(12):
        shift = np.convolve(np.pad(shift, 1, "edge"), (0.25, 0.5, 0.25), "valid")
    moves["trunk"] = lambda p: p + np.interp(p[:, 2], heights, shift)[:, None] * (0, 1, 0)
    moves["shoulder"] = moves["trunk"]
    return moves


def limb_of(name):
    for side in ("Left", "Right"):
        if name.startswith(side) and name != side + "Shoulder":
            return name
    return "trunk"


def human_weights(human, points, share):
    """Weights of the skin next to every point, taken only from the limbs the point belongs to."""
    kinds = ("arm_l", "arm_r", "leg_l", "leg_r", "trunk")
    owner = np.stack([human.weights[:, [i for i, name in enumerate(human.names) if name.endswith(tail) and name.startswith(starts)]].sum(1)
                      for tail, starts in (("_l", ("upper_arm", "lower_arm", "hand")), ("_r", ("upper_arm", "lower_arm", "hand")), ("_l", ("upper_leg", "lower_leg", "foot", "toe")), ("_r", ("upper_leg", "lower_leg", "foot", "toe")))], 1)
    owner = np.c_[owner, 1 - owner.sum(1)]
    result = np.zeros((len(points), len(human.names)))
    for i, _ in enumerate(kinds):
        mine, wanted = np.nonzero(owner[:, i] > 0.3)[0], share[:, i] > 0.01
        far, near = cKDTree(human.points[mine]).query(points[wanted], 24)
        near_weights = 1 / (far + 0.012) ** 2
        result[wanted] += share[wanted, i][:, None] * np.einsum("ij,ijk->ik", near_weights / near_weights.sum(1, keepdims=True), human.weights[mine][near])
    return result


def set_weights(item, names, weights):
    item.vertex_groups.clear()
    keep = np.argsort(-weights, axis=1)[:, :4]
    top = np.take_along_axis(weights, keep, 1)
    top[top < 0.02] = 0
    top /= top.sum(1, keepdims=True)
    made = {}
    for row, (bones, values) in enumerate(zip(keep, top)):
        for bone, value in zip(bones, values):
            if value > 0:
                if bone not in made:
                    made[bone] = item.vertex_groups.new(name=names[bone])
                made[bone].add([row], float(value), "REPLACE")


def lighten(item, count, keep=None):
    now = triangles(item)
    if now <= count:
        return
    bpy.context.view_layer.objects.active = item
    modifier = item.modifiers.new("light", "DECIMATE")
    if keep is not None:
        group = item.vertex_groups.new(name="free")
        group.add([int(i) for i in np.nonzero(~keep)[0]], 1, "REPLACE")
        modifier.vertex_group = "free"
    modifier.ratio = count / now
    bpy.ops.object.modifier_apply(modifier="light")


def drop(item, away):
    bm = bmesh.new()
    bm.from_mesh(item.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(away)[0]], context="VERTS")
    bm.to_mesh(item.data)
    bm.free()


def bleed(item):
    """Fills the picture between the islands with the color of the nearest island. New colors of the clothes end there, and the old ones would show at every seam."""
    from PIL import Image, ImageDraw
    from scipy.ndimage import binary_erosion, distance_transform_edt
    picture = next(node.image for node in item.data.materials[0].node_tree.nodes if node.type == "TEX_IMAGE" and "basecolor" in node.image.name)
    wide, high = picture.size
    places = array(item.data.uv_layers[0].data, "uv", 2) * (wide, high)
    canvas = Image.new("1", (wide, high))
    draw = ImageDraw.Draw(canvas)
    for face in item.data.polygons:
        draw.polygon([tuple(places[i]) for i in face.loop_indices], fill=1)
    inside = np.array(canvas)
    inside = binary_erosion(inside, iterations=2) | (inside & ~binary_erosion(inside, iterations=2) & ~distance_near(inside))
    data = np.empty(wide * high * 4, np.float32)
    picture.pixels.foreach_get(data)
    data = data.reshape(high, wide, 4)
    rows, columns = distance_transform_edt(~inside, return_distances=False, return_indices=True)
    picture.pixels.foreach_set(data[rows, columns].ravel())
    picture.update()
    picture.pack()


def distance_near(inside):
    """Texels of islands that are wide enough to lose their border."""
    from scipy.ndimage import binary_dilation, binary_erosion
    return binary_dilation(binary_erosion(inside, iterations=2), iterations=4)


def covered(body, items, human):
    """Points of the head that a mask hides. Without them nothing can poke through when both become coarse."""
    from mathutils.bvhtree import BVHTree
    cloth = [item for item in items if item.name.startswith("headgear")]
    points = array(body.data.vertices, "co")
    hidden = np.zeros(len(points), bool)
    if not cloth:
        return hidden
    shell = BVHTree.FromPolygons([vertex.co for vertex in cloth[0].data.vertices], [tuple(face.vertices) for face in cloth[0].data.polygons])
    middle = np.array(human.bones["head"][1]) + (0, 0.01, 0.03)
    for i in np.nonzero((np.linalg.norm(points - middle, axis=1) < 0.2) & (points[:, 2] > human.bones["neck"][1][2] + 0.02))[0]:
        core = Vector((middle[0], middle[1], min(max(points[i, 2], middle[2] - 0.12), middle[2] + 0.03)))
        out = (Vector(points[i]) - core).normalized()
        if "hiker" in sys.argv[2] and points[i, 1] < middle[1] - 0.02 and points[i, 2] < middle[2] + 0.06:
            continue  # the hood of the jacket behind the neck
        hidden[i] = shell.ray_cast(Vector(points[i]) - out * 0.006, out, 0.05)[0] is not None
    # A border stays, so that no gap opens around the eyes.
    edges = array(body.data.edges, "vertices", 2, "i")
    for _ in range(5):
        seen = ~hidden
        seen[edges[:, 0]] |= ~hidden[edges[:, 1]]
        seen[edges[:, 1]] |= ~hidden[edges[:, 0]]
        hidden = ~seen
    return hidden


def base_color(material):
    """The color of a cloth that has no picture: the middle of the two it is mixed from."""
    entry = material.node_tree.nodes["Principled BSDF"].inputs["Base Color"]
    if entry.is_linked:
        mix = entry.links[0].from_node
        return tuple((np.array(mix.inputs[6].default_value) + np.array(mix.inputs[7].default_value))[:3] / 2)
    return tuple(entry.default_value)[:3]


def cut_arm(item, start, end, at, front, inner=0.0):
    """A clean edge across the forearm. front: whether the part towards the hand goes."""
    way = (end - start) / np.linalg.norm(end - start)
    place = start + way * at
    bm = bmesh.new()
    bm.from_mesh(item.data)
    near = [face for face in bm.faces if (face.calc_center_median() - Vector(place)).length < 0.3 and face.calc_center_median().x * end[0] > 0 and abs(face.calc_center_median().x) > 0.3]
    parts = [*near, *{edge for face in near for edge in face.edges}, *{point for face in near for point in face.verts}]
    bmesh.ops.bisect_plane(bm, geom=parts, plane_co=place, plane_no=way, clear_outer=front, clear_inner=not front)
    if inner:
        # The end of a wide sleeve is folded in towards the glove, otherwise one looks into a black hole.
        for back, share in ((0.002, 0.6), (0.012, 1.0)):
            rim = [edge for edge in bm.edges if edge.is_boundary and all((point.co - Vector(place)).length < 0.12 and abs((point.co - Vector(place)).dot(Vector(way))) < 0.012 for point in edge.verts)]
            made = [point for point in bmesh.ops.extrude_edge_only(bm, edges=rim)["geom"] if isinstance(point, bmesh.types.BMVert)]
            for point in made:
                height = (point.co - Vector(place)).dot(Vector(way))
                core = Vector(place) + Vector(way) * height
                out = point.co - core
                size = max(out.length, 1e-6)
                point.co = core - Vector(way) * back + out * ((size + (min(inner, size) - size) * share) / size)
    bm.to_mesh(item.data)
    bm.free()


def puff(item, far):
    """A little more room, so that coarse cloth does not dive into the coarse shirt below."""
    points, normals = array(item.data.vertices, "co"), array(item.data.vertices, "normal")
    item.data.vertices.foreach_set("co", (points + normals * far).astype("f").ravel())
    item.data.update()


def shrink(limit=2048):
    """Smaller pictures: the vest shares its picture with a whole soldier, and the shade needs no fine detail."""
    for image in bpy.data.images:
        wide = min(limit, image.size[0]) // (1 if image.name.startswith(("rig_basecolor", "rig_normal")) and not image.name.endswith(".001") else 2)
        if wide and image.size[0] > wide:
            image.scale(wide, wide)
            image.pack()


def fit(source, hands):
    human = Human()
    joints = joints_of(source)
    moves = limb_moves(human, joints)
    items = [item for item in bpy.data.objects if item.type == "MESH"]
    body = next(item for item in items if item.name == "char1")
    for item in items:
        item.modifiers.clear()
        item.data.transform(Matrix.Diagonal((-1, -1, 1, 1)))
    bleed(body)
    names, weights = groups(body)
    known = [i for i, name in enumerate(names) if name != "free"]
    names, weights = [names[i] for i in known], weights[:, known]
    weights /= np.maximum(weights.sum(1, keepdims=True), 1e-6)
    tree = cKDTree(array(body.data.vertices, "co"))
    first = array(body.data.vertices, "co")
    limbs = [limb_of(name) for name in names]
    # The hair below the mask turns with the head, the hood around it does not.
    inside = np.zeros(len(first), bool)
    if "hiker" in sys.argv[2]:
        from mathutils.bvhtree import BVHTree
        shell = next((item for item in items if item.name.startswith("headgear")), None)
        middle = joints["Head"] + (0, 0.02, 0.04)
        if shell is None:
            # A bare head, see figure_zombie.py
            high = first[:, 2] - joints["Head"][2]
            inside = np.linalg.norm((first - middle) * (1, 1, 0.8), axis=1) < np.interp(high, (-0.09, -0.03, 0.03), (0.06, 0.10, 0.16))
        else:
            shell = BVHTree.FromPolygons([vertex.co for vertex in shell.data.vertices], [tuple(face.vertices) for face in shell.data.polygons])
            for i in np.nonzero((np.linalg.norm(first - middle, axis=1) < 0.25) & (first[:, 2] > joints["neck"][2]))[0]:
                core = Vector((middle[0], middle[1], min(first[i, 2], middle[2] + 0.03)))
                inside[i] = shell.ray_cast(Vector(first[i]), (Vector(first[i]) - core).normalized(), 0.2)[0] is not None
    kinds = np.array([4 if limb == "trunk" else (0 if limb.startswith("Left") else 1) + (2 if limb.endswith(("Leg", "Foot", "ToeBase")) else 0) for limb in limbs])
    wrist = {}
    for item in items:
        points = array(item.data.vertices, "co")
        if item is body:
            mine = weights
        else:
            far, near = tree.query(points, 12)
            near_share = 1 / (far + 0.004)
            mine = np.einsum("ij,ijk->ik", near_share / near_share.sum(1, keepdims=True), weights[near])
            if item.name.startswith(("headgear", "headtop", "hem", "mask", "goggle")):
                # A mask turns with the head, only its lower end stays at the neck.
                high = smooth(points[:, 2], joints["neck"][2] + 0.0, joints["neck"][2] + 0.07)[:, None]
                only = np.zeros(len(names))
                only[names.index("Head")] = 1
                mine = mine * (1 - high) + only * high
        if item.name.startswith(("vest", "belt", "strap", "bib", "scarf", "end", "knot")):
            # Swinging arms and legs do not pull at these.
            mine = mine * np.array([limb == "trunk" for limb in limbs])
            mine[~(mine.sum(1) > 1e-3), names.index("Spine01")] = 1
            mine /= mine.sum(1, keepdims=True)
        moved = sum(mine[:, limb_i][:, None] * moves[limb](points) for limb_i, limb in enumerate(limbs) if mine[:, limb_i].any())
        item.data.vertices.foreach_set("co", moved.astype("f").ravel())
        share = np.stack([mine[:, kinds == i].sum(1) for i in range(5)], 1)
        item["share"] = item.name
        wrist[item.name] = share
        item.data.update()
    # Hands: everything in front of the wrist goes, the gloves of the game take its place.
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=hands)
    gloves = next(item for item in bpy.data.objects if item not in before and item.type == "MESH" and len(item.material_slots) > 5)
    gloves.modifiers.clear()
    gloves.data.transform(gloves.matrix_world)
    gloves.parent, gloves.matrix_world = None, Matrix.Identity(4)
    for item in [item for item in bpy.data.objects if item not in before and item is not gloves]:
        bpy.data.objects.remove(item)
    glove_names = [slot.material.name.split(".")[0] for slot in gloves.material_slots]
    bm = bmesh.new()
    bm.from_mesh(gloves.data)
    near_wrist = [Vector(human.bones["hand" + tail][1]) for tail in ("_r", "_l")]
    bmesh.ops.delete(bm, geom=[face for face in bm.faces if abs(face.calc_center_median().x) < 0.35 or not (glove_names[face.material_index] == "glove" or glove_names[face.material_index] == "gear" and min((face.calc_center_median() - place).length for place in near_wrist) < 0.075)], context="FACES")
    bm.to_mesh(gloves.data)
    bm.free()
    gloves.name = "gloves"
    points = array(body.data.vertices, "co")
    away = np.zeros(len(points), bool)
    for tail, side in SIDE.items():
        _, start, end = human.bones["lower_arm" + tail]
        long = np.linalg.norm(end - start)
        t = (points - start) @ (end - start) / long
        away |= (t > long + 0.004) & (weights[:, [i for i, name in enumerate(names) if name in (side + "Hand", side + "ForeArm")]].sum(1) > 0.5)
        # The last centimetres of the sleeve lie around the glove.
        hold = human.points[human.weights[:, human.names.index("lower_arm" + tail)] + human.weights[:, human.names.index("lower_arm_twist" + tail)] > 0.3]
        around = np.linalg.norm(hold - start - np.outer((hold - start) @ (end - start) / long, (end - start) / long), axis=1)
        bare = "--bare-arms" in sys.argv
        reach = np.percentile(around[((hold - start) @ (end - start) / long) > long - 0.03], 80) + 0.0075
        near = (t > long - 0.07) & (t < long + 0.02) & (weights[:, names.index(side + "ForeArm")] + weights[:, names.index(side + "Hand")] > 0.5)
        core = start + np.outer(t, (end - start) / long)
        out = points - core
        size = np.linalg.norm(out, axis=1)
        wanted = np.maximum(size, reach)
        if bare:
            # The glove was made around this skin, so a bare arm takes its shape before it goes into the glove.
            along = (end - start) / long
            side_, up = np.cross(along, (0, 0, 1)), np.cross(along, np.cross(along, (0, 0, 1)))

            def unrolled(p):
                rest = p - start
                angle = np.arctan2(rest @ up, rest @ side_)
                return np.c_[np.cos(angle) * 0.03, np.sin(angle) * 0.03, rest @ along]
            far, close = cKDTree(unrolled(hold)).query(unrolled(points), 6)
            share_ = 1 / (far + 0.002)
            wanted = (around[close] * share_).sum(1) / share_.sum(1) - 0.0004
        ease = smooth(t, long - 0.07, long - 0.03)
        points = np.where(near[:, None], core + out * ((size + (wanted - size) * ease) / np.maximum(size, 1e-6))[:, None], points)
    body.data.vertices.foreach_set("co", points.astype("f").ravel())
    # Weights first, so that the lighter meshes keep them.
    face = (np.abs(first[:, 0]) < 0.06) & (first[:, 1] > joints["Head"][1] + 0.04) & (np.abs(first[:, 2] - 1.652) < 0.028)
    for item in items:
        found = human_weights(human, array(item.data.vertices, "co"), wrist[item.name])
        if item.name.startswith("band"):
            # A band stays round, no matter how the armpit folds.
            tail = "_r" if array(item.data.vertices, "co")[:, 0].mean() > 0 else "_l"
            limb = [human.names.index(bone + tail) for bone in ("upper_arm", "upper_arm_twist")]
            found[:, [i for i in range(len(human.names)) if i not in limb]] = 0
            found[:, limb[0]] += 1e-3
        if item is body and "hiker" in sys.argv[2]:
            # Backpack and hood lie on the shoulders. If they turned with head and arms, they would tear apart where they touch.
            back = joints["neck"][1] - first[:, 1]
            still = np.maximum(smooth(back, -0.02, 0.045) * (np.abs(first[:, 0]) < 0.17) * smooth(first[:, 2], joints["neck"][2] - 0.10, joints["neck"][2] - 0.05),
                               smooth(back, 0.10, 0.14) * (np.abs(first[:, 0]) < 0.23) * (first[:, 2] > 1.0))[:, None] * ~inside[:, None]
            loose = [i for i, name in enumerate(human.names) if name.startswith(("head", "neck", "shoulder", "upper_arm", "lower_arm"))]
            taken = (found[:, loose] * still).sum(1)
            found[:, loose] *= 1 - still
            found[:, human.names.index("chest")] += taken
        set_weights(item, human.names, found)
    drop(body, away)
    face = face[~away]
    away = covered(body, items, human)
    face = array(body.data.vertices, "co")[face & ~away]
    drop(body, away)
    for tail in SIDE:
        _, start, end = human.bones["lower_arm" + tail]
        long = np.linalg.norm(end - start)
        bare = "--bare-arms" in sys.argv
        if not bare:
            # The sleeve gets narrow at the wrist, a wide one gapes as soon as the hand bends.
            points = array(body.data.vertices, "co")
            way = (end - start) / long
            along = (points - start) @ way
            out = points - start - along[:, None] * way
            size = np.linalg.norm(out, axis=1)
            limit = 0.0355 + np.maximum(long - 0.012 - along, 0) * 0.25
            mine = (points[:, 0] * end[0] > 0) & (along > long - 0.07) & (along < long + 0.03) & (size < 0.09) & (size > limit)
            points[mine] = (start + along[:, None] * way + out * (limit / np.maximum(size, 1e-6))[:, None])[mine]
            body.data.vertices.foreach_set("co", points.astype("f").ravel())
        cut_arm(body, start, end, long + (0.0 if bare else -0.012), True, 0.0 if bare else 0.022)
        if bare:
            cut_arm(gloves, start, end, long - 0.022, False)
    sleeves = forearms(body)
    # Eyes and the edges of the vest keep all their triangles, a coarse edge would show as teeth.
    points = array(body.data.vertices, "co")
    fine = cKDTree(face).query(points)[0] < 1e-4
    for item in items:
        if item.name.startswith("trim"):
            fine |= cKDTree(array(item.data.vertices, "co")).query(points)[0] < 0.009
    lighten(body, BODY, fine)
    for item in items:
        name = item.name.split(".")[0]
        if name in SOFT and item is not body:
            lighten(item, SOFT[name])
        if name in ("band_Left", "band_Right"):
            puff(item, 0.003)
        if name == "cuff":
            puff(item, 0.002)
        if name in ("scarf", "strap", "belt", "bib"):
            puff(item, 0.004)
        for group in [group for group in item.vertex_groups if group.name == "free"]:
            item.vertex_groups.remove(group)
    return human, [*items, gloves], sleeves


def forearms(body):
    """The sleeves with all their triangles, for the view of the player."""
    copy = body.copy()
    copy.data = body.data.copy()
    copy.name = "sleeves"
    bpy.context.scene.collection.objects.link(copy)
    names, weights = groups(copy)
    drop(copy, weights[:, [i for i, name in enumerate(names) if name.startswith(("lower_arm", "hand"))]].sum(1) < 0.55)
    # Loose bits of vest and trousers do not belong to an arm.
    drop(copy, np.abs(array(copy.data.vertices, "co")[:, 0]) < 0.3)
    return copy


def own_arms(target, sleeves, gloves, rig):
    """Arms for the view of the player: the gloves stay, their sleeves are those of the new figure."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=gloves)
    fresh = [item for item in bpy.data.objects if item not in before]
    parts = [sleeves]
    lighten(sleeves, 5000)
    for item in fresh:
        if item.type != "MESH" or not item.name.startswith(("right", "left", "jacket")):
            continue
        item.modifiers.clear()
        item.data.transform(item.matrix_world)
        item.parent, item.matrix_world = None, Matrix.Identity(4)
        names = [slot.material.name.split(".")[0] for slot in item.material_slots]
        bm = bmesh.new()
        bm.from_mesh(item.data)
        bmesh.ops.delete(bm, geom=[face for face in bm.faces if names[face.material_index] not in ("glove", "gear")], context="FACES")
        bm.to_mesh(item.data)
        bm.free()
        if "--bare-arms" in sys.argv:
            for tail in SIDE:
                _, start, end = Human().bones["lower_arm" + tail]
                cut_arm(item, start, end, np.linalg.norm(end - start) - 0.022, False)
        parts.append(item)
    # Both hands share them, so they get their names after both are cut.
    for material in {slot.material for item in parts[1:] for slot in item.material_slots}:
        material.name = material.name.split(".")[0] + "_own"
    for item in fresh:
        if item not in parts:
            bpy.data.objects.remove(item)
    for item in parts:
        item.data.uv_layers[0].name = "UVMap"
        item.data.polygons.foreach_set("use_smooth", np.ones(len(item.data.polygons), bool))
    arms = join(parts)
    used = {face.material_index for face in arms.data.polygons}
    for i in reversed(range(len(arms.material_slots))):
        if i not in used:
            arms.data.materials.pop(index=i)
    tidy(arms)
    kept = [slot.material for slot in arms.material_slots]
    old = {material: material.name for material in bpy.data.materials}
    for material in kept:
        name = material.name.split(".")[0].split("_")[0]
        if name in bpy.data.materials and bpy.data.materials[name] is not material:
            bpy.data.materials[name].name = name + "_body"
        material.name = name
    print("arms", triangles(arms), "triangles", [material.name for material in kept])
    for item in export_jointed_arms(target, rig, arms):
        bpy.data.objects.remove(item)
    bpy.data.objects.remove(arms)
    for material, name in old.items():
        material.name = name + "_away" if material in kept and name.endswith("own") else name


KNIT = 128


def plain(name, color, rough, knit=False):
    """Cloth without a picture of its own: a color, for knitted ones with a small picture of the stitches that repeats."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shade = nodes["Principled BSDF"]
    shade.inputs["Base Color"].default_value, shade.inputs["Roughness"].default_value = (*color, 1), rough
    if knit:
        x, y = np.meshgrid(np.arange(KNIT) / KNIT, np.arange(KNIT) / KNIT)
        # Four ribs with stitches like small v
        phase = (x * 4) % 1
        height = np.abs(np.sin(np.pi * phase)) ** 0.7 * 0.8 + 0.25 * np.sin(2 * np.pi * (y * 6 + np.abs(phase - 0.5)))
        dx, dy = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * KNIT / 2 * 0.022, (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * KNIT / 2 * 0.022
        normal = np.stack((-dx, -dy, np.ones_like(dx)), 2)
        normal = normal / np.linalg.norm(normal, axis=2, keepdims=True) * 0.5 + 0.5
        picture = bpy.data.images.new("knit_normal", KNIT, KNIT)
        picture.colorspace_settings.name = "Non-Color"
        picture.pixels.foreach_set(np.concatenate((normal, np.ones((KNIT, KNIT, 1))), 2).astype("f").ravel())
        picture.pack()
        image, bump = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
        image.image = picture
        links.new(image.outputs[0], bump.inputs["Color"])
        links.new(bump.outputs[0], shade.inputs["Normal"])
    return material


def show_skin(body, items, middle):
    """Face and bare arms get a material of their own, otherwise a skin for the clothes would paint them as well."""
    names, weights = groups(body)
    faces = body.data.polygons
    middles = array(faces, "center")
    corners = np.array([face.vertices[0] for face in faces])
    share = lambda starts: weights[:, [i for i, name in enumerate(names) if name.startswith(starts)]].sum(1)[corners]  # noqa: E731
    skin = (np.abs(middles[:, 2] - 1.652) < 0.026) & (np.abs(middles[:, 0]) < 0.066) & (share(("head",)) > 0.5) & (middles[:, 1] > middle + 0.04)
    if any(item.name.startswith("scarf") for item in items):
        skin |= share(("head",)) > 0.5
    if "--bare-arms" in sys.argv and not any(slot.material.name.startswith(("bare", "skin")) for slot in body.material_slots):
        skin |= share(("lower_arm", "hand")) > 0.3
    if not skin.any():
        return
    index = np.empty(len(faces), np.int32)
    faces.foreach_get("material_index", index)
    material = body.data.materials[0].copy()
    material.name = "skin_"
    body.data.materials.append(material)
    faces.foreach_set("material_index", np.where(skin, len(body.data.materials) - 1, index).astype(np.int32))


def finish(items, middle):
    """Materials the game can read, one layer of picture places, one mesh."""
    made = {}
    for item in items:
        item.data.polygons.foreach_set("use_smooth", np.ones(len(item.data.polygons), bool))
        for slot in item.material_slots:
            name = slot.material.name.split(".")[0]
            name = {"goggle_frame": "shell", "goggle_lens": "lens", "goggle_strap": "web"}.get(name, name)
            if item.name != "gloves" and name in ("knit", "mask", "scarf", "web", "team", "shell", "lens", "cap"):
                if name not in made:
                    old = slot.material.node_tree.nodes["Principled BSDF"].inputs
                    made[name] = plain(name + "_", base_color(slot.material), old["Roughness"].default_value, name in ("knit", "mask", "scarf"))
                slot.material = made[name]
            elif name == "bare":
                slot.material.name = "skin_"
            elif name in ("glove", "gear"):
                slot.material.name = name
            else:
                slot.material.name = "vest_" if item.name == "vest" or slot.material.name.startswith("vest") else "clothes"
        layers = item.data.uv_layers
        if not layers:
            layers.new(name="UVMap")
        layers[0].name = "UVMap"
        if any(name in item.material_slots[0].material.name for name in ("knit", "mask", "scarf")):
            uv = array(item.data.uv_layers[0].data, "uv", 2)
            item.data.uv_layers[0].data.foreach_set("uv", (uv * 11).astype("f").ravel())
        while len(layers) > 1:
            layers.remove(layers[1])
    for item in items:
        used = {face.material_index for face in item.data.polygons}
        for i in reversed(range(len(item.material_slots))):
            if i not in used:
                item.data.materials.pop(index=i)
    show_skin(next(item for item in items if item.name == "char1"), items, middle)
    body = join(items)
    tidy(body)
    body.name = "body"
    for slot in body.material_slots:
        slot.material.name = slot.material.name.rstrip("_")
    body.data.update()
    return body


def main():
    figure, source, target = (os.path.abspath(path) for path in sys.argv[1:4])
    bpy.ops.wm.open_mainfile(filepath=figure)
    human, items, sleeves = fit(source, os.path.abspath(option("--hands")))
    print({item.name: triangles(item) for item in items})
    middle = human.bones["head"][1][1]
    if "--bare-arms" in sys.argv:
        show_skin(sleeves, items, middle)
    body = finish(items, middle)
    shrink()
    print("body", triangles(body), "triangles", [slot.material.name for slot in body.material_slots])
    skeleton = motion.Body(human)
    rig = create_skeleton(skeleton.bones)
    if option("--arms"):
        own_arms(target.replace(".glb", "_arms.glb"), sleeves, os.path.abspath(option("--arms")), rig)
    else:
        bpy.data.objects.remove(sleeves)
    recorded = {name: record(rig, skeleton, name) for name in motion.CLIPS}
    body.parent = rig
    body.modifiers.new("skeleton", "ARMATURE").object = rig
    names = [slot.material.name.split(".")[0].split("_")[0] for slot in body.material_slots]
    for material in bpy.data.materials:
        material.name = "away"
    for slot, name in zip(body.material_slots, names):
        slot.material.name = name
    animate(rig, recorded)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    body.select_set(True)
    export(target, use_selection=True, export_image_quality=96, export_animation_mode="NLA_TRACKS", export_force_sampling=True, export_optimize_animation_size=True, export_def_bones=False)
    print(round(os.path.getsize(target) / 1e6, 2), "MB")


if __name__ == "__main__":
    main()
