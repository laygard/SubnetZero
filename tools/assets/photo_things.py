"""More props of the game made from scanned models of Poly Haven (CC0).

Usage: python -I photo_things.py <folder with the unpacked models> <mods/base/assets/props> [names in the game ...]

In the folder every model lies in a folder of its own name. Each result fills exactly the box that the prop has for bullets and
players, so only the look changes. The jars keep their shape from props_outdoor.py, burnt clay is laid around them from a scan.
"""
import math
import os
import sys
import tempfile

import bpy
import bmesh  # only there after bpy
import numpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from PIL import Image

# Name in the game: (model, parts or None for all, triangles, size of the pictures, width, height and depth, quarter turns around the upright axis or flat for something that stands but should lie, how far apart the three stretches may be; what does not fill its box then stays a little smaller)
THINGS = {
    "bottle": ("wine_bottles_01", ("wine_bottles_01_burgundy",), 1500, 512, (0.09, 0.28, 0.09), 0, 1.25),
    "desk": ("metal_office_desk", None, 3200, 1024, (1.4, 0.74, 0.7), 0, 1.4),
    "chair": ("SchoolChair_01", None, 2400, 1024, (0.46, 0.86, 0.5), 0, 1.35),
    "table_small": ("round_wooden_table_01", None, 1800, 1024, (0.6, 0.55, 0.6), 0, 1.35),
    "cactus": ("potted_plant_04", None, 2600, 512, (0.17, 0.26, 0.17), 0, 1.2),
    "oil_can": ("small_oil_can_01", None, 2400, 512, (0.15, 0.27, 0.27), 1, 1.2),
    "swim_ring": ("lifebuoy", None, 2200, 512, (0.77, 0.25, 0.77), "flat", 1.35),
    "trap_mouse": ("mousetrap", None, 4000, 1024, (0.5, 0.133, 0.9), 0, 1.2),
}
TREES = {"plant": ("b", (0.5, 1.05, 0.5), 0.27, 0.3), "plant_tall": ("a", (0.75, 1.5, 0.75), 0.36, 0.42)}
JARS = {"jar_large": (1.0, (1.0, 0.96, 0.92)), "jar_small": (1.0, (1.2, 1.52, 1.66))}


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def join(things):
    bpy.ops.object.select_all(action="DESELECT")
    for thing in things:
        thing.select_set(True)
    bpy.context.view_layer.objects.active = things[0]
    if len(things) > 1:
        bpy.ops.object.join()
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return things[0]


def export(thing, name, out):
    thing.name = thing.data.name = name
    bpy.ops.object.select_all(action="DESELECT")
    thing.select_set(True)
    bpy.context.view_layer.objects.active = thing
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"{name}.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True, export_image_format="JPEG", export_jpeg_quality=88)


def thing(source, out, name, original, parts, triangles, size, box, turns, most):
    fresh()
    folder = os.path.join(source, original)
    bpy.ops.import_scene.gltf(filepath=os.path.join(folder, f"{original}_1k.gltf"))
    meshes = sorted((found for found in bpy.data.objects if found.type == "MESH" and (parts is None or found.name in parts)), key=lambda found: found.name)
    whole = join(meshes)
    if name == "bottle":
        dark_glass(whole)
    for image in bpy.data.images:
        if image.size[0] > size:
            image.scale(size, size)
    before = sum(len(face.vertices) - 2 for face in whole.data.polygons)
    if before > triangles:
        fewer = whole.modifiers.new("fewer", "DECIMATE")
        fewer.ratio = triangles / before
        fewer.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="fewer")
    whole.data.transform(Matrix.Rotation(math.pi / 2, 4, "X") if turns == "flat" else Matrix.Rotation(turns * math.pi / 2, 4, "Z"))
    corners = numpy.array([vertex.co for vertex in whole.data.vertices])
    low, high = corners.min(0), corners.max(0)
    # Blender counts the height as the third number, the game as the second.
    scale = numpy.array((box[0], box[2], box[1])) / (high - low)
    print(name, original, before, sum(len(face.vertices) - 2 for face in whole.data.polygons), "size", (high - low).round(3), "stretched", (scale / scale.mean()).round(2), "materials", len(whole.data.materials))
    scale = numpy.minimum(scale, scale.min() * most)
    whole.data.transform(Matrix.Diagonal((*scale, 1)) @ Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2])))
    if name == "trap_mouse":
        # The place of a trap is the middle of its box.
        whole.data.transform(Matrix.Translation((0, 0, -0.07)))
    export(whole, name, out)


