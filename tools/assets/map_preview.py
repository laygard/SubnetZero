"""Renders pictures of a map model with the materials of the game, for a look at it without the engine.

Usage: python map_preview.py <mod folder> <map.glb> <output folder> [samples] [sun=height,yaw] <name=x,y,z:x,y,z> ...
Every view has the position of the camera and the point it looks at, in the coordinates of the game.
The light is only similar to that of the game.
"""
import json
import math
import os
import sys

import bpy  # isort: skip
import numpy as np
from mathutils import Vector


def place(text):
    x, y, z = (float(v) for v in text.split(","))
    return Vector((x, -z, y))


def project(mesh, meters):
    """Texture coordinates as the game projects them: from outside, along the axis the surface faces most."""
    count = len(mesh.loops)
    vertices, normals = np.empty(count, np.int32), np.empty(len(mesh.polygons) * 3, np.float32)
    points = np.empty(len(mesh.vertices) * 3, np.float32)
    mesh.loops.foreach_get("vertex_index", vertices)
    mesh.polygons.foreach_get("normal", normals)
    mesh.vertices.foreach_get("co", points)
    slots = np.empty(len(mesh.polygons), np.int32)
    mesh.polygons.foreach_get("material_index", slots)
    scale = np.array([meters.get(slot, 0) for slot in range(max(slots) + 1)])[slots].repeat(3)
    points = points.reshape(-1, 3)[vertices]
    axis = np.abs(normals.reshape(-1, 3)).argmax(1).repeat(3)
    u = np.where(axis == 0, points[:, 1], points[:, 0])
    v = np.where(axis == 2, points[:, 1], points[:, 2])
    layer = mesh.uv_layers.get("game") or mesh.uv_layers.new(name="game")
    layer.data.foreach_set("uv", (np.stack([u, v], 1) / np.maximum(scale, 0.01)[:, None]).ravel().astype(np.float32))


