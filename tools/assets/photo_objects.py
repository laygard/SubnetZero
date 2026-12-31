"""Turns scanned plants and things from Poly Haven (CC0) into small models for the game.

Usage: python -I photo_objects.py <folder with the unpacked models> <mods/base/assets> [names in the game ...]

OBJECTS are only for the eyes and go to "details". PROPS replace the models of props.py and props_more.py in "props": they fill
exactly the box that the prop has for bullets and players, so nothing changes but the look.

Every model of Poly Haven lies in a folder of its own name, as glTF with pictures of 1k. The scans have far more triangles than
a small thing on the ground may cost, so they are reduced. The pictures of plants get the transparency that comes as a file of
its own. The result has one node per variant, with the origin on the ground in the middle.
The covered car needs its pictures of 2k, renamed to 1k.
"""
import math
import os
import sys
import tempfile

import bpy
import bmesh  # only there after bpy
import numpy
from mathutils import Matrix, Vector
from PIL import Image

# Name: (name in the game, triangles per variant, size of the pictures, plant, variants, tint)
OBJECTS = {
    "shrub_03": ("weed_shrub", 600, 512, True, None, (0.7, 0.88, 0.66)),
    "dandelion_01": ("weed_dandelion", 450, 512, True, ("_c_", "_d_", "_e_"), (0.95, 1, 0.95)),
    "nettle_plant": ("weed_nettle", 500, 512, True, ("medium_a", "medium_b", "tall_a", "tall_b"), (1.05, 1.1, 1)),
    "utility_box_01": ("utility_box", 2200, 1024, False, None, None),
    "concrete_road_barrier": ("road_barrier", 1800, 1024, False, None, None),
    "covered_car": ("covered_car", 13000, 2048, False, None, None),
}

# Name in the game: (model, parts or None for all, triangles, size of the pictures, width, height and depth of the prop, axis of a quarter turn, how many on top of each other)
PROPS = {
    "barrel": ("barrel_03", None, 1500, 1024, (0.6, 0.9, 0.6), None, 1),
    "carton": ("cardboard_box_01", None, 2600, 1024, (0.48, 0.34, 0.36), "Z", 1),
    "basket": ("wicker_basket_02", ("wicker_basket_02_base",), 6000, 1024, (0.5, 0.42, 0.5), None, 1),
    "canister": ("metal_jerrycan_green", None, 2600, 1024, (0.36, 0.48, 0.2), None, 1),
    "toolbox": ("metal_toolbox", ("metal_toolbox", "metal_toolbox_lid", "metal_toolbox_handle", "metal_toolbox_handle_latch_l", "metal_toolbox_handle_latch_r"), 2400, 1024, (0.5, 0.26, 0.24), None, 1),
    "tires": ("old_tyre", None, 1100, 1024, (0.68, 0.66, 0.68), "X", 4),
}

# Name in the game: (folder in the packs of 3dmodelscc0, beginning of its pictures, triangles, size of the pictures, box of the prop, quarter turn, part to close: name, hinge, degrees)
PACKED = {
    "cone": ("Traffic_Cone", "Traffic_Cone", 700, 512, (0.4, 0.62, 0.4), None),
    "gas_bottle": ("Gas_Cylinder", "Gas_Cylinder", 1900, 1024, (0.32, 0.72, 0.32), None),
    "extinguisher": ("Fire_Extinguisher", "Fire_extinguisher", 2000, 512, (0.2, 0.57, 0.18), None),
    "sign_stand": ("CautionSign_WetFloor", "Caution_Sign", 420, 512, (0.28, 0.61, 0.3), None),
    "cable_drum": ("CableDrum", "CableDrum", 2000, 1024, (0.48, 0.8, 0.8), "Z"),
    "pallet": ("Wood_Pallet", "Wood_Pallet", 400, 1024, (1.2, 0.15, 0.8), None),
    # Behind the borders of the maps, in the folder "details"
    "dumpster": ("Dumpster", "Dumpster", 3700, 1024, (2.03, 1.37, 1.21), None),
    "cement_mixer": ("Cement_Mixer", "Cement_Mixer", 3000, 1024, None, None),
    "pallet_truck": ("PalletTruck", "PalletTruck", 2600, 1024, None, None),
    "trash_bin": ("Plastic_Trash_Bin", "PlasticTrashBin", 2300, 1024, (0.58, 1.04, 0.7), None, ("Lid", (0, -0.32, 0.53), -20)),
}


