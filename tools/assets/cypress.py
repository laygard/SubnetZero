"""Model of an Italian cypress for photo_far_trees.py: a slim flame of thousands of small upright sprays. No free scan of one was found.

Usage: python -I cypress.py <model.glb> [seed]  (with bpy)
"""
import math
import sys

import numpy as np

# Height and radius as shares of the whole
OUTLINE = ((0.0, 0.35), (0.04, 0.7), (0.14, 0.95), (0.32, 1.0), (0.55, 0.86), (0.76, 0.56), (0.9, 0.27), (1.0, 0.02))
HIGH, WIDE = 10.0, 0.95


def build(path, seed=5):
    import bpy
    rng = np.random.default_rng(seed)
    levels, radii = zip(*OUTLINE)
    # Boughs grow steeply along the stem. Each is a bundle of sprays, dark gaps stay between them.
    boughs, points, faces, tones = 620, [], [], []
    share = rng.random(boughs) ** 1.15
    turn = np.arange(boughs) * 2.39996 + rng.normal(0, 0.3, boughs)
    for s, t in zip(share, turn):
        reach = np.interp(s, levels, radii) * WIDE * rng.uniform(0.72, 1.1)
        long = HIGH * rng.uniform(0.07, 0.15) * (1.15 - 0.6 * s)
        out = np.array((math.cos(t), math.sin(t), 0))
        root = out * reach * 0.78 + (0, 0, 0.35 + s * (HIGH - 0.6))
        tone = rng.uniform(0.62, 1.15)
        for _ in range(46):
            u = rng.random()
            place = root + out * (reach * 0.22 * math.sin(u * math.pi)) + (0, 0, long * u) + rng.normal(0, 0.075 * (1.15 - u), 3)
            way = np.array((0, 0, 1.0)) + out * rng.uniform(-0.1, 0.5) + rng.normal(0, 0.22, 3)
            way /= np.linalg.norm(way)
            face = out + rng.normal(0, 0.6, 3)
            side = np.cross(way, face)
            side /= np.linalg.norm(side)
            size, first = rng.uniform(0.1, 0.24), len(points)
            points += [place, place + way * size * 0.5 + side * size * 0.17, place + way * size, place + way * size * 0.5 - side * size * 0.17]
            faces.append((first, first + 1, first + 2, first + 3))
            tones.append(tone * rng.uniform(0.75, 1.2))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    data = bpy.data.meshes.new("cypress")
    # The stem, and a dark core that no light comes through
    rings = [(0, 0.13), (0.5, 0.11)] + [(0.35 + s * (HIGH - 0.8), max(r * WIDE * 0.62, 0.02)) for s, r in OUTLINE]
    first, sides = len(points), 14
    for z, r in rings:
        points += [np.array((math.cos(k * 2 * math.pi / sides) * r, math.sin(k * 2 * math.pi / sides) * r, z)) for k in range(sides)]
    leaves = len(faces)
    for i in range(len(rings) - 1):
        faces += [(first + i * sides + k, first + i * sides + (k + 1) % sides, first + (i + 1) * sides + (k + 1) % sides, first + (i + 1) * sides + k) for k in range(sides)]
    data.from_pydata([tuple(p) for p in points], [], faces)
    # Few steps of brightness, each a material of its own: the pictures only know colors of materials.
    steps = 7
    marks = np.clip(((np.array(tones) - 0.45) / 0.95 * steps).astype(int), 0, steps - 1)
    for k in range(steps):
        stuff = bpy.data.materials.new(f"leaf_{k}")
        stuff.use_nodes = True
        light = 0.45 + 0.95 * (k + 0.5) / steps
        stuff.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.075 * light, 0.105 * light, 0.028 * light, 1)
        data.materials.append(stuff)
    for name, color in (("core", (0.02, 0.03, 0.008, 1)), ("bark", (0.09, 0.07, 0.055, 1))):
        stuff = bpy.data.materials.new(name)
        stuff.use_nodes = True
        stuff.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = color
        data.materials.append(stuff)
    for polygon in data.polygons:
        polygon.material_index = marks[polygon.index] if polygon.index < leaves else steps + (polygon.index < leaves + sides)
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("cypress", data))
    bpy.ops.export_scene.gltf(filepath=path)


if __name__ == "__main__":
    build(sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 5)