def dark_glass(bottle):
    """The game does not look through this glass: the wine goes, and the glass gets the dark green that is left to see."""
    names = [made.name for made in bottle.data.materials]
    mesh = bmesh.new()
    mesh.from_mesh(bottle.data)
    bmesh.ops.delete(mesh, geom=[face for face in mesh.faces if "wine_light" in names[face.material_index]], context="FACES")
    mesh.to_mesh(bottle.data)
    paper = {index for index, name in enumerate(names) if "intertwine" in name}
    for corner in {corner for face in bottle.data.polygons if face.material_index in paper for corner in face.vertices}:
        # With fewer triangles the glass would come through the paper.
        vertex = bottle.data.vertices[corner]
        vertex.co += Vector((vertex.normal.x, vertex.normal.y, 0)) * 0.0008
    for made in bottle.data.materials:
        if "glass" in made.name:
            made.node_tree.nodes.clear()
            shader, end = made.node_tree.nodes.new("ShaderNodeBsdfPrincipled"), made.node_tree.nodes.new("ShaderNodeOutputMaterial")
            made.node_tree.links.new(shader.outputs["BSDF"], end.inputs["Surface"])
            shader.inputs["Base Color"].default_value = (0.012, 0.022, 0.012, 1)
            shader.inputs["Roughness"].default_value = 0.12


