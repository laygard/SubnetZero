"""The two rifles of the attackers with curved steel magazine: rifle_heavy with wood, rifle_heavy_scoped with black plastic and a sight at the side.

Usage: python -I weapons_wood_rifles.py <highpoly_ak47.blend> <output folder> [--fast] [rifle_heavy] [rifle_heavy_scoped]
--fast bakes small pictures for a quick look.

The shape comes from "High-poly AK-47" by Lamoot, https://opengameart.org/content/high-poly-ak-47, CC0. It is a smooth model of 50 parts without any surface.
Here every part gets a finish of its own and as few triangles as it needs, and what is missing is added: bore, muzzle, butt plate, sling eyes, engraving, sight.
Run grips.py, weapon_icons.py and rounder.py afterwards.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix  # noqa: E402

import weapon_split  # noqa: E402
from modeling import anchor, bake, export, join, keep, reset, surface, touched, triangles  # noqa: E402
from weapon_parts import *  # noqa: E402,F403
from weapons import close_pictures, surfaces  # noqa: E402

# Units of the source to meters, and where the hand holds the grip there.
SCALE, MIDDLE, HAND_Y, HAND_Z = 0.0985, 2.445, -1.42, 0.26
AXIS = (0.715 - HAND_Z) * SCALE

# Part of the source: (finish, wanted triangles)
PARTS = {
    "Plane.010": ("wood", 1000), "Circle.010": ("wood", 1100), "Circle.007": ("wood", 800), "Plane.003": ("grip", 1100),
    "Cube.012": ("receiver", 1500), "Cube.007": ("receiver", 1100), "Cube.010": ("cover", 1500), "Plane.008": ("receiver", 350), "Plane.004": ("receiver", 900),
    "Cube.009": ("receiver", 200), "Circle.005": ("receiver", 350), "Circle.004": ("receiver", 560), "Circle.013": ("receiver", 200), "Circle.021": ("receiver", 380),
    "clip": ("magazine", 3600), "Cube.006": ("magazine", 160), "clip.001": ("receiver", 160), "clip.002": ("receiver", 120), "Cube.005": ("receiver", 160),
    "Cube.016": ("bolt", 650), "Cube.011": ("steel", 320), "Circle.033": ("selector", 800), "Plane.001": ("receiver", 600), "Plane": ("blued", 260), "Plane.002": ("receiver", 160), "Cube.008": ("receiver", 80),
    "Circle.003": ("receiver", 120), "Circle.029": ("receiver", 1000), "Plane.005": ("receiver", 700), "Cube.014": ("receiver", 80), "Circle.039": ("receiver", 500), "Circle.030": ("receiver", 360), "Plane.006": ("dark", 80),
    "Circle.011": ("blued", 420), "Circle.006": ("receiver", 900), "Circle.023": ("receiver", 800), "Circle.022": ("receiver", 200), "Circle.017": ("receiver", 1100), "Circle.018": ("receiver", 140), "Circle.019": ("steel", 140), "Circle.020": ("receiver", 160),
    "Circle.025": ("steel", 260), "Circle.026": ("receiver", 160), "Circle.027": ("steel", 90), "Circle.016": ("receiver", 220), "Circle.015": ("receiver", 100),
    "Circle.035": ("steel", 140), "Circle.037": ("steel", 140), "Circle.038": ("steel", 140),
}
BOLT = ("Cube.016",)
MAGAZINE = ("clip", "Cube.006")


def finishes(black):
    """The surfaces of weapons.py and those that only these two have. "sockets" is the name in the file, skins change all with the same one together."""
    m = surfaces()
    oil = dict(rounding=0.0006, touch=0.8)
    dark_oak = (0.05, 0.012, 0.004)
    m["receiver"] = surface("metal", (0.036, 0.037, 0.040), 0.46, 0.75, 0.75, (0.34, 0.335, 0.33), bump=0.00005, bump_scale=1300, rounding=0.0005, touch=0.6)
    m["cover"] = surface("metal", (0.041, 0.041, 0.043), 0.42, 0.75, 0.7, (0.42, 0.41, 0.40), bump=0.00004, bump_scale=1100, rounding=0.0005, touch=0.5)
    m["selector"] = surface("metal", (0.045, 0.045, 0.047), 0.42, 0.8, 0.85, (0.46, 0.45, 0.44), bump=0.00004, bump_scale=1300, rounding=0.0005)
    m["magazine"] = surface("metal", (0.040, 0.042, 0.046), 0.44, 0.75, 0.75, (0.40, 0.40, 0.40), bump=0.00005, bump_scale=1200, rounding=0.0005, touch=0.4)
    m["bolt"] = surface("steel", (0.34, 0.34, 0.35), 0.30, 1.0, 0.5, (0.68, 0.68, 0.68), bump=0.00002, pattern="brushed", rounding=0.0005)
    if black:
        m["wood"] = m["polymer"]
        m["grip"] = m["polymer"]
        m["magazine"] = surface("polymer", (0.026, 0.022, 0.020), 0.55, 0.0, 0.5, (0.09, 0.08, 0.075), bump=0.00009, bump_scale=1200, rounding=0.0006, touch=0.6)
    else:
        # Laminated birch below thick reddish varnish
        m["wood"] = surface("wood", (0.125, 0.043, 0.017), 0.34, 0.0, 0.45, (0.24, 0.125, 0.062), (dark_oak, 42.0, 0.09), bump=0.00010, pattern="rings", **oil)
        m["grip"] = surface("wood", (0.110, 0.037, 0.015), 0.36, 0.0, 0.45, (0.22, 0.11, 0.055), (dark_oak, 46.0, 0.10), bump=0.00010, pattern="rings", **oil)
    return m


def source(path, m):
    """All parts in the place, size and finish of the game."""
    with bpy.data.libraries.load(path) as (found, wanted):
        wanted.objects = list(PARTS)
    place = Matrix.Scale(SCALE, 4) @ Matrix.Translation((-MIDDLE, -HAND_Y, -HAND_Z))
    result = {}
    for item, (name, what) in zip(wanted.objects, PARTS.items()):
        bpy.context.scene.collection.objects.link(item)
        for modifier in item.modifiers:
            if modifier.type == "SUBSURF":
                modifier.levels = 1
        bpy.context.view_layer.update()
        mesh = bpy.data.meshes.new_from_object(item.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        mesh.transform(place @ item.matrix_world)
        bpy.data.objects.remove(item)
        finish, wish = what
        # Some parts of the source are inside out.
        shape = bmesh.new()
        shape.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(shape, faces=shape.faces)
        shape.to_mesh(mesh)
        shape.free()
        mesh.materials.clear()
        mesh.materials.append(m[finish])
        mesh.polygons.foreach_set("material_index", [0] * len(mesh.polygons))
        part = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(part)
        bpy.context.view_layer.objects.active = part
        weld = part.modifiers.new("weld", "WELD")
        weld.merge_threshold = 0.00002
        count = sum(len(face.vertices) - 2 for face in mesh.polygons)
        less = part.modifiers.new("less", "DECIMATE")
        less.ratio, less.use_collapse_triangulate = min(1.0, wish / count), True
        for modifier in ("weld", "less"):
            bpy.ops.object.modifier_apply(modifier=modifier)
        result[name] = part
    return result


def common(parts, m, black):
    """What both rifles have in addition to the source."""
    for part in MAGAZINE + BOLT:
        keep(parts[part])
    # The stamps in the floor of the magazine stand out too far in the source and look like teeth from the side.
    shift(parts["Cube.006"], 0, -0.0019, 0.0012)
    # In the source the front sight ends 5 mm below the rear one: seen along the barrel the notch would be empty.
    for part in ("Circle.017", "Circle.018", "Circle.019"):
        for vertex in parts[part].data.vertices:
            vertex.co.z += 0.0051 * min(1.0, max(0.0, (vertex.co.z - 0.068) / 0.0145))
            if part == "Circle.019":
                vertex.co.x *= 0.62
    # Steel plate at the end of the stock, black rubber at the plastic one
    paint(parts["Plane.010"], m["rubber" if black else "receiver"], lambda p, n: p.y < -0.2 and n.y < -0.85)
    # Bore, seen from the front
    return [lathe([(0.560, 0.0066), (0.5985, 0.0066), (0.5988, 0.0042), (0.5950, 0.0039), (0.5600, 0.0039)], AXIS, m["dark"], sides=20), sling_eye(-0.215, -0.0635, m, turn=-22)]


def rifle_heavy(parts, m):
    extra = common(parts, m, False)
    # Cut off at a slant, so the gas pushes the muzzle down
    nut = lathe([(0.588, 0.0088), (0.589, 0.0098), (0.612, 0.0098), (0.613, 0.0092), (0.613, 0.0050), (0.594, 0.0046)], AXIS, m["receiver"], sides=28)
    away = prism([(0.5965, AXIS + 0.014), (0.6165, AXIS - 0.0065), (0.63, AXIS - 0.0065), (0.63, AXIS + 0.014)], 0.05, m["receiver"])
    return [*extra, cut(nut, away), number("rifle_heavy", 0.037, 0.031, 0.0056, 0.0211, m)], (0, 0.612, AXIS)


def rifle_heavy_scoped(parts, m):
    extra = common(parts, m, True)
    # Long brake with one large opening on each side
    brake = lathe([(0.588, 0.0095), (0.589, 0.0108), (0.606, 0.0108), (0.607, 0.0122), (0.660, 0.0122), (0.662, 0.0108), (0.662, 0.0056), (0.640, 0.0052)], AXIS, m["receiver"], sides=32)
    cut(brake, bore(0.612, 0.6585, 0.0085, AXIS), slot(0.638, AXIS, 0.030, 0.0125, depth=0.1, r=0.004), slot(0.6165, AXIS + 0.009, 0.004, 0.004, x=0.008, depth=0.006, r=0.0019))
    # Foot riveted to the left side, and the arm that brings the sight over the cover. It can be taken off with the lever.
    foot = body([S(-0.036, 0.0165, 0.0375, 0.005, 0.0012), S(0.056, 0.0165, 0.0375, 0.005, 0.0012)], m["receiver"], x=-0.0232)
    arm = plate([(-0.030, 0.0145), (0.050, 0.0145), (0.052, 0.040), (0.044, 0.060), (0.046, 0.0965), (-0.036, 0.0965), (-0.034, 0.060), (-0.032, 0.040)], 0.0062, m["metal"], 0.0012, 2, x=-0.0285)
    cut(arm, slot(0.006, 0.066, 0.044, 0.016, x=-0.0285, depth=0.03, r=0.006), slot(0.006, 0.0465, 0.05, 0.0035, x=-0.032, depth=0.003))
    top = body([S(-0.052, 0.0912, 0.0968, 0.0455, 0.0014), S(0.062, 0.0912, 0.0968, 0.0455, 0.0014)], m["metal"], x=-0.0088)
    parts_of_mount = [foot, arm, top, *[bolt_head(y, 0.0265, 0.0316, m, 0.0042, -1) for y in (-0.018, 0.038)], lever([(-0.012, 0.022), (0.026, 0.0205), (0.0275, 0.0265), (0.0, 0.0305), (-0.012, 0.029)], 0.0325, m, grooves=3)]
    sight = scope(m, -0.095, 0.142, 0.1225, 0.0968, 0.0127, 0.0205, 0.018, (-0.030, 0.040), 0.018)
    return [*extra, brake, *parts_of_mount, sight, number("rifle_heavy_scoped", 0.006, 0.0855, 0.0052, 0.0317, m)], (0, 0.662, AXIS)


BUILDERS = {"rifle_heavy": rifle_heavy, "rifle_heavy_scoped": rifle_heavy_scoped}


def main():
    arguments = sys.argv[1:]
    fast = "--fast" in arguments
    arguments = [one for one in arguments if one != "--fast"]
    path, folder, *names = arguments
    for name in names or BUILDERS:
        reset()
        m = finishes(name != "rifle_heavy")
        parts = source(os.path.abspath(path), m)
        extra, muzzle = BUILDERS[name](parts, m)
        item = join([*parts.values(), *flat(extra)], weighted=True, clean=True)
        support = (0, 0.300, 0.0095)
        touched(m.values(), [(0, -0.01, -0.03), support])
        item.name = name
        bpy.context.scene.cycles.samples = 3 if fast else 6
        bake(item, name, 1024 if fast else 2048)
        anchor("muzzle", muzzle, item)
        anchor("support_hand", support, item)
        close_pictures(os.path.abspath(folder), name)
        target = os.path.join(os.path.abspath(folder), f"{name}.glb")
        export(target, export_image_quality=84)
        weapon_split.split(target)
        print(name, triangles(item), "triangles")


if __name__ == "__main__":
    main()
