"""Builds the weapon models of the base game. Own designs without real manufacturers.

Usage: python weapons.py <output folder> [--preview folder] [--shapes] [weapon ...]
With --shapes nothing is exported, only quick pictures are made.
The origin is where the right hand holds the grip.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
import weapons_fun as fun  # noqa: E402
import weapons_more as more  # noqa: E402
from weapon_parts import flat  # noqa: E402
from weapons_details import details  # noqa: E402
from weapons_pistols import pistol_auto, pistol_burst, pistol_dual, pistol_revolver, pistol_silenced, pistol_standard  # noqa: E402
from weapons_rifles import rifle_allround, rifle_budget, rifle_budget_b, rifle_burst, rifle_heavy, rifle_scoped, rifle_silenced  # noqa: E402
from weapons_shotguns import shotgun_pump  # noqa: E402


# Between the two pistols of a pair. The character holds its hands this far apart, too.
PAIR_DISTANCE = 0.34


def surfaces():
    """All finishes. Several of them share a name in the file, so that a skin changes them together."""
    dark_oak, oil = (0.045, 0.016, 0.006), dict(rounding=0.0006, touch=0.8)
    return {
        # Anodized aluminium, phosphated steel, blued steel, bare steel
        "metal": surface("metal", (0.034, 0.035, 0.038), 0.46, 0.55, 0.75, (0.36, 0.36, 0.37), bump=0.00004, bump_scale=1500, rounding=0.0006, touch=0.5),
        "park": surface("metal", (0.05, 0.051, 0.05), 0.62, 0.6, 0.65, (0.3, 0.3, 0.3), bump=0.00007, bump_scale=1300, rounding=0.0005, touch=0.4),
        "blued": surface("metal", (0.026, 0.029, 0.037), 0.29, 0.85, 0.7, (0.42, 0.42, 0.43), bump=0.00002, pattern="brushed", rounding=0.0006, touch=0.3),
        "steel": surface("steel", (0.42, 0.42, 0.43), 0.28, 1.0, 0.4, (0.7, 0.7, 0.7), bump=0.00002, pattern="brushed", rounding=0.0005),
        "polymer": surface("polymer", (0.024, 0.025, 0.026), 0.66, 0.0, 0.45, (0.085, 0.085, 0.085), bump=0.0001, bump_scale=1300, rounding=0.0007, touch=0.7),
        "stipple": surface("polymer", (0.021, 0.022, 0.023), 0.82, 0.0, 0.3, (0.07, 0.07, 0.07), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "rubber": surface("polymer", (0.014, 0.014, 0.0145), 0.9, 0.0, 0.15, (0.05, 0.05, 0.05), bump=0.0001, bump_scale=900, rounding=0.0007),
        "tan": surface("polymer", (0.19, 0.145, 0.088), 0.66, 0.0, 0.5, (0.32, 0.26, 0.18), bump=0.0001, bump_scale=1300, rounding=0.0007, touch=0.7),
        "tan_stipple": surface("polymer", (0.17, 0.13, 0.078), 0.82, 0.0, 0.3, (0.28, 0.22, 0.15), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "wood": surface("wood", (0.23, 0.093, 0.032), 0.4, 0.0, 0.35, (0.34, 0.18, 0.085), (dark_oak, 42.0, 0.11), bump=0.00012, pattern="rings", **oil),
        "checker": surface("wood", (0.16, 0.062, 0.021), 0.55, 0.0, 0.3, (0.3, 0.16, 0.08), (dark_oak, 42.0, 0.11), bump=0.0007, bump_scale=560.0, pattern="checker", **oil),
        "glass": surface("glass", (0.02, 0.035, 0.05), 0.12, 0.5),
        "olive": surface("body", (0.075, 0.085, 0.045), 0.62, 0.0, 0.7, (0.2, 0.2, 0.15), bump=0.0001, bump_scale=1100, rounding=0.0007, touch=0.6),
        "olive_stipple": surface("body", (0.066, 0.075, 0.04), 0.82, 0.0, 0.3, (0.16, 0.16, 0.12), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "grey": surface("body", (0.16, 0.175, 0.165), 0.55, 0.1, 0.8, (0.4, 0.4, 0.4), bump=0.0001, bump_scale=900, rounding=0.0007, touch=0.6),
        "white": surface("stripe", (0.55, 0.55, 0.5), 0.5, 0.0),
        "red": surface("mark", (0.6, 0.02, 0.01), 0.4, 0.0),
        "dark": surface("metal", (0.006, 0.006, 0.007), 0.8, 0.2),
        "mark_light": surface("metal", (0.2, 0.2, 0.2), 0.6, 0.4),
        "brass": surface("brass", (0.55, 0.36, 0.12), 0.3, 1.0, 0.4, (0.8, 0.6, 0.3), bump=0.00004, bump_scale=700, rounding=0.0005),
        "paint": surface("body", (0.32, 0.03, 0.02), 0.5, 0.2, 0.9, (0.4, 0.4, 0.41), bump=0.0001, bump_scale=500, rounding=0.0006),
        "yellow": surface("body", (0.62, 0.42, 0.02), 0.5, 0.0, 0.5, (0.75, 0.6, 0.2), bump=0.0001, bump_scale=1100, rounding=0.0007, touch=0.4),
        "orange": surface("mark", (0.72, 0.2, 0.01), 0.45, 0.0),
        "pink": surface("body", (0.7, 0.12, 0.3), 0.45, 0.0, 0.4, (0.8, 0.4, 0.5)),
        "blue": surface("stripe", (0.03, 0.2, 0.6), 0.4, 0.0),
        "green": surface("stripe", (0.08, 0.42, 0.1), 0.45, 0.0),
    }


def optic(m, y, z):
    """Compact sight without magnification."""
    return [
        ring((0, y, z + 0.022), 0.0185, 0.0155, 0.05, m["metal"]),
        # Open tube, so that one can look through it.
        box((0, y + 0.012, z + 0.0085), (0.004, 0.004, 0.005), m["red"], 0.0008),
        box((0, y, z + 0.0035), (0.024, 0.036, 0.009), m["metal"], 0.0015),
        peg((0.019, y + 0.004, z + 0.022), 0.007, 0.009, m["metal"]),
        peg((0, y + 0.004, z + 0.042), 0.006, 0.008, m["metal"], axis="Z"),
        box((0.0145, y, z + 0.004), (0.006, 0.012, 0.012), m["metal"], 0.001),
    ]


def pistol_grip(m, material, top=0.018, lean=0.022, length=0.105):
    """The hand sits at the origin."""
    points = [(0.022, top), (-0.022, top), (-0.026, top - 0.015), (-0.022 - lean * 0.4, top - length * 0.45),
              (-0.024 - lean, top - length), (0.012 - lean, top - length - 0.004), (0.016 - lean * 0.5, top - length * 0.6), (0.017, top - length * 0.35)]
    parts = [plate(points, 0.027, material, 0.007, 3)]
    for i in range(6):
        z = top - 0.034 - i * 0.0105
        parts.append(box((0, -0.004 - (top - z) * lean / length, z), (0.0285, 0.026, 0.0035), material, 0.0012, 12))
    return parts


def smg_compact(m):
    upper = [(-0.13, 0.034), (-0.13, 0.066), (-0.12, 0.074), (0.15, 0.074), (0.158, 0.066), (0.158, 0.034)]
    lower = [(-0.07, 0.036), (0.13, 0.036), (0.126, 0.02), (0.105, -0.012), (0.066, -0.014), (0.06, 0.008), (-0.028, 0.01), (-0.066, 0.024)]
    hand = [(0.142, 0.07), (0.25, 0.068), (0.256, 0.06), (0.254, 0.03), (0.24, 0.02), (0.142, 0.02)]
    parts = [
        plate(upper, 0.036, m["metal"], 0.006, 3), plate(lower, 0.032, m["polymer"], 0.004), plate(hand, 0.04, m["polymer"], 0.009, 3), pistol_grip(m, m["polymer"]),
        lathe([(0.25, 0.0085), (0.29, 0.0085), (0.29, 0.0125), (0.335, 0.0125)], 0.05, m["metal"], hole=0.0055, bevel=0.001),
        trigger(0.018, 0.012, m["metal"], m["polymer"]), rail(-0.115, 0.14, 0.0735, m["metal"]), optic(m, 0.01, 0.081),
        plate([(0.07, 0.0), (0.103, 0.0), (0.108, -0.09), (0.114, -0.185), (0.08, -0.188), (0.073, -0.09)], 0.022, m["metal"], 0.003),
        box((0, 0.0975, -0.188), (0.0245, 0.04, 0.008), m["polymer"], 0.002, 2), box((0.0175, 0.03, 0.057), (0.004, 0.05, 0.016), m["steel"], 0.001),
        peg((-0.022, 0.08, 0.063), 0.005, 0.018, m["metal"]), peg((0, 0.045, 0.02), 0.004, 0.036, m["metal"]), peg((0, -0.035, 0.026), 0.004, 0.036, m["metal"]),
        # Folding stock made of two rods
        tube(-0.3, -0.12, 0.0045, 0.058, m["metal"], x=0.013), tube(-0.3, -0.12, 0.0045, 0.058, m["metal"], x=-0.013),
        plate([(-0.312, 0.074), (-0.296, 0.074), (-0.292, 0.04), (-0.298, -0.03), (-0.312, -0.032)], 0.034, m["polymer"], 0.004, 3),
        box((0, -0.13, 0.054), (0.038, 0.016, 0.034), m["metal"], 0.003), box((0, 0.13, 0.079), (0.01, 0.012, 0.012), m["metal"], 0.0015),
    ]
    for i in range(5):
        for x in (-0.0206, 0.0206):
            parts.append(box((x, 0.165 + i * 0.0165, 0.045), (0.0015, 0.0085, 0.022), m["metal"], 0.0006, 0, 1))
    return parts, (0, 0.336, 0.05), (0, 0.2, 0.012)


def sniper_heavy(m):
    chassis = [(-0.13, 0.012), (-0.13, 0.04), (0.33, 0.04), (0.342, 0.03), (0.335, 0.008), (0.2, -0.002), (0.13, -0.006), (0.12, -0.018), (0.052, -0.018), (0.046, 0.0), (-0.03, 0.002)]
    stock = [(-0.12, 0.044), (-0.2, 0.052), (-0.23, 0.074), (-0.35, 0.074), (-0.358, 0.066), (-0.358, -0.062), (-0.346, -0.07), (-0.325, -0.06), (-0.25, -0.012), (-0.16, -0.004), (-0.12, 0.008)]
    action = [(-0.12, 0.036), (-0.12, 0.066), (-0.108, 0.074), (0.15, 0.074), (0.16, 0.066), (0.16, 0.036)]
    parts = [
        plate(chassis, 0.04, m["tan"], 0.007, 3), plate(stock, 0.038, m["tan"], 0.008, 3), plate(action, 0.034, m["metal"], 0.008, 3), pistol_grip(m, m["tan"], 0.012), trigger(0.02, 0.002, m["metal"], m["tan"]),
        lathe([(0.155, 0.017), (0.24, 0.0145), (0.72, 0.0115), (0.72, 0.0175), (0.728, 0.019), (0.79, 0.019), (0.798, 0.016)], 0.055, m["metal"], hole=0.007),
        plate([(0.058, 0.0), (0.116, 0.0), (0.118, -0.066), (0.06, -0.066)], 0.027, m["metal"], 0.003), box((0, 0.089, -0.068), (0.03, 0.064, 0.008), m["tan"], 0.002),
        rail(-0.1, 0.15, 0.0735, m["metal"]), box((0, -0.36, 0.002), (0.041, 0.018, 0.142), m["polymer"], 0.005, 0, 3),
        # Scope
        lathe([(-0.16, 0.019), (-0.155, 0.0215), (-0.105, 0.0215), (-0.085, 0.0152), (0.09, 0.0152), (0.14, 0.026), (0.2, 0.026), (0.204, 0.0245)], 0.122, m["metal"], sides=48),
        peg((0, 0.2035, 0.122), 0.0235, 0.002, m["glass"], axis="Y", sides=40), peg((0, -0.16, 0.122), 0.0175, 0.002, m["glass"], axis="Y", sides=40),
        peg((0, 0.005, 0.145), 0.0115, 0.022, m["metal"], axis="Z", sides=32), peg((0.024, 0.005, 0.122), 0.0115, 0.022, m["metal"], sides=32), box((0, 0.005, 0.122), (0.034, 0.03, 0.034), m["metal"], 0.006, 0, 3),
        # Bolt
        tube(-0.17, -0.115, 0.0095, 0.056, m["steel"]), box((0.026, -0.085, 0.05), (0.03, 0.009, 0.009), m["steel"], 0.003), peg((0.05, -0.085, 0.036), 0.0088, 0.03, m["polymer"], axis="Z"),
        box((0.0165, 0.045, 0.058), (0.004, 0.09, 0.016), m["steel"], 0.001),
    ]
    for y in (-0.055, 0.07):
        parts += [ring((0, y, 0.122), 0.0195, 0.0145, 0.018, m["metal"]), box((0, y, 0.094), (0.024, 0.018, 0.026), m["metal"], 0.002)]
    for i in range(4):
        parts.append(box((0, 0.738 + i * 0.0145, 0.055), (0.0395, 0.0065, 0.014), m["steel"], 0.001, 0, 1))
    for side in (-1, 1):
        # Folded bipod
        parts += [tube(0.12, 0.32, 0.006, -0.012, m["metal"], x=side * 0.018), tube(0.1, 0.124, 0.0075, -0.012, m["polymer"], x=side * 0.018)]
        for i in range(5):
            parts.append(box((side * 0.0203, 0.185 + i * 0.028, 0.025), (0.002, 0.018, 0.008), m["metal"], 0.0009, 0, 1))
    parts.append(box((0, 0.318, 0.0), (0.05, 0.02, 0.018), m["metal"], 0.003))
    return parts, (0, 0.8, 0.055), (0, 0.27, -0.005)


def knife(m):
    blade = [(0.055, 0.017), (0.185, 0.014), (0.222, 0.004), (0.236, -0.006), (0.21, -0.012), (0.12, -0.016), (0.072, -0.013), (0.055, -0.013)]
    bm = bmesh.new()
    # Sharp lower edge: the thickness goes to zero towards the bottom.
    ridge = [(y, max(min(z - 0.004, 0.009), -0.002)) for y, z in blade]
    outline = [bm.verts.new((0, y, z)) for y, z in blade]
    sides = [[bm.verts.new((x * (0.35 if 0.2 < y else 1), y, z * 0.55)) for y, z in ridge] for x in (-0.0022, 0.0022)]
    for ring_, flip in ((sides[0], False), (sides[1], True)):
        for i in range(len(blade)):
            j = (i + 1) % len(blade)
            face = (outline[i], outline[j], ring_[j], ring_[i])
            bm.faces.new(face if not flip else tuple(reversed(face)))
        bm.faces.new(ring_ if not flip else list(reversed(ring_)))
    mesh = bpy.data.meshes.new("blade")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    item = bpy.data.objects.new("blade", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(m["steel"])
    grip = [(0.05, 0.013), (0.02, 0.016), (-0.03, 0.013), (-0.062, 0.015), (-0.07, 0.008), (-0.066, -0.013), (-0.05, -0.012), (-0.02, -0.016), (0.01, -0.012), (0.034, -0.017), (0.05, -0.013)]
    parts = [item, plate(grip, 0.024, m["polymer"], 0.008, 4), plate([(0.048, 0.024), (0.056, 0.024), (0.057, -0.024), (0.05, -0.028)], 0.014, m["metal"], 0.002), box((0, -0.072, 0.0), (0.018, 0.01, 0.022), m["metal"], 0.003)]
    for i in range(8):
        parts.append(box((0, 0.03 - i * 0.011, 0), (0.0255, 0.004, 0.026), m["polymer"], 0.0016))
    return parts, (0, 0.236, 0.0), None


def upright(item):
    """Turns a part from the barrel direction to the vertical."""
    item.data.transform(Matrix.Rotation(math.radians(90), 4, "X"))
    return item


def fuse(m, z):
    """Head with lever and ring, the same for all grenades."""
    ring_ = ring((0.024, -0.012, z + 0.006), 0.012, 0.0098, 0.0018, m["steel"], 24)
    return [
        upright(lathe([(z - 0.008, 0.013), (z, 0.013), (z + 0.004, 0.0095), (z + 0.017, 0.0095), (z + 0.019, 0.008)], 0, m["metal"], sides=24)),
        plate([(-0.006, z + 0.022), (0.016, z + 0.022), (0.03, z + 0.008), (0.031, z - 0.052), (0.027, z - 0.052), (0.026, z + 0.006), (0.014, z + 0.018), (-0.006, z + 0.018)], 0.011, m["metal"], 0.0012),
        ring_, peg((0.006, -0.001, z + 0.012), 0.0016, 0.03, m["steel"]),
    ]


def grenade_frag(m):
    body = [(-0.038, 0.012), (-0.034, 0.021), (-0.02, 0.0285), (0.0, 0.031), (0.018, 0.0275), (0.03, 0.018), (0.034, 0.013)]
    parts = [upright(lathe(body, 0, m["olive"], sides=36))] + fuse(m, 0.038)
    for z in (-0.022, -0.008, 0.006, 0.02):
        radius = 0.0312 - abs(z) * abs(z) * 14
        parts.append(upright(lathe([(z - 0.0018, radius - 0.002), (z - 0.0012, radius + 0.0009), (z + 0.0012, radius + 0.0009), (z + 0.0018, radius - 0.002)], 0, m["olive"], sides=36)))
    return parts, (0, 0.03, 0), None


def grenade_flash(m):
    parts = [upright(lathe([(-0.052, 0.0185), (0.036, 0.0185)], 0, m["metal"], sides=36, bevel=0.0015))] + fuse(m, 0.044)
    for z in (-0.05, 0.028):
        parts.append(upright(lathe([(z, 0.0215), (z + 0.012, 0.0215)], 0, m["metal"], sides=6, bevel=0.002)))
    for i in range(6):
        a = i * math.pi / 3
        for z in (-0.022, 0.004):
            hole = peg((0, 0, 0), 0.0062, 0.002, m["polymer"], axis="Y")
            hole.data.transform(Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((0, 0.0182, z)))
            parts.append(hole)
    parts.append(upright(lathe([(0.018, 0.0189), (0.023, 0.0189)], 0, m["white"], sides=36)))
    return parts, (0, 0.03, 0), None


def grenade_smoke(m):
    parts = [upright(lathe([(-0.062, 0.0255), (-0.058, 0.0275), (0.04, 0.0275), (0.044, 0.0255), (0.044, 0.02)], 0, m["grey"], sides=40))] + fuse(m, 0.052)
    parts.append(upright(lathe([(-0.02, 0.0279), (-0.006, 0.0279)], 0, m["white"], sides=40)))
    for z in (-0.057, 0.036):
        parts.append(upright(lathe([(z - 0.002, 0.027), (z - 0.0012, 0.0286), (z + 0.0012, 0.0286), (z + 0.002, 0.027)], 0, m["grey"], sides=40)))
    return parts, (0, 0.03, 0), None


def charge(m):
    """Object of the tactical mode: packs with a control unit. The origin is the middle."""
    parts = [box((0, 0, -0.088), (0.32, 0.3, 0.018), m["metal"], 0.004)]
    for i in range(4):
        parts.append(box(((i - 1.5) * 0.074, 0.02, -0.03), (0.068, 0.22, 0.1), m["tan"], 0.009, segments=3))
    for y in (-0.05, 0.09):
        parts.append(box((0, y, -0.028), (0.306, 0.026, 0.108), m["polymer"], 0.004))
    parts += [
        box((0, 0.02, 0.042), (0.17, 0.13, 0.036), m["polymer"], 0.007, segments=3), box((0, 0.052, 0.0605), (0.12, 0.036, 0.004), m["glass"], 0.001),
        peg((0.062, -0.02, 0.064), 0.008, 0.012, m["red"], axis="Z"), peg((-0.05, -0.02, 0.064), 0.011, 0.01, m["steel"], axis="Z"),
        tube(-0.135, 0.13, 0.0045, 0.03, m["red"], x=0.115), tube(-0.135, 0.13, 0.0045, 0.03, m["metal"], x=-0.115),
        lathe([(-0.02, 0.0025), (0.0, 0.0025)], 0.06, m["metal"], 0.07),
    ]
    for x in range(3):
        for y in range(2):
            parts.append(box((-0.018 + x * 0.02, 0.004 - y * 0.02, 0.0615), (0.013, 0.013, 0.005), m["metal"], 0.0012))
    antenna = peg((0.075, 0.075, 0.1), 0.0025, 0.11, m["metal"], axis="Z", sides=10)
    parts.append(antenna)
    return parts, (0, 0, 0.1), None


def _slim_pistol(m):
    slide = [(-0.052, 0.034), (-0.05, 0.053), (-0.04, 0.0585), (0.13, 0.0585), (0.139, 0.052), (0.139, 0.036), (0.06, 0.034)]
    frame = [(-0.04, 0.035), (0.128, 0.035), (0.126, 0.026), (0.052, 0.018), (0.028, 0.012), (-0.026, 0.012), (-0.056, 0.034), (-0.058, 0.04), (-0.046, 0.039)]
    grip = [(0.024, 0.016), (-0.026, 0.016), (-0.034, 0.0), (-0.033, -0.03), (-0.045, -0.084), (-0.006, -0.09), (0.004, -0.04), (0.016, -0.008)]
    parts = [
        plate(slide, 0.024, m["steel"], 0.0035, 3), plate(frame, 0.022, m["steel"], 0.003), plate(grip, 0.022, m["steel"], 0.004), trigger(0.022, 0.017, m["metal"], m["steel"], 0.0055),
        lathe([(0.12, 0.0066), (0.146, 0.0066)], 0.047, m["metal"], hole=0.0045, bevel=0.0008), tube(0.06, 0.128, 0.0052, 0.03, m["metal"]),
        plate([(0.02, 0.008), (-0.026, 0.01), (-0.031, -0.005), (-0.031, -0.03), (-0.041, -0.078), (-0.01, -0.083), (0.0, -0.04), (0.012, -0.012)], 0.03, m["wood"], 0.006, 3),
        box((0, 0.128, 0.0605), (0.0035, 0.009, 0.005), m["metal"], 0.0008), box((0, -0.036, 0.0605), (0.014, 0.008, 0.0055), m["metal"], 0.0008),
        box((0.0092, 0.03, 0.052), (0.0065, 0.034, 0.0085), m["metal"], 0.001), plate([(-0.046, 0.04), (-0.038, 0.04), (-0.05, 0.058), (-0.06, 0.056)], 0.007, m["metal"], 0.0012),
        box((0, -0.026, -0.091), (0.024, 0.042, 0.006), m["metal"], 0.002, 6), peg((0.0, -0.014, -0.02), 0.003, 0.0312, m["steel"]), peg((0.0, -0.028, -0.066), 0.003, 0.0312, m["steel"]),
    ]
    for i in range(7):
        for x in (-0.0121, 0.0121):
            parts.append(box((x, -0.036 + i * 0.0045, 0.045), (0.0014, 0.0022, 0.018), m["metal"], 0.0004, 0, 1))
    return parts


def shotgun_sawed(m):
    """Two barrels side by side, cut short at both ends."""
    receiver = [(-0.06, 0.022), (-0.062, 0.04), (-0.045, 0.062), (0.0, 0.07), (0.058, 0.07), (0.062, 0.06), (0.062, 0.012), (0.03, 0.006), (-0.03, 0.01)]
    grip = [(-0.03, 0.052), (-0.056, 0.05), (-0.076, 0.03), (-0.086, -0.012), (-0.112, -0.066), (-0.128, -0.082), (-0.118, -0.1), (-0.086, -0.098), (-0.064, -0.066), (-0.036, -0.022), (-0.012, 0.01), (-0.01, 0.03)]
    fore = [(0.07, 0.034), (0.23, 0.036), (0.238, 0.028), (0.226, 0.012), (0.16, 0.006), (0.09, 0.006), (0.07, 0.014)]
    parts = [
        plate(receiver, 0.05, m["steel"], 0.007, 4), plate(grip, 0.034, m["wood"], 0.012, 4), plate(fore, 0.052, m["wood"], 0.006, 3),
        trigger(0.002, 0.01, m["metal"], m["metal"], 0.0065), plate([(0.03, 0.01), (0.037, 0.01), (0.034, -0.002), (0.038, -0.013), (0.034, -0.014), (0.028, -0.002)], 0.0065, m["metal"], 0.001),
        plate([(-0.048, 0.058), (-0.03, 0.064), (-0.036, 0.07), (-0.062, 0.076), (-0.068, 0.07)], 0.009, m["metal"], 0.002),
        box((0, 0.17, 0.0695), (0.008, 0.21, 0.004), m["metal"], 0.0008), peg((0, 0.268, 0.0735), 0.0025, 0.005, m["steel"], axis="Z"),
        peg((0, 0.05, 0.022), 0.006, 0.053, m["metal"]), box((0, 0.072, 0.03), (0.046, 0.02, 0.03), m["metal"], 0.004), box((0, 0.232, 0.03), (0.018, 0.018, 0.01), m["metal"], 0.003),
        peg((0.0, -0.066, -0.01), 0.004, 0.036, m["steel"]),
    ]
    for side in (-1, 1):
        parts += [
            lathe([(0.055, 0.0148), (0.1, 0.0132), (0.28, 0.0122)], 0.053, m["metal"], side * 0.0137, hole=0.0098, sides=40, bevel=0.0008),
            tube(0.045, 0.06, 0.0165, 0.053, m["steel"], side * 0.0122), box((side * 0.0252, 0.012, 0.045), (0.0015, 0.05, 0.026), m["metal"], 0.0006),
        ]
    for i in range(8):
        parts.append(box((0, 0.092 + i * 0.016, 0.021), (0.0535, 0.005, 0.02), m["wood"], 0.0018))
    return parts, (0, 0.282, 0.053), (0, 0.16, 0.0)


def smg_cheap(m):
    """Simple tube of sheet metal with the magazine in front."""
    parts = [
        lathe([(-0.13, 0.02), (-0.12, 0.0235), (0.19, 0.0235), (0.196, 0.0215)], 0.052, m["metal"], sides=48), tube(-0.146, -0.126, 0.021, 0.052, m["steel"]),
        lathe([(0.19, 0.0105), (0.21, 0.0088), (0.3, 0.0088)], 0.052, m["metal"], hole=0.006, bevel=0.0008), tube(0.186, 0.202, 0.0195, 0.052, m["steel"]),
        plate([(-0.055, 0.036), (0.06, 0.036), (0.056, 0.014), (-0.04, 0.012)], 0.026, m["metal"], 0.003), pistol_grip(m, m["polymer"], 0.02, 0.026, 0.1), trigger(0.018, 0.014, m["metal"], m["metal"], 0.0065),
        # Housing and long straight magazine
        plate([(0.088, 0.042), (0.136, 0.042), (0.134, -0.03), (0.09, -0.03)], 0.032, m["metal"], 0.003), plate([(0.094, 0.0), (0.13, 0.0), (0.13, -0.19), (0.094, -0.19)], 0.022, m["steel"], 0.002),
        box((0, 0.112, -0.192), (0.026, 0.042, 0.007), m["metal"], 0.002), box((0, 0.085, -0.022), (0.014, 0.006, 0.022), m["steel"], 0.001, -12),
        # Bolt handle in its slot
        box((0.0215, 0.035, 0.064), (0.006, 0.12, 0.006), m["polymer"], 0.001), peg((0.034, 0.072, 0.066), 0.0055, 0.026, m["steel"]),
        box((0.022, 0.13, 0.057), (0.005, 0.04, 0.017), m["polymer"], 0.001),
        plate([(0.17, 0.072), (0.19, 0.072), (0.188, 0.094), (0.176, 0.094)], 0.006, m["metal"], 0.001), plate([(-0.11, 0.072), (-0.088, 0.072), (-0.094, 0.09), (-0.106, 0.09)], 0.016, m["metal"], 0.0015),
        # Stock bent from one piece of wire
        tube(-0.33, -0.135, 0.0048, 0.052, m["steel"], x=0.02), tube(-0.33, -0.135, 0.0048, 0.052, m["steel"], x=-0.02),
        peg((0, -0.33, 0.052), 0.0048, 0.046, m["steel"]), box((0, -0.334, -0.012), (0.04, 0.008, 0.13), m["metal"], 0.003, 4), box((0, -0.138, 0.052), (0.05, 0.016, 0.018), m["metal"], 0.003),
    ]
    for i in range(6):
        for a in (35, 90, 145, 215, 325):
            hole = box((0, 0, 0.0228), (0.007, 0.012, 0.0022), m["polymer"], 0.0008, 0, 1)
            if i < 3:
                hole.data.transform(Matrix.Translation((0, 0.145 + i * 0.016, 0.052)) @ Matrix.Rotation(math.radians(a - 90), 4, "Y"))
                parts.append(hole)
            else:
                bpy.data.objects.remove(hole)
    return parts, (0, 0.301, 0.052), (0, 0.112, -0.045)


def smg_fast(m):
    """Very short, with the magazine inside the grip."""
    body = [(-0.12, 0.028), (-0.124, 0.06), (-0.112, 0.078), (0.12, 0.078), (0.134, 0.066), (0.136, 0.034), (0.126, 0.022), (0.03, 0.018), (-0.04, 0.02)]
    grip = [(0.026, 0.02), (-0.028, 0.02), (-0.034, 0.0), (-0.032, -0.05), (-0.038, -0.1), (0.008, -0.104), (0.014, -0.05), (0.022, -0.01)]
    parts = [
        plate(body, 0.04, m["polymer"], 0.007, 4), plate(grip, 0.033, m["polymer"], 0.008, 3), trigger(0.024, 0.02, m["metal"], m["polymer"]),
        plate([(-0.032, -0.09), (0.004, -0.094), (0.0, -0.2), (-0.036, -0.196)], 0.022, m["metal"], 0.0025), box((0, -0.019, -0.2), (0.027, 0.044, 0.01), m["polymer"], 0.003, 6),
        lathe([(0.13, 0.0095), (0.162, 0.0095), (0.164, 0.0115), (0.19, 0.0115)], 0.052, m["metal"], hole=0.0058, bevel=0.001),
        rail(-0.1, 0.11, 0.0775, m["metal"]), optic(m, -0.015, 0.085), box((0.0195, 0.02, 0.06), (0.004, 0.05, 0.017), m["steel"], 0.001),
        plate([(0.086, 0.024), (0.128, 0.024), (0.122, -0.036), (0.112, -0.066), (0.09, -0.066), (0.088, -0.02)], 0.026, m["polymer"], 0.008, 3),
        box((0, 0.06, 0.082), (0.014, 0.024, 0.008), m["metal"], 0.002), peg((-0.0205, 0.0, 0.034), 0.006, 0.005, m["metal"]), box((-0.023, 0.006, 0.034), (0.002, 0.018, 0.005), m["metal"], 0.0008, 20),
        # Folded shoulder rest along the right side
        box((0.0235, -0.03, 0.044), (0.006, 0.19, 0.01), m["metal"], 0.002), box((0.0235, 0.072, 0.024), (0.008, 0.016, 0.058), m["metal"], 0.003), box((0, -0.126, 0.052), (0.044, 0.012, 0.044), m["metal"], 0.003),
        box((0, 0.13, 0.05), (0.03, 0.012, 0.03), m["metal"], 0.003),
    ]
    for i in range(6):
        parts.append(box((0, -0.01 - i * 0.0006, -0.018 - i * 0.012), (0.0344, 0.036, 0.0035), m["polymer"], 0.0012, 4, 1))
    for i in range(5):
        for x in (-0.0204, 0.0204):
            parts.append(box((x, 0.085 + i * 0.0085, 0.066), (0.0014, 0.0042, 0.014), m["metal"], 0.0005, 18, 1))
    return parts, (0, 0.191, 0.052), (0, 0.105, -0.028)


def _scope(m, z, y0, y1, radius=0.0135, front=0.021):
    """Telescopic sight between y0 and y1 at the height z."""
    middle = (y0 + y1) / 2
    return [
        lathe([(y0, radius + 0.003), (y0 + 0.004, radius + 0.005), (y0 + 0.04, radius + 0.005), (y0 + 0.055, radius), (y1 - 0.09, radius), (y1 - 0.055, front), (y1 - 0.003, front), (y1, front - 0.0015)], z, m["metal"], sides=44),
        peg((0, y1 - 0.0005, z), front - 0.0025, 0.002, m["glass"], axis="Y", sides=40), peg((0, y0, z), radius + 0.0015, 0.002, m["glass"], axis="Y", sides=40),
        peg((0, middle - 0.01, z + radius + 0.005), 0.0095, 0.016, m["metal"], axis="Z", sides=32), peg((radius + 0.005, middle - 0.01, z), 0.0095, 0.016, m["metal"], sides=32),
    ]


def sniper_light(m):
    """Slim wooden stock, exposed bolt."""
    stock = [(0.38, 0.044), (0.386, 0.034), (0.37, 0.02), (0.2, 0.004), (0.12, -0.002), (0.05, 0.0), (0.0, 0.004), (-0.022, -0.012), (-0.046, -0.05), (-0.07, -0.062), (-0.092, -0.052), (-0.11, -0.03),
             (-0.2, -0.05), (-0.34, -0.088), (-0.352, -0.082), (-0.36, 0.028), (-0.35, 0.036), (-0.2, 0.036), (-0.13, 0.03), (-0.09, 0.038), (-0.06, 0.046)]
    parts = [
        plate(stock, 0.036, m["wood"], 0.007, 3), lathe([(-0.09, 0.0145), (0.12, 0.0155), (0.135, 0.0145)], 0.056, m["metal"], sides=40),
        lathe([(0.13, 0.0135), (0.22, 0.0105), (0.62, 0.0085)], 0.056, m["metal"], hole=0.0052, bevel=0.001), trigger(0.004, 0.004, m["metal"], m["metal"], 0.0065),
        plate([(0.05, 0.004), (0.098, 0.004), (0.098, -0.03), (0.052, -0.028)], 0.024, m["metal"], 0.003), box((0, 0.075, -0.031), (0.027, 0.054, 0.006), m["metal"], 0.002),
        tube(-0.128, -0.085, 0.0095, 0.056, m["steel"]), box((0.024, -0.066, 0.05), (0.03, 0.009, 0.009), m["steel"], 0.003, 0), peg((0.043, -0.068, 0.034), 0.0078, 0.03, m["steel"], axis="Z"),
        box((0.0145, 0.03, 0.06), (0.005, 0.07, 0.014), m["steel"], 0.001), _scope(m, 0.1, -0.13, 0.15), box((0, -0.359, -0.026), (0.037, 0.014, 0.118), m["polymer"], 0.004, -4),
        plate([(0.596, 0.062), (0.612, 0.062), (0.609, 0.08), (0.602, 0.08)], 0.004, m["metal"], 0.001), box((0, 0.335, 0.046), (0.03, 0.016, 0.034), m["metal"], 0.005), peg((0, 0.31, 0.012), 0.004, 0.02, m["steel"], axis="Z"),
    ]
    for y in (-0.05, 0.055):
        parts += [ring((0, y, 0.1), 0.0175, 0.0128, 0.014, m["metal"]), box((0, y, 0.078), (0.018, 0.016, 0.018), m["metal"], 0.002)]
    for i in range(7):
        parts.append(box((0, 0.19 + i * 0.014, 0.017 + i * 0.0012), (0.0376, 0.0045, 0.018), m["wood"], 0.0016, 5))
    return parts, (0, 0.621, 0.056), (0, 0.25, 0.002)


def sniper_auto(m):
    """Self-loading rifle with thumbhole stock and thick barrel."""
    receiver = [(-0.12, 0.03), (-0.12, 0.07), (-0.108, 0.08), (0.15, 0.08), (0.158, 0.072), (0.158, 0.012), (0.12, 0.004), (0.05, 0.002), (-0.04, 0.01)]
    stock = [(-0.112, 0.072), (-0.16, 0.074), (-0.35, 0.078), (-0.36, 0.068), (-0.36, -0.07), (-0.346, -0.08), (-0.32, -0.068), (-0.235, -0.022), (-0.2, -0.026), (-0.205, 0.024), (-0.19, 0.036), (-0.15, 0.03), (-0.112, 0.022)]
    guard = [(0.16, 0.074), (0.4, 0.07), (0.41, 0.06), (0.408, 0.034), (0.394, 0.022), (0.17, 0.008), (0.16, 0.018)]
    parts = [
        plate(receiver, 0.038, m["metal"], 0.006, 3), plate(stock, 0.038, m["polymer"], 0.009, 3), plate(guard, 0.046, m["polymer"], 0.013, 4), pistol_grip(m, m["polymer"], 0.016, 0.03, 0.108),
        plate([(-0.044, -0.082), (-0.026, -0.09), (-0.2, -0.05), (-0.215, -0.03), (-0.2, -0.02)], 0.024, m["polymer"], 0.006, 3), trigger(0.02, 0.006, m["metal"], m["metal"], 0.0065),
        lathe([(0.155, 0.0145), (0.4, 0.0125), (0.6, 0.0115), (0.6, 0.0155), (0.606, 0.0165), (0.66, 0.0165), (0.668, 0.0145)], 0.052, m["metal"], hole=0.0068, bevel=0.001), tube(0.4, 0.47, 0.007, 0.074, m["metal"]), box((0, 0.468, 0.062), (0.022, 0.026, 0.042), m["metal"], 0.004),
        plate([(0.062, 0.008), (0.118, 0.008), (0.121, -0.05), (0.127, -0.098), (0.071, -0.104), (0.065, -0.05)], 0.027, m["metal"], 0.003), box((0, 0.1, -0.103), (0.031, 0.062, 0.009), m["polymer"], 0.003, 6),
        rail(-0.1, 0.14, 0.0795, m["metal"]), _scope(m, 0.123, -0.15, 0.17, 0.0148, 0.0245), box((0, 0.0, 0.123), (0.032, 0.026, 0.032), m["metal"], 0.006, 0, 3),
        box((0.0195, 0.035, 0.06), (0.004, 0.085, 0.018), m["steel"], 0.001), peg((0.03, 0.068, 0.062), 0.0058, 0.026, m["steel"]), box((0, -0.361, 0.0), (0.04, 0.016, 0.142), m["polymer"], 0.005),
        box((0, -0.27, 0.083), (0.03, 0.12, 0.018), m["polymer"], 0.006, 0, 3), box((-0.021, -0.008, 0.034), (0.003, 0.028, 0.006), m["steel"], 0.001, -14),
    ]
    for y in (-0.06, 0.065):
        parts += [ring((0, y, 0.123), 0.0192, 0.014, 0.018, m["metal"]), box((0, y, 0.0965), (0.024, 0.018, 0.022), m["metal"], 0.002)]
    for i in range(4):
        parts.append(box((0, 0.616 + i * 0.012, 0.052), (0.0342, 0.0055, 0.012), m["steel"], 0.001, 0, 1))
    for i in range(7):
        for side in (-1, 1):
            parts.append(box((side * 0.0231, 0.19 + i * 0.029, 0.047), (0.002, 0.018, 0.012), m["metal"], 0.0009, 0, 1))
    return parts, (0, 0.67, 0.052), (0, 0.285, 0.006)


def _bipod(m, y, z, length, spread=0.034):
    """Two legs folded back along the barrel."""
    parts = [box((0, y, z), (spread + 0.018, 0.024, 0.02), m["metal"], 0.004)]
    for side in (-1, 1):
        parts += [tube(y - length, y, 0.0062, z - 0.002, m["metal"], x=side * spread / 2), tube(y - length - 0.03, y - length + 0.004, 0.008, z - 0.002, m["polymer"], x=side * spread / 2)]
    return parts


def mg_light(m):
    """Rifle-like machine gun with a drum below the receiver."""
    receiver = [(-0.13, 0.026), (-0.13, 0.068), (-0.118, 0.08), (0.14, 0.08), (0.15, 0.07), (0.15, 0.012), (0.12, 0.004), (0.03, 0.006), (-0.05, 0.01)]
    stock = [(-0.128, 0.07), (-0.2, 0.068), (-0.34, 0.066), (-0.35, 0.056), (-0.348, -0.074), (-0.336, -0.082), (-0.3, -0.07), (-0.24, -0.02), (-0.18, 0.012), (-0.128, 0.026)]
    guard = [(0.152, 0.05), (0.36, 0.048), (0.366, 0.038), (0.36, 0.014), (0.346, 0.006), (0.16, 0.002), (0.152, 0.012)]
    parts = [
        plate(receiver, 0.04, m["metal"], 0.006, 3), plate(stock, 0.04, m["olive"], 0.01, 3), plate(guard, 0.05, m["olive"], 0.013, 4), pistol_grip(m, m["olive"], 0.016, 0.024, 0.106), trigger(0.02, 0.008, m["metal"], m["metal"], 0.007),
        lathe([(0.15, 0.0165), (0.17, 0.0145), (0.56, 0.0125), (0.56, 0.0165), (0.572, 0.0175), (0.628, 0.0145)], 0.058, m["metal"], hole=0.0068, bevel=0.001), tube(0.36, 0.46, 0.0078, 0.034, m["metal"]), box((0, 0.455, 0.046), (0.024, 0.026, 0.044), m["metal"], 0.004),
        plate([(0.5, 0.06), (0.53, 0.06), (0.521, 0.112), (0.51, 0.112)], 0.011, m["metal"], 0.002), peg((0, 0.516, 0.116), 0.0022, 0.012, m["steel"], axis="Z"), plate([(-0.09, 0.078), (-0.05, 0.078), (-0.056, 0.104), (-0.082, 0.104)], 0.022, m["metal"], 0.003),
        # Drum with its short neck
        plate([(0.062, 0.012), (0.112, 0.012), (0.112, -0.04), (0.062, -0.04)], 0.03, m["metal"], 0.003), peg((0, 0.088, -0.088), 0.062, 0.064, m["metal"], sides=56, bevel=0.005), peg((0, 0.088, -0.088), 0.045, 0.068, m["steel"], sides=48, bevel=0.002), peg((0, 0.088, -0.088), 0.014, 0.074, m["metal"], sides=24, bevel=0.002),
        # Carrying handle
        plate([(0.176, 0.07), (0.192, 0.07), (0.2, 0.112), (0.276, 0.116), (0.284, 0.126), (0.276, 0.136), (0.19, 0.132), (0.182, 0.122)], 0.016, m["polymer"], 0.005, 3),
        box((0.0205, 0.03, 0.062), (0.004, 0.08, 0.018), m["steel"], 0.001), peg((0.032, 0.062, 0.062), 0.006, 0.026, m["steel"]), box((0, -0.35, -0.008), (0.042, 0.014, 0.138), m["polymer"], 0.004), _bipod(m, 0.478, 0.03, 0.19),
        box((-0.022, -0.01, 0.032), (0.003, 0.028, 0.006), m["steel"], 0.001, -14),
    ]
    for i in range(6):
        a = i * math.pi / 3
        for side in (-1, 1):
            parts.append(peg((side * 0.0335, 0.088 + 0.053 * math.cos(a), -0.088 + 0.053 * math.sin(a)), 0.003, 0.004, m["steel"], sides=12))
    for i in range(7):
        for side in (-1, 1):
            parts.append(box((side * 0.0252, 0.178 + i * 0.025, 0.026), (0.002, 0.014, 0.018), m["metal"], 0.0009, 10, 1))
    for i in range(4):
        parts.append(box((0, 0.58 + i * 0.011, 0.058), (0.0335 - i * 0.0014, 0.0045, 0.009), m["steel"], 0.0008, 0, 1))
    return parts, (0, 0.63, 0.058), (0, 0.26, -0.006)


def mg_medium(m):
    """Heavy belt-fed gun with a box of ammunition at the side."""
    receiver = [(-0.15, 0.02), (-0.15, 0.07), (-0.138, 0.082), (0.16, 0.082), (0.17, 0.07), (0.17, 0.004), (0.15, -0.006), (0.03, -0.004), (-0.05, 0.006)]
    lid = [(-0.09, 0.08), (-0.084, 0.098), (-0.06, 0.104), (0.12, 0.104), (0.142, 0.094), (0.146, 0.08)]
    stock = [(-0.148, 0.072), (-0.2, 0.078), (-0.36, 0.076), (-0.37, 0.066), (-0.368, -0.084), (-0.354, -0.092), (-0.31, -0.07), (-0.25, -0.012), (-0.2, 0.012), (-0.148, 0.024)]
    parts = [
        plate(receiver, 0.05, m["metal"], 0.006, 3), plate(lid, 0.046, m["metal"], 0.006, 3), plate(stock, 0.042, m["polymer"], 0.011, 4), pistol_grip(m, m["polymer"], 0.012, 0.024, 0.108), trigger(0.02, 0.002, m["metal"], m["metal"], 0.007),
        lathe([(0.168, 0.02), (0.2, 0.0168), (0.62, 0.0148), (0.62, 0.0195), (0.634, 0.021), (0.694, 0.0165)], 0.056, m["metal"], hole=0.0078, bevel=0.001), tube(0.17, 0.5, 0.0105, 0.02, m["metal"]), tube(0.5, 0.52, 0.0135, 0.02, m["steel"]), box((0, 0.5, 0.038), (0.03, 0.03, 0.058), m["metal"], 0.005),
        plate([(0.57, 0.06), (0.602, 0.06), (0.592, 0.124), (0.58, 0.124)], 0.012, m["metal"], 0.002), peg((0, 0.586, 0.129), 0.0024, 0.014, m["steel"], axis="Z"), plate([(-0.076, 0.1), (-0.034, 0.1), (-0.04, 0.128), (-0.068, 0.128)], 0.024, m["metal"], 0.003),
        # Heat shield above the barrel
        plate([(0.2, 0.072), (0.46, 0.07), (0.468, 0.078), (0.46, 0.086), (0.2, 0.09)], 0.04, m["polymer"], 0.006, 3),
        # Ammunition box and belt
        plate([(0.03, -0.01), (0.146, -0.01), (0.15, -0.02), (0.15, -0.122), (0.142, -0.13), (0.034, -0.13), (0.026, -0.122), (0.026, -0.02)], 0.086, m["olive"], 0.007, 3, x=-0.014), box((-0.014, 0.088, -0.012), (0.09, 0.128, 0.01), m["olive"], 0.003), box((-0.058, 0.088, -0.05), (0.004, 0.05, 0.03), m["metal"], 0.0015),
        box((0.0255, 0.05, 0.058), (0.004, 0.1, 0.02), m["steel"], 0.001), peg((0.04, 0.09, 0.056), 0.0068, 0.032, m["steel"]), box((0.052, 0.09, 0.056), (0.01, 0.014, 0.03), m["polymer"], 0.004),
        plate([(0.2, 0.09), (0.218, 0.09), (0.226, 0.14), (0.316, 0.144), (0.326, 0.155), (0.316, 0.166), (0.216, 0.162), (0.206, 0.15)], 0.02, m["polymer"], 0.006, 3), box((0, -0.371, -0.008), (0.044, 0.016, 0.154), m["polymer"], 0.005), _bipod(m, 0.532, 0.014, 0.23, 0.042),
        plate([(0.222, 0.012), (0.29, 0.012), (0.272, -0.07), (0.24, -0.07)], 0.03, m["polymer"], 0.009, 3), box((0, 0.256, 0.014), (0.034, 0.09, 0.014), m["metal"], 0.003), box((-0.027, -0.014, 0.03), (0.003, 0.03, 0.006), m["steel"], 0.001, -14),
    ]
    for i in range(9):
        # Cartridges on their way from the box into the gun
        t = i / 8
        x, z = -0.05 + 0.028 * t * t, -0.006 + 0.078 * t
        parts += [tube(0.06, 0.098, 0.0042, z, m["steel"], x=x, sides=14), tube(0.098, 0.112, 0.0036, z, m["wood"], x=x, end_radius=0.0012, sides=12, bevel=0.0004)]
    for i in range(8):
        for side in (-1, 1):
            parts.append(box((side * 0.0095, 0.222 + i * 0.03, 0.0885), (0.008, 0.016, 0.0024), m["metal"], 0.001, 0, 1))
    for i in range(5):
        parts.append(box((0, 0.638 + i * 0.0105, 0.056), (0.04 - i * 0.0018, 0.0045, 0.01), m["steel"], 0.0008, 0, 1))
        parts.append(box((0, -0.03 + i * 0.026, 0.1045), (0.03, 0.012, 0.0024), m["metal"], 0.001, 0, 1))
    return parts, (0, 0.696, 0.056), (0, 0.256, -0.03)


def machete(m):
    blade = [(0.06, 0.02), (0.3, 0.022), (0.4, 0.026), (0.445, 0.018), (0.458, 0.0), (0.446, -0.022), (0.41, -0.036), (0.34, -0.036), (0.2, -0.024), (0.1, -0.018), (0.06, -0.017)]
    grip = [(0.066, 0.016), (0.03, 0.019), (-0.03, 0.016), (-0.062, 0.018), (-0.08, 0.008), (-0.084, -0.02), (-0.066, -0.026), (-0.05, -0.014), (-0.01, -0.017), (0.03, -0.015), (0.066, -0.019)]
    parts = [_blade(blade, 0.0019, m["steel"], 0.45), plate(grip, 0.026, m["wood"], 0.009, 4), box((0, 0.066, 0.0), (0.02, 0.008, 0.042), m["metal"], 0.002)]
    for y in (0.04, -0.005, -0.05):
        parts.append(peg((0, y, 0.0), 0.0042, 0.0275, m["steel"]))
    return parts, (0, 0.45, 0.0), None


def _blade(outline, half, material, sharp):
    """Flat piece that gets thinner towards its lower edge. sharp is how much of the height the taper covers."""
    bm = bmesh.new()
    top, low = max(z for _, z in outline), min(z for _, z in outline)
    ridge = [(y, max(z, low + (top - low) * sharp * 0.45)) for y, z in outline]
    edge = [bm.verts.new((0, y, z)) for y, z in outline]
    for x in (-half, half):
        side = [bm.verts.new((x, y, z)) for y, z in ridge]
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            bm.faces.new((edge[i], edge[j], side[j], side[i]))
        bm.faces.new(side)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("blade")
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("blade", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(material)
    return item


BUILDERS = [pistol_standard, pistol_revolver, shotgun_pump, smg_compact, rifle_allround, rifle_heavy, sniper_heavy, knife, grenade_frag, grenade_flash, grenade_smoke, charge,
            pistol_burst, pistol_dual, shotgun_sawed, smg_cheap, smg_fast, rifle_budget, rifle_burst, sniper_light, sniper_auto, mg_light, mg_medium, machete,
            rifle_budget_b, rifle_silenced, rifle_scoped, pistol_silenced, pistol_auto, *more.WEAPONS, more.grenade_fire, more.grenade_decoy, more.grenade_sticky, *more.OBJECTS, *fun.WEAPONS, *fun.OBJECTS]
WITHOUT_LEFT_HAND = [knife, machete, grenade_frag, grenade_flash, grenade_smoke, charge, *more.WITHOUT_LEFT_HAND, *more.OBJECTS, *fun.WITHOUT_LEFT_HAND, *fun.OBJECTS]


def main():
    arguments = sys.argv[1:]
    folder = os.path.abspath(arguments.pop(0))
    pictures = None
    if "--preview" in arguments:
        index = arguments.index("--preview")
        pictures = os.path.abspath(arguments[index + 1])
        del arguments[index:index + 2]
    shapes = "--shapes" in arguments
    if shapes:
        arguments.remove("--shapes")
    for builder in BUILDERS:
        name = builder.__name__
        if arguments and name not in arguments:
            continue
        reset()
        surfaces_of_this = surfaces()
        parts, muzzle, support, *left = builder(surfaces_of_this)
        item = join([*flat(parts), *details(name, surfaces_of_this)], weighted=True)
        touched(surfaces_of_this.values(), [(0, -0.01, -0.03), support or (0, 0, -9)])
        item.name = name
        if not shapes:
            bake(item, name, 1024 if len(item.data.polygons) > 5000 or name == "charge" else 512)
        anchor("muzzle", muzzle, item)
        if builder not in WITHOUT_LEFT_HAND:
            anchor("support_hand", support, item)
        if left:
            anchor("muzzle_left", left[0], item)
        if shapes:
            for slot in item.material_slots:
                show(slot.material)
            print(name, triangles(item), "triangles")
            preview(os.path.join(pictures, f"{name}.png"), (0, 0.13, 0.0), 1.9)
            continue
        # The charge is not a weapon but an object of the tactical mode, and the fun weapons are a mod of their own.
        target = os.path.join(folder, "..", "props") if builder is charge else os.path.join(folder, "..", "..", "..", "fun", "assets") if builder.__module__ == fun.__name__ else folder
        os.makedirs(target, exist_ok=True)
        export(os.path.join(target, f"{name}.glb"))
        print(name, triangles(item), "triangles")
        if pictures:
            low = min(v.co.y for v in item.data.vertices)
            high = max(v.co.y for v in item.data.vertices)
            preview(os.path.join(pictures, f"{name}.png"), (0, (low + high) / 2, 0.0), (high - low) * 1.9 + 0.08)


if __name__ == "__main__":
    main()