def picture(path, size, alpha=None, tint=(1, 1, 1)):
    image = Image.open(path).convert("RGB").resize((size, size), Image.LANCZOS)
    if alpha is None:
        return image
    # 16 bit per pixel, a plain conversion would make everything above 1/256 solid
    mask = Image.fromarray((numpy.asarray(Image.open(alpha), float) / 257).astype("uint8")).resize((size, size), Image.LANCZOS)
    # Behind the edge of a leaf the picture is black. Smaller pictures far away would mix that in, so the color of the leaves is spread.
    color, weight = numpy.asarray(image, float) * tint, (numpy.asarray(mask, float) / 255)[..., None]
    total, share = color * weight, weight
    result, known = total.copy(), weight.copy()
    for step in range(7):
        for axis in (0, 1):
            for way in (-1, 1):
                total = total + numpy.roll(total, way * 2 ** step, axis)
                share = share + numpy.roll(share, way * 2 ** step, axis)
        gap = known < 0.05
        fresh = numpy.where(share > 1e-4, total / numpy.maximum(share, 1e-4), 0)
        result = numpy.where(gap & (share > 1e-4), fresh, result)
        known = numpy.where(gap & (share > 1e-4), 1, known)
        total, share = total / 4, share / 4
    solid = weight >= 0.05
    result = numpy.where(solid, color, result)
    return Image.fromarray(numpy.dstack([result.clip(0, 255), weight[..., 0] * 255]).astype("uint8"), "RGBA")


def material(source, name, size, plant, tint, folder, part=""):
    """part: end of the names of the pictures, for models with more than one set of them."""
    def load(kind, file, data):
        image = bpy.data.images.load(file)
        image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        node = made.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = image
        node.label = kind
        return node

    textures = os.path.join(source, "textures", os.path.basename(source) + part)
    made = bpy.data.materials.new("weeds" if plant else name)
    made.use_nodes = True
    links, shader = made.node_tree.links, made.node_tree.nodes["Principled BSDF"]
    base = os.path.join(folder, name)
    if plant:
        clear = next(file for file in (f"{textures}_alpha_1k.png", f"{textures}_opacity_1k.png") if os.path.exists(file))
        picture(f"{textures}_diff_1k.jpg", size, clear, tint).save(f"{base}.png")
        color = load("color", f"{base}.png", False)
        links.new(color.outputs["Color"], shader.inputs["Base Color"])
        links.new(color.outputs["Alpha"], shader.inputs["Alpha"])
        return made
    for kind, data in (("diff", False), ("nor_gl", True), ("arm", True)):
        if kind == "arm" and not os.path.exists(f"{textures}_arm_1k.jpg"):
            rough = picture(f"{textures}_rough_1k.jpg", size).convert("L")
            Image.merge("RGB", (Image.new("L", rough.size, 255), rough, Image.new("L", rough.size, 0))).save(f"{base}_arm.jpg", quality=90)
        else:
            picture(f"{textures}_{kind}_1k.jpg", size).save(f"{base}_{kind}.jpg", quality=90)
    links.new(load("color", f"{base}_diff.jpg", False).outputs["Color"], shader.inputs["Base Color"])
    split = made.node_tree.nodes.new("ShaderNodeSeparateColor")
    links.new(load("orm", f"{base}_arm.jpg", True).outputs["Color"], split.inputs["Color"])
    links.new(split.outputs["Green"], shader.inputs["Roughness"])
    links.new(split.outputs["Blue"], shader.inputs["Metallic"])
    bump = made.node_tree.nodes.new("ShaderNodeNormalMap")
    links.new(load("normal", f"{base}_nor_gl.jpg", True).outputs["Color"], bump.inputs["Color"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return made


def convert(source, out, name, triangles, size, plant, variants, tint):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    before = os.path.join(source, f"{os.path.basename(source)}_1k.gltf")
    bpy.ops.import_scene.gltf(filepath=before)
    with tempfile.TemporaryDirectory() as folder:
        made = material(source, name, size, plant, tint, folder)
        parts = sorted((thing for thing in bpy.data.objects if thing.type == "MESH"), key=lambda thing: thing.name)
        kept = [part for part in parts if variants is None or any(variant in part.name for variant in variants)]
        for part in parts:
            if part not in kept:
                bpy.data.objects.remove(part)
        if name == "covered_car":
            # Car and wheels are one thing, and each part stays where it is.
            bpy.ops.object.select_all(action="DESELECT")
            for part in kept:
                part.select_set(True)
            bpy.context.view_layer.objects.active = kept[0]
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            bpy.ops.object.join()
            kept = kept[:1]
        for index, part in enumerate(kept):
            part.location = (0, 0, 0)
            part.name = part.data.name = f"{name}_{index + 1}"
            part.data.materials.clear()
            part.data.materials.append(made)
            bpy.context.view_layer.objects.active = part
            count = sum(len(face.vertices) - 2 for face in part.data.polygons)
            if count > triangles:
                fewer = part.modifiers.new("fewer", "DECIMATE")
                fewer.ratio = triangles / count
                fewer.use_collapse_triangulate = True
                bpy.ops.object.modifier_apply(modifier="fewer")
            print(name, part.name, count, len(part.data.polygons), [round(side, 2) for side in part.dimensions])
        bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"{name}.glb"), export_format="GLB", export_yup=True, export_tangents=not plant, export_animations=False)