def surface(material, info, folder):
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    shader, output = nodes.new("ShaderNodeBsdfPrincipled"), nodes.new("ShaderNodeOutputMaterial")
    links.new(shader.outputs[0], output.inputs[0])
    value = [int(info.get("color", "#ffffff")[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    paint = nodes.new("ShaderNodeMix")
    paint.data_type, paint.blend_type = "RGBA", "MULTIPLY"
    paint.inputs[0].default_value = 1
    paint.inputs[7].default_value = (*(v ** 2.2 for v in value), 1)
    vertex = nodes.new("ShaderNodeVertexColor")
    links.new(vertex.outputs[0], paint.inputs[6])
    links.new(paint.outputs[2], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = info.get("roughness", 0.9)
    shader.inputs["Metallic"].default_value = info.get("metallic", 0)
    place = nodes.new("ShaderNodeUVMap")
    place.uv_map = "game"

    def image(kind):
        node = nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(os.path.join(folder, info[kind]), check_existing=True)
        if kind != "albedo":
            node.image.colorspace_settings.name = "Non-Color"
        links.new(place.outputs[0], node.inputs[0])
        return node.outputs[0]

    if "albedo" in info:
        both = nodes.new("ShaderNodeMix")
        both.data_type, both.blend_type = "RGBA", "MULTIPLY"
        both.inputs[0].default_value = 1
        links.new(image("albedo"), both.inputs[6])
        links.new(paint.outputs[2], both.inputs[7])
        links.new(both.outputs[2], shader.inputs["Base Color"])
    if "orm" in info:
        split = nodes.new("ShaderNodeSeparateColor")
        links.new(image("orm"), split.inputs[0])
        links.new(split.outputs[1], shader.inputs["Roughness"])
        links.new(split.outputs[2], shader.inputs["Metallic"])
    if "normal" in info:
        turn = nodes.new("ShaderNodeNormalMap")
        turn.uv_map = "game"
        links.new(image("normal"), turn.inputs["Color"])
        links.new(turn.outputs[0], shader.inputs["Normal"])


def shine_through(material):
    """Leaves let half of the light through, like in the game."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = next((node for node in nodes if node.type == "BSDF_PRINCIPLED"), None)
    if shader is None:
        return
    targets, both, back = [link.to_socket for link in shader.outputs[0].links], nodes.new("ShaderNodeMixShader"), nodes.new("ShaderNodeBsdfTranslucent")
    color = shader.inputs["Base Color"]
    if color.links:
        links.new(color.links[0].from_socket, back.inputs[0])
    links.new(shader.outputs[0], both.inputs[1])
    links.new(back.outputs[0], both.inputs[2])
    if shader.inputs["Alpha"].links:
        clear, cut = nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeMixShader")
        links.new(shader.inputs["Alpha"].links[0].from_socket, cut.inputs[0])
        links.new(clear.outputs[0], cut.inputs[1])
        links.new(both.outputs[0], cut.inputs[2])
        for link in list(shader.inputs["Alpha"].links):
            links.remove(link)
        both = cut
    for target in targets:
        links.new(both.outputs[0], target)


def hide_backs(material):
    """The game does not draw the back of a surface unless its material is double sided, so the pictures must not show it either."""
    if not material.use_nodes or not material.use_backface_culling:
        return
    nodes, links = material.node_tree.nodes, material.node_tree.links
    output = next((node for node in nodes if node.type == "OUTPUT_MATERIAL"), None)
    if output is None or not output.inputs[0].links:
        return
    front, both = output.inputs[0].links[0].from_socket, nodes.new("ShaderNodeMixShader")
    links.new(nodes.new("ShaderNodeNewGeometry").outputs["Backfacing"], both.inputs[0])
    links.new(front, both.inputs[1])
    links.new(nodes.new("ShaderNodeBsdfTransparent").outputs[0], both.inputs[2])
    links.new(both.outputs[0], output.inputs[0])


def furnish(folder, name):
    """Puts the loose decoration and the fixed details of a map into the picture."""
    with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
        data = json.load(file)
    pieces = [(f"assets/props/{piece['type'].split(':')[1]}.glb", "", piece) for piece in data.get("decor", [])]
    pieces += [(piece["model"], piece.get("part", ""), piece) for piece in data.get("details", [])]
    kinds = {}
    for kind, part, piece in pieces:
        if not os.path.exists(os.path.join(folder, kind)):
            continue
        if kind not in kinds:
            before = set(bpy.data.objects)
            bpy.ops.import_scene.gltf(filepath=os.path.abspath(os.path.join(folder, kind)))
            kinds[kind] = [item for item in bpy.data.objects if item not in before and item.type == "MESH"]
            for item in kinds[kind]:
                item.data.transform(item.matrix_world)
                item.parent, item.hide_render = None, True
                item.matrix_world.identity()
        x, y, z = piece["position"]
        for item in kinds[kind]:
            if part and item.name.split(".")[0] != part:
                continue
            copy = bpy.data.objects.new(kind, item.data)
            copy.scale = [piece.get("scale", 1)] * 3
            copy.location, copy.rotation_euler = (x, -z, y), (0, 0, math.radians(piece.get("yaw", 0)))
            bpy.context.scene.collection.objects.link(copy)


def lamps(folder, name):
    """The lamps in rooms, which belong to the light of the map and not to its model."""
    with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
        places = json.load(file).get("light", {}).get("lamps", [])
    for number, lamp in enumerate(places):
        x, y, z = lamp["position"]
        light = bpy.data.objects.new(f"lamp {number}", bpy.data.lights.new(f"lamp {number}", "POINT"))
        light.location, light.data.energy, light.data.color, light.data.shadow_soft_size = (x, -z, y), 60 * lamp.get("energy", 1), [(int(lamp.get("color", "#ffdcae")[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5)], 0.12
        bpy.context.scene.collection.objects.link(light)


def main():
    folder, model, target = sys.argv[1:4]
    samples = int(sys.argv[4]) if sys.argv[4].isdigit() else 24
    views = [v for v in sys.argv[4:] if "=" in v and not v.startswith("sun=")]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(model))
    known = {}
    for name in os.listdir(os.path.join(folder, "materials")):
        with open(os.path.join(folder, "materials", name), encoding="utf-8") as file:
            info = json.load(file)
        known[info["id"]] = info
    for material in bpy.data.materials:
        if material.name in known:
            surface(material, known[material.name], folder)
    for material in bpy.data.materials:
        if material.name in ("leaves", "fronds"):
            shine_through(material)
        else:
            hide_backs(material)
    for item in bpy.data.objects:
        if item.type == "MESH":
            item.data.transform(item.matrix_world)
            item.matrix_world.identity()
            project(item.data, {i: known.get(slot.material.name, {}).get("meters", 1) for i, slot in enumerate(item.material_slots)})

    if "decor" in sys.argv[4:]:
        furnish(folder, os.path.splitext(os.path.basename(model))[0])
        lamps(folder, os.path.splitext(os.path.basename(model))[0])
    scene = bpy.context.scene
    scene.render.engine, scene.cycles.device, scene.cycles.samples = "CYCLES", "CPU", samples
    scene.cycles.use_denoising, scene.cycles.max_bounces, scene.cycles.transparent_max_bounces = True, 3, 12
    scene.cycles.use_adaptive_sampling = True
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.image_settings.file_format, scene.render.image_settings.quality = "JPEG", 90
    scene.view_settings.view_transform, scene.view_settings.look = "AgX", "AgX - Medium High Contrast"
    scene.view_settings.exposure = 0.35
    scene.render.use_persistent_data = True
    world = scene.world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    nodes, links = world.node_tree.nodes, world.node_tree.links
    ramp, split, way = nodes.new("ShaderNodeValToRGB"), nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeTexCoord")
    links.new(way.outputs["Generated"], split.inputs[0])
    links.new(split.outputs[2], ramp.inputs[0])
    links.new(ramp.outputs[0], nodes["Background"].inputs[0])
    ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (0.62, 0.70, 0.80, 1), (0.13, 0.27, 0.55, 1)
    ramp.color_ramp.elements[1].position = 0.7
    nodes["Background"].inputs[1].default_value = 1.0
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.data.color = 4.2, 0.009, (1, 0.93, 0.82)
    # Every map has its own sun. The game turns it by (-height, yaw) degrees.
    height, yaw = next(([float(v) for v in text[4:].split(",")] for text in sys.argv[4:] if text.startswith("sun=")), (43, -37))
    a, b = math.radians(-height), math.radians(yaw)
    ray = Vector((-math.sin(b) * math.cos(a), math.cos(b) * math.cos(a), math.sin(a)))
    sun.rotation_euler = ray.to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.sensor_fit, camera.data.angle, camera.data.clip_end = "HORIZONTAL", math.radians(95), 1000
    scene.collection.objects.link(camera)
    scene.camera = camera
    for view in views:
        name, points = view.split("=")
        start, end = (place(p) for p in points.split(":"))
        camera.location, camera.rotation_euler = start, (end - start).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(os.path.abspath(target), f"{name}.jpg")
        bpy.ops.render.render(write_still=True)
        print(scene.render.filepath, flush=True)


if __name__ == "__main__":
    main()
