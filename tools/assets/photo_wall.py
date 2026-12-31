"""Things on walls from scanned models of Poly Haven (CC0): air conditioners, a hose, cameras, lanterns, shutters and more.

Usage: python -I photo_wall.py <folder with the unpacked models> <mods/base>
In the folder every model lies in a folder of its own name. Writes assets/rooms/wall_things.glb, fittings.py hangs the parts up.
As in fittings.glb the wall is the plane z = 0, the front looks to -Z and the origin is in the middle of the lower edge.
"""
import math
import os
import sys

import bpy
import numpy
from mathutils import Matrix

# Name in the game: (model, its parts, triangles, size of the pictures, scale, lies on its back and has to be put up)
THINGS = {
    "aircon": ("exterior_aircon_unit", ("exterior_aircon_unit",), 4200, 512, 1.0, False),
    "hose": ("garden_hose_wall_mounted_01", None, 3600, 512, 1.0, False),
    "sconce": ("industrial_wall_sconce", None, 2600, 512, 1.0, False),
    "aid_box": ("medical_box", None, 1500, 512, 0.8, True),
    "breakers": ("power_box_01", ("power_box_01_box",), 3000, 512, 1.0, False),
    "camera": ("security_camera_01", None, 2800, 256, 1.0, False),
    "lantern": ("street_lamp_02", None, 4000, 512, 0.75, False),
    "shutter": ("rollershutter_window_01", ("rollershutter_window_01",), 700, 512, 1.0, False),
    "shutter_painted": ("rollershutter_window_01", ("rollershutter_window_01_graffiti",), 700, 512, 1.0, False),
    "mirror": ("ornate_mirror_01", None, 2600, 512, 1.3, False),
    "darts": ("dartboard", None, 1200, 512, 1.0, False),
}


def close(made):
    """No see-through grilles and panes: what is behind them becomes a dark color in the picture. It is cheaper, and in shadow the game draws see-through things too dark."""
    shader = made.node_tree.nodes.get("Principled BSDF")
    links = shader.inputs["Alpha"].links
    if not links:
        return
    entry = links[0].from_node
    while entry.type != "TEX_IMAGE":
        entry = next(put for put in entry.inputs if put.links).links[0].from_node
    pixels = numpy.array(entry.image.pixels[:]).reshape(-1, 4)
    share = pixels[:, 3:] if entry.image.channels == 4 else pixels[:, :1]
    pixels[:, :3] = pixels[:, :3] * share + 0.045 * (1 - share)
    pixels[:, 3] = 1
    solid = bpy.data.images.new(f"{made.name}_solid", *entry.image.size)
    solid.pixels = pixels.ravel()
    solid.pack()
    made.node_tree.links.remove(links[0])
    shader.inputs["Alpha"].default_value = 1
    shader.inputs["Base Color"].links[0].from_node.image = solid


def thing(source, name, original, parts, triangles, size, scale, lies):
    before = set(bpy.data.objects)
    images, materials = set(bpy.data.images), set(bpy.data.materials)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, original, f"{original}_1k.gltf"))
    new = [found for found in bpy.data.objects if found not in before]
    meshes = sorted((found for found in new if found.type == "MESH" and (parts is None or found.name.split(".")[0] in parts)), key=lambda found: found.name)
    bpy.ops.object.select_all(action="DESELECT")
    for found in meshes:
        found.select_set(True)
    bpy.context.view_layer.objects.active = whole = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for found in new:
        if found not in meshes:
            bpy.data.objects.remove(found)
    for image in set(bpy.data.images) - images:
        if image.size[0] > size:
            image.scale(size, size)
    for made in sorted(set(bpy.data.materials) - materials, key=lambda made: made.name):
        made.name = f"{name}_{made.name}"
        close(made)
    count = sum(len(face.vertices) - 2 for face in whole.data.polygons)
    if count > triangles:
        fewer = whole.modifiers.new("fewer", "DECIMATE")
        fewer.ratio, fewer.use_collapse_triangulate = triangles / count, True
        bpy.ops.object.modifier_apply(modifier="fewer")
    if lies:
        whole.data.transform(Matrix.Rotation(math.pi, 4, "Y") @ Matrix.Rotation(math.pi / 2, 4, "X"))
    # Poly Haven's front looks to -Y in Blender, that is +Z in the game.
    whole.data.transform(Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(scale, 4))
    corners = numpy.array([vertex.co for vertex in whole.data.vertices])
    low, high = corners.min(0), corners.max(0)
    whole.data.transform(Matrix.Translation((-(low[0] + high[0]) / 2, -low[1], -low[2])))
    whole.name = whole.data.name = name
    print(name, count, sum(len(face.vertices) - 2 for face in whole.data.polygons), (high - low).round(2), "materials", len(whole.data.materials))


def main():
    source, base = (os.path.abspath(path) for path in sys.argv[1:3])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, values in THINGS.items():
        thing(source, name, *values)
    path = os.path.join(base, "assets", "rooms", "wall_things.glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, export_image_format="JPEG", export_jpeg_quality=86)
    print(os.path.getsize(path) // 1024, "KB")


if __name__ == "__main__":
    main()
