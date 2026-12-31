"""Builds loose decoration for the maps outside: swimming pool, market, harbour.

Usage: python props_outdoor.py <output folder> [--preview folder] [object ...]
The origin is on the ground in the middle. In Blender the front looks towards +Y.
"""
import math
import os
import random
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import main, moved, softly, turned  # noqa: E402
from props_more import at, bend, more_surfaces, rod  # noqa: E402


def outdoor_surfaces():
    return more_surfaces() | {
        "straps": surface("straps", (0.1, 0.34, 0.42), 0.8, 0.0, 0.3, (0.3, 0.5, 0.55), bump=0.0006, bump_scale=300),
        "canvas": surface("canvas", (0.62, 0.16, 0.08), 0.92, 0.0, 0.3, (0.7, 0.35, 0.25), bump=0.0008, bump_scale=360),
        "cream": surface("cream", (0.66, 0.6, 0.46), 0.92, 0.0, 0.3, (0.5, 0.45, 0.35), bump=0.0008, bump_scale=360),
        "towel_a": surface("towel_a", (0.12, 0.36, 0.5), 0.97, 0.0, bump=0.002, bump_scale=420),
        "towel_b": surface("towel_b", (0.75, 0.68, 0.52), 0.97, 0.0, bump=0.002, bump_scale=420),
        "towel_c": surface("towel_c", (0.72, 0.24, 0.12), 0.97, 0.0, bump=0.002, bump_scale=420),
        "vinyl": surface("vinyl", (0.78, 0.2, 0.05), 0.28, 0.0, 0.1, (0.8, 0.4, 0.2)),
        "vinyl_light": surface("vinyl_light", (0.78, 0.76, 0.7), 0.28, 0.0, 0.1, (0.6, 0.6, 0.55)),
        "terracotta": surface("terracotta", (0.42, 0.2, 0.11), 0.88, 0.0, 0.6, (0.58, 0.38, 0.26), bump=0.0012, bump_scale=90),
        "pale_clay": surface("pale_clay", (0.54, 0.4, 0.26), 0.9, 0.0, 0.6, (0.66, 0.54, 0.4), bump=0.0012, bump_scale=90),
        "wicker": surface("wicker", (0.42, 0.28, 0.13), 0.85, 0.0, 0.5, (0.58, 0.44, 0.26), bump=0.0008, bump_scale=260),
        "sacking": surface("sacking", (0.42, 0.32, 0.2), 0.97, 0.0, 0.3, (0.52, 0.42, 0.28), bump=0.0022, bump_scale=330),
        "spice": surface("spice", (0.62, 0.22, 0.03), 0.98, 0.0, bump=0.002, bump_scale=260),
        "orange_fruit": surface("orange_fruit", (0.76, 0.28, 0.03), 0.5, 0.0, bump=0.0006, bump_scale=260),
        "fish": surface("fish", (0.36, 0.42, 0.46), 0.25, 0.35, 0.4, (0.62, 0.64, 0.62), bump=0.0005, bump_scale=420),
        "net": surface("net", (0.05, 0.19, 0.17), 0.95, 0.0, 0.4, (0.13, 0.3, 0.27), bump=0.0008, bump_scale=300),
        "cork": surface("cork", (0.5, 0.32, 0.16), 0.9, 0.0, bump=0.0015, bump_scale=160),
        "rope": surface("rope", (0.48, 0.4, 0.26), 0.95, 0.0, bump=0.001, bump_scale=300),
    }


