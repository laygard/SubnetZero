"""Silhouettes of the weapons for the menus: python3.13 weapon_icons.py <mod folder> [names of models]

Writes a white picture next to every model of a weapon, with the barrel to the right. Thin gaps separate its parts, so that a
magazine, a drum or a slide can be told apart. Run it again after every change of a model. Weapons without such a picture still
work, the game photographs them when they are needed, which takes a moment and shows only the outline.

The shield has a picture of its own from shield.py and the claws of the infected one drawn by hand, both are left out here.
"""
import json
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image
from scipy import ndimage

WIDTH, HEIGHT = 384, 144
# Everything is measured in a picture this much bigger, which also smooths the edges.
BIG = 4
# From the side nobody would recognize them.
FROM_ABOVE = ("crossbow",)
FROM_BEHIND = ("grenade_sticky",)
DRAWN_ELSEWHERE = ("shield", "zombie_claws")
# One in each hand.
TWICE = ("pistol_dual",)
# Its bow and strings would be too thin to see.
BOLDER = {"crossbow": 0.9}
# Sizes in pixels of the finished picture.
GAP = 1.7
SMALLEST_PART = 45
STEP = 1.1
CREASE = math.cos(math.radians(38))


def view_of(name):
    """Rotation of the camera, looking at a model whose barrel points to +Y."""
    if name.startswith(FROM_ABOVE):
        return Matrix.Rotation(math.radians(90), 3, "Z")
    if name.startswith(FROM_BEHIND):
        return Matrix.Rotation(math.radians(90), 3, "X")
    return Matrix.Rotation(math.radians(90), 3, "Z") @ Matrix.Rotation(math.radians(90), 3, "X")


def measuring(name, number):
    """A material that shows the direction of the surface as a color, or its number and place."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    tree = material.node_tree
    tree.nodes.clear()
    out, light = tree.nodes.new("ShaderNodeOutputMaterial"), tree.nodes.new("ShaderNodeEmission")
    place = tree.nodes.new("ShaderNodeNewGeometry")
    tree.links.new(light.outputs[0], out.inputs[0])
    if number is None:
        tree.links.new(place.outputs["True Normal"], light.inputs[0])
    else:
        camera, join = tree.nodes.new("ShaderNodeCameraData"), tree.nodes.new("ShaderNodeCombineColor")
        tree.links.new(camera.outputs["View Z Depth"], join.inputs[0])
        join.inputs[1].default_value = number
        tree.links.new(join.outputs[0], light.inputs[0])
    return material


def render(scene, folder, name):
    scene.render.filepath = os.path.join(folder, name)
    bpy.ops.render.render(write_still=True)
    picture = bpy.data.images.load(scene.render.filepath)
    pixels = np.empty(len(picture.pixels), np.float32)
    picture.pixels.foreach_get(pixels)
    return pixels.reshape(picture.size[1], picture.size[0], 4)[::-1]


def measure(model):
    """Depth in pixels, number of the material, direction and outline of a model."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=model)
    scene = bpy.context.scene
    meshes = [item for item in scene.objects if item.type == "MESH"]
    turn = view_of(os.path.basename(model))
    points = np.array([turn.transposed() @ (item.matrix_world @ vertex.co) for item in meshes for vertex in item.data.vertices])
    low, high = points.min(axis=0), points.max(axis=0)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = max(high[0] - low[0], (high[1] - low[1]) * WIDTH / HEIGHT) * 1.03
    middle = (low + high) / 2
    camera.matrix_world = Matrix.Translation(turn @ Vector((middle[0], middle[1], high[2] + 1))) @ turn.to_4x4()
    camera.data.clip_end = 100
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    scene.cycles.use_denoising = False
    scene.cycles.filter_width = 0.01
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = WIDTH * BIG, HEIGHT * BIG
    scene.view_settings.view_transform = "Raw"
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "32"
    numbers = {}
    slots = [(slot, numbers.setdefault(slot.material.name if slot.material else "", len(numbers) + 1)) for item in meshes for slot in item.material_slots]
    with tempfile.TemporaryDirectory() as folder:
        shown = {number: measuring(f"place {number}", number) for number in numbers.values()}
        for slot, number in slots:
            slot.material = shown[number]
        place = render(scene, folder, "place.exr")
        direction = measuring("direction", None)
        for slot, _ in slots:
            slot.material = direction
        normal = render(scene, folder, "normal.exr")[..., :3]
    pixel = camera.data.ortho_scale / WIDTH
    return place[..., 0] / pixel, np.rint(place[..., 1]), normal, place[..., 3] > 0.5


