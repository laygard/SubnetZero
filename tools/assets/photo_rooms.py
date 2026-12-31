"""Turns scanned furniture and household things from Poly Haven (CC0) into decoration for the rooms.

Usage: python -I photo_rooms.py <folder with the unpacked models> <folder mods/base> [name ...]

Every model of Poly Haven lies in a folder of its own name, as glTF with pictures of 1k. A thing in the game can be put together
from several of them, for example a bookcase with books. All pictures of a thing go into one, so that it is drawn at once.
Loose things get a file in decor/, fixed ones (kind None) only the model in assets/rooms/, which maps use in their "details".
The origin is on the ground in the middle, the front looks towards -Z.
"""
import json
import math
import os
import sys
import tempfile

import bpy
import numpy
from mathutils import Matrix, Vector
from PIL import Image

NO_GLASS = "-"  # clear glass is left out
WARM = (1.0, 0.72, 0.38)
# Full bottles are dark, one sees the wine through the glass
GLASS = {f"wine_bottles_01_glass_{name}": color for name, color in {"yellow": (0.07, 0.08, 0.02), "orange": (0.05, 0.012, 0.008), "clear": (0.10, 0.015, 0.02), "green": (0.015, 0.035, 0.012)}.items()}


def piece(source, parts=None, at=(0, 0, 0), turn=0, scale=1.0, tilt=(0, 0), tint=None, raw=False):
    """at: right, up, back. parts: only objects with one of these words in their name. raw: keeps the place it has in the file."""
    return dict(source=source, parts=parts, at=at, turn=turn, scale=scale, tilt=tilt, tint=tint, raw=raw)


def one(source, triangles, size, kind, health, parts=None, scale=1.0, turn=0, tilt=(0, 0), tint=None, wall=False):
    return dict(pieces=[piece(source, parts, turn=turn, scale=scale, tilt=tilt, tint=tint)], triangles=triangles, size=size, kind=kind, health=health, wall=wall)


def many(pieces, triangles, size, kind, health, wall=False):
    return dict(pieces=pieces, triangles=triangles, size=size, kind=kind, health=health, wall=wall)


BOOK = "book_encyclopedia_set_01"


def books(first, count, x, y, z, turn=0):
    names = tuple(f"book{i:02d}" for i in range(first, first + count))
    return piece(BOOK, names, (x, y, z), turn)


def bottles(places, y, z=0.0):
    kinds = ("alsace", "bordeaux", "burgundy", "champagne")
    return [piece("wine_bottles_01", (kinds[i % 4],), (x, y, z + (0.02 if i % 3 == 1 else 0)), 40 * i) for i, x in enumerate(places)]


