"""Bowls of scanned fruit for the market stalls, made from models of Poly Haven (CC0): food_apple_01,
food_pomegranate_01, food_lime_01, food_pears_asian_01 and lemon. The bowl is made here..

Usage: python -I photo_fruit.py <folder with the unpacked models> <mods/base/assets/details> [crate: only the crate]
Everything goes into fruit_bowls.glb, a map picks one bowl with "part" in its "details". The origin is below the middle of the bowl.
Oranges are the scanned lemon in another color and shape. The fruit falls into the bowl and lies where it comes to rest.
The apples in the prop crate_fruit fall the same way, into the crate of props_outdoor.py.
"""
import math
import os
import sys

import bpy
import numpy
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

RADIUS, HIGH, TRIANGLES = 0.206, 0.1, 620
# The simulation runs at ten times the size, it is made for things as large as furniture.
LARGE, FRAMES = 10, 260
# How many apples lie in a crate
CRATE = 34
# Part: (model, length of a fruit, how much of its shape it keeps, color of the ripe skin or None, how many fall)
BOWLS = {
    "bowl_apple": ("food_apple_01", 0.083, 1.0, None, 13),
    "bowl_pomegranate": ("food_pomegranate_01", 0.095, 1.0, None, 8),
    "bowl_lemon": ("lemon", 0.092, 1.0, None, 15),
    "bowl_lime": ("food_lime_01", 0.068, 1.0, None, 24),
    "bowl_orange": ("lemon", 0.08, 0.0, (0.80, 0.24, 0.02), 14),
    "bowl_pear": ("food_pears_asian_01", 0.09, 1.0, None, 16),
}


def load(source, name, size):
    before = set(bpy.data.objects), set(bpy.data.images)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, name, f"{name}_1k.gltf"))
    new = [found for found in bpy.data.objects if found not in before[0]]
    thing = next(found for found in new if found.type == "MESH")
    bpy.ops.object.select_all(action="DESELECT")
    thing.select_set(True)
    bpy.context.view_layer.objects.active = thing
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for other in new:
        if other != thing:
            bpy.data.objects.remove(other)
    for image in set(bpy.data.images) - before[1]:
        image.scale(size, size)
    # Welded at the borders of the picture, else gaps open there
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.00005)
    bpy.ops.object.mode_set(mode="OBJECT")
    if thing.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    return thing


def lighter(thing, most):
    """Fewer triangles, but every corner is lit like the same place of the fine model, so no edges show inside."""
    fine = [(vertex.co.copy(), vertex.normal.copy()) for vertex in thing.data.vertices]
    tree = KDTree(len(fine))
    for index, (place, _) in enumerate(fine):
        tree.insert(place, index)
    tree.balance()
    bpy.ops.object.select_all(action="DESELECT")
    thing.select_set(True)
    bpy.context.view_layer.objects.active = thing
    fewer = thing.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = min(1, most / sum(len(face.vertices) - 2 for face in thing.data.polygons))
    bpy.ops.object.modifier_apply(modifier="fewer")
    thing.data.polygons.foreach_set("use_smooth", [True] * len(thing.data.polygons))
    thing.data.normals_split_custom_set_from_vertices([sum((fine[index][1] for _, index, _ in tree.find_n(vertex.co, 5)), Vector()).normalized() for vertex in thing.data.vertices])


def set_corners(thing, places):
    thing.data.vertices.foreach_set("co", places.astype("f").ravel())
    thing.data.update()