def parts_of(depth, material, normal, solid):
    """Numbers the parts one can tell apart. Whatever is too small belongs to its neighbor."""
    edge = np.zeros(solid.shape, bool)
    for axis in (0, 1):
        for way in (1, -1):
            beside = [np.roll(values, way, axis) for values in (depth, material, normal, solid)]
            both = solid & beside[3]
            edge |= both & ((np.abs(depth - beside[0]) > STEP) | (material != beside[1]) | ((normal * beside[2]).sum(axis=2) < CREASE))
    parts, count = ndimage.label(solid & ~edge)
    sizes = np.bincount(parts.ravel(), minlength=count + 1)
    keep = sizes >= SMALLEST_PART * BIG * BIG
    keep[0] = False
    if not keep.any():
        return solid.astype(int)
    parts[~keep[parts]] = 0
    nearest = ndimage.distance_transform_edt(parts == 0, return_distances=False, return_indices=True)
    return np.where(solid, parts[tuple(nearest)], 0)


def twice(solid):
    """A second one behind the first, a bit further to the right and higher."""
    rows, columns = np.nonzero(solid)
    one = solid[rows.min():rows.max() + 1, columns.min():columns.max() + 1]
    right, up = int(one.shape[1] * 0.42), int(one.shape[0] * 0.2)
    front = np.zeros((one.shape[0] + up, one.shape[1] + right), bool)
    behind = front.copy()
    front[up:, :one.shape[1]] = one
    behind[:one.shape[0], right:] = one
    # The outline without the gaps between the parts, or the one behind would shine through.
    outline = ndimage.binary_closing(np.pad(front, 2 * BIG), iterations=2 * BIG)[2 * BIG:-2 * BIG, 2 * BIG:-2 * BIG]
    both = front | (behind & (ndimage.distance_transform_edt(~outline) > 1.5 * GAP * BIG))
    shrunk = min(1, solid.shape[0] / both.shape[0])
    picture = Image.fromarray((both * 255).astype(np.uint8)).resize((round(both.shape[1] * shrunk), round(both.shape[0] * shrunk)), Image.LANCZOS)
    canvas = Image.new("L", (solid.shape[1], solid.shape[0]))
    canvas.paste(picture)
    return np.array(canvas) > 127


def photograph(model, target):
    depth, material, normal, solid = measure(model)
    bolder = BOLDER.get(os.path.splitext(os.path.basename(model))[0], 0)
    parts = parts_of(depth, material, normal, solid)
    border = np.zeros(solid.shape, bool)
    for axis in (0, 1):
        beside = np.roll(parts, 1, axis)
        border |= (parts != beside) & (parts > 0) & (beside > 0)
    if border.any():
        solid = solid & (ndimage.distance_transform_edt(~border) > GAP * BIG / 2)
    if bolder:
        solid = ndimage.distance_transform_edt(~solid) <= bolder * BIG
    if os.path.basename(model).startswith(TWICE):
        solid = twice(solid)
    alpha = Image.fromarray((solid * 255).astype(np.uint8)).resize((WIDTH, HEIGHT), Image.BOX)
    alpha = alpha.crop(alpha.getbbox())
    Image.merge("LA", (Image.new("L", alpha.size, 255), alpha)).convert("RGBA").save(target, optimize=True)


def main():
    folder = os.path.abspath(sys.argv[1])
    wanted = sys.argv[2:]
    for name in sorted(os.listdir(os.path.join(folder, "weapons"))):
        with open(os.path.join(folder, "weapons", name), encoding="utf-8") as text:
            weapons = json.load(text)
        for weapon in weapons if isinstance(weapons, list) else [weapons]:
            model = os.path.join(folder, weapon["model"])
            short = os.path.splitext(os.path.basename(model))[0]
            if short in DRAWN_ELSEWHERE or wanted and short not in wanted:
                continue
            photograph(model, os.path.splitext(model)[0] + ".png")


if __name__ == "__main__":
    main()