THINGS = {
    # Furniture
    "table_long": one("WoodenTable_01", 952, 1024, "wood", 110, scale=1.34),
    "table_wood": one("wooden_table_02", 196, 512, "wood", 90),
    "chair_painted": one("painted_wooden_chair_02", 1246, 512, "wood", 45, scale=0.78),
    "chair_gothic": one("WoodenChair_01", 3000, 1024, "wood", 70, scale=0.8),
    "stool_rustic": one("wooden_stool_01", 1500, 512, "wood", 40),
    "stool_bar": one("metal_stool_01", 1500, 512, "metal", 50, scale=0.85),
    "bench_painted": one("painted_wooden_bench", 630, 512, "wood", 60),
    "commode": one("GothicCommode_01", 2200, 1024, "wood", 110, scale=0.85),
    "cabinet_painted": one("painted_wooden_cabinet", 1800, 1024, "wood", 100, scale=0.85),
    "bookcase": one("wooden_bookshelf_worn", 2200, 1024, "wood", 100, scale=0.9),
    "metal_shelf": one("worn_metal_rack", 1800, 512, "metal", 80),
    "office_desk_metal": one("metal_office_desk", 2600, 1024, "metal", 110, scale=0.94),
    "tool_cart": one("tool_cart", 3500, 1024, "metal", 80, scale=0.85),
    "tool_chest": one("metal_tool_chest", 2600, 512, "metal", 60),
    "ladder": one("wooden_ladder", 1600, 512, "wood", 50),
    "hand_truck": one("hand_truck", 2200, 512, "metal", 60),
    "spinning_wheel": one("spinning_wheel_01", 4500, 1024, "wood", 50),
    # Containers
    "wine_barrel": one("wine_barrel_01", 5000, 1024, "wood", 90),
    "chest_wood": one("wooden_crate_01", 1800, 512, "wood", 60),
    "crate_army": one("old_military_crate", 2600, 512, "wood", 60, parts=("_crate_a", "latch_a", "lid_a", "loop_a", "cloth_a")),
    "crate_plastic": one("plastic_crate_02", 2200, 512, "plastic", 35),
    "tub_wood": one("wooden_bucket_02", 4500, 512, "wood", 50),
    "pail_wood": one("wooden_bucket_01", 4000, 512, "wood", 30),
    "milk_can": one("metal_jug", 4500, 512, "metal", 40, scale=1.6),
    "basket_flat": one("wicker_basket_01", 5000, 512, "wood", 20),
    "basket_lid": one("wicker_basket_02", 5000, 512, "wood", 20, scale=1.5),
    "cement_bag": one("cement_bag", 700, 512, "cardboard", 40),
    # On tables and shelves
    "copper_pot": one("brass_pot_01", 3800, 512, "metal", 25, scale=0.85),
    "copper_pan": one("brass_pan_01", 1800, 512, "metal", 20),
    "copper_jug": one("brass_vase_02", 5000, 512, "metal", 20),
    "copper_vase": one("brass_vase_03", 2700, 512, "metal", 20, scale=1.3),
    "goblet": one("brass_goblets", 3000, 256, "metal", 15, parts=("goblet_01",), scale=0.75),
    "milk_jug": one("jug_01", 5000, 512, "ceramic", 12),
    "vase_blue": one("antique_ceramic_vase_01", 5000, 512, "ceramic", 15),
    "vase_white": one("ceramic_vase_02", 4500, 256, "ceramic", 15),
    "carafe": one("ceramic_vase_01", 4500, 256, "ceramic", 12, scale=0.75),
    "wood_bowl": one("wooden_bowl_01", 5000, 512, "wood", 20),
    "cheese_box": one("CheeseBox_01", 500, 256, "wood", 15),
    "wine_white": one("wine_bottles_01", 2000, 512, "glass", 8, parts=("alsace",)),
    "wine_red": one("wine_bottles_01", 2000, 512, "glass", 8, parts=("bordeaux",)),
    "tea_set": many([piece("tea_set_01", ("teapot",), (-0.02, 0, 0.05), 30), piece("tea_set_01", ("saucer_circular_03",), (0.2, 0, -0.06)), piece("tea_set_01", ("cup_small_01",), (0.2, 0.012, -0.06), 50),
                     piece("tea_set_01", ("saucer_circular_04",), (-0.2, 0, -0.1)), piece("tea_set_01", ("cup_small_02",), (-0.2, 0.012, -0.1), -70), piece("tea_set_01", ("sugar_cup",), (0.17, 0, 0.13), 15)], 8000, 512, "ceramic", 12),
    "breakfast": many([piece("wooden_cutting_board", None, (0, 0, 0)), piece("croissant", None, (-0.1, 0.038, 0.01), 20), piece("croissant", None, (0.07, 0.038, -0.04), 70), piece("croissant", None, (0.08, 0.04, 0.06), -15)], 2600, 512, "wood", 15),
    "bread_basket": many([piece("wicker_basket_01", None)] + [piece("croissant", None, (x, 0.045 + 0.03 * (i % 2), z), turn, 1.05) for i, (x, z, turn) in enumerate(((-0.1, -0.05, 20), (0.0, -0.06, 60), (0.1, -0.04, 10), (-0.09, 0.05, -30), (0.02, 0.06, 80), (0.1, 0.05, 40)))], 5200, 512, "wood", 20),
    "wine_row": many(bottles((-0.36, -0.25, -0.13, -0.01, 0.1, 0.22, 0.35), 0), 6000, 512, "glass", 12),
    "books_row": many([books(1, 9, 0, 0, 0)], 1400, 512, "cardboard", 25),
    "books_pile": many([piece(BOOK, ("book01",), (0, 0.0, 0), 20, tilt=(0, 90)), piece(BOOK, ("book13",), (0.01, 0.04, 0.0), -12, tilt=(0, 90)), piece(BOOK, ("book04",), (-0.01, 0.08, 0.01), 50, tilt=(0, 90))], 900, 512, "cardboard", 20),
    "tins": many([piece("long_life_food", ("tomatoes",), (-0.13, 0, 0.02)), piece("long_life_food", ("beans",), (0, 0, 0), 30), piece("long_life_food", ("beans",), (0.1, 0, 0.05), -60), piece("long_life_food", ("sardines",), (-0.02, 0, -0.1), 15), piece("long_life_food", ("sardines",), (-0.02, 0.03, -0.1), 5)], 3200, 512, "metal", 20),
    "clipboard": one("clipboard", 700, 256, "cardboard", 10),
    "vice": one("bench_vice_01", 1500, 512, "metal", 60, parts=("bench_vice",)),
    # Light
    "candle_wood": one("wooden_candlestick", 1600, 256, "wood", 12),
    "candle_brass": one("brass_candleholders", 1700, 256, "metal", 12, parts=("holder_01",)),
    "candelabrum": one("brass_candleholders", 5000, 512, "metal", 20, parts=("holder_03",)),
    "lantern_oil": one("Lantern_01", 2600, 512, "metal", 20),
    "lantern_wood": one("wooden_lantern_01", 2200, 512, "wood", 20, scale=0.85),
    "oil_lamp": one("vintage_oil_lamp", 3000, 512, "ceramic", 15, scale=0.8),
    "lamp_hanging": one("hanging_industrial_lamp", 2600, 512, None, 0),
    "lamp_caged": one("caged_hanging_light", 4500, 512, None, 0),
    "lamp_wall": one("industrial_wall_lamp", 1500, 512, None, 0, wall=True),
    "chandelier_iron": one("lantern_chandelier_01", 3000, 512, None, 0, scale=1.3),
    # On walls
    "painting": one("fancy_picture_frame_01", 900, 512, "wood", 15, wall=True),
    "clock_wall": one("wall_clock", 1100, 512, "plastic", 15, wall=True),
    "clock_bell": one("vintage_telephone_wall_clock", 2600, 512, "metal", 25, wall=True),
    "fire_alarm": one("fire_alarm", 900, 256, "plastic", 15, wall=True),
    # Leaning and standing
    "extinguisher_stand": one("korean_fire_extinguisher_01", 2200, 512, "metal", 40, parts=None),
    "broom": one("wooden_broom", 1800, 256, "wood", 15, tilt=(8, 0)),
    "spade": one("rusted_spade_01", 1200, 256, "metal", 25, scale=1.1, tilt=(8, 0)),
    "statue": one("gothic_statue", 5000, 1024, "metal", 120, scale=0.55),
}


