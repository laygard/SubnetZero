"""Builds the shield: python shield.py <mods/base/assets/weapons> [--preview folder] [--shapes]

Own design without any lettering of real manufacturers. The origin is where the right hand holds the grip behind the plate.
Besides the body there are nodes that the game shows one after the other: "damage_1" to "damage_3", dents and cracks.
The window is a node of its own, because it is the only part one can look through.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from weapon_parts import flat  # noqa: E402
import weapons  # noqa: E402

# Middle of the plate to the left of the hand, so that it covers the body and not the arm.
X = -0.12
Y = 0.09
WIDTH, LOW, HIGH = 0.56, -0.62, 0.43
WINDOW = (0.23, 0.095)
WINDOW_Z = 0.26
SIGHT = (X, Y, WINDOW_Z)


def body(m):
    half = WIDTH / 2
    wx, wz = WINDOW[0] / 2, WINDOW[1] / 2
    parts = []
    # The plate consists of four fields around the window.
    for x0, x1, z0, z1 in ((-half, half, LOW, WINDOW_Z - wz), (-half, half, WINDOW_Z + wz, HIGH), (-half, -wx, WINDOW_Z - wz, WINDOW_Z + wz), (wx, half, WINDOW_Z - wz, WINDOW_Z + wz)):
        parts.append(box((X + (x0 + x1) / 2, Y, (z0 + z1) / 2), (x1 - x0, 0.012, z1 - z0), m["park"], 0.0006, 0, 1))
    # Rubber around the edge
    for side in (-1, 1):
        parts.append(box((X + side * half, Y, (LOW + HIGH) / 2), (0.016, 0.022, HIGH - LOW + 0.016), m["rubber"], 0.005, 0, 3))
    for z in (LOW, HIGH):
        parts.append(box((X, Y, z), (WIDTH + 0.016, 0.022, 0.016), m["rubber"], 0.005, 0, 3))
    # Frame of the window with screws
    for side in (-1, 1):
        parts.append(box((X + side * (wx + 0.013), Y + 0.004, WINDOW_Z), (0.026, 0.026, WINDOW[1] + 0.052), m["metal"], 0.003, 0, 2))
        parts.append(box((X, Y + 0.004, WINDOW_Z + side * (wz + 0.013)), (WINDOW[0], 0.026, 0.026), m["metal"], 0.003, 0, 2))
    for i in range(6):
        for side in (-1, 1):
            parts.append(peg((X - wx + i * WINDOW[0] / 5, Y + 0.0175, WINDOW_Z + side * (wz + 0.013)), 0.0042, 0.004, m["steel"], axis="Y", sides=6))
    # Ribs that make the plate stiff, and a plain field of paint across it
    for x in (-0.17, 0.0, 0.17):
        parts.append(box((X + x, Y + 0.0075, (LOW + 0.05 + 0.1) / 2), (0.03, 0.007, 0.1 - LOW - 0.05), m["park"], 0.003, 0, 3))
    parts.append(box((X, Y + 0.0065, 0.135), (WIDTH - 0.03, 0.0025, 0.05), m["white"], 0.0005, 0, 1))
    for z in (LOW + 0.03, 0.105, HIGH - 0.028):
        for x in (-0.24, -0.085, 0.085, 0.24):
            parts.append(peg((X + x, Y + 0.007, z), 0.0065, 0.006, m["steel"], axis="Y", sides=12))
    # Grip, its brackets and a pad for the forearm behind the plate
    parts.append(peg((0, 0, 0), 0.0155, 0.125, m["rubber"], axis="Z", sides=28, bevel=0.003))
    for z in (-0.068, 0.068):
        parts.append(box((0, Y / 2 - 0.004, z), (0.024, Y + 0.012, 0.012), m["metal"], 0.003, 0, 2))
    parts.append(box((0.03, Y - 0.026, -0.2), (0.13, 0.04, 0.16), m["rubber"], 0.014, 0, 4))
    for z in (-0.25, -0.15):
        parts.append(box((0.03, Y - 0.049, z), (0.14, 0.004, 0.03), m["polymer"], 0.001, 0, 1))
    return parts


def plain(name, color, roughness, metallic=0.0, alpha=1.0):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    shader = material.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Alpha"].default_value = alpha
    if alpha < 1:
        material.surface_render_method = "BLENDED"
    return material


def window():
    item = box((X, Y, WINDOW_Z), (WINDOW[0] + 0.004, 0.008, WINDOW[1] + 0.004), plain("window", (0.5, 0.62, 0.62), 0.08, 0, 0.16), 0.0005, 0, 1)
    item.name = "window"
    return item


def damage(level, dark, bright, crack):
    """Craters of bullets on the plate, and from the second level on cracks in the window."""
    rng = random.Random(40 + level)
    parts = []
    for _ in range(4 + level * 3):
        x, z = rng.uniform(-0.23, 0.23), rng.uniform(LOW + 0.08, HIGH - 0.05)
        if abs(x) < WINDOW[0] / 2 + 0.04 and abs(z - WINDOW_Z) < WINDOW[1] / 2 + 0.04:
            continue
        size = rng.uniform(0.007, 0.012)
        parts.append(peg((X + x, Y + 0.0118, z), size, 0.0016, bright, axis="Y", sides=9))
        parts.append(peg((X + x + 0.001, Y + 0.0124, z - 0.001), size * 0.62, 0.0016, dark, axis="Y", sides=8))
    if level > 1:
        middle = (rng.uniform(-0.07, 0.07), rng.uniform(-0.02, 0.02))
        for i in range(7):
            angle = i * math.tau / 7 + rng.uniform(-0.3, 0.3)
            x, z = middle
            for _ in range(4):
                step = rng.uniform(0.012, 0.024)
                nx, nz = x + math.cos(angle) * step, z + math.sin(angle) * step
                if abs(nx) > WINDOW[0] / 2 or abs(nz) > WINDOW[1] / 2:
                    break
                line = plate([(-0.0002, -0.0006), (step, -0.0004), (step, 0.0004), (-0.0002, 0.0006)], 0.0009, crack, 0, 1)
                # A plate lies in the YZ plane. Here it has to lie in the window.
                line.data.transform(Matrix.Translation((X + x, Y + 0.0046, WINDOW_Z + z)) @ Matrix.Rotation(-angle, 4, "Y") @ Matrix.Rotation(math.radians(-90), 4, "Z"))
                parts.append(line)
                (x, z), angle = (nx, nz), angle + rng.uniform(-0.45, 0.45)
    item = join(parts)
    item.name = f"damage_{level}"
    return item


def main():
    arguments = sys.argv[1:]
    folder = os.path.abspath(arguments.pop(0))
    reset()
    surfaces = weapons.surfaces()
    item = join(list(flat(body(surfaces))), weighted=True, clean=True)
    touched(surfaces.values(), [(0, 0, 0), (0, 0, -9)])
    item.name = "shield"
    if "--shapes" not in arguments:
        bpy.context.scene.cycles.samples = 6
        bake(item, "shield", 1024)
    window()
    dark, bright, crack = plain("dent", (0.012, 0.012, 0.013), 0.9), plain("bare", (0.5, 0.5, 0.5), 0.35, 1), plain("crack", (0.85, 0.9, 0.9), 0.5)
    for level in (1, 2, 3):
        damage(level, dark, bright, crack)
    anchor("muzzle", (X, Y + 0.03, 0), item)
    anchor("sight", SIGHT, item)
    if "--shapes" not in arguments:
        export(os.path.join(folder, "shield.glb"), export_image_quality=84)
    print(triangles(item), "triangles")
    if "--preview" in arguments:
        pictures = arguments[arguments.index("--preview") + 1]
        if "--shapes" in arguments:
            for slot in item.material_slots:
                show(slot.material)
        preview(os.path.join(pictures, "shield_front.png"), (X, 0, -0.1), 2.6, (0.45, 1.0, 0.25))
        preview(os.path.join(pictures, "shield_back.png"), (X, 0, -0.1), 2.6, (0.5, -1.0, 0.25))


if __name__ == "__main__":
    main()