def wavy(rings, material, sides, name="wavy", close=(True, True), soft=1):
    """Body out of rings of points. soft: parts between two rings, for a round shape. rings: list of functions angle -> (x, y, z)."""
    bm = bmesh.new()
    lines = [softly([ring(2 * math.pi * i / sides) for ring in rings], soft) if soft > 1 else [ring(2 * math.pi * i / sides) for ring in rings] for i in range(sides)]
    loops = [[bm.verts.new(line[k]) for line in lines] for k in range(len(lines[0]))]
    for a, b in zip(loops, loops[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((a[i], a[j], b[j], b[i]))
    for loop, wanted in ((loops[0], close[0]), (loops[-1], close[1])):
        if wanted:
            bm.faces.new(loop)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for face in mesh.polygons:
        face.use_smooth = True
    mesh.materials.append(material)
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    return item


def torus(center, radius, thick, material, sides=40, rings=12, turn=0.0, part=1.0, flat=1.0):
    """Ring lying on the ground, or a part of one."""
    bm = bmesh.new()
    count = max(3, round(sides * part))
    loops = []
    for i in range(count + (part < 1)):
        a = turn + 2 * math.pi * part * i / count
        loops.append([bm.verts.new((center[0] + math.cos(a) * (radius + thick * math.cos(b)), center[1] + math.sin(a) * (radius + thick * math.cos(b)), center[2] + thick * flat * math.sin(b))) for b in (2 * math.pi * k / rings for k in range(rings))])
    pairs = list(zip(loops, loops[1:])) + ([(loops[-1], loops[0])] if part >= 1 else [])
    for a, b in pairs:
        for k in range(rings):
            bm.faces.new((a[k], a[(k + 1) % rings], b[(k + 1) % rings], b[k]))
    if part < 1:
        bm.faces.new(loops[0])
        bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("torus")
    bm.to_mesh(mesh)
    bm.free()
    for face in mesh.polygons:
        face.use_smooth = True
    mesh.materials.append(material)
    item = bpy.data.objects.new("torus", mesh)
    bpy.context.scene.collection.objects.link(item)
    return item


def small_leaf(length, wide, material):
    """Leaf along +Y with a slight fold, only a few triangles."""
    points = [(0, 0, 0), (wide / 2, length * 0.4, 0.004), (0, length, -0.004), (-wide / 2, length * 0.4, 0.004), (0, length * 0.4, -0.002), (0, length * 0.4, -0.005)]
    faces = [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
    mesh = bpy.data.meshes.new("leaf")
    mesh.from_pydata(points, [], faces)
    mesh.materials.append(material)
    item = bpy.data.objects.new("leaf", mesh)
    bpy.context.scene.collection.objects.link(item)
    return item


# ---------- Swimming pool ----------

def lounger(m):
    """Lounger with a raised back. The head is at -Y."""
    parts = []
    for x in (-0.29, 0.29):
        parts += rod((x, -0.22, 0.32), (x, 0.92, 0.32), 0.016, m["white"], 8) + rod((x, -0.22, 0.32), (x, -0.86, 0.72), 0.016, m["white"], 8)
        for y in (-0.55, 0.6):
            parts += rod((x, y - 0.06, 0.0), (x, y, 0.32 if y > 0 else 0.33), 0.015, m["white"], 8) + rod((x, y + 0.14, 0.0), (x, y, 0.32), 0.015, m["white"], 8)
        parts += rod((x, -0.22, 0.32), (x, -0.64, 0.32), 0.016, m["white"], 8) + rod((x, -0.62, 0.32), (x, -0.7, 0.62), 0.01, m["white"], 8)
    for a, b in (((-0.29, 0.92, 0.32), (0.29, 0.92, 0.32)), ((-0.29, -0.22, 0.32), (0.29, -0.22, 0.32)), ((-0.29, -0.86, 0.72), (0.29, -0.86, 0.72))):
        parts += rod(a, b, 0.016, m["white"], 8)
    for i in range(15):
        y = -0.16 + i * 0.074
        parts.append(box((0, y, 0.336 - 0.012 * math.sin(math.pi * i / 14)), (0.59, 0.06, 0.007), m["straps"], 0.002, 0, 1))
    for i in range(9):
        t = 0.08 + i * 0.105
        parts.append(box((0, -0.22 - 0.64 * t, 0.336 + 0.4 * t), (0.59, 0.06, 0.007), m["straps"], 0.002, -32, 1))
    return parts


def beach_chair(m):
    """Folding chair: two wooden frames that cross, and striped cloth in between."""
    parts = []
    for x in (-0.27, 0.27):
        parts += [plate([(0.4, 0.0), (0.44, 0.0), (-0.36, 0.86), (-0.4, 0.86)], 0.024, m["pine"], 0.003, 2, x)]
        parts += [plate([(-0.42, 0.0), (-0.38, 0.0), (0.4, 0.42), (0.36, 0.42)], 0.024, m["pine"], 0.003, 2, x * 0.88)]
    for y, z, w in ((-0.375, 0.845, 0.56), (0.37, 0.405, 0.5), (0.4, 0.035, 0.56), (-0.38, 0.02, 0.5)):
        parts += rod((-w / 2, y, z), (w / 2, y, z), 0.013, m["pine"])
    # The cloth hangs from the upper bar down and forward to the front bar.
    points = [(-0.375 + 0.745 * t, 0.845 - 0.44 * t - 0.42 * math.sin(math.pi * t ** 0.8) ** 1.1) for t in [i / 16 for i in range(17)]]
    for k in range(5):
        low, high = -0.23 + k * 0.092, -0.23 + (k + 1) * 0.092
        bm = bmesh.new()
        top = [[bm.verts.new((x, y, max(z, 0.06) + s)) for x in (low, high)] for s in (0.0, -0.005) for y, z in points]
        n = len(points)
        for s in (0, n):
            for i in range(n - 1):
                bm.faces.new((top[s + i][0], top[s + i][1], top[s + i + 1][1], top[s + i + 1][0]))
        for side in (0, 1):
            for i in range(n - 1):
                bm.faces.new((top[i][side], top[i + 1][side], top[n + i + 1][side], top[n + i][side]))
        # Closed at both ends: on an open tube the outside is a guess, and cloth that looks inwards is baked black.
        for i in (0, n - 1):
            bm.faces.new((top[i][0], top[i][1], top[n + i][1], top[n + i][0]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bm.calc_volume(signed=True) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new("cloth")
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(m["canvas"] if k % 2 == 0 else m["cream"])
        item = bpy.data.objects.new("cloth", mesh)
        bpy.context.scene.collection.objects.link(item)
        parts.append(item)
    return parts


def terry(path, thick, half, material, band, rng, soft=0.004):
    """Thick soft cloth: a line of points (y, z) seen from the side, half as wide to the left as to the right. band: material of the woven stripes."""
    line = np.array(path, dtype=float)
    way = np.gradient(line, axis=0)
    way /= np.linalg.norm(way, axis=1)[:, None]
    out = np.stack([-way[:, 1], way[:, 0]], 1) * thick / 2
    # The ends of the cloth are round, too.
    outline = np.concatenate([line + out, [line[-1] + way[-1] * thick * 0.3], (line - out)[::-1], [line[0] - way[0] * thick * 0.3]])
    middle, count = np.concatenate([line, line[-1:], line[::-1], line[:1]]), len(outline)
    bm = bmesh.new()
    loops = []
    places = [-1.0, -0.985, -0.84, -0.72, -0.3, 0.3, 0.72, 0.84, 0.985, 1.0]
    for x in places:
        thin = 0.45 if abs(x) == 1 else 0.86 if 0.72 <= abs(x) <= 0.84 else 1.0
        ring = middle + (outline - middle) * thin + (rng.uniform(-soft, soft), 0)
        loops.append([bm.verts.new((x * half, y, z)) for y, z in ring])
    for k, (a, b) in enumerate(zip(loops, loops[1:])):
        for i in range(count):
            j = (i + 1) % count
            bm.faces.new((a[i], a[j], b[j], b[i])).material_index = 1 if k in (2, 6) else 0
    bm.faces.new(loops[0])
    bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("terry")
    bm.to_mesh(mesh)
    bm.free()
    for face in mesh.polygons:
        face.use_smooth = len(face.vertices) == 4
    mesh.materials.append(material)
    mesh.materials.append(band)
    item = bpy.data.objects.new("terry", mesh)
    bpy.context.scene.collection.objects.link(item)
    return [item]


def towels(m):
    """Folded towels on top of each other, the uppermost one rolled up. The folds look to the front."""
    parts, z = [], 0.0
    rng = random.Random(3)
    layer = 0.0212
    for i, name in enumerate(("towel_b", "towel_a", "towel_c", "towel_b", "towel_a")):
        deep, path = 0.139 - 0.004 * i, []
        # Three layers of one piece, it turns around at the front and at the back.
        for k in range(3):
            s, high = 1 if k % 2 == 0 else -1, z + layer * (k + 0.5)
            path += [(-s * (deep - 0.012), high), (0, high - 0.0012), (s * (deep - 0.012), high)]
            if k < 2:
                path += [(s * (deep - 0.012 + 0.0106 * math.sin(a)), high + layer / 2 * (1 - math.cos(a))) for a in (math.pi * j / 5 for j in range(1, 5))]
        parts += at(terry(path, layer * 0.96, 0.22 - 0.006 * i, m[name], m["towel_b" if name != "towel_b" else "towel_a"], rng), turn=rng.uniform(-3, 3) + (i % 2) * 4)
        z += layer * 3
    # Rolled up: one can see its windings from the side.
    turns = 3.2
    coil = [(math.cos(a) * r, z + 0.049 - math.sin(a) * r) for a, r in ((2 * math.pi * turns * t, 0.006 + 0.036 * t) for t in (k / 38 for k in range(39)))]
    parts += terry(coil, 0.0118, 0.17, m["towel_c"], m["towel_b"], rng, 0.001)
    return parts


def swim_ring(m):
    """Swim ring in two colors."""
    parts = []
    for i in range(8):
        parts.append(torus((0, 0, 0.115), 0.27, 0.115, m["vinyl"] if i % 2 else m["vinyl_light"], 48, 16, i * math.pi / 4, 1 / 8))
    parts += rod((0.27, 0, 0.225), (0.27, 0, 0.245), 0.012, m["vinyl_light"], 10)
    return parts


# ---------- Market ----------

def curved(points, gap=0.0003):
    """The soft line through the points with only the corners it needs to stay this close to it, in meters."""
    fine = softly(points, 24)

    def thin(first, last):
        (a, b), (c, d) = fine[first], fine[last]
        away = [abs((c - a) * (y - b) - (d - b) * (x - a)) / (math.hypot(c - a, d - b) or 1) for x, y in fine[first + 1:last]]
        if not away or max(away) < gap:
            return [fine[first]]
        middle = first + 1 + away.index(max(away))
        return thin(first, middle) + thin(middle, last)

    return thin(0, len(fine) - 1) + [fine[-1]]


def wide_at(profile, height):
    """Radius of the outside at a height."""
    return next(p[1] + (q[1] - p[1]) * (height - p[0]) / (q[0] - p[0]) for p, q in zip(profile, profile[1:]) if p[0] <= height < q[0])


def jar_large(m):
    """Storage jar as high as the hip."""
    # Every curve leaves its neighbor in the same direction: foot, belly, shoulder, neck and a rolled lip
    around = curved([(0.0, 0.105), (0.004, 0.122), (0.016, 0.135), (0.05, 0.155), (0.13, 0.197), (0.23, 0.236), (0.34, 0.262), (0.45, 0.273), (0.55, 0.268), (0.63, 0.247), (0.695, 0.207), (0.74, 0.163), (0.775, 0.134), (0.805, 0.124), (0.83, 0.131),
                     (0.848, 0.147), (0.86, 0.156), (0.872, 0.154), (0.877, 0.144), (0.872, 0.133), (0.85, 0.116), (0.82, 0.104), (0.78, 0.103), (0.7, 0.12)])
    parts = [turned([(0.003, 0.001), (0.003, 0.09), *around], m["terracotta"], sides=64)]
    for z in (0.565, 0.6):
        parts.append(torus((0, 0, z), wide_at(around, z) - 0.002, 0.006, m["pale_clay"], 64, 10))
    for s in (-1, 1):
        parts += bend(softly([(s * 0.118, 0, 0.806), (s * 0.16, 0, 0.824), (s * 0.206, 0, 0.822), (s * 0.244, 0, 0.794), (s * 0.259, 0, 0.744), (s * 0.254, 0, 0.69), (s * 0.234, 0, 0.632)], 4), 0.018, m["terracotta"], 16)
    parts.append(turned([(0.7, 0.123), (0.705, 0.02), (0.706, 0.001)], m["soil"], sides=20))
    return parts


def jar_small(m):
    """Jug with one handle."""
    around = curved([(0.0, 0.066), (0.003, 0.079), (0.012, 0.089), (0.04, 0.108), (0.08, 0.13), (0.125, 0.146), (0.165, 0.15), (0.205, 0.144), (0.245, 0.124), (0.28, 0.098), (0.31, 0.075), (0.338, 0.06), (0.362, 0.0565), (0.385, 0.062),
                     (0.403, 0.0705), (0.412, 0.073), (0.4165, 0.0695), (0.414, 0.063), (0.4, 0.054), (0.375, 0.047), (0.34, 0.048), (0.28, 0.08)])
    parts = [turned([(0.002, 0.001), (0.002, 0.056), *around], m["pale_clay"], sides=52)]
    parts += bend(softly([(0, -0.057, 0.383), (0, -0.09, 0.396), (0, -0.125, 0.39), (0, -0.15, 0.362), (0, -0.16, 0.322), (0, -0.157, 0.275), (0, -0.137, 0.21)], 4), 0.013, m["pale_clay"], 16)
    for z in (0.2, 0.217):
        parts.append(torus((0, 0, z), wide_at(around, z) - 0.0015, 0.0038, m["terracotta"], 56, 8))
    parts.append(turned([(0.28, 0.082), (0.282, 0.001)], m["soil"], sides=16))
    return parts


def basket(m):
    """Woven basket: strands that go in and out between upright rods."""
    parts, posts = [turned([(0.0, 0.17), (0.02, 0.175), (0.022, 0.001)], m["wicker"], sides=24)], 12
    for layer in range(9):
        z = 0.024 + layer * 0.0365
        radius = 0.175 + 0.055 * math.sin(math.pi * 0.5 * min(1, (layer + 1) / 7))
        phase = math.pi * (layer % 2)

        def strand(edge, radius=radius, z=z, phase=phase):
            return lambda a: (math.cos(a) * (radius + 0.007 * math.sin(a * posts / 2 + phase) + edge[0]), math.sin(a) * (radius + 0.007 * math.sin(a * posts / 2 + phase) + edge[0]), z + edge[1])

        around = [(-0.007, 0.0), (0.004, 0.0195), (0.004, -0.0195), (-0.007, 0.0)]
        parts.append(wavy([strand(e) for e in around], m["wicker"], posts * 3, "strand", (False, False)))
    parts += [torus((0, 0, 0.345), 0.232, 0.014, m["wicker"], 32, 6), torus((0, 0, 0.008), 0.18, 0.012, m["wicker"], 28, 6)]
    for s in (-1, 1):
        parts += bend([(s * 0.232, -0.07, 0.345), (s * 0.242, -0.045, 0.395), (s * 0.244, 0.0, 0.41), (s * 0.242, 0.045, 0.395), (s * 0.232, 0.07, 0.345)], 0.01, m["wicker"], 6)
    return parts


def sack(m):
    """Open sack with the edge rolled down, full of spice."""
    rng = random.Random(5)
    waves = [(rng.uniform(0, 6.28), rng.choice((3, 5, 7)), rng.uniform(0.004, 0.012)) for _ in range(5)]

    def ring(radius, z, rough=1.0):
        return lambda a: ((radius + rough * sum(h * math.sin(a * n + p + z * 6) for p, n, h in waves)) * math.cos(a), (radius + rough * sum(h * math.sin(a * n + p + z * 6) for p, n, h in waves)) * math.sin(a) * 0.94, z)

    parts = [wavy([ring(0.17, 0.0, 0.6), ring(0.225, 0.03), ring(0.25, 0.12), ring(0.245, 0.24), ring(0.225, 0.36), ring(0.205, 0.44), ring(0.215, 0.475, 0.7), ring(0.235, 0.465, 0.7), ring(0.24, 0.49, 0.6), ring(0.22, 0.515, 0.5), ring(0.195, 0.505, 0.5), ring(0.185, 0.45, 0.5)], m["sacking"], 48, "sack", (True, False), 3),
             wavy([ring(0.19, 0.465, 0.5), ring(0.14, 0.505, 0.3), ring(0.08, 0.54, 0.2), ring(0.02, 0.556, 0.0)], m["spice"], 48, "spice", (False, True), 2)]
    return parts


def _open_crate(m, wide, deep, high):
    """Flat crate of thin boards with gaps."""
    parts = []
    for x in (-1, 1):
        for y in (-1, 1):
            parts.append(box((x * (wide / 2 - 0.022), y * (deep / 2 - 0.022), high / 2), (0.028, 0.028, high), m["pine"], 0.002, 0, 1))
    for z in (0.045, high - 0.045):
        for y in (-1, 1):
            parts.append(box((0, y * (deep / 2 - 0.004), z), (wide, 0.008, 0.075), m["pine"], 0.002, 0, 1))
        for x in (-1, 1):
            parts.append(box((x * (wide / 2 - 0.004), 0, z), (0.008, deep - 0.018, 0.075), m["pine"], 0.002, 0, 1))
    for i in range(5):
        parts.append(box((0, -deep / 2 + 0.05 + i * (deep - 0.1) / 4, 0.012), (wide - 0.02, (deep - 0.1) / 4 - 0.012, 0.01), m["pine"], 0.002, 0, 1))
    return parts


def crate_fruit(m):
    parts, rng = _open_crate(m, 0.56, 0.4, 0.22), random.Random(9)
    for layer, (nx, ny, z) in enumerate(((6, 4, 0.1), (6, 4, 0.165), (5, 3, 0.222))):
        for i in range(nx):
            for k in range(ny):
                x = (i - (nx - 1) / 2) * 0.083 + rng.uniform(-0.006, 0.006)
                y = (k - (ny - 1) / 2) * 0.083 + rng.uniform(-0.006, 0.006)
                # Nobody sees the lowest layer and the middle of the second one.
                if layer == 0 or layer == 1 and 0 < i < nx - 1 and 0 < k < ny - 1:
                    continue
                r = rng.uniform(0.038, 0.043)
                # A ball that is a little flat, with a dimple at its stalk
                profile = [(z - r * 0.94 * math.cos(t), max(r * math.sin(t), 0.002)) for t in (0.6 + 0.37 * n for n in range(7))]
                parts.append(turned([*profile, (z + r * 0.9, 0.003)], m["orange_fruit"], x, y, sides=13))
    parts.append(box((0, 0, 0.09), (0.52, 0.36, 0.05), m["board"], 0.002))
    return parts


def crate_fish(m):
    """Fish on ice."""
    parts, rng = _open_crate(m, 0.6, 0.4, 0.18), random.Random(12)
    parts.append(wavy([lambda a: (0.286 * math.copysign(abs(math.cos(a)) ** 0.3, math.cos(a)), 0.188 * math.copysign(abs(math.sin(a)) ** 0.3, math.sin(a)), 0.1), lambda a: (0.2 * math.cos(a), 0.13 * math.sin(a), 0.128), lambda a: (0.03 * math.cos(a), 0.03 * math.sin(a), 0.135)], m["vinyl_light"], 28, "ice"))
    for i in range(7):
        length, x = rng.uniform(0.27, 0.32), (i - 3) * 0.075
        body = [wavy([(lambda a, y=y, w=w, h=h: (w * math.cos(a), y * length, h * math.sin(a))) for y, w, h in ((-0.5, 0.004, 0.006), (-0.44, 0.016, 0.022), (-0.3, 0.024, 0.036), (-0.05, 0.026, 0.04), (0.2, 0.017, 0.026), (0.36, 0.007, 0.012), (0.4, 0.005, 0.014), (0.5, 0.003, 0.04))], m["fish"], 14, "fish")]
        flip = 1 if rng.random() < 0.7 else -1
        parts += moved(body, Matrix.Translation((x, rng.uniform(-0.01, 0.01), 0.153 + 0.012 * (i % 2))) @ Matrix.Rotation(math.radians(rng.uniform(-9, 9)) + (math.pi if flip < 0 else 0), 4, "Z") @ Matrix.Rotation(math.radians(62), 4, "Y"))
    return parts


# ---------- Harbour ----------

def net_pile(m):
    """Fishing net thrown on a heap, with corks and a rope."""
    rng = random.Random(21)
    phase = [rng.uniform(0, 6.28) for _ in range(6)]

    def ring(radius, z):
        def point(a):
            r = radius * (1 + 0.12 * math.sin(3 * a + phase[0]) + 0.07 * math.sin(7 * a + phase[1] + z * 9) + 0.035 * math.sin(17 * a + phase[2] + z * 30))
            return r * math.cos(a), r * 0.8 * math.sin(a), max(0.0, z + 0.03 * math.sin(5 * a + phase[3]) * min(1, z * 8))
        return point

    parts = [wavy([ring(0.36, 0.0), ring(0.4, 0.04), ring(0.37, 0.12), ring(0.3, 0.2), ring(0.235, 0.27), ring(0.15, 0.33), ring(0.05, 0.36)], m["net"], 60, "heap", soft=2)]
    # Strands over the heap
    for i in range(26):
        a, turn, points = rng.uniform(0, 6.28), rng.uniform(-1.3, 1.3), []
        for k in range(8):
            t = k / 7
            level = 0.02 + 0.34 * t
            radius = float(0.405 * math.sqrt(max(0.0, 1 - (level / 0.38) ** 1.35)))
            x, y, _ = ring(max(radius, 0.03), level)(a + turn * t)
            points.append((x * 1.02, y * 1.02, level + 0.012))
        parts += bend(points, 0.0055, m["net"], 3)
    for i in range(13):
        a = i * 0.36 + 0.4
        x, y, _ = ring(0.33 - 0.008 * i, 0.12 + 0.012 * i)(a)
        parts += moved([turned([(-0.025, 0.026), (-0.02, 0.034), (0.02, 0.034), (0.025, 0.026)], m["cork"], sides=16)], Matrix.Translation((x * 1.05, y * 1.05, 0.15 + 0.013 * i)) @ Matrix.Rotation(a, 4, "Z") @ Matrix.Rotation(math.radians(80), 4, "X"))
    for k in range(3):
        parts.append(torus((0.2, -0.17, 0.02 + 0.026 * k), 0.13 - 0.006 * k, 0.014, m["rope"], 22, 5))
    return parts


def buoy(m):
    """Round float with an eye for the rope, lying on its flat lower end."""
    parts = [turned(softly([(0.0, 0.05), (0.012, 0.1), (0.055, 0.162), (0.13, 0.205)]), m["vinyl"], sides=48), turned(softly([(0.13, 0.205), (0.17, 0.214), (0.25, 0.212), (0.29, 0.2)]), m["white"], sides=48),
             turned([*softly([(0.29, 0.2), (0.36, 0.163), (0.41, 0.108), (0.436, 0.062), (0.462, 0.052)]), (0.476, 0.044), (0.48, 0.03)], m["vinyl"], sides=48)]
    parts += moved([torus((0, 0, 0), 0.032, 0.012, m["black"], 20, 8)], Matrix.Translation((0, 0, 0.5)) @ Matrix.Rotation(math.radians(90), 4, "X"))
    parts += bend(softly([(0.0, 0.0, 0.53), (0.08, 0.02, 0.5), (0.17, 0.05, 0.4), (0.22, 0.08, 0.22), (0.23, 0.1, 0.05), (0.2, 0.17, 0.014), (0.1, 0.225, 0.014)], 5), 0.009, m["rope"], 8)
    return parts


def wood_stool(m):
    """Low stool of a craftsman, made by hand."""
    parts = [box((0, 0, 0.405), (0.36, 0.26, 0.034), m["wood"], 0.006)]
    for x in (-1, 1):
        for y in (-1, 1):
            parts += rod((x * 0.13, y * 0.08, 0.395), (x * 0.165, y * 0.115, 0.0), 0.016, m["wood"], 10)
        parts += rod((x * 0.15, -0.1, 0.16), (x * 0.15, 0.1, 0.16), 0.01, m["wood"], 8)
    parts += rod((-0.15, 0, 0.16), (0.15, 0, 0.16), 0.01, m["wood"], 8)
    return parts


def low_table(m):
    """Low wooden table for tea."""
    parts = [box((0, (i - 2) * 0.112, 0.385), (0.86, 0.108, 0.028), m["wood"], 0.004) for i in range(5)]
    for x in (-1, 1):
        parts.append(box((x * 0.34, 0, 0.35), (0.05, 0.5, 0.042), m["wood"], 0.004))
        for y in (-1, 1):
            parts.append(box((x * 0.34, y * 0.21, 0.172), (0.05, 0.05, 0.344), m["wood"], 0.005))
    parts.append(box((0, 0, 0.14), (0.68, 0.04, 0.035), m["wood"], 0.004))
    return parts


def flower_pot(m):
    """Clay pot with a bush full of small flowers."""
    rng = random.Random(31)
    parts = [turned([(0.0, 0.1), (0.01, 0.11), (0.17, 0.145), (0.175, 0.16), (0.225, 0.165), (0.23, 0.15), (0.19, 0.135)], m["terracotta"], sides=36), turned([(0.195, 0.137), (0.2, 0.001)], m["soil"], sides=20)]
    for i in range(13):
        a, far, high = rng.uniform(0, 6.28), rng.uniform(0.03, 0.17), rng.uniform(0.34, 0.52)
        tip = (math.cos(a) * far, math.sin(a) * far, high)
        parts += bend([(math.cos(a) * 0.03, math.sin(a) * 0.03, 0.19), (math.cos(a) * far * 0.45, math.sin(a) * far * 0.45, 0.19 + (high - 0.19) * 0.6), tip], 0.004, m["leaf"], 4)
        for k in range(9):
            t, b = rng.uniform(0.25, 1.0), rng.uniform(0, 6.28)
            p = Vector((math.cos(a) * far * t, math.sin(a) * far * t, 0.19 + (high - 0.19) * t ** 0.8))
            parts += moved([small_leaf(0.07, 0.036, m["leaf"])], Matrix.Translation(p) @ Matrix.Rotation(b, 4, "Z") @ Matrix.Rotation(rng.uniform(-0.3, 0.9), 4, "X"))
        for k in range(2):
            p = Vector(tip) + Vector((rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03), rng.uniform(-0.01, 0.03)))
            parts += moved([turned([(-0.006, 0.004), (0.006, 0.023), (0.004, 0.004)], m["vinyl"] if i % 3 else m["vinyl_light"], sides=7)], Matrix.Translation(p) @ Matrix.Rotation(rng.uniform(-0.6, 0.6), 4, "X"))
    return parts


BUILDERS = [lounger, beach_chair, towels, swim_ring, jar_large, jar_small, basket, sack, crate_fruit, crate_fish, net_pile, buoy, wood_stool, low_table, flower_pot]


if __name__ == "__main__":
    main(BUILDERS, outdoor_surfaces)
