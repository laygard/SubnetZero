"""Builds the power-ups, the curses and the flags.

Usage: python props_power.py <output folder> [--preview folder] [object ...]
All have their origin in the middle. An object with the name "hover" turns and floats in the game, a material with the name
"cloth" waves in the wind and gets the color of the team: its first texture coordinate is 0 at the pole and 1 at the free end.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import moved, surfaces, turned  # noqa: E402
from props_more import bend, rod  # noqa: E402


def plain(name, color, glow=0.0, roughness=0.4, metallic=0.0):
    """Without pictures: things that shine or that the game colors itself."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    shader = material.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    if glow:
        shader.inputs["Emission Color"].default_value = (*color, 1)
        shader.inputs["Emission Strength"].default_value = glow
    return material


def _shell(m, cursed):
    """A cage like the frame of a socket. Curses have thorns and a crooked cage."""
    parts = []
    for z in (-0.25, 0.25):
        band = turned([(z - 0.022, 0.2), (z - 0.022, 0.235), (z - 0.01, 0.25), (z + 0.01, 0.25), (z + 0.022, 0.235), (z + 0.022, 0.2)], m["rubber" if cursed else "steel"], hole=0.19, sides=6 if cursed else 48, bevel=0.003)
        parts += moved(band, Matrix.Rotation(math.radians(9 if cursed else 0), 4, "X"))
    for i in range(3):
        turn = Matrix.Rotation(math.radians(120 * i + 30), 4, "Z")
        if cursed:
            parts += moved(bend([(0.215, 0, -0.25), (0.27, 0.03, -0.12), (0.225, -0.02, 0.02), (0.275, 0.02, 0.14), (0.215, 0, 0.25)], 0.013, m["rubber"], 8), turn)
            for z, tip in ((-0.12, -0.2), (0.14, 0.24)):
                parts += moved(moved(lathe([(0, 0.02), (0.11, 0.001)], 0, m["metal"], sides=10), Matrix.Translation((0.265, 0, z)) @ Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Rotation(tip, 4, "X")), turn)
        else:
            parts += moved(bend([(0.225, 0, -0.25), (0.262, 0, -0.15), (0.272, 0, 0), (0.262, 0, 0.15), (0.225, 0, 0.25)], 0.012, m["steel"], 10), turn)
            parts += moved(box((0.268, 0, 0), (0.022, 0.05, 0.09), m["white"], 0.005), turn)
    return parts


def _scaled(points, size):
    return [(y * size, z * size) for y, z in points]


def overheal(g):
    arm, wide = 0.15, 0.052
    return [plate([(-wide, arm), (wide, arm), (wide, wide), (arm, wide), (arm, -wide), (wide, -wide), (wide, -arm), (-wide, -arm), (-wide, -wide), (-arm, -wide), (-arm, wide), (-wide, wide)], 0.08, g, 0.012)]


def armor(g):
    outline = [(0, 0.17), (0.07, 0.14), (0.14, 0.125), (0.135, 0.0), (0.1, -0.09), (0, -0.17), (-0.1, -0.09), (-0.135, 0.0), (-0.14, 0.125), (-0.07, 0.14)]
    return [plate(outline, 0.05, g, 0.012), plate(_scaled(outline, 0.6), 0.09, g, 0.01)]


def haste(g):
    arrow = [(-0.14, 0), (0, 0.13), (0.14, 0), (0.14, -0.075), (0, 0.055), (-0.14, -0.075)]
    return [plate([(y, z + shift) for y, z in arrow], 0.06, g, 0.01) for shift in (0.045, -0.095)]


def strength(g):
    points = []
    for i in range(16):
        angle, radius = i * math.pi / 8, 0.18 if i % 4 == 0 else 0.13 if i % 2 == 0 else 0.065
        points.append((math.sin(angle) * radius, math.cos(angle) * radius))
    return [plate(points, 0.06, g, 0.008), *moved(lathe([(-0.055, 0.03), (0, 0.05), (0.055, 0.03)], 0, g, sides=24), Matrix.Rotation(math.radians(90), 4, "Z"))]


def one_shot(g):
    return [turned([(-0.17, 0.05), (-0.155, 0.055), (-0.14, 0.055), (-0.13, 0.044), (-0.12, 0.05), (0.02, 0.05), (0.05, 0.034), (0.08, 0.034), (0.13, 0.025), (0.17, 0.004)], g, sides=28)]


def wild(g):
    parts = [turned([(-0.17, 0.02), (-0.15, 0.04), (-0.12, 0.04), (-0.1, 0.02)], g, sides=20)]
    for tilt, turn in ((0, 0), (38, 0), (38, 120), (38, 240)):
        way = Matrix.Translation((0, 0, -0.12)) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(tilt), 4, "X")
        parts += moved([turned([(0.05, 0.012), (0.2, 0.012), (0.2, 0.034), (0.27, 0.002)], g, sides=14)], way)
    return parts