def convert_prop(source, out, name, original, parts, triangles, size, box, turn, count):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    source = os.path.join(source, original)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, f"{original}_1k.gltf"))
    with tempfile.TemporaryDirectory() as folder:
        made = material(source, name, size, False, None, folder)
        meshes = [thing for thing in bpy.data.objects if thing.type == "MESH" and (parts is None or thing.name in parts)]
        fit(meshes, made, name, original, triangles, box, turn, count, out)


def fit(meshes, made, name, original, triangles, box, turn, count, out):
    """Joins the parts, makes them simpler and fills the box of the prop with them."""
    for mesh in meshes:
        if mesh.name.endswith("_lid"):
            # Scanned open
            mesh.rotation_mode, mesh.rotation_quaternion = "QUATERNION", (1, 0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    for mesh in meshes:
        mesh.select_set(True)
    bpy.context.view_layer.objects.active = whole = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    whole.data.materials.clear()
    whole.data.materials.append(made)
    before = sum(len(face.vertices) - 2 for face in whole.data.polygons)
    if before > triangles:
        fewer = whole.modifiers.new("fewer", "DECIMATE")
        fewer.ratio = triangles / before
        fewer.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="fewer")
    if turn is not None:
        whole.data.transform(Matrix.Rotation(math.pi / 2, 4, turn))
    corners = numpy.array([vertex.co for vertex in whole.data.vertices])
    low, high = corners.min(0), corners.max(0)
    # Blender counts the height as the third number, the game as the second.
    room = numpy.array((box[0], box[2], box[1] / count)) if box else high - low
    scale = room / (high - low)
    print(name, original, before, sum(len(face.vertices) - 2 for face in whole.data.polygons), "stretched", (scale / scale.mean()).round(2))
    fit = Matrix.Diagonal((*scale, 1)) @ Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2]))
    whole.data.transform(fit)
    rng = numpy.random.default_rng(len(name))
    for index in range(1, count):
        other = whole.copy()
        other.data = whole.data.copy()
        bpy.context.collection.objects.link(other)
        other.data.transform(Matrix.Translation((*rng.uniform(-0.012, 0.012, 2), index * room[2])) @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z"))
        other.select_set(True)
    if count > 1:
        bpy.ops.object.join()
    whole.name = whole.data.name = name
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"{name}.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True)


def packed(source, out, name, original, prefix, triangles, size, box, turn, closed=None):
    """A model of the packs of 3dmodelscc0: one FBX file, and pictures that belong to it by their names."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder = next(os.path.join(place, original) for place, folders, _ in os.walk(source) if original in folders)
    bpy.ops.import_scene.fbx(filepath=next(os.path.join(folder, file) for file in sorted(os.listdir(folder)) if file.endswith(".fbx")))

    def load(end, usual=None):
        path = os.path.join(folder, f"{prefix}_{end}.png")
        return Image.open(path).convert("RGB").resize((size, size), Image.LANCZOS) if os.path.exists(path) else usual

    with tempfile.TemporaryDirectory() as temporary:
        flat = Image.new("RGB", (size, size), (128, 128, 255))
        turned = load("Normal_DirectX")
        if turned is not None:
            red, green, blue = turned.split()
            turned = Image.merge("RGB", (red, green.point(lambda value: 255 - value), blue))
        place = os.path.join(temporary, "textures")
        os.mkdir(place)
        load("Base_Color").save(os.path.join(place, f"{name}_diff_1k.jpg"), quality=95)
        (turned or load("Normal", flat)).save(os.path.join(place, f"{name}_nor_gl_1k.jpg"), quality=95)
        rough, metal = load("Roughness", Image.new("RGB", (size, size), (150, 150, 150))), load("Metallic", Image.new("RGB", (size, size)))
        Image.merge("RGB", (Image.new("L", (size, size), 255), rough.split()[1], metal.split()[2])).save(os.path.join(place, f"{name}_arm_1k.jpg"), quality=95)
        # material() looks for a folder with the name of its pictures
        home = os.path.join(temporary, name)
        os.mkdir(home)
        os.rename(place, os.path.join(home, "textures"))
        made = material(home, name, size, False, None, temporary)
        for mesh in [thing for thing in bpy.data.objects if thing.type == "MESH" and thing.name == (closed or ("",))[0]]:
            hinge = Vector(closed[1])
            mesh.matrix_world = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(closed[2]), 4, "X") @ Matrix.Translation(-hinge) @ mesh.matrix_world
        fit([thing for thing in bpy.data.objects if thing.type == "MESH"], made, name, original, triangles, box, turn, 1, out)


def carton_stack(source, out):
    """Three cartons on each other, in the box of the prop: 0.55 m wide, 0.45 m deep and 0.78 m high."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    original = "cardboard_box_01"
    source = os.path.join(source, original)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, f"{original}_1k.gltf"))
    with tempfile.TemporaryDirectory() as folder:
        made = material(source, "carton_stack", 1024, False, None, folder)
        first = [thing for thing in bpy.data.objects if thing.type == "MESH"]
        boxes = []
        for index, (size, place, turn) in enumerate((((0.5, 0.41, 0.32), (0, 0, 0), 2), ((0.42, 0.35, 0.26), (0.03, 0.01, 0.306), 171), ((0.3, 0.26, 0.2), (-0.05, -0.02, 0.554), 16))):
            thing = first[0].copy()
            thing.data = first[0].data.copy()
            bpy.context.collection.objects.link(thing)
            bpy.context.view_layer.objects.active = thing
            bpy.ops.object.select_all(action="DESELECT")
            thing.select_set(True)
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            thing.data.transform(Matrix.Rotation(math.pi / 2, 4, "Z"))
            corners = numpy.array([vertex.co for vertex in thing.data.vertices])
            low, high = corners.min(0), corners.max(0)
            thing.data.transform(Matrix.Translation(place) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Diagonal((*(numpy.array(size) / (high - low)), 1))
                                 @ Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2])))
            boxes.append(thing)
        for thing in first:
            bpy.data.objects.remove(thing)
        fit(boxes, made, "carton_stack", original, 3900, (0.55, 0.78, 0.45), None, 1, out)


