"""Builds the flags of Capture the Flag: one on its pole, a smaller one for the back of a player, and the stand that stays at home.

Usage: python props_flags.py <output folder> [--preview folder]
The material "cloth" waves in the game and takes the color of the team like the material "team", see src/Game/FlagCloth.cs.
The picture of the cloth is only a mask: white parts stay white. Its first texture coordinate is 0 at the pole and 1 at the loose end.
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import moved, surfaces, turned  # noqa: E402

HIGH = 2.4  # of the standing flag, its origin lies in the middle


def materials():
    return surfaces() | {
        "team": surface("team", (0.82, 0.82, 0.82), 0.5, 0.0, 0.5, (0.45, 0.45, 0.45), bump=0.0002, bump_scale=250),
        "gold": surface("gold", (0.6, 0.38, 0.08), 0.3, 1.0, 0.4, (0.8, 0.6, 0.25)),
        "stone": surface("stone", (0.2, 0.21, 0.22), 0.85, 0.0, 0.8, (0.38, 0.38, 0.38), bump=0.0008, bump_scale=120),
    }


def mask(width=768, height=512):
    """A ring with a stroke through it, the zero of the game, between two stripes. Threads and a hem give it some life."""
    y, x = np.mgrid[0:height, 0:width].astype(float)
    x, y = (x - width * 0.52) / height, (y - height / 2) / height
    around = np.hypot(x / 0.78, y)
    soft = lambda value: np.clip(value * height / 1.5 + 0.5, 0, 1)
    white = np.maximum(soft(0.045 - np.abs(around - 0.235)), soft(0.03 - np.abs(x * 0.8 - y * -0.6)) * soft(0.2 - around))
    white = np.maximum(white, soft(0.016 - np.abs(np.abs(y) - 0.385)))
    return np.clip(white, 0, 1)[::-1]


def cloth(name, wide, high, columns=28, rows=12):
    """Upright in the plane x-z with the pole at x = 0. The game bends it, here it only sags a little."""
    mesh = bpy.data.meshes.new(name)
    points, faces, coordinates = [], [], []
    for j in range(rows + 1):
        for i in range(columns + 1):
            u, v = i / columns, j / rows
            points.append((u * wide, 0, (v - 0.5) * high - 0.05 * high * u * u))
            coordinates.append((u, v))
    for j in range(rows):
        for i in range(columns):
            a = j * (columns + 1) + i
            faces.append((a, a + 1, a + columns + 2, a + columns + 1))
    mesh.from_pydata(points, [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        layer.data[loop.index].uv = coordinates[loop.vertex_index]
    mesh.shade_smooth()
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    material = bpy.data.materials.new("cloth")
    material.use_nodes = True
    material.use_backface_culling = False
    nodes, links = material.node_tree.nodes, material.node_tree.links
    picture = nodes.new("ShaderNodeTexImage")
    pixels = np.ones((512, 768, 4), dtype=np.float32)
    pixels[..., :3] = mask()[..., None]
    picture.image = bpy.data.images.new("flag_mask", 768, 512)
    picture.image.pixels.foreach_set(pixels.ravel())
    picture.image.pack()
    links.new(picture.outputs[0], nodes["Principled BSDF"].inputs["Base Color"])
    nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
    mesh.materials.append(material)
    return item


def finish(name, parts, cloths, folder, pictures, look, distance):
    item = join(parts)
    item.name = name
    bake(item, name, 512)
    # The bake gives all other materials new names, so the cloth comes afterwards.
    for build in cloths:
        build().parent = item
    print(name, triangles(item), "triangles", flush=True)
    export(os.path.join(folder, f"{name}.glb"))
    if pictures:
        preview(os.path.join(pictures, f"{name}.png"), look, distance, (0.5, 1.0, 0.25))


def pole(m, low, high, radius):
    return [turned([(low, radius), (high - 0.07, radius)], m["steel"], sides=20, bevel=0.002),
            turned([(high - 0.075, radius * 1.5), (high - 0.055, radius * 1.5), (high - 0.05, radius)], m["gold"], sides=24, bevel=0.002),
            turned([(high - 0.056 + 0.056 * (1 - math.cos(t)) / 2, max(0.0005, 0.032 * math.sin(t))) for t in [k * math.pi / 14 for k in range(15)]], m["gold"], sides=24)]


def flag(m, folder, pictures):
    parts = moved(pole(m, 0.06, HIGH, 0.019), Matrix.Translation((0, 0, -HIGH / 2)))
    # A spike for the ground, so that a dropped flag can stick somewhere.
    parts += moved([turned([(0, 0.002), (0.09, 0.019)], m["steel"], sides=20)], Matrix.Translation((0, 0, -HIGH / 2)))
    parts += moved([turned([(0.95, 0.024), (1.2, 0.024)], m["rubber"], sides=20, bevel=0.003)], Matrix.Translation((0, 0, -HIGH / 2)))
    middle = HIGH / 2 - 0.1 - 0.36
    for z in (middle - 0.33, middle, middle + 0.33):
        parts.append(moved([turned([(-0.012, 0.024), (0.012, 0.024)], m["gold"], sides=20, bevel=0.002)], Matrix.Translation((0, 0, z))))

    def sheet():
        item = cloth("flag_cloth", 1.08, 0.72)
        item.location = (0.02, 0, middle)
        return item

    finish("flag", parts, [sheet], folder, pictures, (0.3, 0, 0.1), 5.2)


def flag_carried(m, folder, pictures):
    """The origin is the breast bone. In Blender the front looks towards +y, so the back is at -y."""
    lean = Matrix.Translation((0.05, -0.2, 0.0)) @ Matrix.Rotation(math.radians(7), 4, "X") @ Matrix.Rotation(math.radians(6), 4, "Y")
    parts = moved(pole(m, -0.42, 1.12, 0.015), lean)
    parts += moved([turned([(-0.44, 0.024), (-0.2, 0.024)], m["rubber"], sides=20, bevel=0.003), turned([(0.06, 0.022), (0.1, 0.022)], m["rubber"], sides=20, bevel=0.003)], lean)

    def sheet():
        item = cloth("flag_cloth", 0.84, 0.56, 24, 10)
        item.matrix_world = lean @ Matrix.Translation((0, 0, 0.74)) @ Matrix.Rotation(math.radians(-62), 4, "Z") @ Matrix.Translation((0.016, 0, 0))
        return item

    finish("flag_carried", parts, [sheet], folder, pictures, (0.1, -0.2, 0.4), 3.6)


def flag_stand(m, folder, pictures):
    parts = [turned([(0, 0.44), (0.05, 0.44), (0.075, 0.415), (0.075, 0.0)], m["stone"], sides=64, bevel=0.004),
             turned([(0.074, 0.4), (0.084, 0.395), (0.084, 0.31), (0.074, 0.305)], m["team"], sides=64, hole=0.3, bevel=0.002),
             turned([(0.075, 0.13), (0.1, 0.12), (0.13, 0.05), (0.2, 0.036), (0.2, 0.021)], m["metal"], sides=32, hole=0.02, bevel=0.002)]
    for i in range(6):
        parts += moved([turned([(0.075, 0.018), (0.088, 0.016), (0.088, 0.0)], m["steel"], 0.22, 0, sides=12, bevel=0.002)], Matrix.Rotation(math.radians(60 * i), 4, "Z"))
    finish("flag_stand", moved(parts, Matrix.Translation((0, 0, -0.1))), [], folder, pictures, (0, 0, 0), 2)


if __name__ == "__main__":
    arguments = sys.argv[1:]
    target = os.path.abspath(arguments[0])
    images = os.path.abspath(arguments[arguments.index("--preview") + 1]) if "--preview" in arguments else None
    for build in (flag, flag_carried, flag_stand):
        reset()
        build(materials(), target, images)
