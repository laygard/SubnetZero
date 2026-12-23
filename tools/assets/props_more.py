"""Builds more loose decoration: offices, workshops and storage corners.

Usage: python props_more.py <output folder> [--preview folder] [object ...]
The origin is on the ground in the middle. In Blender the front looks towards +Y.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import main, moved, surfaces, turned  # noqa: E402


def more_surfaces():
    steel_wear = (0.4, 0.39, 0.37)
    return surfaces() | {
        "black": surface("black_plastic", (0.03, 0.031, 0.034), 0.6, 0.0, 0.4, (0.11, 0.11, 0.11), bump=0.0002, bump_scale=500),
        "fabric": surface("fabric", (0.045, 0.06, 0.085), 0.95, 0.0, 0.2, (0.1, 0.12, 0.15), bump=0.0009, bump_scale=420),
        "light": surface("light_paint", (0.42, 0.44, 0.44), 0.5, 0.1, 0.8, steel_wear, bump=0.0002, bump_scale=300),
        "beige": surface("beige", (0.52, 0.5, 0.45), 0.55, 0.0, 0.3, (0.3, 0.29, 0.27), bump=0.0002, bump_scale=400),
        "yellow": surface("yellow", (0.72, 0.45, 0.02), 0.5, 0.0, 0.5, (0.45, 0.32, 0.1), bump=0.0002, bump_scale=300),
        "dark_green": surface("dark_green", (0.02, 0.09, 0.06), 0.5, 0.0, 0.5, (0.1, 0.18, 0.14), bump=0.0002, bump_scale=300),
        "screen": surface("screen", (0.008, 0.012, 0.018), 0.16, 0.0),
        "board": surface("cardboard", (0.4, 0.26, 0.14), 0.9, 0.0, 0.5, (0.52, 0.38, 0.24), bump=0.0004, bump_scale=180),
        "tape": surface("tape", (0.5, 0.37, 0.2), 0.35, 0.0),
        "paper": surface("paper", (0.7, 0.69, 0.64), 0.9, 0.0, bump=0.0003, bump_scale=500),
        "pine": surface("pine", (0.46, 0.33, 0.19), 0.85, 0.0, 0.4, (0.55, 0.43, 0.28), ((0.32, 0.2, 0.1), 26.0, 0.1), bump=0.0008, bump_scale=120),
        "water": surface("water", (0.2, 0.42, 0.58), 0.15, 0.0),
        "glass": surface("bottle_glass", (0.02, 0.1, 0.035), 0.12, 0.0),
        "ceramic": surface("ceramic", (0.62, 0.6, 0.55), 0.22, 0.0, 0.3, (0.4, 0.38, 0.35)),
        "glaze": surface("glaze", (0.05, 0.16, 0.24), 0.2, 0.0),
    }


def at(items, x=0.0, y=0.0, z=0.0, turn=0.0):
    return moved(items, Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "Z"))


def rod(a, b, radius, material, sides=10):
    """Round bar between two points."""
    a, b = Vector(a), Vector(b)
    way = b - a
    return moved(peg((0, 0, 0), radius, way.length, material, axis="Y", sides=sides, bevel=radius * 0.15),
                 Matrix.Translation((a + b) / 2) @ way.to_track_quat("Y", "Z").to_matrix().to_4x4())


def bend(points, radius, material, sides=10):
    """Bar or hose along several points, without gaps at the corners."""
    points = [Vector(p) for p in points]
    ways = [(b - a).normalized() for a, b in zip(points, points[1:])]
    side = ways[0].orthogonal().normalized()
    bm = bmesh.new()
    rings = []
    for i, point in enumerate(points):
        before, after = ways[max(i - 1, 0)], ways[min(i, len(ways) - 1)]
        way = (before + after).normalized()
        side = (side - way * side.dot(way)).normalized()
        across = way.cross(side)
        rings.append([bm.verts.new(point + (side * math.cos(a) + across * math.sin(a)) * radius) for a in (2 * math.pi * k / sides for k in range(sides))])
    for a, b in zip(rings, rings[1:]):
        for k in range(sides):
            bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("bend")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(material)
    item = bpy.data.objects.new("bend", mesh)
    bpy.context.scene.collection.objects.link(item)
    return [item]


# ---------- Office ----------

def desk(m):
    parts = [box((0, 0, 0.722), (1.4, 0.7, 0.036), m["wood"], 0.004)]
    for x in (-0.65, 0.65):
        parts += [box((x, 0, 0.35), (0.04, 0.06, 0.708), m["metal"], 0.004), box((x, 0, 0.015), (0.045, 0.62, 0.03), m["metal"], 0.005), box((x, 0, 0.69), (0.04, 0.6, 0.03), m["metal"], 0.004)]
    parts.append(box((0, 0.24, 0.5), (1.26, 0.018, 0.34), m["light"], 0.003))
    parts.append(box((0.41, -0.03, 0.44), (0.4, 0.5, 0.5), m["light"], 0.005))
    for z in (0.275, 0.44, 0.605):
        parts += [box((0.41, -0.284, z), (0.385, 0.016, 0.152), m["light"], 0.004), box((0.41, -0.298, z + 0.03), (0.13, 0.016, 0.014), m["metal"], 0.003)]
    return parts


def table_small(m):
    parts = [turned([(0.524, 0.29), (0.53, 0.3), (0.545, 0.3), (0.55, 0.296)], m["pine"], sides=48), turned([(0.02, 0.028), (0.525, 0.024)], m["metal"], sides=20),
             turned([(0.0, 0.2), (0.012, 0.2), (0.022, 0.05), (0.05, 0.034)], m["metal"], sides=40), turned([(0.505, 0.1), (0.525, 0.12)], m["metal"], sides=24)]
    return parts


def office_chair(m):
    parts = [box((0, 0.01, 0.485), (0.48, 0.46, 0.075), m["fabric"], 0.03), box((0, 0, 0.44), (0.3, 0.3, 0.03), m["black"], 0.006), turned([(0.3, 0.03), (0.44, 0.03)], m["black"], sides=16), turned([(0.09, 0.022), (0.32, 0.022)], m["steel"], sides=14)]
    parts += moved(plate([(-0.03, -0.26), (0.03, -0.26), (0.045, 0.0), (0.02, 0.25), (-0.03, 0.25), (-0.015, 0.0)], 0.43, m["fabric"], 0.022, 2), Matrix.Translation((0, -0.235, 0.77)) @ Matrix.Rotation(math.radians(-6), 4, "X"))
    parts += bend([(0, -0.1, 0.44), (0, -0.27, 0.45), (0, -0.29, 0.52), (0, -0.265, 0.72)], 0.018, m["black"], 10)
    parts.append(turned([(0.075, 0.035), (0.12, 0.035)], m["black"], sides=14))
    for i in range(5):
        leg = [box((0, 0.15, 0.085), (0.04, 0.26, 0.026), m["black"], 0.006, -6), peg((0, 0.275, 0.028), 0.028, 0.036, m["rubber"], sides=12, bevel=0.004), box((0, 0.27, 0.06), (0.012, 0.03, 0.035), m["black"], 0.003)]
        parts += at(leg, turn=i * 72 + 18)
    for x in (-0.265, 0.265):
        parts += [box((x, 0.01, 0.69), (0.05, 0.25, 0.026), m["black"], 0.008), box((x, 0.0, 0.57), (0.018, 0.05, 0.22), m["black"], 0.005), box((x * 0.86, 0, 0.462), (0.09, 0.05, 0.016), m["black"], 0.004)]
    return parts


def monitor(m):
    screen = [box((0, 0, 0.27), (0.55, 0.026, 0.325), m["black"], 0.006), box((0, 0.0125, 0.275), (0.522, 0.004, 0.29), m["screen"], 0.001), box((0, -0.02, 0.26), (0.3, 0.03, 0.18), m["black"], 0.01)]
    parts = at(screen, y=0.02)
    parts += [box((0, -0.03, 0.14), (0.06, 0.018, 0.25), m["black"], 0.005), box((0, -0.01, 0.008), (0.24, 0.17, 0.016), m["black"], 0.007, 0, 3), box((0.24, 0.035, 0.116), (0.012, 0.004, 0.005), m["white"], 0.001)]
    return parts


def desk_lamp(m):
    parts = [turned([(0.0, 0.08), (0.016, 0.08), (0.026, 0.07), (0.03, 0.02)], m["dark_green"], y=-0.07, sides=36), turned([(0.02, 0.012), (0.05, 0.012)], m["steel"], y=-0.07, sides=14)]
    parts += rod((0, -0.07, 0.04), (0, -0.14, 0.24), 0.006, m["steel"]) + rod((0, -0.14, 0.24), (0, 0.04, 0.41), 0.006, m["steel"])
    parts += [peg((0, -0.14, 0.24), 0.013, 0.03, m["black"], sides=16), peg((0, 0.04, 0.41), 0.012, 0.028, m["black"], sides=16)]
    shade = [turned([(-0.075, 0.078), (-0.07, 0.081), (-0.01, 0.05), (0.02, 0.03), (0.036, 0.024)], m["dark_green"], hole=0.0, sides=36), turned([(-0.085, 0.0), (-0.082, 0.02), (-0.07, 0.026)], m["ceramic"], sides=16)]
    parts += moved(shade, Matrix.Translation((0, 0.075, 0.395)) @ Matrix.Rotation(math.radians(24), 4, "X"))
    return parts


def waste_bin(m):
    parts = [turned([(0.0, 0.108), (0.008, 0.112), (0.3, 0.142), (0.308, 0.15), (0.32, 0.15)], m["black"], hole=0.138, sides=40)]
    for i, (x, y, z, turn) in enumerate(((0.03, 0.02, 0.27, 20), (-0.05, -0.03, 0.275, 60), (0.01, -0.06, 0.262, 110), (-0.02, 0.07, 0.265, 170))):
        ball = bmesh.new()
        bmesh.ops.create_icosphere(ball, subdivisions=2, radius=0.05)
        rng = random.Random(i)
        for v in ball.verts:
            v.co *= 0.78 + 0.4 * rng.random()
        mesh = bpy.data.meshes.new("paper")
        ball.to_mesh(mesh)
        ball.free()
        mesh.materials.append(m["paper"])
        item = bpy.data.objects.new("paper", mesh)
        bpy.context.scene.collection.objects.link(item)
        parts += at(item, x, y, z, turn)
    return parts


def water_cooler(m):
    parts = [box((0, 0, 0.41), (0.31, 0.31, 0.8), m["light"], 0.02, 0, 3), box((0, 0.153, 0.63), (0.25, 0.012, 0.24), m["black"], 0.006), box((0, 0.165, 0.5), (0.2, 0.06, 0.016), m["steel"], 0.004), box((0, 0.156, 0.26), (0.24, 0.01, 0.36), m["light"], 0.005)]
    for x, name in ((-0.05, "blue"), (0.05, "red")):
        parts += [peg((x, 0.175, 0.67), 0.012, 0.04, m["white"], axis="Y", sides=14), box((x, 0.19, 0.69), (0.022, 0.022, 0.02), m[name], 0.004)]
    parts += [turned([(0.8, 0.09), (0.83, 0.09), (0.85, 0.06)], m["black"], sides=32),
              turned([(0.83, 0.045), (0.87, 0.06), (0.9, 0.125), (0.94, 0.137), (1.0, 0.137), (1.01, 0.132), (1.03, 0.132), (1.04, 0.137), (1.12, 0.137), (1.13, 0.132), (1.15, 0.132), (1.16, 0.137), (1.19, 0.134), (1.2, 0.12)], m["water"], sides=40)]
    return parts


def binders(m):
    """Folders in a row, one of them leans."""
    parts = []
    x = -0.17
    for i, name in enumerate(("blue", "metal", "red", "blue", "dark_green")):
        wide = 0.062 if i % 2 else 0.054
        lean = 9 if i == 4 else 0
        item = [box((0, 0, 0.158), (wide, 0.28, 0.316), m[name], 0.004), box((0, 0.1405, 0.2), (wide * 0.7, 0.002, 0.13), m["paper"], 0.0005), box((0, -0.004, 0.158), (wide * 0.72, 0.276, 0.322), m["paper"], 0.002),
                *moved(ring((0, 0.139, 0), 0.012, 0.008, 0.006, m["steel"], sides=14), Matrix.Translation((0, 0.002, 0.07)))]
        parts += moved(item, Matrix.Translation((x + wide / 2 + (0.052 if lean else 0), 0, 0)) @ Matrix.Rotation(math.radians(-lean), 4, "Y"))
        x += wide + 0.002
    return parts


def mug(m):
    parts = [turned([(0.0, 0.034), (0.004, 0.038), (0.02, 0.041), (0.03, 0.041)], m["glaze"], sides=36), turned([(0.03, 0.041), (0.092, 0.041), (0.095, 0.0395)], m["ceramic"], hole=0.037, sides=36), turned([(0.07, 0.037), (0.073, 0.037)], m["soil"], sides=28)]
    handle = [(0.038 + 0.027 * math.sin(math.pi * i / 12), 0, 0.05 - 0.027 * math.cos(math.pi * i / 12)) for i in range(13)]
    return parts + bend(handle, 0.0055, m["ceramic"], 8)


def bottle(m):
    return [turned([(0.0, 0.03), (0.004, 0.036), (0.012, 0.0375), (0.17, 0.0375), (0.195, 0.033), (0.215, 0.018), (0.23, 0.0145), (0.268, 0.0135)], m["glass"], sides=32),
            turned([(0.05, 0.038), (0.135, 0.038)], m["paper"], sides=32), turned([(0.262, 0.0155), (0.274, 0.0155), (0.28, 0.013)], m["yellow"], sides=20), turned([(0.066, 0.0383), (0.082, 0.0383)], m["red"], sides=32)]


# ---------- Workshop and storage ----------

def stool(m):
    parts = [turned([(0.568, 0.158), (0.574, 0.165), (0.594, 0.165), (0.6, 0.158)], m["pine"], sides=40), turned([(0.55, 0.14), (0.57, 0.14)], m["red"], sides=32)]
    for i in range(4):
        a = math.radians(45 + 90 * i)
        c, s = math.cos(a), math.sin(a)
        parts += rod((0.12 * c, 0.12 * s, 0.56), (0.175 * c, 0.175 * s, 0.008), 0.0125, m["red"], 12)
        parts.append(turned([(0.0, 0.017), (0.02, 0.017)], m["rubber"], 0.175 * c, 0.175 * s, sides=12))
    parts += moved(ring((0, 0, 0), 0.168, 0.15, 0.014, m["steel"], sides=36), Matrix.Translation((0, 0, 0.2)) @ Matrix.Rotation(math.radians(90), 4, "X"))
    return parts


def _carton(m, wide, deep, high, label=True):
    parts = [box((0, 0, high / 2), (wide, deep, high), m["board"], 0.004), box((0, 0, high + 0.0005), (wide * 1.001, 0.048, 0.002), m["tape"], 0.0006)]
    for x in (-1, 1):
        parts.append(box((x * wide / 2, 0, high - 0.035), (0.002, 0.048, 0.07), m["tape"], 0.0006))
    parts.append(box((0, 0, high - 0.0006), (wide * 0.995, 0.003, 0.003), m["soil"], 0.0005))
    if label:
        parts += [box((wide * 0.2, deep / 2, high * 0.6), (0.11, 0.002, 0.075), m["paper"], 0.0005), box((wide * 0.2 - 0.012, deep / 2 + 0.001, high * 0.6 + 0.012), (0.07, 0.002, 0.012), m["black"], 0.0005),
                  box((wide * 0.2 + 0.01, deep / 2 + 0.001, high * 0.6 - 0.018), (0.075, 0.002, 0.018), m["black"], 0.0005)]
    return parts


def carton(m):
    return _carton(m, 0.48, 0.36, 0.34)


def carton_stack(m):
    return (at(_carton(m, 0.5, 0.42, 0.32), -0.02, 0, 0, 4) + at(_carton(m, 0.44, 0.36, 0.26), 0.03, 0.01, 0.323, -9)
            + at(_carton(m, 0.3, 0.26, 0.2, False), -0.05, -0.02, 0.586, 16))


def pallet(m):
    parts = []
    for i in range(7):
        parts.append(box((0, -0.35 + i * 0.7 / 6, 0.133), (1.2, 0.095, 0.022), m["pine"], 0.003))
    for x in (-0.53, 0, 0.53):
        parts += [box((x, 0, 0.111), (0.12, 0.8, 0.022), m["pine"], 0.003), box((x, 0, 0.011), (0.1, 0.8, 0.022), m["pine"], 0.003)]
        parts += [box((x, y, 0.061), (0.1, 0.12, 0.078), m["pine"], 0.004) for y in (-0.34, 0, 0.34)]
    return parts


def trash_bin(m):
    """Large bin with two wheels."""
    body = [(-0.23, 0.06), (0.2, 0.06), (0.29, 0.93), (-0.27, 0.93)]
    parts = [plate(body, 0.5, m["dark_green"], 0.03, 3), box((0, 0.01, 0.925), (0.57, 0.62, 0.035), m["dark_green"], 0.012, 0, 2)]
    lid = [(-0.31, 0.945), (0.34, 0.945), (0.34, 0.965), (0.22, 1.02), (-0.24, 1.035), (-0.31, 0.99)]
    parts += [plate(lid, 0.58, m["dark_green"], 0.014, 2), box((0, 0.262, 0.62), (0.24, 0.05, 0.11), m["paper"], 0.002, -6)]
    parts += rod((-0.21, -0.35, 0.97), (0.21, -0.35, 0.97), 0.014, m["dark_green"], 12)
    for x in (-0.21, 0.21):
        parts += [box((x, -0.31, 0.96), (0.03, 0.09, 0.03), m["dark_green"], 0.006), *moved(lathe([(-0.025, 0.09), (-0.018, 0.1), (0.018, 0.1), (0.025, 0.09)], 0, m["rubber"], sides=28), Matrix.Translation((x * 1.19, -0.24, 0.1)) @ Matrix.Rotation(math.radians(90), 4, "Z")),
                  peg((x * 1.31, -0.24, 0.1), 0.05, 0.012, m["light"], sides=20)]
    for x in (-0.15, 0.0, 0.15):
        parts.append(box((x, 0.245, 0.35), (0.03, 0.05, 0.42), m["dark_green"], 0.008, -6, 1))
    parts.append(box((0, 0.16, 0.035), (0.44, 0.06, 0.07), m["dark_green"], 0.01, 0, 2))
    return parts


def extinguisher(m):
    parts = [turned([(0.0, 0.068), (0.01, 0.075), (0.03, 0.078), (0.4, 0.078), (0.44, 0.066), (0.465, 0.034), (0.475, 0.022)], m["red"], sides=40), turned([(0.0, 0.082), (0.03, 0.082)], m["black"], hole=0.074, sides=32),
             turned([(0.15, 0.0788), (0.31, 0.0788)], m["paper"], sides=40), turned([(0.26, 0.0793), (0.29, 0.0793)], m["red"], sides=40), turned([(0.17, 0.0793), (0.18, 0.0793)], m["black"], sides=40), turned([(0.47, 0.018), (0.51, 0.018)], m["steel"], sides=16)]
    parts += [box((0, 0.03, 0.548), (0.022, 0.14, 0.01), m["black"], 0.003, 14), box((0, 0.035, 0.508), (0.022, 0.11, 0.01), m["black"], 0.003, -4), peg((0, -0.035, 0.51), 0.017, 0.012, m["white"], axis="Y", sides=18)]
    parts += bend([(0.015, 0, 0.495), (0.06, 0.01, 0.5), (0.095, 0.015, 0.46), (0.1, 0.015, 0.36), (0.098, 0.01, 0.2)], 0.009, m["rubber"], 10)
    parts += rod((0.098, 0.01, 0.2), (0.097, 0.01, 0.11), 0.015, m["black"], 14)
    return parts


def trolley(m):
    """Cabinet for tools on wheels."""
    parts = [box((0, 0, 0.49), (0.66, 0.42, 0.68), m["blue"], 0.008), box((0, 0, 0.845), (0.7, 0.45, 0.035), m["black"], 0.01, 0, 2)]
    z = 0.8
    for high in (0.075, 0.075, 0.075, 0.11, 0.14, 0.14):
        parts += [box((0, 0.213, z - high / 2), (0.62, 0.016, high - 0.012), m["blue"], 0.004), box((0, 0.226, z - 0.018), (0.54, 0.014, 0.014), m["steel"], 0.003)]
        z -= high
    parts += bend([(-0.33, -0.15, 0.78), (-0.385, -0.15, 0.78), (-0.385, 0.15, 0.78), (-0.33, 0.15, 0.78)], 0.012, m["steel"], 12)
    for x in (-0.28, 0.28):
        for y in (-0.16, 0.16):
            parts += [*moved(lathe([(-0.02, 0.052), (-0.014, 0.06), (0.014, 0.06), (0.02, 0.052)], 0, m["rubber"], sides=24), Matrix.Translation((x, y, 0.06)) @ Matrix.Rotation(math.radians(90), 4, "Z")), box((x, y, 0.125), (0.055, 0.07, 0.05), m["steel"], 0.004, 0, 1)]
    return parts


def sign_stand(m):
    """Folding warning sign."""
    parts = []
    for side in (1, -1):
        leaf = [plate([(-0.006, 0.0), (0.006, 0.0), (0.006, 0.61), (-0.006, 0.61)], 0.28, m["yellow"], 0.003, 1), *[box((0, 0.0072, z), (0.24, 0.002, 0.012), m["black"], 0.0005) for z in (0.09, 0.115)]]
        leaf += moved(plate([(-0.09, 0.0), (0.09, 0.0), (0.0, 0.16)], 0.0025, m["black"], 0.0006, 1), Matrix.Translation((0, 0.0078, 0.27)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
        leaf += moved(plate([(-0.062, 0.0), (0.062, 0.0), (0.0, 0.112)], 0.0025, m["yellow"], 0.0006, 1), Matrix.Translation((0, 0.0092, 0.283)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
        leaf += [box((0, 0.0106, 0.342), (0.013, 0.002, 0.045), m["black"], 0.0006), box((0, 0.0106, 0.304), (0.013, 0.002, 0.013), m["black"], 0.0006)]
        parts += moved(leaf, Matrix.Rotation(0 if side > 0 else math.pi, 4, "Z") @ Matrix.Translation((0, 0.15, 0)) @ Matrix.Rotation(math.radians(13.5), 4, "X"))
    parts.append(peg((0, 0, 0.598), 0.012, 0.2, m["black"], sides=16))
    for x in (-0.115, 0.115):
        parts.append(box((x, 0, 0.2), (0.008, 0.22, 0.01), m["black"], 0.002))
    return parts


def locker(m):
    parts = [box((0, -0.01, 0.92), (0.4, 0.46, 1.76), m["light"], 0.006), box((0, -0.01, 0.03), (0.38, 0.42, 0.06), m["metal"], 0.004), box((0, 0.225, 0.925), (0.372, 0.02, 1.7), m["light"], 0.005)]
    for z in (1.6, 1.565, 1.53, 1.495, 0.34, 0.305, 0.27):
        parts.append(box((0, 0.236, z), (0.2, 0.006, 0.012), m["black"], 0.002, 0, 1))
    parts += [box((0.13, 0.24, 1.0), (0.035, 0.014, 0.13), m["black"], 0.004), box((0.13, 0.25, 1.01), (0.014, 0.018, 0.07), m["steel"], 0.003), box((-0.02, 0.237, 1.38), (0.12, 0.004, 0.05), m["paper"], 0.001)]
    for z in (0.4, 1.45):
        parts.append(peg((-0.19, 0.236, z), 0.007, 0.08, m["steel"], axis="Z", sides=12))
    return parts


def oil_can(m):
    parts = [turned([(0.0, 0.068), (0.006, 0.072), (0.1, 0.072), (0.106, 0.069), (0.15, 0.03), (0.165, 0.022)], m["green"], sides=36), turned([(0.16, 0.025), (0.182, 0.025), (0.19, 0.016)], m["steel"], sides=24), turned([(0.035, 0.0726), (0.08, 0.0726)], m["yellow"], sides=36)]
    parts += rod((0, 0.004, 0.182), (0, 0.15, 0.262), 0.0045, m["steel"], 10)
    parts += bend([(0, -0.02, 0.16), (0, -0.075, 0.178), (0, -0.108, 0.15), (0, -0.104, 0.08), (0, -0.07, 0.04)], 0.006, m["green"], 8)
    return parts


# ---------- Plants ----------

def _leaves(m, count, base, length, spread, wide, seed, rows=7):
    parts = []
    rng = random.Random(seed)
    for i in range(count):
        turn, rise = i * 2.399, (i + 0.5) / count
        reach, long = spread * (1.1 - 0.75 * rise), length * (0.75 + 0.35 * rng.random())
        bm = bmesh.new()
        lines = []
        for k in range(rows):
            t = k / (rows - 1)
            out = 0.02 + reach * t ** 1.3
            high = base + long * (0.45 + 0.75 * rise) * t - long * (0.75 - 0.6 * rise) * t ** 2.8
            w = wide * math.sin(math.pi * min(1, t * 0.88 + 0.1)) ** 0.7 + 0.001
            lines.append([bm.verts.new((-w, out, high + w * 0.4)), bm.verts.new((0, out, high)), bm.verts.new((w, out, high + w * 0.4))])
        for a, b in zip(lines, lines[1:]):
            for k in range(2):
                bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        # Thin body instead of a single face, so it can be seen from both sides.
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.0024)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new("leaf")
        bm.to_mesh(mesh)
        bm.free()
        item = bpy.data.objects.new("leaf", mesh)
        bpy.context.scene.collection.objects.link(item)
        mesh.materials.append(m["leaf"])
        parts += at(item, turn=math.degrees(turn))
    return parts


def plant_tall(m):
    """Palm-like plant in a white pot."""
    parts = [box((0, 0, 0.17), (0.34, 0.34, 0.34), m["ceramic"], 0.02, 0, 3), box((0, 0, 0.336), (0.29, 0.29, 0.02), m["soil"], 0.002)]
    parts += rod((0, 0, 0.33), (0.02, 0.01, 0.95), 0.02, m["wood"], 10) + rod((0.05, -0.04, 0.33), (0.1, -0.06, 0.72), 0.015, m["wood"], 10)
    parts += at(_leaves(m, 15, 0.93, 0.62, 0.42, 0.032, 1), 0.02, 0.01)
    parts += at(_leaves(m, 9, 0.7, 0.4, 0.26, 0.024, 2), 0.1, -0.06, 0, 40)
    return parts


def cactus(m):
    """Small round cactus for the desk."""
    parts = [turned([(0.0, 0.052), (0.004, 0.056), (0.075, 0.072), (0.078, 0.08), (0.1, 0.081)], m["glaze"], hole=0.068, sides=32), turned([(0.075, 0.068), (0.088, 0.068)], m["soil"], sides=24)]
    ribs, rings_ = 12, 9
    bm = bmesh.new()
    loops = []
    for k in range(rings_):
        t = k / (rings_ - 1)
        r = 0.064 * math.sin(math.pi * (0.2 + 0.79 * t)) ** 0.75
        loops.append([bm.verts.new((r * (1 if i % 2 else 0.8) * math.cos(math.pi * i / ribs), r * (1 if i % 2 else 0.8) * math.sin(math.pi * i / ribs), 0.082 + 0.165 * t)) for i in range(ribs * 2)])
    for a, b in zip(loops, loops[1:]):
        for i in range(ribs * 2):
            j = (i + 1) % (ribs * 2)
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("cactus")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(m["leaf"])
    item = bpy.data.objects.new("cactus", mesh)
    bpy.context.scene.collection.objects.link(item)
    parts.append(item)
    for i in range(1, ribs * 2, 2):
        a = math.pi * i / ribs
        for t in (0.25, 0.45, 0.65, 0.82):
            r = 0.064 * math.sin(math.pi * (0.2 + 0.79 * t)) ** 0.75
            parts += moved(box((0, 0.006, 0), (0.0016, 0.014, 0.0016), m["paper"], 0, 0, 1), Matrix.Rotation(a - math.pi / 2, 4, "Z") @ Matrix.Translation((0, r, 0.082 + 0.165 * t)))
    parts += [turned([(0.244, 0.006), (0.25, 0.014), (0.262, 0.02)], m["red"], sides=12)]
    return parts


BUILDERS = [desk, table_small, office_chair, monitor, desk_lamp, waste_bin, water_cooler, binders, mug, bottle, stool, carton, carton_stack, pallet, trash_bin, extinguisher, trolley, sign_stand, locker, oil_can, plant_tall, cactus]


if __name__ == "__main__":
    main(BUILDERS, more_surfaces)