def picture_of(socket):
    """Follows the links back to the picture of a socket."""
    todo = [link.from_node for link in socket.links]
    while todo:
        node = todo.pop()
        if node.type == "TEX_IMAGE":
            return node.image
        for entry in node.inputs:
            todo += [link.from_node for link in entry.links]
    return None


def read(image, size, usual):
    if image is None:
        return Image.new("RGB", (size, size), usual)
    return Image.open(bpy.path.abspath(image.filepath)).convert("RGB").resize((size, size), Image.LANCZOS)


def factor_of(socket):
    """Color that a picture is multiplied with."""
    factor = numpy.ones(3)
    if not socket.links:
        return numpy.array(socket.default_value[:3])
    node = socket.links[0].from_node
    if node.type == "MIX":
        for entry in node.inputs:
            if entry.type == "RGBA" and not entry.links and entry.enabled:
                factor = factor * numpy.array(entry.default_value[:3])
    return factor


def role(name):
    """Flames shine, clear glass is left out, everything else is solid."""
    if any(word in name for word in ("flame",)) or name.endswith("_lamp") and "chandelier" in name or name in ("industrial_wall_lamp_glass", "hanging_industrial_lamp_glass", "wooden_lantern_01_glass", "Lantern_01_glass"):
        return "lamp"
    if name.endswith("_glass") or name.endswith("_artwork") or name.startswith("wine_bottles_01_wine"):
        return NO_GLASS
    return "solid"