def fruit(source, out):
    """Real apples in place of the smooth balls in the crate of props_outdoor.py, at the same places."""
    fresh()
    file = os.path.join(out, "crate_fruit.glb")
    bpy.ops.import_scene.gltf(filepath=file)
    crate = join([found for found in bpy.data.objects if found.type == "MESH"])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.00005)
    bpy.ops.mesh.separate(type="LOOSE")
    bpy.ops.object.mode_set(mode="OBJECT")
    boards, places = [], []
    for part in [found for found in bpy.data.objects if found.type == "MESH"]:
        corners = numpy.array([vertex.co for vertex in part.data.vertices])
        size = corners.max(0) - corners.min(0)
        if size.max() < 0.1 and size.min() > 0.06:
            places.append((corners.max(0) + corners.min(0)) / 2)
            bpy.data.objects.remove(part)
        else:
            boards.append(part)
    if not places:
        sys.exit("crate_fruit: no fruit found in the crate")
    crate = join(boards)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, "food_apple_01", "food_apple_01_1k.gltf"))
    apple = join([found for found in bpy.data.objects if found.type == "MESH" and found is not crate])
    bpy.data.images["food_apple_01_diff_1k"].scale(512, 512) if "food_apple_01_diff_1k" in bpy.data.images else None
    fewer = apple.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = 170 / sum(len(face.vertices) - 2 for face in apple.data.polygons)
    bpy.ops.object.modifier_apply(modifier="fewer")
    corners = numpy.array([vertex.co for vertex in apple.data.vertices])
    apple.data.transform(Matrix.Translation(-Vector((corners.max(0) + corners.min(0)) / 2)))
    rng, all_parts = numpy.random.default_rng(3), [crate]
    for place in places:
        copy = apple.copy()
        copy.data = apple.data.copy()
        bpy.context.collection.objects.link(copy)
        lean = Matrix.Rotation(rng.uniform(0, 1.1), 4, Vector((*rng.normal(size=2), 0)).normalized())
        copy.data.transform(Matrix.Translation(Vector(place)) @ lean @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z") @ Matrix.Scale(0.081 * rng.uniform(0.96, 1.05) / max(corners.max(0) - corners.min(0)), 4))
        all_parts.append(copy)
    bpy.data.objects.remove(apple)
    whole = join(all_parts)
    print("crate_fruit", len(places), "apples", sum(len(face.vertices) - 2 for face in whole.data.polygons), whole.dimensions)
    export(whole, "crate_fruit", out)


def pachira(source, out, name, kind, box, pot_high, pot_wide):
    """A money tree in the clay pot, in the box of the prop. The leaves are real faces, so they stay as they are."""
    fresh()
    for original in ("pachira_aquatica_01", "planter_pot_clay"):
        bpy.ops.import_scene.gltf(filepath=os.path.join(source, original, f"{original}_1k.gltf"))
    pot, trunk, leaves = (bpy.data.objects[part] for part in ("planter_pot_clay", f"pachira_aquatica_01_bark_{kind}", f"pachira_aquatica_01_leaves_{kind}"))
    for other in [found for found in bpy.data.objects if found not in (pot, trunk, leaves)]:
        bpy.data.objects.remove(other)
    for image in bpy.data.images:
        if image.size[0] > 512:
            image.scale(512, 512)
    for part, most in ((pot, 900), (trunk, 1300)):
        bpy.context.view_layer.objects.active = part
        count = sum(len(face.vertices) - 2 for face in part.data.polygons)
        if count > most:
            part.modifiers.new("fewer", "DECIMATE").ratio = most / count
            bpy.ops.object.modifier_apply(modifier="fewer")
    root = numpy.array([trunk.matrix_world @ vertex.co for vertex in trunk.data.vertices])
    foot = root[root[:, 2] < 0.05].mean(0)
    tree = join([trunk, leaves])
    corners = numpy.array([vertex.co for vertex in tree.data.vertices])
    low, high = corners.min(0), corners.max(0)
    reach = max(abs(low[:2] - foot[:2]).max(), abs(high[:2] - foot[:2]).max())
    earth = pot_high * 0.86
    size = min((box[1] - earth + 0.03) / high[2], min(box[0], box[2]) / 2 / reach * 1.25)
    tree.data.transform(Matrix.Translation((0, 0, earth - 0.03)) @ Matrix.Scale(size, 4) @ Matrix.Translation((-foot[0], -foot[1], 0)))
    pot = join([pot])
    corners = numpy.array([vertex.co for vertex in pot.data.vertices])
    low, high = corners.min(0), corners.max(0)
    pot.data.transform(Matrix.Diagonal((*(numpy.array((pot_wide, pot_wide, pot_high)) / (high - low)), 1)) @ Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2])))
    bpy.ops.mesh.primitive_circle_add(vertices=20, radius=pot_wide * 0.44, fill_type="NGON", location=(0, 0, earth))
    soil = bpy.context.object
    made = bpy.data.materials.new("soil")
    made.use_nodes = True
    made.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.028, 0.018, 0.012, 1)
    made.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.95
    soil.data.materials.append(made)
    whole = join([pot, tree, soil])
    print(name, "pachira", kind, sum(len(face.vertices) - 2 for face in whole.data.polygons), whole.dimensions)
    export(whole, name, out)


def clay(source, wide=1024, high=512):
    """Color of the scanned clay pot, laid out flat: once around from left to right, from its foot to its rim from bottom to top."""
    fresh()
    folder = os.path.join(source, "planter_pot_clay")
    bpy.ops.import_scene.gltf(filepath=os.path.join(folder, "planter_pot_clay_1k.gltf"))
    pot = join([found for found in bpy.data.objects if found.type == "MESH"])
    grid = bmesh.new()
    grid.from_mesh(pot.data)
    bmesh.ops.triangulate(grid, faces=grid.faces)
    places = grid.loops.layers.uv.active
    grid.faces.ensure_lookup_table()
    tree = BVHTree.FromBMesh(grid)
    corners = numpy.array([vertex.co for vertex in grid.verts])
    low, top = corners.min(0), corners.max(0)
    middle, reach = (low + top) / 2, (top - low).max()
    uv = numpy.zeros((high, wide, 2))
    for row in range(high):
        z = low[2] + (top[2] - low[2]) * (0.06 + 0.66 * (1 - row / high))
        for column in range(wide):
            angle = 2 * math.pi * column / wide
            way = Vector((math.cos(angle), math.sin(angle), 0))
            hit, _, index, _ = tree.ray_cast(Vector((middle[0], middle[1], z)) + way * reach, -way)
            a, b, c = (loop for loop in grid.faces[index].loops)
            p, q, r = (loop.vert.co for loop in (a, b, c))
            area = (q - p).cross(r - p)
            u, v = (r - q).cross(hit - q).dot(area) / area.length_squared, (p - r).cross(hit - r).dot(area) / area.length_squared
            uv[row, column] = a[places].uv * u + b[places].uv * v + c[places].uv * (1 - u - v)
    pictures = []
    for end in ("diff", "arm"):
        image = numpy.asarray(Image.open(os.path.join(folder, "textures", f"planter_pot_clay_{end}_1k.jpg")).convert("RGB"))
        rows, columns = ((1 - uv[..., 1]) * image.shape[0]).astype(int) % image.shape[0], (uv[..., 0] * image.shape[1]).astype(int) % image.shape[1]
        pictures.append(image[rows, columns])
    return pictures


