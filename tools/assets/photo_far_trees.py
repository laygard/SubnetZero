"""Pictures of real trees from eight sides, for the trees on the hills around a map. See FarTrees.cs.

Usage: python -I photo_far_trees.py render <model.gltf> <folder> <name> [x]  (with bpy, once for every tree)
       blender -b -P photo_far_trees.py -- render ...  does the same
       x: middle of the tree to take, if several of them stand side by side in the model
       python photo_far_trees.py sheet <folder> <output folder> <name> ...  (one row for every tree, needs the program ktx)
       python photo_far_trees.py add <folder> <output folder> <name> ...  keeps the rows of the sheet that is there and puts more below them
The game has: island_tree_01, island_tree_02, two pines and the cypress of cypress.py.
A tree of a million triangles is too much for a hill with hundreds of them, and from 70 m away nobody can tell it from a picture.
The sheet holds color with outline, and the directions of the leaves as seen from the side the picture was taken from.
"""
import math
import os
import sys

VIEWS = 8
CELL = 256
# The camera looks down a little, as one does from the walls of most maps.
ABOVE = math.radians(8)


def render(model, folder, name, only=None):
    import bpy
    import mathutils
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=model)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if only is None:
        meshes = [max(meshes, key=lambda o: len(o.data.polygons))]
    else:
        def center(thing):
            return sum((thing.matrix_world @ mathutils.Vector(c)).x for c in thing.bound_box) / 8
        for thing in [o for o in meshes if abs(center(o) - float(only)) > 3.5]:
            meshes.remove(thing)
            bpy.data.objects.remove(thing)
        print("takes", [(o.name, len(o.data.polygons), round(center(o), 2)) for o in meshes], flush=True)
    corners = [o.matrix_world @ o.data.vertices[i].co for o in meshes for i in range(0, len(o.data.vertices), max(7, len(o.data.vertices) // 200000))]
    middle = [(min(c[i] for c in corners) + max(c[i] for c in corners)) / 2 for i in range(2)]
    wide = 2 * max(math.hypot(c.x - middle[0], c.y - middle[1]) for c in corners)
    high = max(c.z for c in corners)
    side = max(wide, high) * 1.04
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "CPU", 24, False
    scene.cycles.transparent_max_bounces = 24
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = CELL * 2
    scene.view_settings.view_transform = "Raw"
    scene.render.image_settings.file_format, scene.render.image_settings.color_depth, scene.render.image_settings.color_mode = "PNG", "16", "RGBA"
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", side
    scene.collection.objects.link(camera)
    scene.camera = camera
    lamps = []
    for stuff in {slot.material.name: slot.material for o in meshes for slot in o.material_slots}.values():
        tree_nodes = stuff.node_tree
        nodes, links = tree_nodes.nodes, tree_nodes.links
        shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        output = next(n for n in nodes if n.type == "OUTPUT_MATERIAL")
        lamp, clear, mix = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeMixShader")
        alpha = shader.inputs["Alpha"]
        if alpha.links:
            links.new(alpha.links[0].from_socket, mix.inputs[0])
        else:
            mix.inputs[0].default_value = 1
        links.new(clear.outputs[0], mix.inputs[1])
        links.new(lamp.outputs[0], mix.inputs[2])
        links.new(mix.outputs[0], output.inputs["Surface"])
        color = shader.inputs["Base Color"]
        shade, place, half = nodes.new("ShaderNodeAmbientOcclusion"), nodes.new("ShaderNodeNewGeometry"), nodes.new("ShaderNodeVectorMath")
        shade.inputs["Distance"].default_value = side * 0.12
        half.operation = "MULTIPLY_ADD"
        half.inputs[1].default_value = half.inputs[2].default_value = (0.5, 0.5, 0.5)
        links.new(place.outputs["Normal"], half.inputs[0])
        plain = nodes.new("ShaderNodeRGB")
        plain.outputs[0].default_value = color.default_value
        lamps.append((links, lamp, {"color": color.links[0].from_socket if color.links else plain.outputs[0], "shade": shade.outputs["AO"], "normal": half.outputs[0]}))
    os.makedirs(folder, exist_ok=True)
    for kind in ("color", "shade", "normal"):
        # Eight bits are enough for colors as on the screen, but not for dark ones in linear light.
        scene.view_settings.view_transform = "Standard" if kind == "color" else "Raw"
        for links, lamp, sources in lamps:
            links.new(sources[kind], lamp.inputs[0])
        for view in range(VIEWS):
            turn = 2 * math.pi * view / VIEWS
            # At turn 0 one looks along the way that is -z in the game, which is +y here.
            camera.location = (middle[0] + math.sin(turn) * 50 * math.cos(ABOVE), middle[1] - math.cos(turn) * 50 * math.cos(ABOVE), side / 2 + 50 * math.sin(ABOVE))
            camera.rotation_euler = (math.pi / 2 - ABOVE, 0, turn)
            scene.render.filepath = os.path.join(folder, f"{name}_{kind}_{view}.png")
            bpy.ops.render.render(write_still=True)
    print(name, "side", side, "high", high)


def read_sheet(path):
    """Largest picture of a .ktx2 file in the format BC7, 0 to 1. Needs the packages texture2ddecoder and zstandard."""
    import struct

    import numpy as np
    import texture2ddecoder
    import zstandard
    with open(path, "rb") as file:
        data = file.read()
    wide, high = struct.unpack_from("<2I", data, 20)
    start, size, whole = struct.unpack_from("<3Q", data, 80)
    blocks = zstandard.ZstdDecompressor().decompress(data[start:start + size], max_output_size=whole)
    return np.frombuffer(texture2ddecoder.decode_bc7(blocks, wide, high), np.uint8).reshape(high, wide, 4)[..., [2, 1, 0, 3]] / 255


def add(folder, target, *names):
    sheet(folder, target, *names, old=[read_sheet(os.path.join(target, f"far_trees_{kind}.ktx2")) for kind in ("albedo", "normal")])


def sheet(folder, target, *names, old=None):
    import tempfile

    import numpy as np
    from PIL import Image

    from photo_leaves import spread
    from photo_textures import encode, to_linear, to_srgb

    LUMA = np.array((0.2126, 0.7152, 0.0722))
    # What the map usually multiplies with, and what color wood shall have then
    TINT, WOOD = np.array((0.107, 0.156, 0.048)), np.array((0.085, 0.068, 0.05))

    def half(layer):
        return layer.reshape(CELL, 2, CELL, 2, -1).mean((1, 3))

    colors, more = ([old[0]], [old[1][..., :3]]) if old else ([], [])
    for name in names:
        views = []
        for view in range(VIEWS):
            color, shade, normal = (np.asarray(Image.open(os.path.join(folder, f"{name}_{kind}_{view}.png")).convert("RGBA"), float) / 255 for kind in ("color", "shade", "normal"))
            views.append((to_linear(color[..., :3]), color[..., 3], shade[..., 0], normal[..., :3] * 2 - 1))
        # The map brings the color of the leaves, the picture says how single ones differ from it. Wood stays brown.
        paints = []
        # Needles are closer to the brown of wood than leaves.
        needles = name.startswith(("pine", "cypress"))
        soft, least = (0.4, 0.8) if needles else (1.2, 0.95)
        green = [np.clip((c[..., 1] / np.maximum(c[..., 2], 1e-4) - 1.6) / soft, 0, 1) * (c[..., 1] > c[..., 0] * least) for c, *_ in views]
        usual = np.array((1.0, 0.96, 0.44) if needles else (1.0, 1.18, 0.22))
        usual /= usual @ LUMA
        light = [c @ LUMA for c, *_ in views]
        leaf, wood = (sum((bright * share * (alpha > 0.9)).sum() for bright, share, (_, alpha, *_) in zip(light, shares, views)) / sum((share * (alpha > 0.9)).sum() for share, (_, alpha, *_) in zip(shares, views))
                      for shares in (green, [1 - g for g in green]))
        for bright, share, (color, *_) in zip(light, green, views):
            hue = color / np.maximum(bright, 1e-4)[..., None]
            leaves = np.clip(bright / leaf, 0.3, 1.9)[..., None] * np.clip(1 + 0.3 * (hue / usual - 1), 0.7, 1.4)
            paints.append(leaves * share[..., None] + np.clip(bright / wood, 0.3, 2.0)[..., None] * WOOD / TINT * (1 - share[..., None]))
        print(name, "leaves", round(leaf, 3), "wood", round(wood, 3))
        row = [[], []]
        for view, (color, alpha, shade, normal) in enumerate(views):
            turn = 2 * math.pi * view / VIEWS
            # From the axes of Blender to those of the picture: right, up, to the eye
            right, eye = np.array((math.cos(turn), math.sin(turn), 0)), np.array((math.sin(turn), -math.cos(turn), 0))
            seen = np.dstack([normal @ right, normal[..., 2], normal @ eye])
            seen *= np.where(seen[..., 2:] < 0, -1, 1)
            # A crown is lit as a whole, single leaves only bring some life into it.
            z, x = np.mgrid[0:CELL * 2, 0:CELL * 2] / (CELL * 2.0)
            solid = alpha > 0.5
            low, high, left, wide = z[solid].min(), z[solid].max(), x[solid].min(), x[solid].max()
            ball = np.dstack([(x - (left + wide) / 2) / (wide - left) * 2, ((low + (high - low) * 0.42) - z) / (high - low) * 2, np.full_like(x, 0.55)])
            ball /= np.linalg.norm(ball, axis=2, keepdims=True)
            bent = seen * 0.7 + ball
            bent /= np.linalg.norm(bent, axis=2, keepdims=True)
            weight = half(alpha)[..., 0]
            # The scan ends in a disc of earth.
            weight[-5:] = 0
            # Everything counts as much as it covers, and what is empty gets the color of its neighbours.
            def cover(layer):
                return spread(half(layer * alpha[..., None]) / np.maximum(weight, 1e-4)[..., None], weight)
            paint = np.clip(cover(paints[view]) / 2, 0, 1)
            row[0].append(np.dstack([to_srgb(paint), weight]))
            row[1].append(np.clip(np.dstack([cover(bent)[..., :2] * 0.5 + 0.5, cover(np.dstack([shade] * 3))[..., 0]]), 0, 1))
        colors.append(np.hstack(row[0]))
        more.append(np.hstack(row[1]))
    os.makedirs(target, exist_ok=True)
    with tempfile.TemporaryDirectory() as work:
        encode(np.vstack(colors), os.path.join(target, "far_trees_albedo.ktx2"), True, work)
        encode(np.vstack(more), os.path.join(target, "far_trees_normal.ktx2"), False, work)
    Image.fromarray((np.vstack(colors) * 255).astype(np.uint8)).save(os.path.join(folder, "sheet.png"))


if __name__ == "__main__":
    # Inside of the program Blender everything of its own stands before the two lines.
    words = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    {"render": render, "sheet": sheet, "add": add}[words[0]](*words[1:])
