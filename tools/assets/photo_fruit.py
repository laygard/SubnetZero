"""Bowls of scanned fruit for the market stalls, made from models of Poly Haven (CC0): food_apple_01,
food_pomegranate_01, food_lime_01, food_pears_asian_01, lemon and wooden_bowl_01.

Usage: python -I photo_fruit.py <folder with the unpacked models> <mods/base/assets/details>
Everything goes into fruit_bowls.glb, a map picks one bowl with "part" in its "details". The origin is below the middle of the bowl.
Oranges are the scanned lemon in another color and shape.
"""
import math
import os
import sys

import bpy
import numpy
from mathutils import Matrix, Vector

RADIUS, HIGH, TRIANGLES, BOWL_TRIANGLES = 0.205, 0.095, 190, 420
# Part: (model, length of a fruit, how much of its length it keeps, color of the ripe skin or None, fruit in the layers from below)
BOWLS = {
    "bowl_apple": ("food_apple_01", 0.083, 1.0, None, (7, 4)),
    "bowl_pomegranate": ("food_pomegranate_01", 0.095, 1.0, None, (6, 3)),
    "bowl_lemon": ("lemon", 0.092, 1.0, None, (8, 5)),
    "bowl_lime": ("food_lime_01", 0.068, 1.0, None, (10, 6, 2)),
    "bowl_orange": ("lemon", 0.08, 0.0, (0.80, 0.24, 0.02), (7, 4)),
    "bowl_pear": ("food_pears_asian_01", 0.09, 1.0, None, (6, 3)),
}


def load(source, name, size, most):
    before = set(bpy.data.objects), set(bpy.data.images)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, name, f"{name}_1k.gltf"))
    new = [found for found in bpy.data.objects if found not in before[0]]
    meshes = [found for found in new if found.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    meshes[0].select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for other in new:
        if other != meshes[0]:
            bpy.data.objects.remove(other)
    for image in set(bpy.data.images) - before[1]:
        image.scale(size, size)
    thing = meshes[0]
    # Welded at the borders of the picture, else gaps open there
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.00005)
    bpy.ops.object.mode_set(mode="OBJECT")
    if thing.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    fewer = thing.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = min(1, most / sum(len(face.vertices) - 2 for face in thing.data.polygons))
    bpy.ops.object.modifier_apply(modifier="fewer")
    return thing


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


def main():
    source, out = sys.argv[1:3]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bowl = load(source, "wooden_bowl_01", 512, BOWL_TRIANGLES)
    low, up = corners(bowl).min(0), corners(bowl).max(0)
    bowl.data.transform(Matrix.Diagonal((*(numpy.array((2 * RADIUS, 2 * RADIUS, HIGH)) / (up - low)), 1)) @ Matrix.Translation((*(-(low + up)[:2] / 2), -low[2])))
    fruit = {name: load(source, name, 512, TRIANGLES) for name in sorted({kind[0] for kind in BOWLS.values()})}
    made = []
    for number, (part, (name, long, shape, color, layers)) in enumerate(BOWLS.items()):
        rng = numpy.random.default_rng(number + 4)
        one = fruit[name].copy()
        one.data = fruit[name].data.copy()
        bpy.context.collection.objects.link(one)
        places = corners(one)
        places -= (places.max(0) + places.min(0)) / 2
        places *= long / (places.max(0) - places.min(0)).max()
        if shape < 1:
            ball = places / numpy.linalg.norm(places, axis=1)[:, None] * long / 2
            places = places * shape + ball * (1 - shape)
        one.data.vertices.foreach_set("co", places.astype("f").ravel())
        if color:
            repaint(one, color)
        size = numpy.sort(places.max(0) - places.min(0))
        thick, group = float(size[:2].mean()), [bowl.copy()]
        group[0].data = bowl.data.copy()
        bpy.context.collection.objects.link(group[0])
        for layer, count in enumerate(layers):
            # The lowest lie against the wall of the bowl, the next in the gaps between them.
            around = (RADIUS * 0.8 - thick * 0.5) if layer == 0 else thick * (1.12 if count > 5 else 0.95 if count > 3 else 0.62 if count > 2 else 0.5)
            for i in range(count + (count > 3)):
                middle = i == count
                turn = i * 2 * math.pi / count + layer * 0.5 + rng.uniform(-0.07, 0.07)
                far = 0 if middle else around
                spot = Vector((math.cos(turn) * far, math.sin(turn) * far, 0.018 + thick / 2 + (0.022 if layer == 0 and not middle else 0) + layer * thick * 0.74 + rng.uniform(-0.003, 0.003)))
                copy = one.copy()
                copy.data = one.data.copy()
                bpy.context.collection.objects.link(copy)
                lean = Matrix.Rotation(rng.uniform(0, 0.9), 4, Vector((*rng.normal(size=2), 0)).normalized())
                copy.data.transform(Matrix.Translation(spot) @ lean @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z") @ Matrix.Scale(rng.uniform(0.93, 1.05), 4))
                group.append(copy)
        bpy.data.objects.remove(one)
        bpy.ops.object.select_all(action="DESELECT")
        for found in group:
            found.select_set(True)
        bpy.context.view_layer.objects.active = group[0]
        bpy.ops.object.join()
        whole = group[0]
        whole.name = whole.data.name = part
        whole.data.polygons.foreach_set("use_smooth", [True] * len(whole.data.polygons))
        print(part, sum(len(face.vertices) - 2 for face in whole.data.polygons), [round(value, 3) for value in whole.dimensions])
        made.append(whole)
    bpy.ops.object.select_all(action="DESELECT")
    for whole in made:
        whole.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, "fruit_bowls.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True, export_image_format="JPEG", export_jpeg_quality=88)


if __name__ == "__main__":
    main()