def jar(source, out, name, repeat, tint, pictures):
    fresh()
    file = os.path.join(out, f"{name}.glb")
    bpy.ops.import_scene.gltf(filepath=file)
    whole = join([found for found in bpy.data.objects if found.type == "MESH"])
    corners = numpy.array([vertex.co for vertex in whole.data.vertices])
    tall = corners[:, 2].max()
    layer = whole.data.uv_layers.active.data
    for face in whole.data.polygons:
        angles = [math.atan2(whole.data.vertices[index].co.y, whole.data.vertices[index].co.x) / (2 * math.pi) % 1 for index in face.vertices]
        for index, corner, angle in zip(face.loop_indices, face.vertices, angles):
            if max(angles) - min(angles) > 0.5 and angle < 0.5:
                angle += 1
            layer[index].uv = (angle, whole.data.vertices[corner].co.z / tall * 0.98 + 0.01)
    color = (numpy.asarray(pictures[0], float) * tint).clip(0, 255)
    dark = color.mean(2)
    soft = numpy.asarray(Image.fromarray(dark.astype("uint8")), float) / 255
    # Dark spots of the clay lie a little deeper.
    x, y = (numpy.roll(soft, -1, 1) - numpy.roll(soft, 1, 1)) * 2.2, (numpy.roll(soft, 1, 0) - numpy.roll(soft, -1, 0)) * 2.2
    y[0] = y[-1] = 0
    bumps = numpy.dstack([-x, -y, numpy.ones_like(x)])
    bumps = (bumps / numpy.linalg.norm(bumps, axis=2, keepdims=True) * 0.5 + 0.5) * 255
    with tempfile.TemporaryDirectory() as kept:
        made = bpy.data.materials.new("clay")
        made.use_nodes = True
        nodes, links, shader = made.node_tree.nodes, made.node_tree.links, made.node_tree.nodes["Principled BSDF"]
        for picture, kind in ((color, "color"), (bumps, "normal")):
            path = os.path.join(kept, f"{kind}.png")
            Image.fromarray(picture.astype("uint8")).save(path)
            node = nodes.new("ShaderNodeTexImage")
            node.image = bpy.data.images.load(path)
            node.image.colorspace_settings.name = "sRGB" if kind == "color" else "Non-Color"
            if kind == "color":
                links.new(node.outputs["Color"], shader.inputs["Base Color"])
            else:
                bump = nodes.new("ShaderNodeNormalMap")
                links.new(node.outputs["Color"], bump.inputs["Color"])
                links.new(bump.outputs["Normal"], shader.inputs["Normal"])
        shader.inputs["Roughness"].default_value = 0.88
        whole.data.materials.clear()
        whole.data.materials.append(made)
        print(name, sum(len(face.vertices) - 2 for face in whole.data.polygons), whole.dimensions)
        export(whole, name, out)


def main():
    source, out, wanted = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2]), sys.argv[3:]
    for name, values in THINGS.items():
        if not wanted or name in wanted:
            thing(source, out, name, *values)
    for name, values in TREES.items():
        if not wanted or name in wanted:
            pachira(source, out, name, *values)
    if not wanted or "crate_fruit" in wanted:
        fruit(source, out)
    if not wanted or set(wanted) & set(JARS):
        pictures = clay(source)
        for name, values in JARS.items():
            if not wanted or name in wanted:
                jar(source, out, name, *values, pictures)


if __name__ == "__main__":
    main()
