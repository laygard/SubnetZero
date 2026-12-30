"""The hens of the game, made from "Chicken" by Grab3D (https://grab3d.com/models/animals/chicken/), CC0, a model that was made with AI.

Usage: python -I photo_hen.py <modelle-grab3d-chicken-light.glb> <mods/base/assets/props>
The model has 400,000 triangles and stands still in one piece. Here it gets few triangles, its feathers are baked into pictures, and it is
cut into the parts that CreatureMotion.cs moves by their names: body, head, wing_l, wing_r, leg_l and leg_r. White and black hens are
the same hen with recolored feathers. In Blender the beak points to +y, in the game to -z. The origin lies in the middle.
"""
import os
import sys
import tempfile

import bpy
import bmesh  # only there after bpy
import numpy
from mathutils import Matrix, Vector
from PIL import Image

HIGH, TRIANGLES, SIZE = 0.44, 3600, 1024
# Where the parts turn, measured from the ground
NECK, HIP, SHOULDER = Vector((0, 0.105, 0.3)), Vector((0.05, 0.012, 0.098)), Vector((0.075, 0.055, 0.262))
# From the breast up to the neck
NECK_UP = Vector((0, 0.42, 0.9)).normalized()
# Where the head turns on the neck
NAPE = NECK + NECK_UP * 0.05


def feathers(kind, image):
    """Recolors what is brown. Comb, beak and legs keep their colors."""
    pixels = numpy.asarray(image.convert("RGB"), float) / 255
    if kind == "brown":
        return image
    red, green, blue = pixels[..., 0], pixels[..., 1], pixels[..., 2]
    light = pixels @ (0.3, 0.59, 0.11)
    # Comb and wattles are pink, so blue is at least as strong as green. Beak and legs are light.
    comb = numpy.clip((blue - green) * 12 + 0.6, 0, 1) * numpy.clip((red - 0.45) * 6, 0, 1)
    legs = numpy.clip((light - 0.55) * 9, 0, 1)
    keep = numpy.maximum(comb, legs)[..., None]
    if kind == "white":
        tone = (0.5 + 0.5 * numpy.clip(light / 0.42, 0, 1) ** 0.6)[..., None] * (0.93, 0.9, 0.84)
    else:
        tone = (0.02 + 0.3 * light ** 1.25)[..., None] * (0.95, 0.97, 1.08)
    return Image.fromarray(((pixels * keep + tone * (1 - keep)).clip(0, 1) * 255).astype("uint8"))