def load(folder, values):
    """Objects of one part of a thing, joined, with the place of every material in the final picture kept for later."""
    before = set(bpy.data.objects)
    path = os.path.join(folder, values["source"])
    bpy.ops.import_scene.gltf(filepath=os.path.join(path, f"{values['source']}_1k.gltf"))
    fresh = [thing for thing in bpy.data.objects if thing not in before]
    chosen = [thing for thing in fresh if thing.type == "MESH" and thing.data.materials and (values["parts"] is None or any(word in thing.name for word in values["parts"]))]
    if not chosen:
        raise SystemExit(f"{values['source']}: nothing named {values['parts']}")
    bpy.context.view_layer.update()
    for thing in chosen:
        thing.data = thing.data.copy()
        thing.data.transform(thing.matrix_world)
        thing.parent = None
        thing.matrix_world = Matrix()
    for thing in fresh:
        if thing not in chosen:
            bpy.data.objects.remove(thing)
    points = [vertex.co for thing in chosen for vertex in thing.data.vertices]
    low, high = (Vector(function(point[i] for point in points) for i in range(3)) for function in (min, max))
    middle = Vector(((low.x + high.x) / 2, (low.y + high.y) / 2, low.z))
    x, up, back = values["at"]
    lean, roll = (math.radians(angle) for angle in values["tilt"])
    spin = Matrix.Rotation(math.radians(180 + values["turn"]), 4, "Z")
    whole = spin @ Matrix.Rotation(-lean, 4, "X") @ Matrix.Rotation(roll, 4, "Y") @ Matrix.Scale(values["scale"], 4) @ Matrix.Translation(-middle)
    for thing in chosen:
        thing.data.transform(whole)
    lowest = min(vertex.co.z for thing in chosen for vertex in thing.data.vertices)
    for thing in chosen:
        thing.data.transform(Matrix.Translation((x, -back, up - lowest)))
        thing["tint"] = values["tint"] or (1, 1, 1)
    return chosen


def simplify(parts, triangles):
    counts = [sum(len(face.vertices) - 2 for face in part.data.polygons) for part in parts]
    share = triangles / max(sum(counts), 1)
    for part, count in zip(parts, counts):
        if share < 1 and count > 60:
            bpy.context.view_layer.objects.active = part
            weld = part.modifiers.new("weld", "WELD")
            weld.merge_threshold = 0.0001
            fewer = part.modifiers.new("fewer", "DECIMATE")
            fewer.ratio = share
            fewer.use_collapse_triangulate = True
            for name in ("weld", "fewer"):
                bpy.ops.object.modifier_apply(modifier=name)


