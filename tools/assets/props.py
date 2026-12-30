"""Builds the loose decoration of the maps. props_more.py contains the second part.

Usage: python props.py <output folder> [--preview folder] [object ...]
The origin is on the ground in the middle. In Blender the front looks towards +Y.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403


def surfaces():
    steel_wear = (0.4, 0.39, 0.37)
    return {
        "wood": surface("wood", (0.36, 0.22, 0.11), 0.75, 0.0, 0.5, (0.5, 0.36, 0.22), ((0.2, 0.11, 0.05), 34.0, 0.1), bump=0.0006, bump_scale=120),
        "metal": surface("metal", (0.07, 0.075, 0.08), 0.5, 0.6, 0.9, steel_wear, bump=0.0003, bump_scale=300),
        "steel": surface("steel", (0.42, 0.42, 0.42), 0.35, 1.0, 0.5, (0.65, 0.65, 0.65), bump=0.0001, bump_scale=400),
        "blue": surface("paint", (0.05, 0.13, 0.24), 0.45, 0.2, 1.0, steel_wear, bump=0.0003, bump_scale=250),
        "red": surface("paint", (0.36, 0.035, 0.025), 0.45, 0.2, 1.0, steel_wear, bump=0.0003, bump_scale=250),
        "orange": surface("plastic", (0.75, 0.16, 0.02), 0.6, 0.0, 0.4, (0.8, 0.4, 0.2), bump=0.0002, bump_scale=400),
        "white": surface("stripe", (0.68, 0.68, 0.64), 0.6, 0.0, 0.4, (0.4, 0.4, 0.38)),
        "green": surface("paint", (0.09, 0.13, 0.06), 0.55, 0.1, 0.9, steel_wear, bump=0.0003, bump_scale=300),
        "rubber": surface("rubber", (0.022, 0.022, 0.023), 0.88, 0.0, 0.5, (0.08, 0.08, 0.08), bump=0.0006, bump_scale=200),
        "clay": surface("clay", (0.4, 0.15, 0.08), 0.85, 0.0, 0.7, (0.55, 0.3, 0.2), bump=0.0006, bump_scale=150),
        "soil": surface("soil", (0.05, 0.033, 0.02), 0.95, 0.0, bump=0.003, bump_scale=60),
        "leaf": surface("leaf", (0.05, 0.16, 0.035), 0.55, 0.0, 0.3, (0.16, 0.3, 0.08), bump=0.0004, bump_scale=90),
    }


def turned(profile, material, x=0.0, y=0.0, hole=0.0, sides=48, bevel=0.0):
    """Round part standing upright: profile is a list of (height, radius)."""
    item = lathe(profile, 0, material, hole=hole, sides=sides, bevel=bevel)
    item.data.transform(Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(90), 4, "X"))
    return item


def softly(points, parts=4):
    """More points on a soft line through the given ones, so that a turned or bent part has no corners."""
    ends = [tuple(2 * a - b for a, b in zip(points[0], points[1])), *points, tuple(2 * a - b for a, b in zip(points[-1], points[-2]))]
    result = [tuple(points[0])]
    for p, q, r, s in zip(ends, ends[1:], ends[2:], ends[3:]):
        for t in (k / parts for k in range(1, parts + 1)):
            result.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(p, q, r, s)))
    return result


def moved(items, matrix):
    flat = []
    for item in items if isinstance(items, (list, tuple)) else [items]:
        flat.extend(item if isinstance(item, (list, tuple)) else [item])
    for item in flat:
        item.data.transform(matrix)
    return flat


def _crate(m, wide, high, boards):
    parts = [box((0, 0, high / 2), (wide * 0.93, wide * 0.93, high * 0.95), m["wood"], 0.004)]
    edge = wide * 0.1
    gap = high / boards
    for turn in range(4):
        side = []
        for i in range(boards):
            side.append(box((0, wide * 0.472, (i + 0.5) * gap), (wide * 0.9, wide * 0.035, gap * 0.93), m["wood"], 0.004))
        for x in (-1, 1):
            side.append(box((x * (wide - edge) / 2, wide * 0.487, high / 2), (edge, wide * 0.027, high), m["wood"], 0.005))
        for z in (edge / 2, high - edge / 2):
            side.append(box((0, wide * 0.488, z), (wide - edge * 2, wide * 0.025, edge), m["wood"], 0.005))
        for x in (-1, 1):
            for z in (edge / 2, high - edge / 2):
                side.append(peg((x * (wide - edge) / 2, wide * 0.501, z), 0.007, 0.006, m["steel"], axis="Y", sides=12))
        parts += moved(side, Matrix.Rotation(math.radians(90 * turn), 4, "Z"))
    for i in range(boards):
        parts.append(box((0, ((i + 0.5) / boards - 0.5) * wide * 0.96, high - 0.006), (wide * 0.96, wide * 0.9 / boards, 0.012), m["wood"], 0.003))
    return parts


def crate(m):
    return _crate(m, 0.9, 0.9, 5)


def crate_small(m):
    return _crate(m, 0.5, 0.45, 3)


def barrel(m):
    return [
        turned([(0.0, 0.283), (0.012, 0.292), (0.03, 0.288), (0.285, 0.288), (0.3, 0.299), (0.315, 0.288), (0.585, 0.288), (0.6, 0.299), (0.615, 0.288), (0.87, 0.288), (0.888, 0.292), (0.9, 0.283)], m["blue"], hole=0.268, sides=64),
        turned([(0.86, 0.272), (0.876, 0.272)], m["blue"], sides=64), turned([(0.872, 0.036), (0.894, 0.036)], m["steel"], 0.15, 0.05, bevel=0.003, sides=24), turned([(0.872, 0.02), (0.89, 0.02)], m["steel"], -0.16, -0.08, bevel=0.003, sides=20),
        turned([(0.4, 0.2895), (0.5, 0.2895)], m["white"], sides=64),
    ]


def canister(m):
    body = [(-0.15, 0.0), (0.15, 0.0), (0.172, 0.02), (0.172, 0.36), (0.12, 0.41), (-0.14, 0.41), (-0.172, 0.38), (-0.172, 0.02)]
    side = moved(plate(body, 0.17, m["green"], 0.018, 4), Matrix.Rotation(math.radians(90), 4, "Z"))
    parts = side + [turned([(0.395, 0.026), (0.43, 0.024), (0.43, 0.03), (0.452, 0.03)], m["metal"], -0.142, 0, sides=28, bevel=0.002)]
    for y in (-0.045, 0.0, 0.045):
        parts += moved(plate([(-0.09, 0.4), (-0.076, 0.4), (-0.06, 0.462), (0.06, 0.462), (0.09, 0.4), (0.106, 0.4), (0.07, 0.48), (-0.07, 0.48)], 0.016, m["green"], 0.005, 3), Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
    for sign in (-1, 1):
        for angle in (-1, 1):
            parts += moved(box((0, 0, 0), (0.012, 0.3, 0.018), m["green"], 0.005, 0, 3), Matrix.Translation((0, sign * 0.086, 0.2)) @ Matrix.Rotation(math.radians(90), 4, "Z") @ Matrix.Rotation(math.radians(angle * 46), 4, "X"))
    return parts


def cone(m):
    parts = [box((0, 0, 0.016), (0.4, 0.4, 0.032), m["rubber"], 0.008), turned([(0.028, 0.15), (0.05, 0.142), (0.6, 0.032), (0.62, 0.028)], m["orange"], hole=0.022, sides=48)]
    for low, high in ((0.2, 0.3), (0.4, 0.48)):
        parts.append(turned([(low, 0.1435 - 0.2 * (low - 0.05)), (high, 0.1435 - 0.2 * (high - 0.05))], m["white"], sides=48))
    return parts


def bucket(m):
    parts = [turned([(0.0, 0.106), (0.006, 0.11), (0.28, 0.146), (0.29, 0.154), (0.3, 0.154)], m["steel"], hole=0.142, sides=56), turned([(0.0, 0.1), (0.016, 0.102)], m["steel"], sides=48)]
    def handle(angle):
        return Vector((0.153 * math.cos(angle), 0.04 + 0.13 * math.sin(angle), 0.276 - 0.03 * math.sin(angle)))

    for i in range(24):
        p, q = handle(math.pi * i / 24), handle(math.pi * (i + 1) / 24)
        way = q - p
        parts += moved(peg((0, 0, 0), 0.0032, way.length * 1.15, m["metal"], axis="Y", sides=10, bevel=0.0004), Matrix.Translation((p + q) / 2) @ way.to_track_quat("Y", "Z").to_matrix().to_4x4())
    for sign in (-1, 1):
        parts.append(box((sign * 0.149, 0.04, 0.272), (0.012, 0.034, 0.03), m["metal"], 0.003))
    return parts


def toolbox(m):
    parts = [box((0, 0, 0.08), (0.48, 0.22, 0.15), m["red"], 0.008, 0, 3), box((0, 0, 0.176), (0.5, 0.24, 0.046), m["red"], 0.01, 0, 3), box((0, 0, 0.155), (0.486, 0.226, 0.006), m["metal"], 0.001)]
    for x in (-0.15, 0.15):
        parts += [box((x, 0.118, 0.152), (0.036, 0.012, 0.055), m["steel"], 0.003), box((x * 0.62, 0, 0.21), (0.022, 0.03, 0.034), m["metal"], 0.004)]
    parts.append(peg((0, 0, 0.234), 0.013, 0.24, m["rubber"], sides=24, bevel=0.004))
    for x in (-0.21, 0.21):
        for y in (-0.09, 0.09):
            parts.append(turned([(0.0, 0.014), (0.008, 0.014)], m["rubber"], x, y, sides=16))
    return parts


def gas_bottle(m):
    parts = [turned([*softly([(0.02, 0.1), (0.035, 0.135), (0.075, 0.155), (0.12, 0.158)]), *softly([(0.42, 0.158), (0.47, 0.156), (0.52, 0.141), (0.555, 0.108), (0.575, 0.07), (0.585, 0.045)])], m["red"], sides=56), turned([(0.0, 0.118), (0.05, 0.122)], m["red"], hole=0.11, sides=48),
             turned([(0.58, 0.02), (0.64, 0.018)], m["steel"], sides=24, bevel=0.002), turned([(0.636, 0.03), (0.66, 0.03)], m["metal"], sides=20, bevel=0.004), turned([(0.24, 0.1592), (0.31, 0.1592)], m["white"], sides=56)]
    parts.append(peg((0.03, 0, 0.61), 0.01, 0.05, m["steel"], sides=16))
    for i in range(20):
        a = math.radians(50 + i * 14)
        parts += moved(box((0, 0, 0), (0.012, 0.03, 0.022 if 2 < i < 17 else 0.11), m["red"], 0.004, 0, 2), Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((0.11, 0, 0.7 if 2 < i < 17 else 0.65)))
    return parts


def tires(m):
    parts = []
    for i in range(3):
        z = i * 0.218
        shift = ((0.0, 0.0), (0.018, -0.01), (-0.012, 0.014))[i]
        parts.append(turned([(z + 0.004, 0.2), (z + 0.0, 0.26), (z + 0.02, 0.305), (z + 0.06, 0.322), (z + 0.158, 0.322), (z + 0.198, 0.305), (z + 0.218, 0.26), (z + 0.214, 0.2)], m["rubber"], *shift, hole=0.19, sides=64))
        for k in range(36):
            a = 2 * math.pi * k / 36
            for row, lean in ((0.075, 25), (0.143, -25)):
                parts += moved(box((0, 0, 0), (0.016, 0.026, 0.05), m["rubber"], 0.003, lean, 1), Matrix.Translation((*shift, z + row)) @ Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((0.32, 0, 0)))
    return parts


def chair(m):
    parts = [box((0, 0.0, 0.455), (0.42, 0.42, 0.024), m["wood"], 0.008, 0, 3), box((0, -0.225, 0.74), (0.4, 0.018, 0.18), m["wood"], 0.007, 8, 3)]
    for x in (-0.19, 0.19):
        parts += [
            moved(turned([(0.0, 0.0125), (0.45, 0.0125)], m["metal"], sides=20, bevel=0.002), Matrix.Translation((x, 0.19, 0)) @ Matrix.Rotation(math.radians(3), 4, "X")),
            moved(turned([(0.0, 0.0125), (0.86, 0.0125)], m["metal"], sides=20, bevel=0.002), Matrix.Translation((x, -0.165, 0)) @ Matrix.Rotation(math.radians(5), 4, "X")),
            tube(-0.19, 0.18, 0.0105, 0.43, m["metal"], x=x, sides=16), tube(-0.17, 0.18, 0.008, 0.17, m["metal"], x=x, sides=16),
            turned([(0.0, 0.018), (0.02, 0.018)], m["rubber"], x, 0.19, sides=16), turned([(0.0, 0.018), (0.02, 0.018)], m["rubber"], x, -0.165, sides=16),
        ]
    parts.append(peg((0, 0.175, 0.43), 0.0105, 0.38, m["metal"], sides=16))
    return parts


def plant(m):
    parts = [turned([(0.0, 0.13), (0.012, 0.136), (0.27, 0.176), (0.272, 0.19), (0.32, 0.194)], m["clay"], hole=0.17, sides=56), turned([(0.27, 0.168), (0.29, 0.168)], m["soil"], sides=40)]
    for i in range(26):
        turn, rise = i * 2.399, 0.25 + 0.75 * ((i * 7) % 26) / 26
        length, lean = 0.42 + 0.34 * rise, 0.16 + 0.5 * (1 - rise)
        bm = bmesh.new()
        rows = []
        for k in range(9):
            t = k / 8
            out = 0.03 + math.sin(lean * 1.5) * length * t ** 1.4 * 0.62
            high = 0.28 + length * t - lean * 0.42 * t ** 2.6
            wide = 0.034 * math.sin(math.pi * min(1, t * 0.86 + 0.12)) ** 0.8 + 0.001
            rows.append([bm.verts.new((-wide, out, high + wide * 0.35)), bm.verts.new((0, out, high)), bm.verts.new((wide, out, high + wide * 0.35))])
        for a, b in zip(rows, rows[1:]):
            for k in range(2):
                bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        # Thin body instead of a single face, so it can be seen from both sides.
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.0022)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new("leaf")
        bm.to_mesh(mesh)
        bm.free()
        item = bpy.data.objects.new("leaf", mesh)
        bpy.context.scene.collection.objects.link(item)
        mesh.materials.append(m["leaf"])
        parts += moved(item, Matrix.Rotation(turn, 4, "Z"))
    return parts


def cable_drum(m):
    """Lies on its rims, the axis goes from left to right."""
    parts = []
    for x in (-0.2, 0.2):
        parts += moved(lathe([(-0.028, 0.396), (-0.02, 0.4), (0.02, 0.4), (0.028, 0.396)], 0, m["wood"], sides=64), Matrix.Translation((x, 0, 0.4)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
        for i in range(4):
            parts.append(box((x * 1.15, 0, 0.13 + i * 0.18), (0.012, 0.7 if 0 < i < 3 else 0.46, 0.09), m["wood"], 0.004))
        parts += moved(lathe([(-0.036, 0.055), (0.036, 0.055)], 0, m["steel"], hole=0.034, sides=32, bevel=0.003), Matrix.Translation((x, 0, 0.4)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
    for i in range(12):
        parts += moved(ring((0, 0, 0), 0.3, 0.262, 0.03, m["rubber"], sides=56), Matrix.Translation((-0.165 + i * 0.03, 0, 0.4)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
    return parts


BUILDERS = [crate, crate_small, barrel, canister, cone, bucket, toolbox, gas_bottle, tires, chair, plant, cable_drum]


# Large things need larger pictures
FINE = {"crate": 1024, "crate_small": 1024, "pallet": 1024, "cable_drum": 1024, "sack": 1024, "crate_fruit": 1024, "crate_fish": 1024, "towels": 1024, "lounger": 1024, "beach_chair": 1024}


def main(builders=BUILDERS, materials=surfaces):
    arguments = sys.argv[1:]
    folder = os.path.abspath(arguments.pop(0))
    pictures = None
    if "--preview" in arguments:
        index = arguments.index("--preview")
        pictures = os.path.abspath(arguments[index + 1])
        del arguments[index:index + 2]
    if "--photos" in arguments:
        index = arguments.index("--photos")
        use_photos(os.path.abspath(arguments[index + 1]))
        del arguments[index:index + 2]
    for builder in builders:
        name = builder.__name__
        if arguments and name not in arguments:
            continue
        reset()
        item = join(builder(materials()))
        item.name = name
        low = [min(v.co[i] for v in item.data.vertices) for i in range(3)]
        high = [max(v.co[i] for v in item.data.vertices) for i in range(3)]
        print(name, triangles(item), "triangles, size", *(round(b - a, 2) for a, b in zip(low, high)), "bottom", round(low[2], 3), flush=True)
        # Four times the points, so half the samples look the same from any distance
        bpy.context.scene.cycles.samples = 5 if name in FINE else 12
        bake(item, name, FINE.get(name, 512))
        export(os.path.join(folder, f"{name}.glb"))
        if pictures:
            preview(os.path.join(pictures, f"{name}.png"), (0, 0, high[2] / 2), max(high[2], high[0] - low[0]) * 2.6 + 0.15, (0.7, 1.0, 0.5))


if __name__ == "__main__":
    main()