def flower_pot(source, out):
    """A clay pot with periwinkle, in the box of the prop flower_pot: 0.44 m wide and 0.56 m high."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for original in ("planter_pot_clay", "periwinkle_plant"):
        bpy.ops.import_scene.gltf(filepath=os.path.join(source, original, f"{original}_1k.gltf"))
    with tempfile.TemporaryDirectory() as folder:
        clay = material(os.path.join(source, "planter_pot_clay"), "clay", 512, False, None, folder)
        leaves = material(os.path.join(source, "periwinkle_plant"), "periwinkle", 512, True, (1, 1, 1), folder)
        soil = bpy.data.materials.new("soil")
        soil.use_nodes = True
        soil.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.028, 0.018, 0.012, 1)
        soil.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.95
        parts = {thing.name: thing for thing in bpy.data.objects if thing.type == "MESH"}

        def fewer(thing, triangles):
            bpy.context.view_layer.objects.active = thing
            thinner = thing.modifiers.new("fewer", "DECIMATE")
            thinner.ratio = triangles / sum(len(face.vertices) - 2 for face in thing.data.polygons)
            bpy.ops.object.modifier_apply(modifier="fewer")

        pot = parts["planter_pot_clay"]
        fewer(pot, 2600)
        wide = 0.38 / max(pot.dimensions.x, pot.dimensions.y)
        pot.data.transform(Matrix.Diagonal((wide, wide, 0.28 / pot.dimensions.z, 1)))
        pot.data.materials.clear()
        pot.data.materials.append(clay)
        bpy.ops.mesh.primitive_circle_add(vertices=20, radius=0.165, fill_type="NGON", location=(0, 0, 0.235))
        earth = bpy.context.object
        earth.data.materials.append(soil)
        kept = [pot, earth]
        rng = numpy.random.default_rng(5)
        for index, number in enumerate((3, 4, 5, 3, 4, 5, 4)):
            plant = parts[f"periwinkle_plant_0{number}_LOD0"]
            if index < 3:
                fewer(plant, 520)
                plant.data.materials.clear()
                plant.data.materials.append(leaves)
                plant.location = (0, 0, 0)
            copy = plant.copy()
            copy.data = plant.data.copy()
            bpy.context.collection.objects.link(copy)
            angle, far = index * 2.4, 0.03 + 0.075 * (index / 6) ** 0.5
            lean = Matrix.Rotation(0.12 + far * 1.2, 4, (-math.sin(angle), math.cos(angle), 0))
            copy.data.transform(Matrix.Translation((math.cos(angle) * far, math.sin(angle) * far, 0.225)) @ lean @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z") @ Matrix.Scale(1.05, 4))
            kept.append(copy)
        for thing in list(bpy.data.objects):
            if thing not in kept:
                bpy.data.objects.remove(thing)
        bpy.ops.object.select_all(action="DESELECT")
        for thing in kept:
            thing.select_set(True)
        bpy.context.view_layer.objects.active = pot
        bpy.ops.object.join()
        pot.name = pot.data.name = "flower_pot"
        corners = numpy.array([vertex.co for vertex in pot.data.vertices])
        print("flower_pot", len(pot.data.polygons), corners.min(0).round(3), corners.max(0).round(3))
        bpy.ops.export_scene.gltf(filepath=os.path.join(out, "flower_pot.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True)


def single(thing):
    """Takes the second of two leaves away that lie back to back. The game draws leaves from both sides."""
    mesh = bmesh.new()
    mesh.from_mesh(thing.data)
    seen, kept = set(), []
    for first in list(mesh.verts):
        if first in seen:
            continue
        seen.add(first)
        island = [first]
        for vertex in island:
            for edge in vertex.link_edges:
                other = edge.other_vert(vertex)
                if other not in seen:
                    seen.add(other)
                    island.append(other)
        middle = numpy.mean([vertex.co for vertex in island], 0)
        if any(numpy.linalg.norm(middle - other) < 0.004 for other in kept):
            bmesh.ops.delete(mesh, geom=island, context="VERTS")
        else:
            kept.append(middle)
    print("leaves", len(kept))
    mesh.to_mesh(thing.data)
    mesh.free()


def plant(source, out):
    """A geranium in a clay pot with a foot, in the box of the prop plant: 0.5 m wide and 1.05 m high."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    name = "potted_plant_01"
    source = os.path.join(source, name)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, f"{name}_1k.gltf"))
    with tempfile.TemporaryDirectory() as folder:
        clay = material(source, "pot", 1024, False, None, folder, "_pot")
        leaves = material(source, "leaves", 1024, True, (1, 1, 1), folder, "_leaves")
        whole = None
        bpy.ops.object.select_all(action="DESELECT")
        for part, triangles in (("pot", 1100), ("pebbles", 700), ("stem", 1000), ("leaves", 5200)):
            thing = bpy.data.objects[f"{name}_{part}"]
            if part == "leaves":
                single(thing)
            bpy.context.view_layer.objects.active = thing
            fewer = thing.modifiers.new("fewer", "DECIMATE")
            fewer.ratio = triangles / sum(len(face.vertices) - 2 for face in thing.data.polygons)
            fewer.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier="fewer")
            thing.data.materials.clear()
            thing.data.materials.append(leaves if part == "leaves" else clay)
            thing.select_set(True)
            whole = whole or thing
        bpy.context.view_layer.objects.active = whole
        bpy.ops.object.join()
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        corners = numpy.array([vertex.co for vertex in whole.data.vertices])
        low, high = corners.min(0), corners.max(0)
        scale = numpy.array((0.5, 0.5, 1.05)) / (high - low)
        print("plant", len(whole.data.polygons), "stretched", (scale / scale.mean()).round(2))
        whole.data.transform(Matrix.Diagonal((*scale, 1)) @ Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2])))
        whole.name = whole.data.name = "plant"
        bpy.ops.export_scene.gltf(filepath=os.path.join(out, "plant.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True)


def main():
    source, out = os.path.abspath(sys.argv[1]), sys.argv[2]
    wanted = sys.argv[3:]
    for original, values in OBJECTS.items():
        if not wanted or values[0] in wanted:
            convert(os.path.join(source, original), os.path.join(out, "details"), *values)
    for name, values in PROPS.items():
        if not wanted or name in wanted:
            convert_prop(source, os.path.join(out, "props"), name, *values)
    for name, values in PACKED.items():
        if not wanted or name in wanted:
            packed(source, os.path.join(out, "details" if name in ("dumpster", "cement_mixer", "pallet_truck") else "props"), name, *values)
    if not wanted or "carton_stack" in wanted:
        carton_stack(source, os.path.join(out, "props"))
    if not wanted or "flower_pot" in wanted:
        flower_pot(source, os.path.join(out, "props"))
    if not wanted or "plant" in wanted:
        plant(source, os.path.join(out, "props"))


main()