def bake(high, low, kind, folder):
    source = high.data.materials[0]
    nodes = source.node_tree.nodes
    shader = nodes["Principled BSDF"]
    node = shader.inputs["Base Color"].links[0].from_node
    path = os.path.join(folder, "source.png")
    if not os.path.exists(path):
        node.image.filepath_raw, node.image.file_format = path, "PNG"
        node.image.save()
    colored = os.path.join(folder, f"source_{kind}.png")
    feathers(kind, Image.open(path)).save(colored)
    glow = nodes.new("ShaderNodeEmission")
    picture = nodes.new("ShaderNodeTexImage")
    picture.image = bpy.data.images.load(colored)
    source.node_tree.links.new(picture.outputs["Color"], glow.inputs["Color"])
    end = next(found for found in nodes if found.type == "OUTPUT_MATERIAL")
    made = bpy.data.materials.new("plumage")
    made.use_nodes = True
    low.data.materials.clear()
    low.data.materials.append(made)
    target = made.node_tree.nodes
    results = {}
    for what in ("EMIT", "NORMAL"):
        source.node_tree.links.new((glow.outputs["Emission"] if what == "EMIT" else shader.outputs["BSDF"]), end.inputs["Surface"])
        image = bpy.data.images.new(what, SIZE, SIZE)
        image.colorspace_settings.name = "sRGB" if what == "EMIT" else "Non-Color"
        found = target.new("ShaderNodeTexImage")
        found.image = image
        target.active = found
        bpy.ops.object.select_all(action="DESELECT")
        high.select_set(True)
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type=what, use_selected_to_active=True, cage_extrusion=0.006, max_ray_distance=0.02, margin=8)
        file = os.path.join(folder, f"{kind}_{what}.png")
        image.filepath_raw, image.file_format = file, "PNG"
        image.save()
        results[what] = found
    links, shader = made.node_tree.links, target["Principled BSDF"]
    links.new(results["EMIT"].outputs["Color"], shader.inputs["Base Color"])
    bump = target.new("ShaderNodeNormalMap")
    links.new(results["NORMAL"].outputs["Color"], bump.inputs["Color"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    shader.inputs["Roughness"].default_value = 0.72
    source.node_tree.nodes.remove(glow)
    source.node_tree.nodes.remove(picture)


def part(low, name, pivot, planes, inside=None, closed=True, grow=0.0, dome=0.0):
    """What of the hen lies in front of all planes (point, direction), with its origin where it turns."""
    mesh = bmesh.new()
    mesh.from_mesh(low.data)
    for point, way in planes:
        cut = bmesh.ops.bisect_plane(mesh, geom=[*mesh.verts, *mesh.edges, *mesh.faces], plane_co=point, plane_no=way, clear_inner=True)
        if closed:
            edges = [edge for edge in cut["geom_cut"] if isinstance(edge, bmesh.types.BMEdge)]
            made = bmesh.ops.holes_fill(mesh, edges=edges, sides=0)["faces"]
            if made:
                # The end bulges out, so it still fills the gap when the other part turns. One feather color is enough for it.
                layer = mesh.loops.layers.uv.active
                beside = next(face for edge in edges for face in edge.link_faces if face not in made)
                place = sum((loop[layer].uv for loop in beside.loops), Vector((0, 0))) / len(beside.loops)
                made = bmesh.ops.triangulate(mesh, faces=made)["faces"] if len(made) > 1 else made
                domes = bmesh.ops.poke(mesh, faces=made, offset=dome)["faces"]
                for face in domes:
                    face.smooth = True
                    for loop in face.loops:
                        loop[layer].uv = place
    if inside is not None:
        # Without the feathers of the belly that hang as low as the hip
        bmesh.ops.delete(mesh, geom=[face for face in mesh.faces if not inside(face)], context="FACES")
    if grow:
        for vertex in mesh.verts:
            vertex.co += vertex.normal * grow
    data = bpy.data.meshes.new(name)
    mesh.to_mesh(data)
    data.materials.append(low.data.materials[0])
    data.transform(Matrix.Translation(-pivot))
    made = bpy.data.objects.new(name, data)
    made.location = pivot - Vector((0, 0, HIGH / 2))
    bpy.context.collection.objects.link(made)
    return made


def main():
    file, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    bpy.ops.import_scene.gltf(filepath=file)
    high = next(found for found in bpy.data.objects if found.type == "MESH")
    bpy.context.view_layer.objects.active = high
    high.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    tall = max(vertex.co.z for vertex in high.data.vertices)
    high.data.transform(Matrix.Rotation(numpy.pi, 4, "Z") @ Matrix.Scale(HIGH / tall, 4))
    low = high.copy()
    low.data = high.data.copy()
    bpy.context.collection.objects.link(low)
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.00002)
    bpy.ops.object.mode_set(mode="OBJECT")
    if low.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    # The surface of the model is torn into thousands of pieces. A closed skin around it can be made simpler without holes.
    low.data.remesh_voxel_size = 0.0021
    bpy.ops.object.voxel_remesh()
    fewer = low.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = TRIANGLES / len(low.data.polygons) / 2
    bpy.ops.object.modifier_apply(modifier="fewer")
    bpy.ops.object.shade_smooth()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    up, side = Vector((0, 0, 1)), Vector((1, 0, 0))
    with tempfile.TemporaryDirectory() as folder:
        for kind in ("brown", "white", "black"):
            bake(high, low, kind, folder)
            # The parts overlap a little, so no gap opens while they turn.
            parts = [part(low, "body", Vector((0, 0, HIGH / 2)), [(Vector((0, 0, 0.088)), up), (NECK + NECK_UP * 0.012, -NECK_UP)], dome=0.022),
                     part(low, "neck", NECK, [(NECK - NECK_UP * 0.022, NECK_UP), (Vector((0, 0.02, 0)), Vector((0, 1, 0))), (NAPE + NECK_UP * 0.008, -NECK_UP)], grow=0.0015, dome=0.016),
                     part(low, "head", NAPE, [(NAPE - NECK_UP * 0.014, NECK_UP), (Vector((0, 0.02, 0)), Vector((0, 1, 0)))], grow=0.0025, dome=0.012)]
            for name, sign in (("l", -1), ("r", 1)):
                hip, shoulder = (Vector((point.x * sign, point.y, point.z)) for point in (HIP, SHOULDER))
                parts.append(part(low, f"leg_{name}", hip, [(Vector((0, 0, 0.1)), -up), (Vector(), side * sign)], inside=lambda face, hip=hip: (middle := face.calc_center_median()).z < 0.055 or (middle.xy - hip.xy).length < 0.024))
                # The hen has no wings of its own that could open. What covers its sides is doubled.
                parts.append(part(low, f"wing_{name}", shoulder, [(Vector((0.05 * sign, 0, 0)), side * sign), (Vector((0, 0, 0.165)), up), (Vector((0, 0, 0.272)), -up), (Vector((0, -0.12, 0)), Vector((0, 1, 0))), (Vector((0, 0.075, 0)), Vector((0, -1, 0)))], closed=False, grow=0.0025))
            parts[0].data.materials[0].use_backface_culling = False
            bpy.ops.object.select_all(action="DESELECT")
            for found in parts:
                found.select_set(True)
            bpy.context.view_layer.objects.active = parts[0]
            print(f"chicken_{kind}", {found.name: sum(len(face.vertices) - 2 for face in found.data.polygons) for found in parts})
            bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"chicken_{kind}.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True, export_image_format="JPEG", export_jpeg_quality=88)
            for found in parts:
                bpy.data.objects.remove(found)


main()
