"""Builds loose decoration for the maps in the snow.

Usage: python props_winter.py <output folder> [--preview folder] [object ...]
The origin is on the ground in the middle. In Blender the front looks towards +Y.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import main  # noqa: E402
from props_more import more_surfaces  # noqa: E402


def winter_surfaces():
    return more_surfaces() | {
        "ash": surface("ash", (0.5, 0.3, 0.13), 0.55, 0.0, 0.5, (0.6, 0.4, 0.2), ((0.3, 0.16, 0.07), 26.0, 0.08), bump=0.0008, bump_scale=140),
        "runner": surface("runner", (0.09, 0.09, 0.1), 0.42, 0.85, 0.5, (0.3, 0.17, 0.1), bump=0.0004, bump_scale=240),
    }


def sled(m):
    """Wooden toboggan. The shape is "Toboggan" by Teh_Bucket (CC0), see ASSETS.md."""
    shape = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "shapes", "toboggan.npz"))
    mesh = bpy.data.meshes.new("sled")
    mesh.from_pydata(shape["points"].tolist(), [], shape["faces"].tolist())
    for material in (m["ash"], m["runner"]):
        mesh.materials.append(material)
    for face, iron in zip(mesh.polygons, shape["iron"]):
        face.material_index = int(iron)
    item = bpy.data.objects.new("sled", mesh)
    bpy.context.collection.objects.link(item)
    return [item]


BUILDERS = (sled,)

if __name__ == "__main__":
    main(BUILDERS, winter_surfaces)
