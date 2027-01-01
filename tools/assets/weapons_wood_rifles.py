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
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import weapon_details  # noqa: E402
import weapon_parts  # noqa: E402
import weapon_split  # noqa: E402
from modeling import anchor, bake, export, join, keep, plate, preview, reset, show, surface, touched, triangles, use_etching  # noqa: E402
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
    "Cube.016": ("bolt", 650), "Cube.011": ("selector", 320), "Circle.033": ("selector", 800), "Plane.001": ("receiver", 600), "Plane": ("blued", 260), "Plane.002": ("receiver", 160), "Cube.008": ("receiver", 80),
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
    m["honey"] = surface("wood", (0.185, 0.088, 0.034), 0.42, 0.0, 0.45, (0.30, 0.17, 0.085), (dark_oak, 40.0, 0.10), bump=0.00011, pattern="rings", **oil)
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


def pressed_ribs(cover, places, material, width=0.0052, height=0.0011, reach=62):
    """Ribs across the cover that make its thin sheet stiff. They follow its shape, which is taken from the source."""
    tree = BVHTree.FromPolygons([v.co for v in cover.data.vertices], [tuple(face.vertices) for face in cover.data.polygons])
    middle, items = 0.056, []
    for y in places:
        rings = []
        for i in range(23):
            t = -1 + 2 * i / 22
            way = Vector((math.sin(math.radians(reach * t)), 0, math.cos(math.radians(reach * t))))
            hit = tree.ray_cast(Vector((0, y, middle)) + way * 0.07, -way)[0]
            if hit is None:
                continue
            # Both ends run out flat.
            end = min(1.0, (1 - abs(t)) * 5) ** 0.5
            rings.append([hit + way * (height * max(end, 0.05) * math.sin(a) - 0.0003) + Vector((0, width / 2 * (0.35 + 0.65 * end) * math.cos(a), 0)) for a in (math.pi * k / 8 for k in range(9))])
        items.append(loft(rings, material, "rib"))
    return items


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
    return [*pressed_ribs(parts["Cube.010"], [0.03 + i * 0.0225 for i in range(7)], m["cover"]), lathe([(0.560, 0.0066), (0.5985, 0.0066), (0.5988, 0.0042), (0.5950, 0.0039), (0.5600, 0.0039)], AXIS, m["dark"], sides=20), sling_eye(-0.215, -0.0635, m, turn=-22)]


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
    return [*extra, brake, *parts_of_mount, sight], (0, 0.662, AXIS)


# What the cheap relative does not take from the source: wooden parts, magazine, both sights and the rod below the barrel.
OTHER_PARTS = ("Plane.010", "Circle.010", "Circle.007", "clip", "Cube.006", "Circle.017", "Circle.018", "Circle.019", "Circle.020", "Circle.029", "Plane.005", "Cube.014", "Circle.039", "Circle.030", "Plane.006", "Circle.025", "Circle.026", "Circle.027", "Circle.037", "Circle.038", "Circle.035", "Circle.011")