def inverted(g):
    arrow = [(-0.028, -0.15), (0.028, -0.15), (0.028, 0.05), (0.07, 0.05), (0, 0.16), (-0.07, 0.05), (-0.028, 0.05)]
    return [plate([(y - 0.075, z) for y, z in arrow], 0.05, g, 0.008), plate([(0.075 - y, -z) for y, z in arrow], 0.05, g, 0.008)]


POWERS = {
    overheal: (0.12, 0.85, 0.25), armor: (0.12, 0.42, 1.0), haste: (1.0, 0.72, 0.05), strength: (1.0, 0.24, 0.03),
    one_shot: (0.62, 0.08, 0.85), wild: (0.62, 0.08, 0.85), inverted: (0.62, 0.08, 0.85),
}

FLAG_HEIGHT = 2.2


def flag():
    """A pole with a swallow-tailed cloth."""
    m, low = surfaces(), -FLAG_HEIGHT / 2
    solid = [turned([(low, 0.024), (low + 0.03, 0.03), (low + 0.3, 0.03), (low + 0.32, 0.02), (-low - 0.06, 0.017)], m["metal"], sides=20),
             turned([(-low - 0.06, 0.02), (-low - 0.045, 0.036), (-low - 0.02, 0.036), (-low, 0.012)], m["steel"], sides=20)]
    for z in (0.32, 0.99):
        solid.append(turned([(z - 0.015, 0.027), (z + 0.015, 0.027)], m["steel"], sides=20, bevel=0.003))
    long, bottom, high, columns, rows = 0.95, 0.33, 0.65, 24, 14
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    grid = []
    for i in range(columns + 1):
        u = i / columns
        line = []
        for k in range(rows + 1):
            v = k / rows
            # The free end is cut out in the middle and hangs a little.
            y = 0.02 + u * (long - 0.24 * (1 - abs(2 * v - 1)))
            line.append((bm.verts.new((0, y, bottom + v * high - 0.05 * u * u)), u, v))
        grid.append(line)
    for i in range(columns):
        for k in range(rows):
            corners = [grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]]
            face = bm.faces.new([corner[0] for corner in corners])
            for loop, corner in zip(face.loops, corners):
                loop[uv].uv = (corner[1], 1 - corner[2])
    mesh = bpy.data.meshes.new("cloth")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(plain("cloth", (0.8, 0.8, 0.8), roughness=0.9))
    mesh.shade_smooth()
    cloth = bpy.data.objects.new("cloth", mesh)
    bpy.context.scene.collection.objects.link(cloth)
    return solid, cloth


def flag_stand():
    """Marks the home of a flag. Low enough to walk over it."""
    m = surfaces()
    solid = [turned([(-0.05, 0.62), (-0.03, 0.62), (0.0, 0.56), (0.0, 0.0)], m["metal"], sides=6, bevel=0.004),
             turned([(0.0, 0.3), (0.02, 0.29), (0.02, 0.0)], m["steel"], sides=40), turned([(0.02, 0.055), (0.05, 0.05), (0.05, 0.034)], m["rubber"], hole=0.034, sides=24)]
    lights = []
    for i in range(6):
        lights += moved(box((0, 0.42, 0.001), (0.3, 0.035, 0.012), None, 0.002), Matrix.Rotation(math.radians(60 * i + 30), 4, "Z"))
    light = join(lights)
    light.data.materials.clear()
    # Stiff cloth, so to say: it has the color of the team, but nothing to wave with.
    light.data.materials.append(plain("cloth", (0.8, 0.8, 0.8)))
    for loop in light.data.uv_layers.new(name="UVMap").data if not light.data.uv_layers else light.data.uv_layers[0].data:
        loop.uv = (0, 0)
    light.name = "lights"
    return solid, light


def main():
    arguments = sys.argv[1:]
    folder = os.path.abspath(arguments.pop(0))
    pictures = None
    if "--preview" in arguments:
        index = arguments.index("--preview")
        pictures = os.path.abspath(arguments[index + 1])
        del arguments[index:index + 2]
    for builder in [*POWERS, flag, flag_stand]:
        power = builder in POWERS
        name = f"power_{builder.__name__}" if power else builder.__name__
        if arguments and name not in arguments:
            continue
        reset()
        if power:
            color = POWERS[builder]
            solid = _shell(surfaces(), cursed=builder in (one_shot, wild, inverted))
            extra = join(builder(plain("glow", color, 1.6)))
            extra.name = "symbol"
        else:
            solid, extra = builder()
        item = join(solid)
        item.name = "hover" if power else "stand"
        print(name, triangles(item) + triangles(extra), "triangles", flush=True)
        bake(item, name, 256)
        # The bake has moved the names of all materials away.
        for slot in extra.material_slots:
            slot.material.name = "glow" if power else "cloth"
        extra.parent = item
        export(os.path.join(folder, f"{name}.glb"))
        if pictures:
            high = 0.6 if power or builder is flag_stand else FLAG_HEIGHT
            preview(os.path.join(pictures, f"{name}.png"), (0, 0.2 if builder is flag else 0, 0), high * 2.9, (1.0, 0.35, 0.3), (400, 400))


if __name__ == "__main__":
    main()
