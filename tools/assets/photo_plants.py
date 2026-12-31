"""Small wild plants, stones and full palm crowns for the maps. Tufts, flowers and stones are scans of Poly Haven (CC0), palms are built here.

Usage: python -I photo_plants.py <folder with the unpacked models> <folder mods/base>

Every file in assets/plants holds several parts of one kind with one picture. wild_plants.py puts them on the maps.
The roots are at y = 0. Plants with a picture have the material "weeds", palms "fronds" (see Foliage.cs).
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from PIL import Image, ImageFilter

# File: (model, parts, triangles for each, picture, color it gets, how grey it is first)
PLANTS = {
    "tuft": ("grass_medium_02", "abcde", 420, 512, (0.95, 1.0, 0.8), 0.1),
    "straw": ("grass_medium_02", "bcde", 420, 512, (1.55, 1.25, 0.78), 0.85),
    "gazania": ("flower_gazania", "bcdg", 520, 512, (1.5, 1.45, 1.3), 0),
    "empodium": ("flower_empodium", "abcd", 420, 512, (1, 1, 1), 0),
    "brush": ("shrub_03", "abcd", 520, 512, (1.35, 1.12, 0.78), 0.8),
    "rooibos": ("wild_rooibos_bush", "bcde", 1100, 512, (1.7, 1.55, 1.2), 0.2),
    "iceplant": ("crystalline_iceplant", "abc", 520, 512, (0.95, 0.85, 0.8), 0.35),
    "fern": ("fern_02", "abd", 520, 512, (0.95, 1, 0.9), 0.1),
}

# Large enough by themselves
ALONE = ("rooibos",)


def triangles(thing):
    return sum(len(face.vertices) - 2 for face in thing.data.polygons)


def fewer(thing, count):
    if triangles(thing) > count:
        bpy.context.view_layer.objects.active = thing
        change = thing.modifiers.new("fewer", "DECIMATE")
        change.ratio, change.use_collapse_triangulate = count / triangles(thing), True
        bpy.ops.object.modifier_apply(modifier="fewer")


def material(name, color, more=None):
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    links, nodes = made.node_tree.links, made.node_tree.nodes
    shader = nodes["Principled BSDF"]
    picture = nodes.new("ShaderNodeTexImage")
    picture.image = bpy.data.images.load(color)
    links.new(picture.outputs["Color"], shader.inputs["Base Color"])
    if more is None:
        links.new(picture.outputs["Alpha"], shader.inputs["Alpha"])
        return made
    shader.inputs["Roughness"].default_value = 0.95
    relief, bump = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
    relief.image = bpy.data.images.load(more)
    relief.image.colorspace_settings.name = "Non-Color"
    links.new(relief.outputs["Color"], bump.inputs["Color"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return made


def export(things, path, jpeg=False):
    bpy.ops.object.select_all(action="DESELECT")
    for thing in things:
        thing.select_set(True)
    more = {"export_image_format": "JPEG", "export_jpeg_quality": 88} if jpeg else {"export_image_format": "AUTO"}
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_animations=False, use_selection=True, export_tangents=jpeg, export_vertex_color="ACTIVE", **more)
    print(os.path.basename(path), os.path.getsize(path) // 1024, "KB", [(t.name, triangles(t), [round(v, 2) for v in t.dimensions]) for t in things])


def load(source, name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(source, name, f"{name}_1k.gltf"))
    for thing in [o for o in bpy.data.objects if o.type == "MESH"]:
        thing.data.transform(thing.matrix_world)
        thing.parent, thing.matrix_world = None, Matrix()
    return {o.name: o for o in bpy.data.objects if o.type == "MESH"}


def plant(source, out, temporary, name):
    original, letters, most, size, tint, grey = PLANTS[name]
    found = load(source, original)
    base = os.path.join(source, original, "textures", original)
    color = np.asarray(Image.open(f"{base}_diff_1k.jpg").convert("RGB").resize((size, size), Image.LANCZOS)).astype(float)
    clear = f"{base}_alpha_1k.png"
    alpha = np.asarray(Image.open(clear).convert("L").resize((size, size), Image.LANCZOS)) if os.path.exists(clear) else np.full((size, size), 255, np.uint8)
    bright = color.max(2)
    if not os.path.exists(clear) and (bright < 6).mean() > 0.2:
        # The outline is not in the package, but around the twigs the picture is black.
        alpha = np.clip((bright - 7) * 14, 0, 255).astype(np.uint8)
        # Color next to the twigs, otherwise they would get a black rim from afar.
        known = (alpha > 128).astype(float)[..., None]
        wide = np.asarray(Image.fromarray((color * known).astype(np.uint8)).filter(ImageFilter.BoxBlur(4))).astype(float)
        share = np.asarray(Image.fromarray((known[..., 0] * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(4))).astype(float)[..., None] / 255
        color = color * known + (1 - known) * np.where(share > 0.02, wide / np.maximum(share, 0.02), (70, 62, 40))
    light = (color @ (0.3, 0.59, 0.11))[..., None]
    color = np.clip((color * (1 - grey) + light * grey) * tint, 0, 255).astype(np.uint8)
    picture = os.path.join(temporary, f"{name}.png")
    Image.fromarray(np.dstack([color, alpha])).save(picture)
    look, made = material("weeds", picture), []
    for number, letter in enumerate(letters, 1):
        thing = next(o for key, o in found.items() if key in (f"{original}_{letter}", f"{original}_{letter}_LOD0"))
        fewer(thing, most)
        corners = np.array([v.co for v in thing.data.vertices])
        root = corners[corners[:, 2] < corners[:, 2].min() + 0.04].mean(0)
        thing.data.transform(Matrix.Translation((-root[0], -root[1], -max(corners[:, 2].min(), -0.02))))
        thing.data.materials.clear()
        thing.data.materials.append(look)
        # Their colors are masks for the wind of another program, the game would paint with them.
        while thing.data.color_attributes:
            thing.data.color_attributes.remove(thing.data.color_attributes[0])
        thing.name = thing.data.name = f"{name}_{number}"
        made.append(thing)
    export(made + (clumps(made, name) if name not in ALONE else []), os.path.join(out, f"{name}.glb"))


def clumps(singles, name):
    """Several plants that grow into each other, 1 m long and half as deep, so that they fit along a wall."""
    rng, made = np.random.default_rng(len(name) * 7 + ord(name[0])), []
    small = []
    for single in singles:
        copy = single.copy()
        copy.data = single.data.copy()
        bpy.context.scene.collection.objects.link(copy)
        fewer(copy, 190)
        small.append(copy)
    for number in range(1, 5):
        parts = []
        for _ in range(8 + 2 * (number % 2)):
            part = small[int(rng.integers(0, len(small)))].copy()
            part.data = part.data.copy()
            place = (np.clip(rng.normal(0, 0.26), -0.5, 0.5), np.clip(rng.normal(0, 0.1), -0.2, 0.2), -0.005)
            size = rng.uniform(0.75, 1.25) * (1.15 - 0.6 * abs(place[0]))
            part.data.transform(Matrix.Translation(place) @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z") @ Matrix.Rotation(rng.uniform(-0.15, 0.15), 4, "X") @ Matrix.Scale(size, 4))
            bpy.context.scene.collection.objects.link(part)
            parts.append(part)
        bpy.ops.object.select_all(action="DESELECT")
        for part in parts:
            part.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        parts[0].name = parts[0].data.name = f"{name}_clump_{number}"
        made.append(parts[0])
    for copy in small:
        bpy.data.objects.remove(copy)
    return made


def stones(source, out, temporary):
    """Groups of small stones, all from one scanned boulder that lies differently each time."""
    found = load(source, "namaqualand_boulder_04")
    rock = next(iter(found.values()))
    fewer(rock, 70)
    corners = np.array([v.co for v in rock.data.vertices])
    rock.data.transform(Matrix.Scale(1 / np.ptp(corners, 0).max(), 4) @ Matrix.Translation(-Vector((corners.min(0) + corners.max(0)) / 2)))
    base = os.path.join(source, "namaqualand_boulder_04", "textures", "namaqualand_boulder_04")
    for kind in ("diff", "nor_gl"):
        Image.open(f"{base}_{kind}_1k.jpg").convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(temporary, f"{kind}.jpg"), quality=92)
    look = material("stones", os.path.join(temporary, "diff.jpg"), os.path.join(temporary, "nor_gl.jpg"))
    rng, made = np.random.default_rng(7), []
    for number, (count, reach, largest) in enumerate(((3, 0.12, 0.2), (6, 0.3, 0.15), (9, 0.5, 0.12), (5, 0.35, 0.24)), 1):
        parts = []
        for i in range(count):
            part = rock.copy()
            part.data = rock.data.copy()
            size = largest * (1 if i == 0 else rng.uniform(0.22, 0.7))
            turn = Quaternion(Vector(rng.normal(size=3)).normalized(), rng.uniform(0, 6.28)).to_matrix().to_4x4()
            part.data.transform(turn)
            low = min(v.co.z for v in part.data.vertices)
            angle, away = rng.uniform(0, 6.28), 0 if i == 0 else reach * rng.uniform(0.4, 1)
            part.data.transform(Matrix.Translation((math.cos(angle) * away, math.sin(angle) * away, (-low - 0.22) * size)) @ Matrix.Scale(size, 4))
            bpy.context.scene.collection.objects.link(part)
            parts.append(part)
        bpy.ops.object.select_all(action="DESELECT")
        for part in parts:
            part.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        thing = parts[0]
        thing.data.materials.clear()
        thing.data.materials.append(look)
        thing.name = thing.data.name = f"stones_{number}"
        made.append(thing)
    export(made, os.path.join(out, "stones.glb"), True)


def feather(top, turn, up, length, tint, pairs, rng, hang=1.0, dry=False):
    """One leaf of a date palm: a bent rib with narrow leaflets. Gives corners, normals, triangles, colors and sway."""
    out, side = np.array((math.cos(turn), math.sin(turn), 0)), np.array((-math.sin(turn), math.cos(turn), 0))
    above = np.array((0, 0, 1.0))

    def way(t):
        return top + out * length * t * (1 - 0.18 * t * t * hang) + above * length * (up * t - (0.62 + 0.4 * up) * t * t * 1.25 * hang)

    points, normals, faces, colors, sway, phase = [], [], [], [], [], rng.random()

    def add(place, normal, color, t):
        points.append(place)
        normals.append(normal / np.linalg.norm(normal))
        colors.append(np.clip(color, 0, 1))
        sway.append((phase, min(1, t * t)))
        return len(points) - 1

    rib = np.array((0.2, 0.17, 0.06)) if not dry else np.array((0.16, 0.09, 0.04))
    steps = np.linspace(0, 1, 8)
    for a, b in zip(steps, steps[1:]):
        row = [add(way(t) + side * s * 0.03 * (1.1 - t), above, rib, t) for t in (a, b) for s in (-1, 1)]
        faces += [(row[0], row[2], row[1]), (row[1], row[2], row[3])]
    for i in range(pairs):
        t = 0.14 + 0.85 * (i + rng.random() * 0.5) / pairs
        here = way(t)
        ahead = way(min(t + 0.03, 1.02)) - here
        ahead /= np.linalg.norm(ahead)
        reach = (0.6 * math.sin(math.pi * min(0.15 + 0.82 * t, 1) ** 0.8) + 0.1) * length / 3
        for s in (-1, 1):
            color = tint * rng.uniform(0.7, 1.2)
            lift = rng.uniform(-0.05, 0.35) if not dry else rng.uniform(-0.8, -0.2)
            tip = here + side * s * reach * rng.uniform(0.75, 0.95) + ahead * reach * rng.uniform(0.5, 0.8) + above * reach * (lift - 0.25)
            normal = above + side * -s * 0.35 + out * 0.2
            a, b = add(here - ahead * 0.022, normal, color * 0.6, t), add(here + ahead * 0.03, normal, color * 0.6, t)
            faces.append((a, b, add(tip, normal, color * 1.2, min(1, t + 0.2))))
    return points, normals, faces, colors, sway


def mesh_of(name, pieces, look):
    points, normals, faces, colors, sway = [], [], [], [], []
    for p, n, f, c, s in pieces:
        faces += [tuple(i + len(points) for i in face) for face in f]
        points += p
        normals += n
        colors += c
        sway += s
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(p) for p in points], [], faces)
    loops = [v for face in faces for v in face]
    layer = mesh.uv_layers.new(name="UVMap")
    paint = mesh.color_attributes.new("Color", "FLOAT_COLOR", "POINT")
    for i, v in enumerate(loops):
        # The file stores the second number upside down.
        layer.data[i].uv = (sway[v][0], 1 - sway[v][1])
    for i, color in enumerate(colors):
        paint.data[i].color = (*color, 1)
    mesh.color_attributes.active_color = paint
    mesh.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
    mesh.materials.append(look)
    thing = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(thing)
    return thing


def palms(out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    look, made = bpy.data.materials.new("fronds"), []
    look.use_nodes = True
    green, brown = np.array((0.085, 0.125, 0.035)), np.array((0.2, 0.125, 0.055))
    for number in (1, 2, 3):
        rng, pieces = np.random.default_rng(40 + number), []
        for i in range(20):
            # Young leaves stand in the middle, old ones hang at the edge.
            age = (i + rng.random() * 0.6) / 20
            tint = green * rng.uniform(0.85, 1.15) * (1.15 - 0.3 * age) + brown * max(0, age - 0.75) * 0.8
            pieces.append(feather(np.array((0, 0, 0.12 * (1 - age))), i * 2.4 + rng.uniform(-0.2, 0.2), 1.5 - 1.35 * age, rng.uniform(2.6, 3.3) * (0.8 + 0.2 * min(1, age * 3)), tint, 26, rng))
        for i in range(9):
            pieces.append(feather(np.array((0, 0, -0.12)), i * 0.7 + rng.uniform(-0.2, 0.2), -1.1, rng.uniform(1.1, 1.7), brown * rng.uniform(0.7, 1.1), 12, rng, 0.55, True))
        made.append(mesh_of(f"palm_{number}", pieces, look))
    for number in (1, 2):
        rng = np.random.default_rng(60 + number)
        flat = feather(np.zeros(3), 0, 0.12, 1.5, brown, 16, rng, 0.12, True)
        flat = ([np.array((p[0] - 0.7, p[1] * 0.7, max(0.012, p[2] * 0.25))) for p in flat[0]], *flat[1:4], [(s[0], 0) for s in flat[4]])
        made.append(mesh_of(f"fallen_{number}", [flat], look))
    export(made, os.path.join(out, "palm.glb"))


if __name__ == "__main__":
    models, target = sys.argv[1], os.path.join(sys.argv[2], "assets", "plants")
    os.makedirs(target, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        for each in PLANTS:
            plant(models, target, folder, each)
        stones(models, target, folder)
    palms(target)