def rifle_budget(parts, m):
    """Cheap relative: the same mechanism with a frame of tubes as stock, a round ribbed handguard, sights with a hole and a longer, slimmer magazine."""
    for name in OTHER_PARTS:
        bpy.data.objects.remove(parts.pop(name))
    for name in BOLT:
        keep(parts[name])
    m["wood"] = m["honey"]
    paint(parts["Plane.003"], m["polymer"], lambda p, n: True)
    # Shorter barrel with a cage at its end
    extra = [barrel([(0.37, 0.0086), (0.45, 0.0084), (0.5405, 0.0078)], AXIS, m["blued"], 0.0032, sides=28), flash_hider(0.539, 0.589, 0.0109, AXIS, m, 6, 0.0032), lathe([(0.5325, 0.0085), (0.5333, 0.0102), (0.5385, 0.0102), (0.539, 0.0088)], AXIS, m["receiver"], sides=24)]
    # Handguard: wood, wide in the middle, with a groove for the fingers and slots for the heat
    guard = body([S(0.2285, 0.0085, 0.0885, 0.0365, 0.0145, 0.0372, 0.0155), S(0.2385, 0.0045, 0.0915, 0.0428, 0.0165, 0.0438, 0.0185), S(0.3, 0.0028, 0.0925, 0.0452, 0.0175, 0.0462, 0.0195), S(0.372, 0.0045, 0.0912, 0.0432, 0.0168, 0.0442, 0.0188), S(0.3835, 0.0105, 0.0872, 0.0365, 0.0145, 0.0372, 0.0158)], m["wood"], 4, 5, 0.002)
    cut(guard, *[slot(0.306, 0.0585, 0.128, 0.0062, x=side * 0.0245, depth=0.0085, r=0.003) for side in (-1, 1)], *[slot(0.2625 + i * 0.0295, 0.0745, 0.0165, 0.0062, x=side * 0.0225, depth=0.0135, r=0.003) for side in (-1, 1) for i in range(4)])
    extra += [guard, body([S(0.3825, 0.0095, 0.0885, 0.0375, 0.0148, 0.0382, 0.0162), S(0.3885, 0.0115, 0.0868, 0.0352, 0.0142, 0.0358, 0.0152)], m["receiver"], steps=5)]
    extra += [body([S(0.2225, 0.0075, 0.0895, 0.0378, 0.0148, 0.0385, 0.0162), S(0.2295, 0.0075, 0.0895, 0.0378, 0.0148, 0.0385, 0.0162)], m["receiver"], steps=5)]
    # Front sight on the gas block: post in a ring
    top = 0.1085
    extra += [body([S(0.4525, 0.0755, 0.0925, 0.0088, 0.0015, 0.0165, 0.0012, 0.12), S(0.4785, 0.0755, 0.0925, 0.0088, 0.0015, 0.0165, 0.0012, -0.12)], m["receiver"]), ring((0, 0.4655, top - 0.0005), 0.0112, 0.0092, 0.0095, m["receiver"], 32), shift(upright(lathe([(0.088, 0.0034), (0.0995, 0.0034), (0.1002, 0.0011), (top, 0.001)], 0, m["steel"], sides=14)), y=0.4655)]
    # Rear sight at the end of the cover
    extra += [body([S(-0.0515, 0.0725, 0.0885, 0.0225, 0.003), S(-0.0115, 0.0745, 0.0885, 0.0225, 0.003)], m["receiver"], steps=3)]
    extra += ghost_ring(-0.0315, 0.0885, top, m, "receiver", wings=0.0102)
    # Stock: hinge with its catch, two tubes that meet in the shoulder plate, a bent rod between them
    extra.append(body([S(-0.1, 0.0065, 0.0525, 0.0352, 0.0055), S(-0.052, 0.0055, 0.0542, 0.0372, 0.0055)], m["receiver"], steps=4))
    extra += [body([S(-0.1185, 0.0045, 0.0545, 0.0335, 0.0065), S(-0.0985, 0.0035, 0.0555, 0.0365, 0.0065)], m["receiver"], steps=4), shift(upright(lathe([(0.0005, 0.0058), (0.001, 0.0066), (0.0585, 0.0066), (0.059, 0.0058)], 0, m["steel"], sides=20)), x=0.0165, y=-0.1185), button(-0.1095, 0.0215, 0.0175, m, -1, 0.0105, 0.0125)]
    extra += [wire([Vector(p) for p in ((0, -0.112, 0.0435), (0, -0.2, 0.0425), (0, -0.3115, 0.041))], 0.0088, m["receiver"], 24), wire([Vector(p) for p in ((0, -0.112, 0.0145), (0, -0.1445, 0.0125), (0, -0.2, -0.0085), (0, -0.2865, -0.0425), (0, -0.3115, -0.0465))], 0.0072, m["receiver"], 20), wire([Vector(p) for p in ((0, -0.2025, 0.0385), (0, -0.2075, 0.0145), (0, -0.2135, -0.0105))], 0.0042, m["receiver"], 14)]
    extra += [body([S(-0.3215, -0.0665, 0.0565, 0.0285, 0.0105, 0.0285, 0.0125), S(-0.3105, -0.0645, 0.0545, 0.0245, 0.0095, 0.0245, 0.0115)], m["receiver"], steps=5), pad(-0.3205, -0.0672, 0.0572, 0.0292, m, thick=0.0085, grooves=6, r=0.0115), sling_eye(-0.2655, -0.0405, m, turn=-22)]
    # Magazine for the small cartridge
    extra += [magazine(m, 0.1215, 0.026, 0.204, 0.0615, 0.0236, 24, 6, "steel", "magazine", "magazine", 0.036, (0.003, 0.0014, 0.005)), number("rifle_budget", 0.037, 0.031, 0.0056, 0.0211, m)]
    return extra, (0, 0.5905, AXIS)


BUILDERS = {"rifle_heavy": rifle_heavy, "rifle_heavy_scoped": rifle_heavy_scoped, "rifle_budget": rifle_budget}


def main():
    arguments_ = sys.argv[1:]
    arguments = [one for one in arguments_ if one != "--shapes"]
    fast = "--fast" in arguments
    arguments = [one for one in arguments if one != "--fast"]
    path, folder, *names = arguments
    for name in names or BUILDERS:
        reset()
        use_etching(None)
        weapon_parts.DRAWN.clear()
        if "--shapes" not in arguments_:
            # First version only for the size and the places of the letters, see weapon_details.py
            weapon_parts.MARKS.clear()
            m = finishes(name != "rifle_heavy")
            parts = source(os.path.abspath(path), m)
            extra = list(flat(BUILDERS[name](parts, m)[0]))
            etching = weapon_details.etching(name, join([*parts.values(), *extra]))
            reset()
            use_etching(etching)
            weapon_parts.DRAWN.append(name)
        m = finishes(name != "rifle_heavy")
        parts = source(os.path.abspath(path), m)
        extra, muzzle = BUILDERS[name](parts, m)
        if "--shapes" in arguments_:
            item = join([*parts.values(), *flat(extra)], weighted=True, clean=True)
            for slot_ in item.material_slots:
                show(slot_.material)
            preview(os.path.join(os.path.abspath(folder), f"{name}.png"), (0, 0.13, 0.0), 1.9)
            continue
        item = join([*parts.values(), *flat(extra)], weighted=True, clean=True)
        support = (0, 0.300, 0.0095)
        touched(m.values(), [(0, -0.01, -0.03), support])
        item.name = name
        bpy.context.scene.cycles.samples = 2
        bake(item, name, 1024 if fast else 4096)
        anchor("muzzle", muzzle, item)
        anchor("support_hand", support, item)
        close_pictures(os.path.abspath(folder), name)
        target = os.path.join(os.path.abspath(folder), f"{name}.glb")
        export(target, export_image_quality=84)
        weapon_split.split(target)
        print(name, triangles(item), "triangles")


if __name__ == "__main__":
    main()
