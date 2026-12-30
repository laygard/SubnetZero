"""Builds the power-ups and curses: a glowing sign inside of a cage.

Usage: python props_powerups.py <output folder> [--preview folder] [name ...]
Good ones sit in a round cage of bright metal, bad ones in a black one with six corners and thorns.
Those that are drawn by lot show a question mark on a black coin in a golden ring. So the shape alone tells them apart, also without colors.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import moved, surfaces, turned  # noqa: E402
from props_flags import finish  # noqa: E402

RADIUS, HALF = 0.3, 0.33  # of the cage, the origin lies in the middle


def materials():
    return surfaces() | {
        "silver": surface("silver", (0.55, 0.57, 0.6), 0.32, 1.0, 0.5, (0.8, 0.82, 0.85), bump=0.0002, bump_scale=250),
        "gold": surface("gold", (0.6, 0.38, 0.08), 0.3, 1.0, 0.4, (0.8, 0.6, 0.25)),
        "black": surface("black", (0.035, 0.03, 0.04), 0.5, 0.7, 0.7, (0.2, 0.17, 0.22), bump=0.0008, bump_scale=90),
    }


def glowing(name, color, strength=0.85):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    node = material.node_tree.nodes["Principled BSDF"]
    # Almost black below, otherwise the sun washes the color out.
    node.inputs["Base Color"].default_value = (*(c * 0.05 for c in color), 1)
    node.inputs["Roughness"].default_value = 0.4
    node.inputs["Emission Color"].default_value = (*color, 1)
    node.inputs["Emission Strength"].default_value = strength
    return material


def bar(points, radius, material, sides=10):
    """A round bar along a line with corners."""
    curve = bpy.data.curves.new("bar", "CURVE")
    curve.dimensions, curve.bevel_depth, curve.bevel_resolution, curve.use_fill_caps = "3D", radius, sides // 4, True
    line = curve.splines.new("POLY")
    line.points.add(len(points) - 1)
    for point, place in zip(line.points, points):
        point.co = (*place, 1)
    item = bpy.data.objects.new("bar", curve)
    bpy.context.scene.collection.objects.link(item)
    mesh = bpy.data.meshes.new_from_object(item)
    bpy.data.objects.remove(item)
    mesh.materials.clear()
    mesh.materials.append(material)
    mesh.shade_smooth()
    result = bpy.data.objects.new("bar", mesh)
    bpy.context.scene.collection.objects.link(result)
    return result


def around(radius, degrees, z):
    return (radius * math.cos(math.radians(degrees)), radius * math.sin(math.radians(degrees)), z)


def good_cage(m):
    parts = []
    for side in (-1, 1):
        parts += moved([ring((0, 0, 0), RADIUS, RADIUS - 0.045, 0.042, m["silver"], 56)],
                       Matrix.Translation((0, 0, side * (HALF - 0.03))) @ Matrix.Rotation(math.radians(90), 4, "X"))
    for i in range(3):
        a = 120 * i + 30
        # Bent outwards like the ribs of a lantern.
        line = [around(RADIUS - 0.02 + 0.075 * math.sin(math.pi * k / 12), a, (k / 6 - 1) * (HALF - 0.03)) for k in range(13)]
        parts.append(bar(line, 0.013, m["silver"]))
        for side in (-1, 1):
            clip = box((0, 0, 0), (0.05, 0.036, 0.075), m["rubber"], 0.006)
            clip.data.transform(Matrix.Translation(around(RADIUS + 0.003, a, side * (HALF - 0.035))) @ Matrix.Rotation(math.radians(a), 4, "Z"))
            parts.append(clip)
    return parts


def good_lights(light):
    items = []
    for i in range(3):
        for side in (-1, 1):
            item = box((0, 0, 0), (0.012, 0.018, 0.045), light, 0.003)
            item.data.transform(Matrix.Translation(around(RADIUS + 0.028, 120 * i + 30, side * (HALF - 0.035))) @ Matrix.Rotation(math.radians(120 * i + 30), 4, "Z"))
            items.append(item)
    return items


def spike(m, place, direction, length, radius=0.016):
    way = Vector(direction).normalized()
    item = turned([(0, radius), (length * 0.3, radius * 0.75), (length, 0.0012)], m["black"], sides=8)
    item.data.transform(Matrix.Translation(place) @ Vector((0, 0, 1)).rotation_difference(way).to_matrix().to_4x4())
    return item


def bad_cage(m):
    parts = []
    for side in (-1, 1):
        corners = [around(RADIUS, 60 * i, side * (HALF - 0.04)) for i in range(7)]
        for a, b in zip(corners, corners[1:]):
            parts.append(bar([a, b], 0.019, m["black"], 8))
        for i in range(6):
            parts.append(spike(m, corners[i], around(1, 60 * i, side * 0.75), 0.13, 0.021))
    for i in range(6):
        # Lightning from one ring to the other, every second one mirrored.
        turn = 1 if i % 2 else -1
        steps = [(-1, 0), (-0.5, 13), (-0.2, -9), (0.25, 11), (0.55, -10), (1, 0)]
        line = [around(RADIUS + (0.02 if k % 2 else -0.012), 60 * i + turn * shift, height * (HALF - 0.04)) for k, (height, shift) in enumerate(steps)]
        parts.append(bar(line, 0.0115, m["black"], 8))
        for k in (1, 4):
            parts.append(spike(m, line[k], around(1, 60 * i + turn * steps[k][1] * 3, 0.3 if k == 4 else -0.3), 0.085, 0.012))
    return parts


def random_cage(m):
    """A black coin with a golden rim inside of a larger ring. Nothing is in front of the sign."""
    parts = moved([turned([(-0.014, 0.225), (0.014, 0.225)], m["black"], sides=64, bevel=0.003)], Matrix.Rotation(math.radians(90), 4, "X"))
    parts += [ring((0, 0, 0), 0.25, 0.218, 0.06, m["gold"], 72), ring((0, 0, 0), RADIUS + 0.045, RADIUS + 0.018, 0.03, m["gold"], 72)]
    for i in range(8):
        a = math.radians(45 * i)
        parts.append(bar([(r * math.cos(a), 0, r * math.sin(a)) for r in (0.245, RADIUS + 0.025)], 0.011, m["gold"]))
    return parts


def flat(points, material, thick=0.045):
    """A sign that stands upright, points are (x, z) in meters."""
    return moved([plate(points, thick, material, 0.007)], Matrix.Rotation(math.radians(-90), 4, "Z"))[0]


def arrow(material, x, z, degrees, length=0.24, width=0.05, head=0.13):
    points = [(-width / 2, -length / 2), (width / 2, -length / 2), (width / 2, length / 2 - head * 0.8), (head / 2, length / 2 - head * 0.8), (0, length / 2),
              (-head / 2, length / 2 - head * 0.8), (-width / 2, length / 2 - head * 0.8)]
    return moved([flat(points, material)], Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(degrees), 4, "Y"))[0]


def shield(g):
    outer = [(0, 0.17), (0.07, 0.14), (0.14, 0.13), (0.135, -0.01), (0.09, -0.11), (0, -0.18), (-0.09, -0.11), (-0.135, -0.01), (-0.14, 0.13), (-0.07, 0.14)]
    return [flat(outer, g, 0.035), flat([(x * 0.62, z * 0.62) for x, z in outer], g, 0.075)]


def health(g):
    return [flat([(-0.05, 0.16), (0.05, 0.16), (0.05, 0.05), (0.16, 0.05), (0.16, -0.05), (0.05, -0.05), (0.05, -0.16), (-0.05, -0.16), (-0.05, -0.05), (-0.16, -0.05),
                  (-0.16, 0.05), (-0.05, 0.05)], g, 0.06)]


def speed(g):
    chevron = [(-0.15, -0.07), (0, 0.07), (0.15, -0.07), (0.15, 0.0), (0, 0.14), (-0.15, 0.0)]
    return [flat([(x, z + shift) for x, z in chevron], g, 0.055) for shift in (0.02, -0.12)]


def damage(g):
    return [flat([((0.18 if i % 2 == 0 else 0.085) * math.sin(math.pi * i / 8), (0.18 if i % 2 == 0 else 0.085) * math.cos(math.pi * i / 8)) for i in range(16)], g, 0.06)]


def inverted(g):
    return [arrow(g, -0.075, 0.02, 0, 0.27), arrow(g, 0.075, -0.02, 180, 0.27)]


def single_shot(g):
    return [turned([(-0.17, 0.052), (-0.145, 0.052), (-0.14, 0.04), (-0.125, 0.04), (-0.12, 0.05), (0.03, 0.05)], g, sides=24, bevel=0.003),
            turned([(0.042, 0.043), (0.1, 0.037), (0.15, 0.02), (0.175, 0.004)], g, sides=24)]


def spread(g):
    return [arrow(g, 0, 0.03, 0, 0.27, 0.04, 0.11), arrow(g, -0.1, 0.0, -38, 0.25, 0.04, 0.11), arrow(g, 0.1, 0.0, 38, 0.25, 0.04, 0.11)]


def question(g):
    """One on each side, so it can be read from both while it turns."""
    parts = []
    for turn in (0, 180):
        arc = [(0.075 * math.cos(math.radians(a)), 0.068 + 0.075 * math.sin(math.radians(a))) for a in range(175, -46, -13)]
        line = [(x, -0.024, z) for x, z in arc + [(0.012, -0.022), (0, -0.05), (0, -0.075)]]
        dot = bar([(0, -0.024, -0.118), (0, -0.024, -0.152)], 0.022, g, 16)
        parts += moved([bar(line, 0.021, g, 16), dot], Matrix.Rotation(math.radians(turn), 4, "Z"))
    return parts


KINDS = {
    "shield": (shield, good_cage, (0.0, 0.5, 1.0)), "health": (health, good_cage, (0.02, 0.9, 0.08)), "speed": (speed, good_cage, (1.0, 0.55, 0.0)),
    "damage": (damage, good_cage, (1.0, 0.07, 0.0)), "inverted": (inverted, bad_cage, (1.0, 0.0, 0.55)), "single_shot": (single_shot, bad_cage, (1.0, 0.0, 0.55)),
    "spread": (spread, bad_cage, (1.0, 0.0, 0.55)), "random": (question, random_cage, (0.45, 0.16, 1.0)),
}


if __name__ == "__main__":
    arguments = sys.argv[1:]
    target = os.path.abspath(arguments.pop(0))
    images = None
    if "--preview" in arguments:
        place = arguments.index("--preview")
        images = os.path.abspath(arguments[place + 1])
        del arguments[place:place + 2]
    for kind, (sign, cage, color) in KINDS.items():
        if arguments and kind not in arguments:
            continue
        reset()
        light = glowing("sign", color)
        extra = [lambda: join(sign(light) + (good_lights(light) if cage is good_cage else []))]
        finish(f"power_{kind}", cage(materials()), extra, target, images, (0, 0, 0), 1.7)
