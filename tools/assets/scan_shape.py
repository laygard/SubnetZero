"""Takes the bare shape of a scanned model of Poly Haven (CC0), so that a map can build it from its own materials.

Usage: python -I scan_shape.py <model.gltf> <triangles> <output.npz>
Writes points and triangles. The lowest point is at 0, the middle above the origin and the longer side is 2 m, y is up.
"""
import sys

import bpy
import numpy as np


def main():
    source, triangles, target = sys.argv[1], int(sys.argv[2]), sys.argv[3]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=source)
    thing = next(found for found in bpy.data.objects if found.type == "MESH")
    bpy.context.view_layer.objects.active = thing
    thing.select_set(True)
    weld = thing.modifiers.new("weld", "WELD")
    weld.merge_threshold = 0.001
    bpy.ops.object.modifier_apply(modifier="weld")
    fewer = thing.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = triangles / sum(len(face.vertices) - 2 for face in thing.data.polygons)
    fewer.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="fewer")
    points = np.array([thing.matrix_world @ corner.co for corner in thing.data.vertices])[:, (0, 2, 1)] * (1, 1, -1)
    faces = np.array([face.vertices for face in thing.data.polygons])
    low, high = points.min(0), points.max(0)
    points = (points - ((low[0] + high[0]) / 2, low[1], (low[2] + high[2]) / 2)) * 2 / max(high[0] - low[0], high[2] - low[2])
    np.savez_compressed(target, points=points.astype(np.float32), faces=faces.astype(np.uint16))
    print(target, len(points), len(faces), points.min(0), points.max(0))


if __name__ == "__main__":
    main()