def picture(path, data):
    image = bpy.data.images.load(os.path.join(os.path.dirname(__file__), "../../mods/base/assets/textures", path))
    if data:
        image.colorspace_settings.name = "Non-Color"
    # One plank out of eight, a bowl is made of a single piece of wood
    wide, high = image.size
    dots = numpy.array(image.pixels[:], "f").reshape(high, wide, 4)[high * 134 // 1024:high * 248 // 1024]
    plank = bpy.data.images.new("bowl_normal" if data else "bowl_color", wide, len(dots), is_data=data)
    plank.pixels.foreach_set(dots.ravel())
    plank.pack()
    plank.scale(512, 256)
    return plank


def turned():
    """A bowl from the lathe: a really round rim, thick wood, the grain runs across it."""
    # (half width, height) from the middle of the foot over the rim to the middle of the inside
    line = [(0, 0), (0.07, 0), (0.078, 0.001), (0.081, 0.004), (0.083, 0.010), (0.10, 0.018), (0.13, 0.034), (0.158, 0.054), (0.18, 0.076), (0.193, 0.094)]
    line += [(0.1995 + 0.0065 * math.cos(turn), 0.0965 + 0.0065 * math.sin(turn)) for turn in (2.9, 2.2, 1.57, 0.9, 0.2)][::-1] + [(0.184, 0.088), (0.17, 0.068), (0.148, 0.048), (0.12, 0.033), (0.085, 0.022), (0.045, 0.0165), (0, 0.015)]
    count = 56
    places, faces = [], []
    for wide, high in line:
        places += [(math.cos(i * math.tau / count) * wide, math.sin(i * math.tau / count) * wide, high) for i in range(count)]
    for row in range(len(line) - 1):
        for i in range(count):
            after = (i + 1) % count
            face = [row * count + i, row * count + after, (row + 1) * count + after, (row + 1) * count + i]
            faces.append(face[1:] if row == 0 else face[:3] if row == len(line) - 2 else face)
    mesh = bpy.data.meshes.new("bowl")
    mesh.from_pydata(places, [], faces)
    grain = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        x, y, _ = mesh.vertices[loop.vertex_index].co
        grain.data[loop.index].uv = (x * 1.6 + 0.5, y / 0.44 + 0.5)
    material = bpy.data.materials.new("bowl")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = nodes["Principled BSDF"]
    for name, socket in (("wood_albedo.jpg", "Base Color"), ("wood_normal.jpg", "Normal")):
        node = nodes.new("ShaderNodeTexImage")
        node.image = picture(name, socket == "Normal")
        if socket == "Normal":
            bend = nodes.new("ShaderNodeNormalMap")
            bend.inputs["Strength"].default_value = 0.5
            links.new(node.outputs[0], bend.inputs["Color"])
            links.new(bend.outputs[0], shader.inputs[socket])
        else:
            links.new(node.outputs[0], shader.inputs[socket])
    shader.inputs["Roughness"].default_value = 0.55
    mesh.materials.append(material)
    mesh.validate()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    bowl = bpy.data.objects.new("bowl", mesh)
    bpy.context.collection.objects.link(bowl)
    return bowl


def corners(thing):
    return numpy.array([vertex.co for vertex in thing.data.vertices])


def repaint(thing, color):
    """The same skin in another color: light and dark spots stay."""
    material = thing.data.materials[0] = thing.data.materials[0].copy()
    for node in material.node_tree.nodes:
        if node.type == "TEX_IMAGE" and "diff" in node.image.name:
            node.image = node.image.copy()
            pixels = numpy.empty(len(node.image.pixels), "f")
            node.image.pixels.foreach_get(pixels)
            pixels = pixels.reshape(-1, 4)
            light = pixels[:, :3].max(1)
            light = (light / numpy.median(light)).clip(0.3, 1.25)
            srgb = numpy.array(color) ** (1 / 2.2)
            pixels[:, :3] = (srgb * light[:, None] ** 1.3).clip(0, 1)
            node.image.pixels.foreach_set(pixels.ravel())
            node.image.update()
            node.image.pack()


def drop(bowl, one, starts, rng, keeps):
    """Lets the fruit fall into the bowl and returns where every piece has come to rest."""
    scene = bpy.context.scene
    if scene.rigidbody_world:
        bpy.ops.rigidbody.world_remove()
    bpy.ops.rigidbody.world_add()
    world = scene.rigidbody_world
    world.substeps_per_frame, world.solver_iterations = 14, 30
    world.point_cache.frame_start, world.point_cache.frame_end = 1, FRAMES
    scene.frame_start, scene.frame_end = 1, FRAMES
    floor = bowl.copy()
    floor.data = bowl.data.copy()
    floor.data.transform(Matrix.Scale(LARGE, 4))
    bpy.context.collection.objects.link(floor)
    things = [floor]
    for start in starts:
        copy = one.copy()
        copy.data = one.data.copy()
        copy.data.transform(Matrix.Scale(rng.uniform(0.94, 1.04) * LARGE, 4))
        bpy.context.collection.objects.link(copy)
        copy.location = Vector(start) * LARGE
        copy.rotation_euler = rng.uniform(0, 6.28, 3)
        things.append(copy)
    for thing in things:
        bpy.ops.object.select_all(action="DESELECT")
        thing.select_set(True)
        bpy.context.view_layer.objects.active = thing
        bpy.ops.rigidbody.object_add(type="PASSIVE" if thing == floor else "ACTIVE")
        body = thing.rigid_body
        body.collision_shape = "MESH" if thing == floor else "CONVEX_HULL"
        body.friction, body.restitution, body.use_margin, body.collision_margin = 0.7, 0.0, True, 0.002
        if thing != floor:
            body.mass, body.linear_damping, body.angular_damping = 1, 0.15, 0.5
    before = None
    for frame in range(1, FRAMES + 1):
        scene.frame_set(frame)
        if frame == FRAMES - 10:
            before = [thing.matrix_world.translation.copy() for thing in things[1:]]
    rest = [(thing.data, thing.matrix_world.copy()) for thing in things[1:]]
    held = [(data, place, (place.translation - old).length / LARGE) for (data, place), old in zip(rest, before) if keeps(place.translation / LARGE)]
    inside, still = [(data, place) for data, place, _ in held], max(moved for *_, moved in held)
    print("  moved in the last frames", round(still * 1000, 2), "mm, in the bowl", len(inside), "of", len(starts))
    bpy.ops.rigidbody.world_remove()
    made = []
    for data, place in inside:
        data = data.copy()
        data.transform(Matrix.Scale(1 / LARGE, 4) @ place)
        copy = bpy.data.objects.new("fruit", data)
        bpy.context.collection.objects.link(copy)
        made.append(copy)
    for thing in things:
        bpy.data.objects.remove(thing)
    return made


def spiral(count, size):
    """Places above a bowl from where the fruit falls one after the other."""
    return [(math.cos(i * 2.4) * RADIUS * (0.5 if i % 5 else 0.1), math.sin(i * 2.4) * RADIUS * (0.5 if i % 5 else 0.1), HIGH + size * (0.4 + 0.42 * i)) for i in range(count)]


def crate(source, props):
    """Fills the crate of the prop crate_fruit with apples. The crate keeps its boards, only the fruit in it is new."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    file = os.path.join(props, "crate_fruit.glb")
    bpy.ops.import_scene.gltf(filepath=file)
    boards = next(found for found in bpy.data.objects if found.type == "MESH")
    old = [index for index, made in enumerate(boards.data.materials) if made.name.startswith(("food_apple", "orange_fruit"))]
    bpy.ops.object.select_all(action="DESELECT")
    boards.select_set(True)
    bpy.context.view_layer.objects.active = boards
    boards.data.polygons.foreach_set("select", [face.material_index in old for face in boards.data.polygons])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.object.mode_set(mode="OBJECT")
    boards.data.polygons.foreach_set("select", [face.material_index in old for face in boards.data.polygons])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.delete(type="FACE")
    bpy.ops.object.mode_set(mode="OBJECT")
    for index in sorted(old, reverse=True):
        boards.data.materials.pop(index=index)
    one = load(source, "food_apple_01", 512)
    places = corners(one)
    places -= (places.max(0) + places.min(0)) / 2
    set_corners(one, places * 0.082 / (places.max(0) - places.min(0)).max())
    lighter(one, 420)
    # The space above the raised floor, the boards around it have gaps
    x, y, low, high = 0.255, 0.175, 0.115, 0.7
    room = bpy.data.meshes.new("room")
    room.from_pydata([(a * x, b * y, c) for c in (low, high) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [], [(0, 1, 2, 3), *((i, i + 4, (i + 1) % 4 + 4, (i + 1) % 4) for i in range(4))])
    space = bpy.data.objects.new("room", room)
    bpy.context.collection.objects.link(space)
    starts = [((i - 2) * 0.095, (k - 1) * 0.1, 0.18 + 0.1 * layer) for layer in range(3) for i in range(5) for k in range(3)][:CRATE]
    group = [boards, *drop(space, one, starts, numpy.random.default_rng(5), lambda place: abs(place.x) < x and abs(place.y) < y and place.z > low)]
    bpy.data.objects.remove(space)
    bpy.data.objects.remove(one)
    bpy.ops.object.select_all(action="DESELECT")
    for found in group:
        found.select_set(True)
    bpy.context.view_layer.objects.active = boards
    bpy.ops.object.join()
    print("bowl crate_fruit", sum(len(face.vertices) - 2 for face in boards.data.polygons), [round(value, 3) for value in boards.dimensions])
    bpy.ops.export_scene.gltf(filepath=file, export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True, export_image_format="JPEG", export_jpeg_quality=88)


def main():
    source, out = sys.argv[1:3]
    crate(source, os.path.join(out, "../props"))
    if "crate" in sys.argv[3:]:
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bowl = turned()
    fruit = {name: load(source, name, 512) for name in sorted({kind[0] for kind in BOWLS.values()})}
    made = []
    for number, (part, (name, long, shape, color, count)) in enumerate(BOWLS.items()):
        one = fruit[name].copy()
        one.data = fruit[name].data.copy()
        bpy.context.collection.objects.link(one)
        places = corners(one)
        places -= (places.max(0) + places.min(0)) / 2
        places *= long / (places.max(0) - places.min(0)).max()
        if shape < 1:
            way = places / numpy.linalg.norm(places, axis=1)[:, None]
            # Not a perfect ball: a little flat, with a dent at the stalk
            axis = (corners(one).max(0) - corners(one).min(0)).argmax()
            ball = way * long / 2 * (1 - 0.05 * way[:, axis:axis + 1] ** 2 - 0.07 * numpy.exp(-((1 - way[:, axis:axis + 1]) / 0.02)))
            places = places * shape + ball * (1 - shape)
        set_corners(one, places)
        lighter(one, TRIANGLES)
        if color:
            repaint(one, color)
        base = bowl.copy()
        base.data = bowl.data.copy()
        bpy.context.collection.objects.link(base)
        group = [base, *drop(bowl, one, spiral(count, long), numpy.random.default_rng(number + 4), lambda place: math.hypot(place.x, place.y) < RADIUS and place.z > 0)]
        bpy.data.objects.remove(one)
        bpy.ops.object.select_all(action="DESELECT")
        for found in group:
            found.select_set(True)
        bpy.context.view_layer.objects.active = base
        bpy.ops.object.join()
        base.name = base.data.name = part
        print(part, sum(len(face.vertices) - 2 for face in base.data.polygons), [round(value, 3) for value in base.dimensions])
        made.append(base)
    bpy.ops.object.select_all(action="DESELECT")
    for whole in made:
        whole.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, "fruit_bowls.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True, export_image_format="JPEG", export_jpeg_quality=88)


if __name__ == "__main__":
    main()
