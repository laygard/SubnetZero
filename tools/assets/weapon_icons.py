"""Silhouettes of the weapons for the menus: python3.13 weapon_icons.py <mod folder>

Writes a white picture next to every model of a weapon, with the barrel to the right. Weapons without such a picture still work,
the game photographs them when they are needed, which takes a moment.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

WIDTH, HEIGHT = 384, 144
# From the side nobody would recognize it.
FROM_ABOVE = ("crossbow",)
FROM_FRONT = ("shield",)


def photograph(model, target):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=model)
    scene = bpy.context.scene
    # What one looks through is a hole in the silhouette, and nothing is damaged.
    meshes = [item for item in scene.objects if item.type == "MESH" and item.name != "window" and not item.name.startswith("damage_")]
    for item in [item for item in scene.objects if item.type == "MESH" and item not in meshes]:
        bpy.data.objects.remove(item)
    points = np.array([item.matrix_world @ Vector(corner) for item in meshes for corner in item.bound_box])
    low, high = points.min(axis=0), points.max(axis=0)
    white = bpy.data.materials.new("white")
    white.use_nodes = True
    nodes = white.node_tree.nodes
    light = nodes.new("ShaderNodeEmission")
    white.node_tree.links.new(light.outputs[0], next(node for node in nodes if node.type == "OUTPUT_MATERIAL").inputs[0])
    for item in meshes:
        item.data.materials.clear()
        item.data.materials.append(white)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = max(high[1] - low[1], (high[2] - low[2]) * WIDTH / HEIGHT) * 1.03
    middle = (low + high) / 2
    # From the right side: the barrel points to +Y.
    camera.location = (high[0] + 5, middle[1], middle[2])
    camera.rotation_euler = (math.radians(90), 0, math.radians(90))
    if os.path.basename(model).startswith(FROM_ABOVE):
        camera.data.ortho_scale = max(high[1] - low[1], (high[0] - low[0]) * WIDTH / HEIGHT) * 1.03
        camera.location = (middle[0], middle[1], high[2] + 5)
        camera.rotation_euler = (0, 0, math.radians(90))
    if os.path.basename(model).startswith(FROM_FRONT):
        camera.data.ortho_scale = max(high[0] - low[0], (high[2] - low[2]) * WIDTH / HEIGHT) * 1.03
        camera.location = (middle[0], high[1] + 5, middle[2])
        camera.rotation_euler = (math.radians(90), 0, math.radians(180))
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = WIDTH, HEIGHT
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = target
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    bpy.ops.render.render(write_still=True)
    from PIL import Image
    alpha = Image.open(target).getchannel("A")
    alpha = alpha.crop(alpha.getbbox())
    white_picture = Image.new("L", alpha.size, 255)
    Image.merge("LA", (white_picture, alpha)).convert("RGBA").save(target, optimize=True)


def main():
    folder = os.path.abspath(sys.argv[1])
    for name in sorted(os.listdir(os.path.join(folder, "weapons"))):
        with open(os.path.join(folder, "weapons", name), encoding="utf-8") as text:
            weapons = json.load(text)
        for weapon in weapons if isinstance(weapons, list) else [weapons]:
            model = os.path.join(folder, weapon["model"])
            photograph(model, os.path.splitext(model)[0] + ".png")


if __name__ == "__main__":
    main()