def shape_flames(data, faces, gone):
    """Scanned flames are flat pictures. Every one becomes a small drop, which looks like a flame from all sides.
    gone: faces that are left out."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(data)
    bm.faces.ensure_lookup_table()
    old, flames = [bm.faces[i] for i in faces], []
    for face in old:
        points = [vertex.co.copy() for vertex in face.verts]
        middle = sum(points, Vector()) / len(points)
        near = next((flame for flame in flames if (flame[0] - middle).xy.length < 0.02), None)
        if near:
            near[1].extend(points)
        else:
            flames.append((middle, points))
    bmesh.ops.delete(bm, geom=old + [bm.faces[i] for i in gone], context="FACES")
    for middle, points in flames:
        low, high = min(p.z for p in points), max(p.z for p in points)
        # The picture has a rim around the flame
        low, tall = low + (high - low) * 0.12, (high - low) * 0.72
        rings = [[bm.verts.new((middle.x + math.cos(i * math.pi / 3) * tall * wide, middle.y + math.sin(i * math.pi / 3) * tall * wide, low + tall * up)) for i in range(6)] for up, wide in ((0.0, 0.03), (0.16, 0.13), (0.34, 0.15), (0.62, 0.08), (1.0, 0.006))]
        for below, above in zip(rings, rings[1:]):
            for i in range(6):
                face = bm.faces.new((below[i], below[(i + 1) % 6], above[(i + 1) % 6], above[i]))
                face.material_index, face.smooth = 1, True
    bm.to_mesh(data)
    bm.free()


def dress(name, parts, size, folder):
    """One picture for all solid surfaces, a shining one for flames."""
    solid, places = [], {}
    for part in parts:
        for slot in part.material_slots:
            key = slot.material.name.split(".")[0], tuple(part["tint"])
            if role(key[0]) == "solid" and key not in places:
                places[key] = len(solid)
                solid.append((slot.material, part["tint"]))
    side = math.ceil(math.sqrt(len(solid)))
    cell = size // side
    sheets = {kind: Image.new("RGB", (cell * side, cell * side)) for kind in ("albedo", "orm", "normal")}
    for i, (material, tint) in enumerate(solid):
        shader = next(node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
        corner = i % side * cell, i // side * cell
        kind = material.name.split(".")[0]
        if kind in GLASS:
            factor, color = numpy.array(GLASS[kind]), Image.new("RGB", (cell, cell), (255, 255, 255))
        else:
            factor, color = factor_of(shader.inputs["Base Color"]), read(picture_of(shader.inputs["Base Color"]), cell, (255, 255, 255))
        color = Image.fromarray((numpy.asarray(color, float) * numpy.maximum(factor, 0) ** (1 / 2.2) * tuple(tint)).clip(0, 255).astype("uint8"))
        rough = 0.12 if kind in GLASS else 0.7
        sheets["albedo"].paste(color, corner)
        sheets["orm"].paste(read(None if kind in GLASS else picture_of(shader.inputs["Roughness"]), cell, (255, int(rough * 255), 0)), corner)
        sheets["normal"].paste(read(picture_of(shader.inputs["Normal"]), cell, (128, 128, 255)), corner)
    images = {}
    for kind, sheet in sheets.items():
        sheet.save(os.path.join(folder, f"{name}_{kind}.jpg"), quality=86)
        images[kind] = bpy.data.images.load(os.path.join(folder, f"{name}_{kind}.jpg"))
        images[kind].colorspace_settings.name = "sRGB" if kind == "albedo" else "Non-Color"
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    nodes, links = made.node_tree.nodes, made.node_tree.links
    shader = nodes["Principled BSDF"]
    color, orm, normal = (nodes.new("ShaderNodeTexImage") for _ in range(3))
    color.image, orm.image, normal.image = images["albedo"], images["orm"], images["normal"]
    split, turn = nodes.new("ShaderNodeSeparateColor"), nodes.new("ShaderNodeNormalMap")
    links.new(color.outputs[0], shader.inputs["Base Color"])
    links.new(orm.outputs[0], split.inputs[0])
    links.new(split.outputs[1], shader.inputs["Roughness"])
    links.new(split.outputs[2], shader.inputs["Metallic"])
    links.new(normal.outputs[0], turn.inputs["Color"])
    links.new(turn.outputs[0], shader.inputs["Normal"])
    shine = bpy.data.materials.new("shine")
    shine.use_nodes = True
    light = shine.node_tree.nodes["Principled BSDF"]
    light.inputs["Base Color"].default_value = (*WARM, 1)
    light.inputs["Emission Color"].default_value = (*WARM, 1)
    light.inputs["Emission Strength"].default_value = 1.0
    for part in parts:
        roles = [(slot.material.name.split(".")[0], tuple(part["tint"])) for slot in part.material_slots]
        data = part.data
        layer = data.uv_layers.active.data
        gone, lit, flames = set(), [], []
        for face in data.polygons:
            key = roles[face.material_index]
            what = role(key[0])
            if what == NO_GLASS:
                gone.add(face.index)
            elif what == "lamp":
                lit.append(face.index)
                if "flame" in key[0]:
                    flames.append(face.index)
            else:
                column, row = places[key] % side, places[key] // side
                corners = [layer[i].uv for i in face.loop_indices]
                shift = Vector(math.floor(min(c[a] for c in corners) + 1e-4) if max(c[a] for c in corners) > 1.001 or min(c[a] for c in corners) < -0.001 else 0 for a in (0, 1))
                for corner in corners:
                    u, v = min(max(corner.x - shift.x, 0.002), 0.998), min(max(corner.y - shift.y, 0.002), 0.998)
                    corner.x, corner.y = (column + u) / side, 1 - (row + 1 - v) / side
        for face in data.polygons:
            face.material_index = 0
        data.materials.clear()
        data.materials.append(made)
        if lit:
            data.materials.append(shine)
            for index in lit:
                data.polygons[index].material_index = 1
        if gone or flames:
            shape_flames(data, flames, gone)


def build(name, values, source, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = [part for entry in values["pieces"] for part in load(source, entry)]
    simplify(parts, values["triangles"])
    with tempfile.TemporaryDirectory() as folder:
        dress(name, parts, values["size"], folder)
        bpy.ops.object.select_all(action="DESELECT")
        for part in parts:
            part.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        if len(parts) > 1:
            bpy.ops.object.join()
        item = bpy.context.view_layer.objects.active
        item.name = item.data.name = name
        for key in list(item.keys()):
            del item[key]
        low, high = (Vector(function(vertex.co[i] for vertex in item.data.vertices) for i in range(3)) for function in (min, max))
        # Things on walls have their origin at the wall
        item.data.transform(Matrix.Translation((-(low.x + high.x) / 2, -(low.y if values["wall"] else (low.y + high.y) / 2), -low.z)))
        wide, deep, tall = high - low
        folder_of = "props" if values["kind"] else "rooms"
        path = os.path.join(out, "assets", folder_of, f"{name}.glb")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_tangents=True, export_animations=False, export_image_format="AUTO")
    count = sum(len(face.vertices) - 2 for face in item.data.polygons)
    print(f"{name}: {count} triangles, {wide:.2f} x {tall:.2f} x {deep:.2f}, {os.path.getsize(path) // 1024} KB", flush=True)
    if values["kind"]:
        data = {"id": f"base:{name}", "nameKey": f"prop.{name}", "model": f"assets/props/{name}.glb", "size": [round(max(side, 0.02), 3) for side in (wide, tall, deep)], "health": values["health"], "material": values["kind"]}
        with open(os.path.join(out, "decor", f"{name}.json"), "w", encoding="utf-8", newline="\n") as file:
            file.write("{\n" + ",\n".join(f"  {json.dumps(key)}: {json.dumps(value)}" for key, value in data.items()) + "\n}\n")


def main():
    source, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    for name, values in THINGS.items():
        if len(sys.argv) < 4 or name in sys.argv[3:]:
            build(name, values, source, out)


if __name__ == "__main__":
    main()
