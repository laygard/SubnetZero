"""Machete, axe and crowbar from scanned models of Poly Haven (CC0), in the place and direction of the models of weapons_special.py.

Usage: python -I photo_melee.py <folder with the unpacked models> <folder with the pictures of 2k> <mods/base/assets/weapons> [weapon ...]

The handle is brought to the thickness that a hand of the game closes around. Run grips.py for these weapons afterwards.
"""
import os
import sys

import bpy
from mathutils import Matrix
from PIL import Image

# Weapon: (model, scale along the weapon, across it and through it, way forward, up or down, blade side turned, tip for effects)
MELEE = {
    "machete": ("machete", 0.8, 0.8, 0.68, 0.04, 0.003, False, (0, 0.46, 0)),
    "axe": ("wooden_axe_03", 1, 0.95, 1.15, 0.06, -0.0025, False, (0, 0.4, -0.1)),
    "crowbar": ("crowbar_01", 1.07, 1.15, 1.2, 0.163, 0, True, (0, 0.434, 0.05)),
}


def melee(source, pictures, out, name, original, along, across, through, forward, up, turned, tip):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, original, f"{original}_1k.gltf"))
    weapon = next(found for found in bpy.data.objects if found.type == "MESH")
    bpy.ops.object.select_all(action="DESELECT")
    weapon.select_set(True)
    bpy.context.view_layer.objects.active = weapon
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if name == "crowbar":
        middle = [vertex.co.x for vertex in weapon.data.vertices if abs(vertex.co.z) < 0.15]
        weapon.data.transform(Matrix.Translation((-(min(middle) + max(middle)) / 2, 0, 0)))
    side = -1 if turned else 1
    weapon.data.transform(Matrix(((-side * through, 0, 0, 0), (0, 0, along, forward), (0, side * across, 0, up), (0, 0, 0, 1))))
    weapon.name = weapon.data.name = name
    muzzle = bpy.data.objects.new("muzzle", None)
    muzzle.location = tip
    bpy.context.collection.objects.link(muzzle)
    muzzle.select_set(True)
    corners = [vertex.co for vertex in weapon.data.vertices]
    print(name, sum(len(face.vertices) - 2 for face in weapon.data.polygons), *(f"{min(c[i] for c in corners):.3f}..{max(c[i] for c in corners):.3f}" for i in range(3)))
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"{name}.glb"), export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, use_selection=True)
    for kind, end in (("diffuse", "albedo"), ("nor_gl", "normal"), ("arm", "orm")):
        Image.open(os.path.join(pictures, f"polyhaven-{original}-{kind}-2k.jpg")).convert("RGB").save(os.path.join(out, f"{name}_close_{end}.jpg"), quality=90)


if __name__ == "__main__":
    for name, values in MELEE.items():
        if not sys.argv[4:] or name in sys.argv[4:]:
            melee(os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2]), os.path.abspath(sys.argv[3]), name, *values)
